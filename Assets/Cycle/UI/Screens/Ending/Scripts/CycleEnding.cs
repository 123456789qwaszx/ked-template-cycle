using System;
using UnityEngine;

namespace Ked.Samples.UI
{
    [UIViewKey("Cycle.Ending")]
    public sealed class CycleEnding : UIRoot<CycleEnding.Refs>
    {
        public enum Refs { }
        [SerializeField] private GameObject together, alone;
        [SerializeField] private CycleButtonLook home;

        public void Present(bool withCompanion, Action returnHome)
        {
            together.SetActive(withCompanion);
            alone.SetActive(!withCompanion);
            home.Bind(returnHome);
            home.Select();
        }
    }
}
