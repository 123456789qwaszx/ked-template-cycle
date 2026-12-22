using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Ked.Samples.UI
{
    [UIViewKey("Cycle.Harbor")]
    public sealed class CycleScreen : UIRoot<CycleScreen.Refs>
    {
        public enum Refs { }
        [SerializeField] private Sprite[] art;
        [SerializeField] private TMP_FontAsset body;
        [SerializeField] private Font heading;
        private TMP_FontAsset _serif;
        private readonly Dictionary<string, Sprite> _sprites = new();
        private RectTransform _page;
        private float _lastClick = -1;
        private Image _harbor, _portrait;
        private int _revision;
        public static readonly Color Ink = new Color32(18, 61, 64, 255);
        public static readonly Color Paper = new Color32(255, 250, 237, 255);
        public static readonly Color Coral = new Color32(161, 63, 47, 255);
        private static readonly Color Gold = new Color32(248, 223, 156, 255);

        protected override void OnInitialize()
        {
            foreach (var s in art) _sprites.Add(s.name, s);
            _serif = TMP_FontAsset.CreateFontAsset(heading);
            if (_serif != null) _serif.fallbackFontAssetTable = new List<TMP_FontAsset> { body };
        }

        protected override void OnDestroy()
        {
            if (_serif != null) Destroy(_serif);
            base.OnDestroy();
        }

        internal TMP_FontAsset HeadingFont => _serif;

        internal void BindLetter(PlayScreen play, PresentationRuntime runtime)
        {
            Button fold = play.FoldButton;
            fold.gameObject.AddComponent<CycleButtonLook>().Setup(this, "action", fold,
                play.FoldFocus, play.FoldText, play.FoldIcon, true);
            fold.onClick.AddListener(() =>
            {
                if (!Application.isFocused || Time.unscaledTime - _lastClick < .22f) return;
                _lastClick = Time.unscaledTime;
                runtime.AdvanceDispatcher.DispatchAdvance();
            });
        }

        internal Sprite Art(string key) => _sprites[key];

        // 기본 캔버스는 1600×900 Expand다. 종이와 글자는 항상 16:9 안전 영역 안에 둔다.
        internal static RectTransform Box(Transform parent, string name, float x, float y, float w, float h)
        {
            var r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            r.SetParent(parent, false);
            r.anchorMin = r.anchorMax = new Vector2(.5f, .5f);
            r.sizeDelta = new Vector2(w, h);
            r.anchoredPosition = new Vector2(x, -y);
            return r;
        }

        internal static void Fill(RectTransform r)
        {
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.offsetMin = r.offsetMax = Vector2.zero;
        }

        internal Image ImageAt(Transform parent, string key, float x, float y, float w, float h, Color? tint = null)
        {
            var image = Box(parent, key ?? "Shade", x, y, w, h).gameObject.AddComponent<Image>();
            image.raycastTarget = false;
            if (key != null)
            {
                image.sprite = Art(key);
                if (image.sprite.border != Vector4.zero) image.type = Image.Type.Sliced;
                else image.preserveAspect = key.StartsWith("icon_");
            }
            image.color = tint ?? Color.white;
            return image;
        }

        internal TMP_Text Label(Transform parent, string text, float x, float y, float w, float h, int size,
            Color color, bool serif = false)
        {
            var t = Box(parent, "Label", x, y, w, h).gameObject.AddComponent<TextMeshProUGUI>();
            t.font = serif && _serif != null ? _serif : body;
            t.color = color;
            t.raycastTarget = false;
            t.alignment = TextAlignmentOptions.Center;
            t.enableAutoSizing = true;
            t.fontSizeMin = Mathf.Min(17, size);
            t.fontSizeMax = t.fontSize = size;
            t.textWrappingMode = TextWrappingModes.Normal;
            t.richText = false;
            t.text = text;
            return t;
        }

        internal Button ActionButton(Transform parent, string text, float x, float y, float w, float h,
            Action action, string icon = null, string shape = "action", bool primary = false)
        {
            var plate = ImageAt(parent, shape == "pin" ? "pin" : shape + "_idle", x, y, w, h);
            plate.raycastTarget = true;
            var button = plate.gameObject.AddComponent<Button>();
            button.targetGraphic = plate;
            button.transition = Selectable.Transition.None;
            button.interactable = action != null;
            var focus = ImageAt(plate.transform, "frame_focus", 0, 0, w+9, h+9);
            var label = text.Length == 0 ? null :
                Label(plate.transform, text, icon == null ? 0 : 19, 0, w-58, h-14, 26, Ink);
            var glyph = icon == null ? null :
                ImageAt(plate.transform, "icon_" + icon, text.Length == 0 ? 0 : -w*.29f, shape == "pin" ? -9 : 0, 32, 32);
            plate.gameObject.AddComponent<CycleButtonLook>().Setup(this, shape, button, focus, label, glyph, primary);
            button.onClick.AddListener(() =>
            {
                if (!Application.isFocused || Time.unscaledTime - _lastClick < .22f) return;
                _lastClick = Time.unscaledTime;
                action?.Invoke();
            });
            return button;
        }

        internal static bool ButtonOwnsSubmit()
        {
            var selected = EventSystem.current?.currentSelectedGameObject;
            return selected != null && selected.activeInHierarchy && selected.GetComponent<Selectable>() != null &&
                (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.KeypadEnter));
        }

        public void ResetPage()
        {
            if (_page != null)
            {
                _page.gameObject.SetActive(false);
                Destroy(_page.gameObject);
            }
            _page = Box(transform, "Harbor", 0, 0, 1600, 900);
            _harbor = _portrait = null;
            _pins = null;
        }

        private void Landscape(bool portrait, bool ending = false)
        {
            _harbor = ImageAt(_page, null, 0, 0, 1600, 900);
            var fit = _harbor.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectRatio = 16f/9f;
            fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            ImageAt(_page, null, 0, 0, 5000, 5000, new Color(.02f,.10f,.13f,ending ? .5f : .11f));
            if (ending) ImageAt(_page, "fade", -340, 0, 1510, 930);
            if (portrait) _portrait = ImageAt(_page, null, 353, 229, 906, 1359);
            RefreshPictures();
        }

        private void RefreshPictures()
        {
            _revision = ProjectPictures.Revision;
            _harbor.sprite = ProjectPictures.Resolve("backgrounds", "harbor");
            if (_portrait != null) _portrait.sprite = ProjectPictures.ResolveFile("portraits/seoha/a/01.png");
        }

        private void LateUpdate()
        {
            if (_harbor == null) return;
            if (_revision != ProjectPictures.Revision) RefreshPictures();
            // 핀과 배경을 같은 좌표계에 유지한다. 가로로 긴 창에는 양쪽을 더 보여 준다.
            var area = ((RectTransform)transform).rect.size;
            float zoom = Mathf.Max(1, area.x / 1600f, area.y / 900f);
            _harbor.rectTransform.localScale = Vector3.one * zoom;
            if (_pins != null) _pins.localScale = Vector3.one * zoom;
        }

        public void Title(Action start, Action resume, Action load, Action settings, string warning)
        {
            Landscape(true);
            var card = ImageAt(_page, "sheet_paper", -402, 0, 565, 752).transform;
            ImageAt(card, "ribbon", 212, -325, 70, 103);
            Label(card, "바 닷 마 을 의  짧 은  봄", 0, -246, 422, 48, 20, Coral);
            Label(card, "사흘의 책갈피", 0, -153, 506, 116, 72, Ink, true);
            Label(card, "벚꽃이 지기 전, 세 번의 오후가 남았다.", 0, -67, 484, 54, 20, Ink);
            ImageAt(card, "rule", 0, -7, 249, 16);
            var first = ActionButton(card, "처음부터", 0, 77, 430, 80, start, "play", primary:true);
            ActionButton(card, "이어하기", 0, 170, 430, 80, resume, "bookmark");
            ActionButton(card, "불러오기", 0, 263, 430, 80, load, "load");
            if (warning != null) Label(card, warning, 0, 330, 503, 46, 17, Coral);
            ActionButton(_page, "", 622, -370, 76, 76, settings, "settings", "round");
            ActionButton(_page, "", 710, -370, 76, 76, Application.Quit, "close", "round");
            first.Select();
        }

        private RectTransform _pins;
        public void Map(int day, Action<string> visit, Action load, Action menu)
        {
            Landscape(false);
            _pins = Box(_page, "Locations", 0, 0, 1600, 900);
            ImageAt(_page, "fade", 0, 204, 3200, 516);
            var date = ImageAt(_page, "sheet_jade", -563, -361, 362, 88).transform;
            Label(date, $"{day:00} 일차", -92, 0, 146, 58, 31, Gold, true);
            ImageAt(date, "icon_sun", -6, 0, 30, 30, Gold);
            Label(date, "자유 시간", 81, 0, 139, 58, 25, Paper);
            ActionButton(_page, "", 622, -362, 72, 72, load, "bookmark", "round");
            ActionButton(_page, "", 710, -362, 72, 72, menu, "menu", "round");
            Label(_page, "오늘은 어디로 갈까?", 0, 196, 800, 65, 42, Paper, true)
                .gameObject.AddComponent<Shadow>().effectDistance = new Vector2(1,-3);
            Button Place(string key, string name, string description, string icon, int x, int pin)
            {
                Action go = () => visit(key);
                ActionButton(_pins, "", pin, -44, 84, 104, go, icon, "pin");
                var card = ActionButton(_page, "", x, 311, 600, 149, go);
                var t = card.transform;
                ImageAt(t, "icon_" + icon, -225, 0, 46, 46, Coral);
                Label(t, name, -56, -19, 302, 54, 32, Ink, true).alignment = TextAlignmentOptions.Left;
                Label(t, description, -22, 24, 370, 42, 19, Ink).alignment = TextAlignmentOptions.Left;
                Label(t, "방문", 200, 0, 74, 50, 22, Coral);
                ImageAt(t, "icon_arrow", 249, 0, 24, 24, Coral);
                return card;
            }
            var library = Place("library", "도서관", "햇살이 드는 창가에서 책을 읽는다.", "book", -380, -435);
            Place("cafe", "카페", "바다가 보이는 테라스에서 차를 마신다.", "cup", 380, 540);
            library.Select();
        }

        public void Ending(bool together, Action home)
        {
            Landscape(together, true);
            Label(_page, together ? "세 번째 오후  ·  동행" : "세 번째 오후  ·  혼자", -373, -183, 680, 52, 23, Gold);
            Label(_page, together ? "나란히 걷는 길" : "빈 페이지 한 장", -373, -79, 705, 114, 70, Paper, true);
            Label(_page, together ? "마지막 배가 떠나고도\n우리는 한참을 더 걸었다." : "혼자 남은 선착장에서\n나는 다음 봄의 첫 문장을 썼다.",
                -373, 49, 685, 136, 31, Paper, true).lineSpacing = 16;
            ActionButton(_page, "타이틀로", -373, 202, 326, 82, home, "home").Select();
        }

        public void Problem(string message, Action retry, Action close)
        {
            ImageAt(_page, null, 0, 0, 5000, 5000, Ink);
            ImageAt(_page, "sheet_paper", 0, 0, 975, 520);
            Label(_page, "잠시 책을 덮었습니다", 0, -150, 850, 80, 48, Ink, true);
            Label(_page, message, 0, -20, 828, 140, 25, Ink);
            ActionButton(_page, "다시 시도", -172, 141, 309, 74, retry, primary:true).Select();
            ActionButton(_page, "돌아가기", 172, 141, 309, 74, close);
        }
    }
}
