using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace StarCartel.Presentation
{
    /// <summary>
    /// Lets a drawn card be dragged within its parent: once the pointer has moved past the EventSystem's drag threshold
    /// the card follows it, drawn over its neighbours, and where it is let go is reported. A press that never gets that
    /// far stays a click for the <see cref="CardPointer"/> beside it, and a drag neither clicks nor shows the card
    /// enlarged. The pointer comes from the Input System's UI actions, so mouse and touch work alike. While held the
    /// card is drawn over everything else on the screen. Touch holds its centre half a card height above the finger,
    /// using that centre for hit-testing; mouse keeps its original grip. Decides nothing about what a drop means.
    /// </summary>
    public sealed class CardDrag : MonoBehaviour, IInitializePotentialDragHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        /// <summary>Where a drag stands: the card's anchored position in its parent, and the screen point that decides what it is over.</summary>
        public readonly struct DragPoint
        {
            public Vector2 Position { get; }

            /// <summary>The screen point to test: the held card's centre for touch, the pointer for mouse.</summary>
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
        private ScrollRect _touchScroll;
        private int? _scrollPointer;
        private int? _dragPointer;
        private PointerEventData _event;
        private Canvas _heldCanvas;
        private bool _touch;
        private Vector3 _restScale;
        private CanvasGroup _appearance;
        private bool _addedAppearance;
        private float _restAlpha;
        private bool _overDropZone;

        /// <summary>A held card stays readable over a Drop Zone; only the zone itself lights up.</summary>
        private const float OverZoneScale = 1f;
        private const float OverZoneAlpha = 1f;

        /// <summary>Keeps the card's hand size and opacity while it is over an offered play.</summary>
        public void SetOverDropZone(bool over) => SetOverDropZone(over, true);

        private void SetOverDropZone(bool over, bool immediate)
        {
            if (_overDropZone == over) return;
            _overDropZone = over;
            var rect = (RectTransform)transform;
            if (over)
            {
                _restScale = transform.localScale;
                _addedAppearance = !TryGetComponent(out _appearance);
                if (_addedAppearance) _appearance = gameObject.AddComponent<CanvasGroup>();
                _restAlpha = _appearance.alpha;
                rect.anchoredPosition += ShrinkShift(rect);
                transform.localScale = _restScale * OverZoneScale;
                _appearance.alpha = _restAlpha * OverZoneAlpha;
            }
            else
            {
                rect.anchoredPosition -= ShrinkShift(rect);
                transform.localScale = _restScale;
                if (_appearance == null) return;
                // A group added only for the fade goes again, so it never stays on the card.
                // Removed at once: a quick move back over a zone in the same frame must not find it still there.
                if (_addedAppearance) { if (immediate) DestroyImmediate(_appearance); else Destroy(_appearance); }
                else _appearance.alpha = _restAlpha;
                _appearance = null;
            }
        }

        /// <summary>Keeps the shrunk card centred where the full-size card was.</summary>
        private Vector2 ShrinkShift(RectTransform rect) => Vector2.Scale(rect.rect.center, (Vector2)(_restScale * (1f - OverZoneScale)));

        /// <summary>The offset in the parent's coordinates: a finger lift or the mouse's original grip.</summary>
        private Vector2 _grip;

        /// <param name="dropped">Called with where the card was let go.</param>
        /// <param name="dragged">Called as the card moves, in the same coordinates as the drop.</param>
        /// <param name="begun">Called once when this card is picked up.</param>
        /// <param name="touchScroll">A scrolling section that takes priority over lifting the card on touch.</param>
        public void Init(Action<DragPoint> dropped, Action<DragPoint> dragged = null, Action begun = null, ScrollRect touchScroll = null)
        {
            _dropped = dropped;
            _dragged = dragged;
            _begun = begun;
            _touchScroll = touchScroll;
        }

        /// <summary>Draws the card as it lies again, after it was held. A no-op while it is not.</summary>
        public void PutDown()
        {
            SetOverDropZone(false);
            if (_heldCanvas == null) return;
            Destroy(_heldCanvas);
            _heldCanvas = null;
        }

        /// <summary>Whether the card is being held now.</summary>
        public bool IsHeld => _dragPointer.HasValue;

        private static readonly HashSet<CardDrag> Holding = new();

        /// <summary>Whether any card is being held now. Cheap to ask on every hover.</summary>
        public static bool AnyHeld => Holding.Count > 0;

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

        private bool ScrollsOnTouch(PointerEventData eventData) =>
            _touchScroll != null && eventData is ExtendedPointerEventData { pointerType: UIPointerType.Touch };

        public void OnInitializePotentialDrag(PointerEventData eventData)
        {
            if (ScrollsOnTouch(eventData)) _touchScroll.OnInitializePotentialDrag(eventData);
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            var pointer = GetComponent<CardPointer>();
            if (pointer != null && pointer.ConsumesPress) return;
            if (pointer != null) pointer.CancelPress();
            if (ScrollsOnTouch(eventData))
            {
                _scrollPointer = eventData.pointerId;
                _touchScroll.OnBeginDrag(eventData);
                return;
            }
            // One landing slot per hand: another finger must not take over its preview.
            foreach (var drag in transform.parent.GetComponentsInChildren<CardDrag>())
                if (drag._dragPointer.HasValue) return;
            _dragPointer = eventData.pointerId;
            Holding.Add(this);
            _event = eventData;
            transform.SetAsLastSibling();
            var rect = (RectTransform)transform;
            _touch = eventData is ExtendedPointerEventData { pointerType: UIPointerType.Touch };
            _grip = _touch
                ? rect.anchoredPosition - (Vector2)rect.localPosition
                    + Vector2.Scale(Vector2.up * (rect.rect.height / 2f) - rect.rect.center, rect.localScale)
                : rect.anchoredPosition - PointerInParent(eventData);
            HoldOnTop();
            _begun?.Invoke();
            if (_touch) Follow(eventData);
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
            if (_scrollPointer == eventData.pointerId && _touchScroll != null)
            {
                _touchScroll.OnDrag(eventData);
                return;
            }
            if (_dragPointer != eventData.pointerId) return;
            _event = eventData;
            Follow(eventData);
        }

        private void Follow(PointerEventData eventData)
        {
            var rect = (RectTransform)transform;
            rect.anchoredPosition = PointerInParent(eventData) + _grip;
            if (_overDropZone) rect.anchoredPosition += ShrinkShift(rect);
            _dragged?.Invoke(Point(eventData));
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (_scrollPointer == eventData.pointerId)
            {
                _scrollPointer = null;
                if (_touchScroll != null) _touchScroll.OnEndDrag(eventData);
                return;
            }
            if (_dragPointer != eventData.pointerId) return;
            if (_touch) Follow(eventData);
            SetOverDropZone(false);
            _dragPointer = null;
            Holding.Remove(this);
            _dropped?.Invoke(Point(eventData));
        }

        private DragPoint Point(PointerEventData eventData)
        {
            var rect = (RectTransform)transform;
            var screenPoint = _touch
                ? RectTransformUtility.WorldToScreenPoint(eventData.pressEventCamera, rect.TransformPoint(rect.rect.center))
                : eventData.position;
            return new DragPoint(rect.anchoredPosition, screenPoint);
        }

        private void OnDisable()
        {
            // Components cannot be destroyed immediately while the object is being deactivated.
            SetOverDropZone(false, false);
            _dragPointer = null;
            _scrollPointer = null;
            Holding.Remove(this);
        }

        private Vector2 PointerInParent(PointerEventData eventData)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform.parent, eventData.position,
                eventData.pressEventCamera, out var local);
            return local;
        }
    }
}
