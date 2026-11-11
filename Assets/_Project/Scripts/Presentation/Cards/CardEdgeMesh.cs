using System.Collections.Generic;
using UnityEngine;

namespace StarCartel.Presentation
{
    /// <summary>
    /// The soft edges of a card, in pixels from the bottom-left of a <c>width</c> x <c>height</c> card. The card's frame and
    /// its face are sprites with hard straight sides, and the illustration, the name plate and the body end in hard rectangles
    /// at the face's edge; tilted (the hand's fan, a drag, the zoom) all of those turn into pixel stairs, because the game is
    /// drawn without multisampling. So the frame is a mesh whose last <see cref="Feather"/> clears towards the outline
    /// (<see cref="Frame"/>), and a rim in the frame's colour lies over the face's edge and fades out across the face
    /// (<see cref="Rim"/>), hiding every hard edge under it. Both stay inside the card's outline.
    /// </summary>
    public sealed class CardEdgeMesh
    {
        /// <summary>How far, in card pixels, an edge fades from solid to clear.</summary>
        public const float Feather = 1.5f;

        /// <summary>How far past the face's edge the rim stays solid, so the face's stairs are fully covered.</summary>
        public const float Cover = 0f;

        /// <summary>How far under the face's edge the rim starts (it lies over the frame, in the same colour).</summary>
        public const float Lead = 1f;

        private const int CornerSteps = 6;

        private readonly List<Vector2> _points = new List<Vector2>();
        private readonly List<float> _alphas = new List<float>();
        private readonly List<int> _triangles = new List<int>();

        public IReadOnlyList<Vector2> Points => _points;
        public IReadOnlyList<float> Alphas => _alphas;
        public IReadOnlyList<int> Triangles => _triangles;

        /// <summary>
        /// The frame: the whole card with rounded corners of <paramref name="radius"/>, clear at its outline and solid
        /// <see cref="Feather"/> inside it.
        /// </summary>
        public static CardEdgeMesh Frame(float width, float height, float radius)
        {
            var mesh = new CardEdgeMesh();
            var outline = mesh.Loop(width, height, radius, 0f, 0f);
            var inner = mesh.Loop(width, height, radius, Feather, 1f);
            mesh.Band(outline, inner);
            mesh.Fan(inner, new Vector2(width / 2f, height / 2f));
            return mesh;
        }

        /// <summary>
        /// The rim over the face's edge, which lies <paramref name="thickness"/> inside the outline: solid up to
        /// <see cref="Cover"/> past it, then clear across <see cref="Feather"/>.
        /// </summary>
        public static CardEdgeMesh Rim(float width, float height, float radius, float thickness)
        {
            var mesh = new CardEdgeMesh();
            var start = mesh.Loop(width, height, radius, thickness - Lead, 1f);
            var solid = mesh.Loop(width, height, radius, thickness + Cover, 1f);
            var clear = mesh.Loop(width, height, radius, thickness + Cover + Feather, 0f);
            mesh.Band(start, solid);
            mesh.Band(solid, clear);
            return mesh;
        }

        /// <summary>A rounded rectangle <paramref name="inset"/> inside the outline; returns where its points start.</summary>
        private int Loop(float width, float height, float radius, float inset, float alpha)
        {
            var first = _points.Count;
            var r = Mathf.Clamp(radius - inset, 0f, Mathf.Min(width, height) / 2f - inset);
            var left = inset + r;
            var right = width - inset - r;
            var bottom = inset + r;
            var top = height - inset - r;
            // Counter-clockwise from the bottom-right corner.
            Corner(new Vector2(right, bottom), r, -90f, alpha);
            Corner(new Vector2(right, top), r, 0f, alpha);
            Corner(new Vector2(left, top), r, 90f, alpha);
            Corner(new Vector2(left, bottom), r, 180f, alpha);
            return first;
        }

        private void Corner(Vector2 centre, float radius, float fromDegrees, float alpha)
        {
            for (var i = 0; i <= CornerSteps; i++)
            {
                var angle = (fromDegrees + 90f * i / CornerSteps) * Mathf.Deg2Rad;
                _points.Add(centre + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius);
                _alphas.Add(alpha);
            }
        }

        private const int LoopLength = 4 * (CornerSteps + 1);

        /// <summary>The ring of quads between two loops.</summary>
        private void Band(int outer, int inner)
        {
            for (var i = 0; i < LoopLength; i++)
            {
                var next = (i + 1) % LoopLength;
                _triangles.AddRange(new[] { outer + i, outer + next, inner + next, outer + i, inner + next, inner + i });
            }
        }

        /// <summary>The inside of a loop, as a fan from <paramref name="centre"/>.</summary>
        private void Fan(int loop, Vector2 centre)
        {
            var middle = _points.Count;
            _points.Add(centre);
            _alphas.Add(_alphas[loop]);
            for (var i = 0; i < LoopLength; i++)
                _triangles.AddRange(new[] { middle, loop + i, loop + (i + 1) % LoopLength });
        }
    }
}
