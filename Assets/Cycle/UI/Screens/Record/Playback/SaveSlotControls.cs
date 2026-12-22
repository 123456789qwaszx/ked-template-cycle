using System;
using UnityEngine;

namespace Ked.Samples.UI
{
    // 템플릿은 열 탭과 회차 전환 시 닫을 화면을 정한다. 슬롯 선택은 표시 번호 대신 ID로 고정한다.
    public sealed class SaveSlotControls : IDisposable
    {
        private readonly ISaveSlots _slots;
        private readonly ModalControls _modals;
        private readonly Action _onTransition;
        private readonly SaveSlotsState _state = new();
        private SaveSlotsPage _page;
        private bool _busy;
        private bool _disposed;
        private int _binding;

        public SaveSlotControls(ISaveSlots slots, ModalControls modals, Action onTransition)
        {
            _slots = slots ?? throw new ArgumentNullException(nameof(slots));
            _modals = modals ?? throw new ArgumentNullException(nameof(modals));
            _onTransition = onTransition ?? throw new ArgumentNullException(nameof(onTransition));
        }

        public void Present(SaveSlotsPage page, bool save)
        {
            if (_disposed)
                throw new ObjectDisposedException(nameof(SaveSlotControls));

            Unbind();
            bool readable = _slots.TryReadSlots(out var entries);
            _state.Open(save, entries, readable, _slots.CanLoad);
            _page = page;
            page.PreviousClicked += Previous;
            page.NextClicked += Next;
            page.CardClicked += Select;
            Refresh(true);
        }

        private void Previous() => Turn(-1);
        private void Next() => Turn(1);

        private void Turn(int delta)
        {
            if (!_busy && _state.TurnPage(delta))
                Refresh(false);
        }

        private void Refresh(bool focus)
        {
            var model = _state.ToModel(focus);
            if (_busy)
            {
                model.CanNext = model.CanPrevious = false;
                foreach (var card in model.Cards)
                    card.Selectable = false;
            }
            _page.Present(model);
        }

        private void Select(int index)
        {
            if (_busy || !_state.Select(index))
                return;

            Refresh(false);
            bool save = _state.SaveMode;
            if (save && !_slots.CanSave)
            {
                _modals.Notice(NoticePanel.Message.SaveFailed);
                return;
            }

            string id = _state.SelectedEntry?.Id;
            int binding = _binding;
            var question = !save ? ConfirmPanel.Question.Load
                : _state.SelectedIsNewSlot ? ConfirmPanel.Question.Save : ConfirmPanel.Question.Overwrite;

            _modals.Confirm(question, () =>
            {
                // 확인창이 열려 있는 동안 탭을 교체하거나 닫은 경우 이전 요청을 실행하지 않는다.
                if (_busy || binding != _binding)
                    return;
                if (save)
                    Save(id);
                else
                    Load(id, binding);
            }, _state.SelectedNumber);
        }

        private void Save(string id)
        {
            bool saved = false;
            try
            {
                saved = _slots.CanSave && (id == null ? _slots.TryCreate() : _slots.CanLoad(id) && _slots.TryOverwrite(id));
            }
            catch (Exception error)
            {
                Debug.LogException(error);
            }

            bool readable = _slots.TryReadSlots(out var entries);
            _state.Reload(entries, readable);
            if (saved && readable)
                _state.SelectLatest();
            else
                _state.ClampSelection();

            Refresh(true);
            _modals.Notice(saved ? NoticePanel.Message.Saved : NoticePanel.Message.SaveFailed, saved ? 1 : 0);
        }

        private async void Load(string id, int binding)
        {
            _busy = true;
            Refresh(false);
            bool loaded = false;
            try
            {
                loaded = await _slots.LoadAsync(id, () =>
                {
                    if (!_disposed)
                        _onTransition();
                });
            }
            catch (Exception error)
            {
                Debug.LogException(error);
            }
            finally
            {
                _busy = false;
            }

            if (_page == null)
                return;

            if (!loaded && binding == _binding)
            {
                _state.ForgetLoadable(id);
                Refresh(true);
                _modals.Notice(NoticePanel.Message.LoadFailed);
            }
            else
                Refresh(false);
        }

        public void Unbind()
        {
            _binding++;
            if (_page != null)
            {
                _page.PreviousClicked -= Previous;
                _page.NextClicked -= Next;
                _page.CardClicked -= Select;
            }
            _page = null;
        }

        public void Dispose()
        {
            Unbind();
            _disposed = true;
        }
    }
}
