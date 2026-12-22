namespace Ked.Samples.UI
{
    public sealed partial class KedUIFlow
    {
        private SaveSlotControls _slotControls;
        private RecordPanel.Tab _recordTab;
        public void BindSlots(ManualSaveFlow slots)
        {
            _slotControls?.Dispose();
            _saves = slots;
            _slotControls = new SaveSlotControls(_saves, _modals, () =>
            {
                _game.Loaded();
                StopFastForward();
                CloseAllPanels();
            });
        }

        private void OpenSave() => OpenRecord(RecordPanel.Tab.Save);
        internal void OpenLoad() => OpenRecord(RecordPanel.Tab.Load);

        private void OpenRecord(RecordPanel.Tab tab)
        {
            PushPanel<RecordPanel>(panel =>
            {
                BindView(panel, ApplyBindings);

                panel.SetTabAvailable(RecordPanel.Tab.Save, CanUseRecordTab(RecordPanel.Tab.Save));
                panel.SetTabAvailable(RecordPanel.Tab.Load, CanUseRecordTab(RecordPanel.Tab.Load));
                panel.SetTabAvailable(RecordPanel.Tab.Tips, false);
                panel.SetTabAvailable(RecordPanel.Tab.Characters, false);
                SelectRecordTab(CanUseRecordTab(tab) ? tab : RecordPanel.Tab.Load);
            });
        }

        // 지금 탭의 Page를 열고 그린다. 이미 열린 Page면 다시 그리기만 한다.
        private void ShowRecordPage()
        {
            RecordPanel owner = _ui.GetUI<RecordPanel>();

            switch (_recordTab)
            {
                case RecordPanel.Tab.Save:
                    _ui.SwitchPage<SavePage>(
                        owner,
                        Presentation<SavePage>(),
                        afterPresented: page => { _slotControls.Present(page, save: true); _screen.StylePanel(page); },
                        afterClosed: _ => _slotControls.Unbind());
                    break;
                case RecordPanel.Tab.Load:
                    _ui.SwitchPage<LoadPage>(
                        owner,
                        Presentation<LoadPage>(),
                        afterPresented: page => { _slotControls.Present(page, save: false); _screen.StylePanel(page); },
                        afterClosed: _ => _slotControls.Unbind());
                    break;
            }
        }

        private void ApplyBindings(RecordPanel panel)
        {
            AddBinding(panel,
                p => p.BackClicked += ClosePanel,
                p => p.BackClicked -= ClosePanel);

            AddBinding(panel,
                p => p.TabClicked += SelectRecordTab,
                p => p.TabClicked -= SelectRecordTab);
        }

        private void SelectRecordTab(RecordPanel.Tab tab)
        {
            if (!CanUseRecordTab(tab)) return;
            _recordTab = tab;
            _ui.GetUI<RecordPanel>().SetSelectedTab(tab);
            ShowRecordPage();
        }

        private bool CanUseRecordTab(RecordPanel.Tab tab) => _saves != null && !_game.InPreview &&
            (tab == RecordPanel.Tab.Load || (tab == RecordPanel.Tab.Save && _saves.CanSave));
    }
}
