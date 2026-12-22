using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace Ked.Samples.UI
{
    [RequireComponent(typeof(Button))]
    public sealed class CycleButtonLook : MonoBehaviour, ISelectHandler, IDeselectHandler,
        IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
    {
        [SerializeField] private Button button;
        [SerializeField] private Image focus, icon;
        [SerializeField] private TMP_Text label;
        [SerializeField] private Sprite hover, selected, pressed, disabled;
        [SerializeField] private Color selectedTint;
        private bool _focused, _over, _held;
        private Action _action;
        private Func<bool> _accept;
        private Color _textColor, _iconColor;
        private Vector3 _scale;

        public void Initialize(Func<bool> accept)
        {
            _accept = accept;
            _scale = transform.localScale;
            if (label != null) _textColor = label.color;
            if (icon != null) _iconColor = icon.color;
            button.onClick.AddListener(Click);
            Refresh();
        }

        public void Bind(Action action)
        {
            _action = action;
            button.interactable = action != null;
            Refresh();
        }

        private void Click()
        {
            if (_action != null && _accept()) _action();
        }

        public void Select() => button.Select();

        public bool HasReferences => button != null && button.image != null && focus != null;

        private void Refresh()
        {
            if (_accept == null) return;
            bool active = button.interactable;
            bool highlighted = active && _focused && selected != null;
            button.image.overrideSprite = !active ? disabled : _held ? pressed :
                highlighted ? selected : _over || _focused ? hover : null;
            focus.enabled = active && (_focused || _over);
            Color Tint(Color normal)
            {
                if (highlighted) return selectedTint;
                if (!active) normal.a *= .55f;
                return normal;
            }
            if (label != null) label.color = Tint(_textColor);
            if (icon != null) icon.color = Tint(_iconColor);
            transform.localScale = _scale * (_held ? .974f : _over ? 1.018f : 1f);
        }

        private void OnDisable() { _focused = _over = _held = false; Refresh(); }
        public void OnSelect(BaseEventData e) { _focused = true; Refresh(); }
        public void OnDeselect(BaseEventData e) { _focused = false; Refresh(); }
        public void OnPointerEnter(PointerEventData e) { _over = true; Refresh(); }
        public void OnPointerExit(PointerEventData e) { _over = _held = false; Refresh(); }
        public void OnPointerDown(PointerEventData e) { _held = true; Refresh(); }
        public void OnPointerUp(PointerEventData e) { _held = false; Refresh(); }
    }
}
