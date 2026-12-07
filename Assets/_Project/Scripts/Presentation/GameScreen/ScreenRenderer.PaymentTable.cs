using System;
using System.Collections.Generic;
using System.Linq;
using StarCartel.GameCore;
using StarCartel.Interaction;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StarCartel.Presentation
{
    /// <summary>
    /// Where a column of the Table lies in the grid laid out under the Payment Ledger: one row in landscape, rows of four
    /// in portrait (a short last row keeps the columns of the rows above it).
    /// </summary>
    internal static class PaymentTableGrid
    {
        public const int PortraitColumns = 4;

        public readonly struct Cell
        {
            public readonly int Row, Column, Rows, Columns;

            public Cell(int row, int column, int rows, int columns)
            {
                Row = row;
                Column = column;
                Rows = rows;
                Columns = columns;
            }
        }

        /// <summary>The cell of column <paramref name="index"/> of <paramref name="count"/>; <c>Columns</c> is how many columns a row spans.</summary>
        public static Cell CellOf(int index, int count, ScreenLayout layout)
        {
            if (layout != ScreenLayout.Portrait) return new Cell(0, index, 1, Mathf.Max(1, count));
            var columns = Mathf.Clamp(count, 1, PortraitColumns);
            return new Cell(index / PortraitColumns, index % PortraitColumns, Mathf.Max(1, (count + PortraitColumns - 1) / PortraitColumns), columns);
        }
    }

    /// <summary>
    /// The viewer's Table while they pay: instead of the Holo Floor, its cards lie in two rows under the Payment Ledger: the
    /// Vault as a row of Value Stacks, one per Cash Value (see <see cref="ShowVaultStacks"/>), and under it each Planet Group as a
    /// cascade under a header, the Unassigned Rogue Planets last (a four-column grid in portrait), scaled by their own row. A card that can pay carries no badge: the pointer resting on it lifts it and shows its "+N◆" above
    /// it (and slides the cards in front of a covered card down, see <see cref="PaymentAccordion"/>), and picking it makes that "+N◆" rise beside the Ledger row's total (see <see cref="PlayPickRises"/>). A Rogue Planet is
    /// greyed with "CAN'T PAY", and a picked card lifts and turns teal. Draws what <see cref="ScreenModel"/> states and decides nothing.
    /// </summary>
    public sealed partial class ScreenRenderer
    {
        private const float PaymentCardScaleLandscape = 0.85f;
        private const float PaymentCardScalePortrait = 0.65f;
        private const float PortraitPaymentStackMinScale = 0.50f;
        private const float PortraitPaymentPlanetMinScale = 0.60f;
        private const float PaymentScrollbarWidth = 8f;

        /// <summary>The caption's band above the columns (card pixels).</summary>
        private const float PaymentCaptionBand = 34f;

        /// <summary>In landscape, the room at each end of the stacks' label line for the caption and the Vault total, at the largest Text Size.</summary>
        private const float PaymentCaptionReserve = 320f;
        private const float CantPayHeight = 36f, CantPayWidth = 124f, CantPayInset = 4f;

        private static readonly Color PaymentTrayColour = CardPalette.WithAlpha(CardPalette.Hex("#10162C"), 0.62f);

        /// <summary>How far the cards of a Value Stack step down (card pixels), how many steps a stack cascades at most, and the share of the tray the stack row takes when the Table has Planets too.</summary>
        private const float PaymentStackStep = 22f;
        private const int PaymentStackDepth = 4;

        /// <summary>How much larger than a Value Stack's card a Planet card is drawn when the tray is too short for both at their best: the Planet Groups are what the viewer reads longest.</summary>
        private const float PaymentPlanetOverStack = 1.3f;

        private readonly List<RectTransform> _paymentStacks = new List<RectTransform>();
        private RectTransform _paymentVaultColumn;
        private ScrollRect _paymentPlanetScroll;
        private (PlayerId Viewer, int Demand) _paymentPlanetScrollFor;

        /// <summary>The Value Stacks of the Vault laid out under the Payment Ledger, from the highest Cash Value; empty while the viewer does not pay.</summary>
        public IReadOnlyList<RectTransform> PaymentVaultStacks => _paymentStacks;

        /// <summary>The row of Value Stacks in the Table laid out under the Payment Ledger; null while the viewer does not pay or the Vault is empty.</summary>
        public RectTransform PaymentVaultColumn => _paymentVaultColumn != null ? _paymentVaultColumn : null;

        /// <summary>Lays the viewer's whole Table out in <paramref name="floor"/> for them to pick the cards they pay with.</summary>
        private void ShowPaymentTable(ScreenModel screen, RectTransform floor, ScreenLayout layout, float scrollOffset)
        {
            var width = tableArea.rect.width;
            var height = tableArea.rect.height;

            var tray = Ui.Panel("Table tray", floor, PaymentTrayColour, roundedSprite);
            tray.pixelsPerUnitMultiplier = Tokens.Radius.Panel;
            tray.raycastTarget = false;
            Ui.Stretch(tray.rectTransform);
            var caption = Ui.Text("Caption", floor, boldFont, Tokens.Type.Caption, Tokens.Colors.Accent, TextAlignmentOptions.Left, "YOUR TABLE · TAP TO PAY");
            caption.characterSpacing = 3f;
            caption.raycastTarget = false;
            Ui.Place(caption.rectTransform, 2f * FloorPadding + 4f, FloorPadding, width - 4f * FloorPadding, PaymentCaptionBand - FloorPadding);

            var stacks = screen.VaultStacks;
            var columns = screen.Floor;
            if (stacks.Count == 0 && columns.Count == 0) return;
            // Two rows: the Vault as Value Stacks on top, the Planet Groups under them, each scaled by its own row.
            // In landscape the caption and the Vault total stand at the two ends of the stacks' label line, which is wide enough for all three,
            // so the stacks start at the top of the tray; a phone's narrower tray keeps the caption a line of its own.
            var head = stacks.Count > 0 && layout != ScreenLayout.Portrait ? 0f : PaymentCaptionBand;
            var room = height - head;
            var mostSlots = columns.Count == 0 ? 1 : columns.Max(c => Mathf.Max(1, c.Stack.Count));
            // Keep the Value Stacks sized from the original tray budget. The extra landscape room goes to the Planet Groups.
            var portrait = layout == ScreenLayout.Portrait;
            var stackRow = 0f;

            if (stacks.Count > 0)
            {
                var fontSize = (portrait ? FloorLabelHeightPortrait : FloorLabelHeightLandscape) * FloorNameTypeShare;
                var pickedLine = Mathf.Ceil(MeasuredHeight(boldFont, fontSize, floor, "99 picked"));
                if (columns.Count == 0) stackRow = room;
                else if (portrait)
                {
                    var depth = Mathf.Min(stacks.Max(s => s.Count) - 1, PaymentStackDepth);
                    stackRow = 2f * FloorPadding + FloorLabelHeightPortrait + FloorLabelGap + ChosenLift + pickedLine
                        + PortraitPaymentStackMinScale * (CardHeight + depth * PaymentStackStep);
                }
                else
                    stackRow = SplitPaymentRows(stacks, columns.Count, mostSlots, layout, width,
                        room - GameAreas.LandscapePaymentPlanetRoom, pickedLine);

                var held = Ui.Text("Vault total", floor, boldFont, Tokens.Type.Caption, CardPalette.Crystal, TextAlignmentOptions.Right,
                    "VAULT " + Crystals.Format(stacks.Sum(s => s.CashValue * s.Count)));
                held.characterSpacing = 3f;
                held.raycastTarget = false;
                Ui.Place(held.rectTransform, 2f * FloorPadding + 4f, FloorPadding, width - 4f * FloorPadding, PaymentCaptionBand - FloorPadding);
                _paymentVaultColumn = ShowVaultStacks(screen, floor, stacks, layout, width, head, stackRow, pickedLine);
            }
            if (columns.Count == 0) return;
            var planetTop = head + stackRow;
            var planetRoom = height - planetTop;
            var minimumScale = portrait ? PortraitPaymentPlanetMinScale : 0f;
            var geometry = FloorGeometry.ForPayment(layout, columns.Count, mostSlots, width, planetRoom, minimumScale);
            var rowCount = PaymentTableGrid.CellOf(0, columns.Count, layout).Rows;
            var contentHeight = geometry.RowTop(rowCount - 1) + geometry.RowHeight + FloorPadding;
            if (portrait && contentHeight > planetRoom + 0.01f)
            {
                var viewportWidth = width - 2f * PaymentScrollbarWidth;
                geometry = FloorGeometry.ForPayment(layout, columns.Count, mostSlots, viewportWidth, planetRoom, minimumScale);
                contentHeight = geometry.RowTop(rowCount - 1) + geometry.RowHeight + FloorPadding;
                floor = ShowPaymentPlanetScroll(screen, floor, planetTop, width, viewportWidth, planetRoom, contentHeight, scrollOffset);
                width = viewportWidth;
                planetTop = 0f;
            }
            for (var i = 0; i < columns.Count; i++)
            {
                var cell = PaymentTableGrid.CellOf(i, columns.Count, layout);
                var centreX = width / 2f + (cell.Column - (cell.Columns - 1) / 2f) * geometry.Pitch;
                var top = planetTop + geometry.RowTop(cell.Row);
                _floorColumns.Add(ShowColumn(screen, floor, columns[i], geometry, centreX, top, paying: true));
            }
        }

        /// <summary>Keep the same cards in view when picking or returning a card redraws the current payment.</summary>
        private float PaymentPlanetScrollOffset(ScreenModel screen)
        {
            var scroll = _paymentPlanetScroll;
            _paymentPlanetScroll = null;
            if (scroll == null || !scroll.isActiveAndEnabled || !screen.ViewerPays
                || _paymentPlanetScrollFor != (screen.Viewer, screen.Ledger.DemandId)) return 0f;
            return scroll.content.anchoredPosition.y;
        }

        private RectTransform ShowPaymentPlanetScroll(ScreenModel screen, RectTransform floor, float top, float width,
            float viewportWidth, float height, float contentHeight, float scrollOffset)
        {
            var image = Ui.Panel("Planet viewport", floor, Color.clear);
            image.raycastTarget = true;
            var viewport = Ui.Place(image.rectTransform, 0f, top, viewportWidth, height);
            viewport.gameObject.AddComponent<RectMask2D>();
            var content = Ui.Place(Ui.Rect("Planet contents", viewport), 0f,
                -Mathf.Clamp(scrollOffset, 0f, contentHeight - height), viewportWidth, contentHeight);

            var track = Ui.Panel("Planet scrollbar", floor, Tokens.Colors.SurfaceRaised);
            track.raycastTarget = true;
            Ui.Place(track.rectTransform, width - PaymentScrollbarWidth - FloorPadding / 2f, top, PaymentScrollbarWidth, height);
            var handle = Ui.Panel("Handle", track.transform, Tokens.Colors.Accent);
            Ui.Stretch(handle.rectTransform);
            var bar = track.gameObject.AddComponent<Scrollbar>();
            bar.handleRect = handle.rectTransform;
            bar.targetGraphic = handle;
            bar.direction = Scrollbar.Direction.BottomToTop;

            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 40f;
            scroll.verticalScrollbar = bar;
            _paymentPlanetScroll = scroll;
            _paymentPlanetScrollFor = (screen.Viewer, screen.Ledger.DemandId);
            return content;
        }

        /// <summary>
        /// The Vault as one row of Value Stacks, a stack per Cash Value from the highest, each labelled with its value and count
        /// (value, a multiplication sign and the count) with its
        /// cards cascading under the label (picked ones behind, lifted and teal, then the others, the last one whole) and "N picked"
        /// under it when it has any. A click on an unpicked card picks the stack's top unpicked card, a click on a picked card puts it back.
        /// All stacks share one scale and stay in one row, in portrait too. Returns the row, "Column Vault".
        /// </summary>
        private RectTransform ShowVaultStacks(ScreenModel screen, RectTransform floor, IReadOnlyList<VaultStack> stacks, ScreenLayout layout,
            float width, float top, float rowHeight, float pickedLine)
        {
            var portrait = layout == ScreenLayout.Portrait;
            var labelHeight = portrait ? FloorLabelHeightPortrait : FloorLabelHeightLandscape;
            var labelGap = FloorLabelGap + ChosenLift;
            var count = stacks.Count;
            var deepest = Mathf.Min(stacks.Max(s => s.Count) - 1, PaymentStackDepth);

            var fontSize = labelHeight * FloorNameTypeShare;
            var scale = StackScale(stacks, layout, width, rowHeight, pickedLine);
            var cardWidth = CardWidth * scale;
            var gap = count > 1 ? Mathf.Clamp((width - 2f * FloorPadding - count * cardWidth) / (count - 1), FloorMinColumnGap, cardWidth / 3f) : 0f;
            var pitch = cardWidth + gap;
            var step = PaymentStackStep * scale;
            var used = labelHeight + labelGap + CardHeight * scale + deepest * step + pickedLine;
            var firstY = Mathf.Max(FloorPadding, (rowHeight - used) / 2f);

            var row = Ui.Panel("Column Vault", floor, Color.clear, roundedSprite);
            row.raycastTarget = false;
            Ui.Place(row.rectTransform, 0f, top, width, rowHeight);
            for (var i = 0; i < count; i++)
            {
                var stack = stacks[i];
                var depth = Mathf.Min(stack.Count - 1, PaymentStackDepth) * step;
                var column = Ui.Rect($"Stack {stack.CashValue}", row.rectTransform);
                Ui.Place(column, width / 2f + (i - (count - 1) / 2f) * pitch - cardWidth / 2f, firstY, cardWidth,
                    labelHeight + labelGap + CardHeight * scale + depth + pickedLine);
                _paymentStacks.Add(column);

                var label = Ui.Text("Label", column, headingFont, fontSize, CardPalette.Crystal, TextAlignmentOptions.Center,
                    $"{Crystals.Format(stack.CashValue)} \u00D7{stack.Count}");
                label.raycastTarget = false;
                label.overflowMode = TextOverflowModes.Overflow;
                var shrink = Mathf.Min(1f, pitch / Mathf.Max(1f, label.GetPreferredValues(label.text).x));
                Ui.Place(label.rectTransform, (cardWidth - pitch) / 2f, 0f, pitch, labelHeight);
                label.rectTransform.localScale = new Vector3(shrink, shrink, 1f);

                var picked = stack.Cards.Where(c => screen.ChosenCards.Contains(c.InstanceId));
                var order = picked.Concat(stack.Cards.Where(c => !screen.ChosenCards.Contains(c.InstanceId))).ToList();
                // The pointer on any unpicked card of the stack lifts its top one (the card a click picks) and shows its value.
                var accordion = column.gameObject.AddComponent<PaymentAccordion>();
                accordion.Init(0f, CardJuice.HoverLift * scale, () => ReduceMotion);
                var topIndex = stack.Picked < stack.Count ? order.Count - 1 : -1;
                for (var c = 0; c < order.Count; c++)
                {
                    var card = order[c];
                    var y = labelHeight + labelGap + Mathf.Min(c, PaymentStackDepth) * step;
                    var isPicked = screen.ChosenCards.Contains(card.InstanceId);
                    // Any unpicked card of a stack picks the stack's top one; a picked card puts itself back.
                    var click = ClickFor(screen, isPicked || stack.TopUnpicked == null ? card : stack.TopUnpicked);
                    var view = AddCard(column, card, 0f, y, scale, click, plateOnTop: true);
                    MarkPaymentCard(screen, view, card, (y - labelHeight) / scale);
                    var index = accordion.Add((RectTransform)view.transform, c == topIndex && screen.SelectableCards.Contains(card.InstanceId));
                    view.gameObject.AddComponent<PaymentAccordionTrigger>().Init(accordion, isPicked || topIndex < 0 ? index : topIndex);
                    var hover = view.GetComponent<PaymentCardHover>();
                    if (hover != null) hover.Follow(accordion, index);
                }
                if (stack.Picked == 0) continue;
                var pickedText = Ui.Text("Picked", column, boldFont, fontSize, Tokens.Colors.Accent, TextAlignmentOptions.Center, $"{stack.Picked} picked");
                pickedText.raycastTarget = false;
                pickedText.overflowMode = TextOverflowModes.Overflow;
                Ui.Place(pickedText.rectTransform, (cardWidth - pitch) / 2f, labelHeight + labelGap + CardHeight * scale + depth, pitch, pickedLine);
            }
            return row.rectTransform;
        }

        /// <summary>The scale the cards of the Value Stacks are drawn at in a row of <paramref name="rowHeight"/>: the largest at which the deepest stack fits its height and all of them fit the width.</summary>
        private static float StackScale(IReadOnlyList<VaultStack> stacks, ScreenLayout layout, float width, float rowHeight, float pickedLine)
        {
            var portrait = layout == ScreenLayout.Portrait;
            var labelHeight = portrait ? FloorLabelHeightPortrait : FloorLabelHeightLandscape;
            var deepest = Mathf.Min(stacks.Max(s => s.Count) - 1, PaymentStackDepth);
            var maxScale = portrait ? PaymentCardScalePortrait : PaymentCardScaleLandscape;
            // Landscape: the row sits at the tray's top and under it lies the Planet row, whose own padding is the air between them.
            var padding = portrait ? 2f * FloorPadding : FloorPadding;
            var byHeight = (rowHeight - padding - labelHeight - FloorLabelGap - ChosenLift - pickedLine) / (CardHeight + deepest * PaymentStackStep);
            // The caption and the Vault total stand on the label line at the two ends in landscape; the stacks leave them their room.
            var room = portrait ? width : width - 2f * PaymentCaptionReserve;
            var byWidth = (room - 2f * FloorPadding - (stacks.Count - 1) * FloorMinColumnGap) / (CardWidth * stacks.Count);
            return Mathf.Clamp(Mathf.Min(maxScale, byHeight, byWidth), FloorSmallestCardScale, maxScale);
        }

        /// <summary>
        /// How much of the tray's <paramref name="room"/> (under its caption) the row of Value Stacks takes: the least that still draws a
        /// Planet card <see cref="PaymentPlanetOverStack"/> times the size of a stack's, so that neither row is squeezed to nothing by the other
        /// and the Planet Groups never shrink with the Vault. Found by bisection: more room for the stacks only ever grows them and shrinks the Planets.
        /// </summary>
        private static float SplitPaymentRows(IReadOnlyList<VaultStack> stacks, int columns, int mostSlots, ScreenLayout layout, float width, float room, float pickedLine)
        {
            float Gap(float stackRow) => StackScale(stacks, layout, width, stackRow, pickedLine) * PaymentPlanetOverStack
                - FloorGeometry.ForPayment(layout, columns, mostSlots, width, room - stackRow).Scale;
            float low = 0f, high = room;
            for (var i = 0; i < 24; i++)
            {
                var middle = (low + high) / 2f;
                if (Gap(middle) < 0f) low = middle;
                else high = middle;
            }
            return high;
        }

        /// <summary>
        /// The scale the Table's columns had when the Vault lay in the tray as one more column beside the <paramref name="groups"/> Planet Groups,
        /// cascading all of its <paramref name="vaultCards"/>: the size a crowded Vault used to leave every Planet Group at.
        /// </summary>
        internal static float VaultColumnTrayScale(ScreenLayout layout, int groups, int vaultCards, float width, float trayHeight) =>
            FloorGeometry.ForPayment(layout, groups + 1, vaultCards, width, trayHeight - PaymentCaptionBand).Scale;

        /// <summary>The height one line of <paramref name="sample"/> needs in <paramref name="font"/> at <paramref name="fontSize"/>, as the type scale draws it.</summary>
        private static float MeasuredHeight(TMP_FontAsset font, float fontSize, Transform parent, string sample)
        {
            var text = Ui.Text("Measure", parent, font, fontSize, Color.clear, TextAlignmentOptions.Center, sample);
            text.textWrappingMode = TextWrappingModes.NoWrap;
            var height = text.GetPreferredValues(sample).y;
            text.gameObject.SetActive(false);
            Destroy(text.gameObject);
            return height;
        }

        /// <summary>The cards of one column in a cascade, each marked for the payment, with "CAN'T PAY" over those that cannot pay.</summary>
        private void ShowPaymentCards(ScreenModel screen, RectTransform column, IReadOnlyList<Card> cards, FloorGeometry geometry,
            Func<Card, CardPlacement> placementOf)
        {
            var shown = new List<(CardView View, Card Card)>();
            for (var c = 0; c < cards.Count; c++)
            {
                var card = cards[c];
                var view = AddCard(column, card, 0f, geometry.StackTop + c * geometry.Step, geometry.Scale, ClickFor(screen, card), placementOf(card),
                    plateOnTop: true);
                MarkPaymentCard(screen, view, card, (geometry.StackTop + c * geometry.Step - geometry.LabelHeight) / geometry.Scale);
                shown.Add((view, card));
            }
            // The pills lie in the column over every card, so a card below does not hide them.
            var pills = new Dictionary<int, RectTransform>();
            foreach (var (view, card) in shown)
                if (!screen.ChosenCards.Contains(card.InstanceId) && !screen.SelectableCards.Contains(card.InstanceId))
                    pills[card.InstanceId] = ShowCantPay(column, (RectTransform)view.transform, card, geometry.Scale);
            AddAccordion(screen, column, shown, pills, geometry);
        }

        /// <summary>
        /// Lets the pointer on any card of the column slide the cards in front of it down until it shows: they drop by
        /// <see cref="PaymentAccordion.DropShare"/> of a card's height, whatever the step between cards or the growth of a hovered card.
        /// </summary>
        private void AddAccordion(ScreenModel screen, RectTransform column, List<(CardView View, Card Card)> shown,
            Dictionary<int, RectTransform> pills, FloorGeometry geometry)
        {
            var accordion = column.gameObject.AddComponent<PaymentAccordion>();
            accordion.Init(geometry.AccordionShift, CardJuice.HoverLift * geometry.Scale, () => ReduceMotion);
            foreach (var (view, card) in shown)
            {
                pills.TryGetValue(card.InstanceId, out var pill);
                var canLift = screen.SelectableCards.Contains(card.InstanceId) && !screen.ChosenCards.Contains(card.InstanceId);
                var index = accordion.Add((RectTransform)view.transform, canLift, pill);
                view.gameObject.AddComponent<PaymentAccordionTrigger>().Init(accordion, index);
                var hover = view.GetComponent<PaymentCardHover>();
                if (hover != null) hover.Follow(accordion, index);
            }
        }

        /// <summary>
        /// A card of the Table while paying: picked it lifts and turns teal; one that cannot pay is greyed; one that can can
        /// be dragged to the Ledger's row, and lifts with its value over it while the pointer rests on it. <paramref name="roomAbove"/> is the room, in card pixels, between the card's rest top and the bottom of its column heading, which the value must not cover.
        /// </summary>
        private void MarkPaymentCard(ScreenModel screen, CardView view, Card card, float roomAbove)
        {
            var id = card.InstanceId;
            if (screen.ChosenCards.Contains(id))
            {
                MarkChosen((RectTransform)view.transform);
                Highlight(view.gameObject, 4f, Tokens.Colors.Accent);
            }
            else if (!screen.SelectableCards.Contains(id)) Dim(view.gameObject);
            if (!screen.SelectableCards.Contains(id)) return;
            EnableAssetDrag(screen, view, card, view.GetComponentInParent<ScrollRect>());
            if (!screen.ChosenCards.Contains(id))
                view.gameObject.AddComponent<PaymentCardHover>().Init("+" + Crystals.Format(card.Definition.CashValue), boldFont, CardPalette.Crystal, CardWidth, CardHeight, roomAbove);
        }

        /// <summary>
        /// "CAN'T PAY" on a card that cannot pay. It lies in <paramref name="column"/>, at the card's place, and catches no clicks.
        /// </summary>
        private RectTransform ShowCantPay(RectTransform column, RectTransform card, Card data, float scale)
        {
            var id = data.InstanceId;
            var origin = card.anchoredPosition;
            var top = -origin.y;
            var pill = Ui.Panel($"Cant pay {id}", column, CardPalette.WithAlpha(Tokens.Colors.Background, 0.94f), roundedSprite);
            pill.pixelsPerUnitMultiplier = Tokens.Radius.Control;
            pill.raycastTarget = false;
            Highlight(pill.gameObject, 2f, Tokens.Colors.TextMuted);
            // It lies inside its own card's revealed top strip, under the name plate and against the right edge: it never
            // reaches the card above it (which may be picked and lifted), the card below it or the column beside it.
            Ui.Place(pill.rectTransform, origin.x + (CardWidth - CantPayWidth - CantPayInset) * scale,
                top + (CardView.PlateOnTopReveal - CantPayHeight - CantPayInset) * scale, CantPayWidth, CantPayHeight);
            pill.rectTransform.localScale = new Vector3(scale, scale, 1f);
            var text = Ui.Text("Cant pay text", pill.transform, boldFont, 24f, Tokens.Colors.Text, TextAlignmentOptions.Center, "CAN'T PAY");
            text.raycastTarget = false;
            text.overflowMode = TextOverflowModes.Overflow;
            Ui.Stretch(text.rectTransform);
            Ui.CentrePillText(text, pill.rectTransform);
            return pill.rectTransform;
        }
    }
}
