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

    private readonly HashSet<string> _seenRequests = new(StringComparer.Ordinal);
    private const string RequestFileName = "player-request.json";

    private string RequestFilePath() => Path.Combine(_launch.StudioFolder, RequestFileName);

    private bool FollowPreview(string from)
    {
        _seekDisplay = null;
        return _launch.Stand != null
            ? FollowStand(_launch.Stand, from)
            : GoToLine(_launch.PreviewLine, from, _launch.AtUs);
    }

    private void IgnoreRequestFileAsOfNow()
    {
        string path = RequestFilePath();

        if (File.Exists(path))
        {
            _gameFileWriteTimes[path] = File.GetLastWriteTimeUtc(path);
            try
            {
                if (PlayerRequestFile.TryRead(File.ReadAllText(path), out var old, out _))
                    _seenRequests.Add(old.StudioRequest);
            }
            catch (IOException e) { Debug.LogWarning(e.Message); }
        }
    }

    private bool TryFollowRequestFile()
    {
        string path = RequestFilePath();

        if (_studio == null || _studio.Closed || IsTransitioning || !HasGameFileChanged(path))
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
            try
            {
                var id = (string)JObject.Parse(text, new Newtonsoft.Json.Linq.JsonLoadSettings
                {
                    DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error
                })["studioRequest"];
                if (Guid.TryParseExact(id, "N", out var guid) && guid != Guid.Empty &&
                    guid.ToString("N") == id && _seenRequests.Add(id))
                {
                    _studio.Display.Begin(id);
                    _studio.Display.Reject();
                }
            }
            catch (Exception) { /* 요청을 식별할 수 없으면 현재 표시를 유지한다. */ }
            Debug.LogError($"{RequestTag} {problem}");
            return false;
        }

        if (!_seenRequests.Add(request.StudioRequest)) return false;
        if (!_launch.Accept(request))
        {
            _studio.Display.Begin(request.StudioRequest);
            RejectLaunch();
            return false;
        }
        _studio.Display.Begin(request.StudioRequest);
        if (!FollowPreview(RequestFileName)) RejectLaunch();
        return true;
    }

    private bool GoToLine(string lineId, string from, long? atUs = null)
    {
        if (IsTransitioning) return false;
        if (atUs is long us && TrySeekPreview(lineId, us, _linePresentationFlow.TrySeekPreview))
            return true;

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
            $"{RequestTag} {from} — 줄 '{lineId}'로 간다 [미리 보기] " +
            $"(챕터 {place.Chapter.ChapterId} · 장면의 루트 {place.SceneRootEpisodeId} · 간선 {place.Path.Count}개).");

        return Preview(place.Chapter, place.SceneRootEpisodeId, place.Path, lineId, openEpisodes, atUs);
    }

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
