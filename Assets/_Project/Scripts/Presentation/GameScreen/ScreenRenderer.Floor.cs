using System;
using System.Collections.Generic;
using System.Linq;
using StarCartel.GameCore;
using StarCartel.Interaction;
using PrimeTween;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace StarCartel.Presentation
{
    /// <summary>
    /// The viewer's Holo Floor in the middle of the screen: clear space with no wash behind the cards (its surface is
    /// the Drop Zone that starts a new Planet Group) with the Planet Groups lying face up on it as columns of cards, each under a standing label.
    /// Draws the Planet Groups in <see cref="ScreenModel.Floor"/>.
    /// </summary>
    public sealed partial class ScreenRenderer
    {
        /// <summary>The largest scale a floor card is drawn at; columns shrink below it to fit the floor.</summary>
        private const float FloorCardScaleLandscape = 0.55f * 1.3f;
        private const float FloorCardScalePortrait = 0.5f * 1.3f;
        private const float PortraitFloorMinCardScale = 0.4f;
        private const float PortraitFloorScrollbarRoom = 12f;

        /// <summary>The preferred minimum card scale; the Holo Floor can go smaller when its height requires it.</summary>
        private const float FloorMinCardScale = 0.2f;

        /// <summary>The smallest scale a column is ever drawn at, so a Floor with almost no height still has cards of a size.</summary>
        private const float FloorSmallestCardScale = 0.05f;

        /// <summary>How far each card of a column lies below the one before, unscaled: at most this, at least its top strip.</summary>
        private const float FloorCardStep = 80f;

        private const float FloorPadding = Tokens.Space.S;
        private const float FloorRowGap = Tokens.Space.S;
        private const float FloorLabelGap = 4f;
        private const float FloorLabelHeightLandscape = 28f;
        private const float FloorLabelHeightPortrait = 22f;

        /// <summary>The air between two columns at full size, as a share of a card's width, and the least it shrinks to.</summary>
        private const float FloorColumnGapShare = 1f / 3f;
        private const float FloorMinColumnGap = Tokens.Space.S;

        /// <summary>
        /// The widest gap between two columns laid out under the Payment Ledger. Their headers (a name and "held / size") are wider than
        /// the small cards of a crowded Table, so the columns spread out to give each header its room.
        /// </summary>
        private const float PaymentColumnGapMax = 100f;

        /// <summary>How far a Complete System's glow reaches out from its stack at the full card scale, before the column gap limits it.</summary>
        private const float FloorRimReach = 10f;

        /// <summary>A column's reflection: its height (every row keeps this room below its columns) and its opacity.</summary>
        private const float FloorReflectionRoom = 26f, FloorReflectionOpacity = 0.16f;

        private const float FloorLabelSpacing = 6f;
        private const float FloorTaxPillPadding = 8f;

        /// <summary>The TAX line under a header's name line: its height as a share of the name line's, and the air between the two lines.</summary>
        private const float FloorTaxLineShare = 0.72f, FloorHeaderLineGap = 2f;

        /// <summary>The name line's type size as a share of its line height.</summary>
        private const float FloorNameTypeShare = 0.62f;

        /// <summary>The share of a line's height the TAX line's type fills, so its type is <see cref="FloorTaxLineShare"/> over this of the name's.</summary>
        private const float FloorTaxTypeFill = 0.8f;

        /// <summary>The smallest a header shrinks to (as a share of its full size) before its name is cut with "…".</summary>
        private const float FloorMinHeaderScale = 0.5f;

        private readonly List<RectTransform> _floorColumns = new List<RectTransform>();
        private RectTransform _floor;
        private RectTransform _floorSurface;
        private RectTransform _floorContents;
        private FloorGeometry _floorGeometry;
        private IReadOnlyList<IReadOnlyList<FloorColumn>> _floorRows;
        private ScrollRect _portraitFloorScroll;
        private PlayerId _portraitFloorViewer;

        /// <summary>The Holo Floor (its surface and columns), or null before the first draw.</summary>
        public RectTransform HoloFloor => _floor;

        /// <summary>The columns of the Holo Floor as last drawn, in the order of <see cref="ScreenModel.Floor"/>.</summary>
        public IReadOnlyList<RectTransform> FloorColumns => _floorColumns;

        /// <summary>Whether the Floor and Vault are being drawn as they are once the cards a Payment Ledger holds for the viewer have landed.</summary>
        private bool _showingArrived;

        /// <summary>For each received card whose column is drawn with its parts held back, the group of those parts.</summary>
        private readonly Dictionary<int, CanvasGroup> _heldColumnParts = new Dictionary<int, CanvasGroup>();

        /// <summary>Names of the parts of a column that come with its cards: they wait for a received card to land.</summary>
        private static readonly string[] ColumnPartNames = { "Rim glow", "Complete frame", "Label", "Tax", "Reflection", "Missing" };

        /// <summary>How long the parts of a column take to appear once a received card has landed.</summary>
        private const float ColumnPartsFade = 0.25f;

        /// <summary>
        /// The Payment Ledger holding cards for the viewer closes: the Holo Floor and the Vault are drawn again as they are once
        /// those cards have landed. The received cards are drawn in their places for the caller to hide, and the label, Tax,
        /// outlines, reflection and Complete frame of every column that gains one are held back until
        /// <see cref="ShowColumnParts"/>.
        /// </summary>
        internal void ShowReceived(ScreenModel screen)
        {
            if (screen == null || screen.View == null || screen.ReceivedCards.Count == 0) return;
            _showingArrived = true;
            try
            {
                if (_vaultBubble != null) ForgetCardsOf((RectTransform)_vaultBubble.transform);
                ShowFloor(screen);
                ShowVault(screen, screen.View);
            }
            finally
            {
                _showingArrived = false;
            }
        }

        /// <summary>A received card has landed: the parts of its column appear, fading in unless <paramref name="animate"/> is false.</summary>
        internal void ShowColumnParts(int cardId, bool animate)
        {
            if (!_heldColumnParts.TryGetValue(cardId, out var group)) return;
            _heldColumnParts.Remove(cardId);
            if (group == null || group.alpha >= 1f) return;
            if (animate) Tween.Alpha(group, group.alpha, 1f, ColumnPartsFade, Ease.OutCubic);
            else group.alpha = 1f;
        }

        /// <summary>
        /// Holds back the parts of <paramref name="column"/> that its received cards bring, in one group that is clear until a
        /// received card lands. Does nothing for a column that gains no received card.
        /// </summary>
        private void HoldColumnParts(ScreenModel screen, RectTransform rect, FloorColumn column)
        {
            if (!_showingArrived) return;
            var received = column.Stack.Where(c => screen.ReceivedCards.Contains(c.InstanceId)).Select(c => c.InstanceId).ToArray();
            if (received.Length == 0) return;
            var parts = Ui.Stretch(Ui.Rect("Column parts", rect, typeof(CanvasGroup)));
            var group = parts.GetComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = false;
            foreach (var part in rect.Cast<Transform>().Where(t => ColumnPartNames.Contains(t.name)).ToArray())
                part.SetParent(parts, false);
            parts.SetAsFirstSibling();
            foreach (var id in received) _heldColumnParts[id] = group;
        }

        /// <summary>The cards drawn under <paramref name="root"/> are no longer on screen.</summary>
        private void ForgetCardsOf(RectTransform root) => _pool.ParkWithin(root, null, ForgetParked);

        private void ShowFloor(ScreenModel screen)
        {
            // While a choice asks for an opponent's card, the viewer's own floor dims.
            var dim = tableArea.GetComponent<CanvasGroup>();
            if (dim == null) dim = tableArea.gameObject.AddComponent<CanvasGroup>();
            dim.alpha = screen.ChoiceSide == CardChoiceSide.Opponent ? 0.45f : 1f;
            var scrollOffset = PaymentPlanetScrollOffset(screen);
            var floorScrollOffset = _portraitFloorScroll != null && _portraitFloorViewer == screen.Viewer
                ? _portraitFloorScroll.content.anchoredPosition.y : 0f;
            _portraitFloorScroll = null;
            ClearArea(tableArea);
            _floorColumns.Clear();
            _paymentVaultColumn = null;
            _paymentStacks.Clear();
            _heldColumnParts.Clear();

            var floor = Ui.Rect("Holo Floor", tableArea);
            Ui.Stretch(floor);
            _floor = floor;
            // The surface lies under the columns: lighting it as a Drop Zone never covers them. It is clear and carries no
            // picture of its own: nothing paints a wash behind the cards.
            var surface = Ui.Panel("Surface", floor, Color.clear, roundedSprite);
            Ui.Stretch(surface.rectTransform);
            _floorSurface = surface.rectTransform;

            var layout = GetComponent<DeviceLayout>().Layout;
            if (screen.ViewerPays)
            {
                ShowPaymentTable(screen, floor, layout, scrollOffset);
                return;
            }
            var columns = _showingArrived ? screen.FloorOnArrival : screen.Floor;
            var height = tableArea.rect.height;
            var width = tableArea.rect.width;
            var rows = FloorColumn.RowsOf(columns, layout);
            var geometry = FloorGeometry.For(columns, rows, layout, width, height);
            if (layout == ScreenLayout.Portrait && columns.Count > 0 && geometry.Scale < PortraitFloorMinCardScale)
            {
                // Short portrait screens can fit five readable groups across one row.
                rows = new[] { columns };
                geometry = FloorGeometry.For(columns, rows, layout, width, height);
                if (geometry.Scale < PortraitFloorMinCardScale)
                {
                    // When even one row will not fit, keep its cards readable and scroll within the band.
                    width -= PortraitFloorScrollbarRoom;
                    var perRow = Mathf.Max(1, Mathf.FloorToInt((width - 2f * FloorPadding + FloorMinColumnGap)
                        / (CardWidth * PortraitFloorMinCardScale + FloorMinColumnGap)));
                    rows = Enumerable.Range(0, (columns.Count + perRow - 1) / perRow)
                        .Select(row => (IReadOnlyList<FloorColumn>)columns.Skip(row * perRow).Take(perRow).ToArray()).ToArray();
                    geometry = FloorGeometry.For(columns, rows, layout, width, height, PortraitFloorMinCardScale);
                    var contentHeight = geometry.RowTop(rows.Count - 1) + geometry.RowHeight + geometry.ReflectionRoom + FloorPadding;
                    floor = ScrollPortraitFloor(floor, width, height, contentHeight, floorScrollOffset, screen.Viewer);
                }
            }
            _floorContents = floor;
            _floorGeometry = geometry;
            _floorRows = rows;
            var index = 0;
            for (var r = 0; r < rows.Count; r++)
            {
                var row = rows[r];
                for (var c = 0; c < row.Count; c++)
                {
                    var column = row[c];
                    var centreX = width / 2f + (c - (row.Count - 1) / 2f) * geometry.Pitch;
                    var rect = ShowColumn(screen, floor, column, geometry, centreX, geometry.RowTop(r));
                    // What the hint says is true of the Floor once the received cards have landed, not before.
                    if (!column.IsUnassigned && (_showingArrived || screen.ReceivedCards.Count == 0)
                        && screen.WinningHint.Groups.Any(g => g.ColumnIndex == index)) MarkWinningColumn(rect, geometry);
                    _floorColumns.Add(rect);
                    index++;
                }
            }

        }

        private RectTransform ScrollPortraitFloor(RectTransform band, float width, float height, float contentHeight,
            float offset, PlayerId viewer)
        {
            var viewport = Ui.Panel("Own Holo Floor viewport", band, Color.clear);
            Ui.Place(viewport.rectTransform, 0f, 0f, width, height);
            viewport.gameObject.AddComponent<RectMask2D>();
            var contents = Ui.Place(Ui.Rect("Own Holo Floor contents", viewport.transform), 0f,
                -Mathf.Clamp(offset, 0f, Mathf.Max(0f, contentHeight - height)), width, contentHeight);
            var track = Ui.Panel("Own Holo Floor scrollbar", band, Tokens.Colors.SurfaceRaised);
            Ui.Place(track.rectTransform, width + 2f, 0f, 8f, height);
            var handle = Ui.Panel("Handle", track.transform, Tokens.Colors.Accent);
            Ui.Stretch(handle.rectTransform);
            var bar = track.gameObject.AddComponent<Scrollbar>();
            bar.handleRect = handle.rectTransform;
            bar.targetGraphic = handle;
            bar.direction = Scrollbar.Direction.BottomToTop;

            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport.rectTransform;
            scroll.content = contents;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 40f;
            scroll.verticalScrollbar = bar;
            _portraitFloorScroll = scroll;
            _portraitFloorViewer = viewer;
            return contents;
        }

        /// <summary>
        /// The least and the greatest step between the cards of a column, in card pixels. The Table laid out for a payment
        /// (<paramref name="revealingPlates"/>) steps by the reveal of a name plate on top; the Holo Floor by <see cref="FloorCardStep"/>.
        /// The least never exceeds the greatest.
        /// </summary>
        internal static (float Min, float Max) CardStepRange(bool revealingPlates)
        {
            var max = revealingPlates ? Mathf.Max(FloorCardStep, CardView.PlateOnTopReveal) : FloorCardStep;
            return (revealingPlates ? CardView.PlateOnTopReveal : FloorCardStep, max);
        }

        /// <summary>The sizes the columns are drawn at for one Holo Floor: every column shares one card scale, shrunk to fit.</summary>
        private readonly struct FloorGeometry
        {
            public readonly float Scale, FullScale, Step, Pitch, Gap, LabelHeight, RowHeight, Top, LabelGap, TaxLineHeight, ReflectionRoom;

            private FloorGeometry(float scale, float fullScale, float step, float pitch, float gap, float labelHeight, float rowHeight, float top,
                float labelGap, float taxLineHeight, float reflectionRoom)
            {
                ReflectionRoom = reflectionRoom;
                Scale = scale;
                FullScale = fullScale;
                Gap = gap;
                Step = step;
                Pitch = pitch;
                LabelHeight = labelHeight;
                RowHeight = rowHeight;
                Top = top;
                LabelGap = labelGap;
                TaxLineHeight = taxLineHeight;
            }

            /// <summary>
            /// How far a Complete System's glow reaches: <see cref="FloorRimReach"/> at the full card scale, smaller on smaller
            /// cards, and never past half the gap to the next column, so two glows side by side never meet.
            /// </summary>
            public float RimReach => Mathf.Min(FloorRimReach * Scale / FullScale, Gap / 2f);

            public float CardWidthScaled => CardWidth * Scale;
            public float CardHeightScaled => CardHeight * Scale;

            /// <summary>How far the cards in front of a hovered card slide down in the payment layout: a share of a card's height in this column's scale.</summary>
            public float AccordionShift => CardHeightScaled * PaymentAccordion.DropShare;

            /// <summary>Where the cards of a column start, below its header (the name line and, outside the payment layout, the TAX line).</summary>
            public float StackTop => LabelHeight + TaxLineHeight + LabelGap;

            /// <summary>The height of a column of <paramref name="slots"/> cards and outlines, label included.</summary>
            public float ColumnHeight(int slots) => StackTop + CardHeightScaled + Mathf.Max(0, slots - 1) * Step;

            public float RowTop(int row) => Top + row * (RowHeight + ReflectionRoom + FloorRowGap);

            public static int SlotsOf(FloorColumn column) => Mathf.Max(1, column.Stack.Count + column.Missing);

            public static FloorGeometry For(IReadOnlyList<FloorColumn> columns, IReadOnlyList<IReadOnlyList<FloorColumn>> rows,
                ScreenLayout layout, float width, float height, float minimumScale = 0f)
            {
                var portrait = layout == ScreenLayout.Portrait;
                return Build(portrait, Mathf.Max(1, rows.Count), rows.Count == 0 ? 1 : rows.Max(r => r.Count),
                    columns.Count == 0 ? 1 : columns.Max(SlotsOf), width, height,
                    portrait ? FloorCardScalePortrait : FloorCardScaleLandscape, minimumScale: minimumScale);
            }

            /// <summary>The sizes for the Table laid out under the Payment Ledger: <paramref name="columns"/> columns in the rows <see cref="PaymentTableGrid"/> makes.</summary>
            public static FloorGeometry ForPayment(ScreenLayout layout, int columns, int mostSlots, float width, float height, float minimumScale = 0f)
            {
                var portrait = layout == ScreenLayout.Portrait;
                var cell = PaymentTableGrid.CellOf(0, columns, layout);
                return Build(portrait, cell.Rows, cell.Columns, mostSlots, width, height,
                    portrait ? PaymentCardScalePortrait : PaymentCardScaleLandscape, ChosenLift, accordion: true, minimumScale: minimumScale);
            }

            private static FloorGeometry Build(bool portrait, int rowCount, int mostColumns, int mostSlots, float width, float height, float maxScale,
                float extraGap = 0f, bool accordion = false, float minimumScale = 0f)
            {
                var labelHeight = portrait ? FloorLabelHeightPortrait : FloorLabelHeightLandscape;

                // Under the Payment Ledger the reflection lies where the cards in front slide to, so it takes no room of its own.
                var reflectionRoom = accordion ? 0f : portrait ? 16f : FloorReflectionRoom;
                var rowHeight = (height - 2f * FloorPadding - rowCount * reflectionRoom - (rowCount - 1) * FloorRowGap) / rowCount;
                var labelGap = FloorLabelGap + extraGap;
                var taxLine = accordion ? 0f : TaxLineHeightFor(labelHeight) + FloorHeaderLineGap;
                var stackRoom = rowHeight - labelHeight - taxLine - labelGap;
                // With the accordion a column also has room below for the tail its cards slide to when the first is hovered:
                // the drop, a share of a card's height, below where the last card rests.
                var accordionTail = accordion && mostSlots > 1;
                var drop = accordionTail ? CardHeight * PaymentAccordion.ReservedShare : 0f;
                var cardExtent = CardHeight + drop + (mostSlots - 1) * CardView.PlateOnTopReveal;
                if (minimumScale > 0f) stackRoom = Mathf.Max(stackRoom, minimumScale * cardExtent);
                var byHeight = stackRoom / cardExtent;
                var byWidth = (width - 2f * FloorPadding - (mostColumns - 1) * FloorMinColumnGap) / (CardWidth * mostColumns);
                var scale = Mathf.Clamp(Mathf.Min(maxScale, byHeight, byWidth), FloorMinCardScale, maxScale);
                // A short portrait Floor must still reserve the header and reflection of both rows. Readability's
                // preferred minimum cannot force those columns outside the Floor. Payment keeps its existing minimum.
                if (!accordion) scale = Mathf.Max(Mathf.Min(scale, byHeight), Mathf.Max(FloorSmallestCardScale, minimumScale));


                // The cards spread as far as the room allows, never so close that a top strip hides.
                float step;
                if (mostSlots <= 1) step = 0f;
                else
                {
                    var range = CardStepRange(accordion);
                    step = Mathf.Clamp((stackRoom / scale - CardHeight - drop) / (mostSlots - 1), range.Min, range.Max) * scale;
                }
                // Columns stand a third of a card width apart; when they do not fit, the gap shrinks (down to its minimum)
                // before the cards do, which is why the scale above only reckons with the minimum gap.
                var columnWidth = CardWidth * scale;
                var gap = FloorColumnGapShare * columnWidth;
                // A header may reach over the room beside its column, so a lone column's does as well.
                if (accordion) gap = Mathf.Max(gap, PaymentColumnGapMax);
                if (mostColumns > 1)
                    gap = Mathf.Clamp((width - 2f * FloorPadding - mostColumns * columnWidth) / (mostColumns - 1), FloorMinColumnGap, gap);
                var pitch = columnWidth + gap;

                // The rows sit in the middle of the floor when they need less than all of it.
                var content = labelHeight + taxLine + labelGap + CardHeight * scale + (mostSlots - 1) * step + drop * scale;
                var used = rowCount * (content + reflectionRoom) + (rowCount - 1) * FloorRowGap;
                var top = Mathf.Max(FloorPadding, (height - used) / 2f);
                return new FloorGeometry(scale, maxScale, step, pitch, gap, labelHeight, content, top, labelGap, taxLine, reflectionRoom);
            }
        }

        /// <summary>What stands above the column of the Planet Group that wins the game.</summary>
        public const string WinHintText = "1 Planet to win";

        /// <summary>The missing Planet's outline: its lowest opacity while pulsing.</summary>
        private const float WinOutlineLowAlpha = 0.3f;

        /// <summary>The "1 Planet to win" label's lowest opacity while pulsing, its size and the gap between it and the column's label.</summary>
        private const float WinLabelLowAlpha = 0.55f, WinLabelWidth = 160f, WinLabelHeight = 18f, WinLabelGap = 2f;

        /// <summary>
        /// The Winning Hint on a column: its first missing Planet's outline pulses and "1 Planet to win" stands above its
        /// label. Both hold still under Reduce Motion (<see cref="HintPulse"/>).
        /// </summary>
        private void MarkWinningColumn(RectTransform column, FloorGeometry geometry)
        {
            var outline = column.Find("Missing") as RectTransform;
            if (outline != null)
            {
                outline.name = "Winning outline";
                outline.gameObject.AddComponent<HintPulse>().Configure(WinOutlineLowAlpha);
            }
            var text = Ui.Text("Win hint", column, boldFont, Tokens.Type.Caption, Tokens.Colors.Accent, TextAlignmentOptions.Center, WinHintText);
            text.fontStyle = FontStyles.UpperCase;
            text.raycastTarget = false;
            // As tall as its text, so the larger type stands wholly above the column's label instead of spilling onto it.
            var height = Mathf.Max(WinLabelHeight, text.GetPreferredValues(WinHintText, WinLabelWidth, Mathf.Infinity).y);
            Ui.Place(text.rectTransform, (column.rect.width - WinLabelWidth) / 2f, -height - WinLabelGap, WinLabelWidth, height);
            text.gameObject.AddComponent<HintPulse>().Configure(WinLabelLowAlpha);
        }

        /// <summary>
        /// One column: its standing label (the Star System's name in its colour and "held / size", with a
        /// colour pill when complete), its cards stacked so each card's top strip shows and the last shows in full, a faint
        /// outline for each missing Planet, its live Tax below the stack, and a breathing rim with a sheen when complete.
        /// Centred on <paramref name="centreX"/>. The payment layout leaves out missing outlines and Tax.
        /// </summary>
        private RectTransform ShowColumn(ScreenModel screen, RectTransform floor, FloorColumn column, FloorGeometry geometry, float centreX, float top,
            bool paying = false)
        {
            var unassigned = column.IsUnassigned;
            var system = column.System;
            var colour = unassigned ? Tokens.Colors.TextMuted : CardPalette.SystemColour(system.Value);
            // Laid out under the Payment Ledger a column shows the cards it holds and nothing missing.
            var slots = paying ? Mathf.Max(1, column.Stack.Count) : FloorGeometry.SlotsOf(column);
            var width = geometry.CardWidthScaled;
            var stackHeight = geometry.ColumnHeight(slots);
            var height = stackHeight;

            var back = Ui.Panel(unassigned ? "Column Unassigned" : $"Column {system}", floor, Color.clear, roundedSprite);
            var rect = back.rectTransform;
            Ui.Place(rect, centreX - width / 2f, top, width, height);
            back.raycastTarget = true;

            RectTransform rim = null;
            if (column.IsComplete)
            {
                rim = ShowCompleteFrame(rect, colour, 0f, width, stackHeight - geometry.StackTop, geometry.RimReach, geometry.StackTop);
            }

            ShowColumnLabel(screen, rect, column, colour, geometry, withTax: !paying && !unassigned);

            // Its faint reflection in the glass, just under the last card or outline.
            var reflection = Ui.Panel("Reflection", rect, CardPalette.WithAlpha(colour, FloorReflectionOpacity), Surfaces.Reflection);
            reflection.type = Image.Type.Simple;
            reflection.raycastTarget = false;
            Ui.Place(reflection.rectTransform, 0f, height, width, paying ? FloorReflectionRoom : geometry.ReflectionRoom);

            if (paying)
            {
                // Paying, touching the column does nothing: its cards are picked one by one.
                back.raycastTarget = false;
                ShowPaymentCards(screen, rect, column.Stack, geometry,
                    card => unassigned ? CardPlacement.Unassigned : CardPlacement.In(column.Group, card));
                if (rim != null) rim.SetAsLastSibling();
                RegisterColumn(screen, column, rect);
                return rect;
            }

            // What touching it does: choose its Star System while one is asked for, otherwise do nothing.
            Action chosen = null;
            if (!unassigned && screen.SelectableSystems.Contains(system.Value)) chosen = () => SystemChosen?.Invoke(system.Value);
            else if (unassigned && screen.CanSelectUnassigned) chosen = () => UnassignedChosen?.Invoke();
            // Cards that can merely be moved (the idle state) do not tint their column: with nothing held and nothing asked, no column is lit.
            var asking = screen.Panel != DecisionPanel.None || ChoosingCards(screen);
            var holdsChoices = asking && column.Stack.Any(c => screen.SelectableCards.Contains(c.InstanceId) || IsTarget(screen, c.InstanceId));
            var choosing = screen.SelectableSystems.Count > 0 || screen.CanSelectUnassigned;
            Action touched;
            if (chosen != null)
            {
                _playControls.Add(rect);
                Highlight(back.gameObject, 3f, Tokens.Colors.Accent);
                back.GetComponent<Outline>().useGraphicAlpha = false;
                back.color = CardPalette.WithAlpha(Tokens.Colors.Accent, 0.12f);
                touched = chosen;
            }
            else
            {
                if (choosing || (ChoosingCards(screen) && !holdsChoices)) Dim(back.gameObject);
                if (holdsChoices)
                {
                    back.color = CardPalette.WithAlpha(Tokens.Colors.Accent, 0.08f);
                    Highlight(back.gameObject, 3f, Tokens.Colors.Accent);
                    back.GetComponent<Outline>().useGraphicAlpha = false;
                }
                touched = null;
            }
            if (touched != null) Clickable(back, touched);
            else back.raycastTarget = false;
            var cards = column.Stack;
            for (var c = 0; c < cards.Count; c++)
            {
                var card = cards[c];
                var view = AddCard(rect, card, 0f, geometry.StackTop + c * geometry.Step, geometry.Scale,
                    ClickFor(screen, card) ?? touched, unassigned ? CardPlacement.Unassigned : CardPlacement.In(column.Group, card),
                    plateOnTop: true);
                if (IsPortrait) view.SetFloorNameFont(boldFont);
                MarkTableCard(screen, view, card);
            }
            for (var m = 0; m < column.Missing; m++)
            {
                // Only the exposed tail is drawn. Keep the full dashed card inside a clip so its
                // corners and dash spacing stay unchanged, without a border crossing the last card.
                var outline = Ui.Panel("Missing", rect, Color.clear);
                outline.raycastTarget = false;
                var bottom = geometry.StackTop + (cards.Count + m - 1) * geometry.Step + geometry.CardHeightScaled;
                // A small inset avoids a shared edge rounding across the card in canvas space.
                const float inset = 0.1f;
                Ui.Place(outline.rectTransform, 0f, bottom + inset, width, geometry.Step - inset);
                outline.gameObject.AddComponent<RectMask2D>();
                var dashes = Ui.Panel("Dashes", outline.transform, CardPalette.WithAlpha(colour, 0.45f), Surfaces.DashedCardOutline);
                dashes.raycastTarget = false;
                Ui.Place(dashes.rectTransform, 0f, geometry.Step - inset - geometry.CardHeightScaled, width, geometry.CardHeightScaled);
                outline.transform.SetSiblingIndex(0);
            }

            // The sheen crosses the cards, so the frame goes on top of them.
            if (rim != null) rim.SetAsLastSibling();
            HoldColumnParts(screen, rect, column);
            RegisterColumn(screen, column, rect);
            return rect;
        }

        /// <summary>
        /// The landing ghost of <paramref name="zone"/> for <see cref="DropLights"/>, drawn under <paramref name="parent"/> (the
        /// zone's highlight, which lies on the zone's area): a new Planet Group's spot for the Table, the next empty slot of the
        /// column for a Planet Group. Null for any other zone, which lights as it always did.
        /// </summary>
        private RectTransform LandingGhostOf(DropZone zone, Transform parent)
        {
            if (_screen == null || _floor == null || _screen.ViewerPays) return null;
            switch (zone.Kind)
            {
                case DropZoneKind.Table: return NewGroupGhost(parent);
                case DropZoneKind.PlanetGroup: return GroupSlotGhost(zone, parent);
                default: return null;
            }
        }

        /// <summary>
        /// Where a new Planet Group would start: beside the last column in its row, on the floor, at the height of the cards.
        /// When that row is full the group starts the next row, in its first slot, which stands in the middle like any column
        /// alone in its row; the ghost then lies below the cards, never over one.
        /// </summary>
        private RectTransform NewGroupGhost(Transform parent)
        {
            var width = _floorContents.rect.width;
            var height = _floorContents.rect.height;
            var geometry = _floorGeometry;
            var rows = _floorRows;
            var row = Mathf.Max(0, rows.Count - 1);
            var inRow = rows.Count == 0 ? 0 : rows[row].Count;
            var cardWidth = geometry.CardWidthScaled;
            // Columns stand a pitch apart around the middle: the next one lies half a pitch past where the row now ends.
            var centreX = width / 2f + (inRow == 0 ? 0f : (inRow + 1) / 2f * geometry.Pitch);
            var rowIsFull = centreX + cardWidth / 2f > width - FloorPadding;
            if (rowIsFull)
            {
                row = rows.Count;
                centreX = width / 2f;
            }
            var left = Mathf.Clamp(centreX - cardWidth / 2f, FloorPadding, Mathf.Max(FloorPadding, width - FloorPadding - cardWidth));
            var top = geometry.RowTop(row) + geometry.StackTop;
            top = Mathf.Min(top, Mathf.Max(FloorPadding, height - FloorPadding - geometry.CardHeightScaled));
            if (_portraitFloorScroll != null)
            {
                // The highlight stretches to the surface after this call. Translate from the scrolling contents to that surface.
                top -= _portraitFloorScroll.content.anchoredPosition.y;
                parent.gameObject.AddComponent<RectMask2D>();
            }
            return LandingGhost.Build(parent, left, top, cardWidth, geometry.CardHeightScaled,
                Tokens.Colors.Accent, "New group", boldFont, roundedSprite);
        }

        /// <summary>
        /// The ghost of the next card of a Planet Group, in its Star System's colour. It lies in the column where the next
        /// card would lie, so only the part below the last card shows: the clip starts at that card's bottom edge.
        /// </summary>
        private RectTransform GroupSlotGhost(DropZone zone, Transform parent)
        {
            var column = _screen.Floor.FirstOrDefault(c => !c.IsUnassigned && c.System.Value == zone.System && c.ZoneIndex == zone.GroupIndex);
            if (column == null) return null;
            var geometry = _floorGeometry;
            var step = geometry.Step > 0f ? geometry.Step : CardView.PlateOnTopReveal * geometry.Scale;
            var width = geometry.CardWidthScaled;
            var height = geometry.CardHeightScaled;
            var cards = Mathf.Max(1, column.Stack.Count);
            var slotTop = geometry.StackTop + cards * step;
            var lastBottom = geometry.StackTop + (cards - 1) * step + height;

            // Room beside and below the card for its glow; the clip never shows anything above the last card's bottom edge.
            var side = 0.2f * width;
            var clip = Ui.Rect("Landing ghost slot", parent, typeof(RectMask2D));
            Ui.Place(clip, -side, lastBottom, width + 2f * side, slotTop + height + 0.3f * width - lastBottom);
            var ghost = LandingGhost.Build(clip, side, slotTop - lastBottom, width, height, CardPalette.SystemColour(zone.System), null,
                boldFont, roundedSprite);
            return ghost;
        }

        /// <summary>The Drop Zones of the column, for dragging a card onto it, and where its Planet Group is drawn.</summary>
        private void RegisterColumn(ScreenModel screen, FloorColumn column, RectTransform rect)
        {
            if (column.IsUnassigned)
            {
                _unassignedDropArea = rect;
                RememberPlanetGroup(screen.Viewer, null, 0, rect);
                return;
            }
            var system = column.System.Value;
            RememberGroupArea(screen.Viewer, column.Group, rect);
            RememberPlanetGroup(screen.Viewer, system, column.ZoneIndex, rect, column.Group.Cards);
            _groupDropAreas[DropZone.OfPlanetGroup(system, column.ZoneIndex)] = rect;
        }

        /// <summary>
        /// The standing header over a column, centred on it and allowed the column's pitch less the least gap between two headers.
        /// Its name line: a colour pill when complete, the Star System's name in its colour and "held / size"; the Unassigned
        /// Rogue Planets' column reads "Unassigned". Under it (outside the payment layout) the TAX line: the group's live Tax,
        /// Add-ons included, in gold, a colour pill when complete. Both lines shrink together when the room is too narrow;
        /// below <see cref="FloorMinHeaderScale"/> the name is cut with "…" instead.
        /// </summary>
        private void ShowColumnLabel(ScreenModel screen, RectTransform column, FloorColumn data, Color colour, FloorGeometry geometry, bool withTax)
        {
            var height = geometry.LabelHeight;
            var size = Tokens.Type.Interface(height * FloorNameTypeShare);
            var label = data.IsComplete ? CompleteLabelPill("Label", column, colour) : Ui.Rect("Label", column);
            var parts = new List<(TMP_Text Text, float Width)>();

            var name = data.IsUnassigned ? "Unassigned" : StarSystems.Get(data.System.Value).Name + (data.Number != null ? $" #{data.Number}" : "");
            // Written in capitals rather than styled so, as its width is measured from the text itself, nothing overflows.
            name = name.ToUpperInvariant();
            var nameText = Ui.Text("System", label, headingFont, size, data.IsComplete ? Tokens.Colors.Background : colour, TextAlignmentOptions.Center, name);
            parts.Add((nameText, nameText.GetPreferredValues(nameText.text).x));
            if (!data.IsUnassigned)
            {
                var held = Ui.Text("Held", label, boldFont, size, data.IsComplete ? Tokens.Colors.Background : Tokens.Colors.Text, TextAlignmentOptions.Center, $"{data.Planets}/{data.Size}");
                parts.Add((held, held.GetPreferredValues(held.text).x));
            }
            // Each part is as wide as its text: none is cut short, even when the Cut Gem makes a line taller than its font.
            foreach (var (text, _) in parts)
            {
                text.raycastTarget = false;
                text.overflowMode = TextOverflowModes.Overflow;
            }

            var padding = data.IsComplete ? FloorTaxPillPadding : 0f;
            var total = parts.Sum(p => p.Width) + (parts.Count - 1) * FloorLabelSpacing + 2f * padding;

            RectTransform taxPill = null;
            TMP_Text taxText = null;
            var taxWidth = 0f;
            if (withTax)
            {
                taxPill = CreateTaxLine(screen, column, data, geometry, out taxText);
                taxWidth = taxText.GetPreferredValues(taxText.text).x + 2f * FloorTaxPillPadding;
            }

            // The Unassigned column's label stays inside its column; the others may use the pitch beside it.
            var room = data.IsUnassigned ? column.rect.width - 2f * FloorLabelSpacing : Mathf.Max(column.rect.width, geometry.Pitch - FloorMinColumnGap);
            // The fit is checked on the wider of the two lines, and both lines take the same size.
            var widest = Mathf.Max(total, taxWidth);
            var shrink = widest > room ? Mathf.Max(room / widest, FloorMinHeaderScale) : 1f;
            var available = room / shrink;
            if (total > available)
            {
                // Even at the smallest size the name does not fit: it is cut with "…" and the rest of the line keeps its width.
                parts[0] = (nameText, Mathf.Max(0f, parts[0].Width - (total - available)));
                nameText.overflowMode = TextOverflowModes.Ellipsis;
                total = available;
            }
            if (taxText != null && taxWidth > available)
            {
                taxText.overflowMode = TextOverflowModes.Ellipsis;
                taxWidth = available;
            }

            var x = padding;
            foreach (var part in parts)
            {
                Ui.Place(part.Text.rectTransform, x, 0f, part.Width, height);
                x += part.Width + FloorLabelSpacing;
            }
            Ui.Place(label, (column.rect.width - total * shrink) / 2f, 0f, total, height);
            label.localScale = new Vector3(shrink, shrink, 1f);
            if (data.IsComplete)
                foreach (var part in parts)
                    Ui.CentrePillText(part.Text, label);

            if (taxPill == null) return;
            var lineHeight = TaxLineHeightFor(height);
            Ui.Place(taxPill, (column.rect.width - taxWidth * shrink) / 2f, (height + FloorHeaderLineGap) * shrink, taxWidth, lineHeight);
            taxPill.localScale = new Vector3(shrink, shrink, 1f);
            Ui.Stretch(taxText.rectTransform);
            Ui.CentrePillText(taxText, taxPill);
        }

        private static float TaxLineHeightFor(float labelHeight) => labelHeight * FloorTaxLineShare;

        /// <summary>The group's live Tax line, including Add-ons: gold text in an outlined pill, or a Star System colour fill when complete.</summary>
        private RectTransform CreateTaxLine(ScreenModel screen, RectTransform column, FloorColumn data, FloorGeometry geometry, out TMP_Text text)
        {
            var gold = CardPalette.Crystal;
            var colour = CardPalette.SystemColour(data.System.Value);
            var pill = Ui.Panel("Tax", column, data.IsComplete ? colour : Color.Lerp(Tokens.Colors.Background, gold, 0.1f), roundedSprite);
            pill.raycastTarget = false;
            pill.pixelsPerUnitMultiplier = Tokens.Radius.Control;
            if (!data.IsComplete)
            {
                var border = Ui.Panel("Outline", pill.transform, gold, roundedSprite);
                border.type = Image.Type.Sliced;
                border.fillCenter = false;
                border.pixelsPerUnitMultiplier = Tokens.Radius.Control;
                border.raycastTarget = false;
                Ui.Stretch(border.rectTransform);
            }
            text = Ui.Text("Amount", pill.transform, boldFont, Tokens.Type.Interface(geometry.LabelHeight * FloorNameTypeShare * FloorTaxLineShare / FloorTaxTypeFill),
                data.IsComplete ? Tokens.Colors.Background : gold, TextAlignmentOptions.Center, "TAX " + Crystals.Format(data.Tax));
            text.raycastTarget = false;
            text.overflowMode = TextOverflowModes.Overflow;
            RememberTaxLabel(screen.Viewer, data.System.Value, data.ZoneIndex, text, text.text, amount => "TAX " + Crystals.Format(amount));
            return pill.rectTransform;
        }

        /// <summary>The shared Complete System label: a Star System colour fill behind dark text.</summary>
        private RectTransform CompleteLabelPill(string name, Transform parent, Color colour)
        {
            var pill = Ui.Panel(name, parent, colour, roundedSprite);
            pill.pixelsPerUnitMultiplier = Tokens.Radius.Panel;
            pill.raycastTarget = false;
            return pill.rectTransform;
        }

        /// <summary>
        /// How a card on the viewer's Table shows the play being made: picked to give, selected or a target to pick,
        /// dimmed while other cards are chosen, or marked for payment; a Wildcard Planet that can move can be dragged.
        /// </summary>
        private void MarkTableCard(ScreenModel screen, CardView view, Card card)
        {
            var id = card.InstanceId;
            if (screen.TargetedCards.Contains(id))
            {
                Highlight(view.gameObject, 8f, CardPalette.Action);
                Tag(view.transform, "GIVE");
            }
            else if (screen.SelectedCard == id || screen.HighlightedCards.Contains(id)) Highlight(view.gameObject, 8f, Tokens.Colors.Accent);
            else if (ChoosingCards(screen)) Dim(view.gameObject);
            else MarkForPayment(screen, view, card);
            if (screen.Panel != DecisionPanel.Payment && screen.DropZones.ContainsKey(id)) EnableAssetDrag(screen, view, card);
        }

    }
}
