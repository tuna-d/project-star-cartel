using PrimeTween;
using UnityEngine;
using UnityEngine.UI;

namespace StarCartel.Presentation
{
    public sealed partial class ScreenRenderer
    {
        /// <summary>Seconds of one breath of a Complete System's rim glow.</summary>
        public const float RimBreathPeriod = 2.6f;
        /// <summary>The name of a Complete System's glow in its column.</summary>
        internal const string RimGlowName = "Rim glow";
        /// <summary>The strength of a Complete System's glow at the bottom and at the top of its breath.</summary>
        private const float RimGlowLow = 0.3f, RimGlowHigh = 0.6f;
        private const float SheenPeriod = 4f;
        private const float SheenSweep = 1.4f;
        private const float SheenOpacity = 0.16f;
        private const float SheenTilt = -20f;

        /// <summary>
        /// The rim of a Complete System: a soft glow of the Star System's colour that starts right at the stack's outer edge
        /// (no line and no margin, so nothing dark lies between the cards and the glow) and reaches <paramref name="glowReach"/>
        /// pixels out, fading to nothing. It breathes between <see cref="RimGlowLow"/> and <see cref="RimGlowHigh"/> strength
        /// every <see cref="RimBreathPeriod"/> seconds, and every <see cref="SheenPeriod"/> seconds a faint diagonal sheen of white
        /// light sweeps left to right across the cards, clipped to the stack. Both read the shared unscaled clock, so
        /// rebuilding a column does not restart them. Reduce Motion holds the glow still at <see cref="RimGlowHigh"/>.
        /// The caller picks the reach: the Holo Floor keeps it inside half its column gap, the miniatures pass their own.
        /// The glow (<see cref="RimGlowName"/>) is a sibling drawn first, under the cards; the returned frame (the stack's rect, which holds the
        /// sheen) must be raised above the cards once they are placed, so the sheen crosses them.
        /// </summary>
        private RectTransform ShowCompleteFrame(RectTransform column, Color colour, float cardLeft, float cardWidth, float stackHeight, float glowReach,
            float top = 0f)
        {
            var w = cardWidth;
            var h = stackHeight;

            // A soft band lying just outside the stack; its middle is empty, so it never tints the cards.
            var reach = Mathf.Max(glowReach, 0.01f);
            var glow = Ui.Panel(RimGlowName, column, CardPalette.WithAlpha(colour, RimGlowHigh), Surfaces.RimGlow);
            glow.type = Image.Type.Sliced;
            glow.pixelsPerUnitMultiplier = Surfaces.RimGlowTextureReach / reach;
            glow.raycastTarget = false;
            Ui.Place(glow.rectTransform, cardLeft - reach, top - reach, w + 2f * reach, h + 2f * reach);

            // The stack's own rect: it only clips the sheen.
            var frame = Ui.Rect("Complete frame", column);
            Ui.Place(frame, cardLeft, top, w, h);
            if (ReduceMotion) return frame;

            var sheen = Ui.Stretch(Ui.Rect("Sheen", frame));
            sheen.gameObject.AddComponent<RectMask2D>();
            var bandWidth = w * 0.35f;
            var band = Ui.Panel("Sheen band", sheen, CardPalette.WithAlpha(Color.white, SheenOpacity), Surfaces.SoftGlow);
            band.type = Image.Type.Simple;
            band.raycastTarget = false;
            var bandRect = band.rectTransform;
            bandRect.anchorMin = bandRect.anchorMax = new Vector2(0f, 0.5f);
            bandRect.pivot = new Vector2(0.5f, 0.5f);
            bandRect.sizeDelta = new Vector2(bandWidth, h * 2.2f);
            bandRect.localRotation = Quaternion.Euler(0f, 0f, SheenTilt);

            void AnimateRim()
            {
                var time = Time.unscaledTimeAsDouble;
                var breath = 0.5f + 0.5f * Mathf.Cos((float)(time % RimBreathPeriod / RimBreathPeriod) * 2f * Mathf.PI);
                glow.color = CardPalette.WithAlpha(colour, Mathf.Lerp(RimGlowLow, RimGlowHigh, breath));
                // The sheen sweeps during the first SheenSweep seconds of each period and waits out of sight for the rest.
                var sweep = Mathf.Clamp01((float)(time % SheenPeriod) / SheenSweep);
                bandRect.anchoredPosition = new Vector2(Mathf.Lerp(-bandWidth, w + bandWidth, sweep), 0f);
            }
            AnimateRim();
            Tween.Custom(frame, 0f, 1f, 1f, (_, _) => AnimateRim(), Ease.Linear, cycles: -1, useUnscaledTime: true);
            return frame;
        }
    }
}
