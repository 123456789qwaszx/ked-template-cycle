using System;
using System.Collections.Generic;
using UnityEngine;
using TMPro;

namespace Ked.Samples.UI
{
    /// <summary>
    /// Cycle의 Resources/KedUI/KedUICanvas 프리팹에서 화면을 등록한다.
    /// Prepare()가 UIPF(층 · 문맥 · UIManager · 화면 등록 · UI 글자 표)와 흐름(KedUIFlow)을 세우고,
    /// 재생 조립에 건넬 것(대사창 · 선택지 상자 어댑터, 선택지 항목 프리팹, 대사창 레이아웃 DB)을 내준다.
    /// 흐름에는 Unity 수명(Update · OnDestroy)만 이어 준다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class KedUIHost : MonoBehaviour
    {
        public const string ResourcePath = "KedUI/KedUICanvas";

        [SerializeField] private Font headingFont;
        [SerializeField] private TMP_FontAsset fallbackFont;
        private TMP_FontAsset _heading;
        private float _lastClick = -1;

        private bool AcceptClick()
        {
            if (!Application.isFocused || Time.unscaledTime - _lastClick < .22f) return false;
            _lastClick = Time.unscaledTime;
            return true;
        }

        [Header("UIPF 층")]
        [SerializeField] private RectTransform rootLayer;
        [SerializeField] private RectTransform panelLayer;
        [SerializeField] private RectTransform overlayLayer;
        [Tooltip("Panel 스택에서 살아 있는(보이는) 깊이. 맨 위 + 그 아래 하나.")]
        [SerializeField, Min(1)] private int panelKeepAliveDepth = 2;

        [Header("UIPF 테마")]
        [SerializeField] private UIFontSet fontSet;
        [SerializeField] private string themeId = "Light";
        [Tooltip("UI 글자 표의 언어 열(ko-KR · en-US). 긴 영어 글자 확인용으로 바꿔 볼 수 있다.")]
        [SerializeField] private string localeId = "ko-KR";
        [SerializeField] private TextAsset texts;
        [Tooltip("각 화면의 UIViewKey와 일치하는 Presentation을 연결합니다.")]
        [SerializeField] private UIPresentationSpec[] presentations = Array.Empty<UIPresentationSpec>();

        [Header("재생 쪽에 넘기는 것")]
        [Tooltip("선택지 항목 프리팹(진행 예제의 CustomOptionItem). 새 그림으로 빌더가 만든다.")]
        [SerializeField] private CustomOptionItem optionItemPrefab;
        [Tooltip("새 대사창에 맞춘 연출 프리셋 DB. 대본의 surface_layout 키는 옛 DB와 같다.")]
        [SerializeField] private DialogueSurfaceLayoutPresetDBSO surfaceLayoutDb;

        private UIManager _ui;
        private Localizer _localizer;
        private ViewTexts _viewTexts;
        private readonly Dictionary<string, UIPresentationSpec> _presentationById = new(StringComparer.Ordinal);
        private readonly Dictionary<Type, UIPresentationSpec> _presentationByType = new();

        public KedUIFlow Flow { get; private set; }

        public PlayScreenAdapters Adapters { get; private set; }

        // 기존 UI를 참조하는 도구도 재생과 같은 어댑터를 쓴다.
        public IPresentationDialogueBoxView DialogueBox => Adapters?.DialogueBox;
        public IChapterOptionsBoxView OptionsBox => Adapters?.OptionsBox;
        public IPresentationStackView Stack => Adapters?.Stack;
        public IPresentationMessengerView Messenger => Adapters?.Messenger;

        public CustomOptionItem OptionItemPrefab => optionItemPrefab;
        public DialogueSurfaceLayoutPresetDBSO SurfaceLayoutDb => surfaceLayoutDb;

        /// <summary>화면을 세운다. 연출 조립(SampleBootstrap.AssemblePresentation)보다 먼저.</summary>
        public void Prepare()
        {
            if (Flow != null)
                return;

            foreach (UIPresentationSpec spec in presentations)
            {
                if (spec != null && !string.IsNullOrWhiteSpace(spec.presentationId))
                    _presentationById[spec.presentationId.Trim()] = spec;
            }

            UIContext context = new(themeId, localeId);
            UIResolver resolver = new(context, new UIThemeAssets(fontSet, null, null));

            _ui = new UIManager(
                rootLayer,
                panelLayer,
                resolver,
                new UIPresentationApplier(),
                panelKeepAliveDepth,
                coveredPanelAlpha: 1f,
                overlayLayer: overlayLayer);

            List<UIBase> views = RegisterViews();
            _heading = TMP_FontAsset.CreateFontAsset(headingFont);
            if (_heading != null) _heading.fallbackFontAssetTable = new List<TMP_FontAsset> { fallbackFont };
            foreach (var heading in GetComponentsInChildren<CycleHeading>(true))
                heading.Bind(_heading);
            foreach (var button in GetComponentsInChildren<CycleButtonLook>(true))
                button.Initialize(AcceptClick);

            PlayScreen play = _ui.GetUI<PlayScreen>();
            if (play == null)
                throw new InvalidOperationException("[Cycle] KedUICanvas 프리팹의 PlayScreen 등록을 확인하세요.");

            Adapters = new PlayScreenAdapters(play, optionItemPrefab);

            _localizer = new Localizer(texts != null ? texts.text : string.Empty, localeId);
            _viewTexts = new ViewTexts(views, _localizer);

            Flow = new KedUIFlow(_ui, _localizer, PresentationOf);

            if (TryGetComponent(out UIDisplayRefreshDriver driver))
                driver.Initialize(_ui);
        }

        // Unity 입력은 여기서 읽고 흐름에는 이벤트로 넘긴다. 무엇을 닫을지는 흐름이 정한다.
        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.Escape))
                Flow?.OnCancelPressed();

            // 재생 상태에는 바뀜을 알리는 이벤트가 없어 매 프레임 맞춘다.
            Flow?.SyncPlaybackState();
        }

        private void LateUpdate() => Flow?.SyncPlayView();

        private void OnDestroy()
        {
            Flow?.Dispose();
            _viewTexts?.Dispose();
            if (_heading != null) Destroy(_heading);
        }

        // 층 아래의 화면(Root · Panel · Page · Overlay)을 모두 등록하고 감춘다. 위젯(카드·줄)은 화면의 일부라 등록하지 않는다.
        private List<UIBase> RegisterViews()
        {
            var views = new List<UIBase>();

            foreach (UIBase view in GetComponentsInChildren<UIBase>(includeInactive: true))
            {
                if (view is not (IUIRoot or IUIPanel or IUIPage or IUIOverlay))
                    continue;

                _ui.Register(view);
                views.Add(view);

                if (view.gameObject.activeSelf)
                    view.gameObject.SetActive(false);
            }

            return views;
        }

        private UIPresentationSpec PresentationOf(Type viewType)
        {
            if (_presentationByType.TryGetValue(viewType, out UIPresentationSpec spec))
                return spec;

            string key = UIViewKey.Of(viewType);

            if (!_presentationById.TryGetValue(key, out spec) || spec == null)
                throw new InvalidOperationException($"[Cycle] KedUICanvas에 {key} Presentation을 연결하세요.");

            _presentationByType[viewType] = spec;
            return spec;
        }
    }
}
