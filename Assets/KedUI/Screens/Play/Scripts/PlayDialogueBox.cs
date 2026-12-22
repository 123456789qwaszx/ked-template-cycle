using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Ked.Samples.UI
{
    /// <summary>
    /// 재생 화면의 대사창 — PlayScreen의 Refs 위에서 UI 쪽 일만 한다: 글자 · 이름 넣기, 자리(레이아웃), 글자 배율,
    /// 불투명도, 다음 표시, 보이기. 재생 런타임은 모른다.
    /// 재생 계약은 이 템플릿의 Playback의 KedDialogueBoxView에서 연결한다.
    ///
    /// 소유권: 줄 · 이름 글자의 자리 · 크기 · 정렬은 앱이 넘기는 레이아웃(PlayDialogueLayout)이 정한다. 넘기지 않으면 프리팹의 자리다.
    /// 그림(박스 · 이름표) · 글꼴 · 불투명도 · 글자 배율은 UI가 정한다.
    /// 이름표 그림은 이름 글자의 자리를 따라간다 — 레이아웃이 이름 자리를 옮겨도 판이 글자를 감싼다.
    /// </summary>
    public sealed class PlayDialogueBox
    {
        // 시안: 이름표 332×58, 이름 글자 250×40 — 글자 둘레의 판 여백(왼쪽·아래·오른쪽·위).
        private static readonly Vector2 PlatePadMin = new(26f, 13f);
        private static readonly Vector2 PlatePadMax = new(56f, 5f);

        // 이름표가 늘어나는 상한 — 판 전체 폭이 대사창 그림 폭의 이 비율까지. 그보다 긴 이름은 글자를 줄인다.
        private const float PlateMaxWidthOfBox = 0.5f;
        // 대사창 그림이 없을 때의 상한(시안 px — 대사창 그림 1400의 절반).
        private const float PlateMaxWidthFallback = 700f;

        private readonly RectTransform _root;
        private readonly CanvasGroup _group;
        private readonly Image _box;
        private readonly RectTransform _plate;
        private readonly Image _plateImage;
        private readonly TMP_Text _line;
        private readonly TMP_Text _name;
        private readonly GameObject _nextMarker;

        // 판 없는 대사의 가는 선과 글 뒤 그늘 — 프리팹에 없으면 null이다(빌더로 다시 굽기 전).
        private readonly GameObject _rule;
        private readonly GameObject _shade;

        // 초상 칸은 처음 쓰일 때 세운다 — 프리팹에 두지 않는다(초상을 안 쓰는 대본에는 없다).
        private RawImage _portrait;
        private PlayPortraitCell _portraitCell;

        // 초상의 창 — 대사창 안쪽 모양의 UI Mask(BindPortraitMask). 프리팹에 없으면 null이다(빌더로 다시 굽기 전):
        // 그때 초상 칸은 전처럼 대사창 그림의 형제로 서고 잘리지 않는다.
        private RectTransform _portraitMask;
        private Mask _portraitMaskComponent;
        private Graphic _portraitMaskGraphic;

        // 줄의 창과 스크롤(BindLineScroll). 프리팹에 없으면 null이다(빌더로 다시 굽기 전): 줄은 전처럼 배치의 칸에 서고 넘치면 밖에 그려진다.
        private RectTransform _lineViewport;
        private PlayLineScroll _lineScroll;
        // 이 줄의 배치가 줄을 칸에 맞추라고 했고, 맞출 창이 있다.
        private bool _fitLine;

        private bool _usesName = true;
        private bool _clearNameWhenHidden = true;
        private float _lineBaseSize;
        private float _nameBaseSize;

        // 배치가 정한 이름 칸의 오른쪽 위 변(offsetMax). 긴 이름은 여기서부터 오른쪽으로 늘리고, 줄마다 여기로 돌아온다.
        private Vector2 _nameBaseOffsetMax;
        private float _textScale = 1f;
        private float _opacity = 1f;

        // 레이아웃이 정한 색(속말 등). 덮기 직전의 색을 기억해 두었다가 덮지 않는 레이아웃이 오면 되돌린다 —
        // 평소의 색은 프리팹 · 테마의 것이라 여기서 정해 두지 않는다.
        private bool _boxColorOverridden;
        private Color _boxColorBefore;
        private float _boxAlpha = 1f;
        private bool _lineColorOverridden;
        private Color _lineColorBefore;

        // 틀이 대사창 그림이 아니면(자막 · 판 없는 대사) 이름 글자를 흰색으로 바꾼다 — 바꾸기 직전의 색을 기억했다가 되돌린다.
        private static readonly Color UnboxedNameColor = Color.white;
        private PlayDialogueFrame _frame = PlayDialogueFrame.Box;
        private bool _nameColorOverridden;
        private Color _nameColorBefore;

        public PlayDialogueBox(
            RectTransform root,
            CanvasGroup group,
            Image box,
            RectTransform plate,
            TMP_Text line,
            TMP_Text name,
            GameObject nextMarker,
            GameObject rule = null,
            GameObject shade = null)
        {
            _root = root;
            _group = group;
            _box = box;
            _plate = plate;
            _plateImage = plate != null ? plate.GetComponent<Image>() : null;
            _line = line;
            _name = name;
            _nextMarker = nextMarker;
            _rule = rule;
            _shade = shade;

            // 레이아웃을 받기 전에는 프리팹의 글자 크기가 기준이다.
            _lineBaseSize = line != null ? line.fontSize : 0f;
            _nameBaseSize = name != null ? name.fontSize : 0f;
            _nameBaseOffsetMax = name != null ? name.rectTransform.offsetMax : Vector2.zero;
        }

        public RectTransform Root => _root;
        public CanvasGroup Group => _group;
        public TMP_Text Line => _line;
        public TMP_Text Name => _name;

        // 작품 값은 프리팹이나 프리셋에 쓰지 않는다. 레이아웃과 개인 설정은 계속 독립적으로 바뀐다.
        private Sprite _projectSprite;
        private int? _projectBottom, _projectSize;
        private bool _ownsImage;
        private Image.Type _originalType;
        private bool _originalAspect;
        private float BodySize => (_frame == PlayDialogueFrame.Box && _projectSize.HasValue
            ? _projectSize.Value : _lineBaseSize) * _textScale;
        private float Shift => _frame == PlayDialogueFrame.Box ? _projectBottom.GetValueOrDefault(46) - 46 : 0;

        public void ApplyProjectDialogue(Sprite sprite, int? bottom, int? size)
        {
            if (_root == null || _box == null || _line == null)
                throw new InvalidOperationException("Dialogue surface is incomplete");
            float priorSize = BodySize;
            bool restorePosition = _projectBottom.HasValue && !bottom.HasValue;
            _projectSprite = sprite;
            _projectBottom = bottom;
            _projectSize = size;
            if (restorePosition) _root.anchoredPosition = new Vector2(_root.anchoredPosition.x, 0);
            RefreshProjectDialogue();
            if (!Mathf.Approximately(priorSize, BodySize))
            {
                _line.fontSize = BodySize;
                FitLine();
            }
        }

        internal void RefreshProjectDialogue()
        {
            if (_projectBottom.HasValue && _root != null)
                _root.anchoredPosition = new Vector2(_root.anchoredPosition.x, Shift);
            if (_box == null) return;
            if (_projectSprite != null && _frame == PlayDialogueFrame.Box)
            {
                if (!_ownsImage)
                {
                    _originalType = _box.type;
                    _originalAspect = _box.preserveAspect;
                    _ownsImage = true;
                }
                _box.overrideSprite = _projectSprite;
                _box.type = Image.Type.Simple;
                _box.preserveAspect = false;
            }
            else if (_ownsImage)
            {
                _box.overrideSprite = null;
                _box.type = _originalType;
                _box.preserveAspect = _originalAspect;
                _ownsImage = false;
            }
        }

        // WaitForEndOfFrame 뒤 현재 표면과 최종 글자 크기를 대조한다. 긴 글은 기존 맞춤 하한을 허용한다.
        public bool ProjectVisible => _frame == PlayDialogueFrame.Box && _root != null &&
            _box != null && _box.isActiveAndEnabled && !_box.canvasRenderer.cull &&
            (_group == null || _group.alpha > 0) && _line != null && _line.isActiveAndEnabled &&
            !_line.canvasRenderer.cull && _line.canvasRenderer.GetInheritedAlpha() > 0 &&
            _line.maxVisibleCharacters > 0 && _line.textInfo.characterCount > 0 &&
            Mathf.Approximately(_root.anchoredPosition.y, Shift) &&
            _box.overrideSprite == (_projectSprite != null ? _projectSprite : _box.sprite) &&
            (_projectSprite == null || (_box.type == Image.Type.Simple && !_box.preserveAspect && _box.color.a > 0)) &&
            _line.fontSize >= BodySize * (_fitLine ? PlayLineScroll.MinFontScale : 1f) - .01f &&
            _line.fontSize <= BodySize + .01f;

        #region 설정 · 테마

        /// <summary>사용자 글자 배율(UIContext.TextScale). 레이아웃(없으면 프리팹)의 크기에 곱한다.</summary>
        public void SetTextScale(float scale)
        {
            float next = scale > 0f ? scale : 1f;
            if (Mathf.Approximately(next, _textScale))
                return;

            _textScale = next;
            ApplyFontSizes();
        }

        /// <summary>대사창 그림의 불투명도(설정 · 대사창 불투명도). 글자는 그대로.</summary>
        public void SetOpacity(float opacity)
        {
            _opacity = Mathf.Clamp01(opacity);
            ApplyOpacity(_box);
            ApplyOpacity(_plateImage);
        }

        public void SetNextMarkerVisible(bool visible)
        {
            KedUIUtil.SetActive(_nextMarker, visible);
        }

        #endregion

        #region 글자 · 자리 · 보이기

        public void ApplyLayout(in PlayDialogueLayout layout)
        {
            ApplyFrame(layout.frame);
            ApplyLineLayout(layout);
            ApplyNameLayout(layout);
            ApplyColors(layout);

            _lineBaseSize = layout.lineFontSize;
            _nameBaseSize = layout.nameFontSize;
            RefreshProjectDialogue();
            ApplyFontSizes();
        }

        public void ResetTransform()
        {
            if (_root == null)
                return;

            _root.localPosition = Vector3.zero;
            _root.anchoredPosition = new Vector2(0, Shift);
        }

        /// <summary>줄과 이름을 넣는다. hideCharacters면 한 글자도 보이지 않게 둔다(타자기가 하나씩 연다).</summary>
        public void PrimeText(string text, string characterName, bool hasCharacterName, bool hideCharacters = true)
        {
            SetNextMarkerVisible(false);

            _line.text = text ?? string.Empty;
            _line.maxVisibleCharacters = hideCharacters ? 0 : int.MaxValue;
            FitLine();
            _line.ForceMeshUpdate();

            if (_name == null)
                return;

            bool showName = _usesName && hasCharacterName;

            if (showName)
            {
                _name.text = characterName ?? string.Empty;
                SetNameVisible(true);
                FitNameToText();
                return;
            }

            if (_clearNameWhenHidden)
                _name.text = string.Empty;

            SetNameVisible(false);
        }

        /// <summary>
        /// 초상 칸에 그림을 보인다. null이면 끈다. 칸은 대사창 그림 바로 위에 서고, 대사창의 자식이라 대사창과 함께 보이고 숨는다.
        /// 자리와 크기는 앱이 넘긴 readCell이 정한다(대사창 그림의 왼쪽 아래 귀 기준, 캔버스 px) — 칸이 프레임마다 다시 읽는다.
        /// 아래 · 옆은 찍힌 범위의 변에서 잘려 있고, 위로는 칸이 대사창 밖으로 솟는다(머리). 재질이 없으면 기본 UI 재질이다.
        /// </summary>
        public void SetPortrait(Texture texture, Func<Rect> readCell, Material material)
        {
            if (texture == null || readCell == null)
            {
                if (_portrait != null)
                    _portrait.enabled = false;

                return;
            }

            if (_portrait == null)
                CreatePortraitCell();

            _portrait.texture = texture;
            _portrait.material = material;
            _portraitCell.Bind(_box != null ? _box.rectTransform : null, readCell);
            _portrait.enabled = true;
        }

        /// <summary>
        /// 줄의 창과 스크롤을 묶는다 — 배치가 줄을 칸에 맞추라고 하면(fitLine) 글자를 줄이고, 그래도 넘치면 창 안에서 스크롤한다(PlayLineScroll).
        /// 줄 글자가 창의 자식이 아니면(옛 프리팹) 묶지 않는다. advance는 끌지 않은 클릭을 넘길 곳(진행 영역)이다.
        /// </summary>
        public void BindLineScroll(RectTransform viewport, RectTransform input, RectTransform thumb, RectTransform more, GameObject advance)
        {
            if (viewport == null || input == null || _line == null || _line.rectTransform.parent != viewport)
                return;

            if (!input.TryGetComponent(out PlayLineScroll scroll))
                scroll = input.gameObject.AddComponent<PlayLineScroll>();

            _lineViewport = viewport;
            _lineScroll = scroll;
            _lineScroll.Bind(viewport, _line, thumb, more, advance);
        }

        /// <summary>
        /// 초상의 창을 묶는다 — 초상 칸이 그 안에 서서 아래 · 옆이 대사창 모양으로 잘린다(위로는 솟는다). 칸을 세우기 전에 부른다.
        /// null이면(옛 프리팹) 묶지 않는다.
        /// </summary>
        public void BindPortraitMask(RectTransform mask)
        {
            _portraitMask = mask;
            _portraitMaskComponent = mask != null ? mask.GetComponent<Mask>() : null;
            _portraitMaskGraphic = mask != null ? mask.GetComponent<Graphic>() : null;
            ApplyPortraitMask();
        }

        // 창은 대사창 그림이 서는 틀(Box)에서만 자른다. 끌 때는 Mask와 그 그림을 함께 끈다 — 그림만 끄면 자식이 모두 가려지고,
        // Mask만 끄면 그림(흰 면)이 보인다.
        private void ApplyPortraitMask()
        {
            bool on = _frame == PlayDialogueFrame.Box;

            if (_portraitMaskComponent != null)
                _portraitMaskComponent.enabled = on;

            if (_portraitMaskGraphic != null)
                _portraitMaskGraphic.enabled = on;
        }

        private void CreatePortraitCell()
        {
            // 초상의 창이 있으면 그 안에 선다. 없으면 대사창 그림의 형제로, 바로 다음 순서에 선다 — 그림보다 위, 뒤의 형제(이름표 · 글자)보다 아래.
            // 초상의 창도 대사창 그림 바로 다음 형제라 그리는 차례는 같다.
            Transform parent = _portraitMask != null ? _portraitMask : _box != null ? _box.transform.parent : _root;
            int siblingIndex = _portraitMask != null ? 0 : _box != null ? _box.transform.GetSiblingIndex() + 1 : 0;

            GameObject go = new("PortraitCell", typeof(RectTransform), typeof(RawImage), typeof(PlayPortraitCell));
            RectTransform rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.SetSiblingIndex(siblingIndex);

            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = Vector2.zero;

            _portrait = go.GetComponent<RawImage>();
            _portrait.raycastTarget = false;
            _portraitCell = go.GetComponent<PlayPortraitCell>();
        }

        public void SetVisibleImmediate(bool visible)
        {
            KedUIUtil.SetActive(_root, true);
            SetShown(visible);
        }

        public void PrepareHidden()
        {
            KedUIUtil.SetActive(_root, true);
            SetShown(false);
        }

        /// <summary>보이기만 바꾼다(알파). 대사창은 입력을 받지 않는다 — 진행 클릭은 아래의 AdvanceArea가 받는다.</summary>
        public void SetShown(bool visible)
        {
            if (_group == null)
                return;

            _group.alpha = visible ? 1f : 0f;
            _group.interactable = false;
            _group.blocksRaycasts = false;

            if (_lineScroll != null)
                _lineScroll.SetShown(visible);
        }

        #endregion

        // 틀 — 대사창 그림과 이름표 판(Box) · 글만(None) · 가는 선과 그늘(Rule). 이름표 판은 SetNameVisible이 틀을 보고 켠다.
        private void ApplyFrame(PlayDialogueFrame frame)
        {
            _frame = frame;
            bool boxed = frame == PlayDialogueFrame.Box;

            if (_box != null)
                _box.enabled = boxed;

            KedUIUtil.SetActive(_rule, frame == PlayDialogueFrame.Rule);
            KedUIUtil.SetActive(_shade, frame == PlayDialogueFrame.Rule);
            ApplyPortraitMask();

            if (_name == null)
                return;

            if (!boxed)
            {
                if (!_nameColorOverridden)
                    _nameColorBefore = _name.color;

                _nameColorOverridden = true;
                _name.color = UnboxedNameColor;
            }
            else if (_nameColorOverridden)
            {
                _nameColorOverridden = false;
                _name.color = _nameColorBefore;
            }
        }

        private void ApplyLineLayout(in PlayDialogueLayout layout)
        {
            // 줄을 칸에 맞추는 배치면 배치의 칸은 줄의 창이 받고, 글자의 자리는 창 안에서 PlayLineScroll이 잡는다(FitLine — 글을 넣을 때).
            // 아니면 창은 판을 꽉 채우고 자르지 않으며 글자가 배치의 칸에 선다 — 지금까지와 같다.
            _fitLine = layout.fitLine && _lineScroll != null;

            if (_lineViewport != null)
            {
                if (_fitLine)
                    PlaceRect(_lineViewport, layout.lineAnchorMin, layout.lineAnchorMax, layout.linePivot, layout.lineAnchoredPosition, layout.lineSizeDelta);
                else
                    FillLineViewport();
            }

            if (!_fitLine)
            {
                if (_lineScroll != null)
                    _lineScroll.Release();

                PlaceRect(_line.rectTransform, layout.lineAnchorMin, layout.lineAnchorMax, layout.linePivot, layout.lineAnchoredPosition, layout.lineSizeDelta);
            }

            _line.alignment = layout.lineAlignment;
            _line.lineSpacing = layout.lineSpacing;
            _line.paragraphSpacing = layout.paragraphSpacing;
            _line.margin = layout.lineMargin;
            _line.overflowMode = layout.lineOverflowMode;
            _line.textWrappingMode = layout.lineTextWrappingMode;
        }

        private static void PlaceRect(RectTransform rect, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPosition, Vector2 sizeDelta)
        {
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = pivot;
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = sizeDelta;
        }

        // 줄의 창을 판 전체로 — 자르지 않을 때. 줄 글자의 자리가 판에서 잰 것과 같아진다.
        private void FillLineViewport()
            => PlaceRect(_lineViewport, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

        // 줄을 칸에 맞춘다(배치가 켰을 때) — 글자를 줄이고, 그래도 넘치면 창 안에서 스크롤한다. 글 · 글자 크기가 바뀔 때마다 부른다.
        private void FitLine()
        {
            if (_fitLine && _line != null)
                _lineScroll.Fit(BodySize);
        }

        private void ApplyNameLayout(in PlayDialogueLayout layout)
        {
            _usesName = layout.useName && _name != null;
            _clearNameWhenHidden = layout.clearNameWhenHidden;

            if (_name == null)
                return;

            SetNameVisible(_usesName);

            if (!_usesName)
                return;

            RectTransform rect = _name.rectTransform;

            rect.anchorMin = layout.nameAnchorMin;
            rect.anchorMax = layout.nameAnchorMax;
            rect.pivot = layout.namePivot;
            rect.anchoredPosition = layout.nameAnchoredPosition;
            rect.sizeDelta = layout.nameSizeDelta;

            _name.alignment = layout.nameAlignment;
            _name.margin = layout.nameMargin;
            _name.overflowMode = layout.nameOverflowMode;
            _name.textWrappingMode = layout.nameTextWrappingMode;

            _nameBaseOffsetMax = rect.offsetMax;
            FitPlateToName(rect);
        }

        private void ApplyFontSizes()
        {
            if (_line != null)
                _line.fontSize = BodySize;

            if (_name != null)
                _name.fontSize = _nameBaseSize * _textScale;

            FitLine();
            FitNameToText();
        }

        /// <summary>
        /// 이름 칸과 이름표를 이름의 길이에 맞춘다. 배치가 정한 칸에 들어가면 그대로, 넘치면 칸을 오른쪽으로 늘린다(왼쪽 끝은 그대로).
        /// 늘린 판이 상한(대사창 그림 폭의 절반)에 닿으면 칸은 거기서 멈추고 글자를 줄인다. 이름이 바뀔 때마다 배치의 칸 · 글자 크기에서 다시 잰다.
        /// </summary>
        private void FitNameToText()
        {
            if (_name == null || !_usesName)
                return;

            RectTransform rect = _name.rectTransform;
            rect.offsetMax = _nameBaseOffsetMax;
            _name.fontSize = _nameBaseSize * _textScale;

            string text = _name.text;

            if (!string.IsNullOrEmpty(text))
            {
                float baseWidth = rect.rect.width;
                float margin = _name.margin.x + _name.margin.z;
                float textWidth = _name.GetPreferredValues(text, float.PositiveInfinity, float.PositiveInfinity).x;
                float needed = textWidth + margin;

                if (needed > baseWidth)
                {
                    float maxWidth = Mathf.Max(baseWidth, MaxPlateWidth() - PlatePadMin.x - PlatePadMax.x);
                    float width = Mathf.Min(needed, maxWidth);

                    rect.offsetMax = _nameBaseOffsetMax + new Vector2(width - baseWidth, 0f);

                    if (needed > width && textWidth > 0f)
                        _name.fontSize *= Mathf.Max(0f, width - margin) / textWidth;
                }
            }

            FitPlateToName(rect);
        }

        // 이름표 판 전체 폭의 상한.
        private float MaxPlateWidth()
        {
            float boxWidth = _box != null ? _box.rectTransform.rect.width : 0f;
            return boxWidth > 0f ? boxWidth * PlateMaxWidthOfBox : PlateMaxWidthFallback;
        }

        // 이름표 판은 이름 글자와 같은 앵커·자리에 두고 시안의 여백만큼 넓힌다.
        private void FitPlateToName(RectTransform nameRect)
        {
            if (_plate == null)
                return;

            _plate.anchorMin = nameRect.anchorMin;
            _plate.anchorMax = nameRect.anchorMax;
            _plate.pivot = nameRect.pivot;
            _plate.anchoredPosition = nameRect.anchoredPosition;
            _plate.sizeDelta = nameRect.sizeDelta;

            _plate.offsetMin -= PlatePadMin;
            _plate.offsetMax += PlatePadMax;

            // 9분할 그림은 그림의 높이가 판 높이에 맞는 배율로 그린다 — 양 끝(기운 변 · 무늬)이 찌그러지지 않는다.
            if (_plateImage != null && _plateImage.type == Image.Type.Sliced && _plateImage.sprite != null)
            {
                float height = _plate.rect.height;

                if (height > 0f)
                    _plateImage.pixelsPerUnitMultiplier = _plateImage.sprite.rect.height / height;
            }
        }

        private void SetNameVisible(bool visible)
        {
            KedUIUtil.SetActive(_name, visible);
            KedUIUtil.SetActive(_plate, visible && _frame == PlayDialogueFrame.Box);
        }

        // 박스 그림의 불투명도 = 레이아웃이 정한 알파(정하지 않았으면 1) × 사용자의 대사창 불투명도.
        private void ApplyOpacity(Image image)
        {
            if (image == null)
                return;

            Color color = image.color;
            color.a = (image == _box ? _boxAlpha : 1f) * _opacity;
            image.color = color;
        }

        private void ApplyColors(in PlayDialogueLayout layout)
        {
            if (_box != null)
            {
                if (layout.overrideBoxColor)
                {
                    if (!_boxColorOverridden)
                        _boxColorBefore = _box.color;

                    _boxColorOverridden = true;
                    _boxAlpha = layout.boxColor.a;
                    _box.color = layout.boxColor;
                }
                else if (_boxColorOverridden)
                {
                    _boxColorOverridden = false;
                    _boxAlpha = 1f;
                    _box.color = _boxColorBefore;
                }

                ApplyOpacity(_box);
            }

            if (_line != null)
            {
                if (layout.overrideLineColor)
                {
                    if (!_lineColorOverridden)
                        _lineColorBefore = _line.color;

                    _lineColorOverridden = true;
                    _line.color = layout.lineColor;
                }
                else if (_lineColorOverridden)
                {
                    _lineColorOverridden = false;
                    _line.color = _lineColorBefore;
                }
            }
        }
    }

    /// <summary>대사창의 틀 — 글 둘레에 무엇을 그리는가. 재생 런타임의 DialogueBoxFrame과 같은 차례다.</summary>
    public enum PlayDialogueFrame
    {
        Box = 0,    // 대사창 그림과 이름표 판
        None = 1,   // 글만 — 자막
        Rule = 2,   // 이름 아래의 가는 선과 글 뒤의 그늘 — 판 없는 대사
    }

    /// <summary>대사창 글자의 자리 · 크기 · 정렬. 앱이 연출 프리셋(ked: 대사창 배치 DB의 한 항목)에서 채워 넘긴다.</summary>
    public struct PlayDialogueLayout
    {
        // 틀. 기본은 대사창 그림과 이름표 판이다.
        public PlayDialogueFrame frame;

        // 줄을 칸에 맞춘다 — 글자를 줄이고(하한까지), 그래도 넘치면 칸 안에서 스크롤한다(PlayLineScroll). 대사창 그림이 있는 배치에서 켠다.
        public bool fitLine;

        // 박스 그림 · 줄 글자의 색. override가 꺼져 있으면 건드리지 않는다(프리팹 · 테마의 색).
        public bool overrideBoxColor;
        public Color boxColor;
        public bool overrideLineColor;
        public Color lineColor;

        public Vector2 lineAnchorMin;
        public Vector2 lineAnchorMax;
        public Vector2 linePivot;
        public Vector2 lineAnchoredPosition;
        public Vector2 lineSizeDelta;
        public TextAlignmentOptions lineAlignment;
        public float lineSpacing;
        public float paragraphSpacing;
        public Vector4 lineMargin;
        public TextOverflowModes lineOverflowMode;
        public TextWrappingModes lineTextWrappingMode;
        public float lineFontSize;

        public bool useName;
        public bool clearNameWhenHidden;
        public Vector2 nameAnchorMin;
        public Vector2 nameAnchorMax;
        public Vector2 namePivot;
        public Vector2 nameAnchoredPosition;
        public Vector2 nameSizeDelta;
        public TextAlignmentOptions nameAlignment;
        public Vector4 nameMargin;
        public TextOverflowModes nameOverflowMode;
        public TextWrappingModes nameTextWrappingMode;
        public float nameFontSize;
    }
}
