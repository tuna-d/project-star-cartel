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
    /// <see cref="CardFace"/> says: frame, illustration, Cash Value badge, top band, name, icon or emblem, rule text, Tax tables, a
    /// Tax Levy's ribbon and the label. The zoomed variant shows the full rule text. Holds no rules; built by Star
    /// Cartel → Cards → Build Card Prefabs.
    /// </summary>
    public sealed class CardView : MonoBehaviour
    {
        [SerializeField] private Image frame;
        [SerializeField] private Image face;
        [SerializeField] private GameObject innerFrame;
        [SerializeField] private RectTransform bands;
        [SerializeField] private RectTransform ribbon;
        [SerializeField] private GameObject ribbonBadge;
        [SerializeField] private Image ribbonIcon;
        [SerializeField] private GameObject cashBadge;
        [SerializeField] private Image cashBadgeFill;
        [SerializeField] private TMP_Text cashValue;
        [SerializeField] private TMP_Text displayName;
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
        [SerializeField] private GameObject namePlate;
        [SerializeField] private GameObject taxEmblem;
        [SerializeField] private Image taxEmblemIcon;

        [Header("Dark Note")]
        [SerializeField] private NoteFrame noteFrame;
        [SerializeField] private GameObject medallion;
        [SerializeField] private Image[] medallionRings;
        [SerializeField] private TMP_Text[] cornerValues;

        /// <summary>How see-through the glass Star System band is over an illustration.</summary>
        private const float GlassBandAlpha = 0.8f;

        /// <summary>How strong the outermost ring of the Crystal medallion (its glow) is, against the solid rings inside it.</summary>
        private const float MedallionGlowAlpha = 0.16f;

        [Header("Layout")]
        [SerializeField] private float scale = 1f;
        [SerializeField] private float taxTableFontSize = 15f;

        [Header("Zoomed")]
        [SerializeField] private bool zoomed;

        private CardVisual _visual;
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

            frame.color = look.FrameColour;
            face.color = look.FaceColour;
            innerFrame.SetActive(look.InnerFrame);

            var firstArt = visual != null ? visual.Illustration : null;
            var secondArt = visual != null ? visual.SecondIllustration : null;
            var art = CardFace.ResolveArt(look.Art, firstArt != null, secondArt != null);
            ShowArt(art, firstArt, secondArt, look.Layout == CardLayout.FullColourAction ? CardArtFade.Short : CardArtFade.Standard);
            var hasArt = art != CardArtKind.None;
            var emblemOverArt = look.TaxEmblemOverArt && art == CardArtKind.Split;

            ShowStrip(bands, look.DarkNote ? NoColours : look.TopBand, look.HasRogueStripe, hasArt ? GlassBandAlpha : 1f);
            ShowStrip(ribbon, look.Ribbon);

            var isNote = look.DarkNote;
            displayName.gameObject.SetActive(!isNote);
            namePlate.SetActive(!isNote && hasArt);
            body.gameObject.SetActive(!isNote);
            categoryLabel.gameObject.SetActive(!isNote);
            ShowDarkNote(definition, look, isNote && visual != null ? visual.Icon : null);

            cashBadge.SetActive(definition.CashValue > 0 && !isNote);
            cashBadgeFill.color = CardPalette.ValueColour(definition.CashValue);
            cashValue.text = Crystals.Format(definition.CashValue);

            displayName.text = CardVisualDefaults.OrDefault(visual != null ? visual.DisplayName : null, defaults.DisplayName);
            // A full-colour card's dark text would sit on dark art: its name is light, on the plate.
            displayName.color = hasArt && look.Layout == CardLayout.FullColourAction ? CardPalette.Text : look.TextColour;
            ruleText.text = Crystals.ToTmp(zoomed
                ? CardVisualDefaults.OrDefault(visual != null ? visual.FullRuleText : null, defaults.FullRuleText)
                : CardVisualDefaults.OrDefault(visual != null ? visual.RuleText : null, defaults.RuleText));
            ruleText.color = look.TextColour;
            // The small card's Tax tables say what its rule text would: where it goes and how many Planets complete it.
            ruleText.gameObject.SetActive(zoomed || look.TaxTables.Count == 0);
            categoryLabel.text = look.Label;
            categoryLabel.color = look.LabelColour;

            var sprite = visual != null ? visual.Icon : null;
            var onRibbon = look.Ribbon.Count > 0;
            ShowIcon(ribbonIcon, onRibbon ? sprite : null, look.IconColour);
            ribbonBadge.SetActive(onRibbon && sprite != null && !emblemOverArt);
            taxEmblem.SetActive(emblemOverArt && sprite != null);
            ShowIcon(taxEmblemIcon, emblemOverArt ? sprite : null, look.IconColour);
            // An illustration takes the place of the card's big icon; without one the card keeps today's icon.
            ShowIcon(icon, onRibbon || hasArt ? null : sprite, look.IconColour);
            // The zoomed card gives its room to the full rule text, so its icons are smaller.
            var iconSize = look.LargeIcon ? (zoomed ? 50f : 84f) : (zoomed ? 40f : 64f);
            icon.GetComponent<LayoutElement>().preferredHeight = iconSize * scale;
            _iconHeight = iconSize * scale;
            UpdateIconDetail();

            // Leave room for the ribbon and its badge at the bottom.
            body.offsetMin = new Vector2(body.offsetMin.x, (onRibbon ? 70f : 34f) * scale);

            ShowTaxTables(look.TaxTables);
        }

        private void ShowArt(CardArtKind art, Sprite first, Sprite second, CardArtFade fade)
        {
            var show = art != CardArtKind.None;
            artFirst.gameObject.SetActive(show);
            artSecond.gameObject.SetActive(art == CardArtKind.Blend || art == CardArtKind.Split);
            if (!show) return;
            var firstPart = art == CardArtKind.Split ? CardArtPart.SplitLeft : CardArtPart.Full;
            artFirst.Set(first, firstPart, fade);
            if (artSecond.gameObject.activeSelf)
                artSecond.Set(second, art == CardArtKind.Split ? CardArtPart.SplitRight : CardArtPart.BlendedRight, fade);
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

        private static void ShowStrip(RectTransform strip, IReadOnlyList<Color> colours, bool rogueStripe = false, float alpha = 1f)
        {
            Clear(strip);
            strip.gameObject.SetActive(colours.Count > 0);
            foreach (var colour in colours)
            {
                var band = new GameObject("Band", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
                band.transform.SetParent(strip, false);
                var image = band.GetComponent<Image>();
                image.color = alpha < 1f ? CardPalette.WithAlpha(colour, colour.a * alpha) : colour;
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
                if (zoomed || systems.Count > 1)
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
                    var planets = zoomed ? row.Planets : row.Count.ToString();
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
