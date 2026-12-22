using System;
using TMPro;
using UnityEngine;

namespace Ked.Samples.UI
{
    [UIViewKey("Cycle.Title")]
    public sealed class CycleTitle : UIRoot<CycleTitle.Refs>
    {
        public enum Refs { }
        [SerializeField] private CycleButtonLook start, resume, load, settings, quit;
        [SerializeField] private TMP_Text warning;

        public void Present(Action begin, Action continueGame, Action loadGame, Action preferences, string message)
        {
            start.Bind(begin);
            resume.Bind(continueGame);
            load.Bind(loadGame);
            settings.Bind(preferences);
            quit.Bind(Application.Quit);
            warning.text = message ?? string.Empty;
            warning.gameObject.SetActive(!string.IsNullOrEmpty(message));
            start.Select();
        }
    }
}
