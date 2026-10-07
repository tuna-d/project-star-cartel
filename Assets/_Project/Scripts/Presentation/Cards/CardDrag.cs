using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace StarCartel.Presentation
{
    /// <summary>
    /// Lets a drawn card be dragged within its parent: once the pointer has moved past the EventSystem's drag threshold
    /// the card follows it, drawn over its neighbours, and where it is let go is reported. A press that never gets that
    /// far stays a click for the <see cref="CardPointer"/> beside it, and a drag neither clicks nor shows the card
    /// enlarged. The pointer comes from the Input System's UI actions, so mouse and touch work alike. Decides nothing
    /// about what a drop means.
    /// </summary>
    public sealed class CardDrag : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        private Action<Vector2> _dropped;
        private Action<Vector2> _dragged;
        private int? _dragPointer;

        /// <summary>The card's position less the pointer's, both in its parent, so it keeps where it was taken by.</summary>
        private Vector2 _grip;

        /// <param name="dropped">Called with the card's anchored position in its parent where it was let go.</param>
        /// <param name="dragged">Called as the card moves, in the same coordinates as the drop.</param>
        public void Init(Action<Vector2> dropped, Action<Vector2> dragged = null)
        {
            _dropped = dropped;
            _dragged = dragged;
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            var pointer = GetComponent<CardPointer>();
            if (pointer != null) pointer.CancelPress();
            // One landing slot per hand: another finger must not take over its preview.
            foreach (var drag in transform.parent.GetComponentsInChildren<CardDrag>())
                if (drag._dragPointer.HasValue) return;
            _dragPointer = eventData.pointerId;
            transform.SetAsLastSibling();
            var rect = (RectTransform)transform;
            _grip = rect.anchoredPosition - PointerInParent(eventData);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (_dragPointer != eventData.pointerId) return;
            var rect = (RectTransform)transform;
            rect.anchoredPosition = PointerInParent(eventData) + _grip;
            _dragged?.Invoke(rect.anchoredPosition);
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (_dragPointer != eventData.pointerId) return;
            _dragPointer = null;
            _dropped?.Invoke(((RectTransform)transform).anchoredPosition);
        }

        private void OnDisable() => _dragPointer = null;

        private Vector2 PointerInParent(PointerEventData eventData)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform.parent, eventData.position,
                eventData.pressEventCamera, out var local);
            return local;
        }
    }
}
