using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace StarCartel.Presentation
{
    /// <summary>
    /// Forwards a click or tap on a drawn card: reports it when clicking the card does something now, and otherwise shows
    /// the card enlarged in the <see cref="CardZoom"/>; a right click always shows it enlarged. Hovering does nothing. The
    /// pointer comes from the Input System's UI actions (Point, Click, RightClick) through the scene's
    /// InputSystemUIInputModule, so mouse and touch work alike. Decides nothing about what a click means.
    /// </summary>
    [RequireComponent(typeof(CardView))]
    public sealed class CardPointer : MonoBehaviour, IPointerClickHandler
    {
        private CardView _card;
        private CardZoom _zoom;
        private Action _clicked;

        /// <param name="clicked">Called on a left click or tap, or null when clicking the card only enlarges it.</param>
        public void Init(CardZoom zoom, Action clicked)
        {
            _card = GetComponent<CardView>();
            _zoom = zoom;
            _clicked = clicked;
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            var left = eventData.button == PointerEventData.InputButton.Left;
            if (left && _clicked != null) _clicked();
            else if ((left || eventData.button == PointerEventData.InputButton.Right) && _zoom != null) _zoom.Open(_card);
        }
    }
}
