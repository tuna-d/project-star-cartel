using System;
using StarCartel.Presentation;

namespace StarCartel.EditorTools
{
    /// <summary>
    /// Paints the card icons as white shapes on a clear square, for <see cref="CardVisualGenerator"/> to save as
    /// sprites; the card tints them. Each shape is a signed distance (negative inside) over the square from -1 to 1,
    /// y up, so the edges come out smooth at any size.
    /// </summary>
    public static class CardIconPainter
    {
        private delegate float Shape(float x, float y);

        /// <summary>The icon's coverage, 0 to 1, row by row from the bottom, as <c>Texture2D.SetPixels</c> takes it.</summary>
        public static float[] Paint(CardIcon icon, int size)
        {
            var alpha = new float[size * size];
            var shape = ShapeOf(icon);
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
                case CardIcon.TaxLevy: return TaxLevy;
                case CardIcon.SystemInvasion: return Crosshair;
                case CardIcon.SpySatellite: return Satellite;
                case CardIcon.PlanetSwap: return Swap;
                case CardIcon.Bounty: return Star;
                case CardIcon.GalacticGala: return Burst;
                case CardIcon.DoubleTax: return TwoCrystals;
                case CardIcon.SpaceStation: return Station;
                case CardIcon.OrbitalColony: return Orbit;
                case CardIcon.RaiseShields: return ShieldEmblem;
                case CardIcon.WarpJump: return Chevrons;
                default: return null;
            }
        }

        /// <summary>A crystal over a downward arrow: Crystals taken from the other players.</summary>
        private static float TaxLevy(float x, float y) =>
            Union(
                Subtract(Diamond(x, y - 0.3f, 0.48f, 0.55f), Diamond(x, y - 0.3f, 0.2f, 0.24f)),
                Segment(x, y, 0f, -0.25f, 0f, -0.75f, 0.08f),
                Segment(x, y, -0.3f, -0.5f, 0f, -0.8f, 0.08f),
                Segment(x, y, 0.3f, -0.5f, 0f, -0.8f, 0.08f));

        /// <summary>A target's crosshair.</summary>
        private static float Crosshair(float x, float y) =>
            Union(
                Ring(x, y, 0f, 0f, 0.62f, 0.09f),
                Circle(x, y, 0f, 0f, 0.14f),
                Segment(x, y, 0f, 0.35f, 0f, 0.92f, 0.07f),
                Segment(x, y, 0f, -0.35f, 0f, -0.92f, 0.07f),
                Segment(x, y, 0.35f, 0f, 0.92f, 0f, 0.07f),
                Segment(x, y, -0.35f, 0f, -0.92f, 0f, 0.07f));

        /// <summary>A satellite: a body between two solar panels, tilted.</summary>
        private static float Satellite(float x, float y)
        {
            Rotate(ref x, ref y, 0.5f);
            return Union(
                Box(x, y, 0f, 0f, 0.2f, 0.2f),
                Box(x, y, -0.6f, 0f, 0.28f, 0.16f),
                Box(x, y, 0.6f, 0f, 0.28f, 0.16f),
                Segment(x, y, 0f, 0.2f, 0f, 0.45f, 0.05f),
                Circle(x, y, 0f, 0.55f, 0.11f));
        }

        /// <summary>Two planets with arrows running both ways between them.</summary>
        private static float Swap(float x, float y) =>
            Union(
                Circle(x, y, -0.58f, 0f, 0.3f),
                Circle(x, y, 0.58f, 0f, 0.3f),
                Arrow(x, y, -0.4f, 0.55f, 0.4f, 0.55f),
                Arrow(x, y, 0.4f, -0.55f, -0.4f, -0.55f));

        /// <summary>A five-pointed star.</summary>
        private static float Star(float x, float y)
        {
            const float outer = 0.85f, inner = 0.36f;
            var points = new float[20];
            for (var i = 0; i < 10; i++)
            {
                var angle = Math.PI / 2 + i * Math.PI / 5;
                var r = i % 2 == 0 ? outer : inner;
                points[2 * i] = (float)(Math.Cos(angle) * r);
                points[2 * i + 1] = (float)(Math.Sin(angle) * r) - 0.05f;
            }
            return Polygon(x, y, points);
        }

        /// <summary>A firework: a burst of long and short rays around a spark.</summary>
        private static float Burst(float x, float y)
        {
            var d = Circle(x, y, 0f, 0f, 0.16f);
            for (var i = 0; i < 8; i++)
            {
                var angle = i * Math.PI / 4;
                var (cos, sin) = ((float)Math.Cos(angle), (float)Math.Sin(angle));
                var end = i % 2 == 0 ? 0.9f : 0.62f;
                d = Union(d, Segment(x, y, cos * 0.32f, sin * 0.32f, cos * end, sin * end, 0.07f));
            }
            return d;
        }

        /// <summary>Two crystals side by side: twice the Tax.</summary>
        private static float TwoCrystals(float x, float y) =>
            Union(
                Subtract(Diamond(x, y, -0.4f, 0.38f, 0.7f), Diamond(x, y, -0.4f, 0.16f, 0.34f)),
                Subtract(Diamond(x, y, 0.4f, 0.38f, 0.7f), Diamond(x, y, 0.4f, 0.16f, 0.34f)));

        /// <summary>A space station: a wheel with a hub and four spokes.</summary>
        private static float Station(float x, float y) =>
            Union(
                Ring(x, y, 0f, 0f, 0.7f, 0.1f),
                Circle(x, y, 0f, 0f, 0.2f),
                Segment(x, y, -0.7f, 0f, 0.7f, 0f, 0.06f),
                Segment(x, y, 0f, -0.7f, 0f, 0.7f, 0.06f));

        /// <summary>A planet in a tilted orbit, with a colony moon on it.</summary>
        private static float Orbit(float x, float y)
        {
            var planet = Circle(x, y, 0f, 0f, 0.34f);
            var rx = x;
            var ry = y;
            Rotate(ref rx, ref ry, 0.45f);
            var orbit = Subtract(EllipseRing(rx, ry, 0.8f, 0.3f, 0.06f), Circle(x, y, 0f, 0f, 0.44f));
            return Union(planet, orbit, Circle(rx, ry, 0.8f, 0f, 0.14f));
        }

        /// <summary>A shield: an outline around a smaller solid shield.</summary>
        private static float ShieldEmblem(float x, float y) =>
            Union(
                Math.Abs(ShieldShape(x, y, 0.88f)) - 0.07f,
                ShieldShape(x, y, 0.52f));

        /// <summary>A shield, flat on top and pointed at the bottom, scaled by <paramref name="scale"/>.</summary>
        private static float ShieldShape(float x, float y, float scale)
        {
            x /= scale;
            y /= scale;
            var top = Box(x, y, 0f, 0.35f, 0.65f, 0.4f);
            // The bottom is where two circles overlap, meeting at the point.
            var bottom = Intersect(Circle(x, y, 0.4f, 0f, 1.05f), Circle(x, y, -0.4f, 0f, 1.05f), y);
            return Union(top, bottom) * scale;
        }

        /// <summary>Two chevrons pointing ahead: a jump forward.</summary>
        private static float Chevrons(float x, float y) =>
            Union(
                Segment(x, y, -0.7f, 0.6f, -0.1f, 0f, 0.12f),
                Segment(x, y, -0.7f, -0.6f, -0.1f, 0f, 0.12f),
                Segment(x, y, 0.05f, 0.6f, 0.65f, 0f, 0.12f),
                Segment(x, y, 0.05f, -0.6f, 0.65f, 0f, 0.12f));

        private static float Arrow(float x, float y, float fromX, float fromY, float toX, float toY)
        {
            var dx = toX - fromX;
            var dy = toY - fromY;
            var length = (float)Math.Sqrt(dx * dx + dy * dy);
            dx /= length;
            dy /= length;
            const float head = 0.2f;
            return Union(
                Segment(x, y, fromX, fromY, toX, toY, 0.06f),
                Segment(x, y, toX, toY, toX - dx * head - dy * head, toY - dy * head + dx * head, 0.06f),
                Segment(x, y, toX, toY, toX - dx * head + dy * head, toY - dy * head - dx * head, 0.06f));
        }

        private static float Circle(float x, float y, float cx, float cy, float r) => Length(x - cx, y - cy) - r;

        private static float Ring(float x, float y, float cx, float cy, float r, float halfWidth) =>
            Math.Abs(Circle(x, y, cx, cy, r)) - halfWidth;

        private static float EllipseRing(float x, float y, float a, float b, float halfWidth) =>
            Math.Abs((Length(x / a, y / b) - 1f) * Math.Min(a, b)) - halfWidth;

        private static float Box(float x, float y, float cx, float cy, float halfWidth, float halfHeight)
        {
            var dx = Math.Abs(x - cx) - halfWidth;
            var dy = Math.Abs(y - cy) - halfHeight;
            return Length(Math.Max(dx, 0f), Math.Max(dy, 0f)) + Math.Min(Math.Max(dx, dy), 0f);
        }

        /// <summary>A crystal: a diamond <paramref name="halfWidth"/> wide and <paramref name="halfHeight"/> high.</summary>
        private static float Diamond(float x, float y, float halfWidth, float halfHeight) => Diamond(x, y, 0f, halfWidth, halfHeight);

        private static float Diamond(float x, float y, float cx, float halfWidth, float halfHeight) =>
            Polygon(x, y, new[] { cx, halfHeight, cx + halfWidth, 0f, cx, -halfHeight, cx - halfWidth, 0f });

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

        /// <summary>Where both shapes are, kept below the line y = 0.</summary>
        private static float Intersect(float a, float b, float y) => Math.Max(Math.Max(a, b), y - 0f);

        private static float Union(params float[] shapes)
        {
            var d = float.MaxValue;
            foreach (var shape in shapes) d = Math.Min(d, shape);
            return d;
        }

        private static float Subtract(float shape, float cut) => Math.Max(shape, -cut);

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
