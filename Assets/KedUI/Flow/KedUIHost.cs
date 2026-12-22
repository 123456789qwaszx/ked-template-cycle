using System;
using System.Collections.Generic;
using UnityEngine;
using TMPro;

namespace Ked.Samples.UI
{
    /// <summary>
    /// Cycle의 씬에 배치된 KedUICanvas에서 화면을 등록한다.
    /// Prepare()가 UIPF(층 · 문맥 · UIManager · 화면 등록 · UI 글자 표)와 흐름(KedUIFlow)을 세우고,
    /// 재생 조립에 건넬 것(대사창 · 선택지 상자 어댑터, 선택지 항목 프리팹, 대사창 레이아웃 DB)을 내준다.
    /// 흐름에는 Unity 수명(Update · OnDestroy)만 이어 준다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class KedUIHost : MonoBehaviour
    {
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

            var problems = new List<string>();
            var views = CheckScreens(problems, _presentationByType);
            if (problems.Count > 0)
                throw new InvalidOperationException("[Cycle] KedUICanvas\n" + string.Join("\n", problems));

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

            RegisterViews(views);
            _heading = TMP_FontAsset.CreateFontAsset(headingFont);
            if (_heading != null) _heading.fallbackFontAssetTable = new List<TMP_FontAsset> { fallbackFont };
            foreach (var heading in GetComponentsInChildren<CycleHeading>(true))
                heading.Bind(_heading);
            foreach (var button in GetComponentsInChildren<CycleButtonLook>(true))
                button.Initialize(AcceptClick);

            PlayScreen play = _ui.GetUI<PlayScreen>();
            if (play == null)
                throw new InvalidOperationException("[Cycle] KedUICanvas의 PlayScreen 등록을 확인하세요.");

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
            if (Input.GetKeyDown(KeyCode.Escape) || Input.GetMouseButtonDown(1))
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

        public IReadOnlyList<UIPresentationSpec> Presentations => presentations;

        // 에디터 검사와 실제 등록에서 동일한 화면 및 연결을 사용한다.
        public List<UIBase> CheckScreens(List<string> problems) => CheckScreens(problems, null);

        private List<UIBase> CheckScreens(List<string> problems, Dictionary<Type, UIPresentationSpec> bindings)
        {
            bindings?.Clear();
            var layers = new HashSet<RectTransform>();
            void CheckLayer(RectTransform layer, string field)
            {
                if (layer == null || layer == transform || !layer.IsChildOf(transform) || !layers.Add(layer))
                    problems.Add($"{field}에 서로 다른 캔버스 하위 레이어를 연결하세요.");
            }
            CheckLayer(rootLayer, nameof(rootLayer));
            CheckLayer(panelLayer, nameof(panelLayer));
            CheckLayer(overlayLayer, nameof(overlayLayer));
            if (optionItemPrefab == null) problems.Add("선택지 프리팹을 연결하세요.");
            if (headingFont == null || fallbackFont == null) problems.Add("제목과 대체 글꼴을 연결하세요.");

            var specs = new Dictionary<string, UIPresentationSpec>(StringComparer.Ordinal);
            for (int i = 0; i < presentations.Length; i++)
            {
                var spec = presentations[i];
                if (spec == null || string.IsNullOrWhiteSpace(spec.presentationId))
                    problems.Add($"presentations[{i}]에 ID가 있는 Presentation을 연결하세요.");
                else if (!specs.TryAdd(spec.presentationId, spec))
                    problems.Add($"중복된 Presentation {spec.presentationId}");
            }

            var views = new List<UIBase>();
            var keys = new HashSet<string>(StringComparer.Ordinal);
            foreach (var view in GetComponentsInChildren<UIBase>(true))
            {
                if (view is not (IUIRoot or IUIPanel or IUIPage or IUIOverlay)) continue;
                views.Add(view);
                string key = UIViewKey.Of(view);
                if (!keys.Add(key)) problems.Add($"중복된 화면 {key}");
                if (!specs.TryGetValue(key, out var spec)) problems.Add($"Presentation 연결 누락 {key}");
                else if (bindings != null) bindings[view.GetType()] = spec;
            }
            foreach (string key in specs.Keys)
                if (!keys.Contains(key)) problems.Add($"연결된 화면 없음 {key}");
            foreach (var required in new[] { typeof(CycleTitle), typeof(PlayScreen) })
                if (!views.Exists(v => v.GetType() == required)) problems.Add($"필수 화면 누락 {required.Name}");
            return views;
        }

        private void RegisterViews(List<UIBase> views)
        {
            foreach (var view in views)
            {
                // 씬에서 작업용으로 옮긴 최상위 화면만 원점에 맞춘다.
                if (view.transform.parent == rootLayer || view.transform.parent == panelLayer ||
                    view.transform.parent == overlayLayer)
                    ((RectTransform)view.transform).anchoredPosition = Vector2.zero;
                _ui.Register(view);

                if (view.gameObject.activeSelf)
                    view.gameObject.SetActive(false);
            }
        }

        private UIPresentationSpec PresentationOf(Type viewType)
        {
            if (_presentationByType.TryGetValue(viewType, out var spec) && spec != null) return spec;
            throw new InvalidOperationException($"[Cycle] 등록되지 않은 화면 {UIViewKey.Of(viewType)}");
        }
    }
}
