using System;
using System.Linq;
using StarCartel.Interaction;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StarCartel.Presentation
{
    /// <summary>
    /// The How to Play screen, which draws the <see cref="HowToPlay"/> model: the six sections on the left with the current
    /// one highlighted, and on the right the current page's title, the real cards it shows (drawn with the game's card
    /// view, catching no clicks so they never enlarge), its points, on the Star Systems & Tax page every Star System's
    /// size and Tax, and below them the previous and next buttons with the page counter; an X at the top right closes it.
    /// Built in code over a dimmed backdrop that keeps clicks from what lies behind, like the <see cref="SettingsPanel"/>;
    /// the screen that opens it turns pages on the arrow keys, closes it on Esc and builds it again when the window is
    /// resized. Holds no rules and no page text.
    /// </summary>
    public sealed class HowToPlayPanel
    {
        private const float MaxPanelWidth = 1760f;
        private const float MaxPanelHeight = 980f;
        private const float Padding = 40f;
        private const float SectionsWidth = 280f;
        private const float SectionHeight = 60f;
        private const float Gap = 12f;
        private const float CloseSize = 56f;
        private const float CardScale = 1.1f;
        private const float CardGap = 24f;
        private const float NavHeight = 60f;
        private const float ArrowWidth = 88f;
        private const float CounterWidth = 200f;

        private readonly UiStyle _style;
        private readonly CardView _cardPrefab;
        private readonly CardVisualLibrary _library;
        private readonly Action _close;
        private RectTransform _parent;

        /// <param name="cardPrefab">The game's card, drawn for the cards a page shows.</param>
        /// <param name="library">The cards' visuals; without it the cards show their default colours.</param>
        /// <param name="close">Runs when the player closes How to Play with the X.</param>
        public HowToPlayPanel(UiStyle style, CardView cardPrefab, CardVisualLibrary library, Action close)
        {
            _style = style;
            _cardPrefab = cardPrefab;
            _library = library;
            _close = close;
        }

        /// <summary>The pages and the current one; the screen that opens How to Play restarts it at the first page.</summary>
        public HowToPlay Model { get; } = new HowToPlay();

        /// <summary>Turns to the next page, if any (the right arrow key and the next button).</summary>
        public void Next() => Change(Model.Next);

        /// <summary>Turns to the previous page, if any (the left arrow key and the previous button).</summary>
        public void Previous() => Change(Model.Previous);

        /// <summary>Opens the first page of <paramref name="section"/>.</summary>
        public void GoTo(HowToPlaySection section) => Change(() => Model.GoTo(section));

        /// <summary>Builds the How to Play screen at its current page over <paramref name="parent"/>, clearing it first.</summary>
        public void Build(RectTransform parent)
        {
            _parent = parent;
            Ui.Clear(parent);
            Ui.Backdrop(parent);

            var width = Mathf.Min(MaxPanelWidth, parent.rect.width - 64f);
            var height = Mathf.Min(MaxPanelHeight, parent.rect.height - 48f);
            var area = Ui.Centred("How to Play", parent, CardPalette.Surface, _style.RoundedSprite, width, height);

            BuildSections(area);

            var close = Ui.Button("Close", area, _style.HeadingFont, 26f, "X", CardPalette.SurfaceRaised, CardPalette.Text, _style.RoundedSprite,
                () => _close());
            Ui.Place((RectTransform)close.transform, width - Padding - CloseSize, Padding - 8f, CloseSize, CloseSize);

            var left = Padding + SectionsWidth + Padding;
            var pageWidth = width - left - Padding;
            BuildPage(area, left, pageWidth, height);
            BuildNavigation(area, left, pageWidth, height);
        }

        /// <summary>The heading and a button per section, the current page's section in the accent colour.</summary>
        private void BuildSections(RectTransform area)
        {
            var heading = Ui.Text("Heading", area, _style.HeadingFont, 30f, CardPalette.Accent, TextAlignmentOptions.Left, "HOW TO PLAY");
            Ui.Place(heading.rectTransform, Padding, Padding - 4f, SectionsWidth, 48f);

            var top = Padding + 72f;
            foreach (var section in HowToPlay.Sections)
            {
                var chosen = section;
                var current = section == Model.Section;
                var name = HowToPlay.SectionName(section);
                var button = Ui.Button(name, area, _style.BoldFont, 26f, name, current ? CardPalette.Accent : CardPalette.SurfaceRaised,
                    current ? CardPalette.Background : CardPalette.Text, _style.RoundedSprite, () => GoTo(chosen));
                var label = button.GetComponentInChildren<TMP_Text>();
                label.alignment = TextAlignmentOptions.Left;
                Ui.Stretch(label.rectTransform, 24f, 0f, 16f, 0f);
                Ui.Place((RectTransform)button.transform, Padding, top, SectionsWidth, SectionHeight);
                top += SectionHeight + Gap;
            }
        }

        /// <summary>The page's title, its cards (and the Star System table beside them), and its points under them.</summary>
        private void BuildPage(RectTransform area, float left, float width, float height)
        {
            var page = Model.Page;
            var title = Ui.Text("Title", area, _style.HeadingFont, 40f, CardPalette.Text, TextAlignmentOptions.Left, page.Title);
            Ui.Place(title.rectTransform, left, Padding - 8f, width - CloseSize - Gap, 60f);

            var top = Padding + 80f;
            var prefabSize = ((RectTransform)_cardPrefab.transform).sizeDelta;
            var cardSize = prefabSize * CardScale;
            if (page.Cards.Count > 0)
            {
                var x = left;
                foreach (var definition in page.Cards)
                {
                    var card = UnityEngine.Object.Instantiate(_cardPrefab, area, false);
                    card.name = $"Card {definition.Id}";
                    // The cards are pictures only: they catch no clicks, so they neither enlarge nor react.
                    var group = card.gameObject.AddComponent<CanvasGroup>();
                    group.blocksRaycasts = false;
                    group.interactable = false;
                    card.Show(definition, _library != null ? _library.Find(definition.Id) : null);
                    var rect = Ui.Place((RectTransform)card.transform, x, top, prefabSize.x, prefabSize.y);
                    rect.localScale = new Vector3(CardScale, CardScale, 1f);
                    x += cardSize.x + CardGap;
                }
                if (page.ShowsStarSystemTable)
                    BuildStarSystemTable(area, x + CardGap, top, left + width - x - CardGap, cardSize.y);
                top += cardSize.y + 32f;
            }

            var points = Ui.Text("Points", area, _style.BodyFont, 30f, CardPalette.Text, TextAlignmentOptions.TopLeft,
                string.Join("\n", page.Points.Select(point => $"•<indent=1em>{point}</indent>")));
            points.textWrappingMode = TextWrappingModes.Normal;
            points.paragraphSpacing = 18f;
            points.enableAutoSizing = true;
            points.fontSizeMin = 20f;
            points.fontSizeMax = 30f;
            points.overflowMode = TextOverflowModes.Truncate;
            var bottom = height - Padding - NavHeight - 24f;
            Ui.Place(points.rectTransform, left, top, width, bottom - top);
        }

        /// <summary>Every Star System's size and Tax by Planets held, in two columns of five, each name in its colour.</summary>
        private void BuildStarSystemTable(RectTransform area, float x, float y, float width, float height)
        {
            var table = HowToPlay.StarSystemTable;
            var rows = (table.Count + 1) / 2;
            const float headerHeight = 36f;
            var rowHeight = Mathf.Min(52f, (height - headerHeight) / rows);
            var columnWidth = (width - CardGap) / 2f;
            var nameWidth = columnWidth * 0.38f;
            var sizeWidth = columnWidth * 0.14f;
            var taxWidth = columnWidth - nameWidth - sizeWidth;

            for (var column = 0; column < 2; column++)
            {
                var left = x + column * (columnWidth + CardGap);
                Cell(area, "STAR SYSTEM", _style.BoldFont, 18f, CardPalette.TextMuted, left + 12f, y, nameWidth - 12f, headerHeight, TextAlignmentOptions.Left);
                Cell(area, "SIZE", _style.BoldFont, 18f, CardPalette.TextMuted, left + nameWidth, y, sizeWidth, headerHeight, TextAlignmentOptions.Center);
                Cell(area, "TAX BY PLANETS HELD", _style.BoldFont, 18f, CardPalette.TextMuted, left + nameWidth + sizeWidth, y, taxWidth - 12f,
                    headerHeight, TextAlignmentOptions.Right);
            }

            for (var i = 0; i < table.Count; i++)
            {
                var row = table[i];
                var left = x + i / rows * (columnWidth + CardGap);
                var top = y + headerHeight + i % rows * rowHeight;
                var stripe = Ui.Panel($"Row {row.Name}", area, CardPalette.SurfaceRaised, _style.RoundedSprite);
                Ui.Place(stripe.rectTransform, left, top + 2f, columnWidth, rowHeight - 4f);
                Cell(area, row.Name, _style.BoldFont, 24f, CardPalette.SystemColour(row.Id), left + 12f, top, nameWidth - 12f, rowHeight,
                    TextAlignmentOptions.Left);
                Cell(area, row.Size.ToString(), _style.HeadingFont, 22f, CardPalette.Text, left + nameWidth, top, sizeWidth, rowHeight,
                    TextAlignmentOptions.Center);
                Cell(area, row.TaxText, _style.BodyFont, 24f, CardPalette.Text, left + nameWidth + sizeWidth, top, taxWidth - 12f, rowHeight,
                    TextAlignmentOptions.Right);
            }
        }

        private static void Cell(RectTransform area, string text, TMP_FontAsset font, float size, Color colour, float x, float y, float width, float height,
            TextAlignmentOptions alignment)
        {
            var cell = Ui.Text(text, area, font, size, colour, alignment, text);
            cell.enableAutoSizing = true;
            cell.fontSizeMin = 12f;
            cell.fontSizeMax = size;
            Ui.Place(cell.rectTransform, x, y, width, height);
        }

        /// <summary>The previous and next buttons with the page counter between them, under the page.</summary>
        private void BuildNavigation(RectTransform area, float left, float width, float height)
        {
            var top = height - Padding - NavHeight;
            var x = left + (width - ArrowWidth * 2f - CounterWidth - Gap * 2f) / 2f;

            var previous = Ui.Button("Previous", area, _style.HeadingFont, 28f, "<", CardPalette.SurfaceRaised, CardPalette.Text,
                _style.RoundedSprite, Previous, Model.HasPrevious);
            Ui.Place((RectTransform)previous.transform, x, top, ArrowWidth, NavHeight);

            var counter = Ui.Text("Counter", area, _style.HeadingFont, 28f, CardPalette.Text, TextAlignmentOptions.Center, Model.Counter);
            Ui.Place(counter.rectTransform, x + ArrowWidth + Gap, top, CounterWidth, NavHeight);

            var next = Ui.Button("Next", area, _style.HeadingFont, 28f, ">", CardPalette.Accent, CardPalette.Background,
                _style.RoundedSprite, Next, Model.HasNext);
            Ui.Place((RectTransform)next.transform, x + ArrowWidth + Gap + CounterWidth + Gap, top, ArrowWidth, NavHeight);
        }

        private void Change(Action change)
        {
            change();
            if (_parent != null) Build(_parent);
        }
    }
}
