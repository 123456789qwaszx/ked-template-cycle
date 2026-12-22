using System;
using System.Collections.Generic;
using Ked.Progression;
using UnityEngine;

namespace Ked.Samples.UI
{
    // 화면 이벤트를 재생 · 호스트에 잇는다. 화면 전환 · 스택 · 포커스 되돌리기 · Root 막기는 UIManager(UIPF)가 한다.
    public sealed partial class KedUIFlow : IPresentationView, IDisposable
    {
        private readonly UIManager _ui;
        private readonly Func<Type, UIPresentationSpec> _presentationOf;
        private readonly Localizer _texts;
        private readonly ModalControls _modals;

        // 재생 쪽 — 조립 결과 · 재생 모드 · 씬 부품(타자기 · 오디오 · 무대).
        private PresentationRuntime _runtime;
        private PlaybackRuntimeState _playbackState;
        private EllipsisBreathTypewriter _typewriter;
        private AudioSystem _audio;
        private PresentationUIRoot _stage;

        private bool _configured;
        private UIBase _styledPanel;
        private CycleBootstrap _game;
        private ManualSaveFlow _saves;
        private CycleScreen _screen;
        private bool _atTitle;
        private bool _home;
        public bool HomeVisible => _home && _ui.CurrentRoot is CycleScreen && !_ui.HasPanel;
        public bool CanSeek => !_ui.HasPanel && IsPlayRoot && !_playScreen.IsHudHidden;
        public void Connect(CycleBootstrap game)
        {
            _game = game;
            _screen = _ui.GetUI<CycleScreen>();
        }

        public KedUIFlow(
            UIManager ui,
            Localizer texts,
            Func<Type, UIPresentationSpec> presentationOf)
        {
            _ui = ui;
            _texts = texts;
            _presentationOf = presentationOf;
            _playScreen = ui.GetUI<PlayScreen>();
            _modals = new ModalControls(ui, presentationOf, Unbind);
        }

        public void Configure(
            PresentationRuntime runtime,
            PlaybackRuntimeState playbackState,
            AdvanceInputPoller inputPoller,
            EllipsisBreathTypewriter typewriter,
            AudioSystem audio,
            IScriptLineLookup scriptLines,
            PresentationUIRoot stage)
        {
            if (_configured)
                throw new InvalidOperationException("[Ked UI] 흐름은 한 번만 잇는다.");

            _runtime = runtime;
            _playbackState = playbackState;
            _typewriter = typewriter;
            _audio = audio;
            _stage = stage;
            _ui.GetUI<CycleSettings>().Configure(_screen, _typewriter, _audio, _playbackState);
            ConfigurePlay(inputPoller);
            ConfigureBacklog(scriptLines);

            _configured = true;
        }

        // 이벤트가 없는 재생 상태(퀵메뉴 켜짐 · 다시 듣기 보이스)를 화면에 맞춘다.
        private void RefreshPlaybackState()
        {
            if (!_configured)
                return;

            _controls.RefreshModes();
            _backlog.RefreshVoice();
        }

        public void BeforeSwitch()
        {
            StopFastForward();
            CloseAllPanels();
        }

        private void Page(Action<CycleScreen> draw)
        {
            BeforeSwitch();
            _home = false;
            _atTitle = false;
            _ui.SwitchRoot<CycleScreen>(Presentation<CycleScreen>(), root =>
            {
                root.ResetPage();
                draw(root);
            }, Unbind);
        }

        public void Home(bool resume, string warning)
        {
            _audio.Bgm?.Hold();
            _audio.Bgm?.Release();
            void Start()
            {
                if (resume || warning != null) _modals.Confirm(ConfirmPanel.Question.NewGame, _game.NewGame);
                else _game.NewGame();
            }
            Page(page => page.Title(Start, resume ? _game.Continue : null, OpenLoad, OpenSettings, warning));
            _home = true;
            _atTitle = true;
        }

        public void Map(int day) => Page(page => page.Map(day, _game.Visit, OpenLoad, OpenMenu));
        public void Ending(bool together)
        {
            Page(page => page.Ending(together, _game.ReturnHome));
            _atTitle = true;
        }
        public void Problem(string reason, Action retry, Action close)
        {
            Page(page => page.Problem(reason, retry, close));
            _atTitle = true;
        }
        public void GoToPresentationView() { _home = false; _atTitle = false; OpenPlay(); }
        private int _lastBlockedFrame;
        public void SyncPlaybackState()
        {
            RefreshPlaybackState();
            if (!_configured || !Application.isFocused || _game.IsTransitioning) return;
            if (_controls.UiOwnsInput) _lastBlockedFrame = Time.frameCount;
            var system = UnityEngine.EventSystems.EventSystem.current;
            var selected = system?.currentSelectedGameObject;
            // 기본 InputSystem의 Submit은 Enter다. Space는 선택 항목과 대사 중 한 곳에만 보낸다.
            if (selected != null && selected.activeInHierarchy)
            {
                if (Input.GetKeyDown(KeyCode.Space) && !Input.GetKeyDown(KeyCode.Return) &&
                    selected.TryGetComponent<UnityEngine.UI.Selectable>(out var button) && button.IsInteractable())
                    UnityEngine.EventSystems.ExecuteEvents.Execute(selected, new UnityEngine.EventSystems.BaseEventData(system),
                        UnityEngine.EventSystems.ExecuteEvents.submitHandler);
                return;
            }
            if (IsPlayRoot && !_controls.UiOwnsInput && Time.frameCount > _lastBlockedFrame + 1 &&
                !Input.GetKeyDown(KeyCode.Space) && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)))
                _runtime.AdvanceDispatcher.DispatchAdvance();
        }
        public void OnCancelPressed()
        {
            if (_game != null && !_game.IsTransitioning) HandleCancel();
        }

        private void OpenSettings()
        {
            StopFastForward();
            PushPanel<CycleSettings>(p => p.Edit(ClosePanel));
        }

        private Ked.ProjectUI.ProjectDialogueView _design;
        public int InitialRapport => _design?.InitialRapport ?? 0;
        public void WatchDialogue(string project, bool live)
        {
            _design ??= new Ked.ProjectUI.ProjectDialogueView(() => _playScreen.Dialogue,
                () => IsPlayRoot && !_ui.HasPanel && !_playScreen.IsHudHidden && !_game.IsTransitioning && !_game.Letter,
                schedule: true);
            _design.WatchDialogue(project, live);
        }

        public void DialogueRendered(object context, TMPro.TMP_Text line) => _design?.DialogueRendered(context, line);
        public Newtonsoft.Json.Linq.JObject DialogueReport(object context) => _design?.DialogueReport(context);

        public void RefreshSkin()
        {
            if (!_configured) return;
            _design?.PollDialogue();
            if (_styledPanel != _ui.TopPanel)
            {
                _styledPanel = _ui.TopPanel;
                if (_styledPanel != null && _styledPanel is not CycleSettings) _screen.StylePanel(_styledPanel);
            }
            if (IsPlayRoot)
            {
                _screen.StylePlay(_playScreen, _game.Letter, _game.DayLabel, _runtime, _game.InPreview);
                if (_playScreen.TryGetRect("ChapterTag", out var tag) && tag != null)
                {
                    float top = _design?.DateTop ?? 40;
                    if (tag.anchoredPosition.y != -top) tag.anchoredPosition = new Vector2(tag.anchoredPosition.x, -top);
                }
                if (_playScreen.Options.IsShowing || _ui.HasPanel || !Application.isFocused)
                    StopFastForward();
            }
        }

        #region 호스트

        private PlaybackFeatureController Features => _runtime?.Features;

        private bool IsRunning => _runtime?.Host?.IsRunning == true;

        private bool IsPlayRoot => _ui.CurrentRoot == _playScreen;

        // 빨리 넘기기는 버튼으로 켜면(Ctrl과 달리) 스스로 꺼지지 않는다. 회차를 떠나거나 바꿀 때 끈다 —
        // 그러지 않으면 다음 회차의 첫 줄부터 넘어간다. 자동 진행도 선택지와 메뉴 앞에서 멈춘다.
        private void StopFastForward()
        {
            if (_playbackState == null) return;
            if (_playbackState.IsAutoMode) Features.ToggleAuto();
            if (_playbackState.IsSpeedUpMode) Features.EndSpeedUpMode();
            if (_playbackState.IsRapidSkipMode)
                Features.EndRapidSkip();
        }

        private string Text(string key) => KedUIUtil.Text(_texts, key);

        #endregion

        #region 화면 — UIManager를 부른다

        private UIPresentationSpec Presentation<T>() => _presentationOf(typeof(T));

        // 기존 패널로 되돌아가며 사라지는 창도 일반 닫기와 같은 경로로 정리한다.
        private void PushPanel<T>(Action<T> presented) where T : UIBase, IUIPanel =>
            _ui.PushPanel<T>(Presentation<T>(), panel =>
            {
                presented(panel);
                if (panel is not CycleSettings) _screen.StylePanel(panel);
            }, afterClosed: _modals.OnPanelClosed);

        private void ClosePanel() => _ui.PopPanel(_modals.OnPanelClosed);

        private void CloseAllPanels() => _ui.PopAllPanels(_modals.OnPanelClosed);

        private void HandleCancel()
        {
            if (_modals.TryCancel()) return;
            if (_ui.TopPanel is CycleSettings settings) settings.Cancel();
            else if (_ui.HasPanel) ClosePanel();
            else if (IsPlayRoot && _playScreen.IsHudHidden) _controls.RestoreHud();
            else if (_game.InPreview) _game.FinishPreview();
            else if (!_atTitle) OpenMenu();
        }

        #endregion

        #region UIContext

        private readonly Dictionary<UIBase, List<Action>> _cleanupByOwner = new();

        private void BindView<T>(T owner, Action<T> apply)
            where T : UIBase
        {
            Unbind(owner);
            apply(owner);
        }

        private void AddBinding<T>(T owner, Action<T> attach, Action<T> detach)
            where T : UIBase
        {
            attach(owner);
            AddCleanup(owner, () => detach(owner));
        }

        private void AddCleanup(UIBase owner, Action cleanup)
        {
            if (!_cleanupByOwner.TryGetValue(owner, out List<Action> cleanups))
            {
                cleanups = new List<Action>();
                _cleanupByOwner[owner] = cleanups;
            }

            cleanups.Add(cleanup);
        }

        private void Unbind(UIBase owner)
        {
            if (!_cleanupByOwner.TryGetValue(owner, out List<Action> cleanups))
                return;

            RunCleanups(cleanups);
            _cleanupByOwner.Remove(owner);
        }

        private void UnbindAll()
        {
            foreach (var kv in _cleanupByOwner)
                RunCleanups(kv.Value);

            _cleanupByOwner.Clear();
        }

        private static void RunCleanups(List<Action> cleanups)
        {
            for (int i = cleanups.Count - 1; i >= 0; i--)
                cleanups[i]?.Invoke();
        }

        public void Dispose()
        {
            _design?.Dispose();
            _slotControls?.Dispose();
            _modals.Dispose();
            UnbindAll();
            _backlog?.Dispose();
            _controls?.Dispose();
        }

        #endregion
    }
}
