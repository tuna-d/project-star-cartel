using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using StarCartel.Presentation;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace StarCartel.Tests
{
    /// <summary>What the PlayMode tests of the Payment Sheet share: finding what it draws and reaching it with the pointer.</summary>
    public static class SheetTestSupport
    {
        /// <summary>The card of <paramref name="definition"/> drawn on the sheet (its name starts with the definition id and a '#').</summary>
        public static RectTransform CardOf(ScreenRenderer renderer, string definition)
        {
            Assert.IsNotNull(renderer.Sheet, "The Payment Sheet is open.");
            var cards = renderer.Sheet.Root.GetComponentsInChildren<CardView>()
                .Where(c => c.isActiveAndEnabled && c.name.StartsWith(definition + "#")).ToArray();
            Assert.IsNotEmpty(cards, $"{definition} lies on the Payment Sheet.");
            return (RectTransform)cards[0].transform;
        }

        /// <summary>The cards the sheet shows picked: they glow and carry a check.</summary>
        public static CardView[] PickedCards(ScreenRenderer renderer) => renderer.Sheet.Root.GetComponentsInChildren<CardView>()
            .Where(c => c.transform.Find("Chosen check") != null).ToArray();

        /// <summary>The button labelled <paramref name="label"/> in the sheet's footer, or null.</summary>
        public static HoloButton ButtonOf(ScreenRenderer renderer, string label) => renderer.Sheet?.Root.GetComponentsInChildren<HoloButton>()
            .FirstOrDefault(b => b.isActiveAndEnabled && b.LabelText() == label);

        /// <summary>A screen point on <paramref name="card"/> where the card itself is the first thing the pointer hits.</summary>
        public static Vector2 ClickablePoint(RectTransform card, Camera camera = null)
        {
            var hits = new List<RaycastResult>();
            foreach (var y in new[] { 0.5f, 0.75f, 0.9f, 0.25f, 0.1f })
            {
                var local = new Vector2(card.rect.center.x, card.rect.yMin + card.rect.height * y);
                var point = RectTransformUtility.WorldToScreenPoint(camera, card.TransformPoint(local));
                hits.Clear();
                EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = point }, hits);
                if (hits.Count > 0 && hits[0].gameObject.transform.IsChildOf(card)) return point;
            }
            Assert.Fail($"No part of {card.name} can be reached by the pointer.");
            return default;
        }

        public static Vector2 Centre(RectTransform area, Camera camera = null) =>
            RectTransformUtility.WorldToScreenPoint(camera, area.TransformPoint(area.rect.center));

        /// <summary>Why each shown text of the sheet (card faces left out) cannot be read; empty when all can.</summary>
        public static IEnumerable<string> UnreadableTexts(ScreenRenderer renderer, RectTransform canvas, Func<TMP_Text, bool> include = null) =>
            renderer.Sheet.Root.GetComponentsInChildren<TMP_Text>()
                .Where(t => t.isActiveAndEnabled && !string.IsNullOrWhiteSpace(t.text) && t.GetComponentInParent<CardView>() == null)
                .Where(t => include == null || include(t))
                .Select(t => (t, why: OnScreenText.WhyUnreadable(t, canvas)))
                .Where(x => x.why != null)
                .Select(x => $"{x.t.transform.parent.name}/{x.t.name} '{x.t.text}': {x.why}");
    }
}
