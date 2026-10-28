using UnityEngine;
using UnityEngine.UI;

namespace StarCartel.Presentation
{
    /// <summary>The round Vault door from the polish mockup, kept sharp at every screen size.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class VaultDoorGraphic : MaskableGraphic
    {
        private const int Segments = 96;
        private static readonly Color Teal = new Color(47f / 255f, 230f / 255f, 196f / 255f);
        private bool _dial;

        public void DrawDial()
        {
            _dial = true;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var rect = rectTransform.rect;
            if (rect.width <= 0f || rect.height <= 0f) return;
            if (_dial)
            {
                for (var tick = 0; tick < 24; tick++)
                    RadialBox(mesh, tick * 15f, 11f, 4f, tick % 3 == 0 ? 12f : 7f,
                        new Color(Teal.r, Teal.g, Teal.b, tick % 3 == 0 ? 1f : 0.5f));
                return;
            }

            Disc(mesh, 78f, new Color32(12, 19, 38, 255), new Color32(12, 19, 38, 255));
            Ring(mesh, 78f, 6f, new Color32(191, 247, 236, 255), new Color32(26, 142, 122, 255));
            for (var bolt = 0; bolt < 4; bolt++)
                RadialBox(mesh, 45f + bolt * 90f, 28f, 12f, 14f, new Color32(59, 74, 120, 255));
            Disc(mesh, 48f, new Color32(34, 55, 95, 255), new Color32(14, 23, 48, 255));
            Ring(mesh, 48f, 3f, Teal, Teal);
            Quad(mesh, new Vector2(0f, -27f), new Vector2(7f, -34f),
                new Vector2(0f, -41f), new Vector2(-7f, -34f), Teal);
        }

        private Vector3 Position(Vector2 point)
        {
            var rect = rectTransform.rect;
            return rect.center + point * (Mathf.Min(rect.width, rect.height) / 170f);
        }

        private static Vector2 Around(float angle, float radius) =>
            new Vector2(Mathf.Sin(angle), Mathf.Cos(angle)) * radius;

        private void Disc(VertexHelper mesh, float radius, Color centre, Color edge)
        {
            var start = mesh.currentVertCount;
            mesh.AddVert(Position(Vector2.zero), centre * color, Vector2.zero);
            for (var segment = 0; segment <= Segments; segment++)
                mesh.AddVert(Position(Around(segment * Mathf.PI * 2f / Segments, radius)), edge * color, Vector2.zero);
            for (var segment = 0; segment < Segments; segment++)
                mesh.AddTriangle(start, start + segment + 1, start + segment + 2);
        }

        private void Ring(VertexHelper mesh, float radius, float thickness, Color light, Color dark)
        {
            var start = mesh.currentVertCount;
            for (var segment = 0; segment <= Segments; segment++)
            {
                var angle = segment * Mathf.PI * 2f / Segments;
                var tint = Color.Lerp(light, dark, (Mathf.Sin(angle) - Mathf.Cos(angle) + 2f) / 4f) * color;
                mesh.AddVert(Position(Around(angle, radius + thickness / 2f)), tint, Vector2.zero);
                mesh.AddVert(Position(Around(angle, radius - thickness / 2f)), tint, Vector2.zero);
                if (segment == Segments) continue;
                var next = start + segment * 2;
                mesh.AddTriangle(next, next + 1, next + 2);
                mesh.AddTriangle(next + 2, next + 1, next + 3);
            }
        }

        private void RadialBox(VertexHelper mesh, float degrees, float top, float width, float height, Color tint)
        {
            var rotation = Quaternion.Euler(0f, 0f, -degrees);
            Vector2 Turn(float x, float y) => rotation * new Vector3(x, 85f - y);
            Quad(mesh, Turn(-width / 2f, top), Turn(width / 2f, top),
                Turn(width / 2f, top + height), Turn(-width / 2f, top + height), tint);
        }

        private void Quad(VertexHelper mesh, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color tint)
        {
            var start = mesh.currentVertCount;
            mesh.AddVert(Position(a), tint * color, Vector2.zero);
            mesh.AddVert(Position(b), tint * color, Vector2.zero);
            mesh.AddVert(Position(c), tint * color, Vector2.zero);
            mesh.AddVert(Position(d), tint * color, Vector2.zero);
            mesh.AddTriangle(start, start + 1, start + 2);
            mesh.AddTriangle(start, start + 2, start + 3);
        }
    }
}
