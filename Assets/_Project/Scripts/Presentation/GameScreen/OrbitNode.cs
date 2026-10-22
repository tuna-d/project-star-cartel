using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StarCartel.Presentation
{
    /// <summary>The full and compact sizes supported by an Orbit Rail node.</summary>
    public enum OrbitNodeSize
    {
        Full,
        Small,
    }

    /// <summary>The sprites and fonts the node is drawn with. A missing sprite draws plain shapes, so the node works before any art exists.</summary>
    public sealed class OrbitNodeStyle
    {
        public Sprite Ring;
        public Sprite Dot;

        /// <summary>The ring (transparent in the middle) that stands for a Planet the Star System still needs.</summary>
        public Sprite EmptyDot;

        public Sprite Star;
        public Sprite AddOn;
        public Sprite Rounded;
        public TMP_FontAsset Heading;
        public TMP_FontAsset Bold;
        public TMP_FontAsset Body;
    }

    /// <summary>What one node shows: a Planet Group, or the Unassigned Rogue Planets. Make it with <see cref="ForGroup"/> or <see cref="ForUnassigned"/>.</summary>
    public readonly struct OrbitNodeData
    {
        /// <summary>The most dots the orbit of the Unassigned Rogue Planets carries; more Planets are only counted.</summary>
        public const int MaxUnassignedDots = 8;

        /// <summary>The Star System's name (or "Unassigned"), drawn below the orbit in <see cref="Colour"/>.</summary>
        public readonly string Name;

        /// <summary>The Star System's colour: it tints the orbit, the Planets, the name and the border of the Tax pill (neutral for the Unassigned Rogue Planets).</summary>
        public readonly Color Colour;

        /// <summary>How many dots the orbit carries: the Planets the Star System needs.</summary>
        public readonly int Size;

        /// <summary>How many Planets are held: that many dots are filled, the rest are empty rings.</summary>
        public readonly int Planets;

        /// <summary>A Complete System: its orbit glows in the accent colour and carries the star.</summary>
        public readonly bool Complete;

        /// <summary>The node has add-ons (a Space Station or an Orbital Colony): it keeps its mark.</summary>
        public readonly bool HasAddOns;

        /// <summary>The text of the Tax pill (the Cut Gem and the amount, never "Kr"), or null for the Unassigned Rogue Planets, which have none.</summary>
        public readonly string Tax;

        /// <summary>A line under the name instead of the pill (the count of Unassigned Rogue Planets), or null for a Planet Group.</summary>
        public readonly string Detail;

        /// <summary>The text in the middle of the orbit: "held/needed", or the plain count when unassigned.</summary>
        public readonly string Held;

        private OrbitNodeData(string name, Color colour, int size, int planets, bool complete, bool hasAddOns, string tax, string detail, string held)
        {
            Name = name;
            Colour = colour;
            Size = size;
            Planets = planets;
            Complete = complete;
            HasAddOns = hasAddOns;
            Tax = tax;
            Detail = detail;
            Held = held;
        }

        /// <summary>A Planet Group of a Star System that needs <paramref name="size"/> Planets, <paramref name="planets"/> of them held, with its Tax pill.</summary>
        public static OrbitNodeData ForGroup(string name, Color colour, int size, int planets, bool complete, bool hasAddOns, string tax) =>
            new OrbitNodeData(name, colour, size, planets, complete, hasAddOns, tax, null, $"{planets}/{size}");

        /// <summary>The Unassigned Rogue Planets: <paramref name="planets"/> of them, in a neutral <paramref name="colour"/>, with their count under the name instead of a Tax pill.</summary>
        public static OrbitNodeData ForUnassigned(Color colour, int planets) =>
            new OrbitNodeData("Unassigned", colour, Mathf.Min(planets, MaxUnassignedDots), planets, false, false, null,
                planets == 1 ? "1 Rogue Planet" : $"{planets} Rogue Planets", planets.ToString());
    }

    /// <summary>Every measurement of one size of the node, in canvas units, so <see cref="OrbitNode"/> has no per-size branches.</summary>
    internal struct OrbitNodeMetrics
    {
        public static readonly OrbitNodeMetrics Full = new OrbitNodeMetrics
        {
            Size = new Vector2(176f, 142f), OrbitWidth = 160f, OrbitHeight = 66f, Dot = 16f, GlowDistance = 4f, DotGlowDistance = 3f, RingInset = 3f,
            HeldFont = Tokens.Type.Label, HeldHeight = 28f, Mark = 26f,
            NameGap = 4f, NameFont = Tokens.Type.Caption + 2f, NameHeight = 26f,
            LineGap = 4f, PillWidth = 108f, PillHeight = 30f, PillBorder = 2f, PillRadius = Tokens.Radius.Control, PillFont = Tokens.Type.Caption + 2f,
            DetailFont = Tokens.Type.Caption, DetailHeight = 30f,
        };

        public static readonly OrbitNodeMetrics Small = new OrbitNodeMetrics
        {
            Size = new Vector2(86f, 74f), OrbitWidth = 76f, OrbitHeight = 30f, Dot = 8f, GlowDistance = 2f, DotGlowDistance = 1.5f, RingInset = 1.5f,
            HeldFont = 11f, HeldHeight = 14f, Mark = 14f,
            NameGap = 2f, NameFont = 11f, NameHeight = 14f,
            LineGap = 2f, PillWidth = 64f, PillHeight = 18f, PillBorder = 1.5f, PillRadius = 12f, PillFont = 11f,
            DetailFont = 10f, DetailHeight = 14f,
        };

        public static OrbitNodeMetrics Of(OrbitNodeSize size) => size == OrbitNodeSize.Full ? Full : Small;

        public Vector2 Size;
        public float OrbitWidth, OrbitHeight, Dot, GlowDistance, DotGlowDistance, RingInset;
        public float HeldFont, HeldHeight, Mark;
        public float NameGap, NameFont, NameHeight;
        public float LineGap, PillWidth, PillHeight, PillBorder, PillRadius, PillFont;
        public float DetailFont, DetailHeight;

        public float NameTop => OrbitHeight + NameGap;

        /// <summary>Where the pill (or the detail line) starts: under the name.</summary>
        public float LineTop => NameTop + NameHeight + LineGap;
    }

    /// <summary>
    /// The Orbit Rail node: a tilted elliptical orbit tinted in the Star System's colour with a filled dot per Planet held
    /// and an empty ring per Planet missing, all on the ellipse; the Star System's name below in its colour; and a Tax pill
    /// bordered in that colour. One element in two sizes (<see cref="OrbitNodeSize"/>): the viewer rail uses the full one.
    /// Size it with <see cref="SizeOf"/>, then draw it with <see cref="Build"/>.
    /// <para>
    /// Children of the returned root, by name: "Orbit area" (holding "Orbit", the optional "Glow", and the dots "Planet" /
    /// "Empty"), "Held", "Star" (complete only), "Add-ons" (add-ons only), "System" (the name), and either "Tax" (the pill,
    /// with its text "Amount") or "Detail". The root is a click-catching-capable <see cref="Image"/>, cleared to nothing.
    /// </para>
    /// </summary>
    public static class OrbitNode
    {
        private const float Tilt = 8f;

        /// <summary>How far round the ellipse the dots sit, as a share of its radii, so they lie on the line and do not cross it.</summary>
        private const float DotRadiusShare = 0.9f;

        /// <summary>The name of the ring that stands for a missing Planet, and of the shape that does when there is no ring sprite.</summary>
        public const string EmptyDotName = "Empty";

        /// <summary>The size of a node, in canvas units.</summary>
        public static Vector2 SizeOf(OrbitNodeSize size) => OrbitNodeMetrics.Of(size).Size;

        /// <summary>
        /// Where the centre of dot <paramref name="index"/> of a node of <paramref name="dots"/> dots lies, from the node's
        /// top left with y downwards, in the node's own units (before its scale).
        /// </summary>
        public static Vector2 DotCentre(OrbitNodeSize size, int dots, int index)
        {
            var m = OrbitNodeMetrics.Of(size);
            var local = DotOffset(m, dots, index);
            var tilt = Tilt * Mathf.Deg2Rad;
            var turned = new Vector2(local.x * Mathf.Cos(tilt) - local.y * Mathf.Sin(tilt), local.x * Mathf.Sin(tilt) + local.y * Mathf.Cos(tilt));
            return new Vector2(m.Size.x / 2f + turned.x, m.OrbitHeight / 2f - turned.y);
        }

        /// <summary>Where dot <paramref name="index"/> of <paramref name="dots"/> lies from the ellipse's centre, y upwards, before the tilt; the first dot is at the left.</summary>
        private static Vector2 DotOffset(OrbitNodeMetrics m, int dots, int index)
        {
            var a = m.OrbitWidth / 2f * DotRadiusShare;
            var b = m.OrbitHeight / 2f * DotRadiusShare;
            var angle = (180f - index * 360f / Mathf.Max(1, dots)) * Mathf.Deg2Rad;
            return new Vector2(a * Mathf.Cos(angle), b * Mathf.Sin(angle));
        }

        /// <summary>The first ring that stands for a missing Planet in a node built by <see cref="Build"/>, or null when it holds every Planet.</summary>
        public static RectTransform FirstMissingRing(RectTransform node)
        {
            var area = node.Find("Orbit area");
            if (area == null) return null;
            foreach (Transform child in area)
                if (child.name == EmptyDotName) return (RectTransform)child;
            return null;
        }

        /// <summary>The Tax pill's text of a node built by <see cref="Build"/>, or null when it has none.</summary>
        public static TMP_Text TaxLabel(RectTransform node)
        {
            var pill = node.Find("Tax");
            return pill == null ? null : pill.GetComponentInChildren<TMP_Text>();
        }

        /// <summary>Draws a node under <paramref name="parent"/> with its top left at (<paramref name="x"/>, <paramref name="y"/>); it is <see cref="SizeOf"/> big.</summary>
        public static RectTransform Build(Transform parent, OrbitNodeStyle style, OrbitNodeData data, OrbitNodeSize size, float x, float y, bool showName = true)
        {
            var m = OrbitNodeMetrics.Of(size);
            var root = Ui.Panel("Node", parent, Color.clear, style.Rounded);
            Ui.Place(root.rectTransform, x, y, m.Size.x, m.Size.y);

            var orbit = BuildOrbit(root.transform, style, data, m);
            BuildDots(orbit, style, data, m);
            BuildLabels(root.transform, style, data, m, showName);
            if (data.Tax != null) BuildPill(root.transform, style, data, m);
            else if (data.Detail != null) BuildDetail(root.transform, style, data, m);
            return root.rectTransform;
        }

        /// <summary>The tilted area the ring, glow and dots turn together in, so the dots stay on the ellipse.</summary>
        private static RectTransform BuildOrbit(Transform root, OrbitNodeStyle style, OrbitNodeData data, OrbitNodeMetrics m)
        {
            var area = Ui.Rect("Orbit area", root);
            Ui.Place(area, (m.Size.x - m.OrbitWidth) / 2f, 0f, m.OrbitWidth, m.OrbitHeight);
            area.pivot = new Vector2(0.5f, 0.5f);
            area.anchoredPosition += new Vector2(m.OrbitWidth / 2f, -m.OrbitHeight / 2f);
            area.localRotation = Quaternion.Euler(0f, 0f, Tilt);

            if (data.Complete)
            {
                var glow = Art("Glow", area, style.Ring, CardPalette.WithAlpha(Tokens.Colors.Accent, 0.4f));
                Ui.Stretch(glow.rectTransform, -3f, -3f, -3f, -3f);
            }
            var ring = Art("Orbit", area, style.Ring, data.Complete ? Tokens.Colors.Accent : CardPalette.WithAlpha(data.Colour, 0.8f));
            Ui.Stretch(ring.rectTransform);
            if (data.Complete) Soften(ring.gameObject, Tokens.Colors.Accent, m.GlowDistance);
            return area;
        }

        /// <summary>The dots on the ellipse, starting at the left so the first Planet reads first: filled for a Planet held, a ring for one missing.</summary>
        private static void BuildDots(RectTransform area, OrbitNodeStyle style, OrbitNodeData data, OrbitNodeMetrics m)
        {
            for (var d = 0; d < data.Size; d++)
            {
                var at = DotOffset(m, data.Size, d);
                Image dot;
                if (d < data.Planets)
                {
                    dot = Art("Planet", area, style.Dot ?? style.Rounded, data.Colour);
                    Soften(dot.gameObject, data.Colour, m.DotGlowDistance);
                }
                else if (style.EmptyDot != null) dot = Art(EmptyDotName, area, style.EmptyDot, CardPalette.WithAlpha(data.Colour, 0.85f));
                else
                {
                    // Without a ring sprite a missing Planet is a filled shape with a hole punched in the colour of the sky.
                    dot = Art(EmptyDotName, area, style.Dot ?? style.Rounded, CardPalette.WithAlpha(data.Colour, 0.85f));
                    var hole = Art("Hole", dot.transform, style.Dot ?? style.Rounded, Tokens.Colors.Background);
                    Ui.Stretch(hole.rectTransform, m.RingInset, m.RingInset, m.RingInset, m.RingInset);
                }
                if (dot.sprite == style.Rounded && dot.sprite != null) dot.type = Image.Type.Sliced;
                Ui.Place(dot.rectTransform, m.OrbitWidth / 2f + at.x - m.Dot / 2f, m.OrbitHeight / 2f - at.y - m.Dot / 2f, m.Dot, m.Dot);
            }
        }

        /// <summary>The count in the orbit's middle, the star and add-on marks at its right end, and the Star System's name under it.</summary>
        private static void BuildLabels(Transform root, OrbitNodeStyle style, OrbitNodeData data, OrbitNodeMetrics m, bool showName)
        {
            var held = Ui.Text("Held", root, style.Heading, m.HeldFont, data.Complete ? Tokens.Colors.Accent : Tokens.Colors.Text,
                TextAlignmentOptions.Center, data.Held);
            Ui.Place(held.rectTransform, (m.Size.x - m.OrbitWidth) / 2f + m.OrbitWidth * 0.25f, (m.OrbitHeight - m.HeldHeight) / 2f, m.OrbitWidth * 0.5f, m.HeldHeight);

            var markX = (m.Size.x + m.OrbitWidth) / 2f - m.Mark * 0.7f;
            if (data.Complete)
            {
                var star = Art("Star", root, style.Star ?? style.Rounded, Tokens.Colors.Accent);
                Ui.Place(star.rectTransform, markX, -m.Mark * 0.1f, m.Mark, m.Mark);
            }
            if (data.HasAddOns)
            {
                var addOn = Art("Add-ons", root, style.AddOn ?? style.Rounded, CardPalette.Action);
                Ui.Place(addOn.rectTransform, markX, m.OrbitHeight - m.Mark * 0.75f, m.Mark, m.Mark);
            }

            if (!showName) return;
            var name = Ui.Text("System", root, style.Bold, m.NameFont, data.Colour, TextAlignmentOptions.Center, data.Name);
            name.fontStyle = FontStyles.UpperCase;
            Ui.Place(name.rectTransform, 0f, m.NameTop, m.Size.x, m.NameHeight);
        }

        /// <summary>The Tax pill: a pill in the Star System's colour with a dark fill inside, so only its border shows.</summary>
        private static void BuildPill(Transform root, OrbitNodeStyle style, OrbitNodeData data, OrbitNodeMetrics m)
        {
            var pill = Ui.Panel("Tax", root, data.Colour, style.Rounded);
            pill.pixelsPerUnitMultiplier = m.PillRadius;
            Ui.Place(pill.rectTransform, (m.Size.x - m.PillWidth) / 2f, m.LineTop, m.PillWidth, m.PillHeight);
            var fill = Ui.Panel("Fill", pill.transform, CardPalette.WithAlpha(Tokens.Colors.Background, 0.92f), style.Rounded);
            fill.pixelsPerUnitMultiplier = m.PillRadius;
            Ui.Stretch(fill.rectTransform, m.PillBorder, m.PillBorder, m.PillBorder, m.PillBorder);
            var amount = Ui.Text("Amount", pill.transform, style.Bold, m.PillFont, data.Complete ? Tokens.Colors.Accent : Tokens.Colors.Text,
                TextAlignmentOptions.Center, data.Tax);
            Ui.Stretch(amount.rectTransform);
        }

        /// <summary>The line under the name that stands in for the pill.</summary>
        private static void BuildDetail(Transform root, OrbitNodeStyle style, OrbitNodeData data, OrbitNodeMetrics m)
        {
            var detail = Ui.Text("Detail", root, style.Body, m.DetailFont, Tokens.Colors.TextMuted, TextAlignmentOptions.Center, data.Detail);
            Ui.Place(detail.rectTransform, 0f, m.LineTop, m.Size.x, m.DetailHeight);
        }

        private static Image Art(string name, Transform parent, Sprite sprite, Color colour)
        {
            var image = Ui.Panel(name, parent, colour);
            image.sprite = sprite;
            image.type = Image.Type.Simple;
            if (sprite == null) image.enabled = false;
            return image;
        }

        /// <summary>A soft glow of <paramref name="colour"/> around a shape.</summary>
        private static void Soften(GameObject target, Color colour, float distance)
        {
            var outline = target.AddComponent<Outline>();
            outline.effectColor = CardPalette.WithAlpha(colour, 0.35f);
            outline.effectDistance = new Vector2(distance, -distance);
            outline.useGraphicAlpha = false;
        }
    }
}
