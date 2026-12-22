using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace Ked.Samples.UI
{
    /// <summary>플레이어에게 표시할 백로그 이동 버튼의 범위. 편집기와 재생 기능에는 적용하지 않는다.</summary>
    public enum BacklogJumpScope { None, CurrentScene, All }

    public sealed class BacklogControls : IDisposable
    {
        private readonly PresentationRuntime _runtime;
        private readonly IScriptLineLookup _script;
        private readonly Action _closeAll;
        private readonly BacklogJumpScope _playerJumps;
        private readonly List<(DialogueLogEntry Entry, Jump Target)> _rows = new();
        private enum Jump { None, Current, Past }

        private BacklogPanel _panel;
        private Action _close;
        private int _voiceSequence = -1;
        private bool _disposed;

        // 과거 장면은 두 콜백이 모두 있을 때만 요청한다. 확인 및 복원은 템플릿이 맡는다.
        public Func<DialogueLogEntry, bool> CanJumpToPast { get; set; }
        public Action<DialogueLogEntry> RequestPastJump { get; set; }
        public string PastJumpHint { get; set; }

        public BacklogControls(PresentationRuntime runtime, IScriptLineLookup script, Action closeAll,
            BacklogJumpScope playerJumps = BacklogJumpScope.CurrentScene)
        {
            _runtime = runtime ?? throw new ArgumentNullException(nameof(runtime));
            _script = script;
            _closeAll = closeAll ?? throw new ArgumentNullException(nameof(closeAll));
            _playerJumps = playerJumps;
        }

        public void Present(BacklogPanel panel, Action close)
        {
            if (_disposed)
                throw new ObjectDisposedException(nameof(BacklogControls));

            Unbind();
            RefreshVoice();
            var features = _runtime.Features;
            var entries = features.Backlogs;
            var models = new List<BacklogRow.Model>(entries.Count);
            bool hasCurrent = false, hasPast = false;
            for (int i = 0; i < entries.Count; i++)
            {
                var entry = entries[i];
                var target = PlayerTarget(entry);
                _rows.Add((entry, target));
                hasCurrent |= target == Jump.Current;
                hasPast |= target == Jump.Past;
                // 저장 기록에 없는 화자는 구운 대본에서 복원한다.
                string speaker = _script != null && _script.TryFindLine(entry.lineId, out var line)
                    ? line?.Speaker : null;
                models.Add(new BacklogRow.Model
                {
                    Speaker = speaker ?? string.Empty,
                    Text = entry.rawText,
                    CanJump = target != Jump.None,
                    HasVoice = Running && features.CanReplayVoice(entry),
                    VoicePlaying = entry.lineSequence == _voiceSequence,
                    IsCurrent = i == entries.Count - 1,
                    ShowDivider = i < entries.Count - 1,
                });
            }

            _panel = panel;
            _close = close;
            panel.CloseClicked += close;
            panel.JumpClicked += OnJump;
            panel.VoiceClicked += OnVoice;
            panel.SetHint(hasPast ? PastJumpHint ?? "이동 버튼으로 해당 대사로 돌아갑니다."
                : hasCurrent ? "되감기 버튼으로 현재 장면의 이전 대사로 돌아갑니다." : string.Empty);
            panel.Present(models);
        }

        private bool Running => !_disposed && _runtime.Host?.IsRunning == true;

        private Jump PlayerTarget(DialogueLogEntry entry)
        {
            if (!Running || _playerJumps == BacklogJumpScope.None)
                return Jump.None;
            if (_runtime.Features.CanJumpTo(entry))
                return Jump.Current;
            return _playerJumps == BacklogJumpScope.All && RequestPastJump != null
                && _runtime.Features.CanRequestPastSceneJump(entry) && CanJumpToPast?.Invoke(entry) == true
                ? Jump.Past : Jump.None;
        }

        // 목록이 열린 뒤 진행이나 복원으로 같은 칸에 다른 줄이 들어올 수 있다.
        private bool TryRow(int index, out DialogueLogEntry entry)
        {
            entry = default;
            if (!Running || index < 0 || index >= _rows.Count)
                return false;

            entry = _rows[index].Entry;
            var live = _runtime.Features.Backlogs;
            return index < live.Count && live[index].lineSequence == entry.lineSequence
                && live[index].lineId == entry.lineId;
        }

        private async void OnJump(int index)
        {
            try
            {
                if (!TryRow(index, out var entry))
                    return;

                var target = _rows[index].Target;
                if (target == Jump.None || target != PlayerTarget(entry))
                    return;

                if (target == Jump.Current)
                    await TryJumpInCurrentSceneAsync(entry);
                else
                    RequestPastJump(entry);
            }
            catch (Exception error)
            {
                Debug.LogException(error);
            }
        }

        // 편집기는 패널을 열지 않고도 호출한다. 실제 표적 검증과 시크 중 차단은 재생기가 담당한다.
        public async Task<bool> TryJumpInCurrentSceneAsync(DialogueLogEntry entry)
        {
            if (!Running || !_runtime.Features.CanJumpTo(entry) || !_runtime.Features.RequestBacklogJump(entry))
                return false;

            _closeAll();
            await _runtime.Host.RequestReplayAsync();
            return true;
        }

        private void OnVoice(int index)
        {
            if (!TryRow(index, out var entry))
                return;

            var features = _runtime.Features;
            if (!features.CanReplayVoice(entry))
                return;

            if (entry.lineSequence == _voiceSequence && features.IsVoiceReplaying)
            {
                features.StopVoiceReplay();
                _voiceSequence = -1;
            }
            else
            {
                if (!features.ReplayVoice(entry))
                    return;
                _voiceSequence = entry.lineSequence;
            }

            _panel.ShowVoicePlaying(_voiceSequence >= 0 ? index : -1);
        }

        public void RefreshVoice()
        {
            if (_voiceSequence < 0 || (Running && _runtime.Features.IsVoiceReplaying))
                return;

            _voiceSequence = -1;
            _panel?.ShowVoicePlaying(-1);
        }

        // 패널을 닫아도 다시 듣기는 이어진다. 재진입 시 순번으로 표시를 복원한다.
        public void Unbind()
        {
            if (_panel != null)
            {
                _panel.CloseClicked -= _close;
                _panel.JumpClicked -= OnJump;
                _panel.VoiceClicked -= OnVoice;
            }
            _panel = null;
            _close = null;
            _rows.Clear();
        }

        public void Dispose()
        {
            Unbind();
            _disposed = true;
        }
    }
}
