using UnityEngine;
using UnityEngine.UI;

namespace StarCartel.Presentation
{
    /// <summary>
    /// A thin soft inner frame line of a card (<see cref="ChipFrameMesh"/>), drawn in the graphic's colour at any size. By default
    /// the Crystal chip's frame; <see cref="Configure"/> makes it a flush, thicker line for the full-colour cards' inner frame.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class ChipFrame : MaskableGraphic
    {
        /// <summary>The table-size face width the pattern is designed for.</summary>
        private const float DesignWidth = 192f;

        [SerializeField] private bool custom;
        [SerializeField] private float outerInset;
        [SerializeField] private float line;
        [SerializeField] private float lineScale = 1f;

        /// <summary>Draws the line with its soft outer edge <paramref name="newOuterInset"/> in from the rect and <paramref name="newLine"/> thick (table-size pixels, times <paramref name="newScale"/>).</summary>
        public void Configure(float newOuterInset, float newLine, float newScale)
        {
            custom = true;
            lineScale = newScale;
            outerInset = newOuterInset;
            line = newLine;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vertices)
        {
            vertices.Clear();
            var rect = rectTransform.rect;
            if (rect.width <= 0f || rect.height <= 0f) return;

            var scale = rect.width / DesignWidth;
            var mesh = custom ? ChipFrameMesh.Build(rect.width, rect.height, lineScale, outerInset, line) : ChipFrameMesh.Build(rect.width, rect.height, scale);
            for (var i = 0; i < mesh.Points.Count; i++)
            {
                var tint = color;
                tint.a *= mesh.Alphas[i];
                vertices.AddVert(new Vector3(rect.xMin + mesh.Points[i].x, rect.yMin + mesh.Points[i].y), tint, Vector2.zero);
            }
            for (var i = 0; i < mesh.Triangles.Count; i += 3)
                vertices.AddTriangle(mesh.Triangles[i], mesh.Triangles[i + 1], mesh.Triangles[i + 2]);
        }
    }
}
