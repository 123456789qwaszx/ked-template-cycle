using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ked.Samples.UI
{
    /// <summary>
    /// 한 UIManager에 등록한 PlayScreen과 재생 런타임을 잇는다.
    /// 입력 차단은 타이틀에서도 유지하고 버튼과 줄 알림은 화면이 열려 있을 때만 받는다.
    /// </summary>
    public sealed class PlayScreenControls : IDisposable
    {
        private readonly UIManager _ui;
        private readonly PlayScreen _screen;
        private readonly PresentationRuntime _runtime;
        private readonly PlaybackRuntimeState _state;
        private readonly AdvanceInputPoller _poller;
        private readonly Func<bool> _previousBlock;
        private readonly IReadOnlyList<float> _speedChoices;
        private bool _bound;
        private bool _disposed;
        private bool _quickFolded;
        private int _uiInputFrame = -1;

        public Func<string> ChapterLabel { get; set; }
        public Func<bool> IsTransitioning { get; set; }
        public Action<float> SaveSpeed { get; set; }

        public PlayScreenControls(UIManager ui, PresentationRuntime runtime, PlaybackRuntimeState state,
            AdvanceInputPoller poller, IReadOnlyList<float> speedChoices)
        {
            _ui = ui ?? throw new ArgumentNullException(nameof(ui));
            _screen = ui.GetUI<PlayScreen>();
            if (_screen == null)
                throw new InvalidOperationException("[Ked UI] PlayScreen을 먼저 등록해야 합니다.");

            _runtime = runtime ?? throw new ArgumentNullException(nameof(runtime));
            _state = state ?? throw new ArgumentNullException(nameof(state));
            _speedChoices = speedChoices ?? throw new ArgumentNullException(nameof(speedChoices));
            _poller = poller;
            if (_poller != null)
            {
                _previousBlock = _poller.InputBlocked;
                _poller.InputBlocked = IsInputBlocked;
            }
        }

        // 툴 시크는 현재 UI 상태만 본다. 폴러의 한 프레임 유예는 키 입력에만 적용한다.
        public Func<bool> BlockLocalInput { get; set; }
        public bool UiOwnsInput => _ui.CurrentRoot != _screen || _ui.HasPanel ||
                                   _screen.IsHudHidden || IsTransitioning?.Invoke() == true;

        private bool IsInputBlocked()
        {
            if (UiOwnsInput || BlockLocalInput?.Invoke() == true || _previousBlock?.Invoke() == true)
                _uiInputFrame = Time.frameCount;

            // 메뉴를 닫은 Enter와 타이틀에서 누른 Space가 대사까지 넘기지 않게 한다.
            return _uiInputFrame >= Time.frameCount - 1;
        }

        /// <summary>Root 표시 직후 호출. 같은 화면에 재진입하는 되감기·장면 전환은 HUD 상태를 보존한다.</summary>
        public void Present(bool entering)
        {
            if (_disposed)
                throw new ObjectDisposedException(nameof(PlayScreenControls));

            if (!_bound)
            {
                _screen.AdvanceClicked += Advance;
                _screen.AutoClicked += ToggleAuto;
                _screen.SpeedClicked += CycleSpeed;
                _screen.RollbackClicked += Rollback;
                _screen.HideClicked += HideHud;
                _screen.RestoreClicked += RestoreHud;
                _screen.FoldClicked += ToggleFold;
                if (_runtime.LineFlow != null)
                    _runtime.LineFlow.LineDisplayed += OnLineDisplayed;
                _bound = true;
            }

            if (entering)
                RestoreHud();
            _screen.SetQuickFolded(_quickFolded);
            _screen.SetChapterLabel(ChapterLabel?.Invoke());
        }

        public void Unbind()
        {
            if (!_bound)
                return;

            _screen.AdvanceClicked -= Advance;
            _screen.AutoClicked -= ToggleAuto;
            _screen.SpeedClicked -= CycleSpeed;
            _screen.RollbackClicked -= Rollback;
            _screen.HideClicked -= HideHud;
            _screen.RestoreClicked -= RestoreHud;
            _screen.FoldClicked -= ToggleFold;
            if (_runtime.LineFlow != null)
                _runtime.LineFlow.LineDisplayed -= OnLineDisplayed;
            _bound = false;
        }

        public void Dispose()
        {
            if (_disposed)
                return;

            Unbind();
            if (_poller != null && _poller.InputBlocked == IsInputBlocked)
                _poller.InputBlocked = _previousBlock;
            _disposed = true;
        }

        private void Advance() => _runtime.AdvanceDispatcher?.DispatchAdvance();
        private void ToggleAuto() => _runtime.Features?.ToggleAuto();
        private void HideHud() => _screen.SetHudHidden(true);
        public void RestoreHud() => _screen.SetHudHidden(false);

        private void ToggleFold()
        {
            _quickFolded = !_quickFolded;
            _screen.SetQuickFolded(_quickFolded);
        }

        // 끔 → 첫 배속 → … → 마지막 배속 → 끔. 끌 때 마지막 설정값은 유지한다.
        private void CycleSpeed()
        {
            var features = _runtime.Features;
            if (features == null || _speedChoices.Count == 0)
                return;

            bool on = _state.IsSpeedUpMode;
            int next = 0;
            if (on)
            {
                float current = _state.PlaybackSettings.speedupModeMultiplier;
                for (int i = 0; i < _speedChoices.Count; i++)
                {
                    if (_speedChoices[i] != current)
                        continue;
                    next = i + 1;
                    break;
                }
            }

            if (next == _speedChoices.Count)
            {
                features.ToggleSpeedUpMode();
                return;
            }

            float multiplier = _speedChoices[next];
            SaveSpeed?.Invoke(multiplier);
            features.SetSpeedUpMultiplier(multiplier);
            if (!on)
                features.ToggleSpeedUpMode();
        }

        private async void Rollback()
        {
            try
            {
                // 실행 중인 호스트가 없으면 시크 표적도 남기지 않는다.
                IPlaybackHost host = _runtime.Host;
                if (host?.IsRunning == true && _runtime.Features.RequestRollbackOneStep())
                    await host.RequestReplayAsync();
            }
            catch (Exception error)
            {
                Debug.LogException(error);
            }
        }

        private void OnLineDisplayed()
        {
            _screen.SetNextMarkerVisible(true);
            _screen.SetChapterLabel(ChapterLabel?.Invoke());
        }

        // 키보드로 바뀐 자동·배속 상태도 버튼에 반영한다.
        public void RefreshModes()
        {
            if (_bound && _ui.CurrentRoot == _screen)
                _screen.SetModes(_state.IsAutoMode, _state.IsSpeedUpMode, _state.PlaybackSettings.speedupModeMultiplier);
        }
    }
}
