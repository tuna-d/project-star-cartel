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
        [SerializeField] private Image face;
        [SerializeField] private GameObject innerFrame;
        [SerializeField] private RectTransform plate;
        [SerializeField] private RectTransform ribbon;
        [SerializeField] private GameObject cashBadge;
        [SerializeField] private Image cashBadgeFill;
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
        [SerializeField] private GameObject taxEmblem;
        [SerializeField] private Image taxEmblemIcon;

        [Header("Dark Note")]
        [SerializeField] private NoteFrame noteFrame;
        [SerializeField] private GameObject medallion;
        [SerializeField] private Image[] medallionRings;
        [SerializeField] private TMP_Text[] cornerValues;

        /// <summary>
        /// The card's layout from the top, at table size: the illustration (about 45% of the card) bleeding to the edges and fading
        /// at its bottom, the name plate right under it, then the plain body.
        /// </summary>
        public const float ArtHeight = 120f;
        public const float PlateHeight = 30f;
        public const float BodyGap = 6f;

        /// <summary>The space under the body, in card pixels at table size: the label, and above it a Tax Levy's ribbon.</summary>
        public const float BodyBottom = 28f;
        public const float BodyBottomWithRibbon = 42f;

        /// <summary>The size of the icon that stands in for a missing illustration, and of a full-colour card's emblem.</summary>
        private const float IconSize = 72f;
        private const float LargeIconSize = 88f;

        /// <summary>How strong the outermost ring of the Crystal medallion (its glow) is, against the solid rings inside it.</summary>
        private const float MedallionGlowAlpha = 0.16f;

        [Header("Layout")]
        [SerializeField] private float scale = 1f;
        [SerializeField] private float taxTableFontSize = 15f;

        [Header("Zoomed")]
        [SerializeField] private bool zoomed;

        private CardVisual _visual;
        private bool _plateOnTop;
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
            face.color = fullColourWithArt ? CardPalette.Surface : look.FaceColour;
            innerFrame.SetActive(look.InnerFrame && filled);

            ShowArt(art, firstArt, secondArt);
            var emblemOverArt = look.TaxEmblemOverArt && art == CardArtKind.Split;

            var isNote = look.DarkNote;
            var showPlate = !isNote && !filled;
            ShowStrip(plate, showPlate && !look.PlateRainbow ? look.PlateColours : NoColours, look.HasRogueStripe || (showPlate && look.PlateRainbow));
            ShowStrip(ribbon, look.Ribbon);

            displayName.gameObject.SetActive(!isNote);
            body.gameObject.SetActive(!isNote);
            categoryLabel.gameObject.SetActive(!isNote);
            ShowDarkNote(definition, look, isNote && visual != null ? visual.Icon : null);

            cashBadge.SetActive(definition.CashValue > 0 && !isNote);
            cashBadgeFill.color = CardPalette.ValueColour(definition.CashValue);
            cashValue.text = Crystals.Format(definition.CashValue);

            ShowName(CardVisualDefaults.OrDefault(visual != null ? visual.DisplayName : null, defaults.DisplayName), look, filled, isNote);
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
            ShowIcon(taxEmblemIcon, emblemOverArt ? sprite : null, look.IconColour);
            // An illustration takes the place of the card's icon; without one the icon fills the art area.
            ShowIcon(icon, hasArt || isNote ? null : sprite, fullColourWithArt ? look.FaceColour : look.IconColour);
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

        /// <summary>Puts the plate, its names, the illustration, the icon, the Tax emblem and the badge where <see cref="PlateOnTop"/> says.</summary>
        private void StackArtAndPlate()
        {
            var shift = _plateOnTop ? PlateHeight : 0f;
            var plateTop = _plateOnTop ? 0f : ArtHeight;
            SetTop(artFirst.rectTransform, shift, ArtHeight);
            SetTop(artSecond.rectTransform, shift, ArtHeight);
            SetTop(plate, plateTop, PlateHeight);
            SetTop(displayName.rectTransform, plateTop, PlateHeight);
            SetTop(displayNameSecond.rectTransform, plateTop, PlateHeight);
            icon.rectTransform.anchoredPosition = new Vector2(0f, -(shift + ArtHeight / 2f) * scale);
            taxEmblem.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, -(shift + ArtHeight / 2f) * scale);
            ((RectTransform)cashBadge.transform).anchoredPosition = new Vector2(28f, -(30f + shift)) * scale;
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

            var inks = look.PlateInks;
            displayName.color = onFace ? look.TextColour : inks[0];
            displayNameSecond.color = inks[inks.Count - 1];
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

        /// <summary>A Dark Note: dark face, patterned frame, glowing medallion and corner values, all in the value colour, no words.</summary>
        private void ShowDarkNote(CardDefinition definition, CardFace look, Sprite gem)
        {
            noteFrame.gameObject.SetActive(look.DarkNote);
            medallion.SetActive(look.DarkNote);
            if (!look.DarkNote) return;

            var colour = look.NoteColour;
            noteFrame.color = colour;
            // The rings of the medallion, from its glow to its ring, in the value colour at falling strength.
            for (var i = 0; i < medallionRings.Length; i++)
                medallionRings[i].color = CardPalette.WithAlpha(colour, i == 0 ? MedallionGlowAlpha : 1f);
            ShowIcon(crystalEmblem, gem, colour);
            crystalValue.text = Crystals.Format(definition.CashValue);
            crystalValue.color = colour;
            foreach (var corner in cornerValues)
            {
                corner.text = Crystals.Format(definition.CashValue);
                corner.color = colour;
                if (!corner.enableAutoSizing)
                {
                    corner.fontSizeMin = corner.fontSize * 0.6f;
                    corner.fontSizeMax = corner.fontSize;
                    corner.enableAutoSizing = true;
                }
            }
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
        /// and its Tax, naming the systems only when there are two; the zoomed card names them and spells the rows out.
        /// </summary>
        private void ShowTaxTables(IReadOnlyList<StarSystemId> systems)
        {
            Clear(taxTables);
            taxTables.gameObject.SetActive(systems.Count > 0);

            foreach (var id in systems)
            {
                var system = StarSystems.Get(id);
                var table = CreateVertical("TaxTable", taxTables, 0f);
                CreateText("System", table, system.Name, categoryLabel.font, taxTableFontSize * 0.8f, CardPalette.SystemColour(id), TextAlignmentOptions.Left);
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
                    var label = CreateText("Planets", line.transform, planets, ruleText.font, taxTableFontSize, colour, TextAlignmentOptions.Left);
                    label.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
                    CreateText("Tax", line.transform, row.Tax, categoryLabel.font, taxTableFontSize, colour, TextAlignmentOptions.Right);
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
