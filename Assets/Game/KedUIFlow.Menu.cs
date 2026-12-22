namespace Ked.Samples.UI
{
    public sealed partial class KedUIFlow
    {
        private void OpenMenu()
        {
            if (_game.InPreview) { _game.FinishPreview(); return; }
            StopFastForward();
            PushPanel<SystemMenuPanel>(panel =>
            {
                BindView(panel, ApplyBindings);
                RefreshMenu(panel);
            });
        }

        private void ApplyBindings(SystemMenuPanel panel)
        {
            AddBinding(panel,
                p => p.CloseClicked += ClosePanel,
                p => p.CloseClicked -= ClosePanel);

            AddBinding(panel,
                p => p.SaveClicked += OpenSave,
                p => p.SaveClicked -= OpenSave);

            AddBinding(panel,
                p => p.LoadClicked += OpenLoad,
                p => p.LoadClicked -= OpenLoad);

            AddBinding(panel,
                p => p.SettingsClicked += OpenSettings,
                p => p.SettingsClicked -= OpenSettings);

            AddBinding(panel,
                p => p.SkipEpisodeClicked += HandleSkipEpisodeClicked,
                p => p.SkipEpisodeClicked -= HandleSkipEpisodeClicked);

            AddBinding(panel,
                p => p.TitleClicked += HandleTitleClicked,
                p => p.TitleClicked -= HandleTitleClicked);
        }

        #region Handlers

        private void HandleSkipEpisodeClicked()
        {
            _modals.Confirm(ConfirmPanel.Question.SkipEpisode, () =>
            {
                CloseAllPanels();

                if (Features.RequestSkipCurrentEpisode())
                    return;

                _modals.Notice(NoticePanel.Message.SkipUnavailable);
            });
        }

        private void HandleTitleClicked()
        {
            _modals.Confirm(ConfirmPanel.Question.ReturnToTitle, _game.ReturnHome);
        }

        #endregion

        #region Refresh

        private void RefreshMenu(SystemMenuPanel panel)
        {
            panel.Present(new SystemMenuPanel.Model
            {
                ShowContinue = true,
                ShowSave = _saves != null,
                ShowLoad = _saves != null,
                ShowSettings = true,
                ShowSkipEpisode = false,
                ShowTitle = true,
                CanSave = _saves != null && _saves.CanSave,
                CanSkipEpisode = IsRunning,
            });
        }

        #endregion
    }
}
