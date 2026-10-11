using System.Collections.Generic;
using UnityEngine;

namespace StarCartel.Presentation
{
    /// <summary>The part of a card's art rectangle one illustration covers.</summary>
    public enum CardArtPart
    {
        /// <summary>The whole rectangle.</summary>
        Full,

        /// <summary>Drawn over a first illustration: clear at the left, fully shown at the right (a Dual Planet's blend).</summary>
        BlendedRight,

        /// <summary>The left of the diagonal cut (a Regional Tax Levy's first Star System).</summary>
        SplitLeft,

        /// <summary>The right of the diagonal cut (a Regional Tax Levy's second Star System).</summary>
        SplitRight,
    }

    /// <summary>How far down the art the fade reaches.</summary>
    public enum CardArtFade
    {
        /// <summary>Fades from <see cref="CardArtMesh.FadeStart"/> to nothing at the bottom of the art.</summary>
        Standard,

        /// <summary>
        /// Gone by <see cref="CardArtMesh.ShortFadeEnd"/>: for a card whose face is a bright colour, where fading dark art
        /// into it would dim the rule text.
        /// </summary>
        Short,
    }

    /// <summary>
    /// The geometry of a card's illustration in the unit square (x to the right, y down from the card's top edge): a grid of
    /// triangles whose vertex alpha makes the art fade into the card body (and blend, for a Dual Planet), cut along the
    /// diagonal for a Split Art half. The fade lives in the mesh, so it needs nothing from the shader and costs no extra pass.
    /// </summary>
    public sealed class CardArtMesh
    {
        private const int Columns = 8;
        private const int Rows = 12;

        /// <summary>Where, down the art, the fade begins; the art is fully faded at the bottom.</summary>
        public const float FadeStart = 0.45f;

        /// <summary>Where a <see cref="CardArtFade.Short"/> fade begins and where it is over.</summary>
        public const float ShortFadeStart = 0.2f;
        public const float ShortFadeEnd = 0.6f;

        /// <summary>
        /// The share of an illustration's height that is cut off at the top, so its subject (drawn about 42% down) sits between
        /// the card's Star System band and its name plate instead of behind the name.
        /// </summary>
        public const float CropTop = 0.18f;

        private readonly List<Vector2> _points = new List<Vector2>();
        private readonly List<float> _alphas = new List<float>();
        private readonly List<int> _triangles = new List<int>();

        public IReadOnlyList<Vector2> Points => _points;
        public IReadOnlyList<float> Alphas => _alphas;
        public IReadOnlyList<int> Triangles => _triangles;

        /// <summary>1 above <see cref="FadeStart"/>, easing to 0 at the bottom of the art.</summary>
        public static float FadeAlpha(float y, CardArtFade fade = CardArtFade.Standard) =>
            fade == CardArtFade.Short ? 1f - Smooth(ShortFadeStart, ShortFadeEnd, y) : 1f - Smooth(FadeStart, 1f, y);

        /// <summary>The x of the diagonal cut at height <paramref name="y"/>: right at the top, left at the bottom.</summary>
        public static float SplitX(float y) => 0.625f - 0.25f * y;

        /// <summary>
        /// The part of an image of aspect <paramref name="imageAspect"/> (width / height) that fills a rectangle of
        /// aspect <paramref name="rectAspect"/> without stretching: centred sideways, the top kept (below the
        /// <paramref name="cropTop"/> share that is skipped). In UV space (y up).
        /// </summary>
        public static Rect CoverUv(float imageAspect, float rectAspect, float cropTop = 0f)
        {
            var kept = 1f - cropTop;
            var keptAspect = imageAspect / kept;
            if (rectAspect < keptAspect)
            {
                var width = rectAspect / keptAspect;
                return new Rect((1f - width) / 2f, 0f, width, kept);
            }
            var height = kept * keptAspect / rectAspect;
            return new Rect(0f, kept - height, 1f, height);
        }

        public static CardArtMesh Build(CardArtPart part, CardArtFade fade = CardArtFade.Standard)
        {
            var mesh = new CardArtMesh();
            for (var row = 0; row < Rows; row++)
            for (var column = 0; column < Columns; column++)
            {
                var x0 = (float)column / Columns;
                var x1 = (float)(column + 1) / Columns;
                var y0 = (float)row / Rows;
                var y1 = (float)(row + 1) / Rows;
                var cell = new List<Vector2> { new Vector2(x0, y0), new Vector2(x1, y0), new Vector2(x1, y1), new Vector2(x0, y1) };
                if (part == CardArtPart.SplitLeft) cell = Clip(cell, 1f);
                else if (part == CardArtPart.SplitRight) cell = Clip(cell, -1f);
                mesh.AddPolygon(cell, part, fade);
            }
            return mesh;
        }

        private void AddPolygon(List<Vector2> polygon, CardArtPart part, CardArtFade fade)
        {
            if (polygon.Count < 3) return;
            var first = _points.Count;
            foreach (var point in polygon)
            {
                _points.Add(point);
                _alphas.Add(AlphaAt(point, part, fade));
            }
            for (var i = 1; i < polygon.Count - 1; i++)
            {
                _triangles.Add(first);
                _triangles.Add(first + i);
                _triangles.Add(first + i + 1);
            }
        }

        private static float AlphaAt(Vector2 point, CardArtPart part, CardArtFade fade)
        {
            var alpha = FadeAlpha(point.y, fade);
            if (part == CardArtPart.BlendedRight) alpha *= Smooth(0.3f, 0.7f, point.x + (0.5f - point.y) * 0.2f);
            return alpha;
        }

        /// <summary>The part of <paramref name="polygon"/> on one side of the cut: <paramref name="side"/> 1 keeps the left, -1 the right.</summary>
        private static List<Vector2> Clip(List<Vector2> polygon, float side)
        {
            float Inside(Vector2 p) => side * (SplitX(p.y) - p.x);
            var result = new List<Vector2>();
            for (var i = 0; i < polygon.Count; i++)
            {
                var a = polygon[i];
                var b = polygon[(i + 1) % polygon.Count];
                var da = Inside(a);
                var db = Inside(b);
                if (da >= 0f) result.Add(a);
                if ((da > 0f && db < 0f) || (da < 0f && db > 0f))
                    result.Add(Vector2.Lerp(a, b, da / (da - db)));
            }
            return result;
        }

        private static float Smooth(float from, float to, float value)
        {
            var t = Mathf.Clamp01((value - from) / (to - from));
            return t * t * (3f - 2f * t);
        }
    }
}
