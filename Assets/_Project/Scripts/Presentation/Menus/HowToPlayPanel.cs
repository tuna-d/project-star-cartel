using System;
using System.Linq;
using StarCartel.Interaction;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StarCartel.Presentation
{
    /// <summary>
    /// The How to Play screen, which draws the <see cref="HowToPlay"/> model: the two tabs (Basics and Reference) on the left
    /// with the open one highlighted, and on the right the current page's title, the real cards it shows (drawn with the game's card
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
        private const float Padding = Tokens.Space.Xxxl;
        private const float SectionsWidth = 280f;
        private const float SectionHeight = 60f;
        private const float Gap = Tokens.Space.M;
        private const float CloseSize = 56f;
        private const float CardScale = 1.1f;
        private const float MinCardScale = 0.75f;
        private const float CardGap = Tokens.Space.Xl;
        private const float CardBottomGap = 32f;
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

        /// <summary>Opens the first page of <paramref name="tab"/>.</summary>
        public void GoTo(HowToPlayTab tab) => Change(() => Model.GoTo(tab));

        /// <summary>Builds the How to Play screen at its current page over <paramref name="parent"/>, clearing it first.</summary>
        public void Build(RectTransform parent)
        {
            _parent = parent;
            Ui.Clear(parent);
            Ui.Backdrop(parent);

            var width = Mathf.Min(MaxPanelWidth, parent.rect.width - 64f);
            var height = Mathf.Min(MaxPanelHeight, parent.rect.height - 48f);
            var area = _style.CentredPanel("How to Play", parent, width, height, opaque: true);

            var portrait = width < 1000f;
            BuildTabs(area, width, portrait);

            var close = _style.IconButton(area, "X", () => _close());
            close.name = "Close";
            Ui.Place((RectTransform)close.transform, width - Padding - CloseSize, Padding - 8f, CloseSize, CloseSize);

            var left = portrait ? Padding : Padding + SectionsWidth + Padding;
            var pageWidth = width - left - Padding;
            BuildPage(area, left, pageWidth, height, portrait ? Padding + 72f + SectionHeight + Gap * 2f : Padding + 80f);
            BuildNavigation(area, left, pageWidth, height);
        }

        /// <summary>The heading and a button per tab, the open tab in the accent colour.</summary>
        private void BuildTabs(RectTransform area, float width, bool portrait)
        {
            var heading = _style.Heading("Heading", area, "HOW TO PLAY", Tokens.Type.Subheading);
            Ui.Place(heading.rectTransform, Padding, Padding - 4f,
                Mathf.Min(heading.preferredWidth + Gap, width - 2f * Padding - CloseSize - Gap), heading.preferredHeight + Gap);

            var top = Padding + 72f;
            var index = 0;
            var tabWidth = portrait ? (width - Padding * 2f - Gap) / HowToPlay.Tabs.Count : SectionsWidth;
            foreach (var tab in HowToPlay.Tabs)
            {
                var chosen = tab;
                var current = tab == Model.Tab;
                var name = HowToPlay.TabName(tab);
                var button = _style.SecondaryButton(area, name, () => GoTo(chosen), size: Tokens.Type.Lead, font: _style.BoldFont);
                button.Chosen = current;
                var label = button.GetComponentInChildren<TMP_Text>();
                label.alignment = TextAlignmentOptions.Left;
                Ui.Stretch(label.rectTransform, 24f, 0f, 16f, 0f);
                Ui.Place((RectTransform)button.transform, Padding + (portrait ? index * (tabWidth + Gap) : 0f),
                    top + (portrait ? 0f : index * (SectionHeight + Gap)), tabWidth, SectionHeight);
                index++;
            }
        }

        /// <summary>The page's title, its cards (and the Star System table beside them), and its points under them.</summary>
        private void BuildPage(RectTransform area, float left, float width, float height, float pageTop)
        {
            var page = Model.Page;
            var viewport = Ui.Rect("Page viewport", area, typeof(Image), typeof(RectMask2D));
            Ui.Place(viewport, left, pageTop, width, height - Padding - NavHeight - 24f - pageTop);
            viewport.GetComponent<Image>().color = Color.clear;
            var content = Ui.Rect("Page content", viewport);
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = Vector2.one;
            content.pivot = new Vector2(0f, 1f);
            content.sizeDelta = Vector2.zero;
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 40f;
            var title = _style.Heading("Title", content, page.Title, colour: Tokens.Colors.Text);
            title.textWrappingMode = TextWrappingModes.Normal;
            var titleHeight = title.GetPreferredValues(page.Title, width, Mathf.Infinity).y;
            Ui.Place(title.rectTransform, 0f, 0f, width, titleHeight);

            var points = Ui.Text("Points", content, _style.BodyFont, Tokens.Type.Lead, Tokens.Colors.Text, TextAlignmentOptions.TopLeft,
                string.Join("\n", page.Points.Select(point => $"•<indent=1em>{point}</indent>")));
            points.textWrappingMode = TextWrappingModes.Normal;
            points.paragraphSpacing = 18f;
            var pointsHeight = points.GetPreferredValues(points.text, width, Mathf.Infinity).y;
            var top = titleHeight + Gap;
            var prefabSize = ((RectTransform)_cardPrefab.transform).sizeDelta;
            if (page.Cards.Count > 0)
            {
                var cardScale = CardScale;
                if (page.Tab == HowToPlayTab.Reference)
                {
                    var widthScale = (width - (page.Cards.Count - 1) * CardGap) / (prefabSize.x * page.Cards.Count);
                    var heightScale = (viewport.rect.height - top - CardBottomGap - pointsHeight - Gap) / prefabSize.y;
                    cardScale = Mathf.Clamp(Mathf.Min(widthScale, heightScale), MinCardScale, CardScale);
                }
                var cardSize = prefabSize * cardScale;
                var x = 0f;
                foreach (var definition in page.Cards)
                {
                    if (x > 0f && x + cardSize.x > width + 0.01f)
                    {
                        x = 0f;
                        top += cardSize.y + CardGap;
                    }
                    var card = UnityEngine.Object.Instantiate(_cardPrefab, content, false);
                    card.name = $"Card {definition.Id}";
                    // The cards are pictures only: they catch no clicks, so they neither enlarge nor react.
                    var group = card.gameObject.AddComponent<CanvasGroup>();
                    group.blocksRaycasts = false;
                    group.interactable = false;
                    card.Show(definition, _library != null ? _library.Find(definition.Id) : null);
                    var rect = Ui.Place((RectTransform)card.transform, x, top, prefabSize.x, prefabSize.y);
                    rect.localScale = new Vector3(cardScale, cardScale, 1f);
                    x += cardSize.x + CardGap;
                }
                top += cardSize.y + CardBottomGap;
                if (page.ShowsStarSystemTable)
                {
                    var tableHeight = 40f + (width < 900f ? 10f : 5f) * 56f;
                    BuildStarSystemTable(content, 0f, top, width, tableHeight);
                    top += tableHeight + Gap;
                }
            }

            Ui.Place(points.rectTransform, 0f, top, width, pointsHeight);
            content.sizeDelta = new Vector2(0f, top + pointsHeight);
            scroll.verticalNormalizedPosition = 1f;
        }

        /// <summary>Every Star System's size and Tax by Planets held, in one or two columns to fit the page.</summary>
        private void BuildStarSystemTable(RectTransform area, float x, float y, float width, float height)
        {
            var table = HowToPlay.StarSystemTable;
            var columns = width < 900f ? 1 : 2;
            var rows = (table.Count + columns - 1) / columns;
            const float headerHeight = 40f;
            var rowHeight = Mathf.Min(56f, (height - headerHeight) / rows);
            var columnWidth = (width - CardGap * (columns - 1)) / columns;
            var nameWidth = columnWidth * 0.38f;
            var sizeWidth = columnWidth * 0.14f;
            var taxWidth = columnWidth - nameWidth - sizeWidth;

            for (var column = 0; column < columns; column++)
            {
                var left = x + column * (columnWidth + CardGap);
                Cell(area, "STAR SYSTEM", _style.BoldFont, Tokens.Type.Caption, Tokens.Colors.TextMuted, left + 12f, y, nameWidth - 12f, headerHeight, TextAlignmentOptions.Left);
                Cell(area, "SIZE", _style.BoldFont, Tokens.Type.Caption, Tokens.Colors.TextMuted, left + nameWidth, y, sizeWidth, headerHeight, TextAlignmentOptions.Center);
                Cell(area, "TAX BY PLANETS HELD", _style.BoldFont, Tokens.Type.Caption, Tokens.Colors.TextMuted, left + nameWidth + sizeWidth, y, taxWidth - 12f,
                    headerHeight, TextAlignmentOptions.Right);
            }

            for (var i = 0; i < table.Count; i++)
            {
                var row = table[i];
                var left = x + i / rows * (columnWidth + CardGap);
                var top = y + headerHeight + i % rows * rowHeight;
                var stripe = _style.Panel($"Row {row.Name}", area, raised: true);
                Ui.Place(stripe.rectTransform, left, top + 2f, columnWidth, rowHeight - 4f);
                Cell(area, row.Name, _style.BoldFont, Tokens.Type.Body, CardPalette.SystemColour(row.Id), left + 12f, top, nameWidth - 12f, rowHeight,
                    TextAlignmentOptions.Left);
                Cell(area, row.Size.ToString(), _style.HeadingFont, Tokens.Type.Label, Tokens.Colors.Text, left + nameWidth, top, sizeWidth, rowHeight,
                    TextAlignmentOptions.Center);
                Cell(area, row.TaxText, _style.BodyFont, Tokens.Type.Body, Tokens.Colors.Text, left + nameWidth + sizeWidth, top, taxWidth - 12f, rowHeight,
                    TextAlignmentOptions.Right);
            }
        }

        private static void Cell(RectTransform area, string text, TMP_FontAsset font, float size, Color colour, float x, float y, float width, float height,
            TextAlignmentOptions alignment)
        {
            var cell = Ui.Text(text, area, font, size, colour, alignment, text);
            cell.textWrappingMode = TextWrappingModes.Normal;
            Ui.Place(cell.rectTransform, x, y, width, height);
        }

        /// <summary>The previous and next buttons with the page counter between them, under the page.</summary>
        private void BuildNavigation(RectTransform area, float left, float width, float height)
        {
            var top = height - Padding - NavHeight;
            var x = left + (width - ArrowWidth * 2f - CounterWidth - Gap * 2f) / 2f;

            var previous = _style.IconButton(area, "<", Previous, Model.HasPrevious);
            previous.name = "Previous";
            Ui.Place((RectTransform)previous.transform, x, top, ArrowWidth, NavHeight);

            var counter = Ui.Text("Counter", area, _style.HeadingFont, Tokens.Type.Lead, Tokens.Colors.Text, TextAlignmentOptions.Center, Model.Counter);
            Ui.Place(counter.rectTransform, x + ArrowWidth + Gap, top, CounterWidth, NavHeight);

            var next = _style.PrimaryButton(area, ">", Next, Model.HasNext, Tokens.Type.Lead);
            next.name = "Next";
            Ui.Place((RectTransform)next.transform, x + ArrowWidth + Gap + CounterWidth + Gap, top, ArrowWidth, NavHeight);
        }

        private void Change(Action change)
        {
            change();
            if (_parent != null) Build(_parent);
        }
    }
}
