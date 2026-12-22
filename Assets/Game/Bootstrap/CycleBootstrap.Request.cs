using System;
using System.Collections.Generic;
using System.IO;
using Ked.Presentation.Core;
using Ked.Progression;
using Newtonsoft.Json.Linq;
using UnityEngine;

public partial class CycleBootstrap
{
    private const string RequestTag = "[요청]";

    private const string LineArgument = "--line";
    private const string PreviewLineArgument = "--preview-line";
    private const string TraceLineArgument = "--trace-line";
    private string _tracedPreviewLineId;
    private const string StoryArgument = "--story";
    private const string StandArgument = "--stand";
    private const string BackgroundArgument = "--background";
    private const string BesideArgument = "--beside";
    private const string RequestFileName = "player-request.json";

    private string RequestFilePath() => Path.Combine(Path.GetDirectoryName(_gameFolder), RequestFileName);

    private void FollowStartRequest()
    {

        string[] args = Environment.GetCommandLineArgs();
        int index = Array.IndexOf(args, PreviewLineArgument);
        bool trace = Array.IndexOf(args, TraceLineArgument) >= 0;
        if (!PlayerRequestFile.TryReadTimeArgument(args, out long? atUs)
            || (atUs.HasValue && (index < 0 || trace)))
        {
            Debug.LogError($"{RequestTag} --at-us는 --preview-line과 함께 0 이상의 정수로 지정한다. --trace-line과 함께 쓸 수 없다.");
            return;
        }
        if (trace && index < 0)
        {
            Debug.LogError($"{RequestTag} {TraceLineArgument}는 {PreviewLineArgument}와 함께 지정한다.");
            return;
        }
        if (index >= 0)
        {
            string preview = index + 1 < args.Length ? args[index + 1].Trim() : "";
            if (preview.Length == 0 || preview.StartsWith("--", StringComparison.Ordinal)
                || Array.LastIndexOf(args, PreviewLineArgument) != index
                || Array.Exists(args, arg => arg == LineArgument || arg == StoryArgument || arg == StandArgument
                    || arg == BackgroundArgument || arg == BesideArgument))
                Debug.LogError($"{RequestTag} {PreviewLineArgument}는 줄 ID 하나를 지정하고 다른 재생 요청과 함께 쓰지 않는다.");
            else if (!GoToLine(preview, "명령줄", previewLine: true, trace: trace, atUs: atUs))
                _studio?.Display.Reject();
            return;
        }

        string line = ReadCommandLineArgument(LineArgument);
        string story = ReadCommandLineArgument(StoryArgument);

        if (StandRequest.TryParseArguments(
                ReadCommandLineArgument(StandArgument),
                ReadCommandLineArgument(BackgroundArgument),
                ReadCommandLineArgument(BesideArgument),
                out StandRequest stand,
                out string problem))
        {
            if (!string.IsNullOrEmpty(line) || !string.IsNullOrEmpty(story))
                Debug.LogWarning($"{RequestTag} 명령줄 — {StandArgument}가 있어 {LineArgument} · {StoryArgument}는 보지 않는다.");

            if (!FollowStand(stand, "명령줄")) _studio?.Display.Reject();
            return;
        }

        if (problem != null)
        {
            _studio?.Display.Reject();
            Debug.LogError($"{RequestTag} 세워 보기 — 명령줄: {problem}");
            return;
        }

        if (string.IsNullOrEmpty(line) && string.IsNullOrEmpty(story))
            return;

        if (!FollowRequest(line, story, "명령줄")) _studio?.Display.Reject();
    }

    private void IgnoreRequestFileAsOfNow()
    {
        string path = RequestFilePath();

        if (File.Exists(path))
        {
            _gameFileWriteTimes[path] = File.GetLastWriteTimeUtc(path);
            if (_launch == null) return;
            try
            {
                if (PlayerRequestFile.TryRead(File.ReadAllText(path), out var old, out _))
                    _launch.First(old.StudioRequest);
            }
            catch (IOException e) { Debug.LogWarning(e.Message); }
        }
    }

    private bool TryFollowRequestFile()
    {
        string path = RequestFilePath();

        if (IsTransitioning || !HasGameFileChanged(path))
            return false;

        string text;

        try
        {
            text = File.ReadAllText(path);
        }
        catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
        {

            _gameFileWriteTimes.Remove(path);
            Debug.LogWarning($"{RequestTag} {RequestFileName}을 열지 못했다 — 다시 읽어 본다. ({error.Message})");
            return false;
        }

        if (!PlayerRequestFile.TryRead(text, out PlayerRequestFile request, out string problem))
        {
            if (_launch != null && _studio != null)
            {
                try
                {
                    var id = (string)JObject.Parse(text)["studioRequest"];
                    if (_launch.First(id))
                    {
                        _studio.Display.Begin(id);
                        _studio.Display.Reject();
                    }
                }
                catch (Newtonsoft.Json.JsonException) { }
            }
            Debug.LogError($"{RequestTag} {RequestFileName}을 읽지 못했다 — {problem}");
            return false;
        }

        if (_launch != null)
        {
            if (_studio == null || _studio.Closed || !_launch.First(request.StudioRequest)) return false;
            _studio.Display.Begin(request.StudioRequest);
            _seekDisplay = null;
            if (!_launch.Accept(request))
            {
                RejectLaunch();
                return false;
            }
        }
        else
        {
            if (request.KedLaunch != null) return false;
            _studio?.Display.Begin(request.StudioRequest);
        }
        _liveServer?.Disconnect();
        _livePreview?.Release();
        bool accepted = request.PreviewLine != null
            ? GoToLine(request.PreviewLine, RequestFileName, previewLine: true, trace: request.Trace, atUs: request.AtUs)
            : request.Stand != null
                ? FollowStand(request.Stand, RequestFileName)
                : FollowRequest(request.Line, request.Story, RequestFileName);
        if (!accepted) _studio?.Display.Reject();
        return accepted;
    }

    private bool FollowRequest(string line, string story, string from)
    {
        if (!string.IsNullOrWhiteSpace(line))
            return GoToLine(line.Trim(), from);

        if (!string.IsNullOrWhiteSpace(story))
            return GoToStory(story.Trim(), from);

        Debug.LogError($"{RequestTag} {from} — line도 story도 비어 있다.");
        return false;
    }

    private LinePlaybackTrace BeginPreviewTrace(string lineId)
    {
        if (_tracedPreviewLineId == null || lineId != _tracedPreviewLineId || !ReadsProjectFolder
            || !IsLinePreview || !_rollbackHistory.GetCurrentPoint(out RollbackPoint point)
            || point.lineId != lineId)
            return null;

        return new LinePlaybackTrace(_presentation.Clock, lineId, point.occurrence, WritePreviewTrace);
    }

    private void WritePreviewTrace(LinePlaybackTrace.Report report)
    {
        try
        {
            PlayerTraceFile.Write(Path.GetDirectoryName(_gameFolder), report);
            long readyUs = report.events[report.events.Count - 1].atUs;
            Debug.Log($"{RequestTag} '{report.lineId}'의 줄 준비까지 {readyUs / 1000000d:F3}초. " +
                $"실행 기록 {PlayerTraceFile.Name} ({report.traceId})");
        }
        catch (Exception error)
        {

            Debug.LogWarning($"{RequestTag} {PlayerTraceFile.Name}을 쓰지 못했다. ({error.Message})");
        }
    }

    private bool GoToLine(string lineId, string from, bool previewLine = false, bool trace = false, long? atUs = null)
    {
        if (IsTransitioning) return false;
        previewLine = true;

        if (!_scripts.TryFindLine(lineId, out _) && _scripts.TryFindLine("line:" + lineId, out _))
            lineId = "line:" + lineId;

        if (previewLine && !trace && atUs is long us &&
            TrySeekPreview(lineId, us, _linePresentationFlow.TrySeekPreview))
        {

            if (_livePreview?.Pending != true)
                Debug.Log($"[시각 미리 보기] {lineId} {us}us (줄 재사용)");
            return true;
        }

        if (!LineLocator.TryFind(_scenarioDef, _scripts, lineId, out LinePlace place, out string why))
        {
            Debug.LogError($"{RequestTag} {from} — 줄 '{lineId}'로 가지 못했다: {why}.");
            return false;
        }

        List<string> openEpisodes = new();
        List<string> openedConditions = new();

        foreach (EpisodeScript episode in place.ConditionedEpisodes)
        {
            openEpisodes.Add(episode.Name);
            openedConditions.Add($"{episode.Name} <<if {episode.Condition}>>");
        }

        if (openEpisodes.Count > 0)
        {
            Debug.Log(
                $"{RequestTag} 줄 '{lineId}'는 조건이 붙은 에피소드 안이다 — 미리 보기라 그 조건을 맞은 것으로 치고 연다" +
                $"(스탯은 챕터의 초기값 그대로다): {string.Join(" · ", openedConditions)}");
        }

        Debug.Log(
            $"{RequestTag} {from} — 줄 '{lineId}'로 간다 {(previewLine ? "[미리 보기]" : "[새 회차]")} " +
            $"(챕터 {place.Chapter.ChapterId} · 장면의 루트 {place.SceneRootEpisodeId} · 간선 {place.Path.Count}개).");

        _tracedPreviewLineId = previewLine && trace ? lineId : null;
        return Preview(place.Chapter, place.SceneRootEpisodeId, place.Path, lineId, openEpisodes, atUs);
    }

    private bool GoToStory(string story, string from)
    {
        if (story != "cycle" || IsTransitioning)
        {
            Debug.LogError($"[Cycle] 시작할 수 없는 이야기 {story}");
            return false;
        }
        NewGame();
        return true;
    }
}

public partial class CycleBootstrap
{

    private string _standSource;

    private bool FollowStand(StandRequest stand, string from)
    {
        if (!ReadsProjectFolder)
        {
            Debug.LogError($"{RequestTag} 세워 보기 — {from}: 프로젝트 폴더를 읽을 때만 세울 수 있다(그림은 프로젝트의 assets/에 있다).");
            return false;
        }

        if (!stand.TryResolve(ProjectPictures.Files, out StandRequest resolved, out string problem))
        {
            Debug.LogError($"{RequestTag} 세워 보기 — {from}: {problem} 무대는 그대로 둔다.");
            return false;
        }

        string source = StandScript.Build(resolved);

        if (!TryLoadStandScript(source, out problem))
        {
            Debug.LogError($"{RequestTag} 세워 보기 — {from}: 대본을 짓지 못했다 — {problem}");
            return false;
        }

        ChapterDefinition chapter = StandChapter();

        if (chapter == null)
        {
            Debug.LogError($"{RequestTag} 세워 보기 — {from}: 챕터를 짓지 못했다(위 진단을 볼 것).");
            return false;
        }

        _standSource = source;

        Debug.Log($"{RequestTag} {from} — 세워 본다: {resolved.Describe()}. 저장하지 않는다.");

        return Preview(chapter, chapter.StartEpisodeId, null, null, null, null);
    }

    private bool TryLoadStandScript(string source, out string problem)
    {
        List<string> unbaked = new();
        List<string> notes = new();
        DialogueScriptAsset script = DialogueScriptAsset.FromSource(StandScript.File, source, unbaked, notes);

        try
        {
            List<string> problems = new(unbaked);

            if (problems.Count == 0)
                _scripts.Replace(script, problems);

            problem = problems.Count == 0 ? null : string.Join("\n  ", problems);
            return problems.Count == 0;
        }
        finally
        {

            Destroy(script);
        }
    }

    private void KeepStandScript()
    {
        if (_standSource != null && !TryLoadStandScript(_standSource, out string problem))
            Debug.LogError($"{RequestTag} 세워 보기의 대본을 다시 싣지 못했다 — {problem}");
    }

    private static ChapterDefinition StandChapter()
    {
        JObject node = new()
        {
            ["EpisodeId"] = StandScript.EpisodeName,
            ["Title"] = "세워 보기",
            ["IndexText"] = "",
            ["DialogueEntryId"] = StandScript.EpisodeName,
            ["VisibleConditions"] = new JArray(),
            ["UnlockConditions"] = new JArray(),
            ["NextOptions"] = new JArray(),
            ["EventKey"] = "",
            ["SceneId"] = "stand",
        };

        JObject chapter = new()
        {
            ["ChapterId"] = StandScript.EpisodeName,
            ["DisplayName"] = "세워 보기",
            ["StartEpisodeId"] = StandScript.EpisodeName,
            ["Stats"] = new JArray(),
            ["Nodes"] = new JArray(node),
        };

        ScenarioDefinition scenario = ProgressionContentLoader.LoadChapters(
            new[] { new ChapterSource("세워 보기", chapter.ToString()) }, "stand", "세워 보기");

        return scenario == null || scenario.Chapters.Count == 0 ? null : scenario.Chapters[0];
    }
}
