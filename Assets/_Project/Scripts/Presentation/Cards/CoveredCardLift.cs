using StarCartel.Interaction;
using UnityEngine;
using UnityEngine.EventSystems;

namespace StarCartel.Presentation
{
    /// <summary>
    /// A card in a row or column of overlapping cards (an opponent's Vault in a Comm Pod drawer, the viewer's Vault Shelf):
    /// while the pointer rests on it, or a touch is held on it, it lifts and lies in front of the cards that cover it, so it
    /// shows whole. Letting go puts it back in its place among its siblings, so the row's order and spacing never change.
    /// </summary>
    public sealed class CoveredCardLift : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler,
        IBeginDragHandler
    {
        /// <summary>Seconds a touch must be held on a card before it lifts.</summary>
        public const float HoldSeconds = 0.3f;

        private RectTransform _rect;
        private float _lift;
        private System.Func<bool> _reduceMotion = () => false;
        private bool _wanted, _pointerOver, _held;
        private float _heldFor;
        private RevealMotion _motion;
        private Vector2 _rest;
        private int _restSibling;
        private bool _raised;

        /// <summary>True while the card is lifted or on its way up.</summary>
        public bool IsLifted => _wanted;

        /// <param name="lift">How far the card rises, in its parent's pixels.</param>
        public void Init(float lift, System.Func<bool> reduceMotion)
        {
            _rect = (RectTransform)transform;
            _lift = lift;
            _reduceMotion = reduceMotion ?? (() => false);
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (CardDrag.AnyHeld) return;
            _pointerOver = true;
            Want(true);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            _pointerOver = false;
            if (!_held) Want(false);
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            // A mouse already rests on the card; only a touch (pointer ids from 0 up) has to hold it.
            if (eventData.pointerId < 0) return;
            _held = true;
            _heldFor = 0f;
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            _held = false;
            if (!_pointerOver) Want(false);
        }

        /// <summary>Scrolling the row with a finger is not a hold.</summary>
        public void OnBeginDrag(PointerEventData eventData)
        {
            _held = false;
            Want(false);
        }

        private void Want(bool on)
        {
            if (_wanted == on) return;
            _wanted = on;
            if (!on) return;
            if (!_raised)
            {
                _rest = _rect.anchoredPosition;
                _restSibling = transform.GetSiblingIndex();
                transform.SetAsLastSibling();
                _raised = true;
            }
        }

        private void Update()
        {
            if (_held && !_wanted)
            {
                _heldFor += Time.unscaledDeltaTime;
                if (_heldFor >= HoldSeconds) Want(true);
            }
            if (!_raised) return;
            var reduce = _reduceMotion();
            _motion.Advance(_wanted ? 1f : 0f, Time.unscaledDeltaTime, reduce);
            _rect.anchoredPosition = _rest + Vector2.up * (_lift * _motion.Value);
            if (!_wanted && _motion.IsAt(0f)) PutBack();
        }

        private void PutBack()
        {
            _raised = false;
            _rect.anchoredPosition = _rest;
            transform.SetSiblingIndex(_restSibling);
        }

        private void OnDisable()
        {
            if (_raised && _rect != null) PutBack();
            _wanted = _held = _pointerOver = false;
            _motion = default;
        }
    }
}
