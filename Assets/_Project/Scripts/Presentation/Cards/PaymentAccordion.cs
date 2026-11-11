using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

namespace StarCartel.Presentation
{
    /// <summary>
    /// One stacked column of the Table under the Payment Ledger. Hovering a covered card slides the cards in front of it down
    /// by the height they cover it with, so it shows whole (a payable card also lifts a little); leaving slides them back.
    /// No card changes its place among its siblings. Decides nothing about the payment.
    /// </summary>
    public sealed class PaymentAccordion : MonoBehaviour
    {
        private sealed class Slot
        {
            public RectTransform Rect;
            public Vector2 Rest;
            public bool CanLift;
            public float Slide, Lift;
            public readonly List<(RectTransform Rect, Vector2 Home)> Followers = new List<(RectTransform, Vector2)>();
        }

        private readonly List<Slot> _slots = new List<Slot>();
        private float _shift, _lift;
        private Func<bool> _reduceMotion = () => false;
        private int _hovered = -1;

        /// <summary>The slots, in the order cards lie in the column (later ones are in front).</summary>
        public int Count => _slots.Count;

        /// <param name="shift">How far a card in front slides down, in column pixels: a hovered card's height less the step between cards.</param>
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
            var slot = new Slot { Rect = card, Rest = card.anchoredPosition, CanLift = canLift };
            foreach (var follower in followers)
                if (follower != null) slot.Followers.Add((follower, follower.anchoredPosition));
            _slots.Add(slot);
            return _slots.Count - 1;
        }

        /// <summary>The pointer rests on card <paramref name="index"/>: the cards in front of it make way.</summary>
        public void Reveal(int index) => _hovered = index;

        /// <summary>The pointer left card <paramref name="index"/>; a hover that has already moved on to another card stays.</summary>
        public void Release(int index)
        {
            if (_hovered == index) _hovered = -1;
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
                if (Mathf.Approximately(slot.Slide, slide) && Mathf.Approximately(slot.Lift, lift)) continue;
                slot.Slide = CardReveal.Advance(slot.Slide, slide, Time.unscaledDeltaTime);
                slot.Lift = CardReveal.Advance(slot.Lift, lift, Time.unscaledDeltaTime);
                Apply(slot, reduce);
            }
        }

        private void Apply(Slot slot, bool reduceMotion)
        {
            var offset = new Vector2(0f, _lift * CardReveal.Shape(slot.Lift, reduceMotion) - _shift * CardReveal.Shape(slot.Slide, reduceMotion));
            slot.Rect.anchoredPosition = slot.Rest + offset;
            foreach (var (rect, rest) in slot.Followers)
                if (rect != null) rect.anchoredPosition = rest + offset;
        }
    }

    /// <summary>Tells the <see cref="PaymentAccordion"/> of its column that the pointer rests on this card, whether or not it can pay.</summary>
    public sealed class PaymentAccordionTrigger : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        private PaymentAccordion _accordion;
        private int _index;

        public void Init(PaymentAccordion accordion, int index)
        {
            _accordion = accordion;
            _index = index;
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (!CardDrag.AnyHeld) _accordion.Reveal(_index);
        }

        public void OnPointerExit(PointerEventData eventData) => _accordion.Release(_index);
    }
}
