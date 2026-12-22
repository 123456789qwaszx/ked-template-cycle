using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Ked.Progression;
using Ked.Template.Cycle;

internal sealed class Stage : IPlaybackStage, IChapterOptionsView, IScenePersistence
{
    public int Answer;
    public bool Asked, FailSave, Wait;
    private TaskCompletionSource<int> _pending;
    public bool IsSeeking => false;
    public void BeginScene() { }
    public void BeginResume(LineTarget target, bool playPrelude) => throw new NotSupportedException();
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
    }
}
