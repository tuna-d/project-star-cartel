using UnityEngine;
using UnityEngine.UI;

namespace StarCartel.Presentation
{
    /// <summary>Resolution-independent Command deck frame, keys, tables and empty crew seats.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class CommandDeckGraphic : MaskableGraphic
    {
        internal const float TabSlant = 26f;
        internal const float TabSeam = 4f;

        public enum Shape { Frame, Tab, Key, Launch, Tile, Card, Table, Previous, Next, EmptySeat, Segment, OnlineTab }
        public Shape Drawing { get; set; }
        public int Seats { get; set; }
        private bool _selected;
        public bool Selected
        {
            get => _selected;
            set { _selected = value; SetVerticesDirty(); }
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var w = rectTransform.rect.width;
            var h = rectTransform.rect.height;
            if (w <= 0f || h <= 0f) return;
            if (Drawing == Shape.OnlineTab)
            {
                // The left edge follows the mission tab's right slant. Keep the dark cut
                // inside this outline, so both tabs form a single strip.
                SmoothPolygon(mesh, new[] { new Vector2(TabSlant, 0), new Vector2(TabSlant + TabSeam, 0),
                    new Vector2(TabSeam, h), new Vector2(0, h) }, Tokens.Colors.Background);
                SmoothPolygon(mesh, new[] { new Vector2(TabSlant + TabSeam, 0), new Vector2(w, 0),
                    new Vector2(w - TabSlant, h), new Vector2(TabSeam, h) }, color);
                return;
            }
            if (Drawing == Shape.Table)
            {
                var tint = Selected ? Tokens.Colors.Accent : Tokens.Colors.Slate;
                var centre = new Vector2(w / 2f, h / 2f);
                var scale = Mathf.Min(w, h) / 74f;
                if (Selected) Disc(mesh, centre, 24f * scale, CardPalette.WithAlpha(tint, 0.12f));
                Disc(mesh, centre, 18f * scale, tint);
                Disc(mesh, centre, 16f * scale, Selected ? new Color32(18, 61, 68, 255) : new Color32(20, 29, 56, 255));
                for (var seat = 0; seat < Seats; seat++)
                {
                    var angle = seat * Mathf.PI * 2f / Seats - Mathf.PI / 2f;
                    Disc(mesh, centre + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (29f * scale), 7f * scale, tint);
                }
                return;
            }
            if (Drawing == Shape.Segment)
            {
                // A crew size chip's bar, chamfered at its corners, on the chip's top edge; the rest of the rect only takes the click.
                const float side = 1f, barHeight = 8f, chamfer = 2f;
                SmoothPolygon(mesh, new[] { new Vector2(side + chamfer, 0f), new Vector2(w - side - chamfer, 0f), new Vector2(w - side, chamfer),
                    new Vector2(w - side, barHeight - chamfer), new Vector2(w - side - chamfer, barHeight),
                    new Vector2(side + chamfer, barHeight), new Vector2(side, barHeight - chamfer), new Vector2(side, chamfer) }, color);
                return;
            }
            if (Drawing == Shape.Previous || Drawing == Shape.Next || Drawing == Shape.EmptySeat)
            {
                var centre = new Vector2(w / 2f, h / 2f);
                var radius = Mathf.Min(w, h) / 2f - 1f;
                const int segments = 64;
                for (var i = 0; Drawing == Shape.EmptySeat && i < segments; i++)
                {
                    if (Drawing == Shape.EmptySeat && i % 4 >= 2) continue;
                    var a = i * Mathf.PI * 2f / segments;
                    var b = (i + 1) * Mathf.PI * 2f / segments;
                    Polygon(mesh, new[] { centre + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius,
                        centre + new Vector2(Mathf.Cos(b), Mathf.Sin(b)) * radius,
                        centre + new Vector2(Mathf.Cos(b), Mathf.Sin(b)) * (radius - 2f),
                        centre + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (radius - 2f) }, color);
                }
                if (Drawing == Shape.EmptySeat) return;
                var direction = Drawing == Shape.Next ? 1f : -1f;
                var tip = centre + new Vector2(direction * 4f, 0f);
                foreach (var side in new[] { -1f, 1f })
                {
                    var end = centre + new Vector2(-direction * 4f, side * 9f);
                    var normal = new Vector2(-(end - tip).y, (end - tip).x).normalized * 1.3f;
                    SmoothPolygon(mesh, new[] { tip - normal, end - normal, end + normal, tip + normal }, color);
                }
                return;
            }
            Vector2[] points;
            switch (Drawing)
            {
                case Shape.Tab:
                    points = new[] { new Vector2(0, 0), new Vector2(w, 0), new Vector2(w - TabSlant, h), new Vector2(0, h) };
                    break;
                case Shape.Key:
                    points = new[] { new Vector2(12, 0), new Vector2(w, 0), new Vector2(w - 12, h), new Vector2(0, h) };
                    break;
                case Shape.Launch:
                    points = new[] { new Vector2(0, 0), new Vector2(w - 46, 0), new Vector2(w, h / 2), new Vector2(w - 46, h), new Vector2(0, h) };
                    break;
                case Shape.Frame:
                    points = new[] { new Vector2(0, 0), new Vector2(w, 0), new Vector2(w, h - 40), new Vector2(w - 40, h), new Vector2(0, h) };
                    break;
                default:
                    const float corner = 8f;
                    points = new[] { new Vector2(corner, 0), new Vector2(w - corner, 0), new Vector2(w, corner),
                        new Vector2(w, h - corner), new Vector2(w - corner, h), new Vector2(corner, h),
                        new Vector2(0, h - corner), new Vector2(0, corner) };
                    break;
            }
            var frame = Drawing == Shape.Frame;
            if (!frame) SmoothPolygon(mesh, points, color);
            if (Drawing == Shape.Tab || Drawing == Shape.Launch) return;
            var inset = new Vector2[points.Length];
            var centrePoint = new Vector2(w / 2f, h / 2f);
            for (var i = 0; i < points.Length; i++)
                inset[i] = centrePoint + Vector2.Scale(points[i] - centrePoint, new Vector2((w - 4f) / w, (h - 4f) / h));
            if (frame)
            {
                var border = new Color32(47, 230, 196, 85);
                Feather(mesh, points, border);
                for (var i = 0; i < points.Length; i++)
                {
                    var next = (i + 1) % points.Length;
                    Polygon(mesh, new[] { points[i], points[next], inset[next], inset[i] }, border);
                }
                Polygon(mesh, inset, new Color32(10, 15, 32, 184));
                Polygon(mesh, new[] { new Vector2(0, 0), new Vector2(w, 0), new Vector2(w, 2), new Vector2(0, 2) }, Tokens.Colors.Accent);
                return;
            }
            var fill = Drawing == Shape.Card ? Tokens.Colors.Surface
                : Color.Lerp(new Color32(10, 15, 32, 255), color, 0.12f);
            SmoothPolygon(mesh, inset, fill);
        }

        private void SmoothPolygon(VertexHelper mesh, Vector2[] points, Color tint)
        {
            Polygon(mesh, points, tint);
            Feather(mesh, points, tint);
        }

        /// <summary>Fades out across one canvas pixel around the clockwise outline, including at its corners.</summary>
        private void Feather(VertexHelper mesh, Vector2[] points, Color tint)
        {
            var width = canvas != null ? 1f / canvas.scaleFactor : 1f;
            var transparent = CardPalette.WithAlpha(tint, 0f);
            var start = mesh.currentVertCount;
            for (var i = 0; i < points.Length; i++)
            {
                var point = points[i];
                var before = OutwardNormal(point - points[(i + points.Length - 1) % points.Length]);
                var after = OutwardNormal(points[(i + 1) % points.Length] - point);
                // Join the two offset edges at the corner while keeping the same perpendicular width on both.
                var offset = (before + after) * (width / (1f + Vector2.Dot(before, after)));
                mesh.AddVert(Position(point), tint, Vector2.zero);
                mesh.AddVert(Position(point + offset), transparent, Vector2.zero);
            }
            for (var i = 0; i < points.Length; i++)
            {
                var inner = start + 2 * i;
                var nextInner = start + 2 * ((i + 1) % points.Length);
                mesh.AddTriangle(inner, inner + 1, nextInner + 1);
                mesh.AddTriangle(inner, nextInner + 1, nextInner);
            }
        }

        private static Vector2 OutwardNormal(Vector2 edge) => new Vector2(edge.y, -edge.x).normalized;

        private Vector3 Position(Vector2 point) => new Vector3(rectTransform.rect.xMin + point.x, rectTransform.rect.yMax - point.y);

        private void Polygon(VertexHelper mesh, Vector2[] points, Color tint)
        {
            var start = mesh.currentVertCount;
            foreach (var point in points) mesh.AddVert(Position(point), tint, Vector2.zero);
            for (var i = 1; i < points.Length - 1; i++) mesh.AddTriangle(start, start + i, start + i + 1);
        }

        private void Disc(VertexHelper mesh, Vector2 centre, float radius, Color tint)
        {
            const int segments = 48;
            var start = mesh.currentVertCount;
            mesh.AddVert(Position(centre), tint, Vector2.zero);
            for (var i = 0; i <= segments; i++)
            {
                var angle = i * Mathf.PI * 2f / segments;
                mesh.AddVert(Position(centre + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius), tint, Vector2.zero);
                if (i > 0) mesh.AddTriangle(start, start + i, start + i + 1);
            }
        }
    }
}
