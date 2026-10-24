using System.Collections.Generic;
using PrimeTween;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StarCartel.Presentation
{
    /// <summary>
    /// The Vault Shelf: the row the viewer's Vault cards lie on, along the planet rim, while they pay. It opens out of the
    /// Vault crystal (the crystal flares, the rail grows, the cards fly out one by one to their places, about a second) and
    /// folds back into it when the payment ends. Reduce Motion leaves out the flare and moves the cards straight. It only
    /// lays out and animates what the <see cref="ScreenRenderer"/> puts on it; it decides nothing.
    /// </summary>
    public sealed class VaultShelf
    {
        /// <summary>The cards are drawn at most this large (1 is a hand card), and as small as this when the Vault is full.</summary>
        private const float MaxCardScale = 0.75f;
        private const float MinCardScale = 0.42f;

        /// <summary>The share of a card at least that stays showing when cards overlap: its corner value.</summary>
        private const float LeastCardShare = 0.34f;
        private const float CardGap = 14f;

        /// <summary>The room above the cards for the lift of a chosen card.</summary>
        private const float Headroom = 26f;

        private const float CaptionHeight = 28f;
        private const float RailHeight = 4f;
        private const float RailGap = 8f;

        private const float CardWidth = 200f;
        private const float CardHeight = 280f;

        /// <summary>How small a card is while it is still inside the crystal.</summary>
        private const float HiddenScale = 0.15f;

        private const float FlareTime = 0.5f;
        private const float RailDelay = 0.1f;
        private const float RailTime = 0.3f;
        private const float FirstCardDelay = 0.2f;
        private const float CardTime = 0.4f;
        private const float OpenSpread = 0.55f;
        private const float StraightTime = 0.25f;

        private readonly CanvasGroup _group;
        private readonly Image _rail;
        private readonly TMP_Text _caption;
        private Tween _motion;

        public RectTransform Root { get; }

        /// <summary>Where the cards lie; every child is a card.</summary>
        public RectTransform Cards { get; }

        /// <summary>Whether the cards have reached their places and can be picked: false while the shelf opens or folds.</summary>
        public bool IsSettled { get; private set; } = true;

        /// <summary>Whether the shelf is folding back into the crystal.</summary>
        public bool IsFolding { get; private set; }

        public bool IsAlive => Root != null;

        private VaultShelf(RectTransform root, RectTransform cards, Image rail, TMP_Text caption, CanvasGroup group)
        {
            Root = root;
            Cards = cards;
            _rail = rail;
            _caption = caption;
            _group = group;
        }

        /// <summary>A shelf on <paramref name="parent"/>, drawn over <paramref name="above"/> (the hand) and everything before it.</summary>
        public static VaultShelf Create(UiStyle style, RectTransform parent, Transform above)
        {
            var root = Ui.Rect("Vault Shelf", parent);
            root.SetSiblingIndex(above.GetSiblingIndex() + 1);
            var group = root.gameObject.AddComponent<CanvasGroup>();
            var cards = Ui.Rect("Cards", root);
            var rail = Ui.Panel("Rail", root, CardPalette.WithAlpha(Tokens.Colors.Accent, 0.6f), style.RoundedSprite);
            var caption = style.SectionLabel("Caption", root, "");
            caption.alignment = TextAlignmentOptions.Left;
            return new VaultShelf(root, cards, rail, caption, group);
        }

        /// <summary>
        /// Lays out the shelf for a new set of cards: clears the cards of the last draw and writes <paramref name="caption"/>.
        /// Stops an opening that was under way, so its cards are drawn in place at once.
        /// </summary>
        public void Reset(string caption)
        {
            _motion.Stop();
            IsSettled = true;
            IsFolding = false;
            Ui.Clear(Cards);
            var width = Root.rect.width;
            var height = Root.rect.height;
            var cardsHeight = Mathf.Max(0f, height - CaptionHeight - RailHeight - RailGap);
            Ui.Place(Cards, 0f, 0f, width, cardsHeight);
            SetRail(0.5f, 1f);
            _caption.text = caption;
            Ui.Place(_caption.rectTransform, 4f, cardsHeight + RailHeight + RailGap, width - 8f, CaptionHeight);
            _group.alpha = 1f;
            _group.blocksRaycasts = true;
            _group.interactable = true;
        }

        /// <summary>
        /// How <paramref name="count"/> cards lie on the shelf: one scale for all, as large as the shelf allows, in a row
        /// along its bottom, centred, overlapping from the left when they do not fit side by side.
        /// </summary>
        public Placement Place(int count)
        {
            var width = Cards.rect.width;
            var height = Cards.rect.height;
            var scale = Mathf.Min(MaxCardScale, (height - Headroom) / CardHeight);
            var step = 0f;
            while (true)
            {
                var cardWidth = CardWidth * scale;
                var wanted = cardWidth + CardGap;
                step = count > 1 ? Mathf.Min(wanted, (width - cardWidth) / (count - 1)) : 0f;
                if (count <= 1 || step >= Mathf.Min(wanted, LeastCardShare * cardWidth) || scale <= MinCardScale) break;
                scale = Mathf.Max(MinCardScale, scale - 0.04f);
            }
            var used = CardWidth * scale + step * Mathf.Max(0, count - 1);
            return new Placement(scale, Mathf.Max(0f, (width - used) / 2f), step, Mathf.Max(0f, height - CardHeight * scale));
        }

        /// <summary>Where the cards of a shelf start and how far apart they lie: see <see cref="Place"/>.</summary>
        public readonly struct Placement
        {
            public float Scale { get; }
            public float Left { get; }
            public float Step { get; }
            public float Top { get; }

            public Placement(float scale, float left, float step, float top)
            {
                Scale = scale;
                Left = left;
                Step = step;
                Top = top;
            }

            public float X(int index) => Left + index * Step;
        }

        /// <summary>
        /// The shelf grows out of <paramref name="crystal"/>: it flares (<paramref name="pulse"/> is the crystal's picture,
        /// <paramref name="flare"/> a glow behind it), the rail grows from it and the cards in place fly out one by one.
        /// </summary>
        public void Open(RectTransform crystal, RectTransform pulse, Image flare, bool reduceMotion)
        {
            var cards = CardRects();
            var starts = new Vector2[cards.Count];
            var ends = new Vector2[cards.Count];
            var scales = new float[cards.Count];
            var source = From(crystal);
            for (var i = 0; i < cards.Count; i++)
            {
                ends[i] = cards[i].anchoredPosition;
                scales[i] = cards[i].localScale.x;
                var s = reduceMotion ? scales[i] : HiddenScale;
                starts[i] = new Vector2(source.x - CardWidth * s / 2f, source.y + CardHeight * s / 2f);
                cards[i].anchoredPosition = starts[i];
                cards[i].localScale = new Vector3(s, s, 1f);
            }
            var railFrom = Mathf.Clamp01(source.x / Mathf.Max(1f, Cards.rect.width));
            SetRail(railFrom, 0f);
            IsSettled = false;
            _group.blocksRaycasts = false;
            var stagger = cards.Count > 1 ? Mathf.Min(0.07f, OpenSpread / (cards.Count - 1)) : 0f;
            var duration = reduceMotion ? StraightTime : FirstCardDelay + (cards.Count - 1) * stagger + CardTime;
            void Apply(float t)
            {
                if (!IsAlive) return;
                if (reduceMotion)
                {
                    var k = Mathf.Clamp01(t / StraightTime);
                    SetRail(railFrom, 1f);
                    for (var i = 0; i < cards.Count; i++) cards[i].anchoredPosition = Vector2.Lerp(starts[i], ends[i], k);
                    return;
                }
                var flareProgress = Mathf.Clamp01(t / FlareTime);
                if (pulse != null) pulse.localScale = Vector3.one * (1f + 0.16f * Mathf.Sin(Mathf.PI * flareProgress));
                if (flare != null)
                {
                    flare.color = CardPalette.WithAlpha(CardPalette.Crystal, 0.75f * (1f - flareProgress) * Mathf.Min(1f, flareProgress * 6f));
                    flare.rectTransform.localScale = Vector3.one * (1f + 1.1f * flareProgress);
                }
                SetRail(railFrom, EaseOut(Mathf.Clamp01((t - RailDelay) / RailTime)));
                for (var i = 0; i < cards.Count; i++)
                {
                    var k = EaseOut(Mathf.Clamp01((t - FirstCardDelay - i * stagger) / CardTime));
                    cards[i].anchoredPosition = Vector2.Lerp(starts[i], ends[i], k);
                    var s = Mathf.Lerp(HiddenScale, scales[i], k);
                    cards[i].localScale = new Vector3(s, s, 1f);
                }
            }
            void Finish()
            {
                if (!IsAlive) return;
                if (pulse != null) pulse.localScale = Vector3.one;
                if (flare != null) flare.color = CardPalette.WithAlpha(CardPalette.Crystal, 0f);
                for (var i = 0; i < cards.Count; i++)
                {
                    cards[i].anchoredPosition = ends[i];
                    cards[i].localScale = new Vector3(scales[i], scales[i], 1f);
                }
                SetRail(railFrom, 1f);
                IsSettled = true;
                _group.blocksRaycasts = true;
            }
            Apply(0f);
            _motion = Tween.Custom(0f, duration, duration, Apply, Ease.Linear, useUnscaledTime: true).OnComplete(Finish);
        }

        /// <summary>The payment ended: the cards fly back into <paramref name="crystal"/>, the rail shrinks into it, and the shelf goes.</summary>
        public void Fold(RectTransform crystal, bool reduceMotion)
        {
            _motion.Stop();
            IsFolding = true;
            IsSettled = false;
            _group.blocksRaycasts = false;
            _group.interactable = false;
            var cards = CardRects();
            var starts = new Vector2[cards.Count];
            var scales = new float[cards.Count];
            var targets = new Vector2[cards.Count];
            var source = From(crystal);
            for (var i = 0; i < cards.Count; i++)
            {
                starts[i] = cards[i].anchoredPosition;
                scales[i] = cards[i].localScale.x;
                var s = reduceMotion ? scales[i] : HiddenScale;
                targets[i] = new Vector2(source.x - CardWidth * s / 2f, source.y + CardHeight * s / 2f);
            }
            var railTo = Mathf.Clamp01(source.x / Mathf.Max(1f, Cards.rect.width));
            var stagger = cards.Count > 1 ? Mathf.Min(0.05f, 0.35f / (cards.Count - 1)) : 0f;
            const float cardTime = 0.3f;
            var duration = reduceMotion ? StraightTime : (cards.Count - 1) * stagger + cardTime + 0.2f;
            void Apply(float t)
            {
                if (!IsAlive) return;
                if (reduceMotion)
                {
                    var k = Mathf.Clamp01(t / StraightTime);
                    for (var i = 0; i < cards.Count; i++) cards[i].anchoredPosition = Vector2.Lerp(starts[i], targets[i], k);
                    _group.alpha = 1f - k;
                    return;
                }
                for (var i = 0; i < cards.Count; i++)
                {
                    // The last card to leave the shelf is the first to have come out.
                    var k = EaseIn(Mathf.Clamp01((t - (cards.Count - 1 - i) * stagger) / cardTime));
                    cards[i].anchoredPosition = Vector2.Lerp(starts[i], targets[i], k);
                    var s = Mathf.Lerp(scales[i], HiddenScale, k);
                    cards[i].localScale = new Vector3(s, s, 1f);
                }
                var railStart = (cards.Count - 1) * stagger + cardTime * 0.5f;
                SetRail(railTo, 1f - EaseIn(Mathf.Clamp01((t - railStart) / (duration - railStart))));
                _caption.alpha = 1f - Mathf.Clamp01(t / 0.2f);
            }
            _motion = Tween.Custom(0f, duration, duration, Apply, Ease.Linear, useUnscaledTime: true).OnComplete(Destroy);
        }

        /// <summary>Takes the shelf away at once.</summary>
        public void Destroy()
        {
            _motion.Stop();
            if (Root != null) Object.Destroy(Root.gameObject);
        }

        private List<RectTransform> CardRects()
        {
            var cards = new List<RectTransform>();
            foreach (Transform child in Cards) cards.Add((RectTransform)child);
            return cards;
        }

        /// <summary>The middle of <paramref name="crystal"/> in the coordinates cards are placed in on <see cref="Cards"/> (x right, y up from its top-left).</summary>
        private Vector2 From(RectTransform crystal)
        {
            var local = Cards.InverseTransformPoint(crystal.TransformPoint(crystal.rect.center));
            return new Vector2(local.x - Cards.rect.xMin, local.y - Cards.rect.yMax);
        }

        /// <summary>Lies the rail along the foot of the cards, <paramref name="grown"/> of its length, from <paramref name="from"/> (0 left to 1 right) outwards.</summary>
        private void SetRail(float from, float grown)
        {
            var width = Cards.rect.width;
            var y = Cards.rect.height + RailGap / 2f + RailHeight / 2f;
            var rect = _rail.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(from, 0.5f);
            rect.sizeDelta = new Vector2(width, RailHeight);
            rect.anchoredPosition = new Vector2(from * width, -y);
            rect.localScale = new Vector3(Mathf.Max(0.0001f, grown), 1f, 1f);
        }

        private static float EaseOut(float k) => 1f - (1f - k) * (1f - k) * (1f - k);

        private static float EaseIn(float k) => k * k * k;
    }
}
