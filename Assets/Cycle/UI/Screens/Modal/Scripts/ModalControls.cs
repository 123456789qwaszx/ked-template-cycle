using System;

namespace Ked.Samples.UI
{
    /// <summary>
    /// UIManager 하나에서 확인창과 안내창의 수명을 관리한다.
    /// 문구와 수락 후 실행할 작업은 호출하는 템플릿이 고른다.
    /// </summary>
    public sealed class ModalControls : IDisposable
    {
        private readonly UIManager _ui;
        private readonly Func<Type, UIPresentationSpec> _presentationOf;
        private readonly Action<UIBase> _onOtherClosed;
        private ConfirmPanel _confirm;
        private NoticePanel _notice;
        private Action _onAccept;
        private bool _disposed;

        public ModalControls(UIManager ui, Func<Type, UIPresentationSpec> presentationOf,
            Action<UIBase> onOtherClosed = null)
        {
            _ui = ui ?? throw new ArgumentNullException(nameof(ui));
            _presentationOf = presentationOf ?? throw new ArgumentNullException(nameof(presentationOf));
            _onOtherClosed = onOtherClosed;
        }

        public void Confirm(ConfirmPanel.Question question, Action onAccept, int slotNumber = 0)
        {
            if (_disposed)
                throw new ObjectDisposedException(nameof(ModalControls));
            if (onAccept == null)
                throw new ArgumentNullException(nameof(onAccept));

            _ui.PushPanel<ConfirmPanel>(_presentationOf(typeof(ConfirmPanel)), panel =>
            {
                // 같은 창을 다시 요청하면 UIPF는 기존 인스턴스를 재사용한다.
                DetachConfirm();
                _confirm = panel;
                _onAccept = onAccept;
                panel.Resolved += ResolveConfirm;
                panel.Present(new ConfirmPanel.Model { Question = question, SlotNumber = slotNumber });
            }, afterClosed: OnPanelClosed);
        }

        public void Notice(NoticePanel.Message message, int slotNumber = 0)
        {
            if (_disposed)
                throw new ObjectDisposedException(nameof(ModalControls));

            _ui.PushPanel<NoticePanel>(_presentationOf(typeof(NoticePanel)), panel =>
            {
                DetachNotice();
                _notice = panel;
                panel.Resolved += ResolveNotice;
                panel.Present(new NoticePanel.Model { Message = message, SlotNumber = slotNumber });
            }, afterClosed: OnPanelClosed);
        }

        /// <summary>Esc는 맨 위 모달 하나만 취소한다. 다른 화면의 Esc는 템플릿이 처리한다.</summary>
        public bool TryCancel()
        {
            if (_confirm != null && _ui.TopPanel == _confirm)
                ResolveConfirm(false);
            else if (_notice != null && _ui.TopPanel == _notice)
                ResolveNotice();
            else
                return false;

            return true;
        }

        private void ResolveConfirm(bool accepted)
        {
            if (_confirm == null || _ui.TopPanel != _confirm)
                return;

            // 콜백이 같은 확인창을 다시 열 수 있다. 먼저 구독을 끊고 포커스 복원까지 마친다.
            Action accept = _onAccept;
            DetachConfirm();
            _ui.PopPanel();
            if (accepted)
                accept();
        }

        private void ResolveNotice()
        {
            if (_notice == null || _ui.TopPanel != _notice)
                return;

            DetachNotice();
            _ui.PopPanel();
        }

        /// <summary>외부 닫기, 전체 닫기, 기존 패널로 복귀할 때 UIPF의 afterClosed에 전달한다.</summary>
        public void OnPanelClosed(UIBase panel)
        {
            if (panel == _confirm)
                DetachConfirm();
            else if (panel == _notice)
                DetachNotice();
            else
                _onOtherClosed?.Invoke(panel);
        }

        private void DetachConfirm()
        {
            if (_confirm != null)
                _confirm.Resolved -= ResolveConfirm;
            _confirm = null;
            _onAccept = null;
        }

        private void DetachNotice()
        {
            if (_notice != null)
                _notice.Resolved -= ResolveNotice;
            _notice = null;
        }

        public void Dispose()
        {
            _disposed = true;
            DetachConfirm();
            DetachNotice();
        }
    }
}
