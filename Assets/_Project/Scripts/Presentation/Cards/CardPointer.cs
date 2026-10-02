using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace StarCartel.Presentation
{
    /// <summary>
    /// Forwards a click or tap on a drawn card: reports it when clicking the card does something now, and otherwise shows
    /// the card enlarged in the <see cref="CardZoom"/>. Holding the card down (a long press), or a right click, always
    /// shows it enlarged, so a card whose click does something can still be read on a touch screen. Hovering does
    /// nothing. The pointer comes from the Input System's UI actions (Point, Click, RightClick) through the scene's
    /// InputSystemUIInputModule, so mouse and touch work alike. Decides nothing about what a click means.
    /// </summary>
    [RequireComponent(typeof(CardView))]
    public sealed class CardPointer : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler, IPointerClickHandler
    {
        /// <summary>How long, in unscaled seconds, the card is held down before it is shown enlarged.</summary>
        private const float LongPress = 0.5f;

        private CardView _card;
        private CardZoom _zoom;
        private Action _clicked;

        /// <summary>When the card was pressed, while it is held down; null otherwise.</summary>
        private float? _pressedAt;

        /// <summary>Whether the press that ends with the next click was a long press, which shows the card enlarged instead.</summary>
        private bool _longPressed;

        /// <param name="clicked">Called on a left click or tap, or null when clicking the card only enlarges it.</param>
        public void Init(CardZoom zoom, Action clicked)
        {
            _card = GetComponent<CardView>();
            _zoom = zoom;
            _clicked = clicked;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            _longPressed = false;
            _pressedAt = eventData.button == PointerEventData.InputButton.Left ? Time.unscaledTime : (float?)null;
        }

        public void OnPointerUp(PointerEventData eventData) => _pressedAt = null;

        /// <summary>A finger or pointer sliding off the card stops the long press.</summary>
        public void OnPointerExit(PointerEventData eventData) => _pressedAt = null;

        private void Update()
        {
            if (_pressedAt == null || Time.unscaledTime < _pressedAt.Value + LongPress) return;
            _pressedAt = null;
            _longPressed = true;
            if (_zoom != null) _zoom.Open(_card);
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (_longPressed)
            {
                _longPressed = false;
                return;
            }
            var left = eventData.button == PointerEventData.InputButton.Left;
            if (left && _clicked != null) _clicked();
            else if ((left || eventData.button == PointerEventData.InputButton.Right) && _zoom != null) _zoom.Open(_card);
        }
    }
}
