using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Ked.Progression;
using Ked.Progression.Save;
using Ked.Template.Cycle;

internal sealed class Stage : IPlaybackStage, IChapterOptionsView, IScenePersistence
{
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
    public Task PlayEpisodeAsync(string nodeName) => Task.CompletedTask;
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

    public static async Task Main()
    {
        Directory.SetCurrentDirectory(AppContext.BaseDirectory);
        var rows = JsonConvert.DeserializeObject<ScheduleRow[]>(File.ReadAllText("game/cycle/schedule.json"));
        var chapters = Directory.GetFiles("game/story/cycle", "*.progression.json")
            .Select(path => new ChapterSource(path, File.ReadAllText(path))).ToArray();
        var scenario = ProgressionContentLoader.LoadChapters(chapters, "cycle", "Cycle");
        Check(scenario?.Chapters.Count == 8 && UnityEngine.Debug.Errors.Count == 0, "Load");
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
        await CheckSaves(scenario, rows);
    }

    private static async Task CheckSaves(ScenarioDefinition scenario, ScheduleRow[] rows)
    {
        string root = Path.Combine(Path.GetTempPath(), "ked-cycle-" + Guid.NewGuid().ToString("N"));
        CycleSession Open(Stage stage, Action<string, string> write = null)
        {
            var unit = new PlaybackUnit(stage, stage.Backlog, stage.History);
            return new CycleSession(scenario, rows, 3, unit, stage,
                new PlaybackMemory(unit, stage.Backlog, stage.History),
                new LocalFileSaveStore(root, write), "cycle-v1", () => 0);
        }

        try
        {
            var first = Open(new Stage());
            first.Begin();
            // Poll이 아직 결과를 소비하지 않은 순간에 종료해도 저장본은 다음 시간대다.
            Check(first.Flow.Slot == "morning", "early mutation");
            var a = new Stage { Wait = true };
            var play = Open(a);
            Check(play.Resume() && play.Flow.Slot == "free" && play.Poll() == ChapterStatus.Idle, "resume schedule");
            Check(play.Begin("library") == "meet" && a.Asked, "start meet");
            a.Show("repeat");
            a.Show("repeat");
            play.AutoResume.Update();
            Check(play.Slots.TryCreate(), "manual slot");
            Check(play.Slots.TryReadSlots(out var slots), "slot list");
            string slot = slots.Single().Id;
            await play.ExitAsync();

            var b = new Stage { Wait = true };
            var resumed = Open(b);
            Check(resumed.Resume() && b.Resumed?.Occurrence == 2 && b.Asked && resumed.Flow.Day == 1,
                "mid-event resume");
            b.Show("repeat");
            b.Show("repeat");
            b.AnswerNow();
            Check(resumed.Poll() == ChapterStatus.Committed && resumed.Flow.Day == 2 &&
                resumed.Flow.Rapport == 1, "result");

            var c = new Stage { Wait = true };
            var loaded = Open(c);
            Check(loaded.Resume() && loaded.Flow.Day == 2 && loaded.Flow.Rapport == 1 &&
                loaded.Poll() == ChapterStatus.Idle && !loaded.HasPendingEvent, "no double reward");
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
