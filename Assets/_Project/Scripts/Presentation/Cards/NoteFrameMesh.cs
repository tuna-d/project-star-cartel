using System.Collections.Generic;
using UnityEngine;

namespace StarCartel.Presentation
{
    /// <summary>
    /// The thin inner frame line of a money card (the Crystal chip), in pixels from the bottom-left of a <c>width</c> x <c>height</c>
    /// rectangle: one hairline a few pixels inside the card's edge all the way round.
    /// </summary>
    public sealed class NoteFrameMesh
    {
        /// <summary>Where the line lies, in pixels in from the face edge at table size (the face is 192 wide), and how thick it is.</summary>
        public const float Inset = 8f;
        public const float Line = 1.2f;

        private readonly List<Vector2> _points = new List<Vector2>();
        private readonly List<int> _triangles = new List<int>();

        public IReadOnlyList<Vector2> Points => _points;
        public IReadOnlyList<int> Triangles => _triangles;

        /// <summary>The frame of a card whose face is <paramref name="width"/> x <paramref name="height"/>; <paramref name="scale"/> 1 is the table size.</summary>
        public static NoteFrameMesh Build(float width, float height, float scale = 1f)
        {
            var mesh = new NoteFrameMesh();
            mesh.Outline(Inset * scale, Line * scale, width, height);
            return mesh;
        }

        private void Outline(float inset, float thickness, float width, float height)
        {
            var x0 = inset;
            var y0 = inset;
            var x1 = width - inset;
            var y1 = height - inset;
            Quad(x0, y1 - thickness, x1, y1);
            Quad(x0, y0, x1, y0 + thickness);
            Quad(x0, y0 + thickness, x0 + thickness, y1 - thickness);
            Quad(x1 - thickness, y0 + thickness, x1, y1 - thickness);
        }

        private void Quad(float x0, float y0, float x1, float y1)
        {
            var first = _points.Count;
            _points.Add(new Vector2(x0, y0));
            _points.Add(new Vector2(x0, y1));
            _points.Add(new Vector2(x1, y1));
            _points.Add(new Vector2(x1, y0));
            _triangles.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
        }
    }
}
