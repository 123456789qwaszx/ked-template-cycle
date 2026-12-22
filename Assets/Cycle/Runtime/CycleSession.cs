using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Ked.Progression;

namespace Ked.Template.Cycle
{
    public enum ChapterStatus { Idle, Playing, Interrupted, Committed }

    // 게임 진행 전용. 미리보기는 이 세션에 연결하지 않는다.
    public sealed partial class CycleSession : IProgressionSaveHost, IGameSaveState
    {
        private readonly ScenarioDefinition _scenario;
        private readonly ProgressionDriver _driver;
        private ScheduleRow _active;
        private ChapterState _committed;
        private bool _starting;
        public CycleFlow Flow { get; }
        public ScheduleRow ActiveEvent => _active;
        public ChapterState CurrentState => _driver.CurrentState;
        public bool IsSwitching => _switching;
        public bool IsRunning => _starting || _driver.IsRunning;
        public bool HasPendingEvent => _active != null;

        public CycleSession(ScenarioDefinition scenario, IEnumerable<ScheduleRow> schedule, int lastDay,
            PlaybackUnit unit, IChapterOptionsView options, IScenePersistence persistence, IProgressionLog log = null)
        {
            _scenario = scenario;
            Flow = new CycleFlow(schedule, scenario, lastDay);
            _driver = new ProgressionDriver(new SceneRunner(unit, options, persistence, OnCommitted), log);
        }

        public string Begin(string place = null)
        {
            if (_switching || HasPendingEvent || IsRunning)
                throw new InvalidOperationException("이전 이벤트의 완료 처리가 남았습니다.");
            var row = Flow.Select(place);
            if (!_scenario.TryGetChapter(row.ChapterId, out var chapter))
                throw new InvalidOperationException(row.ChapterId);
            if (_saves != null && _saves.Coordinator.PlaythroughId == null)
                _saves.Coordinator.BeginNewPlaythrough();
            _active = row;
            _starting = true;
            try { _driver.Start(chapter, chapter.CreateEntryState()); }
            catch { _active = null; throw; }
            finally { _starting = false; }
            return row.Id;
        }

        private void OnCommitted(ChapterDefinition chapter, EpisodeNode last, ChapterState state)
        {
            if (_active?.ChapterId != chapter.ChapterId || _committed != null)
                throw new InvalidOperationException("현재 이벤트와 완료 결과가 일치하지 않습니다.");
            _committed = state;
        }

        // Unity의 Update에서 실행 종료를 확인한 뒤 결과를 한 번만 소비한다.
        public ChapterStatus Poll()
        {
            if (_switching || IsRunning) return ChapterStatus.Playing;
            if (!HasPendingEvent) return ChapterStatus.Idle;
            var row = _active;
            var state = _committed;
            _active = null;
            _committed = null;
            if (state == null) return ChapterStatus.Interrupted;
            Flow.Commit(row, state);
            return ChapterStatus.Committed;
        }

        public Task RequestReplayAsync() => _driver.RequestReplayAsync();
        public Task ExitAsync() => _driver.StopAsync();
    }
}
