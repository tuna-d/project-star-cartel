using System.Collections.Generic;
using UnityEngine;

namespace StarCartel.Presentation
{
    /// <summary>
    /// The patterned inner frame of a Dark Note, in pixels from the bottom-left of a <c>width</c> x <c>height</c> rectangle: two
    /// thin lines with a row of small diamonds between them all the way round.
    /// </summary>
    public sealed class NoteFrameMesh
    {
        private readonly List<Vector2> _points = new List<Vector2>();
        private readonly List<int> _triangles = new List<int>();

        public IReadOnlyList<Vector2> Points => _points;
        public IReadOnlyList<int> Triangles => _triangles;

        /// <summary>The frame of a card whose face is <paramref name="width"/> x <paramref name="height"/>; <paramref name="scale"/> 1 is the table size.</summary>
        public static NoteFrameMesh Build(float width, float height, float scale = 1f)
        {
            var mesh = new NoteFrameMesh();
            var line = 1.5f * scale;
            var outer = 3f * scale;
            var inner = 11f * scale;
            mesh.Outline(outer, line, width, height);
            mesh.Outline(inner, line, width, height);

            var middle = (outer + inner) / 2f + line / 2f;
            var radius = 2.6f * scale;
            var step = 11f * scale;
            var span = width - 2f * middle;
            var count = Mathf.Max(1, Mathf.RoundToInt(span / step));
            for (var i = 0; i <= count; i++)
            {
                var x = middle + span * i / count;
                mesh.Diamond(x, middle, radius);
                mesh.Diamond(x, height - middle, radius);
            }
            span = height - 2f * middle;
            count = Mathf.Max(1, Mathf.RoundToInt(span / step));
            for (var i = 1; i < count; i++)
            {
                var y = middle + span * i / count;
                mesh.Diamond(middle, y, radius);
                mesh.Diamond(width - middle, y, radius);
            }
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

        private void Diamond(float x, float y, float radius)
        {
            var first = _points.Count;
            _points.Add(new Vector2(x - radius, y));
            _points.Add(new Vector2(x, y + radius));
            _points.Add(new Vector2(x + radius, y));
            _points.Add(new Vector2(x, y - radius));
            _triangles.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
        }
    }
}
