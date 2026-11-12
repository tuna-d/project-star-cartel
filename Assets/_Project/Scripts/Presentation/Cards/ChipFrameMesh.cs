using System.Collections.Generic;
using UnityEngine;

namespace StarCartel.Presentation
{
    /// <summary>
    /// A thin inner frame line of a card (the Crystal chip's frame, the full-colour cards' inner frame), in pixels from the
    /// bottom-left of a <c>width</c> x <c>height</c> rectangle: one hairline all the way round. The line is a tent, clear
    /// <see cref="Soft"/> outside and inside its middle and solid along it, because a hard-edged hairline turns into pixel stairs
    /// when the card is tilted and the game is drawn without multisampling.
    /// </summary>
    public sealed class ChipFrameMesh
    {
        /// <summary>Where the line lies, in pixels in from the face edge at table size (the face is 192 wide), and how thick it is.</summary>
        public const float Inset = 8f;
        public const float Line = 1.2f;

        /// <summary>How far, in pixels at table size, the line's soft edge reaches out of its solid middle on each side.</summary>
        public const float Soft = 0.75f;

        private readonly List<Vector2> _points = new List<Vector2>();
        private readonly List<float> _alphas = new List<float>();
        private readonly List<int> _triangles = new List<int>();

        public IReadOnlyList<Vector2> Points => _points;

        /// <summary>The opacity of each point, 0 to 1.</summary>
        public IReadOnlyList<float> Alphas => _alphas;
        public IReadOnlyList<int> Triangles => _triangles;

        /// <summary>
        /// The frame of a card whose face is <paramref name="width"/> x <paramref name="height"/>; <paramref name="scale"/> 1 is the
        /// table size. <paramref name="inset"/> is where the line's soft outer edge starts, <paramref name="line"/> its thickness
        /// between the two soft edges' solid ends (both at table size).
        /// </summary>
        public static ChipFrameMesh Build(float width, float height, float scale = 1f) => Build(width, height, scale, Inset - Soft, Line);

        /// <inheritdoc cref="Build(float, float, float)"/>
        public static ChipFrameMesh Build(float width, float height, float scale, float outerInset, float line)
        {
            var mesh = new ChipFrameMesh();
            var outer = outerInset * scale;
            var middle = outer + (Soft + line / 2f) * scale;
            var inner = outer + (2f * Soft + line) * scale;
            mesh.Loop(outer, 0f, width, height);
            mesh.Loop(middle, 1f, width, height);
            mesh.Loop(inner, 0f, width, height);
            mesh.Ring(0);
            mesh.Ring(4);
            return mesh;
        }

        private void Loop(float inset, float alpha, float width, float height)
        {
            _points.Add(new Vector2(inset, inset));
            _points.Add(new Vector2(inset, height - inset));
            _points.Add(new Vector2(width - inset, height - inset));
            _points.Add(new Vector2(width - inset, inset));
            for (var i = 0; i < 4; i++) _alphas.Add(alpha);
        }

        /// <summary>A strip between the loop starting at <paramref name="first"/> and the next one.</summary>
        private void Ring(int first)
        {
            for (var i = 0; i < 4; i++)
            {
                var a = first + i;
                var b = first + (i + 1) % 4;
                _triangles.AddRange(new[] { a, b, b + 4, a, b + 4, a + 4 });
            }
        }
    }
}
