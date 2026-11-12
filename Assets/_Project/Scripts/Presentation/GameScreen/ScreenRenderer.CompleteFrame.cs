using PrimeTween;
using UnityEngine;
using UnityEngine.UI;

namespace StarCartel.Presentation
{
    public sealed partial class ScreenRenderer
    {
        private const float CompleteFrameMargin = 3f;
        private const float CompleteFrameThickness = 1.5f;
        /// <summary>Seconds of one breath of a Complete System's rim glow.</summary>
        public const float RimBreathPeriod = 2.6f;
        private const float RimBreathLow = 0.45f;
        private const float RimGlowOpacity = 0.9f;
        private const float RimGlowReach = 9f;
        private const float SheenPeriod = 4f;
        private const float SheenSweep = 1.4f;
        private const float SheenOpacity = 0.16f;
        private const float SheenTilt = -20f;

        /// <summary>
        /// The rim of a Complete System (mockup pick R3, breathe + sheen): a thin frame in the Star System's colour around the
        /// stack with no fill, a soft glow of the same colour behind it that breathes between <see cref="RimBreathLow"/> and full
        /// strength every <see cref="RimBreathPeriod"/> seconds, and every <see cref="SheenPeriod"/> seconds a faint diagonal
        /// sheen of white light that sweeps left to right across the cards, clipped to the frame. Both read the shared unscaled
        /// clock, so rebuilding a column does not restart them. Reduce Motion leaves the still frame at full strength.
        /// The glow ("Rim glow") is a sibling drawn first; the returned frame must be raised above the cards once they are placed,
        /// so the sheen crosses them.
        /// </summary>
        private RectTransform ShowCompleteFrame(RectTransform column, Color colour, float cardLeft, float cardWidth, float stackHeight, float top = 0f, float scale = 1f)
        {
            var margin = CompleteFrameMargin * scale;
            var thickness = CompleteFrameThickness * scale;
            var w = cardWidth + 2f * margin;
            var h = stackHeight + 2f * margin;
            var left = cardLeft - margin;
            var upper = top - margin;

            // A soft band hugging the frame line from outside, so the cards never hide it.
            var reach = RimGlowReach * scale;
            var glow = Ui.Panel("Rim glow", column, CardPalette.WithAlpha(colour, RimGlowOpacity), Surfaces.RimGlow);
            glow.type = Image.Type.Sliced;
            glow.pixelsPerUnitMultiplier = Surfaces.RimGlowTextureReach / reach;
            glow.raycastTarget = false;
            Ui.Place(glow.rectTransform, left - reach, upper - reach, w + 2f * reach, h + 2f * reach);

            var frame = Ui.Rect("Complete frame", column);
            Ui.Place(frame, left, upper, w, h);
            var line = CardPalette.WithAlpha(colour, 0.7f);
            void Edge(string name, float x, float y, float edgeWidth, float edgeHeight)
            {
                var edge = Ui.Panel(name, frame, line);
                Ui.Place(edge.rectTransform, x, y, edgeWidth, edgeHeight);
                edge.raycastTarget = false;
            }
            Edge("Top", 0f, 0f, w, thickness);
            Edge("Bottom", 0f, h - thickness, w, thickness);
            Edge("Left", 0f, 0f, thickness, h);
            Edge("Right", w - thickness, 0f, thickness, h);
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
                glow.color = CardPalette.WithAlpha(colour, RimGlowOpacity * Mathf.Lerp(RimBreathLow, 1f, breath));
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
