using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

namespace StarCartel.Presentation
{
    /// <summary>
    /// One stacked column of the Table under the Payment Ledger. Hovering a covered card slides the cards in front of it down
    /// by <see cref="DropShare"/> of a card's height, so it shows (a payable card also lifts a little); leaving slides them back.
    /// Every slide follows one curve (<see cref="RevealMotion"/>) that goes on from wherever the card is when the hover changes.
    /// No card changes its place among its siblings. Decides nothing about the payment.
    /// <para>
    /// The hover is decided here, not by whichever card lies under the pointer: a card sliding past a resting pointer does not
    /// take the hover from the card the pointer is on. The hovered card keeps it while the pointer stays within its own place
    /// in the column (its area at rest); the hover moves on once the pointer leaves that area onto another card, and goes
    /// when the pointer leaves the column's cards.
    /// </para>
    /// </summary>
    public sealed class PaymentAccordion : MonoBehaviour
    {
        /// <summary>How far the cards in front of a hovered card slide down, as a share of a card's height (at the column's scale).</summary>
        public const float DropShare = 0.75f;

        /// <summary>
        /// The share of a card's height a column of the Table keeps free below its last card for the cards that slide down: less than they
        /// slide by, since the slide only lasts while the pointer rests on the column's first card and may reach into the tray's margin
        /// (where the column's reflection lies), so the cards above the stacks can be drawn larger.
        /// </summary>
        public const float ReservedShare = 0.5f;

        private sealed class Slot
        {
            public RectTransform Rect;
            public Vector2 Rest;
            public Rect RestArea;
            public bool CanLift;
            public RevealMotion Slide, Lift;
            public readonly List<(RectTransform Rect, Vector2 Home)> Followers = new List<(RectTransform, Vector2)>();
        }

        private readonly List<Slot> _slots = new List<Slot>();
        private float _shift, _lift;
        private Func<bool> _reduceMotion = () => false;
        private int _hovered = -1;

        /// <summary>The slots, in the order cards lie in the column (later ones are in front).</summary>
        public int Count => _slots.Count;

        /// <summary>The index of the card the pointer rests on, or -1 when it rests on none.</summary>
        public int Hovered => _hovered;

        /// <param name="shift">How far a card in front slides down, in column pixels.</param>
        /// <param name="lift">How far a hovered payable card rises, in column pixels.</param>
        public void Init(float shift, float lift, Func<bool> reduceMotion)
        {
            _shift = shift;
            _lift = lift;
            _reduceMotion = reduceMotion ?? (() => false);
        }

        /// <summary>
        /// Adds the next card of the column, resting where it is now. Cards must be added in the order they lie in the column.
        /// Anything in <paramref name="followers"/> (such as the "CAN'T PAY" pill over the card) moves with it.
        /// </summary>
        /// <returns>The card's index, which its hover reports to <see cref="Reveal"/>.</returns>
        public int Add(RectTransform card, bool canLift, params RectTransform[] followers)
        {
            var size = card.rect;
            var scale = card.localScale;
            var at = card.localPosition;
            var slot = new Slot
            {
                Rect = card,
                Rest = card.anchoredPosition,
                CanLift = canLift,
                RestArea = new Rect(at.x + size.xMin * scale.x, at.y + size.yMin * scale.y, size.width * scale.x, size.height * scale.y),
            };
            foreach (var follower in followers)
                if (follower != null) slot.Followers.Add((follower, follower.anchoredPosition));
            _slots.Add(slot);
            return _slots.Count - 1;
        }

        /// <summary>
        /// The pointer comes onto card <paramref name="index"/> (or moves on it): the cards in front of it make way. A hovered
        /// card keeps the hover while the pointer (at <paramref name="pointer"/>, when known) is within its own place.
        /// </summary>
        public void Reveal(int index, PointerEventData pointer = null)
        {
            if (index == _hovered) return;
            if (_hovered >= 0 && Within(_hovered, pointer)) return;
            _hovered = index;
        }

        /// <summary>
        /// The pointer left card <paramref name="index"/>. Onto another card of the column it only matters when the hovered card's
        /// own place has been left too (a card sliding under the pointer ends none); onto anything else the pointer has left the column.
        /// </summary>
        public void Release(int index, PointerEventData pointer = null)
        {
            if (_hovered < 0) return;
            if (!OverACardOfThisColumn(pointer))
            {
                _hovered = -1;
                return;
            }
            if (index == _hovered && !Within(_hovered, pointer)) _hovered = -1;
        }

        private bool OverACardOfThisColumn(PointerEventData pointer)
        {
            var target = pointer?.pointerCurrentRaycast.gameObject;
            if (target == null) return false;
            var trigger = target.GetComponentInParent<PaymentAccordionTrigger>();
            return trigger != null && trigger.Accordion == this;
        }

        /// <summary>True when the pointer is known to be within the place card <paramref name="index"/> has when it rests.</summary>
        private bool Within(int index, PointerEventData pointer)
        {
            if (pointer == null) return false;
            var camera = pointer.enterEventCamera != null ? pointer.enterEventCamera : pointer.pressEventCamera;
            return RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform, pointer.position, camera, out var local)
                && _slots[index].RestArea.Contains(local);
        }

        private void Update()
        {
            var reduce = _reduceMotion();
            for (var i = 0; i < _slots.Count; i++)
            {
                var slot = _slots[i];
                // A card being dragged follows the pointer; it is put in its place again once it is let go.
                var drag = slot.Rect.GetComponent<CardDrag>();
                if (drag != null && drag.IsHeld) continue;
                var slide = _hovered >= 0 && i > _hovered ? 1f : 0f;
                var lift = _hovered == i && slot.CanLift ? 1f : 0f;
                if (slot.Slide.IsAt(slide) && slot.Lift.IsAt(lift)) continue;
                slot.Slide.Advance(slide, Time.unscaledDeltaTime, reduce);
                slot.Lift.Advance(lift, Time.unscaledDeltaTime, reduce);
                Apply(slot);
            }
        }

        private void Apply(Slot slot)
        {
            var offset = new Vector2(0f, _lift * slot.Lift.Value - _shift * slot.Slide.Value);
            slot.Rect.anchoredPosition = slot.Rest + offset;
            foreach (var (rect, rest) in slot.Followers)
                if (rect != null) rect.anchoredPosition = rest + offset;
        }
    }

    /// <summary>Tells the <see cref="PaymentAccordion"/> of its column that the pointer rests on this card, whether or not it can pay.</summary>
    public sealed class PaymentAccordionTrigger : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerMoveHandler
    {
        private PaymentAccordion _accordion;
        private int _index;

        /// <summary>The column this card belongs to.</summary>
        public PaymentAccordion Accordion => _accordion;

        public void Init(PaymentAccordion accordion, int index)
        {
            _accordion = accordion;
            _index = index;
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (!CardDrag.AnyHeld) _accordion.Reveal(_index, eventData);
        }

        /// <summary>A pointer that moved on while an earlier card kept the hover may have left that card's place by now.</summary>
        public void OnPointerMove(PointerEventData eventData)
        {
            if (!CardDrag.AnyHeld) _accordion.Reveal(_index, eventData);
        }

        public void OnPointerExit(PointerEventData eventData) => _accordion.Release(_index, eventData);
    }
}
