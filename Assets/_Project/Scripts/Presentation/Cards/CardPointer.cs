using System;
using StarCartel.GameCore;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;

namespace StarCartel.Presentation
{
    /// <summary>
    /// Forwards a click or tap on a drawn card when it has a click action. A touch long press or a right click
    /// shows it enlarged in the <see cref="CardZoom"/>. Holding a mouse button never enlarges it. Hovering does
    /// nothing. The pointer comes from the Input System's UI actions (Point, Click, RightClick) through the scene's
    /// InputSystemUIInputModule, so mouse and touch work alike. Decides nothing about what a click means. Works on a
    /// <see cref="CardView"/> or on any drawing of a card that catches the pointer, such as an opponent panel's small card.
    /// A press that becomes a drag (see <see cref="CardDrag"/>) is no click.
    /// </summary>
    public sealed class CardPointer : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler, IPointerClickHandler
    {
        /// <summary>How long, in unscaled seconds, the card is held down before it is shown enlarged.</summary>
        private const float LongPress = 0.4f;

        private CardDefinition _definition;
        private CardPlacement _placement;
        private CardZoom _zoom;
        private Action _clicked;

        /// <summary>When the card was pressed, while it is held down; null otherwise.</summary>
        private float? _pressedAt;

        /// <summary>Whether the press that ends with the next click was a long press, which shows the card enlarged instead.</summary>
        private bool _longPressed;

        private PointerEventData _press;

        /// <summary>Forwards clicks on the <see cref="CardView"/> beside this component, enlarging the card it shows.</summary>
        /// <param name="clicked">Called on a left click or tap, or null when clicking does nothing.</param>
        public void Init(CardZoom zoom, Action clicked)
        {
            var card = GetComponent<CardView>();
            Init(zoom, clicked, card.Definition, card.Placement);
        }

        /// <summary>Forwards clicks on a drawing of <paramref name="definition"/> lying at <paramref name="placement"/>.</summary>
        /// <param name="clicked">Called on a left click or tap, or null when clicking does nothing.</param>
        public void Init(CardZoom zoom, Action clicked, CardDefinition definition, CardPlacement placement)
        {
            _definition = definition;
            _placement = placement;
            _zoom = zoom;
            _clicked = clicked;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            _longPressed = false;
            _press = eventData;
            _pressedAt = eventData.button == PointerEventData.InputButton.Left
                && eventData is ExtendedPointerEventData { pointerType: UIPointerType.Touch }
                ? Time.unscaledTime : (float?)null;
        }

        /// <summary>A long-press preview returns on release; that gesture can never become a play or drag.</summary>
        public bool ConsumesPress => _longPressed;

        public void OnPointerUp(PointerEventData eventData)
        {
            if (_longPressed && _zoom != null) _zoom.Close();
            CancelPress();
        }

        /// <summary>The press became a drag: it neither shows the card enlarged nor clicks it.</summary>
        public void CancelPress()
        {
            _pressedAt = null;
            _press = null;
        }

        /// <summary>A finger or pointer sliding off the card stops the long press.</summary>
        public void OnPointerExit(PointerEventData eventData) => CancelPress();

        private void OnDisable()
        {
            CancelPress();
            _longPressed = false;
        }

        private void OnApplicationFocus(bool focused)
        {
            CancelPress();
            _longPressed = false;
        }

        private void Update()
        {
            // The pointer may still be inside the card after crossing the drag threshold.
            if (_press != null && (_press.dragging || (_press.position - _press.pressPosition).sqrMagnitude
                >= EventSystem.current.pixelDragThreshold * EventSystem.current.pixelDragThreshold))
                CancelPress();
            if (_pressedAt == null || Time.unscaledTime < _pressedAt.Value + LongPress) return;
            if (_press != null) _press.eligibleForClick = false;
            CancelPress();
            _longPressed = true;
            if (_zoom != null) _zoom.Open(_definition, _placement, (RectTransform)transform);
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            // The card followed the pointer, so it is still under it when a drag ends.
            if (eventData.dragging) return;
            if (_longPressed)
            {
                _longPressed = false;
                return;
            }
            var left = eventData.button == PointerEventData.InputButton.Left;
            if (left && _clicked != null) _clicked();
            else if (eventData.button == PointerEventData.InputButton.Right && _zoom != null) _zoom.Open(_definition, _placement, (RectTransform)transform);
        }
    }
}
