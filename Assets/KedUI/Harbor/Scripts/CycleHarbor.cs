using System;
using TMPro;
using UnityEngine;

namespace Ked.Samples.UI
{
    [UIViewKey("Cycle.Harbor")]
    public sealed class CycleHarbor : UIRoot<CycleHarbor.Refs>
    {
        public enum Refs { }
        [SerializeField] private TMP_Text dayNumber;
        [SerializeField] private CycleButtonLook libraryPin, libraryCard, cafePin, cafeCard, load, menu;

        public void Present(int day, Action<string> visit, Action openLoad, Action openMenu)
        {
            dayNumber.text = $"{day:00} 일차";
            load.Bind(openLoad);
            menu.Bind(openMenu);
            void Library() => visit("library");
            void Cafe() => visit("cafe");
            libraryPin.Bind(Library);
            libraryCard.Bind(Library);
            cafePin.Bind(Cafe);
            cafeCard.Bind(Cafe);
            libraryCard.Select();
        }
    }
}
