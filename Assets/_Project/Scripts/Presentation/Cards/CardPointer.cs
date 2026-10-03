using System;
using StarCartel.GameCore;
using UnityEngine;
using UnityEngine.EventSystems;

namespace StarCartel.Presentation
{
    /// <summary>
    /// Forwards a click or tap on a drawn card: reports it when clicking the card does something now, and otherwise shows
    /// the card enlarged in the <see cref="CardZoom"/>. Holding the card down (a long press), or a right click, always
    /// shows it enlarged, so a card whose click does something can still be read on a touch screen. Hovering does
    /// nothing. The pointer comes from the Input System's UI actions (Point, Click, RightClick) through the scene's
    /// InputSystemUIInputModule, so mouse and touch work alike. Decides nothing about what a click means. Works on a
    /// <see cref="CardView"/> or on any drawing of a card that catches the pointer, such as an opponent panel's small card.
    /// A press that becomes a drag (see <see cref="CardDrag"/>) is no click.
    /// </summary>
    public sealed class CardPointer : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler, IPointerClickHandler
    {
        /// <summary>How long, in unscaled seconds, the card is held down before it is shown enlarged.</summary>
        private const float LongPress = 0.5f;

        private CardDefinition _definition;
        private CardPlacement _placement;
        private CardZoom _zoom;
        private Action _clicked;

        /// <summary>When the card was pressed, while it is held down; null otherwise.</summary>
        private float? _pressedAt;

        /// <summary>Whether the press that ends with the next click was a long press, which shows the card enlarged instead.</summary>
        private bool _longPressed;

        /// <summary>Forwards clicks on the <see cref="CardView"/> beside this component, enlarging the card it shows.</summary>
        /// <param name="clicked">Called on a left click or tap, or null when clicking the card only enlarges it.</param>
        public void Init(CardZoom zoom, Action clicked)
        {
            var card = GetComponent<CardView>();
            Init(zoom, clicked, card.Definition, card.Placement);
        }

        /// <summary>Forwards clicks on a drawing of <paramref name="definition"/> lying at <paramref name="placement"/>.</summary>
        /// <param name="clicked">Called on a left click or tap, or null when clicking the card only enlarges it.</param>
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
            _pressedAt = eventData.button == PointerEventData.InputButton.Left ? Time.unscaledTime : (float?)null;
        }

        public void OnPointerUp(PointerEventData eventData) => _pressedAt = null;

        /// <summary>The press became a drag: it neither shows the card enlarged nor clicks it.</summary>
        public void CancelPress() => _pressedAt = null;

        /// <summary>A finger or pointer sliding off the card stops the long press.</summary>
        public void OnPointerExit(PointerEventData eventData) => _pressedAt = null;

        private void Update()
        {
            if (_pressedAt == null || Time.unscaledTime < _pressedAt.Value + LongPress) return;
            _pressedAt = null;
            _longPressed = true;
            if (_zoom != null) _zoom.Open(_definition, _placement);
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
            else if ((left || eventData.button == PointerEventData.InputButton.Right) && _zoom != null) _zoom.Open(_definition, _placement);
        }
    }
}
