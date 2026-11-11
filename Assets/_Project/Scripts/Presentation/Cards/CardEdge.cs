using UnityEngine;
using UnityEngine.UI;

namespace StarCartel.Presentation
{
    /// <summary>
    /// The card's soft edges (<see cref="CardEdgeMesh"/>), drawn in the graphic's colour. As the <see cref="Part.Frame"/> it is the
    /// card's own image: the frame with an outline that fades out inside the card. As the <see cref="Part.Rim"/>, a child over the
    /// face, it hides the face's hard edge. It is an <see cref="Image"/> only so the card keeps one image whose colour is the
    /// frame's; it draws no sprite.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class CardEdge : Image
    {
        public enum Part
        {
            Frame,
            Rim,
        }

        [SerializeField] private Part part;
        [SerializeField] private float thickness;
        [SerializeField] private float radius;

        /// <summary>Sets which edge this draws, how wide the card's frame is and how round its outline (canvas units).</summary>
        public void Configure(Part newPart, float frameThickness, float outlineRadius)
        {
            part = newPart;
            thickness = frameThickness;
            radius = outlineRadius;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vertices)
        {
            vertices.Clear();
            var rect = rectTransform.rect;
            if (rect.width <= 0f || rect.height <= 0f) return;

            var mesh = part == Part.Frame
                ? CardEdgeMesh.Frame(rect.width, rect.height, radius)
                : CardEdgeMesh.Rim(rect.width, rect.height, radius, thickness);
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
