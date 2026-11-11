using PrimeTween;
using UnityEngine;

namespace StarCartel.Presentation
{
    public sealed partial class ScreenRenderer
    {
        private const float CompleteFrameMargin = 3f;
        private const float CompleteFrameThickness = 1.5f;
        private const float CometLap = 4f;
        private const int CometSegments = 8;
        private const float CometSegmentSpacing = 4f;
        private const float CometSegmentSize = 4f;

        /// <summary>
        /// The Comet rim of a Complete System: a thin frame in the Star System's colour around the stack, no fill, with
        /// one bright arc that travels around it every <see cref="CometLap"/> seconds. Reduce Motion leaves the still frame.
        /// </summary>
        private void ShowCompleteFrame(RectTransform column, Color colour, float cardLeft, float cardWidth, float stackHeight, float top = 0f, float scale = 1f)
        {
            var margin = CompleteFrameMargin * scale;
            var thickness = CompleteFrameThickness * scale;
            var segmentSize = CometSegmentSize * scale;
            var frame = Ui.Rect("Complete frame", column);
            var w = cardWidth + 2f * margin;
            var h = stackHeight + 2f * margin;
            Ui.Place(frame, cardLeft - margin, top - margin, w, h);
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
            if (ReduceMotion) return;

            var comet = Ui.Stretch(Ui.Rect("Comet", frame));
            var segments = new RectTransform[CometSegments];
            for (var i = 0; i < segments.Length; i++)
            {
                var fade = 1f - (float)i / segments.Length;
                var segment = Ui.Panel($"Comet {i}", comet, i == 0 ? CardPalette.WithAlpha(Color.white, 0.95f) : CardPalette.WithAlpha(colour, 0.15f + 0.75f * fade));
                segment.raycastTarget = false;
                segments[i] = segment.rectTransform;
            }
            // The arc runs along the frame's centre line, clockwise from its top-left corner; the head leads, the tail follows.
            var inset = thickness / 2f;
            var rimW = w - 2f * inset;
            var rimH = h - 2f * inset;
            var perimeter = 2f * (rimW + rimH);
            void Place()
            {
                var lap = (float)(Time.unscaledTimeAsDouble % CometLap / CometLap);
                for (var i = 0; i < segments.Length; i++)
                {
                    var along = Mathf.Repeat(lap * perimeter - i * CometSegmentSpacing * scale, perimeter);
                    Vector2 point;
                    if (along < rimW) point = new Vector2(along, 0f);
                    else if (along < rimW + rimH) point = new Vector2(rimW, along - rimW);
                    else if (along < 2f * rimW + rimH) point = new Vector2(rimW - (along - rimW - rimH), rimH);
                    else point = new Vector2(0f, rimH - (along - 2f * rimW - rimH));
                    Ui.Place(segments[i], inset + point.x - segmentSize / 2f, inset + point.y - segmentSize / 2f, segmentSize, segmentSize);
                }
            }
            // Rebuilding a column must not restart its arc at the top-left on every AI step.
            Place();
            Tween.Custom(frame, 0f, 1f, CometLap, (_, lap) => Place(), Ease.Linear, cycles: -1, useUnscaledTime: true);
        }

    }
}
