using System;
using System.Threading.Tasks;
using UnityEngine;

namespace Ked.Samples.UI
{
    public sealed partial class KedUIFlow
    {
        // 파생 템플릿은 None(열람·음성) 또는 CurrentScene(장면 내 되감기)도 선택할 수 있다.
        private const BacklogJumpScope PlayerBacklogJumps = BacklogJumpScope.All;
        private BacklogControls _backlog;

        private void ConfigureBacklog(IScriptLineLookup scriptLines)
        {
            _backlog = new BacklogControls(_runtime, scriptLines, CloseAllPanels, PlayerBacklogJumps)
            {
                CanJumpToPast = entry => _saves != null && _saves.CanForkFrom(entry),
                RequestPastJump = entry => _modals.Confirm(ConfirmPanel.Question.Fork, () => ForkFromBacklog(entry)),
                PastJumpHint = "되감기 버튼으로 그 대사로 돌아갑니다. 이미 지난 장면에서는 그 지점부터 새 회차가 시작됩니다.",
            };
        }

        private void OpenBacklog()
        {
            if (_game.InPreview) return;
            StopFastForward();
            PushPanel<BacklogPanel>(panel =>
            {
                Unbind(panel);
                AddCleanup(panel, _backlog.Unbind);
                _backlog.Present(panel, ClosePanel);
            });
        }

        // 편집기에서 이미 읽은 현재 장면의 줄로 이동할 때 사용한다. 툴의 GoTo와 시간 미리 보기는 별도로 유지한다.
        public Task<bool> TryJumpInCurrentSceneAsync(DialogueLogEntry entry) =>
            _backlog?.TryJumpInCurrentSceneAsync(entry) ?? Task.FromResult(false);

        private async void ForkFromBacklog(DialogueLogEntry entry)
        {
            try
            {
                await _saves.ForkFromBacklogAsync(entry, () =>
                {
                    StopFastForward();
                    CloseAllPanels();
                });
            }
            catch (Exception error)
            {
                Debug.LogException(error);
                _modals.Notice(NoticePanel.Message.ForkFailed);
            }
        }
    }
}
