namespace Ked.Samples.UI
{
    public sealed partial class KedUIFlow
    {
        private readonly PlayScreen _playScreen;
        private PlayScreenControls _controls;

        private static bool ButtonOwnsSubmit()
        {
            var selected = UnityEngine.EventSystems.EventSystem.current?.currentSelectedGameObject;
            return selected != null && selected.activeInHierarchy &&
                selected.TryGetComponent<UnityEngine.UI.Selectable>(out _) &&
                (UnityEngine.Input.GetKeyDown(UnityEngine.KeyCode.Return) ||
                 UnityEngine.Input.GetKeyDown(UnityEngine.KeyCode.Space) ||
                 UnityEngine.Input.GetKeyDown(UnityEngine.KeyCode.KeypadEnter));
        }

        private void ConfigurePlay(AdvanceInputPoller inputPoller)
        {
            _controls = new PlayScreenControls(_ui, _runtime, _playbackState, inputPoller, new float[] { 2f, 4f, 8f })
            {
                ChapterLabel = ChapterLabel,
                BlockLocalInput = () => CancelBlocked,
                IsTransitioning = () => _game.IsTransitioning || !UnityEngine.Application.isFocused ||
                    _playScreen.Options.IsShowing || _game.Letter || ButtonOwnsSubmit(),
            };
        }

        // 무대와 화면 전환, 메뉴·백로그의 목적지는 Cycle이 결정한다.
        private void OpenPlay()
        {
            if (_stage != null && !_stage.gameObject.activeSelf)
                _stage.gameObject.SetActive(true);

            bool entering = !IsPlayRoot;
            _ui.SwitchRoot<PlayScreen>(
                Presentation<PlayScreen>(),
                afterPresented: root =>
                {
                    BindView(root, ApplyBindings);
                    AddCleanup(root, _controls.Unbind);
                    _controls.Present(entering);
                },
                afterClosed: Unbind);
        }

        private void ApplyBindings(PlayScreen root)
        {
            AddBinding(root,
                r => r.BacklogClicked += OpenBacklog,
                r => r.BacklogClicked -= OpenBacklog);

            AddBinding(root,
                r => r.MenuClicked += OpenMenu,
                r => r.MenuClicked -= OpenMenu);
        }

        private string ChapterLabel() => _game.DayLabel;
    }
}
