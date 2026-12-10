using System.Collections.Generic;
using StarCartel.GameCore;
using StarCartel.Interaction;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StarCartel.Presentation
{
    /// <summary>
    /// Draws one card procedurally from its Card Definition and <see cref="CardVisual"/>, laid out as its
    /// <see cref="CardFace"/> says: frame, an illustration across the top (only the Cash Value badge lies over it), a name plate
    /// in the card's Star System or category colour, then on the plain body the rule text or Tax tables, a Tax Levy's ribbon and
    /// the label. Without art the card's icon takes the illustration's place. The zoomed variant shows the full rule text. Holds
    /// no rules; built by Star Cartel → Cards → Build Card Prefabs.
    /// </summary>
    public sealed class CardView : MonoBehaviour
    {
        [SerializeField] private Image frame;
        [SerializeField] private Image rim;
        [SerializeField] private Image face;
        [SerializeField] private GameObject innerFrame;
        [SerializeField] private RectTransform plate;
        [SerializeField] private RectTransform ribbon;
        [SerializeField] private GameObject cashBadge;
        [SerializeField] private RectTransform cashBadgeRect;
        [SerializeField] private Image cashBadgeBorder;
        [SerializeField] private Image[] cashBadgeGlow;
        [SerializeField] private TMP_Text cashValue;
        [SerializeField] private TMP_Text displayName;
        [SerializeField] private TMP_Text displayNameSecond;
        [SerializeField] private RectTransform body;
        [SerializeField] private Image icon;
        [SerializeField] private TMP_Text ruleText;
        [SerializeField] private RectTransform taxTables;
        [SerializeField] private TMP_Text categoryLabel;
        [SerializeField] private Image crystalEmblem;
        [SerializeField] private TMP_Text crystalValue;

        [Header("Illustration")]
        [SerializeField] private CardIllustration artFirst;
        [SerializeField] private CardIllustration artSecond;
        [SerializeField] private RegionalTaxField taxField;
        [SerializeField] private GameObject taxEmblem;
        [SerializeField] private Image taxEmblemIcon;

        [Header("Crystal chip (money)")]
        [SerializeField] private ChipFrame chipFrame;
        [SerializeField] private Image chipSheen;
        [SerializeField] private GameObject chipContainer;
        [SerializeField] private Image chipGlow;
        [SerializeField] private Image chipRing;
        [SerializeField] private Image chipNotches;
        [SerializeField] private Image chipDisc;
        [SerializeField] private Image chipRim;

        /// <summary>
        /// The fixed layout at table size: the illustration, the name plate, then the plain body. Art uses the space left
        /// by Orion's four-row Tax table at the shared text sizes; every card keeps this height, including the zoomed variant.
        /// </summary>
        public const float ArtHeight = 95.68f;
        public const float PlateHeight = 30f;
        public const float BodyGap = 6f;

        /// <summary>The space under the body, in card pixels at table size: the label, and above it a Tax Levy's ribbon.</summary>
        public const float BodyBottom = 28f;
        public const float BodyBottomWithRibbon = 42f;

        /// <summary>The size of the icon that stands in for a missing illustration, and of a full-colour card's emblem.</summary>
        private const float IconSize = 72f;
        private const float LargeIconSize = 88f;

        /// <summary>How strong the glow behind a Crystal chip is.</summary>
        private const float ChipGlowAlpha = 0.35f;

        /// <summary>The opacity of the chip card's thin frame line.</summary>
        private const float ChipFrameAlpha = 0.53f;

        /// <summary>The Cash Value pill: its height, how far it lies from the card's top-left corner, and the room left of and right of its text (table-size pixels).</summary>
        public const float BadgeHeight = 26f;
        public const float BadgeInset = 8f;

        /// <summary>
        /// How much of a card's top has to show for its name plate and, under it, its Cash Value badge to read when
        /// <see cref="PlateOnTop"/> is set (card pixels at table size).
        /// </summary>
        // A split name can wrap to two lines at the larger card type size.
        public const float PlateOnTopReveal = 48f + BadgeInset + BadgeHeight;
        private const float BadgePadLeft = 9f;
        private const float BadgePadRight = 11f;
        /// <summary>The pill's border is 1.5 px, its soft outer glow is two faint rims around it.</summary>
        private static readonly float[] BadgeGlowAlpha = { 0.14f, 0.08f };

        [Header("Layout")]
        [SerializeField] private float scale = 1f;
        [SerializeField] private float taxTableFontSize = 15f;
        [SerializeField] private float dualTaxTableFontSize;

        [Header("Zoomed")]
        [SerializeField] private bool zoomed;

        private CardVisual _visual;
        private bool _plateOnTop;
        private TMP_FontAsset _originalNameFont;
        private TMP_FontAsset _floorNameFont;
        private float _iconHeight;

        public CardDefinition Definition { get; private set; }

        /// <summary>Where the shown card lies, for the zoomed card to show it the same way.</summary>
        public CardPlacement Placement { get; private set; }

        /// <summary>
        /// Shows <paramref name="definition"/> lying at <paramref name="placement"/>; without a <paramref name="visual"/>,
        /// or with one made for an older card layout, its default colours are shown.
        /// </summary>
        public void Show(CardDefinition definition, CardVisual visual, CardPlacement placement = default)
        {
            Definition = definition;
            _visual = visual;
            Placement = placement;
            var defaults = CardVisualDefaults.For(definition);
            var look = CardFace.For(definition, visual != null && visual.HasCurrentLayout ? visual.Colours : defaults.Colours, placement);

            var firstArt = visual != null ? visual.Illustration : null;
            var secondArt = visual != null ? visual.SecondIllustration : null;
            var art = CardFace.ResolveArt(look.Art, firstArt != null, secondArt != null);
            var hasArt = art != CardArtKind.None;
            // A full-colour card keeps its colour-filled face only without art: with art it is a dark card like the others.
            var filled = look.Layout == CardLayout.FullColourAction && !hasArt;
            var fullColourWithArt = look.Layout == CardLayout.FullColourAction && hasArt;

            frame.color = fullColourWithArt ? look.FaceColour : look.FrameColour;
            rim.color = frame.color;
            face.color = fullColourWithArt ? CardPalette.Surface : look.FaceColour;
            innerFrame.SetActive(look.InnerFrame && filled);

            ShowArt(art, firstArt, secondArt);
            var emblemOverArt = look.TaxEmblemOverArt;
            taxField.gameObject.SetActive(emblemOverArt);
            if (emblemOverArt) taxField.Show(look.Ribbon[0], look.Ribbon[1]);

            var isChip = look.CrystalChip;
            var showPlate = !isChip && !filled;
            ShowStrip(plate, showPlate ? look.PlateSegments : NoColours, showPlate && look.PlateEndsInRainbow);
            ShowStrip(ribbon, look.Ribbon);

            displayName.gameObject.SetActive(!isChip);
            body.gameObject.SetActive(!isChip);
            categoryLabel.gameObject.SetActive(!isChip);
            ShowMoney(definition, look);

            cashBadge.SetActive(!isChip && definition.CashValue > 0);
            ShowBadge(definition.CashValue);

            ShowName(CardVisualDefaults.OrDefault(visual != null ? visual.DisplayName : null, defaults.DisplayName), look, filled, isChip);
            ruleText.text = Crystals.ToTmp(zoomed
                ? CardVisualDefaults.OrDefault(visual != null ? visual.FullRuleText : null, defaults.FullRuleText)
                : CardVisualDefaults.OrDefault(visual != null ? visual.RuleText : null, defaults.RuleText));
            ruleText.color = fullColourWithArt ? CardPalette.Text : look.TextColour;
            // The small card's Tax tables say what its rule text would: where it goes and how many Planets complete it.
            ruleText.gameObject.SetActive(zoomed || look.TaxTables.Count == 0);
            categoryLabel.text = look.Label;
            categoryLabel.color = fullColourWithArt ? CardPalette.TextMuted : look.LabelColour;

            var sprite = visual != null ? visual.Icon : null;
            var onRibbon = look.Ribbon.Count > 0;
            taxEmblem.SetActive(emblemOverArt && sprite != null);
            ShowIcon(taxEmblemIcon, emblemOverArt ? sprite : null, CardPalette.Text);
            // An illustration takes the place of the card's icon; without one the icon fills the art area.
            ShowIcon(icon, hasArt || isChip || emblemOverArt ? null : sprite, fullColourWithArt ? look.FaceColour : look.IconColour);
            var iconSize = (look.LargeIcon ? LargeIconSize : IconSize) * scale;
            icon.rectTransform.sizeDelta = new Vector2(iconSize, iconSize);
            _iconHeight = iconSize;
            UpdateIconDetail();

            // Leave room for the ribbon at the bottom.
            body.offsetMin = new Vector2(body.offsetMin.x, (onRibbon ? BodyBottomWithRibbon : BodyBottom) * scale);

            ShowTaxTables(look.TaxTables);
            StackArtAndPlate();
        }

        /// <summary>
        /// Whether the name plate sits above the illustration instead of under it. The Planets of a Table fan downwards so only
        /// the top of each card shows, and the name has to be there; everywhere else the plate is under the art.
        /// </summary>
        public bool PlateOnTop
        {
            get => _plateOnTop;
            set
            {
                if (_plateOnTop == value) return;
                _plateOnTop = value;
                StackArtAndPlate();
            }
        }

        /// <summary>Give the title a taller strip and condensed type on the viewer's portrait Holo Floor.</summary>
        internal void SetFloorNameFont(TMP_FontAsset font)
        {
            if (_floorNameFont == font) return;
            _originalNameFont ??= displayName.font;
            _floorNameFont = font;
            displayName.font = displayNameSecond.font = font != null ? font : _originalNameFont;
            SizeNameOnPlate(displayNameSecond.gameObject.activeSelf);
            StackArtAndPlate();
        }

        private float _ruleBaseSize;

        /// <summary>
        /// The zoomed card's rule text follows the player's Text Size (the rest of the card face keeps its size): it grows with
        /// it, and shrinks back only as far as the body of the card needs to hold the whole text.
        /// </summary>
        private void ScaleZoomedRule()
        {
            if (_ruleBaseSize <= 0f) _ruleBaseSize = ruleText.fontSize;
            var size = Tokens.Type.Scaled(_ruleBaseSize);
            body.offsetMax = new Vector2(body.offsetMax.x, -(ArtHeight + PlateHeight + BodyGap) * scale);
            var room = body.rect.height;
            var width = body.rect.width;
            var ruleLayout = ruleText.GetComponent<LayoutElement>();
            ruleText.fontSize = size;
            while (true)
            {
                // The body holds the rule text and, on a Tax Levy, its Tax tables; shrink the text until they all fit.
                ruleLayout.minHeight = ruleLayout.preferredHeight = ruleText.GetPreferredValues(ruleText.text, width, Mathf.Infinity).y + 1f;
                LayoutRebuilder.ForceRebuildLayoutImmediate(body);
                if (size <= _ruleBaseSize || LayoutUtility.GetPreferredHeight(body) <= room) break;
                size = Mathf.Max(_ruleBaseSize, size - 1f);
                ruleText.fontSize = size;
            }
        }

        /// <summary>Puts the plate, its names, the illustration, the icon, the Tax emblem and the badge where <see cref="PlateOnTop"/> says.</summary>
        private void StackArtAndPlate()
        {
            var plateHeight = _floorNameFont != null ? 40f : PlateHeight;
            if (zoomed) ScaleZoomedRule();
            var ruleHeight = ruleText.gameObject.activeSelf
                ? ruleText.GetPreferredValues(ruleText.text, body.rect.width, Mathf.Infinity).y + 1f : 0f;
            var ruleLayout = ruleText.GetComponent<LayoutElement>();
            ruleLayout.minHeight = ruleLayout.preferredHeight = ruleHeight;
            const float artHeight = ArtHeight;
            var shift = _plateOnTop ? plateHeight : 0f;
            var plateTop = _plateOnTop ? 0f : artHeight;
            body.offsetMax = new Vector2(body.offsetMax.x, -(artHeight + plateHeight + BodyGap) * scale);
            SetTop(artFirst.rectTransform, shift, artHeight);
            SetTop(artSecond.rectTransform, shift, artHeight);
            SetTop(taxField.rectTransform, shift, artHeight);
            SetTop(plate, plateTop, plateHeight);
            // TMP's line box is taller than the visible glyphs. Give it equal room on each side of the plate.
            var nameInset = _floorNameFont != null ? 6f : 0f;
            SetTop(displayName.rectTransform, plateTop - nameInset, plateHeight + 2f * nameInset);
            SetTop(displayNameSecond.rectTransform, plateTop - nameInset, plateHeight + 2f * nameInset);
            icon.rectTransform.anchoredPosition = new Vector2(0f, -(shift + artHeight / 2f) * scale);
            taxEmblem.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, -(shift + artHeight / 2f) * scale);
            cashBadgeRect.anchoredPosition = new Vector2(BadgeInset, -(BadgeInset + shift)) * scale;
        }

        /// <summary>Lays a top-anchored strip <paramref name="top"/> below the card's top edge and <paramref name="height"/> tall (table-size pixels).</summary>
        private void SetTop(RectTransform rect, float top, float height)
        {
            rect.offsetMin = new Vector2(rect.offsetMin.x, -(top + height) * scale);
            rect.offsetMax = new Vector2(rect.offsetMax.x, -top * scale);
        }

        /// <summary>The names printed on a plate: a split plate (a Dual Planet) holds one Star System's name per half.</summary>
        public static string[] NameParts(string title, bool splitPlate)
        {
            var parts = splitPlate ? title.Split(new[] { " / " }, System.StringSplitOptions.None) : new[] { title };
            return parts.Length == 2 ? parts : new[] { title };
        }

        /// <summary>
        /// The card's name on the plate, in the ink its colour calls for. A Dual Planet's plate holds one Star System's name in
        /// each half. A card filled with its colour has no plate: its name is in the card's own dark ink.
        /// </summary>
        private void ShowName(string title, CardFace look, bool onFace, bool hidden)
        {
            var parts = NameParts(title, look.PlateSplit);
            var split = parts.Length == 2;
            displayName.text = parts[0];
            displayNameSecond.gameObject.SetActive(split && !hidden);
            if (split) displayNameSecond.text = parts[1];

            var first = displayName.rectTransform;
            first.anchorMax = new Vector2(split ? 0.5f : 1f, first.anchorMax.y);
            var second = displayNameSecond.rectTransform;
            second.anchorMin = new Vector2(0.5f, second.anchorMin.y);
            SizeNameOnPlate(split);

            displayName.color = look.NameInk(0, onFace);
            displayNameSecond.color = look.NameInk(1, onFace);
        }

        private void SizeNameOnPlate(bool split)
        {
            var floor = _floorNameFont != null;
            foreach (var name in new[] { displayName, displayNameSecond })
            {
                var regular = split ? 11f : 13.5f;
                name.fontSize = (floor ? 34f : regular) * scale;
                name.characterSpacing = split ? 0.3f * scale : 0f;
                name.textWrappingMode = split || floor ? TextWrappingModes.NoWrap : TextWrappingModes.Normal;
                var inset = (split ? 3f : 6f) * scale;
                name.rectTransform.offsetMin = new Vector2(inset, name.rectTransform.offsetMin.y);
                name.rectTransform.offsetMax = new Vector2(-inset, name.rectTransform.offsetMax.y);
                if (!floor) continue;
                var preferred = name.GetPreferredValues(name.text).x;
                var width = name.rectTransform.rect.width;
                if (preferred > width && width > 1f) name.fontSize *= (width - 1f) / preferred;
            }
        }

        private void ShowArt(CardArtKind art, Sprite first, Sprite second)
        {
            var show = art != CardArtKind.None;
            artFirst.gameObject.SetActive(show);
            artSecond.gameObject.SetActive(art == CardArtKind.Blend || art == CardArtKind.Split);
            if (!show) return;
            var firstPart = art == CardArtKind.Split ? CardArtPart.SplitLeft : CardArtPart.Full;
            artFirst.Set(first, firstPart);
            if (artSecond.gameObject.activeSelf)
                artSecond.Set(second, art == CardArtKind.Split ? CardArtPart.SplitRight : CardArtPart.BlendedRight);
        }

        /// <summary>
        /// The Cash Value badge: a dark translucent pill with a border and soft glow in the value colour, holding the Cut Gem in
        /// that colour and the value in light text. Its width follows its text.
        /// </summary>
        private void ShowBadge(int amount)
        {
            var colour = CardPalette.ValueColour(amount);
            cashBadgeBorder.color = colour;
            for (var i = 0; i < cashBadgeGlow.Length; i++)
                cashBadgeGlow[i].color = CardPalette.WithAlpha(colour, BadgeGlowAlpha[Mathf.Min(i, BadgeGlowAlpha.Length - 1)]);
            cashValue.color = CardPalette.Text;
            cashValue.text = Crystals.Format(amount, ColorUtility.ToHtmlStringRGB(colour));
            var width = cashValue.GetPreferredValues(cashValue.text).x;
            cashBadgeRect.sizeDelta = new Vector2(width + (BadgePadLeft + BadgePadRight) * scale, BadgeHeight * scale);
        }

        /// <summary>
        /// A money card, the Crystal chip: a dark face with the value colour's diagonal sheen, a border and thin frame line in it,
        /// a casino-style chip in the middle (ring alternating the value colour and light, a dark disc with a light rim, the value
        /// above the Cut Gem). The chip is its only value display; there is no corner pill or wording.
        /// </summary>
        private void ShowMoney(CardDefinition definition, CardFace look)
        {
            chipFrame.gameObject.SetActive(look.CrystalChip);
            chipSheen.gameObject.SetActive(look.CrystalChip);
            chipContainer.SetActive(look.CrystalChip);
            if (!look.CrystalChip) return;

            var colour = look.ChipColour;
            chipFrame.color = CardPalette.WithAlpha(colour, ChipFrameAlpha);
            chipSheen.color = colour;
            chipGlow.color = CardPalette.WithAlpha(colour, ChipGlowAlpha);
            chipRing.color = colour;
            chipNotches.color = CardPalette.Text;
            chipDisc.color = look.ChipDisc;
            chipRim.color = look.ChipLight;
            crystalEmblem.color = look.ChipLight;
            crystalValue.text = definition.CashValue.ToString();
            crystalValue.color = Color.white;
        }

        private void LateUpdate() => UpdateIconDetail();

        private void UpdateIconDetail()
        {
            if (_visual == null || _visual.SmallIcon == null) return;
            // The game uses screen-space uGUI; lossyScale includes the Canvas scale and the card's current scale.
            var sprite = _visual.IconForSize(_iconHeight * Mathf.Abs(icon.transform.lossyScale.y));
            if (icon.sprite != sprite) icon.sprite = sprite;
        }

        private static void ShowIcon(Image image, Sprite sprite, Color colour)
        {
            image.sprite = sprite;
            image.color = colour;
            image.gameObject.SetActive(sprite != null);
        }

        private static readonly Color[] NoColours = new Color[0];

        private static void ShowStrip(RectTransform strip, IReadOnlyList<Color> colours, bool rogueStripe = false)
        {
            Clear(strip);
            strip.gameObject.SetActive(colours.Count > 0 || rogueStripe);
            foreach (var colour in colours)
            {
                var band = new GameObject("Band", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
                band.transform.SetParent(strip, false);
                var image = band.GetComponent<Image>();
                image.color = colour;
                image.raycastTarget = false;
                band.GetComponent<LayoutElement>().flexibleWidth = 1f;
            }
            if (rogueStripe)
            {
                var rainbow = new GameObject("Rainbow", typeof(RectTransform), typeof(RainbowBand), typeof(LayoutElement));
                rainbow.transform.SetParent(strip, false);
                rainbow.GetComponent<RainbowBand>().raycastTarget = false;
                rainbow.GetComponent<LayoutElement>().flexibleWidth = 1f;
            }
        }

        /// <summary>
        /// The Tax tables of <paramref name="systems"/> side by side. The small card writes each row as a Planet count
        /// and its Tax, naming the systems only when there are two; the zoomed card spells the rows out.
        /// </summary>
        private void ShowTaxTables(IReadOnlyList<StarSystemId> systems)
        {
            Clear(taxTables);
            taxTables.gameObject.SetActive(systems.Count > 0);
            var fontSize = Definition.Kind == CardKind.DualPlanet ? dualTaxTableFontSize : taxTableFontSize;

            foreach (var id in systems)
            {
                var system = StarSystems.Get(id);
                var table = CreateVertical("TaxTable", taxTables, 0f);
                var column = table.gameObject.AddComponent<LayoutElement>();
                column.minWidth = column.preferredWidth = 0f;
                column.flexibleWidth = 1f;
                if (systems.Count > 1)
                    CreateText("System", table, system.Name, categoryLabel.font, fontSize * 0.8f, CardPalette.SystemColour(id), TextAlignmentOptions.Left);
                foreach (var row in CardVisualDefaults.TaxTable(system))
                {
                    var line = new GameObject("Row", typeof(RectTransform), typeof(HorizontalLayoutGroup));
                    line.transform.SetParent(table, false);
                    var layout = line.GetComponent<HorizontalLayoutGroup>();
                    layout.childControlWidth = layout.childControlHeight = true;
                    layout.childForceExpandWidth = layout.childForceExpandHeight = false;
                    // The Complete System row stands out in the accent colour.
                    var colour = row.Complete ? CardPalette.Accent : CardPalette.Text;
                    var planets = row.Planets;
                    var label = CreateText("Planets", line.transform, planets, ruleText.font, fontSize, colour, TextAlignmentOptions.Left);
                    label.GetComponent<LayoutElement>().flexibleWidth = 1f;
                    CreateText("Tax", line.transform, row.Tax, categoryLabel.font, fontSize, colour, TextAlignmentOptions.Right);
                }
            }
        }

        private static Transform CreateVertical(string name, Transform parent, float spacing)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(VerticalLayoutGroup));
            go.transform.SetParent(parent, false);
            var layout = go.GetComponent<VerticalLayoutGroup>();
            layout.spacing = spacing;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            return go.transform;
        }

        private static TMP_Text CreateText(string name, Transform parent, string text, TMP_FontAsset font, float size, Color colour, TextAlignmentOptions alignment)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var tmp = go.GetComponent<TextMeshProUGUI>();
            tmp.font = font;
            tmp.fontSize = size;
            tmp.color = colour;
            tmp.alignment = alignment;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.raycastTarget = false;
            tmp.text = text;
            tmp.gameObject.AddComponent<LayoutElement>().minHeight = size * 1.5f;
            return tmp;
        }

        private static void Clear(Transform parent)
        {
            for (var i = parent.childCount - 1; i >= 0; i--)
            {
                var child = parent.GetChild(i).gameObject;
                child.SetActive(false);
                if (Application.isPlaying) Destroy(child);
                else DestroyImmediate(child);
            }
        }
    }
}
