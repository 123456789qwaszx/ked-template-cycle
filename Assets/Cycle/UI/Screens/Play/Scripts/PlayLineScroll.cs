using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Ked.Samples.UI
{
    /// <summary>
    /// 대사창 줄의 창 — 배치가 줄을 칸에 맞추라고 하면(PlayDialogueLayout.fitLine) 대사창(PlayDialogueBox)이 글을 여기에 맡긴다.
    ///
    ///   1. 글이 창보다 길면 글자를 줄인다 — 하한(원래 크기 × MinFontScale)까지. 글 전체로 한 번 정하므로 타자기 도중에 바뀌지 않는다.
    ///   2. 하한에서도 넘치면 그 크기로 창 안에서 스크롤한다. 타자기가 여는 줄을 창이 따라 내려간다.
    ///      한 번에 여러 줄이 열리면(타자기 건너뛰기 · 되감기 · 불러오기) 따라가지 않는다 — 읽던 자리(처음이면 처음)에 두고
    ///      "아래 더 있음"을 켠다. 휠 · 끌기로 올리고 내린다. 끌지 않은 클릭은 진행으로 넘긴다.
    ///
    /// 이 컴포넌트는 입력을 받는 막(DialogueTextInput)에 붙는다. 대사창 판은 입력을 받지 않으므로(CanvasGroup.blocksRaycasts 끔)
    /// 막만 그 설정을 따르지 않는다(ignoreParentGroups). 막은 넘쳐 스크롤할 때만 켜진다 — 아니면 클릭이 전처럼 아래의 진행 영역으로 간다.
    /// 스크롤 표시 둘(가는 막대 · 아래 더 있음)은 창 안에 서서 대사창과 함께 나타나고 사라진다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlayLineScroll : MonoBehaviour, IPointerClickHandler
    {
        /// <summary>글자를 줄이는 하한 — 원래 크기(배치의 크기 × 사용자 글자 배율)에 대한 비율.</summary>
        public const float MinFontScale = 0.85f;

        // 줄일 크기를 찾는 반으로 나누기 횟수 — 원래 크기 27이면 0.03pt까지.
        private const int FitSteps = 7;

        // 스크롤할 때 글 오른쪽에 비워 두는 폭(막대 · 아래 더 있음 표시가 선다).
        private const float Gutter = 20f;
        private const float ThumbWidth = 4f;
        private const float ThumbMinHeight = 16f;
        // 막대가 비워 두는 아래쪽 — 아래 더 있음 표시의 자리.
        private const float MoreMarkerSpace = 14f;
        // 글 아래에 남기는 여유(px) — 마지막 줄의 아래 획이 창 끝에 붙지 않게.
        private const float BottomPadding = 2f;

        // 한 프레임에 이만큼보다 많은 줄이 새로 열리면 건너뛰기로 본다(빠르게 넘기기는 한 프레임에 한두 줄까지는 연다).
        private const int FollowLineJump = 2;

        private const float ScrollSensitivity = 30f;

        private RectTransform _viewport;
        private RectMask2D _mask;
        private TMP_Text _line;
        private ScrollRect _scroll;
        private RectTransform _thumb;
        private RectTransform _more;
        private GameObject _advance;

        private bool _overflow;
        private bool _shown;
        private bool _follow;
        private int _lastLine;
        private float _setY;

        public bool IsOverflowing => _overflow;

        /// <summary>
        /// 창 · 글 · 표시 둘 · 진행 영역을 묶는다. 글자는 창의 자식이어야 한다(ScrollRect의 내용).
        /// thumb · more · advance는 없어도 된다 — 그 일만 빠진다.
        /// </summary>
        public void Bind(RectTransform viewport, TMP_Text line, RectTransform thumb, RectTransform more, GameObject advance)
        {
            _viewport = viewport;
            _line = line;
            _thumb = thumb;
            _more = more;
            _advance = advance;

            if (!viewport.TryGetComponent(out _mask))
                _mask = viewport.gameObject.AddComponent<RectMask2D>();

            if (!TryGetComponent(out _scroll))
                _scroll = gameObject.AddComponent<ScrollRect>();

            _scroll.content = line.rectTransform;
            _scroll.viewport = viewport;
            _scroll.horizontal = false;
            _scroll.vertical = true;
            _scroll.movementType = ScrollRect.MovementType.Clamped;
            _scroll.inertia = false;
            _scroll.scrollSensitivity = ScrollSensitivity;

            Release();
        }

        /// <summary>
        /// 지금 글을 창에 맞춘다 — 글을 넣은 뒤(PrimeText), 글자 크기가 바뀐 뒤 부른다. fontSize는 원래 크기(배치의 크기 × 사용자 글자 배율)다.
        /// 창(배치의 칸)은 부르기 전에 서 있어야 한다. 글자의 자리 · 크기를 창 안에 다시 잡고 스크롤을 처음으로 돌린다.
        /// </summary>
        public void Fit(float fontSize)
        {
            if (_line == null || _viewport == null)
                return;

            Rect view = _viewport.rect;
            string text = _line.text;

            float size = fontSize;
            _overflow = false;
            _line.fontSize = size;

            if (!string.IsNullOrEmpty(text) && Need(text, view.width) > view.height)
            {
                float floor = fontSize * MinFontScale;
                _line.fontSize = floor;

                if (Need(text, view.width) > view.height)
                {
                    size = floor;
                    _overflow = true;
                }
                else
                {
                    // 하한에서는 들어간다 — 들어가는 가장 큰 크기를 찾는다.
                    float lo = floor;
                    float hi = fontSize;

                    for (int i = 0; i < FitSteps; i++)
                    {
                        float mid = (lo + hi) * 0.5f;
                        _line.fontSize = mid;

                        if (Need(text, view.width) <= view.height)
                            lo = mid;
                        else
                            hi = mid;
                    }

                    size = lo;
                }

                _line.fontSize = size;
            }

            // 넘치면 오른쪽에 표시의 자리를 비우고, 그 폭으로 다시 잰 높이가 글의 높이다. 넘치지 않으면 글자는 창과 같은 칸에 선다.
            float width = _overflow ? Mathf.Max(1f, view.width - Gutter) : view.width;
            float height = _overflow ? Mathf.Max(view.height, Need(text, width) + BottomPadding) : view.height;

            RectTransform content = _line.rectTransform;
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(0f, 1f);
            content.pivot = new Vector2(0f, 1f);
            content.sizeDelta = new Vector2(width, height);

            _mask.enabled = _overflow;
            _scroll.enabled = _overflow;
            _follow = true;
            _lastLine = 0;
            SetScroll(0f);

            SyncInputRect();
            UpdateInputActive();
            UpdateIndicators(0f);
        }

        /// <summary>이 줄을 맡지 않는다 — 창이 자르지 않고, 표시 · 입력 막이 꺼진다. 글자의 자리는 대사창이 배치대로 다시 잡는다.</summary>
        public void Release()
        {
            _overflow = false;

            if (_mask != null)
                _mask.enabled = false;

            if (_scroll != null)
            {
                _scroll.StopMovement();
                _scroll.enabled = false;
            }

            SetIndicatorsActive(false, false);
            UpdateInputActive();
        }

        /// <summary>대사창이 보이는가 — 보일 때만 입력 막을 켠다(넘칠 때).</summary>
        public void SetShown(bool shown)
        {
            _shown = shown;
            UpdateInputActive();
        }

        // 끌지 않은 클릭은 진행 영역으로 넘긴다 — 막이 없을 때 그 자리를 누른 것과 같다.
        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.dragging || _advance == null)
                return;

            ExecuteEvents.Execute(_advance, eventData, ExecuteEvents.pointerClickHandler);
        }

        private void LateUpdate()
        {
            if (!_overflow || _line == null)
                return;

            SyncInputRect();

            RectTransform content = _line.rectTransform;
            float y = content.anchoredPosition.y;

            // 우리가 둔 자리와 다르면 사용자가 휠 · 끌기로 움직였다 — 이 줄에서는 더 따라가지 않는다.
            if (Mathf.Abs(y - _setY) > 0.5f)
            {
                _follow = false;
                _setY = y;
            }

            float revealedBottom = RevealedBottom(out int lastLine);

            if (_follow && lastLine >= 0)
            {
                if (lastLine > _lastLine + FollowLineJump)
                {
                    _follow = false;
                }
                else
                {
                    _lastLine = Mathf.Max(_lastLine, lastLine);

                    float target = Mathf.Clamp(revealedBottom - _viewport.rect.height, 0f, MaxScroll());

                    if (target > y + 0.5f)
                    {
                        SetScroll(target);
                        y = target;
                    }
                }
            }

            UpdateIndicators(revealedBottom);
        }

        // 열린 글의 마지막 줄 — 그 줄의 아래 변(글의 위 변에서 잰 거리)과 줄 번호. 열린 글이 없으면 0 · −1.
        // 글의 피벗이 왼쪽 위라 TMP의 줄 좌표는 위 변이 0이고 아래로 음수다.
        private float RevealedBottom(out int lastLine)
        {
            lastLine = -1;

            TMP_TextInfo info = _line.textInfo;

            if (info == null || info.lineCount <= 0)
                return 0f;

            int count = Mathf.Min(_line.maxVisibleCharacters, info.characterCount);

            if (count <= 0)
                return 0f;

            lastLine = Mathf.Clamp(info.characterInfo[count - 1].lineNumber, 0, info.lineCount - 1);
            return -info.lineInfo[lastLine].descender + BottomPadding;
        }

        // 막대 — 넘칠 때만, 창의 오른쪽(비워 둔 폭)에 내용 대비 창의 크기만큼. 아래 더 있음 — 열린 글이 창 아래로 이어질 때.
        private void UpdateIndicators(float revealedBottom)
        {
            if (!_overflow)
            {
                SetIndicatorsActive(false, false);
                return;
            }

            float viewHeight = _viewport.rect.height;
            float contentHeight = Mathf.Max(1f, _line.rectTransform.rect.height);
            float y = _line.rectTransform.anchoredPosition.y;
            float max = MaxScroll();

            bool moreBelow = revealedBottom > y + viewHeight + 1f;
            SetIndicatorsActive(true, moreBelow);

            if (_thumb != null)
            {
                float track = Mathf.Max(ThumbMinHeight, viewHeight - MoreMarkerSpace);
                float thumbHeight = Mathf.Clamp(track * viewHeight / contentHeight, ThumbMinHeight, track);
                float t = max > 0f ? Mathf.Clamp01(y / max) : 0f;

                _thumb.anchorMin = new Vector2(1f, 1f);
                _thumb.anchorMax = new Vector2(1f, 1f);
                _thumb.pivot = new Vector2(1f, 1f);
                _thumb.sizeDelta = new Vector2(ThumbWidth, thumbHeight);
                _thumb.anchoredPosition = new Vector2(-(Gutter - ThumbWidth) * 0.5f, -(track - thumbHeight) * t);
            }

            if (_more != null)
            {
                _more.anchorMin = new Vector2(1f, 0f);
                _more.anchorMax = new Vector2(1f, 0f);
                _more.pivot = new Vector2(0.5f, 0f);
                _more.anchoredPosition = new Vector2(-Gutter * 0.5f, 1f);
            }
        }

        private void SetIndicatorsActive(bool thumb, bool more)
        {
            if (_thumb != null && _thumb.gameObject.activeSelf != thumb)
                _thumb.gameObject.SetActive(thumb);

            if (_more != null && _more.gameObject.activeSelf != more)
                _more.gameObject.SetActive(more);
        }

        private void SetScroll(float y)
        {
            _line.rectTransform.anchoredPosition = new Vector2(0f, y);
            _setY = y;

            if (_scroll != null)
                _scroll.StopMovement();
        }

        private float MaxScroll() => Mathf.Max(0f, _line.rectTransform.rect.height - _viewport.rect.height);

        // 이 폭에서 글이 차지하는 높이(지금 글자 크기 · 줄 간격 · 여백으로).
        private float Need(string text, float width)
        {
            Vector4 margin = _line.margin;
            float available = Mathf.Max(1f, width - margin.x - margin.z);
            return _line.GetPreferredValues(text, available, float.PositiveInfinity).y + margin.y + margin.w;
        }

        // 입력 막은 판의 자식이고 창도 판의 자식이다 — 창의 자리를 그대로 옮겨 적는다.
        private void SyncInputRect()
        {
            RectTransform input = (RectTransform)transform;

            input.anchorMin = _viewport.anchorMin;
            input.anchorMax = _viewport.anchorMax;
            input.pivot = _viewport.pivot;
            input.anchoredPosition = _viewport.anchoredPosition;
            input.sizeDelta = _viewport.sizeDelta;
        }

        private void UpdateInputActive()
        {
            bool active = _overflow && _shown;

            if (gameObject.activeSelf != active)
                gameObject.SetActive(active);
        }
    }
}
