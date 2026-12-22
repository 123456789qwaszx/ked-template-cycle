using System;
using TMPro;
using UnityEngine;

namespace Ked.Samples.UI
{
    [UIViewKey("Cycle.Problem")]
    public sealed class CycleProblem : UIRoot<CycleProblem.Refs>
    {
        public enum Refs { }
        [SerializeField] private TMP_Text reason;
        [SerializeField] private CycleButtonLook retry, close;

        public void Present(string message, Action tryAgain, Action back)
        {
            reason.text = message;
            retry.Bind(tryAgain);
            close.Bind(back);
            retry.Select();
        }
    }
}
