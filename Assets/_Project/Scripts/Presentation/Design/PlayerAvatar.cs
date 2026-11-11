using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StarCartel.Presentation
{
    /// <summary>
    /// A player drawn as the Dial (docs/art/v0781-polish, <c>index26.html</c>, D): three segments of an outer ring with a gap
    /// at the top and at every 120 degrees, a ring of fine ticks inside at about half opacity, a core disc of the well colour
    /// tinted with the player's colour, and the player's initial on the core in the heading font. Everything is a mesh drawn
    /// from proportions of the avatar's radius, so it is sharp at any size; the size is the rect's smaller side.
    /// <para>
    /// The interface is small: <see cref="Create"/> with a colour, an initial and a size; <see cref="Colour"/> and
    /// <see cref="Initial"/> to change them; <see cref="SetSegment"/> to draw one of the three outer segments full or dim
    /// (segment 0 starts just right of the top gap and the segments follow clockwise: 0 upper right, 1 bottom, 2 upper left).
    /// A screen that needs another size sets the rect, the initial follows.
    /// </para>
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class PlayerAvatar : MaskableGraphic
    {
        public const int SegmentCount = 3;

        /// <summary>The strength of a dim segment, as a share of a full one.</summary>
        public const float DimStrength = 0.25f;

        // Shares of the radius, from the mockup (a 100 unit square, radius 50).
        private const float SegmentOuter = 0.97f;
        private const float SegmentInner = 0.89f;
        private const float SegmentSweep = 105.2f;
        private const float TickOuter = 0.81f;
        private const float TickInner = 0.75f;
        private const float TickWidth = 2.2f;
        private const int TickCount = 36;
        private const float TickStrength = 0.55f;
        private const float CoreRadius = 0.67f;
        private const float CoreTint = 0.2f;
        private const float InitialSize = 0.8f;
        private const float ArcStep = 5f;

        private readonly bool[] _dim = new bool[SegmentCount];
        private TMP_Text _initial;

        /// <summary>
        /// A square avatar of <paramref name="size"/> under <paramref name="parent"/> (place it afterwards with <see cref="Ui.Place"/>
        /// or anchors as any rect), in <paramref name="colour"/> with <paramref name="initial"/> on its core and all three segments full.
        /// It takes no clicks unless <c>raycastTarget</c> is set.
        /// </summary>
        public static PlayerAvatar Create(string name, Transform parent, TMP_FontAsset headingFont, Color colour, string initial, float size)
        {
            var rect = Ui.Rect(name, parent, typeof(PlayerAvatar));
            rect.sizeDelta = new Vector2(size, size);
            var avatar = rect.GetComponent<PlayerAvatar>();
            avatar.raycastTarget = false;
            avatar._initial = Ui.Text("Initial", rect, headingFont, 1f, colour, TextAlignmentOptions.Center, initial, scaled: false);
            Ui.Stretch(avatar._initial.rectTransform);
            avatar._initial.textWrappingMode = TextWrappingModes.NoWrap;
            avatar._initial.overflowMode = TextOverflowModes.Overflow;
            avatar._initial.fontStyle = FontStyles.Bold; // the heading font at its heaviest: the heading asset is ExtraBold, bold takes it a step further
            avatar.Colour = colour;
            avatar.FitInitial();
            return avatar;
        }

        /// <summary>The first letter of <paramref name="name"/>, trimmed, in capitals; "?" for a blank name.</summary>
        public static string InitialOf(string name) =>
            string.IsNullOrWhiteSpace(name) ? "?" : name.Trim().Substring(0, 1).ToUpperInvariant();

        /// <summary>The player's colour: the segments, the ticks, the core's tint and the initial.</summary>
        public Color Colour
        {
            get => color;
            set
            {
                color = value;
                if (_initial != null) _initial.color = value;
            }
        }

        public string Initial
        {
            get => _initial != null ? _initial.text : "";
            set
            {
                if (_initial != null) _initial.text = value;
            }
        }

        public bool IsSegmentFull(int segment) => !_dim[segment];

        /// <summary>Draws one of the three outer segments at full strength, or dim.</summary>
        public void SetSegment(int segment, bool full)
        {
            if (_dim[segment] == !full) return;
            _dim[segment] = !full;
            SetVerticesDirty();
        }

        protected override void OnRectTransformDimensionsChange()
        {
            base.OnRectTransformDimensionsChange();
            FitInitial();
        }

        private void FitInitial()
        {
            if (_initial == null) return;
            _initial.fontSize = Mathf.Min(rectTransform.rect.width, rectTransform.rect.height) / 2f * InitialSize;
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var rect = rectTransform.rect;
            var radius = Mathf.Min(rect.width, rect.height) / 2f;
            if (radius <= 0f) return;
            var centre = rect.center;
            var full = (Color32)color;

            for (var segment = 0; segment < SegmentCount; segment++)
            {
                var tint = full;
                if (_dim[segment]) tint.a = (byte)Mathf.RoundToInt(full.a * DimStrength);
                var start = 120f * segment + (120f - SegmentSweep) / 2f;
                Arc(mesh, centre, radius * SegmentInner, radius * SegmentOuter, start, start + SegmentSweep, tint);
            }

            var tickTint = full;
            tickTint.a = (byte)Mathf.RoundToInt(full.a * TickStrength);
            for (var tick = 0; tick < TickCount; tick++)
            {
                var middle = (tick + 0.5f) * 360f / TickCount;
                Arc(mesh, centre, radius * TickInner, radius * TickOuter, middle - TickWidth / 2f, middle + TickWidth / 2f, tickTint);
            }

            Disc(mesh, centre, radius * CoreRadius, Color.Lerp(Tokens.Colors.Well, color, CoreTint));
        }

        /// <summary>A point at a clockwise angle from the top.</summary>
        private static Vector2 At(Vector2 centre, float radius, float degrees)
        {
            var angle = degrees * Mathf.Deg2Rad;
            return centre + new Vector2(Mathf.Sin(angle), Mathf.Cos(angle)) * radius;
        }

        private static void Arc(VertexHelper mesh, Vector2 centre, float inner, float outer, float from, float to, Color32 tint)
        {
            var steps = Mathf.Max(1, Mathf.CeilToInt((to - from) / ArcStep));
            var start = mesh.currentVertCount;
            for (var i = 0; i <= steps; i++)
            {
                var degrees = Mathf.Lerp(from, to, (float)i / steps);
                mesh.AddVert(At(centre, outer, degrees), tint, Vector2.zero);
                mesh.AddVert(At(centre, inner, degrees), tint, Vector2.zero);
                if (i == 0) continue;
                var at = start + i * 2;
                mesh.AddTriangle(at - 2, at, at - 1);
                mesh.AddTriangle(at - 1, at, at + 1);
            }
        }

        private static void Disc(VertexHelper mesh, Vector2 centre, float radius, Color32 tint)
        {
            const int segments = 64;
            var start = mesh.currentVertCount;
            mesh.AddVert(centre, tint, Vector2.zero);
            for (var i = 0; i <= segments; i++)
            {
                mesh.AddVert(At(centre, radius, i * 360f / segments), tint, Vector2.zero);
                if (i > 0) mesh.AddTriangle(start, start + i + 1, start + i);
            }
        }
    }
}
