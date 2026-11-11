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
    /// the Drop Zone that starts a new Planet Group) with the Planet Groups lying face up on it as columns of cards, each under a standing label, and the popover
    /// of the column that is open. Draws what <see cref="ScreenModel.Floor"/> and <see cref="ScreenModel.FloorRows"/> state.
    /// </summary>
    public sealed partial class ScreenRenderer
    {
        /// <summary>The largest scale a floor card is drawn at; columns shrink below it to fit the floor.</summary>
        private const float FloorCardScaleLandscape = 0.55f * 1.3f;
        private const float FloorCardScalePortrait = 0.5f * 1.3f;

        /// <summary>The smallest scale a floor card shrinks to, so a crowded floor stays readable rather than vanishing.</summary>
        private const float FloorMinCardScale = 0.2f;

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

        /// <summary>A column's reflection: its height (every row keeps this room below its columns) and its opacity.</summary>
        private const float FloorReflectionRoom = 26f, FloorReflectionOpacity = 0.16f;

        private const float FloorLabelSpacing = 6f;
        private const float FloorTaxPillPadding = 8f;

        private const float PopoverCardColumn = CardWidth * TableCardScale;
        private const float PopoverLadderWidth = 190f;
        private const float PopoverPadding = Tokens.Space.M;
        private const float PopoverMaxCardsHeight = 330f;
        private const float PopoverRow = 26f;
        private const float PopoverGap = Tokens.Space.S;

        /// <summary>The column whose popover is open: its Star System (-1 for the Unassigned Rogue Planets) and its Drop Zone index.</summary>
        private (int System, int Zone)? _openColumn;

        private readonly List<RectTransform> _floorColumns = new List<RectTransform>();
        private RectTransform _floorPopover;
        private RectTransform _floor;
        private RectTransform _floorSurface;

        /// <summary>The Holo Floor (its surface and columns), or null before the first draw.</summary>
        public RectTransform HoloFloor => _floor;

        /// <summary>The columns of the Holo Floor as last drawn, in the order of <see cref="ScreenModel.Floor"/>.</summary>
        public IReadOnlyList<RectTransform> FloorColumns => _floorColumns;

        /// <summary>The open column's popover, or null while none is open.</summary>
        public RectTransform FloorPopover => _floorPopover;

        /// <summary>Whether the Floor and Vault are being drawn as they are once the cards a Payment Ledger holds for the viewer have landed.</summary>
        private bool _showingArrived;

        /// <summary>For each received card whose column is drawn with its parts held back, the group of those parts.</summary>
        private readonly Dictionary<int, CanvasGroup> _heldColumnParts = new Dictionary<int, CanvasGroup>();

        /// <summary>Names of the parts of a column that come with its cards: they wait for a received card to land.</summary>
        private static readonly string[] ColumnPartNames = { "Complete frame", "Label", "Reflection", "Missing" };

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

        private static (int, int) KeyOf(FloorColumn column) => (column.System.HasValue ? (int)column.System.Value : -1, column.ZoneIndex);

        /// <summary>Opens the popover of <paramref name="column"/>, or closes it when it is the open one.</summary>
        private void ToggleColumn(FloorColumn column)
        {
            var key = KeyOf(column);
            _openColumn = _openColumn.HasValue && _openColumn.Value == key ? null : ((int, int)?)key;
            if (_screen != null && _screen.View != null) ShowFloor(_screen);
        }

        /// <summary>
        /// Closes the open popover when a click lands anywhere but on it or on a column (a column's own touch opens or
        /// closes its popover). Only the popover is taken down, so the click goes on to whatever lies under it.
        /// </summary>
        public void CloseFloorPopoverOutside(Vector2 position)
        {
            if (_floorPopover == null || zoom.IsOpen || EventSystem.current == null) return;
            _pointerHits.Clear();
            EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = position }, _pointerHits);
            if (_pointerHits.Count > 0)
            {
                var hit = _pointerHits[0].gameObject.transform;
                if (hit.IsChildOf(_floorPopover) || _floorColumns.Any(column => column != null && hit.IsChildOf(column))) return;
            }
            _openColumn = null;
            ForgetCardsOf(_floorPopover);
            _floorPopover.gameObject.SetActive(false);
            Destroy(_floorPopover.gameObject);
            _floorPopover = null;
        }

        /// <summary>The cards drawn under <paramref name="root"/> are no longer on screen.</summary>
        private void ForgetCardsOf(RectTransform root) => _pool.ParkWithin(root, null, ForgetParked);

        private void ShowFloor(ScreenModel screen)
        {
            // While a choice asks for an opponent's card, the viewer's own floor dims.
            var dim = tableArea.GetComponent<CanvasGroup>();
            if (dim == null) dim = tableArea.gameObject.AddComponent<CanvasGroup>();
            dim.alpha = screen.ChoiceSide == CardChoiceSide.Opponent ? 0.45f : 1f;
            ClearArea(tableArea);
            _floorColumns.Clear();
            _floorPopover = null;
            _paymentVaultColumn = null;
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
                ShowPaymentTable(screen, floor, layout);
                return;
            }
            var geometry = FloorGeometry.For(screen, layout, tableArea.rect.width, tableArea.rect.height, _showingArrived);
            var rows = _showingArrived ? screen.FloorRowsOnArrival(layout) : screen.FloorRows(layout);
            var index = 0;
            FloorColumn open = null;
            RectTransform openRect = null;
            for (var r = 0; r < rows.Count; r++)
            {
                var row = rows[r];
                for (var c = 0; c < row.Count; c++)
                {
                    var column = row[c];
                    var centreX = tableArea.rect.width / 2f + (c - (row.Count - 1) / 2f) * geometry.Pitch;
                    var rect = ShowColumn(screen, floor, column, geometry, centreX, geometry.RowTop(r));
                    // What the hint says is true of the Floor once the received cards have landed, not before.
                    if (!column.IsUnassigned && (_showingArrived || screen.ReceivedCards.Count == 0)
                        && screen.WinningHint.Groups.Any(g => g.ColumnIndex == index)) MarkWinningColumn(rect, geometry);
                    _floorColumns.Add(rect);
                    if (_openColumn.HasValue && KeyOf(column) == _openColumn.Value)
                    {
                        open = column;
                        openRect = rect;
                    }
                    index++;
                }
            }

            if (open == null)
            {
                _openColumn = null;
                return;
            }
            ShowPopover(screen, open, openRect);
        }

        /// <summary>The sizes the columns are drawn at for one Holo Floor: every column shares one card scale, shrunk to fit.</summary>
        private readonly struct FloorGeometry
        {
            public readonly float Scale, Step, Pitch, LabelHeight, RowHeight, Top, LabelGap;

            private FloorGeometry(float scale, float step, float pitch, float labelHeight, float rowHeight, float top, float labelGap)
            {
                Scale = scale;
                Step = step;
                Pitch = pitch;
                LabelHeight = labelHeight;
                RowHeight = rowHeight;
                Top = top;
                LabelGap = labelGap;
            }

            public float CardWidthScaled => CardWidth * Scale;
            public float CardHeightScaled => CardHeight * Scale;

            /// <summary>How far the cards in front of a hovered card slide down in the payment layout: what a hovered (grown) card covers of them.</summary>
            public float AccordionShift => CardHeightScaled * CardJuice.HoverScale - Step;

            /// <summary>Where the cards of a column start, below its label.</summary>
            public float StackTop => LabelHeight + LabelGap;

            /// <summary>The height of a column of <paramref name="slots"/> cards and outlines, label included.</summary>
            public float ColumnHeight(int slots) => StackTop + CardHeightScaled + Mathf.Max(0, slots - 1) * Step;

            public float RowTop(int row) => Top + row * (RowHeight + FloorReflectionRoom + FloorRowGap);

            public static int SlotsOf(FloorColumn column) => Mathf.Max(1, column.Stack.Count + column.Missing);

            public static FloorGeometry For(ScreenModel screen, ScreenLayout layout, float width, float height, bool onArrival = false)
            {
                var portrait = layout == ScreenLayout.Portrait;
                var floor = onArrival ? screen.FloorOnArrival : screen.Floor;
                var rows = onArrival ? screen.FloorRowsOnArrival(layout) : screen.FloorRows(layout);
                return Build(portrait, Mathf.Max(1, rows.Count), rows.Count == 0 ? 1 : rows.Max(r => r.Count),
                    floor.Count == 0 ? 1 : floor.Max(SlotsOf), width, height,
                    portrait ? FloorCardScalePortrait : FloorCardScaleLandscape);
            }

            /// <summary>The sizes for the Table laid out under the Payment Ledger: <paramref name="columns"/> columns in the rows <see cref="PaymentTableGrid"/> makes.</summary>
            public static FloorGeometry ForPayment(ScreenLayout layout, int columns, int mostSlots, float width, float height)
            {
                var portrait = layout == ScreenLayout.Portrait;
                var cell = PaymentTableGrid.CellOf(0, columns, layout);
                return Build(portrait, cell.Rows, cell.Columns, mostSlots, width, height,
                    portrait ? PaymentCardScalePortrait : PaymentCardScaleLandscape, ChosenLift, accordion: true);
            }

            private static FloorGeometry Build(bool portrait, int rowCount, int mostColumns, int mostSlots, float width, float height, float maxScale,
                float extraGap = 0f, bool accordion = false)
            {
                var labelHeight = portrait ? FloorLabelHeightPortrait : FloorLabelHeightLandscape;

                var rowHeight = (height - 2f * FloorPadding - rowCount * FloorReflectionRoom - (rowCount - 1) * FloorRowGap) / rowCount;
                var labelGap = FloorLabelGap + extraGap;
                var stackRoom = rowHeight - labelHeight - labelGap;
                // With the accordion a column also has room for the tail its last cards slide to when the first is hovered:
                // a hovered card (grown) and a whole card, and the strips between.
                var accordionTail = accordion && mostSlots > 1;
                var hovered = CardHeight * CardJuice.HoverScale;
                var byHeight = accordionTail
                    ? stackRoom / (CardHeight + hovered + (mostSlots - 2) * CardView.PlateOnTopReveal)
                    : stackRoom / (CardHeight + (mostSlots - 1) * CardView.PlateOnTopReveal);
                var byWidth = (width - 2f * FloorPadding - (mostColumns - 1) * FloorMinColumnGap) / (CardWidth * mostColumns);
                var scale = Mathf.Clamp(Mathf.Min(maxScale, byHeight, byWidth), FloorMinCardScale, maxScale);

                // The cards spread as far as the room allows, never so close that a top strip hides.
                float step;
                if (mostSlots <= 1) step = 0f;
                else if (accordionTail)
                    step = (mostSlots == 2 ? FloorCardStep
                        : Mathf.Clamp((stackRoom / scale - CardHeight - hovered) / (mostSlots - 2), CardView.PlateOnTopReveal, FloorCardStep)) * scale;
                else step = Mathf.Clamp((stackRoom / scale - CardHeight) / (mostSlots - 1), CardView.PlateOnTopReveal, FloorCardStep) * scale;
                // Columns stand a third of a card width apart; when they do not fit, the gap shrinks (down to its minimum)
                // before the cards do, which is why the scale above only reckons with the minimum gap.
                var columnWidth = CardWidth * scale;
                var gap = FloorColumnGapShare * columnWidth;
                if (mostColumns > 1)
                    gap = Mathf.Clamp((width - 2f * FloorPadding - mostColumns * columnWidth) / (mostColumns - 1), FloorMinColumnGap, gap);
                var pitch = columnWidth + gap;

                // The rows sit in the middle of the floor when they need less than all of it.
                var content = labelHeight + labelGap + CardHeight * scale + (mostSlots - 1) * step
                    + (accordionTail ? hovered * scale - step : 0f);
                var used = rowCount * (content + FloorReflectionRoom) + (rowCount - 1) * FloorRowGap;
                var top = Mathf.Max(FloorPadding, (height - used) / 2f);
                return new FloorGeometry(scale, step, pitch, labelHeight, content, top, labelGap);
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
        /// One column: its standing label (the Star System's name in its colour, "held / size" and the Tax pill, with a
        /// colour pill when complete), its cards stacked so each card's top strip shows and the last shows in full, a faint
        /// outline for each missing Planet, and a breathing rim with a sheen when complete. Centred on <paramref name="centreX"/>.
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
            var height = geometry.ColumnHeight(slots);

            var back = Ui.Panel(unassigned ? "Column Unassigned" : $"Column {system}", floor, Color.clear, roundedSprite);
            var rect = back.rectTransform;
            Ui.Place(rect, centreX - width / 2f, top, width, height);
            back.raycastTarget = true;

            RectTransform rim = null;
            if (column.IsComplete)
            {
                rim = ShowCompleteFrame(rect, colour, 0f, width, height - geometry.StackTop,
                    geometry.StackTop, geometry.Scale / MiniatureScale);
            }

            ShowColumnLabel(screen, rect, column, colour, geometry, withTax: !paying);

            // Its faint reflection in the glass, just under the last card or outline.
            var reflection = Ui.Panel("Reflection", rect, CardPalette.WithAlpha(colour, FloorReflectionOpacity), Surfaces.Reflection);
            reflection.type = Image.Type.Simple;
            reflection.raycastTarget = false;
            Ui.Place(reflection.rectTransform, 0f, height, width, FloorReflectionRoom);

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

            // What touching it does: choose its Star System while one is asked for, else open its popover.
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
                touched = () => ToggleColumn(column);
            }
            Clickable(back, touched);
            if (_openColumn.HasValue && KeyOf(column) == _openColumn.Value)
                back.color = CardPalette.WithAlpha(Tokens.Colors.SurfaceRaised, 0.55f);

            var cards = column.Stack;
            for (var c = 0; c < cards.Count; c++)
            {
                var card = cards[c];
                var view = AddCard(rect, card, 0f, geometry.StackTop + c * geometry.Step, geometry.Scale,
                    ClickFor(screen, card) ?? touched, unassigned ? CardPlacement.Unassigned : CardPlacement.In(column.Group, card),
                    plateOnTop: true);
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
            var layout = GetComponent<DeviceLayout>().Layout;
            var width = tableArea.rect.width;
            var height = tableArea.rect.height;
            var geometry = FloorGeometry.For(_screen, layout, width, height);
            var rows = _screen.FloorRows(layout);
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
            var layout = GetComponent<DeviceLayout>().Layout;
            var geometry = FloorGeometry.For(_screen, layout, tableArea.rect.width, tableArea.rect.height);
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
        /// The standing label over a column, centred on it and allowed the column's pitch: a colour pill when complete, the
        /// Star System's name in its colour, "held / size", with Tax only for a Complete System carrying Add-ons; the Unassigned Rogue Planets' column reads
        /// "Unassigned". Shrinks as a whole when the pitch is too narrow for it.
        /// </summary>
        private void ShowColumnLabel(ScreenModel screen, RectTransform column, FloorColumn data, Color colour, FloorGeometry geometry,
            bool withTax = true)
        {
            var height = geometry.LabelHeight;
            var size = Tokens.Type.Interface(height * 0.62f);
            var label = data.IsComplete ? CompleteLabelPill("Label", column, colour) : Ui.Rect("Label", column);
            var parts = new List<(RectTransform Rect, float Width)>();

            var name = data.IsUnassigned ? "Unassigned" : StarSystems.Get(data.System.Value).Name + (data.Number != null ? $" #{data.Number}" : "");
            // Written in capitals rather than styled so, as its width is measured from the text itself, nothing overflows.
            name = name.ToUpperInvariant();
            var nameText = Ui.Text("System", label, headingFont, size, data.IsComplete ? Tokens.Colors.Background : colour, TextAlignmentOptions.Center, name);
            parts.Add((nameText.rectTransform, nameText.GetPreferredValues(nameText.text).x));
            if (!data.IsUnassigned)
            {
                var held = Ui.Text("Held", label, boldFont, size, data.IsComplete ? Tokens.Colors.Background : Tokens.Colors.Text, TextAlignmentOptions.Center, $"{data.Planets}/{data.Size}");
                parts.Add((held.rectTransform, held.GetPreferredValues(held.text).x));
            }
            if (data.IsComplete && data.HasAddOns && withTax)
            {
                var pill = Ui.Panel("Tax", label, data.IsComplete ? Color.clear : Tokens.Colors.SurfaceRaised, roundedSprite);
                pill.pixelsPerUnitMultiplier = Tokens.Radius.Control;
                pill.raycastTarget = false;
                if (!data.IsComplete) Highlight(pill.gameObject, 1f, CardPalette.WithAlpha(CardPalette.Crystal, 0.6f));
                var tax = Ui.Text("Amount", pill.transform, boldFont, size, data.IsComplete ? Tokens.Colors.Background : CardPalette.Crystal, TextAlignmentOptions.Center, Crystals.Format(data.Tax));
                Ui.Stretch(tax.rectTransform);
                parts.Add((pill.rectTransform, tax.GetPreferredValues(tax.text).x + 2f * FloorTaxPillPadding));
                RememberTaxLabel(screen.Viewer, data.System.Value, data.ZoneIndex, tax, tax.text);
            }
            // Each part is as wide as its text: none is cut short, even when the Cut Gem makes a line taller than its font.
            foreach (var text in label.GetComponentsInChildren<TMP_Text>())
            {
                text.raycastTarget = false;
                text.overflowMode = TextOverflowModes.Overflow;
            }

            var padding = data.IsComplete ? FloorTaxPillPadding : 0f;
            var total = parts.Sum(p => p.Width) + (parts.Count - 1) * FloorLabelSpacing + 2f * padding;
            var x = padding;
            foreach (var part in parts)
            {
                Ui.Place(part.Rect, x, 0f, part.Width, height);
                x += part.Width + FloorLabelSpacing;
            }
            // The Unassigned column's label stays inside its column; the others may use the pitch beside it.
            var room = data.IsUnassigned ? column.rect.width - 2f * FloorLabelSpacing : Mathf.Max(column.rect.width, geometry.Pitch - FloorMinColumnGap);
            var shrink = total > room ? room / total : 1f;
            Ui.Place(label, (column.rect.width - total * shrink) / 2f, 0f, total, height);
            label.localScale = new Vector3(shrink, shrink, 1f);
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

        /// <summary>
        /// The open column's popover above it: its cards and its Tax ladder, the Tax for each number of Planets with the
        /// current one highlighted, its add-ons and the Tax now. A touch anywhere else closes it.
        /// </summary>
        private void ShowPopover(ScreenModel screen, FloorColumn column, RectTransform columnRect)
        {
            var cards = column.Stack;
            var cardHeight = CardHeight * TableCardScale;
            var step = OverlapStep(TableCardStep, PopoverMaxCardsHeight - cardHeight, cards.Count, TableCardScale);
            var cardsHeight = cardHeight + Mathf.Max(0, cards.Count - 1) * step;

            var ladderRows = column.TaxLadder.Count + (column.HasAddOns ? column.AddOns.Count : 0) + 2;
            var ladderHeight = ladderRows * PopoverRow;
            var width = PopoverPadding * 2f + PopoverCardColumn + PopoverGap + PopoverLadderWidth;
            var height = PopoverPadding * 2f + Mathf.Max(cardsHeight, ladderHeight);

            var panel = _style.Panel("Popover", tableArea, raised: true, catchesClicks: true);
            Glow(panel.gameObject);
            // Above the column, centred on it and kept inside the floor's width.
            var local = tableArea.InverseTransformPoint(columnRect.TransformPoint(new Vector3(columnRect.rect.center.x, columnRect.rect.yMax, 0f)));
            var areaWidth = tableArea.rect.width;
            var left = Mathf.Clamp(local.x - tableArea.rect.xMin - width / 2f, 0f, Mathf.Max(0f, areaWidth - width));
            var topY = tableArea.rect.yMax - local.y - Tokens.Space.S - height;
            Ui.Place(panel.rectTransform, left, topY, width, height);
            _floorPopover = panel.rectTransform;

            for (var c = 0; c < cards.Count; c++)
            {
                var card = cards[c];
                var view = AddCard(panel.rectTransform, card, PopoverPadding, PopoverPadding + c * step, TableCardScale,
                    ClickFor(screen, card), column.IsUnassigned ? CardPlacement.Unassigned : CardPlacement.In(column.Group, card),
                    plateOnTop: true);
                MarkTableCard(screen, view, card);
            }

            ShowLadder(panel.rectTransform, column, PopoverPadding + PopoverCardColumn + PopoverGap, PopoverPadding);
        }

        /// <summary>The Tax ladder of <paramref name="column"/> with the step it is on highlighted, then its add-ons and the Tax now.</summary>
        private void ShowLadder(RectTransform panel, FloorColumn column, float x, float y)
        {
            var title = Ui.Text("Title", panel, boldFont, Tokens.Type.Caption, column.IsUnassigned ? Tokens.Colors.TextMuted : CardPalette.SystemColour(column.System.Value),
                TextAlignmentOptions.Left, column.IsUnassigned ? "UNASSIGNED ROGUE PLANETS" : $"{column.System.ToString().ToUpperInvariant()} TAX");
            Ui.Place(title.rectTransform, x, y, PopoverLadderWidth, PopoverRow);
            if (column.IsUnassigned)
            {
                var none = Ui.Text("None", panel, bodyFont, Tokens.Type.Caption, Tokens.Colors.TextMuted, TextAlignmentOptions.Left, "No Tax");
                Ui.Place(none.rectTransform, x, y + PopoverRow, PopoverLadderWidth, PopoverRow);
                return;
            }

            var row = 1;
            for (var step = 0; step < column.TaxLadder.Count; step++)
            {
                var current = step == column.LadderStep;
                var line = Ui.Panel(current ? "Current" : "Step", panel, current ? CardPalette.WithAlpha(Tokens.Colors.Accent, 0.28f) : Color.clear, roundedSprite);
                Ui.Place(line.rectTransform, x, y + row * PopoverRow, PopoverLadderWidth, PopoverRow - 2f);
                var text = Ui.Text("Amount", line.transform, bodyFont, Tokens.Type.Caption, current ? Tokens.Colors.Accent : Tokens.Colors.Text,
                    TextAlignmentOptions.Left, $"{step + 1} {(step == 0 ? "Planet" : "Planets")}  {Crystals.Format(column.TaxLadder[step])}");
                Ui.Stretch(text.rectTransform, 8f, 0f, 4f, 0f);
                row++;
            }
            foreach (var addOn in column.AddOns)
            {
                var amount = CoreInfo.AddOnTaxOf(addOn.Definition);
                var text = Ui.Text("Add-on", panel, bodyFont, Tokens.Type.Caption, CardPalette.Action, TextAlignmentOptions.Left,
                    $"+ {(addOn.Definition.ActionType == ActionType.SpaceStation ? "Space Station" : "Orbital Colony")}  {Crystals.Format(amount)}");
                Ui.Place(text.rectTransform, x + 8f, y + row * PopoverRow, PopoverLadderWidth - 8f, PopoverRow);
                row++;
            }
            var now = Ui.Text("Now", panel, boldFont, Tokens.Type.Caption + 2f, Tokens.Colors.Text, TextAlignmentOptions.Left,
                $"Tax now  {Crystals.Format(column.Tax)}");
            Ui.Place(now.rectTransform, x + 8f, y + row * PopoverRow + 4f, PopoverLadderWidth - 8f, PopoverRow);
        }
    }
}
