using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Ked.Samples.UI
{
    public sealed class CycleButtonLook : MonoBehaviour, ISelectHandler, IDeselectHandler,
        IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
    {
        private CycleScreen _art;
        private string _shape;
        private Button _button;
        private Image _focus, _icon;
        private TMP_Text _label;
        private bool _selected, _hover, _held, _primary;

        public void Setup(CycleScreen art, string shape, Button button, Image focus, TMP_Text label, Image icon, bool primary)
        {
            _art = art;
            _shape = shape;
            _button = button;
            _focus = focus;
            _label = label;
            _icon = icon;
            _primary = primary;
            Apply();
        }

        private void Apply()
        {
            if (_button == null) return;
            bool enabledAction = _button.interactable;
            bool dark = _shape == "pin" || (enabledAction && (_primary || (_selected && _label != null)));
            string state = !enabledAction ? "disabled" : _held ? "pressed" :
                dark ? "selected" : _hover || _selected ? "hover" : "idle";
            if (_shape != "pin") _button.image.sprite = _art.Art(_shape + "_" + state);
            _focus.enabled = enabledAction && (_selected || _hover);
            Color tint = dark ? CycleScreen.Paper : CycleScreen.Ink;
            if (!enabledAction) tint.a = .55f;
            if (_label != null) _label.color = tint;
            if (_icon != null) _icon.color = tint;
            transform.localScale = Vector3.one * (_held ? .974f : _hover ? 1.018f : 1);
        }
        public void OnSelect(BaseEventData e) { _selected = true; Apply(); }
        public void OnDeselect(BaseEventData e) { _selected = false; Apply(); }
        public void OnPointerEnter(PointerEventData e) { _hover = true; Apply(); }
        public void OnPointerExit(PointerEventData e) { _hover = _held = false; Apply(); }
        public void OnPointerDown(PointerEventData e) { _held = true; Apply(); }
        public void OnPointerUp(PointerEventData e) { _held = false; Apply(); }
    }
}
