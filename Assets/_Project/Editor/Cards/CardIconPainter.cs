using System;
using System.Collections.Generic;
using StarCartel.Presentation;

namespace StarCartel.EditorTools
{
    /// <summary>
    /// Paints the card icons white on a clear square for <see cref="CardVisualGenerator"/>
    /// to save as sprites; the card tints them. Each shape is a signed distance (negative inside) over the square from
    /// -1 to 1, y up, so the edges come out smooth at any size.
    /// </summary>
    public static class CardIconPainter
    {
        /// <summary>Half the width of every line, wide enough to read on an add-on at its small size on the Table.</summary>
        private const float Stroke = 0.065f;

        /// <summary>At this rendered size and below, Attack run uses only the solid lead trail.</summary>
        public const int SmallIconSize = CardVisual.SmallIconMaxSize;

        private delegate float Shape(float x, float y);

        /// <summary>The icon's coverage, 0 to 1, row by row from the bottom, as <c>Texture2D.SetPixels</c> takes it.</summary>
        public static float[] Paint(CardIcon icon, int size)
        {
            var alpha = new float[size * size];
            var shape = icon == CardIcon.SystemInvasion && size <= SmallIconSize ? SmallAttackRun : ShapeOf(icon);
            if (shape == null) return alpha;

            var pixel = 2f / size;
            for (var py = 0; py < size; py++)
            for (var px = 0; px < size; px++)
            {
                var x = (px + 0.5f) * pixel - 1f;
                var y = (py + 0.5f) * pixel - 1f;
                alpha[py * size + px] = Clamp01(0.5f - shape(x, y) / pixel);
            }
            return alpha;
        }

        private static Shape ShapeOf(CardIcon icon)
        {
            switch (icon)
            {
                case CardIcon.TaxLevy: return Receipt;
                case CardIcon.SystemInvasion: return AttackRun;
                case CardIcon.SpySatellite: return Satellite;
                case CardIcon.PlanetSwap: return Swap;
                case CardIcon.Bounty: return Crosshair;
                case CardIcon.GalacticGala: return Sparkles;
                case CardIcon.DoubleTax: return TwoCrystals;
                case CardIcon.SpaceStation: return Station;
                case CardIcon.OrbitalColony: return Colony;
                case CardIcon.RaiseShields: return DoubleShield;
                case CardIcon.WarpJump: return Chevrons;
                case CardIcon.FacetedCrystal: return FacetedCrystal;
                default: return null;
            }
        }

        /// <summary>The M3 Crystal outline and crown facets, from the ticket's 110x140 viewBox, with a 4-unit stroke.</summary>
        private static float FacetedCrystal(float x, float y)
        {
            // Centre the 110-wide viewBox in the square sprite without changing its proportions.
            x = (x + 1f) * 70f - 15f;
            y = (1f - y) * 70f;
            return Union(
                Segment(x, y, 55f, 8f, 102f, 52f, 2f),
                Segment(x, y, 102f, 52f, 55f, 132f, 2f),
                Segment(x, y, 55f, 132f, 8f, 52f, 2f),
                Segment(x, y, 8f, 52f, 55f, 8f, 2f),
                Segment(x, y, 8f, 52f, 102f, 52f, 2f),
                Segment(x, y, 33f, 52f, 55f, 8f, 2f),
                Segment(x, y, 55f, 8f, 77f, 52f, 2f)) / 70f;
        }

        /// <summary>A receipt with a torn bottom edge, a crystal and two lines of print: a Tax bill.</summary>
        private static float Receipt(float x, float y) =>
            Union(
                Outline(Polygon(x, y, new[]
                {
                    -0.5f, 0.82f, 0.5f, 0.82f, 0.5f, -0.82f, 0.333f, -0.66f, 0.167f, -0.82f,
                    0f, -0.66f, -0.167f, -0.82f, -0.333f, -0.66f, -0.5f, -0.82f,
                })),
                Crystal(x, y, 0f, 0.3f, 0.2f, 0.32f),
                Line(x, y, -0.27f, -0.2f, 0.27f, -0.2f),
                Line(x, y, -0.27f, -0.42f, 0.1f, -0.42f));

        /// <summary>Three arrowhead ships diving at a cratered planet, matching the 100x100 SVG prototype.</summary>
        private static float AttackRun(float x, float y) => AttackRun(x, y, false);

        private static float SmallAttackRun(float x, float y) => AttackRun(x, y, true);

        private static float AttackRun(float x, float y, bool small)
        {
            // Use the prototype's coordinates locally; return distances in the painter's -1..1 square.
            x = (x + 1f) * 50f;
            y = (1f - y) * 50f;
            return Union(
                Ship(x, y, 42.8f, 42.8f, 45f, 1.35f),
                Ship(x, y, 34.5f, 58.8f, 10f, 1f),
                Ship(x, y, 58.8f, 34.5f, 80f, 1f),
                Math.Abs(Circle(x, y, 66f, 66f, 20f)) - 2.5f,
                Circle(x, y, 73f, 72f, 4f),
                small ? Segment(x, y, 30f, 30f, 14f, 14f, 1.75f) : DashedTrail(x, y, 30f, 30f, 14f, 14f),
                small ? float.MaxValue : DashedTrail(x, y, 19f, 56f, 6f, 54f),
                small ? float.MaxValue : DashedTrail(x, y, 56f, 19f, 54f, 6f)) / 50f;
        }

        private static readonly float[] ShipPoints = { 0f, 0f, -15f, -8f, -11f, 0f, -15f, 8f };

        private static float Ship(float x, float y, float tipX, float tipY, float degrees, float scale)
        {
            x = (x - tipX) / scale;
            y = (y - tipY) / scale;
            Rotate(ref x, ref y, -degrees * (float)Math.PI / 180f);
            return Polygon(x, y, ShipPoints) * scale;
        }

        private static float DashedTrail(float x, float y, float ax, float ay, float bx, float by)
        {
            var length = Length(bx - ax, by - ay);
            var dx = (bx - ax) / length;
            var dy = (by - ay) / length;
            var distance = float.MaxValue;
            for (var start = 0f; start < length; start += 9f)
            {
                var end = Math.Min(start + 4f, length);
                distance = Math.Min(distance,
                    Segment(x, y, ax + dx * start, ay + dy * start, ax + dx * end, ay + dy * end, 1.75f));
            }
            return distance;
        }

        /// <summary>A satellite, tilted: a body between two solar panels, with a dish on a mast.</summary>
        private static float Satellite(float x, float y)
        {
            Rotate(ref x, ref y, 0.5f);
            return Union(
                Outline(Box(x, y, 0f, -0.05f, 0.16f, 0.2f)),
                Outline(Box(x, y, -0.6f, -0.05f, 0.25f, 0.16f)),
                Outline(Box(x, y, 0.6f, -0.05f, 0.25f, 0.16f)),
                Line(x, y, -0.35f, -0.05f, -0.16f, -0.05f),
                Line(x, y, 0.16f, -0.05f, 0.35f, -0.05f),
                Line(x, y, 0f, 0.15f, 0f, 0.4f),
                Arc(x, y, 0f, 0.62f, 0.22f, 200f, 340f));
        }

        /// <summary>Two planets with curved arrows running both ways between them.</summary>
        private static float Swap(float x, float y) =>
            Union(
                Outline(Circle(x, y, -0.55f, 0f, 0.27f)),
                Outline(Circle(x, y, 0.55f, 0f, 0.27f)),
                ClockwiseArrow(x, y, 0f, -0.1f, 0.65f, 130f, 50f),
                ClockwiseArrow(x, y, 0f, 0.1f, 0.65f, 310f, 230f));

        /// <summary>A crosshair: a ring with four ticks and a small ring at its centre.</summary>
        private static float Crosshair(float x, float y) =>
            Union(
                Outline(Circle(x, y, 0f, 0f, 0.56f)),
                Outline(Circle(x, y, 0f, 0f, 0.1f)),
                Line(x, y, 0f, 0.3f, 0f, 0.86f),
                Line(x, y, 0f, -0.3f, 0f, -0.86f),
                Line(x, y, 0.3f, 0f, 0.86f, 0f),
                Line(x, y, -0.3f, 0f, -0.86f, 0f));

        /// <summary>Sparkles: a large four-pointed star, a twinkle and a small spark.</summary>
        private static float Sparkles(float x, float y)
        {
            const float cx = -0.18f, cy = -0.12f, outer = 0.64f, inner = 0.2f;
            var points = new float[16];
            for (var i = 0; i < 8; i++)
            {
                var angle = Math.PI / 2 + i * Math.PI / 4;
                var r = i % 2 == 0 ? outer : inner;
                points[2 * i] = cx + (float)(Math.Cos(angle) * r);
                points[2 * i + 1] = cy + (float)(Math.Sin(angle) * r);
            }
            return Union(
                Outline(Polygon(x, y, points)),
                Line(x, y, 0.52f, 0.26f, 0.52f, 0.76f),
                Line(x, y, 0.27f, 0.51f, 0.77f, 0.51f),
                Outline(Circle(x, y, 0.56f, -0.52f, 0.08f)));
        }

        /// <summary>Two crystals, one a step above the other: twice the Tax.</summary>
        private static float TwoCrystals(float x, float y) =>
            Union(
                Crystal(x, y, -0.37f, -0.14f, 0.28f, 0.6f),
                Crystal(x, y, 0.37f, 0.14f, 0.28f, 0.6f));

        /// <summary>A modular space station: a core module with a square solar panel each side.</summary>
        private static float Station(float x, float y) =>
            Union(
                Module(x, y, 0.3f),
                Outline(Box(x, y, -0.55f, 0f, 0.2f, 0.2f)),
                Outline(Box(x, y, 0.55f, 0f, 0.2f, 0.2f)),
                Line(x, y, -0.35f, 0f, -0.16f, 0f),
                Line(x, y, 0.16f, 0f, 0.35f, 0f));

        /// <summary>The Space Station's bigger version: a taller core module with two square solar panels each side.</summary>
        private static float Colony(float x, float y)
        {
            var d = Module(x, y, 0.44f);
            foreach (var side in new[] { -1f, 1f })
            foreach (var row in new[] { -0.27f, 0.27f })
                d = Union(d,
                    Outline(Box(x, y, side * 0.54f, row, 0.16f, 0.16f)),
                    Line(x, y, side * 0.16f, row, side * 0.37f, row));
            return d;
        }

        /// <summary>
        /// A station's core module, <paramref name="halfHeight"/> above and below the centre, with an antenna on top and a
        /// docking port below.
        /// </summary>
        private static float Module(float x, float y, float halfHeight) =>
            Union(
                Outline(Box(x, y, 0f, 0f, 0.16f, halfHeight)),
                Line(x, y, 0f, halfHeight, 0f, halfHeight + 0.26f),
                Outline(Circle(x, y, 0f, halfHeight + 0.34f, 0.07f)),
                Line(x, y, 0f, -halfHeight, 0f, -halfHeight - 0.12f),
                Outline(Box(x, y, 0f, -halfHeight - 0.24f, 0.14f, 0.12f)));

        /// <summary>The prototype's heraldic outline and smaller filled shield (100x100, y down).</summary>
        private static float DoubleShield(float x, float y) =>
            Math.Min(Math.Abs(Polygon(x, y, OuterShield)) - 0.05f, Polygon(x, y, InnerShield));

        private static readonly float[] OuterShield = BuildShieldPoints(10f, 82f, 22f, 22f, 14f, 35f, 90f);
        private static readonly float[] InnerShield = BuildShieldPoints(22f, 72f, 30f, 15f, 9f, 24f, 78f);

        private static float[] BuildShieldPoints(float top, float shoulderX, float shoulderY,
            float controlY, float controlX, float secondControlY, float bottom)
        {
            var points = new List<float> { 0f, 1f - top / 50f, shoulderX / 50f - 1f, 1f - shoulderY / 50f };
            const int steps = 20;
            // SVG cubic from (shoulderX,48) via relative (0,controlY), (-controlX,secondControlY) to (50,bottom).
            for (var i = 0; i <= steps; i++)
            {
                var t = (float)i / steps;
                var u = 1f - t;
                var px = u * u * u * shoulderX + 3f * u * u * t * shoulderX
                    + 3f * u * t * t * (shoulderX - controlX) + t * t * t * 50f;
                var py = u * u * u * 48f + 3f * u * u * t * (48f + controlY)
                    + 3f * u * t * t * (48f + secondControlY) + t * t * t * bottom;
                points.Add(px / 50f - 1f);
                points.Add(1f - py / 50f);
            }
            for (var i = points.Count / 2 - 2; i >= 1; i--)
            {
                points.Add(-points[2 * i]);
                points.Add(points[2 * i + 1]);
            }
            return points.ToArray();
        }

        /// <summary>A double chevron pointing ahead, with speed lines trailing behind it.</summary>
        private static float Chevrons(float x, float y) =>
            Union(
                Line(x, y, -0.15f, 0.5f, 0.25f, 0f),
                Line(x, y, -0.15f, -0.5f, 0.25f, 0f),
                Line(x, y, 0.2f, 0.5f, 0.6f, 0f),
                Line(x, y, 0.2f, -0.5f, 0.6f, 0f),
                Line(x, y, -0.84f, 0.25f, -0.42f, 0.25f),
                Line(x, y, -0.9f, 0f, -0.3f, 0f),
                Line(x, y, -0.84f, -0.25f, -0.42f, -0.25f));

        /// <summary>
        /// A crystal's outline centred on (<paramref name="cx"/>, <paramref name="cy"/>): pointed top and bottom, upright
        /// sides, and a facet line down its middle.
        /// </summary>
        private static float Crystal(float x, float y, float cx, float cy, float halfWidth, float halfHeight)
        {
            var side = halfHeight * 0.4f;
            return Union(
                Outline(Polygon(x, y, new[]
                {
                    cx, cy + halfHeight, cx + halfWidth, cy + side, cx + halfWidth, cy - side,
                    cx, cy - halfHeight, cx - halfWidth, cy - side, cx - halfWidth, cy + side,
                })),
                Line(x, y, cx, cy + halfHeight, cx, cy - halfHeight));
        }

        /// <summary>
        /// An arc of the circle around (<paramref name="cx"/>, <paramref name="cy"/>) running clockwise from
        /// <paramref name="from"/> to <paramref name="to"/> degrees, with an arrowhead at its end.
        /// </summary>
        private static float ClockwiseArrow(float x, float y, float cx, float cy, float r, float from, float to)
        {
            var end = to * Math.PI / 180.0;
            float cos = (float)Math.Cos(end), sin = (float)Math.Sin(end);
            float tipX = cx + cos * r, tipY = cy + sin * r;
            // Running clockwise, the arc arrives heading along (sin, -cos); the head's two strokes sweep back from the tip.
            float dx = sin, dy = -cos;
            const float head = 0.17f;
            return Union(
                Arc(x, y, cx, cy, r, to, from),
                Line(x, y, tipX, tipY, tipX - (dx + dy) * head, tipY - (dy - dx) * head),
                Line(x, y, tipX, tipY, tipX - (dx - dy) * head, tipY - (dy + dx) * head));
        }

        /// <summary>The line drawn along a shape's edge, whether the point is inside it or out.</summary>
        private static float Outline(float shape) => Math.Abs(shape) - Stroke;

        private static float Line(float x, float y, float ax, float ay, float bx, float by) => Segment(x, y, ax, ay, bx, by, Stroke);

        /// <summary>
        /// The line along the circle around (<paramref name="cx"/>, <paramref name="cy"/>) counter-clockwise from
        /// <paramref name="from"/> to <paramref name="to"/> degrees.
        /// </summary>
        private static float Arc(float x, float y, float cx, float cy, float r, float from, float to)
        {
            var angle = Math.Atan2(y - cy, x - cx) * 180.0 / Math.PI;
            if (Degrees(angle - from) <= Degrees(to - from)) return Outline(Circle(x, y, cx, cy, r));

            float EndDistance(float degrees)
            {
                var radians = degrees * Math.PI / 180.0;
                return Length(x - cx - r * (float)Math.Cos(radians), y - cy - r * (float)Math.Sin(radians));
            }
            return Math.Min(EndDistance(from), EndDistance(to)) - Stroke;
        }

        /// <summary>An angle brought into 0 to 360 degrees.</summary>
        private static double Degrees(double angle) => (angle % 360.0 + 360.0) % 360.0;

        private static float Circle(float x, float y, float cx, float cy, float r) => Length(x - cx, y - cy) - r;

        private static float Box(float x, float y, float cx, float cy, float halfWidth, float halfHeight)
        {
            var dx = Math.Abs(x - cx) - halfWidth;
            var dy = Math.Abs(y - cy) - halfHeight;
            return Length(Math.Max(dx, 0f), Math.Max(dy, 0f)) + Math.Min(Math.Max(dx, dy), 0f);
        }

        private static float Segment(float x, float y, float ax, float ay, float bx, float by, float halfWidth)
        {
            var px = x - ax;
            var py = y - ay;
            var dx = bx - ax;
            var dy = by - ay;
            var t = Clamp01((px * dx + py * dy) / (dx * dx + dy * dy));
            return Length(px - dx * t, py - dy * t) - halfWidth;
        }

        /// <summary>The signed distance to a closed polygon given as x, y pairs.</summary>
        private static float Polygon(float x, float y, float[] points)
        {
            var count = points.Length / 2;
            var distance = float.MaxValue;
            var inside = false;
            for (int i = 0, j = count - 1; i < count; j = i++)
            {
                float ax = points[2 * j], ay = points[2 * j + 1], bx = points[2 * i], by = points[2 * i + 1];
                distance = Math.Min(distance, Segment(x, y, ax, ay, bx, by, 0f));
                if ((by > y) != (ay > y) && x < (ax - bx) * (y - by) / (ay - by) + bx) inside = !inside;
            }
            return inside ? -distance : distance;
        }

        private static float Union(params float[] shapes)
        {
            var d = float.MaxValue;
            foreach (var shape in shapes) d = Math.Min(d, shape);
            return d;
        }

        private static void Rotate(ref float x, ref float y, float angle)
        {
            var cos = (float)Math.Cos(angle);
            var sin = (float)Math.Sin(angle);
            var rx = x * cos - y * sin;
            y = x * sin + y * cos;
            x = rx;
        }

        private static float Length(float x, float y) => (float)Math.Sqrt(x * x + y * y);

        private static float Clamp01(float value) => value < 0f ? 0f : value > 1f ? 1f : value;
    }
}
