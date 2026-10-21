using StarCartel.GameCore;
using StarCartel.Interaction;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StarCartel.Presentation
{
    /// <summary>The deck and the discard pile: a card back with its edges and count, and the top discard with its owner.</summary>
    public sealed partial class ScreenRenderer
    {
        /// <summary>How far each edge layer of a pile sticks out below the one above it, in canvas units.</summary>
        private const float PileEdgeStep = 5f;

        private const int DiscardEdgeLayers = 2;
        private const float PileTagHeight = 28f;
        private const float PileCaptionGap = 6f;
        private const float PileTitleHeight = 26f;
        private const float PileCountHeight = 24f;
        private const float PileInnerFrameInset = 10f;
        private const float EmblemShare = 0.62f;

        /// <summary>The colour of <paramref name="player"/>'s seat: the tag on the discard pile's top card wears it.</summary>
        public Color SeatColourOf(PlayerId player) => OrbColour(player);

        /// <summary>The edge layers a draw pile of <paramref name="cards"/> shows below its card back: fewer as it runs out.</summary>
        public static int DeckEdgeLayers(int cards) => cards >= 40 ? 4 : cards >= 20 ? 3 : cards >= 8 ? 2 : cards > 0 ? 1 : 0;

        /// <summary>
        /// The deck: a flat card back with a glowing frame, an inner frame and the planet-and-ring emblem, edge layers below
        /// it for thickness, and "DECK" and "N cards" under it, the count amber while the draw pile is low. The discard pile:
        /// its top card face up over two edge layers with a tag in the seat colour of the player who put it there, or a
        /// dashed outline while empty, with "DISCARD" and "N cards" under it. Clicking the discard pile opens the whole pile.
        /// </summary>
        private void ShowPiles(ScreenModel screen, PlayerView view)
        {
            Ui.Clear(drawPileArea);
            Ui.Clear(discardPileArea);
            ShowDeck(screen, view);
            ShowDiscardStack(screen, view);
        }

        private void ShowDeck(ScreenModel screen, PlayerView view)
        {
            var cards = view.DrawPileSize;
            var layers = DeckEdgeLayers(cards);
            for (var i = layers; i >= 1; i--) PileEdge("Deck edge", drawPileArea, i);

            var face = Ui.Panel("Deck card", drawPileArea, Tokens.Colors.Surface, roundedSprite);
            face.pixelsPerUnitMultiplier = Tokens.Radius.Control;
            Ui.Stretch(face.rectTransform);
            Highlight(face.gameObject, Tokens.Glow.Distance, CardPalette.WithAlpha(Tokens.Colors.Accent, Tokens.Glow.Hover));
            var inner = Ui.Panel("Inner frame", face.transform, CardPalette.WithAlpha(Tokens.Colors.Background, 0.9f), roundedSprite);
            inner.pixelsPerUnitMultiplier = Tokens.Radius.Control * 1.4f;
            Ui.Stretch(inner.rectTransform, PileInnerFrameInset, PileInnerFrameInset, PileInnerFrameInset, PileInnerFrameInset);
            Highlight(inner.gameObject, 1.5f, CardPalette.WithAlpha(Tokens.Colors.Accent, 0.7f));
            var emblem = Art("Emblem", inner.transform, cardBackEmblemSprite, Tokens.Colors.Accent);
            emblem.preserveAspect = true;
            CentreShare(emblem.rectTransform, EmblemShare);
            if (cards == 0) Dim(face.gameObject);

            var count = PileCaptions(drawPileArea, "DECK", cards);
            count.name = "Deck count";
            if (screen.IsDeckLow) count.color = Tokens.Colors.Warning;
        }

        private void ShowDiscardStack(ScreenModel screen, PlayerView view)
        {
            var cards = view.DiscardPile;
            var open = (UnityEngine.Events.UnityAction)(() => DiscardPileInspected?.Invoke());
            if (cards.Count == 0)
            {
                var outline = Art("Empty discard", discardPileArea, Surfaces.DashedCardOutline, CardPalette.WithAlpha(Tokens.Colors.TextMuted, 0.8f));
                Ui.Stretch(outline.rectTransform);
                var faint = Art("Emblem", outline.transform, cardBackEmblemSprite, CardPalette.WithAlpha(Tokens.Colors.TextMuted, 0.25f));
                faint.preserveAspect = true;
                CentreShare(faint.rectTransform, EmblemShare);
                Clickable(outline, () => open());
            }
            else
            {
                for (var i = DiscardEdgeLayers; i >= 1; i--) PileEdge("Discard edge", discardPileArea, i);
                var top = cards[cards.Count - 1];
                var card = Instantiate(cardPrefab, discardPileArea, false);
                card.name = top.ToString();
                var rect = (RectTransform)card.transform;
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
                rect.anchoredPosition = Vector2.zero;
                rect.sizeDelta = new Vector2(CardWidth, CardHeight);
                var area = discardPileArea.rect;
                var scale = Mathf.Min(area.width / CardWidth, area.height / CardHeight);
                rect.localScale = new Vector3(scale, scale, 1f);
                card.Show(top.Definition, library != null ? library.Find(top.Definition.Id) : null);
                if (screen.DiscardPileTopOwner is PlayerId owner) ShowOwnerTag(screen, owner);
                var hit = Ui.Panel("Open", discardPileArea, Color.clear);
                Ui.Stretch(hit.rectTransform);
                Clickable(hit, () => open());
            }
            PileCaptions(discardPileArea, "DISCARD", cards.Count).name = "Discard count";
        }

        /// <summary>The tag over the top discard naming the player who put it there, in their seat colour.</summary>
        private void ShowOwnerTag(ScreenModel screen, PlayerId owner)
        {
            var colour = OrbColour(owner);
            var tag = Ui.Panel("Owner tag", discardPileArea, colour, roundedSprite);
            tag.pixelsPerUnitMultiplier = Tokens.Radius.Control;
            tag.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            tag.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            tag.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            tag.rectTransform.sizeDelta = new Vector2(discardPileArea.rect.width * 0.78f, PileTagHeight);
            tag.rectTransform.anchoredPosition = Vector2.zero;
            var label = Ui.Text("Owner", tag.transform, boldFont, Tokens.Type.Caption, CardPalette.InkFor(colour),
                TextAlignmentOptions.Center, screen.NameOf(owner).ToUpperInvariant());
            label.enableAutoSizing = true;
            label.fontSizeMin = Tokens.Type.Caption * 0.6f;
            label.fontSizeMax = Tokens.Type.Caption;
            Ui.Stretch(label.rectTransform, 4f, 0f, 4f, 0f);
        }

        /// <summary>A card-sized layer lying <paramref name="depth"/> steps below the pile's top card, a little narrower.</summary>
        private void PileEdge(string name, RectTransform area, int depth)
        {
            var edge = Ui.Panel(name, area, Tokens.Colors.SurfaceRaised, roundedSprite);
            edge.pixelsPerUnitMultiplier = Tokens.Radius.Control;
            var inset = depth * 2f;
            Ui.Stretch(edge.rectTransform, inset, -depth * PileEdgeStep, inset, depth * PileEdgeStep);
            Highlight(edge.gameObject, 1f, CardPalette.WithAlpha(Tokens.Colors.Accent, Mathf.Max(0.12f, 0.45f - depth * 0.08f)));
        }

        /// <summary>The title and "N cards" below <paramref name="area"/>; returns the count label.</summary>
        private TMP_Text PileCaptions(RectTransform area, string title, int cards)
        {
            var heading = _style.SectionLabel("Title", area, title);
            heading.alignment = TextAlignmentOptions.Center;
            BelowArea(heading.rectTransform, PileCaptionGap, PileTitleHeight);
            var count = _style.Body("Count", area, cards == 1 ? "1 card" : $"{cards} cards", Tokens.Type.Label,
                TextAlignmentOptions.Center, Tokens.Colors.TextMuted);
            BelowArea(count.rectTransform, PileCaptionGap + PileTitleHeight, PileCountHeight);
            return count;
        }

        /// <summary>Hangs <paramref name="rect"/> below its parent's bottom edge, a little wider than the parent.</summary>
        private static void BelowArea(RectTransform rect, float gap, float height)
        {
            rect.anchorMin = new Vector2(0f, 0f);
            rect.anchorMax = new Vector2(1f, 0f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.offsetMin = new Vector2(-24f, -gap - height - PileEdgeStep * 4f);
            rect.offsetMax = new Vector2(24f, -gap - PileEdgeStep * 4f);
        }

        private static void CentreShare(RectTransform rect, float share)
        {
            rect.anchorMin = new Vector2(0.5f - share / 2f, 0.5f - share / 2f);
            rect.anchorMax = new Vector2(0.5f + share / 2f, 0.5f + share / 2f);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }
    }
}
