using System.Collections.Generic;
using System.Threading;
using TMPro;
using UnityEngine;

namespace Ked.Samples.UI
{
    /// <summary>
    /// 본체의 쌓이는 글 계약(IPresentationStackView)을 재생 화면의 쌓이는 글(PlayStackPanel) 위에 구현한다.
    /// 화면 묶음과 재생 계약은 이 템플릿의 Playback에서 연결한다.
    /// 앞 줄들(덩이)은 본체가 줄마다 넘긴다 — 여기서 모으지 않는다.
    /// </summary>
    internal sealed class KedStackView : IPresentationStackView
    {
        private readonly PlayStackPanel _panel;

        public KedStackView(PlayStackPanel panel)
        {
            _panel = panel;
        }

        public TMP_Text GetLineText() => _panel.Line;

        public void Render(IReadOnlyList<string> previous, string current) => _panel.Render(previous, current);

        public void SetVisibleImmediate(bool visible) => _panel.SetVisibleImmediate(visible);

        public void PrepareHidden() => _panel.PrepareHidden();

        public async Awaitable FadeInAsync(float duration, CancellationToken token)
        {
            if (token.IsCancellationRequested)
                return;

            _panel.PrepareHidden();

            await KedUIUtil.FadeAlphaAsync(_panel.Group, 0f, 1f, duration, token);

            if (token.IsCancellationRequested)
                return;

            _panel.SetShown(true);
        }

        public async Awaitable FadeOutAsync(float duration, CancellationToken token)
        {
            if (token.IsCancellationRequested)
                return;

            await KedUIUtil.FadeAlphaAsync(_panel.Group, _panel.Group.alpha, 0f, duration, token);

            if (token.IsCancellationRequested)
                return;

            _panel.SetShown(false);
        }
    }
}
