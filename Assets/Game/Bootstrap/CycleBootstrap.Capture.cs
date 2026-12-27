#if KED_CYCLE_QA
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ked.Samples.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// 별도 검사 빌드에서만 실행한다. 테스트는 패키지의 사본을 사용한다.
public partial class CycleBootstrap
{
    private readonly HashSet<string> _captured = new();
    private string _shots;
    private bool _failure;

    private IEnumerator Shot(string name)
    {
        if (!_captured.Add(name)) yield break;
        yield return new WaitForSecondsRealtime(.35f);
        yield return new WaitForEndOfFrame();
        var texture = ScreenCapture.CaptureScreenshotAsTexture();
        File.WriteAllBytes(Path.Combine(_shots, name + ".png"), texture.EncodeToPNG());
        Debug.Log($"KED_CAPTURE {name} {texture.width}x{texture.height}");
        Destroy(texture);
    }

    private IEnumerator CaptureRoutes()
    {
        _shots = Environment.GetEnvironmentVariable("KED_CAPTURE_ROOT");
        if (string.IsNullOrEmpty(_shots)) yield break;
        Application.logMessageReceived += (_, _, type) =>
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) _failure = true;
        };
        if (Environment.GetEnvironmentVariable("KED_CYCLE_R03") == "1")
        {
            var school = ProjectPictures.Resolve(ProjectPictures.BackgroundsFolder, "school/room");
            var night = ProjectPictures.Resolve(ProjectPictures.BackgroundsFolder, "night/room");
            var face = ProjectPictures.Resolve(ProjectPictures.PortraitsFolder, "mina/a/01");
            var red = ProjectPictures.Resolve(ProjectPictures.EmojisFolder, "red/heart");
            var frame = ProjectPictures.Resolve(ProjectPictures.EmojisFolder, "한글/heart");
            if (school == null || night == null || school == night ||
                school.name != "backgrounds/School/Room.PNG" || night.name != "backgrounds/night/Room.png" ||
                face == null || face != ProjectPictures.Resolve(ProjectPictures.PortraitsFolder, "mina/a/1") ||
                face.name != "portraits/Mina/a/1.png" || red == null || frame == null || red == frame ||
                ProjectPictures.Resolve(ProjectPictures.CutInPanelsFolder, "전투/flash") == null ||
                ProjectPictures.Resolve(ProjectPictures.PopupsFolder, "school/room") == null ||
                ProjectSounds.FindPath("se/bell") != "assets/audio/se/Bell.wav" ||
                ProjectSounds.Resolve("se/bell") == null || ProjectSounds.Resolve("summer") == null)
            {
                Debug.LogError("KED_R03_ASSET_FAILURE");
                Application.Quit(4);
                yield break;
            }
            Debug.Log($"KED_R03_ASSETS {school.name} {night.name} {face.name} {red.name} {frame.name} se/bell summer");
        }
        yield return Shot("title");
        string[] visits = { "lll", "lll", "ccl", "lcl", "lll" };
        string[] endings = { "together", "alone", "alone", "together", "alone" };
        int[] rewards = {2,0,2,3,1};
        for (int route = 0; route < visits.Length; route++)
        {
            NewGame();
            yield return null;
            float limit = Time.realtimeSinceStartup + 85;
            int letterDay = 0;
            bool restored = false;
            while (!_session.Flow.Done && !_failure && Time.realtimeSinceStartup < limit)
            {
                yield return new WaitForSecondsRealtime(.24f);
                if (IsTransitioning || _session.Flow.Done) continue;
                if (_session.Flow.Slot == "free" && !_session.HasPendingEvent && !IsRunning)
                {
                    Debug.Log($"KED_QA_DAY {route} day={_session.Flow.Day} slot={_session.Flow.Slot}");
                    yield return Shot("map");
                    Visit(visits[route][_session.Flow.Day - 1] == 'l' ? "library" : "cafe");
                    continue;
                }
                if (_kedUI.Adapters.OptionsBox != null)
                {
                    var choices = FindObjectsByType<CustomOptionItem>(FindObjectsSortMode.None)
                        .Where(item => item.IsBound && item.IsInteractable()).OrderBy(item => item.transform.GetSiblingIndex()).ToArray();
                    if (choices.Length > 0)
                    {
                        yield return Shot("choice");
                        int index = route == 1 || route == 4 && CurrentChapterId == "ch_promise" ? 1 : 0;
                        choices[index].OnSubmit(new BaseEventData(EventSystem.current));
                        continue;
                    }
                }
                var ctx = _linePresentationFlow.DisplayedLine;
                if (ctx == null || !ctx.Run.IsValid)
                {
                    _runtime.AdvanceDispatcher.DispatchAdvance();
                    continue;
                }
                if (CurrentChapterId == "ch_meet" && ctx.Line.Id == "line:cy_meet_004")
                {
                    yield return Shot("talk");
                    if (route == 0 && !restored)
                    {
                        if (!_session.Slots.TryCreate() || !_session.Slots.TryReadSlots(out var entries))
                            throw new InvalidDataException("Manual save");
                        _kedUI.Flow.OpenLoad();
                        yield return Shot("slots");
                        _kedUI.Flow.OnCancelPressed();
                        var id = entries.First().Id;
                        var load = _session.Slots.LoadAsync(id, Loaded);
                        while (!load.IsCompleted) yield return null;
                        if (!load.GetAwaiter().GetResult() || !_session.Slots.CanLoad(id))
                            throw new InvalidDataException("Manual fork");
                        while (IsTransitioning || _linePresentationFlow.DisplayedLine?.Line.Id != "line:cy_meet_004")
                        {
                            if (Time.realtimeSinceStartup >= limit) throw new InvalidDataException("Slot resume timeout");
                            yield return null;
                        }
                        var day = _session.Flow.Day;
                        var slot = _session.Flow.Slot;
                        var rapport = _session.Flow.Rapport;
                        var active = _session.ActiveEvent.Id;
                        var run = _store.ActiveId;
                        if (!GoToLine("line:cy_letter_001", "QA")) throw new InvalidDataException("Preview rejected");
                        while (IsTransitioning || !InPreview || _linePresentationFlow.DisplayedLine?.Line.Id != "line:cy_letter_001")
                        {
                            if (Time.realtimeSinceStartup >= limit) throw new InvalidDataException("Preview timeout");
                            yield return null;
                        }
                        FinishPreview();
                        while (IsTransitioning || InPreview || _linePresentationFlow.DisplayedLine?.Line.Id != "line:cy_meet_004")
                        {
                            if (Time.realtimeSinceStartup >= limit) throw new InvalidDataException("Return timeout");
                            yield return null;
                        }
                        if (_session.Flow.Day != day || _session.Flow.Slot != slot ||
                            _session.Flow.Rapport != rapport || _session.ActiveEvent.Id != active || _store.ActiveId != run)
                            throw new InvalidDataException("Preview changed playthrough");
                        Debug.Log($"KED_QA_RESUME day={day} slot={slot} event={active} rapport={rapport} line=cy_meet_004");
                        restored = true;
                        continue;
                    }
                }
                if (Letter)
                {
                    letterDay = _session.Flow.Day;
                    yield return Shot("letter");
                }
                _runtime.AdvanceDispatcher.DispatchAdvance();
            }
            var f = _session.Flow;
            if (_failure || !f.Done || f.Ending != endings[route] || f.Rapport != rewards[route] ||
                letterDay != (route == 0 ? 2 : route == 3 ? 3 : 0) || route == 0 && !restored)
            {
                Debug.LogError($"KED_QA_FAIL {route} day={f.Day} letter={letterDay} rapport={f.Rapport} end={f.Ending}");
                Application.Quit(3);
                yield break;
            }
            yield return Shot(f.Ending);
            Debug.Log($"KED_QA_ROUTE {route} letter={letterDay} rapport={f.Rapport} end={f.Ending}");
            ReturnHome();
            while (IsTransitioning) yield return null;
            yield return null;
        }
        if (_captured.Count != 8) throw new InvalidDataException("Missing captures");
        File.WriteAllLines(Path.Combine(_shots, "passed.txt"), _captured.OrderBy(n=>n));
        Application.Quit(0);
    }
}
#endif
