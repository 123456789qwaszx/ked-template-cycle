using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Ked.Progression;
using Ked.Progression.Save;
using Ked.Template.Cycle;
using Ked.Presentation.Core;

internal sealed class Stage : IPlaybackStage, IChapterOptionsView, IScenePersistence
{
    public PlaybackUnit Unit;
    public int Answer;
    public bool Asked, FailSave, Wait;
    private TaskCompletionSource<int> _pending;
    public bool IsSeeking => false;
    public LineTarget Resumed;
    public readonly BacklogRecorder Backlog = new();
    public readonly RollbackHistory History = new();
    public void BeginScene() { History.ClearRollbackPoints(); Resumed = null; }
    public void BeginResume(LineTarget target, bool playPrelude) => Resumed = target;
    public void Show(string id)
    {
        var line = new LineMeta(id, null, id);
        Backlog.Record(line);
        History.AddRollbackPoint(line);
    }
    public void AnswerNow() => _pending.SetResult(Answer);
    public void AbandonSeek() { }
    public static readonly ScriptBook Book = new();
    public static readonly HashSet<string> Played = new();
    public Task PlayEpisodeAsync(string nodeName)
    {
        if (!Book.TryGetEpisode(nodeName, out var episode) || episode.Lines.Count == 0)
            throw new InvalidDataException(nodeName);
        Played.Add(nodeName);
        return Task.CompletedTask;
    }
    public void PrepareReplay() { }
    public Task StopAsync() => Task.CompletedTask;
    public Task<int> ShowAsync(IReadOnlyList<ResolvedOption> options, int hiddenCount)
    {
        Asked = true;
        if (!Wait) return Task.FromResult(Answer);
        _pending = new TaskCompletionSource<int>();
        return _pending.Task;
    }
    public void Cancel() => _pending?.TrySetCanceled();
    public void EnterScene(string chapterId, ChapterState entryState) { }
    public void CommitScene(string chapterId, SceneCommitResult result, SceneRunOutcome outcome)
    {
        if (FailSave) throw new IOException("test");
    }
}

internal static class Program
{
    private static void Check(bool ok, string message)
    {
        if (!ok) throw new Exception(message + "\n" + string.Join("\n", UnityEngine.Debug.Errors));
    }

    private static void CheckPublication(string source, bool fixture)
    {
        string root = Path.Combine(Path.GetTempPath(), "일정 검사 " + Guid.NewGuid().ToString("N"));
        try
        {
            foreach (string folder in new[] { "game/script", "game/cycle" })
            {
                string dest = Directory.CreateDirectory(Path.Combine(root, folder)).FullName;
                foreach (string file in Directory.GetFiles(Path.Combine(source, folder)).OrderByDescending(x => x))
                    File.Copy(file, Path.Combine(dest, Path.GetFileName(file)));
            }

            var index = ScriptIndex.Load(root, schedule: true);
            string path = Path.Combine(root, "game/cycle/schedule.json");
            var rows = JsonConvert.DeserializeObject<ScheduleRow[]>(File.ReadAllText(path));
            Check(index.StartChapterId == "ch_open" && index.Chapters.Count == 8 &&
                rows.Length == 9 && rows.All(r => index.Chapters.Contains(r.ChapterId)), "schedule");
            if (fixture)
                Check(index.Book.Episodes.Sum(e => e.Lines.Count) == 11, "fixture lines");
            foreach (var row in rows)
            {
                string id = row.ChapterId;
                row.ChapterId = "missing";
                string broken = JsonConvert.SerializeObject(rows);
                File.WriteAllText(path, broken);
                try { ScriptIndex.Load(root, true); throw new Exception("accepted " + row.Id); }
                catch (InvalidDataException e) when (e.Message.Contains("schedule.json")) { }
                Check(File.ReadAllText(path) == broken, "damaged input overwritten");
                row.ChapterId = id;
            }
            File.Copy(Path.Combine(source, "game/cycle/schedule.json"), path, true);
            Check(ScriptIndex.Load(root, true).Chapters.SequenceEqual(index.Chapters), "recovery");
            Console.WriteLine($"PASS {source}: ch_open, 8 chapters, 9 valid references, 9 missing rejected, recovery.");
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }

    public static async Task Main(string[] args)
    {
        if (args.Length > 0) CheckPublication(Path.GetFullPath(args.Single()), true);
        CheckPublication(AppContext.BaseDirectory, false);
        Directory.SetCurrentDirectory(AppContext.BaseDirectory);
        var rows = JsonConvert.DeserializeObject<ScheduleRow[]>(File.ReadAllText("game/cycle/schedule.json"));
        var chapters = ScriptIndex.Load(AppContext.BaseDirectory, true).Chapters
            .Select(id => $"game/script/{id}.progression.json")
            .Select(path => new ChapterSource(path, File.ReadAllText(path))).ToArray();
        var scenario = ProgressionContentLoader.LoadChapters(chapters, "cycle", "Cycle");
        Check(scenario?.Chapters.Count == 8 && UnityEngine.Debug.Errors.Count == 0, "Load");
        foreach (var file in Directory.GetFiles("game/script", "*.yarn"))
            Stage.Book.Add(EpisodeScriptReader.Read(File.ReadAllText(file), file));
        Stage.Book.CheckDetours();
        Check(!Stage.Book.Problems.Any(), string.Join("\n", Stage.Book.Problems));
        var required = scenario.Chapters.SelectMany(c => c.Nodes).Select(n => n.DialogueEntryId).ToHashSet();
        Check(required.Count == 11 && required.IsSubsetOf(Stage.Book.Episodes.Select(e => e.Name)), "dialogue entries");
        foreach (var episode in Stage.Book.Episodes)
            Check(!episode.Refusals.Any(), episode.Name + " " + string.Join(" ",episode.Refusals));
        foreach (string path in new[] { "ch_meet", "ch_tea", "ch_promise" })
        {
            Check(Stage.Book.TryGetEpisode(path + "_outro", out var outro), path);
            foreach (int reward in new[] {0,1})
            {
                var replies = outro.Steps.Where(step => step.Kind == EpisodeStepKind.Detour)
                    .Select(step => Stage.Book.Episodes.Single(item => item.Name == step.DetourTarget))
                    .Where(item => item.Condition.IsMet(key => key == "rapport_gain" ? reward :
                        throw new InvalidDataException(key))).ToArray();
                Check(replies.Length == 1 && replies[0].Name == path + (reward == 1 ? "_yes" : "_no"), path);
            }
        }
        Console.WriteLine("PASS six conditional dialogue branches.");
        Console.WriteLine($"ScriptBook: {required.Count} entries, {Stage.Book.Episodes.Sum(e => e.Lines.Count)} lines.");
        CycleSession Create(Stage stage) => new CycleSession(scenario, rows, 3,
            new PlaybackUnit(stage, new BacklogRecorder(), new RollbackHistory()), stage, stage);

        var expected = JsonConvert.DeserializeObject<string[][]>(File.ReadAllText("expected.json"))
            .Select(r => string.Join("|", r)).ToHashSet();
        var actual = new HashSet<string>();
        for (int mask = 0; mask < 64; mask++)
        {
            var stage = new Stage();
            var session = Create(stage);
            var flow = session.Flow;
            var places = new List<string>();
            var events = new List<string>();
            while (!flow.Done)
            {
                Check(events.Count < 12, "loop");
                string place = null;
                if (flow.Slot == "free")
                {
                    place = ((mask >> (flow.Day - 1)) & 1) == 0 ? "library" : "cafe";
                    places.Add(place);
                }
                var before = flow.Rapport;
                stage.Answer = (mask >> (flow.Day + 2)) & 1;
                stage.Asked = false;
                string id = session.Begin(place);
                Check(before == flow.Rapport, "early result");
                Check(session.Poll() == ChapterStatus.Committed, id);
                Check(session.Poll() == ChapterStatus.Idle, "duplicate result");
                events.Add(id + (stage.Asked ? $" (+{flow.Rapport - before})" : ""));
            }
            Check(places.Count == 3, "day count");
            actual.Add($"{string.Join("|", places)}|{string.Join(" → ", events)}|{flow.Rapport}|{flow.Ending}");
        }
        Check(actual.Count == 37 && expected.SetEquals(actual), "unexpected paths " +
              string.Join("\n", actual.Except(expected)) + "\nmissing " + string.Join("\n", expected.Except(actual)));
        Console.WriteLine($"Matched {actual.Count} Excel routes, together {actual.Count(x=>x.EndsWith("|together"))}, alone {actual.Count(x=>x.EndsWith("|alone"))}.");

        var ui = new Stage { FailSave = true };
        var retry = Create(ui);
        retry.Begin();
        Check(retry.Poll() == ChapterStatus.Interrupted && retry.Flow.Slot == "morning", "failed save");
        ui.FailSave = false;
        Check(retry.Begin() == "open" && retry.Poll() == ChapterStatus.Committed, "retry");
        ui.Wait = true;
        Check(retry.Begin("library") == "meet" && retry.Poll() == ChapterStatus.Playing, "pending");
        await retry.ExitAsync();
        Check(retry.Poll() == ChapterStatus.Interrupted && retry.Flow.Slot == "free" &&
              retry.Flow.Day == 1 && retry.Flow.Rapport == 0, "cancelled");
        ui.Wait = false;
        Check(retry.Begin("library") == "meet" && retry.Poll() == ChapterStatus.Committed &&
              retry.Flow.Rapport == 1 && retry.Flow.Day == 2, "retry after stop");
        Console.WriteLine("PASS save failure, stop during choice, retry and single consumption.");
        Check(required.SetEquals(Stage.Played), "routes missed a dialogue entry");
        await CheckSaves(scenario, rows);
    }

    private static async Task CheckSaves(ScenarioDefinition scenario, ScheduleRow[] rows)
    {
        string root = Path.Combine(Path.GetTempPath(), "ked-cycle-" + Guid.NewGuid().ToString("N"));
        CycleSession Open(Stage stage, Action<string, string> write = null, int initial = 0)
        {
            var unit = new PlaybackUnit(stage, stage.Backlog, stage.History);
            stage.Unit = unit;
            return new CycleSession(scenario, rows, 3, unit, stage,
                new PlaybackMemory(unit, stage.Backlog, stage.History),
                new LocalFileSaveStore(root, write), "cycle-v1", () => 0, initialRapport: initial);
        }

        try
        {
            var first = Open(new Stage());
            first.Begin();
            // Poll이 아직 결과를 소비하지 않은 순간에 종료해도 저장본은 다음 시간대다.
            Check(first.Flow.Slot == "morning", "early mutation");
            var a = new Stage { Wait = true };
            var play = Open(a);
            var titleSave = new LocalFileSaveStore(root).LoadActive();
            Check(!play.CanContinue(titleSave, "unknown") && play.CanContinue(titleSave, "cycle-v1") &&
                play.Flow.Slot == "morning" && !play.IsRunning, "title probe mutated session");
            Check(play.Resume() && play.Flow.Slot == "free" && play.Poll() == ChapterStatus.Idle, "resume schedule");
            Check(play.Begin("library") == "meet" && a.Asked, "start meet");
            a.Show("repeat");
            a.Show("repeat");
            play.AutoResume.Update();
            Check(play.Slots.TryCreate(), "manual slot");
            Check(play.Slots.TryReadSlots(out var slots), "slot list");
            string slot = slots.Single().Id;
            string Files() => string.Join("|", Directory.GetFiles(root, "*", SearchOption.AllDirectories)
                .OrderBy(f=>f).Select(f=>f+":"+Convert.ToBase64String(File.ReadAllBytes(f))));
            string beforePreview = Files();
            await play.ExitAsync();
            var preview = CyclePreview.Create(a.Unit, a);
            a.Wait = false;
            foreach (string id in new[] { "ch_meet", "ch_letter", "ch_together", "ch_alone" })
            {
                Check(scenario.TryGetChapter(id, out var chapter), id);
                preview.Start(chapter, chapter.CreateEntryState());
                Check(!preview.IsRunning, "preview did not finish");
            }
            Check(Files() == beforePreview && play.ActiveEvent.Id == "meet" && play.Flow.Day == 1 &&
                  play.Flow.Rapport == 0 && !play.Flow.Done, "preview changed save or flow");
            Console.WriteLine("PASS protected preview through both ending chapters, same PlaybackUnit and byte-identical saves.");

            var b = new Stage { Wait = true };
            var resumed = Open(b);
            Check(resumed.CanContinue(new LocalFileSaveStore(root).LoadActive(), "cycle-v1"), "verify pending");
            Check(resumed.Resume() && b.Resumed?.Occurrence == 2 && b.Asked && resumed.Flow.Day == 1,
                "mid-event resume");
            b.Show("repeat");
            b.Show("repeat");
            b.AnswerNow();
            Check(resumed.Poll() == ChapterStatus.Committed && resumed.Flow.Day == 2 &&
                resumed.Flow.Rapport == 1, "result");

            var c = new Stage { Wait = true };
            // 회차 도중 규칙을 수정한 뒤 새 세션, 이어하기, 이전 슬롯의 호감도와 보상을 비교한다.
            var ui = Directory.CreateDirectory(Path.Combine(root, "game", "ui")).FullName;
            var config = Path.Combine(ui, "overrides.json");
            void Edit(int date, int start) => File.WriteAllText(config, JsonConvert.SerializeObject(new
                { formatVersion = 1, dialogue = new { bottom = 70, size = 31 }, dateTop = date, initialRapport = start }));
            Edit(40, 3);
            Check(Ked.ProjectUI.DialogueDesign.Read(root, schedule: true).Property == "initialRapport", "rule limits");
            Edit(-1, 1);
            Check(Ked.ProjectUI.DialogueDesign.Read(root, schedule: true).Property == "dateTop", "date limits");
            Edit(88, 2);
            Check(!Ked.ProjectUI.DialogueDesign.Read(root).Valid, "undeclared properties on Classic");
            var design = Ked.ProjectUI.DialogueDesign.Read(root, schedule: true);
            Check(design.Valid && design.DateTop == 88 && design.InitialRapport == 2 &&
                design.Size == 31 && design.Bottom == 70, "combined design");
            var loaded = Open(c, initial: design.InitialRapport.Value);
            Check(loaded.Flow.Rapport == 2, "new playthrough initial rapport");
            Check(loaded.Resume() && loaded.Flow.Day == 2 && loaded.Flow.Rapport == 1 &&
                loaded.Poll() == ChapterStatus.Idle && !loaded.HasPendingEvent, "no double reward");
            Check(!loaded.Slots.CanSave && new LocalFileSaveStore(root).LoadSaveSlot(slot) != null, "map save rule");
            Check(loaded.Slots.CanLoad(slot) && loaded.Flow.Day == 2, "validation changed schedule");
            Check(await loaded.Slots.LoadAsync(slot) && c.Resumed?.LineId == "repeat" &&
                c.Resumed.Occurrence == 2 && loaded.Flow.Rapport == 0 && loaded.Flow.Day == 1 &&
                loaded.Flow.Slot == "free", "manual restore");
            c.Show("repeat");
            c.Show("repeat");
            c.AnswerNow();
            Check(loaded.Poll() == ChapterStatus.Committed && loaded.Flow.Rapport == 1 &&
                loaded.Poll() == ChapterStatus.Idle, "manual result");
            var old = c.Backlog.Entries[1];
            Check(loaded.Begin("library") != "meet" && loaded.IsRunning, "once event repeated");
            Check(loaded.Slots.CanForkFrom(old), "cannot fork");
            await loaded.Slots.ForkFromBacklogAsync(old);
            Check(c.Resumed?.Occurrence == 2 && loaded.Flow.Day == 1 && loaded.Flow.Rapport == 0,
                "past scene must use entry state");
            var store = new LocalFileSaveStore(root);
            var entry = store.LoadSaveSlotIndex().Slots.Single();
            var data = store.LoadSaveSlot(slot);
            data.LoadPlan.HostState = "{\"Version\":99}";
            store.WriteSaveSlot(entry, data);
            string active = store.ActiveId;
            Check(!loaded.Slots.CanLoad(slot) && !await loaded.Slots.LoadAsync(slot) &&
                loaded.IsRunning && store.ActiveId == active, "invalid state stopped play");
            await loaded.ExitAsync();
            Console.WriteLine("PASS real files: schedule, mid-event resume, slot, reward once, history fork, invalid state.");

            bool reject = false;
            var d = new Stage { Wait = true };
            var interrupted = Open(d, (path, json) =>
            {
                if (reject) throw new IOException("simulated disk failure");
                AtomicFile.WriteAllText(path, json);
            });
            Check(interrupted.Resume() && d.Asked, "resume fork");
            reject = true;
            d.AnswerNow();
            Check(interrupted.Poll() == ChapterStatus.Interrupted && interrupted.Flow.Rapport == 0 &&
                interrupted.Flow.Day == 1, "failed write changed live state");

            var next = Open(new Stage());
            Check(next.Resume() && next.Poll() == ChapterStatus.Committed && next.Flow.Rapport == 1,
                "retry from last persisted state");
            for (int i = 0; !next.Flow.Done; i++)
            {
                Check(i < 10, "resume loop");
                next.Begin(next.Flow.Slot == "free" ? "library" : null);
                Check(next.Poll() == ChapterStatus.Committed, "failed before restart");
                var restarted = Open(new Stage());
                Check(restarted.Resume() && restarted.Poll() == ChapterStatus.Idle &&
                    restarted.Flow.Day == next.Flow.Day && restarted.Flow.Slot == next.Flow.Slot &&
                    restarted.Flow.Rapport == next.Flow.Rapport && restarted.Flow.Ending == next.Flow.Ending,
                    "schedule drift on restart");
                next = restarted;
            }
            Console.WriteLine("PASS real files: injected write failure, retry and restart after each event through ending.");
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }
    }
}
