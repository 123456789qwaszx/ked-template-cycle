using System.Collections.Generic;
using System.Threading;
using UnityEngine;

namespace Ked.Samples.UI
{
    /// <summary>
    /// 본체의 메신저 계약(IPresentationMessengerView)을 재생 화면의 메신저 패널(PlayMessengerPanel) 위에 구현한다.
    /// 화면 묶음과 재생 계약은 이 템플릿의 Playback에서 연결한다.
    /// 말풍선 목록(MessengerEntry)을 화면 묶음의 꼴로 옮겨 넘길 뿐이다 — 목록은 본체가 줄마다 덩이에서 풀어 넘긴다.
    /// 입력 표시(점 셋)는 패널이 새 말풍선 앞에 스스로 보인다 — 길이는 줄 태그(#msg_typing)나 기본값.
    /// </summary>
    internal sealed class KedMessengerView : IPresentationMessengerView
    {
        private readonly PlayMessengerPanel _panel;
        private readonly List<PlayMessengerBubble> _bubbles = new();

        public KedMessengerView(PlayMessengerPanel panel)
        {
            _panel = panel;
        }

        public void Render(MessengerHeader header, IReadOnlyList<MessengerEntry> entries, bool animateLast)
        {
            _bubbles.Clear();

            for (int i = 0; i < entries.Count; i++)
            {
                MessengerEntry entry = entries[i];

                _bubbles.Add(new PlayMessengerBubble
                {
                    speaker = entry.Speaker,
                    text = entry.Text,
                    mine = entry.Side == MessengerSide.Right,
                    kind = (PlayMessengerKind)(int)entry.Kind,
                    imageKey = entry.ImageKey,
                    instant = entry.Instant,
                    typingSeconds = entry.TypingSeconds,
                });
            }

            PlayMessengerHeader head = new()
            {
                title = header.Title,
                status = header.Status,
                avatar = header.Avatar,
                black = header.Backdrop == MessengerBackdrop.Black,
                keep = header.Backdrop == MessengerBackdrop.Keep,
                dimLevel = header.DimLevel,
            };

            _panel.Render(head, _bubbles, animateLast);
        }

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
