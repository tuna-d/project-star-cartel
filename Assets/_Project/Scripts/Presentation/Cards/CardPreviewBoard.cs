using System.Collections.Generic;
using System.Linq;
using StarCartel.GameCore;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StarCartel.Presentation
{
    /// <summary>
    /// Lays out every card kind, first as the normal card, then a Rogue Planet as it lies on a Table (wildcard,
    /// unassigned, captured), then zoomed, for visual review in the CardPreview scene
    /// (built by Star Cartel → Cards → Build Card Preview Scene). Runs in Play mode.
    /// </summary>
    public sealed class CardPreviewBoard : MonoBehaviour
    {
        [SerializeField] private CardVisualLibrary library;
        [SerializeField] private CardView cardPrefab;
        [SerializeField] private CardView zoomedCardPrefab;
        [SerializeField] private RectTransform content;
        [SerializeField] private TMP_FontAsset headingFont;
        [SerializeField] private int columns = 8;
        [SerializeField] private int zoomedColumns = 4;
        [SerializeField] private float spacing = 24f;

        private void Start()
        {
            var definitions = CardVisualDefaults.DistinctDefinitions();

            foreach (var section in Sections(definitions))
                AddSection(section.Key, section.Value, cardPrefab, columns);
            var rogue = definitions.First(d => d.Kind == CardKind.RoguePlanet);
            AddSection("Rogue Planet on a Table", new[] { rogue, rogue, rogue }, cardPrefab, columns,
                new[] { CardPlacement.WildcardIn(StarSystemId.Cygnus), CardPlacement.Unassigned, CardPlacement.CapturedIn(StarSystemId.Cygnus) });
            AddSection("Zoomed", definitions, zoomedCardPrefab, zoomedColumns);
            AddSection("Rogue Planet on a Table (enlarged)", new[] { rogue, rogue, rogue }, zoomedCardPrefab, zoomedColumns,
                new[] { CardPlacement.WildcardIn(StarSystemId.Cygnus), CardPlacement.Unassigned, CardPlacement.CapturedIn(StarSystemId.Cygnus) });
        }

        private static List<KeyValuePair<string, List<CardDefinition>>> Sections(IReadOnlyList<CardDefinition> definitions)
        {
            var sections = new List<KeyValuePair<string, List<CardDefinition>>>();
            foreach (var definition in definitions)
            {
                var title = SectionTitle(definition.Kind);
                if (sections.Count == 0 || sections[sections.Count - 1].Key != title)
                    sections.Add(new KeyValuePair<string, List<CardDefinition>>(title, new List<CardDefinition>()));
                sections[sections.Count - 1].Value.Add(definition);
            }
            return sections;
        }

        private static string SectionTitle(CardKind kind)
        {
            switch (kind)
            {
                case CardKind.Money: return "Crystals";
                case CardKind.Planet: return "Planets";
                case CardKind.DualPlanet: return "Dual Planets";
                case CardKind.RoguePlanet: return "Rogue Planet";
                case CardKind.RegionalTaxLevy:
                case CardKind.UniversalTaxLevy: return "Tax Levies";
                default: return "Actions";
            }
        }

        private void AddSection(string title, IReadOnlyList<CardDefinition> definitions, CardView prefab, int columnCount,
            IReadOnlyList<CardPlacement> placements = null)
        {
            var heading = new GameObject(title, typeof(RectTransform), typeof(TextMeshProUGUI));
            heading.transform.SetParent(content, false);
            var text = heading.GetComponent<TextMeshProUGUI>();
            text.font = headingFont;
            text.fontSize = Tokens.Type.Interface(32f);
            text.color = CardPalette.Accent;
            text.text = title;

            var grid = new GameObject(title + " Cards", typeof(RectTransform), typeof(GridLayoutGroup));
            grid.transform.SetParent(content, false);
            var layout = grid.GetComponent<GridLayoutGroup>();
            layout.cellSize = ((RectTransform)prefab.transform).sizeDelta;
            layout.spacing = new Vector2(spacing, spacing);
            layout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            layout.constraintCount = columnCount;

            for (var i = 0; i < definitions.Count; i++)
            {
                var definition = definitions[i];
                var card = Instantiate(prefab, grid.transform, false);
                card.name = definition.Id;
                card.Show(definition, library != null ? library.Find(definition.Id) : null, placements != null ? placements[i] : default);
            }
        }
    }
}
