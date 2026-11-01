using UnityEngine;
using UnityEngine.UI;

namespace StarCartel.Presentation
{
    /// <summary>A rounded hairline fading from teal through faint glass to the charged Star System's colour.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class GlassSlateRim : MaskableGraphic
    {
        public Color EndColour { get; set; } = CardPalette.Action;

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var rect = rectTransform.rect;
            const float radius = 16f, thickness = 1.5f;
            const int steps = 12;
            for (var corner = 0; corner < 4; corner++)
            {
                var right = corner < 2;
                var top = corner == 0 || corner == 3;
                var centre = new Vector2(right ? rect.xMax - radius : rect.xMin + radius,
                    top ? rect.yMax - radius : rect.yMin + radius);
                for (var step = 0; step <= steps; step++)
                {
                    var angle = (90f - corner * 90f - step * 90f / steps) * Mathf.Deg2Rad;
                    var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                    var outside = centre + direction * radius;
                    var inside = centre + direction * (radius - thickness);
                    var t = Mathf.Clamp01(((outside.x - rect.xMin) / rect.width
                        + (rect.yMax - outside.y) / rect.height) / 2f);
                    var faint = new Color(1f, 1f, 1f, 0.08f);
                    var tint = t < 0.5f ? Color.Lerp(CardPalette.WithAlpha(CardPalette.Accent, 0.65f), faint, t * 2f)
                        : Color.Lerp(faint, CardPalette.WithAlpha(EndColour, 0.65f), (t - 0.5f) * 2f);
                    mesh.AddVert(outside, tint, Vector2.zero);
                    mesh.AddVert(inside, tint, Vector2.zero);
                }
            }
            var count = mesh.currentVertCount;
            for (var i = 0; i < count; i += 2)
            {
                var next = (i + 2) % count;
                mesh.AddTriangle(i, next, i + 1);
                mesh.AddTriangle(i + 1, next, next + 1);
            }
        }
    }
}
