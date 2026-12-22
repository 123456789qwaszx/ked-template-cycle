using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Ked.Samples.UI
{
    /// <summary>말풍선 자리에 서는 것의 종류 — 재생 런타임의 MessengerEntryKind와 같은 차례다.</summary>
    public enum PlayMessengerKind
    {
        Text = 0,
        System = 1,
        Sticker = 2,
        Photo = 3,
    }

    /// <summary>메신저 말풍선 하나에 그릴 것. 재생 런타임의 기록을 앱이 이 꼴로 옮겨 넘긴다.</summary>
    public struct PlayMessengerBubble
    {
        public string speaker;
        public string text;
        public bool mine;      // 나 = 오른쪽, 아니면 왼쪽
        public PlayMessengerKind kind;
        public string imageKey; // 이모티콘 · 사진의 그림 키
        public bool instant;    // 입력 표시 없이 바로 선다
        public float typingSeconds; // 이 말풍선 앞 입력 표시의 길이(음수면 기본값)
    }

    /// <summary>머리글과 바탕. dimLevel = 무대의 밝기 비(0~1, 음수면 기본값), black이면 검은 화면, keep이면 무대 그대로.</summary>
    public struct PlayMessengerHeader
    {
        public string title;
        public string status;
        public string avatar;   // 인물 이름 · anonymous · group
        public bool black;
        public bool keep;
        public float dimLevel;
    }

    /// <summary>
    /// 재생 화면의 메신저 패널 — PlayScreen의 Refs 위에서 UI 쪽 일만 한다: 받은 말풍선 목록을 그대로 그린다. 재생 런타임은 모른다.
    /// 재생 계약은 이 템플릿의 Playback의 KedMessengerView에서 연결한다.
    ///
    /// Render가 받을 때마다 전부 다시 맞춘다. 같은 목록이면 같은 화면이다.
    /// 고정된 것(바탕 막 · 머리글 · 구분선 · 목록 창)과 한 줄의 본은 프리팹(빌더 — PlaySpec)에 있다. 줄은 본을 복제해 쓴다.
    /// 자리 · 크기는 틀(MessengerFrame, 1920×886)의 px로 적고, 틀을 화면 높이에 맞춰 통째로 늘인다.
    /// 목록은 위에서부터 차고, 넘치면 아래 끝에 붙어 위가 잘린다. 입력을 받지 않는다(진행 클릭은 아래의 AdvanceArea가 받는다).
    /// 새 말풍선은 보낼 사람 쪽의 입력 표시(점 셋)가 먼저 뜬 뒤에 선다 — 그 사이에 다음 Render가 오면 바로 끝값으로 간다.
    /// </summary>
    public sealed class PlayMessengerPanel
    {
        // ── 틀의 px — 빌더(PlaySpec)가 놓은 목록 창(왼쪽 587) 안에서 잰다 ───────
        private const float FrameHeight = 886f;
        private const float ViewLeft = 587f;

        private const float ListBottom = 520f;     // 창 안에서 가장 새 말풍선의 바닥
        private const float ListTopPad = 70f;      // 첫 말풍선의 위 틈

        private const float BubbleLeft = 715f - ViewLeft;    // 받은 말풍선의 왼쪽 끝
        private const float BubbleRight = 1348f - ViewLeft;  // 보낸 말풍선의 오른쪽 끝
        private const float BubbleMaxWidth = 633f;
        private const float BubbleHeightIn = 67f;            // 한 줄
        private const float BubbleHeightOut = 70f;
        private const float LineStep = 28f;                  // 두 줄 − 한 줄
        private const float BubbleGap = 21f;
        private const float BubblePadX = 25f;

        private const float AvatarSize = 81f;                // 초상의 원
        private const float AvatarBox = 89f;                 // 초상 칸 — 원 둘레에 4씩 남는다
        private const float AvatarLeftX = 655f - ViewLeft;   // 가운데
        private const float AvatarRightX = 1404f - ViewLeft;

        private const float TypingWidth = 92f;               // 입력 표시 말풍선
        private const float DefaultTypingSeconds = 1f;
        private const float MoveDuration = 0.13f;            // 위로 밀림
        private const float AppearDuration = 0.1f;           // 새 말풍선이 드러남
        private const float AppearRise = 8f;

        private const float FontSize = 26f;
        private const float SystemFontSize = 22f;
        private const float StickerSize = 150f;
        private const float StickerInset = 15f;              // 말풍선 선보다 바깥(왼쪽)으로
        private const float StickerRightInset = 8f;
        private const float PhotoSize = 240f;
        private const float DefaultDimLevel = 0.84f;

        private const string GroupAvatar = "group";
        private const string AnonymousAvatar = "anonymous";

        // 받은 말풍선은 상아색 판에 남색 글, 보낸 말풍선은 남색 판에 흰 글.
        private static readonly Color InBalloon = KedColors.Ivory;
        private static readonly Color OutBalloon = KedColors.Navy;
        private static readonly Color InText = KedColors.Navy;
        private static readonly Color OutText = KedColors.White;
        private static readonly Color SystemText = KedColors.Divider;
        private static readonly Color InDots = KedColors.Muted;
        private static readonly Color OutDots = KedColors.White;

        private sealed class Row
        {
            public PlayMessengerRow view;
            public Image[] dots;
            public PlayMessengerAvatar avatar;
            public float top;        // 지금 놓인 자리(창 안, 아래로 +)
            public float height;
            public bool placed;
        }

        private readonly MonoBehaviour _host;
        private readonly RectTransform _root;
        private readonly CanvasGroup _group;
        private readonly Image _dim;
        private readonly RectTransform _frame;
        private readonly RectTransform _view;
        private readonly PlayMessengerAvatar _headerAvatar;
        private readonly TMP_Text _title;
        private readonly TMP_Text _status;
        private readonly PlayMessengerRow _rowTemplate;
        private readonly PlayMessengerAvatar _avatarTemplate;

        private readonly List<Row> _rows = new();
        private readonly List<PlayMessengerBubble> _shown = new();
        private readonly List<float> _targets = new();

        private bool _typingLast;   // 마지막 것을 입력 표시로 그리는 중
        private bool _hideLast;     // 마지막 것을 아직 세우지 않고 기다리는 중(입력 표시 없이)
        private Coroutine _motion;

        public CanvasGroup Group => _group;

        /// <summary>화자 이름 · 머리글 초상 키 → 초상 그림. 없거나 null을 돌려주면 이름의 첫 글자가 선다.</summary>
        public Func<string, Sprite> AvatarResolver { get; set; }

        /// <summary>이모티콘 · 사진의 그림 키 → 그림. 없거나 null을 돌려주면 그 줄은 글 말풍선으로 선다.</summary>
        public Func<string, Sprite> PictureResolver { get; set; }

        /// <param name="host">등장 연출(코루틴)을 돌릴 화면.</param>
        public PlayMessengerPanel(
            MonoBehaviour host,
            RectTransform root,
            CanvasGroup group,
            Image dim,
            RectTransform frame,
            RectTransform viewport,
            PlayMessengerAvatar headerAvatar,
            TMP_Text title,
            TMP_Text status,
            PlayMessengerRow rowTemplate,
            PlayMessengerAvatar avatarTemplate)
        {
            _host = host;
            _root = root;
            _group = group;
            _dim = dim;
            _frame = frame;
            _view = viewport;
            _headerAvatar = headerAvatar;
            _title = title;
            _status = status;
            _rowTemplate = rowTemplate;
            _avatarTemplate = avatarTemplate;

            // 본은 복제할 때만 쓴다 — 보이지 않게 둔다.
            KedUIUtil.SetActive(_rowTemplate, false);
            KedUIUtil.SetActive(_avatarTemplate, false);
        }

        #region 그리기

        /// <summary>머리글과 목록 전체를 그린다. animateLast면 마지막 것 앞에 입력 표시가 뜨고, 앞의 것이 밀려 올라가며 마지막 것이 드러난다.</summary>
        public void Render(PlayMessengerHeader header, IReadOnlyList<PlayMessengerBubble> bubbles, bool animateLast)
        {
            StopMotion();

            _shown.Clear();

            if (bubbles != null)
            {
                for (int i = 0; i < bubbles.Count; i++)
                    _shown.Add(bubbles[i]);
            }

            ApplyHeader(header);

            bool silent = false;
            float typing = animateLast ? TypingSecondsOfLast(out silent) : 0f;

            if (typing > 0f && CanAnimate)
                _motion = _host.StartCoroutine(TypeThenShow(typing, silent));
            else
                Layout(animateLast);
        }

        private bool CanAnimate => _shown.Count > 0 && _root.gameObject.activeInHierarchy && _host != null;

        // 마지막 것 앞에 기다릴 길이. 보통은 입력 표시가 그동안 뜬다(길이를 안 적으면 기본값).
        // 바로 뜨는 것(#msg_now)에 길이가 적혀 있으면 입력 표시 없이 그만큼 기다렸다 선다(silent) — 화면이 열리고 첫 말풍선까지의 틈.
        private float TypingSecondsOfLast(out bool silent)
        {
            silent = false;

            if (_shown.Count == 0)
                return 0f;

            PlayMessengerBubble last = _shown[_shown.Count - 1];

            if (last.instant || last.kind == PlayMessengerKind.System)
            {
                silent = true;
                return last.typingSeconds > 0f ? last.typingSeconds : 0f;
            }

            return last.typingSeconds >= 0f ? last.typingSeconds : DefaultTypingSeconds;
        }

        private void ApplyHeader(PlayMessengerHeader header)
        {
            _title.text = header.title ?? string.Empty;
            _status.text = header.status ?? string.Empty;

            // 머리글 초상 — 익명(적지 않은 것 포함)은 물음표, 단체방은 방 이름의 첫 글자, 그 밖은 그 인물의 그림이나 이름의 첫 글자.
            if (string.IsNullOrEmpty(header.avatar) || IsKey(header.avatar, AnonymousAvatar))
                _headerAvatar.Show(null, null);
            else if (IsKey(header.avatar, GroupAvatar))
                _headerAvatar.Show(null, header.title);
            else
                _headerAvatar.Show(Resolve(AvatarResolver, header.avatar), header.avatar);

            float alpha = header.keep ? 0f
                : header.black ? 1f
                : DimAlpha(header.dimLevel >= 0f ? header.dimLevel : DefaultDimLevel);

            _dim.color = new Color(0f, 0f, 0f, alpha);
        }

        private static bool IsKey(string value, string key) => string.Equals(value, key, StringComparison.OrdinalIgnoreCase);

        private static Sprite Resolve(Func<string, Sprite> resolver, string key)
            => string.IsNullOrEmpty(key) || resolver == null ? null : resolver(key);

        // 무대 밝기 비(화면값) → 검은 막의 알파. 섞기가 Linear 색 공간이면 화면값의 비는 2.2제곱이 된다.
        private static float DimAlpha(float level)
        {
            level = Mathf.Clamp01(level);

            return QualitySettings.activeColorSpace == ColorSpace.Linear
                ? 1f - Mathf.Pow(level, 2.2f)
                : 1f - level;
        }

        private void Layout(bool animate)
        {
            StopMotion();

            int total = Prepare();

            if (animate && CanAnimate)
            {
                _motion = _host.StartCoroutine(MoveOnly(total));
                return;
            }

            for (int i = 0; i < total; i++)
                SetTop(_rows[i], _targets[i], 1f);
        }

        // 줄을 채우고 자리(_targets)를 셈한다. 놓지는 않는다. 돌려주는 값 = 줄 수.
        private int Prepare()
        {
            FitFrame();

            int count = _shown.Count - (_hideLast ? 1 : 0);
            int total = count;

            // 1. 채우고 높이를 잰다.
            for (int i = 0; i < count; i++)
            {
                PlayMessengerBubble bubble = _shown[i];

                if (_typingLast && i == count - 1)
                {
                    FillTyping(RowAt(i), bubble.mine);
                    continue;
                }

                // 입력 표시 앞의 것은 묶음의 마지막으로 본다 — 초상이 아직 거기 있다.
                bool endsRun = i == count - 1
                    || (_typingLast && i == count - 2)
                    || _shown[i + 1].mine != bubble.mine
                    || _shown[i + 1].speaker != bubble.speaker
                    || _shown[i + 1].kind == PlayMessengerKind.System;

                Fill(RowAt(i), bubble, endsRun);
            }

            for (int i = total; i < _rows.Count; i++)
            {
                KedUIUtil.SetActive(_rows[i].view, false);
                KedUIUtil.SetActive(_rows[i].avatar, false);
                _rows[i].placed = false;
            }

            // 2. 자리 — 위에서부터 차고, 넘치면 아래 끝에 붙는다.
            float height = ListTopPad;

            for (int i = 0; i < total; i++)
                height += _rows[i].height + (i > 0 ? BubbleGap : 0f);

            float y = height <= ListBottom ? ListTopPad : ListBottom - (height - ListTopPad);

            _targets.Clear();

            for (int i = 0; i < total; i++)
            {
                _targets.Add(y);
                y += _rows[i].height + BubbleGap;
            }

            return total;
        }

        // 입력 표시(점 셋) — 보낼 사람 쪽의 작은 말풍선. 초상은 붙지 않는다.
        private void FillTyping(Row row, bool mine)
        {
            KedUIUtil.SetActive(row.view, true);
            KedUIUtil.SetActive(row.avatar, false);
            KedUIUtil.SetActive(row.view.Dots, true);

            row.view.Balloon.enabled = true;
            row.view.Text.enabled = false;
            row.view.Picture.enabled = false;

            for (int i = 0; i < row.dots.Length; i++)
                row.dots[i].color = mine ? OutDots : InDots;

            SizeBalloon(row, TypingWidth, mine ? BubbleHeightOut : BubbleHeightIn, mine);
        }

        // 틀을 화면 높이에 맞춘다 — 틀 안의 자리 · 크기는 모두 틀의 px다.
        private void FitFrame()
        {
            float height = _root.rect.height;
            float scale = height > 1f ? height / FrameHeight : 900f / FrameHeight;

            _frame.localScale = new Vector3(scale, scale, 1f);
        }

        private Row RowAt(int index)
        {
            while (_rows.Count <= index)
                _rows.Add(NewRow());

            return _rows[index];
        }

        private void Fill(Row row, PlayMessengerBubble bubble, bool endsRun)
        {
            KedUIUtil.SetActive(row.view, true);
            KedUIUtil.SetActive(row.view.Dots, false);

            bool mine = bubble.mine;
            string content = bubble.text ?? string.Empty;
            TMP_Text text = row.view.Text;

            // 이모티콘 · 사진의 그림을 찾지 못하면 글 말풍선으로 선다 — 줄의 글, 글도 없으면 그림 키.
            PlayMessengerKind kind = bubble.kind;
            Sprite picture = null;

            if (kind == PlayMessengerKind.Sticker || kind == PlayMessengerKind.Photo)
            {
                picture = Resolve(PictureResolver, bubble.imageKey);

                if (picture == null)
                {
                    kind = PlayMessengerKind.Text;

                    if (content.Length == 0)
                        content = bubble.imageKey ?? string.Empty;
                }
            }

            row.view.Balloon.enabled = kind == PlayMessengerKind.Text;
            text.enabled = kind == PlayMessengerKind.Text || kind == PlayMessengerKind.System;
            row.view.Picture.enabled = false;

            switch (kind)
            {
                case PlayMessengerKind.System:
                {
                    // 말풍선 없이 가운데 글.
                    text.fontSize = SystemFontSize;
                    text.color = SystemText;
                    text.alignment = TextAlignmentOptions.Center;
                    text.text = content;

                    int lines = MeasureLines(text, BubbleMaxWidth, out _);
                    row.height = 30f * lines + 8f;

                    Size(row.view.Root, BubbleLeft, BubbleMaxWidth, row.height);
                    Box(text.rectTransform, 0f, BubbleMaxWidth, row.height);
                    break;
                }

                case PlayMessengerKind.Sticker:
                case PlayMessengerKind.Photo:
                {
                    float size = kind == PlayMessengerKind.Sticker ? StickerSize : PhotoSize;

                    row.view.Picture.sprite = picture;
                    row.view.Picture.enabled = true;
                    row.height = size;

                    Size(row.view.Root, mine ? BubbleRight - StickerRightInset - size : BubbleLeft - StickerInset, size, size);
                    break;
                }

                default:
                {
                    text.fontSize = FontSize;
                    text.color = mine ? OutText : InText;
                    text.alignment = TextAlignmentOptions.Left;
                    text.text = content;

                    float maxText = BubbleMaxWidth - BubblePadX * 2f;
                    int lines = MeasureLines(text, maxText, out float textWidth);

                    float width = lines > 1 ? BubbleMaxWidth : Mathf.Min(BubbleMaxWidth, Mathf.Ceil(textWidth) + BubblePadX * 2f);
                    float height = (mine ? BubbleHeightOut : BubbleHeightIn) + LineStep * (lines - 1);

                    SizeBalloon(row, width, height, mine);
                    break;
                }
            }

            // 초상은 이어 보낸 묶음의 마지막에만 — 양쪽 다. 시스템 글에는 없다.
            bool showAvatar = endsRun && bubble.kind != PlayMessengerKind.System;
            KedUIUtil.SetActive(row.avatar, showAvatar);

            if (showAvatar)
            {
                row.avatar.Show(Resolve(AvatarResolver, bubble.speaker), bubble.speaker);

                Vector2 at = row.avatar.Root.anchoredPosition;
                row.avatar.Root.anchoredPosition = new Vector2((mine ? AvatarRightX : AvatarLeftX) - AvatarBox * 0.5f, at.y);
            }
        }

        // 말풍선 판과 글 자리. 받은 것은 왼쪽 끝에서, 보낸 것은 오른쪽 끝에서 자란다.
        private void SizeBalloon(Row row, float width, float height, bool mine)
        {
            row.height = height;
            row.view.Balloon.color = mine ? OutBalloon : InBalloon;

            float left = mine ? BubbleRight - width : BubbleLeft;
            Size(row.view.Root, left, width, height);

            Box(row.view.Text.rectTransform, BubblePadX, width - BubblePadX * 2f, height);
        }

        // 글을 폭 안에 놓아 줄 수와 가장 긴 줄의 폭을 잰다.
        private static int MeasureLines(TMP_Text text, float maxWidth, out float width)
        {
            Vector2 preferred = text.GetPreferredValues(text.text, maxWidth, 0f);
            width = preferred.x;

            // 글 상자는 왼쪽 위에 붙은 고정 크기다 — 폭을 주고 줄을 나눠 본다.
            text.rectTransform.sizeDelta = new Vector2(maxWidth, 400f);
            text.ForceMeshUpdate(true, true);

            return Mathf.Max(1, text.textInfo.lineCount);
        }

        #endregion

        #region 움직임

        // 앞의 것은 놓여 있던 자리에서 새 자리로 밀리고, 마지막 것은 앞의 것 바로 아래에 붙어 함께 올라오며 드러난다.
        private IEnumerator Move(int total)
        {
            int last = total - 1;

            float[] from = new float[total];

            for (int i = 0; i < last; i++)
                from[i] = _rows[i].placed ? _rows[i].top : _targets[i];

            // 마지막 것의 출발점 — 앞의 것이 지금 놓인 자리의 바로 아래. 끝자리에서 출발하면 앞의 것이 비켜 주기 전이라 겹쳐 보인다.
            // 앞의 것이 움직이지 않을 때(목록이 아직 넘치지 않는다)는 조금 아래에서 떠오른다.
            float below = last > 0 ? from[last - 1] + _rows[last - 1].height + BubbleGap : _targets[last];
            from[last] = Mathf.Max(below, _targets[last] + AppearRise);

            float elapsed = 0f;

            while (elapsed < MoveDuration)
            {
                float t = Mathf.Clamp01(elapsed / MoveDuration);
                float appear = Mathf.Clamp01(elapsed / AppearDuration);

                for (int i = 0; i < last; i++)
                    SetTop(_rows[i], Mathf.Lerp(from[i], _targets[i], t), 1f);

                SetTop(_rows[last], Mathf.Lerp(from[last], _targets[last], t), appear);

                yield return null;
                elapsed += Time.unscaledDeltaTime;
            }

            for (int i = 0; i < total; i++)
                SetTop(_rows[i], _targets[i], 1f);
        }

        private IEnumerator Settle(int total)
        {
            for (int i = 0; i < total; i++)
                SetTop(_rows[i], _targets[i], 1f);

            yield break;
        }

        private IEnumerator MoveOnly(int total)
        {
            IEnumerator move = Move(total);

            while (move.MoveNext())
                yield return move.Current;

            _motion = null;
        }

        // 입력 표시가 뜨고 → 기다리고 → 말풍선으로 바뀐다.
        private IEnumerator TypeThenShow(float seconds, bool silent)
        {
            _typingLast = !silent;
            _hideLast = silent;

            // 기다리는 동안 마지막 것이 없으면 움직일 것도 없다 — 앞의 것만 제자리에 놓는다.
            IEnumerator move = silent ? Settle(Prepare()) : Move(Prepare());

            while (move.MoveNext())
                yield return move.Current;

            float wait = silent ? seconds : seconds - MoveDuration;

            while (wait > 0f)
            {
                yield return null;
                wait -= Time.unscaledDeltaTime;
            }

            _typingLast = false;
            _hideLast = false;

            move = Move(Prepare());

            while (move.MoveNext())
                yield return move.Current;

            _motion = null;
        }

        // 도는 움직임을 끝값으로 놓는다 — 입력 표시 중이었으면 말풍선으로.
        private void StopMotion()
        {
            if (_motion == null)
                return;

            if (_host != null)
                _host.StopCoroutine(_motion);

            _motion = null;
            _typingLast = false;
            _hideLast = false;

            int total = Prepare();

            for (int i = 0; i < total; i++)
                SetTop(_rows[i], _targets[i], 1f);
        }

        private static void SetTop(Row row, float top, float alpha)
        {
            row.top = top;
            row.placed = true;
            row.view.Group.alpha = alpha;

            Vector2 at = row.view.Root.anchoredPosition;
            row.view.Root.anchoredPosition = new Vector2(at.x, -top);

            // 초상(원)의 바닥은 말풍선의 바닥과 같다 — 칸은 원 둘레에 남는 만큼 더 내려온다.
            Vector2 avatarAt = row.avatar.Root.anchoredPosition;
            float avatarTop = top + row.height - AvatarSize - (AvatarBox - AvatarSize) * 0.5f;
            row.avatar.Root.anchoredPosition = new Vector2(avatarAt.x, -avatarTop);
        }

        #endregion

        #region 보이기

        // 대사창처럼 켜 둔 채 알파로만 감춘다 — 감춘 동안에도 글자 크기를 잴 수 있어야 한다.
        public void SetVisibleImmediate(bool visible)
        {
            if (!visible)
                StopMotion();

            KedUIUtil.SetActive(_root, true);
            SetShown(visible);
        }

        /// <summary>켜 두되 보이지 않게 — 페이드 인의 출발점.</summary>
        public void PrepareHidden()
        {
            KedUIUtil.SetActive(_root, true);
            SetShown(false);
        }

        /// <summary>보이기만 바꾼다(알파). 입력은 받지 않는다.</summary>
        public void SetShown(bool visible)
        {
            _group.alpha = visible ? 1f : 0f;
            _group.interactable = false;
            _group.blocksRaycasts = false;
        }

        #endregion

        #region 줄 만들기

        // 본(줄 · 초상)을 목록 창 안에 복제한다. 초상은 줄의 자식이 아니다 — 줄이 드러나는 동안에도 초상은 선 채로 있다.
        private Row NewRow()
        {
            Row row = new();

            row.view = UnityEngine.Object.Instantiate(_rowTemplate, _view);
            row.view.name = "Bubble" + _rows.Count;
            row.view.gameObject.SetActive(true);
            row.dots = row.view.Dots.GetComponentsInChildren<Image>(true);

            row.avatar = UnityEngine.Object.Instantiate(_avatarTemplate, _view);
            row.avatar.name = "Avatar" + _rows.Count;

            return row;
        }

        // 부모의 위에 붙인 글 상자 — 왼쪽 틈과 크기.
        private static void Box(RectTransform rect, float left, float width, float height)
        {
            rect.anchoredPosition = new Vector2(left, 0f);
            rect.sizeDelta = new Vector2(width, height);
        }

        // 왼쪽과 크기만 — 위는 SetTop이 놓는다.
        private static void Size(RectTransform rect, float left, float width, float height)
        {
            rect.anchoredPosition = new Vector2(left, rect.anchoredPosition.y);
            rect.sizeDelta = new Vector2(width, height);
        }

        #endregion
    }
}
