using UnityEngine;
using UnityEngine.UI;

namespace StarCartel.Presentation
{
    /// <summary>A slanted, outlined key and chevron drive drawn as UI geometry, including its clipped light sweep.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class ThrusterKeyGraphic : MaskableGraphic
    {
        private Color _ink;
        private bool _ready, _hover, _refused, _quiet;
        private float _sweep = -1f;

        public void Draw(Color ink, bool ready, bool hover, bool refused, bool quiet, float sweep)
        {
            if (_ink == ink && _ready == ready && _hover == hover && _refused == refused && _quiet == quiet && _sweep == sweep) return;
            _ink = ink; _ready = ready; _hover = hover; _refused = refused; _quiet = quiet; _sweep = sweep;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (_hover && !_quiet)
            {
                for (var halo = 3; halo > 0; halo--)
                    Quad(mesh, -halo * 0.012f, 1f + halo * 0.012f, -halo * 0.035f, 1f + halo * 0.035f,
                        new Color(_ink.r, _ink.g, _ink.b, 0.07f));
            }
            Quad(mesh, 0f, 1f, 0f, 1f, _quiet ? new Color32(42, 52, 86, 255) : _ink);
            if (!_ready || _refused)
                Quad(mesh, 0.012f, 0.988f, 0.025f, 0.975f, _quiet ? Tokens.Colors.Background
                    : _refused ? new Color32(58, 42, 16, 255)
                    : _hover ? new Color32(27, 57, 65, 255) : Tokens.Colors.Surface);
            if (_sweep >= 0f)
            {
                // Narrow strips follow the key's slant and stay inside its silhouette.
                for (var i = 0; i < 80; i++)
                {
                    var x = i / 80f;
                    var alpha = Mathf.Max(0f, 1f - Mathf.Abs(x - (_sweep * 2f - 0.5f)) / 0.12f) * 0.5f;
                    if (alpha > 0f) Quad(mesh, x, x + 1f / 80f, 0f, 1f, new Color(1f, 1f, 1f, alpha));
                }
            }
            var arrow = _ready && !_refused ? Tokens.Colors.Background : _ink;
            for (var i = 0; i < 3; i++)
            {
                var x = 0.79f + i * 0.042f;
                Polygon(mesh, new Vector2(x, 0.65f), new Vector2(x + 0.023f, 0.5f),
                    new Vector2(x + 0.035f, 0.5f), new Vector2(x + 0.012f, 0.65f), arrow);
                Polygon(mesh, new Vector2(x + 0.023f, 0.5f), new Vector2(x, 0.35f),
                    new Vector2(x + 0.012f, 0.35f), new Vector2(x + 0.035f, 0.5f), arrow);
            }
        }

        private void Quad(VertexHelper mesh, float left, float right, float bottom, float top, Color tint) =>
            Polygon(mesh, Slant(left, bottom), Slant(right, bottom), Slant(right, top), Slant(left, top), tint);

        private static Vector2 Slant(float x, float y) => new Vector2(x * 0.91f + y * 0.09f, y);

        private void Polygon(VertexHelper mesh, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color tint)
        {
            var start = mesh.currentVertCount;
            AddPoint(mesh, a, tint); AddPoint(mesh, b, tint);
            AddPoint(mesh, c, tint); AddPoint(mesh, d, tint);
            mesh.AddTriangle(start, start + 1, start + 2);
            mesh.AddTriangle(start, start + 2, start + 3);
        }

        private void AddPoint(VertexHelper mesh, Vector2 point, Color tint)
        {
            var r = rectTransform.rect;
            mesh.AddVert(new Vector3(r.xMin + point.x * r.width, r.yMin + (0.18f + point.y * 0.4f) * r.height),
                tint * color, Vector2.zero);
        }
    }
}
