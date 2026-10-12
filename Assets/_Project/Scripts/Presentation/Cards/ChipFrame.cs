using UnityEngine;
using UnityEngine.UI;

namespace StarCartel.Presentation
{
    /// <summary>The thin inner frame line of a money card (<see cref="ChipFrameMesh"/>), drawn in the graphic's colour at any size.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class ChipFrame : MaskableGraphic
    {
        /// <summary>The table-size face width the pattern is designed for.</summary>
        private const float DesignWidth = 192f;

        protected override void OnPopulateMesh(VertexHelper vertices)
        {
            vertices.Clear();
            var rect = rectTransform.rect;
            if (rect.width <= 0f || rect.height <= 0f) return;

            var mesh = ChipFrameMesh.Build(rect.width, rect.height, rect.width / DesignWidth);
            foreach (var point in mesh.Points) vertices.AddVert(new Vector3(rect.xMin + point.x, rect.yMin + point.y), color, Vector2.zero);
            for (var i = 0; i < mesh.Triangles.Count; i += 3)
                vertices.AddTriangle(mesh.Triangles[i], mesh.Triangles[i + 1], mesh.Triangles[i + 2]);
        }
    }
}
