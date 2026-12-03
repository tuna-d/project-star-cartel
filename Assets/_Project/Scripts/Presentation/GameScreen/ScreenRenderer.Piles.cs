using StarCartel.GameCore;
using StarCartel.Interaction;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StarCartel.Presentation
{
    /// <summary>The deck and the Played Pile: a card back with its edges and count, and the top Played Pile card with its owner.</summary>
    public sealed partial class ScreenRenderer
    {
        /// <summary>How far each edge layer of a pile sticks out below the one above it, in canvas units.</summary>
        private const float PileEdgeStep = 5f;

        private const int PlayedPileEdgeLayers = 2;
        private const float PileTagHeight = 28f;
        private const float PileCaptionGap = 6f;
        private const float PileTitleHeight = 32f;
        private const float PileCountHeight = 34f;
        private const float PortraitCaptionGap = 2f;
        private const float PortraitCaptionHeight = 32f;
        private const float PortraitDeckCaptionExtra = 34f;
        private const float PortraitPlayedPileCaptionExtra = 64f;
        private const float EmblemShare = 0.62f;
        private const float OwnerTagWidthShare = 0.78f;
        private const float CaptionOverhang = 24f;
        private const float EdgeInsetStep = 2f;
        private const float EdgeMinGlow = 0.12f;
        private const float EdgeGlowStart = 0.45f;
        private const float EdgeGlowFade = 0.08f;

        /// <summary>The edge layers a draw pile of <paramref name="cards"/> shows below its card back: fewer as it runs out.</summary>
        public static int DrawPileEdgeLayers(int cards) => cards >= 40 ? 4 : cards >= 20 ? 3 : cards >= 8 ? 2 : cards > 0 ? 1 : 0;

        /// <summary>
        /// The deck: a replaceable card-back image with a glowing frame and edge layers below
        /// it for thickness, and "DECK" and "N cards" under it, the count amber while the draw pile is low. The Played Pile:
        /// its top card face up over two edge layers with a tag in the seat colour of the player who put it there, or a
        /// dashed outline while empty, with "PLAYED" and "N cards" under it. Clicking the Played Pile opens the whole pile.
        /// </summary>
        private void ShowPiles(ScreenModel screen, PlayerView view)
        {
            ClearArea(drawPileArea);
            ClearArea(playedPileArea);
            ShowDrawPile(screen, view);
            ShowPlayedPileStack(screen, view);
        }

        private void ShowDrawPile(ScreenModel screen, PlayerView view)
        {
            var cards = view.DrawPileSize;
            var layers = DrawPileEdgeLayers(cards);
            for (var i = layers; i >= 1; i--) PileEdge("Deck edge", drawPileArea, i);

            var face = CardBackLayer("Deck card", drawPileArea);
            Ui.Stretch(face.rectTransform);
            if (cards == 0) Dim(face.gameObject);

            var count = PileCaptions(drawPileArea, "DECK", cards);
            count.name = "Deck count";
            if (screen.IsDrawPileLow) count.color = Tokens.Colors.Warning;
        }

        private void ShowPlayedPileStack(ScreenModel screen, PlayerView view)
        {
            var cards = view.PlayedPile;
            var open = (UnityEngine.Events.UnityAction)(() => PlayedPileInspected?.Invoke());
            if (cards.Count == 0)
            {
                var outline = Art("Empty played pile", playedPileArea, Surfaces.DashedCardOutline, CardPalette.WithAlpha(Tokens.Colors.TextMuted, 0.8f));
                Ui.Stretch(outline.rectTransform);
                var faint = Art("Emblem", outline.transform, cardBackEmblemSprite, CardPalette.WithAlpha(Tokens.Colors.TextMuted, 0.25f));
                faint.preserveAspect = true;
                Ui.CentreShare(faint.rectTransform, EmblemShare);
                Clickable(outline, () => open());
            }
            else
            {
                for (var i = PlayedPileEdgeLayers; i >= 1; i--) PileEdge("Played pile edge", playedPileArea, i);
                var top = cards[cards.Count - 1];
                var cardScope = FrameSpikeLog.Measure(FramePart.Cards);
                var visual = library != null ? library.Find(top.Definition.Id) : null;
                var card = _pool.Acquire(top.InstanceId, top.Definition, visual, default, playedPileArea);
                card.name = top.ToString();
                var rect = (RectTransform)card.transform;
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
                rect.anchoredPosition = Vector2.zero;
                rect.sizeDelta = new Vector2(CardWidth, CardHeight);
                var area = playedPileArea.rect;
                var scale = Mathf.Min(area.width / CardWidth, area.height / CardHeight);
                rect.localScale = new Vector3(scale, scale, 1f);
                _pool.Show(card, top.Definition, visual, default);
                card.PlateOnTop = false;
                cardScope.Dispose();
                if (screen.PlayedPileTopOwner is PlayerId owner) ShowOwnerTag(screen, owner);
                var hit = Ui.Panel("Open", playedPileArea, Color.clear);
                Ui.Stretch(hit.rectTransform);
                Clickable(hit, () => open());
            }
            PileCaptions(playedPileArea, "PLAYED", cards.Count).name = "Played pile count";
        }

        /// <summary>The tag over the top Played Pile card naming the player who put it there, in their seat colour.</summary>
        private void ShowOwnerTag(ScreenModel screen, PlayerId owner)
        {
            var colour = CommPodColour(owner);
            var tag = PileLayer("Owner tag", playedPileArea, colour);
            tag.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            tag.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            tag.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            tag.rectTransform.sizeDelta = new Vector2(playedPileArea.rect.width * OwnerTagWidthShare, PileTagHeight);
            tag.rectTransform.anchoredPosition = Vector2.zero;
            var label = Ui.Text("Owner", tag.transform, boldFont, Tokens.Type.Caption, CardPalette.InkFor(colour),
                TextAlignmentOptions.Center, screen.NameOf(owner).ToUpperInvariant());
            label.enableAutoSizing = true;
            label.fontSizeMin = Tokens.Type.Caption * 0.6f;
            label.fontSizeMax = Tokens.Type.Scaled(Tokens.Type.Caption);
            Ui.Stretch(label.rectTransform, 4f, 0f, 4f, 0f);
        }

        /// <summary>A card-sized layer lying <paramref name="depth"/> steps below the pile's top card, a little narrower.</summary>
        private void PileEdge(string name, RectTransform area, int depth)
        {
            var edge = PileLayer(name, area, Tokens.Colors.SurfaceRaised);
            var inset = depth * EdgeInsetStep;
            Ui.Stretch(edge.rectTransform, inset, -depth * PileEdgeStep, inset, depth * PileEdgeStep);
            Highlight(edge.gameObject, 1f, CardPalette.WithAlpha(Tokens.Colors.Accent, Mathf.Max(EdgeMinGlow, EdgeGlowStart - depth * EdgeGlowFade)));
        }

        /// <summary>A rounded panel of the pile's corner radius, the base of a card back, an edge layer or the owner tag.</summary>
        private Image PileLayer(string name, RectTransform parent, Color colour)
        {
            var layer = Ui.Panel(name, parent, colour, roundedSprite);
            layer.pixelsPerUnitMultiplier = Tokens.Radius.Control;
            return layer;
        }

        /// <summary>The same replaceable image on every face-down card, rounded and framed by code.</summary>
        private Image CardBackLayer(string name, Transform parent)
        {
            var frame = PileLayer(name, (RectTransform)parent, Tokens.Colors.Accent);
            Highlight(frame.gameObject, Tokens.Glow.Distance, CardPalette.WithAlpha(Tokens.Colors.Accent, Tokens.Glow.Hover));
            var clip = Ui.Panel("Rounded back", frame.transform, Color.white, roundedSprite);
            clip.pixelsPerUnitMultiplier = Tokens.Radius.Control;
            Ui.Stretch(clip.rectTransform, 2f, 2f, 2f, 2f);
            clip.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            var art = Art("Card back art", clip.transform, cardBackSprite, Color.white);
            Ui.Stretch(art.rectTransform);
            if (cardBackSprite != null)
            {
                // Cover the card at the image's own shape; the rounded mask crops what overhangs.
                var fit = art.gameObject.AddComponent<AspectRatioFitter>();
                fit.aspectRatio = cardBackSprite.rect.width / cardBackSprite.rect.height;
                fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            }
            return frame;
        }

        /// <summary>The title and "N cards" below <paramref name="area"/>; returns the count label.</summary>
        private TMP_Text PileCaptions(RectTransform area, string title, int cards)
        {
            if (IsPortrait) return PortraitPileCaption(area, title, cards);
            var heading = _style.SectionLabel("Title", area, title);
            heading.alignment = TextAlignmentOptions.Center;
            BelowArea(heading.rectTransform, PileCaptionGap, PileTitleHeight);
            var count = _style.Body("Count", area, cards == 1 ? "1 card" : $"{cards} cards", Tokens.Type.Label,
                TextAlignmentOptions.Center, Tokens.Colors.TextMuted);
            BelowArea(count.rectTransform, PileCaptionGap + PileTitleHeight, PileCountHeight);
            return count;
        }

        /// <summary>
        /// The portrait caption: the title and the count on one line under the pile ("DECK · 44"), left-aligned with the pile and
        /// running on to the right, so the smaller piles leave the Holo Floor its height without the type shrinking. Returns the label.
        /// </summary>
        private TMP_Text PortraitPileCaption(RectTransform area, string title, int cards)
        {
            var caption = Ui.Text("Count", area, boldFont, Tokens.Type.Label, Tokens.Colors.TextMuted, TextAlignmentOptions.TopLeft,
                $"{title} · {cards}");
            caption.textWrappingMode = TextWrappingModes.NoWrap;
            var rect = caption.rectTransform;
            rect.anchorMin = new Vector2(0f, 0f);
            rect.anchorMax = new Vector2(1f, 0f);
            rect.pivot = new Vector2(0f, 1f);
            rect.offsetMin = new Vector2(0f, -PortraitCaptionGap - PortraitCaptionHeight - PileEdgeStep * 4f);
            rect.offsetMax = new Vector2(title == "DECK" ? PortraitDeckCaptionExtra : PortraitPlayedPileCaptionExtra,
                -PortraitCaptionGap - PileEdgeStep * 4f);
            return caption;
        }

        /// <summary>Hangs <paramref name="rect"/> below its parent's bottom edge, a little wider than the parent.</summary>
        private static void BelowArea(RectTransform rect, float gap, float height)
        {
            rect.anchorMin = new Vector2(0f, 0f);
            rect.anchorMax = new Vector2(1f, 0f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.offsetMin = new Vector2(-CaptionOverhang, -gap - height - PileEdgeStep * 4f);
            rect.offsetMax = new Vector2(CaptionOverhang, -gap - PileEdgeStep * 4f);
        }
    }
}
