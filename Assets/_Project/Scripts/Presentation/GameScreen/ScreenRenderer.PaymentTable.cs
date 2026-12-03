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
    /// The viewer's Table while they pay: instead of the Holo Floor, its cards (the Vault first, then each Planet Group as a
    /// cascade under a header, the Unassigned Rogue Planets last) lie in one row under the Payment Ledger, in a four-column
    /// grid in portrait. A card that can pay carries no badge: the pointer resting on it lifts it and shows its "+N◆" above
    /// it (and slides the cards in front of a covered card down, see <see cref="PaymentAccordion"/>), and picking it makes that "+N◆" rise beside the Ledger row's total (see <see cref="PlayPickRises"/>). A Rogue Planet is
    /// greyed with "CAN'T PAY", and a picked card lifts and turns teal. Draws what <see cref="ScreenModel"/> states and decides nothing.
    /// </summary>
    public sealed partial class ScreenRenderer
    {
        private const float PaymentCardScaleLandscape = 0.85f;
        private const float PaymentCardScalePortrait = 0.65f;

        /// <summary>The caption's band above the columns (card pixels).</summary>
        private const float PaymentCaptionBand = 34f;
        private const float CantPayHeight = 36f, CantPayWidth = 124f, CantPayInset = 4f;

        private static readonly Color PaymentTrayColour = CardPalette.WithAlpha(CardPalette.Hex("#10162C"), 0.62f);

        private RectTransform _paymentVaultColumn;

        /// <summary>The Vault's column in the Table laid out under the Payment Ledger; null while the viewer does not pay.</summary>
        public RectTransform PaymentVaultColumn => _paymentVaultColumn != null ? _paymentVaultColumn : null;

        /// <summary>Lays the viewer's whole Table out in <paramref name="floor"/> for them to pick the cards they pay with.</summary>
        private void ShowPaymentTable(ScreenModel screen, RectTransform floor, ScreenLayout layout)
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

            var vault = screen.Vault;
            var columns = screen.Floor;
            var cells = columns.Count + (vault.Count > 0 ? 1 : 0);
            if (cells == 0) return;
            var mostSlots = Mathf.Max(vault.Count, columns.Count == 0 ? 1 : columns.Max(c => Mathf.Max(1, c.Stack.Count)));
            var geometry = FloorGeometry.ForPayment(layout, cells, mostSlots, width, height - PaymentCaptionBand);
            var first = vault.Count > 0 ? 0 : -1;
            for (var i = 0; i < cells; i++)
            {
                var cell = PaymentTableGrid.CellOf(i, cells, layout);
                var centreX = width / 2f + (cell.Column - (cell.Columns - 1) / 2f) * geometry.Pitch;
                var top = PaymentCaptionBand + geometry.RowTop(cell.Row);
                if (i == first)
                {
                    _paymentVaultColumn = ShowVaultColumn(screen, floor, geometry, centreX, top);
                    continue;
                }
                var column = columns[i - (first + 1)];
                _floorColumns.Add(ShowColumn(screen, floor, column, geometry, centreX, top, paying: true));
            }
        }

        /// <summary>The Vault as the Table's first column: "VAULT" and its total over its cards, highest first.</summary>
        private RectTransform ShowVaultColumn(ScreenModel screen, RectTransform floor, FloorGeometry geometry, float centreX, float top)
        {
            var cards = screen.Vault;
            var width = geometry.CardWidthScaled;
            var height = geometry.ColumnHeight(Mathf.Max(1, cards.Count));
            var back = Ui.Panel("Column Vault", floor, Color.clear, roundedSprite);
            back.raycastTarget = false;
            var rect = back.rectTransform;
            Ui.Place(rect, centreX - width / 2f, top, width, height);

            var size = geometry.LabelHeight * 0.62f;
            var label = Ui.Rect("Label", rect);
            var name = Ui.Text("System", label, headingFont, size, CardPalette.Crystal, TextAlignmentOptions.Center, "VAULT");
            var total = Ui.Text("Held", label, boldFont, size, Tokens.Colors.Text, TextAlignmentOptions.Center,
                Crystals.Format(cards.Sum(c => c.Definition.CashValue)));
            var parts = new[] { name, total };
            foreach (var text in parts)
            {
                text.raycastTarget = false;
                text.overflowMode = TextOverflowModes.Overflow;
            }
            var widths = parts.Select(p => p.GetPreferredValues(p.text).x).ToArray();
            var spread = widths.Sum() + FloorLabelSpacing;
            var x = 0f;
            for (var p = 0; p < parts.Length; p++)
            {
                Ui.Place(parts[p].rectTransform, x, 0f, widths[p], geometry.LabelHeight);
                x += widths[p] + FloorLabelSpacing;
            }
            var shrink = Mathf.Min(1f, Mathf.Max(width, geometry.Pitch - FloorMinColumnGap) / spread);
            Ui.Place(label, (width - spread * shrink) / 2f, 0f, spread, geometry.LabelHeight);
            label.localScale = new Vector3(shrink, shrink, 1f);

            var reflection = Ui.Panel("Reflection", rect, CardPalette.WithAlpha(CardPalette.Crystal, FloorReflectionOpacity), Surfaces.Reflection);
            reflection.type = Image.Type.Simple;
            reflection.raycastTarget = false;
            Ui.Place(reflection.rectTransform, 0f, height, width, FloorReflectionRoom);

            ShowPaymentCards(screen, rect, cards, geometry, _ => default);
            return rect;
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
            EnableAssetDrag(screen, view, card);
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
