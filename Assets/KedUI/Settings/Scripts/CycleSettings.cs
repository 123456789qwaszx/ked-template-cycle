using System;
using TMPro;
using UnityEngine;

namespace Ked.Samples.UI
{
    [UIViewKey("Cycle.Settings")]
    public sealed class CycleSettings : UIPanel<CycleSettings.Refs>
    {
        public enum Refs { }
        [Serializable]
        private sealed class Row
        {
            public CycleButtonLook decrease, increase;
            public TMP_Text value;

            public void Bind(Action<int> adjust)
            {
                decrease.Bind(() => adjust(-1));
                increase.Bind(() => adjust(1));
            }
        }

        [SerializeField] private Row speed, delay, music, effects, display;
        [SerializeField] private CycleButtonLook cancel, save;
        private EllipsisBreathTypewriter _writer;
        private AudioSystem _audio;
        private PlaybackRuntimeState _state;
        private Action _close;
        private const string Pref = "cycle.options.1";
        [Serializable] private class Values
        {
            public float cps = 30, delay = 1.5f, music = .65f, fx = .75f;
            public int resolution;
        }
        private Values _draft, _saved;
        private readonly string[] _modes = { "창  1280 × 720", "창  1600 × 900", "창  1920 × 1080", "전체 화면" };
        public void Configure(EllipsisBreathTypewriter writer, AudioSystem audio, PlaybackRuntimeState state)
        {
            _writer = writer;
            _audio = audio;
            _state = state;
            speed.Bind(d => { _draft.cps = Mathf.Clamp(_draft.cps + d * 5, 10, 90); Preview(); });
            delay.Bind(d => { _draft.delay = Mathf.Clamp(_draft.delay + d * .5f, .5f, 5); Preview(); });
            music.Bind(d => { _draft.music = Mathf.Clamp01(_draft.music + d * .05f); Preview(); });
            effects.Bind(d => { _draft.fx = Mathf.Clamp01(_draft.fx + d * .05f); Preview(); });
            display.Bind(d =>
            {
                _draft.resolution = (_draft.resolution + d + _modes.Length) % _modes.Length;
                RefreshValues();
            });
            cancel.Bind(Cancel);
            save.Bind(Save);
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
            RefreshValues();
            speed.decrease.Select();
        }

        private void Preview()
        {
            Apply(_draft);
            RefreshValues();
        }

        private void RefreshValues()
        {
            speed.value.text = $"{_draft.cps:0} 글자 / 초";
            delay.value.text = $"{_draft.delay:F1} 초";
            music.value.text = $"{_draft.music:P0}";
            effects.value.text = $"{_draft.fx:P0}";
            display.value.text = _modes[_draft.resolution];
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
