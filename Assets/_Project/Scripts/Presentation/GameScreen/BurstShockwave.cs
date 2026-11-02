using UnityEngine;
using UnityEngine.UI;

namespace StarCartel.Presentation
{
    /// <summary>A hollow UI ring, with no filled centre and no runtime texture allocation.</summary>
    public sealed class BurstShockwave : Image
    {
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var rect = GetPixelAdjustedRect();
            var radius = Mathf.Min(rect.width, rect.height) * 0.5f;
            var inner = Mathf.Max(0f, radius - 2f);
            const int segments = 64;
            for (var i = 0; i <= segments; i++)
            {
                var angle = i * Mathf.PI * 2f / segments;
                var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                mesh.AddVert(rect.center + direction * radius, color, Vector2.zero);
                mesh.AddVert(rect.center + direction * inner, color, Vector2.zero);
                if (i == 0) continue;
                var v = i * 2;
                mesh.AddTriangle(v - 2, v, v - 1);
                mesh.AddTriangle(v - 1, v, v + 1);
            }
        }
    }
}
