using System.Collections.Generic;
using StarCartel.GameCore;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StarCartel.Presentation
{
    /// <summary>
    /// Draws one card procedurally from its Card Definition and <see cref="CardVisual"/>: frame, Cash Value badge,
    /// Star System colour bands, name, rule text and category. The zoomed variant shows the full rule text and, for
    /// Planets, their Tax tables. Holds no rules; built by Star Cartel → Cards → Build Card Prefabs.
    /// </summary>
    public sealed class CardView : MonoBehaviour
    {
        [SerializeField] private Image frame;
        [SerializeField] private RectTransform bands;
        [SerializeField] private GameObject cashBadge;
        [SerializeField] private Image cashBadgeFill;
        [SerializeField] private TMP_Text cashValue;
        [SerializeField] private TMP_Text displayName;
        [SerializeField] private Image icon;
        [SerializeField] private TMP_Text ruleText;
        [SerializeField] private TMP_Text categoryLabel;

        [Header("Zoomed")]
        [SerializeField] private bool zoomed;
        [SerializeField] private RectTransform taxTables;
        [SerializeField] private float taxTableFontSize = 20f;

        public CardDefinition Definition { get; private set; }

        /// <summary>Shows <paramref name="definition"/>; without a <paramref name="visual"/> its default content is shown.</summary>
        public void Show(CardDefinition definition, CardVisual visual)
        {
            Definition = definition;
            var defaults = CardVisualDefaults.For(definition);
            var theme = visual != null ? visual.ThemeColour : defaults.ThemeColour;

            frame.color = theme;
            ShowBands(CardPalette.BandColours(definition, theme));

            cashBadge.SetActive(definition.CashValue > 0);
            cashBadgeFill.color = CardPalette.ValueColour(definition.CashValue);
            cashValue.text = definition.CashValue.ToString();

            displayName.text = Pick(visual != null ? visual.DisplayName : null, defaults.DisplayName);
            ruleText.text = zoomed
                ? Pick(visual != null ? visual.FullRuleText : null, defaults.FullRuleText)
                : Pick(visual != null ? visual.RuleText : null, defaults.RuleText);
            categoryLabel.text = defaults.CategoryLabel;

            var sprite = visual != null ? visual.Icon : null;
            icon.sprite = sprite;
            icon.gameObject.SetActive(sprite != null);

            if (taxTables != null) ShowTaxTables(definition);
        }

        private static string Pick(string edited, string fallback) => string.IsNullOrEmpty(edited) ? fallback : edited;

        private void ShowBands(IReadOnlyList<Color> colours)
        {
            Clear(bands);
            foreach (var colour in colours)
            {
                var band = new GameObject("Band", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
                band.transform.SetParent(bands, false);
                band.GetComponent<Image>().color = colour;
                band.GetComponent<LayoutElement>().flexibleWidth = 1f;
            }
        }

        private void ShowTaxTables(CardDefinition definition)
        {
            Clear(taxTables);
            var systems = CardVisualDefaults.TaxTableSystems(definition);
            taxTables.gameObject.SetActive(zoomed && systems.Count > 0);
            if (!zoomed) return;

            foreach (var id in systems)
            {
                var system = StarSystems.Get(id);
                var table = CreateVertical("TaxTable", taxTables, 2f);
                CreateText("System", table, system.Name, categoryLabel.font, taxTableFontSize, CardPalette.SystemColour(id), TextAlignmentOptions.Left);
                foreach (var row in CardVisualDefaults.TaxTable(system))
                {
                    var line = new GameObject("Row", typeof(RectTransform), typeof(HorizontalLayoutGroup));
                    line.transform.SetParent(table, false);
                    var layout = line.GetComponent<HorizontalLayoutGroup>();
                    layout.childControlWidth = layout.childControlHeight = true;
                    layout.childForceExpandWidth = layout.childForceExpandHeight = false;
                    // The Complete System row stands out in the accent colour.
                    var colour = row.Complete ? CardPalette.Accent : CardPalette.Text;
                    var planets = CreateText("Planets", line.transform, row.Planets, ruleText.font, taxTableFontSize, colour, TextAlignmentOptions.Left);
                    planets.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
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
