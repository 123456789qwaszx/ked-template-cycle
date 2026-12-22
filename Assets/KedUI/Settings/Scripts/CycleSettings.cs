using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Ked.Samples.UI
{
    [UIViewKey("Cycle.Settings")]
    public sealed class CycleSettings : UIPanel<CycleSettings.Refs>
    {
        public enum Refs { }
        private CycleScreen _art;
        private EllipsisBreathTypewriter _writer;
        private AudioSystem _audio;
        private PlaybackRuntimeState _state;
        private Action _close;
        private RectTransform _card;
        private const string Pref = "cycle.options.1";
        [Serializable] private class Values
        {
            public float cps = 30, delay = 1.5f, music = .65f, fx = .75f;
            public int resolution;
        }
        private Values _draft, _saved;
        private readonly string[] _modes = { "창  1280 × 720", "창  1600 × 900", "창  1920 × 1080", "전체 화면" };
        public void Configure(CycleScreen art, EllipsisBreathTypewriter writer, AudioSystem audio, PlaybackRuntimeState state)
        {
            _art = art;
            _writer = writer;
            _audio = audio;
            _state = state;
            try { _saved = JsonUtility.FromJson<Values>(PlayerPrefs.GetString(Pref, "")); }
            catch (ArgumentException) { _saved = null; }
            _saved ??= new Values();
            _saved.resolution = Mathf.Clamp(_saved.resolution, 0, _modes.Length - 1);
            _saved.cps = Mathf.Clamp(_saved.cps, 10, 90);
            _saved.delay = Mathf.Clamp(_saved.delay, .5f, 5f);
            _saved.music = Mathf.Clamp01(_saved.music);
            _saved.fx = Mathf.Clamp01(_saved.fx);
            Apply(_saved);
            if (PlayerPrefs.HasKey(Pref) && Environment.GetEnvironmentVariable("KED_VERIFY_LAUNCH") != "1")
                SetDisplay(_saved);
        }
        private void Apply(Values v)
        {
            _writer.unitsPerSecond = v.cps;
            _state.PlaybackSettings.autoModeDelaySeconds = v.delay;
            _audio.Volume?.SetBgmVolume(v.music);
            _audio.Volume?.SetSfxVolume(v.fx);
        }
        private static void SetDisplay(Values v)
        {
            if (Application.isEditor) return;
            int width = new[] {1280,1600,1920,Screen.currentResolution.width}[v.resolution];
            int height = v.resolution == 3 ? Screen.currentResolution.height : width * 9 / 16;
            if (width > Screen.currentResolution.width || height > Screen.currentResolution.height)
            {
                width = Mathf.Min(1280, Screen.currentResolution.width);
                height = Mathf.Min(width * 9 / 16, Screen.currentResolution.height);
                v.resolution = 0;
            }
            Screen.SetResolution(width, height, v.resolution == 3 ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);
        }
        public void Edit(Action close)
        {
            _close = close;
            _draft = JsonUtility.FromJson<Values>(JsonUtility.ToJson(_saved));
            if (_card != null) { _card.gameObject.SetActive(false); Destroy(_card.gameObject); }
            _card = CycleScreen.Box(transform, "Preferences", 0, 0, 1120, 808);
            _art.ImageAt(_card, null, 0, 0, 5000, 5000, new Color(.02f,.12f,.15f,.69f)).raycastTarget = true;
            _art.ImageAt(_card, "sheet_paper", 0, 0, 1120, 808).raycastTarget = true;
            _art.Label(_card, "환경설정", 0, -311, 850, 85, 48, CycleScreen.Ink, true);
            _art.ImageAt(_card, "rule", 0, -251, 304, 17);
            var first = Row("글자 속도", -183, d => _draft.cps = Mathf.Clamp(_draft.cps + d*5, 10, 90), () => $"{_draft.cps:0} 글자 / 초");
            Row("자동 진행 간격", -91, d => _draft.delay = Mathf.Clamp(_draft.delay + d*.5f, .5f, 5), () => $"{_draft.delay:F1} 초");
            Row("배경음악", 1, d => _draft.music = Mathf.Clamp01(_draft.music + d*.05f), () => $"{_draft.music:P0}");
            Row("효과음", 93, d => _draft.fx = Mathf.Clamp01(_draft.fx + d*.05f), () => $"{_draft.fx:P0}");
            Row("화면 크기", 185, d => _draft.resolution = (_draft.resolution + d + _modes.Length)%_modes.Length, () => _modes[_draft.resolution]);
            _art.ActionButton(_card, "취소", -157, 305, 280, 78, Cancel);
            _art.ActionButton(_card, "적용", 157, 305, 280, 78, Save, "check", primary:true);
            first.Select();
        }

        private Button Row(string name, int y, Action<int> change, Func<string> value)
        {
            _art.Label(_card, name, -264, y, 316, 56, 27, CycleScreen.Ink).alignment = TextAlignmentOptions.Left;
            TMP_Text label = _art.Label(_card, value(), 157, y, 358, 57, 26, CycleScreen.Ink);
            void Adjust(int direction)
            {
                change(direction);
                Apply(_draft);
                label.text = value();
            }
            _art.ActionButton(_card, "+", 405, y, 78, 68, () => Adjust(1), shape:"round");
            return _art.ActionButton(_card, "−", -91, y, 78, 68, () => Adjust(-1), shape:"round");
        }

        public void Cancel() { Apply(_saved); _close(); }
        private void Save()
        {
            _saved = _draft;
            SetDisplay(_saved);
            PlayerPrefs.SetString(Pref, JsonUtility.ToJson(_saved));
            PlayerPrefs.Save();
            _close();
        }
        private void OnDisable()
        {
            if (_saved != null && _audio != null && _writer != null) Apply(_saved);
        }
    }
}
