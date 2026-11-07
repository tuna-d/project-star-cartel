using UnityEngine;
using UnityEngine.UI;

namespace StarCartel.Presentation
{
    /// <summary>A dark art field lit from either side by a Regional Tax Levy's two Star System colours.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class RegionalTaxField : MaskableGraphic
    {
        private Color _left;
        private Color _right;

        public void Show(Color left, Color right)
        {
            _left = left;
            _right = right;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vertices)
        {
            vertices.Clear();
            const int columns = 24;
            const int rows = 16;
            var rect = rectTransform.rect;
            if (rect.width <= 0f || rect.height <= 0f) return;
            var background = new Color(10f / 255f, 15f / 255f, 34f / 255f);
            // Match the mockup's circular lights: radius 60% of the diagonal from the side midpoint to a corner.
            var radius = new Vector2(rect.width, rect.height / 2f).magnitude * 0.6f;
            for (var y = 0; y <= rows; y++)
            for (var x = 0; x <= columns; x++)
            {
                var point = new Vector2(rect.width * x / columns, rect.height * y / rows);
                var left = Mathf.Clamp01(1f - Vector2.Distance(point, new Vector2(0f, rect.height / 2f)) / radius) * 0.55f;
                var right = Mathf.Clamp01(1f - Vector2.Distance(point, new Vector2(rect.width, rect.height / 2f)) / radius) * 0.55f;
                var tint = Color.Lerp(Color.Lerp(background, _right, right), _left, left);
                vertices.AddVert(rect.min + point, tint, Vector2.zero);
            }
            for (var y = 0; y < rows; y++)
            for (var x = 0; x < columns; x++)
            {
                var first = y * (columns + 1) + x;
                vertices.AddTriangle(first, first + columns + 1, first + 1);
                vertices.AddTriangle(first + 1, first + columns + 1, first + columns + 2);
            }
        }
    }
}
