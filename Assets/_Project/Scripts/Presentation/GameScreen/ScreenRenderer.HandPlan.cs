using StarCartel.Interaction;
using UnityEngine;

namespace StarCartel.Presentation
{
    /// <summary>
    /// Where the cards of the viewer's hand lie: an arc along the planet rim, or, when the hand is crowded
    /// (<see cref="HandRows.CrowdedFrom"/>), two rows. Pure geometry in the hand area's own coordinates (x from the left, y down from
    /// the top, as <see cref="Ui.Place"/> takes them); what to draw and what a drop means stay in <see cref="ScreenRenderer"/>.
    /// </summary>
    public sealed partial class ScreenRenderer
    {
        /// <summary>The air between the cards of a row, in landscape and in portrait.</summary>
        private const float RowGapLandscape = 14f, RowGapPortrait = 8f;

        /// <summary>How far the front row lies below the back row, as a share of a card's height: enough that the back row's name plate shows above the front row.</summary>
        private const float RowStepLandscape = 0.5f, RowStepPortrait = 0.68f;

        private const float PortraitHandSide = 12f;
        private const float PortraitArcTilt = 5f;

        /// <summary>The air under the lowest card of a portrait hand.</summary>
        private const float PortraitHandFoot = 12f;

        /// <summary>The largest a card of a portrait arc grows: with few cards the arc is drawn larger in the taller hand area.</summary>
        private const float PortraitArcMaxScale = 1.25f;

        private const float PortraitArcGap = 2f;

        /// <summary>The room a portrait hand keeps free over its cards for the HAND readout, and the air over it: the captions of the piles above the hand reach a little into the hand area.</summary>
        private const float PortraitStripRoom = HandStripGap + HandStripHeight + 18f;

        /// <summary>Where each card of a hand lies, how big it is drawn and how it is tilted.</summary>
        private sealed class HandPlan
        {
            public HandPlan(int count)
            {
                Count = count;
                Origins = new Vector2[count];
                Angles = new float[count];
                Centres = new Vector2[count];
            }

            public int Count { get; }

            /// <summary>Whether the hand lies in two rows.</summary>
            public bool TwoRows { get; set; }

            /// <summary>How big each card is drawn, as a multiple of a full-size card.</summary>
            public float Scale { get; set; } = 1f;

            /// <summary>The card pivots (top left), as <see cref="Ui.Place"/> takes them, at rest.</summary>
            public Vector2[] Origins { get; }

            /// <summary>The tilt of each card in degrees.</summary>
            public float[] Angles { get; }

            /// <summary>The middle of each card at rest, in the same coordinates as <see cref="Origins"/>.</summary>
            public Vector2[] Centres { get; }

            /// <summary>An arc's step between neighbouring cards and where its first card starts; 0 for rows.</summary>
            public float Step { get; set; }

            public float Start { get; set; }

            /// <summary>Where the HAND readout's top lies: above the topmost card.</summary>
            public float StripY { get; set; }
        }

        /// <summary>How far the hand area travels between its place and where it lies below the screen while the viewer pays.</summary>
        private float HandTravel => TryGetComponent<DeviceLayout>(out var device) && device.Areas != null ? device.Areas.HandTravel : 0f;

        /// <summary>The layout of a hand of <paramref name="count"/> cards in an area of <paramref name="width"/> × <paramref name="height"/>.</summary>
        private static HandPlan PlanHand(int count, float width, float height, bool portrait, bool twoRows)
        {
            var plan = new HandPlan(count);
            if (twoRows && count > 0) PlanRows(plan, width, height, portrait);
            else PlanArc(plan, width, height, portrait);
            return plan;
        }

        /// <summary>
        /// The place in the Hand order a card held at <paramref name="position"/> (its anchored position in the hand area) lands on when let go:
        /// along an arc the place nearest its left edge, in two rows the place whose middle is nearest its own middle, whichever row that is.
        /// </summary>
        private static int LandingIndexOf(HandPlan plan, Vector2 position)
        {
            if (plan.Count < 2) return 0;
            if (!plan.TwoRows)
                return plan.Step > 0f ? Mathf.Clamp(Mathf.RoundToInt((position.x - plan.Start) / plan.Step), 0, plan.Count - 1) : 0;
            var held = new Vector2(position.x + CardWidth * plan.Scale / 2f, -position.y + CardHeight * plan.Scale / 2f);
            var nearest = 0;
            for (var i = 1; i < plan.Count; i++)
                if ((plan.Centres[i] - held).sqrMagnitude < (plan.Centres[nearest] - held).sqrMagnitude) nearest = i;
            return nearest;
        }

        private static void PlanRows(HandPlan plan, float width, float height, bool portrait)
        {
            var count = plan.Count;
            var gap = portrait ? RowGapPortrait : RowGapLandscape;
            var rowStep = portrait ? RowStepPortrait : RowStepLandscape;
            if (count == 1) rowStep = 0f;
            var room = portrait ? PortraitStripRoom : 0f;
            var foot = portrait ? PortraitHandFoot : 0f;
            var side = portrait ? PortraitHandSide : 0f;
            var longest = HandRows.FrontCount(count);
            // The cards of the longest row fill the width at most; two rows and the step between them fill the height at most.
            var byWidth = (width - 2f * side - (longest - 1) * gap) / longest / CardWidth;
            var byHeight = (height - room - foot) / (CardHeight * (1f + rowStep));
            var scale = Mathf.Clamp(Mathf.Min(byWidth, byHeight), 0.2f, 1f);
            plan.TwoRows = true;
            plan.Scale = scale;
            var cardWidth = CardWidth * scale;
            var cardHeight = CardHeight * scale;
            var step = cardHeight * rowStep;
            var top = height - foot - cardHeight - step;
            // The cards of a row do not overlap; only a hand no game rule permits (more cards than fit side by side at the smallest scale) packs closer.
            var pitch = cardWidth + gap;
            if (longest > 1) pitch = Mathf.Min(pitch, Mathf.Max(0f, width - 2f * side - cardWidth) / (longest - 1));
            for (var i = 0; i < count; i++)
            {
                var (row, column) = HandRows.SlotOf(count, i);
                var inRow = row == HandRows.Back ? HandRows.BackCount(count) : HandRows.FrontCount(count);
                var left = (width - ((inRow - 1) * pitch + cardWidth)) / 2f;
                var origin = new Vector2(left + column * pitch, top + (row == HandRows.Back ? 0f : step));
                plan.Origins[i] = origin;
                plan.Centres[i] = origin + new Vector2(cardWidth, cardHeight) / 2f;
            }
            plan.StripY = top - HandStripGap - HandStripHeight;
        }

        private static void PlanArc(HandPlan plan, float width, float height, bool portrait)
        {
            var count = plan.Count;
            var scale = 1f;
            var tiltedWidth = CardWidth;
            if (portrait)
            {
                // Each slot must fit the widest tilted card, including its corners.
                var slotWidth = (width - 2f * PortraitHandSide) / Mathf.Max(1, count);
                var outerCentre = Mathf.Max(0, count - 1) * slotWidth / 2f;
                var (angle, _) = FanArc(outerCentre, width / 2f, PortraitArcTilt);
                var radians = Mathf.Abs(angle) * Mathf.Deg2Rad;
                tiltedWidth = CardWidth * Mathf.Cos(radians) + CardHeight * Mathf.Sin(radians);
                scale = Mathf.Clamp((slotWidth - PortraitArcGap) / tiltedWidth, 0.2f, PortraitArcMaxScale);
            }
            var tops = new float[count];
            float cardWidth, cardHeight, step, start, lowest, highest;
            var tilt = portrait ? PortraitArcTilt : FanTiltDegrees;
            // A portrait arc also fits the height of its area, readout included: the larger it is drawn, the taller the arc.
            for (var pass = 0; ; pass++)
            {
                cardWidth = CardWidth * scale;
                cardHeight = CardHeight * scale;
                // The arc keeps room free at both ends for the rotated corners and hover growth, even for a full deck.
                step = 0f;
                if (count > 1)
                    step = portrait
                        ? tiltedWidth * scale + PortraitArcGap
                        : Mathf.Min(CardWidth * FanStepShare, Mathf.Max(0f, width - CardWidth - FanEdgeReserve) / (count - 1));
                start = (width - (step * (count - 1) + cardWidth)) / 2f;
                var halfSpan = portrait ? width / 2f : Mathf.Max(0f, (width - cardWidth) / 2f);
                lowest = 0f;
                highest = count == 0 ? 0f : float.MaxValue;
                for (var i = 0; i < count; i++)
                {
                    var dx = width > cardWidth ? start + i * step + cardWidth / 2f - width / 2f : 0f;
                    var (angle, y) = FanArc(dx, halfSpan, tilt);
                    plan.Angles[i] = angle;
                    tops[i] = y;
                    // The tilted card's lowest and highest corners, not its unrotated edges, bound the arc.
                    var radians = Mathf.Abs(angle) * Mathf.Deg2Rad;
                    var reach = (cardHeight * Mathf.Cos(radians) + cardWidth * Mathf.Sin(radians)) / 2f;
                    lowest = Mathf.Max(lowest, y + cardHeight / 2f + reach);
                    highest = Mathf.Min(highest, y + cardHeight / 2f - reach);
                }
                var room = height - PortraitStripRoom - PortraitHandFoot;
                var extent = lowest - highest;
                if (!portrait || pass >= 4 || extent <= room) break;
                scale = Mathf.Max(0.2f, scale * room / extent);
            }
            plan.Scale = scale;
            plan.Step = step;
            plan.Start = start;
            // A portrait arc rests on the foot of the taller hand area, its readout right over it; a landscape arc has its fixed place.
            var shift = portrait ? height - PortraitHandFoot - lowest : 0f;
            for (var i = 0; i < count; i++)
            {
                var centre = new Vector2(start + i * step + cardWidth / 2f, tops[i] + shift + cardHeight / 2f);
                plan.Centres[i] = centre;
                plan.Origins[i] = FanPivot(centre.x, centre.y, plan.Angles[i], scale);
            }
            plan.StripY = (portrait ? highest + shift : -FanDip) - HandStripGap - HandStripHeight;
        }
    }
}
