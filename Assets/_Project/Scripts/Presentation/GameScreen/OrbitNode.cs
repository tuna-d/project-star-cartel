using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StarCartel.Presentation
{
    /// <summary>The two sizes of the Orbit Rail node: full on the viewer's rail, small under a Player Orb.</summary>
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
        public Sprite Star;
        public Sprite AddOn;
        public Sprite Rounded;
        public TMP_FontAsset Heading;
        public TMP_FontAsset Bold;
        public TMP_FontAsset Body;
    }

    /// <summary>What one node shows: a Planet Group, or the Unassigned Rogue Planets.</summary>
    public readonly struct OrbitNodeData
    {
        /// <summary>The Star System's name (or "Unassigned"), drawn below the orbit in <see cref="Colour"/>.</summary>
        public readonly string Name;

        /// <summary>The Star System's colour: it tints the orbit, the Planets, the name and the border of the Tax pill (neutral for the Unassigned Rogue Planets).</summary>
        public readonly Color Colour;

        /// <summary>How many Planets the Star System needs: the number of dots on the orbit.</summary>
        public readonly int Size;

        /// <summary>How many Planets are held: that many dots are filled, the rest are empty rings.</summary>
        public readonly int Planets;

        /// <summary>A Complete System: its orbit glows in the accent colour and carries the star.</summary>
        public readonly bool Complete;

        /// <summary>The node has add-ons (a Space Station or an Orbital Colony): it keeps its mark.</summary>
        public readonly bool HasAddOns;

        /// <summary>The text of the Tax pill (the Cut Gem and the amount, never "Kr"), or null for no pill.</summary>
        public readonly string Tax;

        /// <summary>A line under the name instead of the pill (the count of Unassigned Rogue Planets), or null.</summary>
        public readonly string Detail;

        /// <summary>The text in the middle of the orbit: "held/needed", or the plain count when unassigned.</summary>
        public readonly string Held;

        public OrbitNodeData(string name, Color colour, int size, int planets, bool complete, bool hasAddOns, string tax,
            string detail = null, string held = null)
        {
            Name = name;
            Colour = colour;
            Size = size;
            Planets = planets;
            Complete = complete;
            HasAddOns = hasAddOns;
            Tax = tax;
            Detail = detail;
            Held = held ?? $"{planets}/{size}";
        }
    }

    /// <summary>
    /// The Orbit Rail node: a tilted elliptical orbit tinted in the Star System's colour with a filled dot per Planet held
    /// and an empty ring per Planet missing, all on the ellipse; the Star System's name below in its colour; and a Tax pill
    /// bordered in that colour. One element in two sizes (<see cref="OrbitNodeSize"/>): the viewer's rail uses the full one,
    /// the Player Orbs the small one. Build it with <see cref="Build"/>, size it with <see cref="SizeOf"/>.
    /// <para>
    /// Children of the returned root, by name: "Orbit area" (holding "Orbit", the optional "Glow", and the dots "Planet" /
    /// "Empty"), "Held", "Star" (complete only), "Add-ons" (add-ons only), "System" (the name), and either "Tax" (the pill,
    /// with its text "Amount") or "Detail". The root is a click-catching-capable <see cref="Image"/>, cleared to nothing.
    /// </para>
    /// </summary>
    public static class OrbitNode
    {
        private const float Tilt = 8f;

        /// <summary>The size of a node, in canvas units.</summary>
        public static Vector2 SizeOf(OrbitNodeSize size) => size == OrbitNodeSize.Full ? new Vector2(176f, 142f) : new Vector2(86f, 74f);

        /// <summary>The Tax pill's text of a node built by <see cref="Build"/>, or null when it has none.</summary>
        public static TMP_Text TaxLabel(RectTransform node)
        {
            var pill = node.Find("Tax");
            return pill == null ? null : pill.GetComponentInChildren<TMP_Text>();
        }

        /// <summary>Draws a node under <paramref name="parent"/> with its top left at (<paramref name="x"/>, <paramref name="y"/>).</summary>
        public static RectTransform Build(Transform parent, OrbitNodeStyle style, OrbitNodeData data, OrbitNodeSize size, float x, float y)
        {
            var full = size == OrbitNodeSize.Full;
            var total = SizeOf(size);
            var root = Ui.Panel("Node", parent, Color.clear, style.Rounded);
            Ui.Place(root.rectTransform, x, y, total.x, total.y);

            var orbitWidth = full ? 160f : 76f;
            var orbitHeight = full ? 66f : 30f;
            var dot = full ? 16f : 8f;
            var orbitColour = data.Complete ? Tokens.Colors.Accent : CardPalette.WithAlpha(data.Colour, 0.8f);

            // The tilted orbit: ring, glow and dots turn together, so the dots stay on the ellipse.
            var area = Ui.Rect("Orbit area", root.transform);
            Ui.Place(area, (total.x - orbitWidth) / 2f, 0f, orbitWidth, orbitHeight);
            area.pivot = new Vector2(0.5f, 0.5f);
            area.anchoredPosition += new Vector2(orbitWidth / 2f, -orbitHeight / 2f);
            area.localRotation = Quaternion.Euler(0f, 0f, Tilt);

            if (data.Complete)
            {
                var glow = Art("Glow", area, style.Ring, CardPalette.WithAlpha(Tokens.Colors.Accent, 0.4f));
                Ui.Stretch(glow.rectTransform, -3f, -3f, -3f, -3f);
            }
            var ring = Art("Orbit", area, style.Ring, orbitColour);
            Ui.Stretch(ring.rectTransform);
            if (data.Complete) Soften(ring.gameObject, Tokens.Colors.Accent, full ? 4f : 2f);

            // Dots on the ellipse, starting at the left so the first Planet reads first.
            var a = orbitWidth / 2f * 0.9f;
            var b = orbitHeight / 2f * 0.9f;
            for (var d = 0; d < data.Size; d++)
            {
                var angle = (180f - d * 360f / data.Size) * Mathf.Deg2Rad;
                var filled = d < data.Planets;
                var planet = Art(filled ? "Planet" : "Empty", area, style.Dot ?? style.Rounded, filled ? data.Colour : CardPalette.WithAlpha(data.Colour, 0.85f));
                if (style.Dot == null) planet.type = Image.Type.Sliced;
                Ui.Place(planet.rectTransform, orbitWidth / 2f + a * Mathf.Cos(angle) - dot / 2f, orbitHeight / 2f - b * Mathf.Sin(angle) - dot / 2f, dot, dot);
                if (filled) Soften(planet.gameObject, data.Colour, full ? 3f : 1.5f);
                else
                {
                    var hole = Art("Hole", planet.transform, style.Dot ?? style.Rounded, Tokens.Colors.Background);
                    Ui.Stretch(hole.rectTransform, full ? 3f : 1.5f, full ? 3f : 1.5f, full ? 3f : 1.5f, full ? 3f : 1.5f);
                }
            }

            var held = Ui.Text("Held", root.transform, style.Heading, full ? Tokens.Type.Label : 11f, data.Complete ? Tokens.Colors.Accent : Tokens.Colors.Text,
                TextAlignmentOptions.Center, data.Held);
            Ui.Place(held.rectTransform, (total.x - orbitWidth) / 2f + orbitWidth * 0.25f, (orbitHeight - (full ? 28f : 14f)) / 2f, orbitWidth * 0.5f, full ? 28f : 14f);

            var mark = full ? 26f : 14f;
            if (data.Complete)
            {
                var star = Art("Star", root.transform, style.Star ?? style.Rounded, Tokens.Colors.Accent);
                Ui.Place(star.rectTransform, (total.x + orbitWidth) / 2f - mark * 0.7f, -mark * 0.1f, mark, mark);
            }
            if (data.HasAddOns)
            {
                var addOn = Art("Add-ons", root.transform, style.AddOn ?? style.Rounded, CardPalette.Action);
                Ui.Place(addOn.rectTransform, (total.x + orbitWidth) / 2f - mark * 0.7f, orbitHeight - mark * 0.75f, mark, mark);
            }

            var nameTop = orbitHeight + (full ? 4f : 2f);
            var nameHeight = full ? 26f : 14f;
            var name = Ui.Text("System", root.transform, style.Bold, full ? Tokens.Type.Caption + 2f : 11f, data.Colour, TextAlignmentOptions.Center, data.Name);
            name.fontStyle = FontStyles.UpperCase;
            Ui.Place(name.rectTransform, 0f, nameTop, total.x, nameHeight);

            var lineTop = nameTop + nameHeight + (full ? 4f : 2f);
            if (data.Tax != null)
            {
                var pillWidth = full ? 108f : 64f;
                var pillHeight = full ? 30f : 18f;
                var border = full ? 2f : 1.5f;
                var pill = Ui.Panel("Tax", root.transform, data.Colour, style.Rounded);
                pill.pixelsPerUnitMultiplier = full ? Tokens.Radius.Control : 12f;
                Ui.Place(pill.rectTransform, (total.x - pillWidth) / 2f, lineTop, pillWidth, pillHeight);
                var fill = Ui.Panel("Fill", pill.transform, CardPalette.WithAlpha(Tokens.Colors.Background, 0.92f), style.Rounded);
                fill.pixelsPerUnitMultiplier = full ? Tokens.Radius.Control : 12f;
                Ui.Stretch(fill.rectTransform, border, border, border, border);
                var amount = Ui.Text("Amount", pill.transform, style.Bold, full ? Tokens.Type.Caption + 2f : 11f,
                    data.Complete ? Tokens.Colors.Accent : Tokens.Colors.Text, TextAlignmentOptions.Center, data.Tax);
                Ui.Stretch(amount.rectTransform);
            }
            else if (data.Detail != null)
            {
                var detail = Ui.Text("Detail", root.transform, style.Body, full ? Tokens.Type.Caption : 10f, Tokens.Colors.TextMuted,
                    TextAlignmentOptions.Center, data.Detail);
                Ui.Place(detail.rectTransform, 0f, lineTop, total.x, full ? 30f : 14f);
            }
            return root.rectTransform;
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
