using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Ked.Progression;
using Ked.Progression.Save;
using Newtonsoft.Json;

namespace Ked.Template.Cycle
{
    public sealed partial class CycleFlow
    {
        private sealed class Snapshot
        {
            public int Version;
            public int Day;
            public string Slot;
            public int Rapport;
            public string[] Completed;
            public string Ending;
            public string EventId;
        }

        internal string Capture(ScheduleRow active) => JsonConvert.SerializeObject(new Snapshot
        {
            Version = 1, Day = Day, Slot = Slot, Rapport = Rapport,
            Completed = _completed.OrderBy(id => id, StringComparer.Ordinal).ToArray(),
            Ending = Ending, EventId = active?.Id,
        });

        // 다음 일정 계산은 실제 게임과 같은 Commit을 복사본에 실행한다.
        // 저장이 실패하면 원본의 날짜, 호감도와 완료 목록은 바뀌지 않는다.
        private CycleFlow(CycleFlow source)
        {
            _rows = source._rows;
            _lastDay = source._lastDay;
            CopyFrom(source);
        }

        private void CopyFrom(CycleFlow source)
        {
            Day = source.Day;
            Slot = source.Slot;
            Rapport = source.Rapport;
            Ending = source.Ending;
            _completed.Clear();
            _completed.UnionWith(source._completed);
        }

        internal string CaptureNext(ScheduleRow active, ChapterState result)
        {
            var next = new CycleFlow(this);
            next.Commit(active, result);
            return next.Capture(null);
        }

        internal Action Prepare(string json, string chapterId, bool completed, Action<ScheduleRow> setActive)
        {
            Snapshot data;
            try { data = JsonConvert.DeserializeObject<Snapshot>(json); }
            catch (JsonException error) { throw new InvalidDataException("일정 저장 오류", error); }

            if (data == null || data.Version != 1 || data.Day < 1 || data.Day > _lastDay ||
                data.Slot is not ("morning" or "free" or "evening" or "ending") ||
                data.Completed == null || data.Completed.Any(id => !_rows.Any(r => r.Id == id)) ||
                (data.EventId == null) != completed ||
                (data.Ending != null && (!completed || data.Slot != "ending" ||
                    !data.Completed.Contains(data.Ending) || !_rows.Any(r => r.Slot == "ending" && r.Id == data.Ending))))
                throw new InvalidDataException("지원하지 않는 일정 저장 상태입니다.");

            var restored = new CycleFlow(this)
            {
                Day = data.Day, Slot = data.Slot, Rapport = data.Rapport, Ending = data.Ending
            };
            restored._completed.Clear();
            restored._completed.UnionWith(data.Completed);
            ScheduleRow row = null;
            if (!completed)
            {
                row = _rows.FirstOrDefault(r => r.Id == data.EventId);
                if (row == null || row.ChapterId != chapterId || restored.Find(row.Place) != row)
                    throw new InvalidDataException("저장된 이벤트와 일정이 일치하지 않습니다.");
            }

            return () =>
            {
                CopyFrom(restored);
                setActive(row);
            };
        }
    }

    public sealed partial class CycleSession
    {
        private readonly ProgressionSaveBridge _saves;
        private bool _switching;
        public ManualSaveFlow Slots { get; }
        public ActiveResumeSaveFlow AutoResume { get; }

        // 게임 진행용 세션에만 연결한다. 미리보기는 이 세션을 사용하지 않는다.
        public CycleSession(ScenarioDefinition scenario, IEnumerable<ScheduleRow> schedule, int lastDay,
            PlaybackUnit unit, IChapterOptionsView options, PlaybackMemory memory, ILocalSaveStore store,
            string contentVersion, Func<double> clock, IProgressionLog log = null, int initialRapport = 0)
        {
            _scenario = scenario;
            Flow = new CycleFlow(schedule, scenario, lastDay, initialRapport);
            var coordinator = new SaveCoordinator(store, contentVersion, clock, log);
            _saves = new ProgressionSaveBridge(coordinator, memory, () => false, this);
            _driver = new ProgressionDriver(new SceneRunner(unit, options, _saves, OnCommitted), log);
            Slots = new ManualSaveFlow(_saves, new SaveSlotService(store, contentVersion, log),
                new PlaythroughForkService(store, contentVersion, log), this);
            AutoResume = new ActiveResumeSaveFlow(_saves, this);
        }

        bool IProgressionSaveHost.IsPreview => false;
        IReadOnlyList<CommittedChoice> IProgressionSaveHost.PendingPath => _driver.PendingPath;
        public bool CanResumeScene(string chapterId, string episodeId) =>
            _scenario.TryGetChapter(chapterId, out var chapter) &&
            chapter.TryGetNode(episodeId, out _) && chapter.IsSceneRoot(episodeId);

        string IGameSaveState.Capture() => Flow.Capture(_active);
        string IGameSaveState.CaptureAfterCommit(SceneCommitResult result, SceneRunOutcome outcome) =>
            outcome == SceneRunOutcome.ChapterEnded
                ? Flow.CaptureNext(_active, result.State)
                : Flow.Capture(_active);

        Action IGameSaveState.PrepareRestore(string state, string chapterId, bool chapterCompleted) =>
            Flow.Prepare(state, chapterId, chapterCompleted, row =>
            {
                _active = row;
                _committed = null;
            });

        async Task IProgressionSaveHost.TransitionAndResumeAsync(Action change)
        {
            if (_switching)
                return;

            _switching = true;
            try
            {
                await _driver.StopAsync();
                change();
                if (!RestoreActive())
                    throw new InvalidDataException("전환한 일정의 저장 지점을 찾지 못했습니다.");
            }
            finally { _switching = false; }
        }

        public bool CanContinue(PlaythroughSave save, string contentVersion)
        {
            if (save == null || save.ContentVersion != contentVersion ||
                !_scenario.TryGetChapter(save.ChapterId, out _) ||
                (!save.ChapterCompleted && !CanResumeScene(save.ChapterId, save.CurrentEpisodeId)))
                return false;
            _saves.ValidateRestore(save);
            return true;
        }

        public bool Resume()
        {
            if (_saves == null || _switching || HasPendingEvent || IsRunning ||
                _saves.Coordinator.PlaythroughId != null)
                return false;

            try
            {
                if (RestoreActive())
                    return true;
            }
            catch (Exception error) when (error is InvalidDataException || error is JsonException)
            {
                UnityEngine.Debug.LogWarning($"[일정] 이어하기 실패. {error.Message}");
            }
            // 실패한 저장에 다음 Begin의 결과를 덮어쓰지 않는다. 새 회차 파일은 진입 시점에 만들어진다.
            _saves.Coordinator.BeginNewPlaythrough();
            return false;
        }

        private bool RestoreActive()
        {
            var resume = _saves.Coordinator.LoadActiveResumePoint();
            if (resume == null || !_scenario.TryGetChapter(resume.ChapterId, out var chapter))
                return false;

            if (resume.ChapterCompleted)
            {
                // 이미 다음 일정까지 확정된 저장이다. 챕터를 다시 열거나 직전 보상을 재적용하지 않는다.
                _saves.Restore(resume);
                return true;
            }

            if (!CanResumeScene(resume.ChapterId, resume.EpisodeId))
                return false;

            var state = ChapterState.Restore(chapter, resume.EpisodeId, resume.Stats);
            var path = _saves.Restore(resume);
            _starting = true;
            try { _driver.Start(chapter, state, path); }
            finally { _starting = false; }
            return true;
        }
    }
}
