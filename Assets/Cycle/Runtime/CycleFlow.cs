using System;
using System.Collections.Generic;
using System.Linq;
using Ked.Progression;

namespace Ked.Template.Cycle
{
    public sealed class ScheduleRow
    {
        public string Id, Slot, Place, Requires, Mode, ChapterId;
        public int First, Last, Minimum, Priority;
    }

    // 한 회차에서 공유하는 데이터. ChapterState는 매번 별도로 시작한다.
    public sealed partial class CycleFlow
    {
        private readonly ScheduleRow[] _rows;
        private readonly HashSet<string> _completed = new();
        private readonly int _lastDay;
        public int Day { get; private set; } = 1;
        public string Slot { get; private set; } = "morning";
        public int Rapport { get; private set; }
        public string Ending { get; private set; }
        public bool Done => Ending != null;

        public static void ValidateSchedule(IEnumerable<ScheduleRow> rows, ScenarioDefinition scenario, int lastDay)
            => _ = new CycleFlow(rows, scenario, lastDay);

        internal CycleFlow(IEnumerable<ScheduleRow> rows, ScenarioDefinition scenario, int lastDay, int initialRapport = 0)
        {
            if (initialRapport < 0 || initialRapport > 2) throw new ArgumentOutOfRangeException(nameof(initialRapport));
            Rapport = initialRapport;
            _rows = rows.ToArray();
            _lastDay = lastDay > 0 ? lastDay : throw new ArgumentOutOfRangeException(nameof(lastDay));
            var ids = new HashSet<string>();
            foreach (var row in _rows)
            {
                if (string.IsNullOrWhiteSpace(row.Id) || !ids.Add(row.Id) ||
                    !scenario.TryGetChapter(row.ChapterId, out _) ||
                    row.First < 1 || row.First > row.Last || row.Last > lastDay ||
                    (row.Mode != "once" && row.Mode != "repeat") ||
                    (row.Slot != "morning" && row.Slot != "free" && row.Slot != "evening" && row.Slot != "ending") ||
                    (row.Slot == "free") != !string.IsNullOrWhiteSpace(row.Place))
                    throw new ArgumentException($"일정 행 오류 {row.Id}");
            }
            foreach (var row in _rows)
                if (!string.IsNullOrEmpty(row.Requires) && !ids.Contains(row.Requires))
                    throw new ArgumentException($"선행 이벤트 누락 {row.Requires}");
            SkipEmptySlots();
        }

        private ScheduleRow Find(string place)
        {
            var matches = _rows.Where(r => r.Slot == Slot && r.Place == place &&
                r.First <= Day && Day <= r.Last && Rapport >= r.Minimum &&
                (string.IsNullOrEmpty(r.Requires) || _completed.Contains(r.Requires)) &&
                (r.Mode == "repeat" || !_completed.Contains(r.Id)))
                .OrderByDescending(r => r.Priority).Take(2).ToArray();
            if (matches.Length == 2 && matches[0].Priority == matches[1].Priority)
                throw new InvalidOperationException($"우선순위 충돌 {matches[0].Id}, {matches[1].Id}");
            return matches.FirstOrDefault();
        }

        internal ScheduleRow Select(string place)
        {
            if (Done || (Slot == "free") != (place != null))
                throw new InvalidOperationException("현재 시간대의 입력을 확인하세요.");
            return Find(place) ?? throw new InvalidOperationException($"일정 누락 {Day} {Slot} {place}");
        }

        internal void Commit(ScheduleRow row, ChapterState state)
        {
            state.Stats.TryGetValue("rapport_gain", out int gain);
            Rapport += gain;
            _completed.Add(row.Id);
            if (Slot == "ending")
            {
                Ending = row.Id;
                return;
            }
            Advance();
            SkipEmptySlots();
        }

        private void SkipEmptySlots()
        {
            while ((Slot == "morning" || Slot == "evening") && Find(null) == null)
                Advance();
        }

        private void Advance()
        {
            if (Slot == "morning") Slot = "free";
            else if (Slot == "free") Slot = "evening";
            else if (Day == _lastDay) Slot = "ending";
            else { Day++; Slot = "morning"; }
        }
    }
}
