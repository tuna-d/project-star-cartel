using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace StarCartel.Presentation
{
    /// <summary>
    /// Lets a drawn card be dragged within its parent: once the pointer has moved past the EventSystem's drag threshold
    /// the card follows it, drawn over its neighbours, and where it is let go is reported. A press that never gets that
    /// far stays a click for the <see cref="CardPointer"/> beside it, and a drag neither clicks nor shows the card
    /// enlarged. The pointer comes from the Input System's UI actions, so mouse and touch work alike. While held the
    /// card is drawn over everything else on the screen. Decides nothing about what a drop means.
    /// </summary>
    public sealed class CardDrag : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        /// <summary>Where a drag stands: the card's anchored position in its parent, and the screen point that decides what it is over.</summary>
        public readonly struct DragPoint
        {
            public Vector2 Position { get; }

            /// <summary>The screen point to test against the areas the card may be dropped on: the pointer's.</summary>
            public Vector2 ScreenPoint { get; }

            public DragPoint(Vector2 position, Vector2 screenPoint)
            {
                Position = position;
                ScreenPoint = screenPoint;
            }
        }

        /// <summary>The sorting order a held card is drawn at, over every other part of the screen.</summary>
        private const int HeldSortingOrder = 100;

        private Action<DragPoint> _dropped;
        private Action<DragPoint> _dragged;
        private Action _begun;
        private int? _dragPointer;
        private PointerEventData _event;
        private Canvas _heldCanvas;

        /// <summary>The card's position less the pointer's, both in its parent, so it keeps where it was taken by.</summary>
        private Vector2 _grip;

        /// <param name="dropped">Called with where the card was let go.</param>
        /// <param name="dragged">Called as the card moves, in the same coordinates as the drop.</param>
        /// <param name="begun">Called once when this card is picked up.</param>
        public void Init(Action<DragPoint> dropped, Action<DragPoint> dragged = null, Action begun = null)
        {
            _dropped = dropped;
            _dragged = dragged;
            _begun = begun;
        }

        /// <summary>Draws the card as it lies again, after it was held. A no-op while it is not.</summary>
        public void PutDown()
        {
            if (_heldCanvas == null) return;
            Destroy(_heldCanvas);
            _heldCanvas = null;
        }

        /// <summary>Whether the card is being held now.</summary>
        public bool IsHeld => _dragPointer.HasValue;

        /// <summary>
        /// For the owner that redrew around the card while it is held, with new callbacks (see <see cref="Init"/>): reports
        /// again that it was picked up and where it is now. A no-op while it is not held.
        /// </summary>
        public void Resume()
        {
            if (!_dragPointer.HasValue) return;
            _begun?.Invoke();
            Follow(_event);
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            var pointer = GetComponent<CardPointer>();
            if (pointer != null) pointer.CancelPress();
            // One landing slot per hand: another finger must not take over its preview.
            foreach (var drag in transform.parent.GetComponentsInChildren<CardDrag>())
                if (drag._dragPointer.HasValue) return;
            _dragPointer = eventData.pointerId;
            _event = eventData;
            transform.SetAsLastSibling();
            _grip = ((RectTransform)transform).anchoredPosition - PointerInParent(eventData);
            HoldOnTop();
            _begun?.Invoke();
        }

        private void HoldOnTop()
        {
            if (_heldCanvas != null) return;
            _heldCanvas = gameObject.AddComponent<Canvas>();
            _heldCanvas.overrideSorting = true;
            _heldCanvas.sortingOrder = HeldSortingOrder;
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (_dragPointer != eventData.pointerId) return;
            Follow(eventData);
        }

        private void Follow(PointerEventData eventData)
        {
            var rect = (RectTransform)transform;
            rect.anchoredPosition = PointerInParent(eventData) + _grip;
            _dragged?.Invoke(new DragPoint(rect.anchoredPosition, eventData.position));
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (_dragPointer != eventData.pointerId) return;
            _dragPointer = null;
            _dropped?.Invoke(new DragPoint(((RectTransform)transform).anchoredPosition, eventData.position));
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
