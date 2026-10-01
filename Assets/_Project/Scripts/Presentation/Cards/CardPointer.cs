using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace StarCartel.Presentation
{
    /// <summary>
    /// Forwards the pointer on a drawn card: hovering shows it in the <see cref="CardZoom"/>, a right click pins it there
    /// and a left click reports the card. The pointer comes from the Input System's UI actions (Point, Click, RightClick)
    /// through the scene's InputSystemUIInputModule. Decides nothing about what a click means.
    /// </summary>
    [RequireComponent(typeof(CardView))]
    public sealed class CardPointer : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
    {
        private CardView _card;
        private CardZoom _zoom;
        private Action _clicked;

        /// <param name="clicked">Called on a left click, or null when clicking the card does nothing now.</param>
        public void Init(CardZoom zoom, Action clicked)
        {
            _card = GetComponent<CardView>();
            _zoom = zoom;
            _clicked = clicked;
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (_zoom != null) _zoom.Hover(_card, eventData.position);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (_zoom != null) _zoom.Unhover(_card);
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Right)
            {
                if (_zoom != null) _zoom.TogglePin(_card, eventData.position);
            }
            else if (eventData.button == PointerEventData.InputButton.Left)
            {
                _clicked?.Invoke();
            }
        }
    }
}
