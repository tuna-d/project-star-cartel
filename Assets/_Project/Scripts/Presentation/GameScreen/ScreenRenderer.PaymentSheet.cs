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
    /// <summary>One Value Stack of the Payment Sheet as drawn: its label, the pile of cards under the label, and the ids of those cards.</summary>
    public sealed class SheetStackView
    {
        public TMP_Text Label;
        public RectTransform Pile;
        public List<int> Cards = new List<int>();
    }

    /// <summary>One Planet Group (or the Unassigned Rogue Planets) of the Payment Sheet as drawn: its column and the ids of its cards.</summary>
    public sealed class SheetGroupView
    {
        public RectTransform Column;
        public RectTransform Header;
        public List<int> Cards = new List<int>();
    }

    /// <summary>
    /// The Payment Sheet on screen: what a test or a later layout reaches for. The Screen Model (<see cref="PaymentSheet"/>) says
    /// what the sheet shows; this holds where it was drawn.
    /// </summary>
    public sealed class PaymentSheetView
    {
        public RectTransform Root;
        public PaymentSheet Model;
        public TMP_Text Headline, CardLine, OthersLine, Meter, OverpayNote, VaultTotal, Timer;
        public RectTransform Header, Body, VaultColumn, PlanetGrid, Footer, MeterTrack, MeterFill;
        public readonly List<SheetStackView> Stacks = new List<SheetStackView>();
        public readonly List<SheetGroupView> Groups = new List<SheetGroupView>();
        public HoloButton Undo, AutoPick, RaiseShields, Pay;
        public TMP_Text RaiseShieldsReason;
        internal PlayerId Viewer;
        internal ScrollRect PlanetScroll;

        /// <summary>Where the HAND button lies in the footer, in the sheet's layer.</summary>
        public Rect HandSlot;
    }

    /// <summary>
    /// The Payment Sheet of <see cref="ScreenRenderer"/>: the full-screen sheet over the dimmed game that the viewer pays a Tax Levy,
    /// Bounty or Galactic Gala on. Header: the charging player's avatar, who charges how much, the card and the other payers.
    /// Body: the Vault as Value Stacks (each label over its own pile) and the Planet Groups in a grid under their Group Headers.
    /// Footer: the meter, Undo, Auto-Pick, Raise Shields, HAND and Pay. A card is picked by touching it, glows and shows a check where it
    /// lies, and touching it again puts it back. In portrait the Vault sits above the Planet grid and the footer stays below it.
    /// </summary>
    public sealed partial class ScreenRenderer
    {
        /// <summary>The name of the sheet's root.</summary>
        public const string PaymentSheetName = "Payment Sheet";

        private const float SheetMarginTop = 12f, SheetMarginBottom = 4f, SheetPadding = 20f, SheetGap = 16f;
        private const float SheetAvatarSize = 64f;
        private const float SheetOthersShare = 0.36f;
        private const float SheetVaultShare = 0.27f;
        private const float SheetBackdropAlpha = 0.93f;
        private const float SheetStackMaxScale = 0.55f, SheetStackLift = 0.12f, SheetPileStep = 0.32f;
        private const float SheetPlanetMaxScale = 0.8f, SheetPlanetMinScale = 0.42f;
        private const float PortraitPlanetMaxScale = 0.72f, PortraitPlanetMinScale = 0.60f;
        private const float PortraitStackGap = Tokens.Space.Xs;
        private const float PortraitStackLabelInset = Tokens.Space.Xs;
        private const float PortraitStackPileWidth = 1.15f;
        private const float SheetColumnGap = Tokens.Space.M, SheetRowGap = Tokens.Space.M;
        private const float SheetHandMinWidth = 120f;
        private const float SheetMeterBarHeight = 8f;
        private static readonly Color SheetCovered = CardPalette.Hex("#5FD36A");

        private RectTransform _sheetLayer;
        private PaymentSheetView _sheet;

        /// <summary>The Payment Sheet on screen; null while the viewer does not pay.</summary>
        public PaymentSheetView Sheet => _sheet != null && _sheet.Root != null ? _sheet : null;

        /// <summary>
        /// The layer the sheet lies on: over the Holo Floor and the Payment Ledger, under the Vault, the hand, the Comm Pod drawers and the
        /// overlay, so a raised hand, a Shields Window or a choice bar still shows over it.
        /// </summary>
        private RectTransform SheetLayer
        {
            get
            {
                if (_sheetLayer == null) _sheetLayer = Ui.Stretch(Ui.Rect("Payment Sheet layer", tableArea.parent));
                _sheetLayer.SetSiblingIndex(LedgerLayer.GetSiblingIndex() + 1);
                return _sheetLayer;
            }
        }

        /// <summary>Draws the sheet for <paramref name="screen"/>, or takes it away when the viewer does not pay.</summary>
        private void ShowPaymentSheet(ScreenModel screen)
        {
            var layer = SheetLayer;
            var sheet = screen.ShowsHandoffScreen ? null : screen.PaymentSheet;
            // Picking a card redraws the sheet. Keep the player's place for the same demand and payer.
            var scrollPosition = 1f;
            if (IsPortrait && sheet != null && _sheet != null && _sheet.Viewer == screen.Viewer &&
                _sheet.Model.DemandId == sheet.DemandId && _sheet.PlanetScroll != null)
            {
                scrollPosition = Mathf.Clamp01(_sheet.PlanetScroll.verticalNormalizedPosition);
            }
            ClearArea(layer);
            _sheet = null;
            layer.gameObject.SetActive(sheet != null);
            if (sheet == null) return;
            _sheet = BuildSheet(screen, sheet, layer);
            if (scrollPosition < 1f && _sheet.PlanetScroll != null)
                _sheet.PlanetScroll.verticalNormalizedPosition = scrollPosition;
        }

        /// <summary>Takes the sheet away at once, as the Handoff Screen does: nothing of the sheet outlives its viewer.</summary>
        private void CloseSheet()
        {
            if (_sheetLayer == null) return;
            ClearArea(_sheetLayer);
            _sheetLayer.gameObject.SetActive(false);
            _sheet = null;
        }

        private PaymentSheetView BuildSheet(ScreenModel screen, PaymentSheet sheet, RectTransform layer)
        {
            var area = layer.rect;
            var portrait = IsPortrait;
            var view = new PaymentSheetView { Model = sheet, Viewer = screen.Viewer };

            // The dim over the game: it does not catch clicks, so the Pause button and the Move Log pill beside the sheet still answer.
            var dim = Ui.Panel("Dim", layer, CardPalette.WithAlpha(Tokens.Colors.Background, SheetBackdropAlpha));
            Ui.StretchOverScreen(dim.rectTransform);

            // Beside the sheet lie the Pause button and the Move Log pill, which stay clear of it in landscape.
            var side = portrait ? Tokens.Space.S : Mathf.Max(SheetGap, GameAreas.SideControlsInset);
            var margin = portrait ? GameAreas.PortraitPaymentSheetTop : SheetMarginTop;
            var width = area.width - 2f * side;
            var height = area.height - margin - SheetMarginBottom;
            var root = Ui.Rect(PaymentSheetName, layer);
            Ui.Place(root, side, margin, width, height);
            ModalGlass.Add(root, CardPalette.Crystal);
            view.Root = root;
            var inner = width - 2f * SheetPadding;

            var y = BuildSheetHeader(screen, sheet, view, root, inner, portrait);
            Divider(root, SheetPadding, y, inner);
            y += SheetGap;

            // The footer first: its height says how much room the body has.
            var footerHeight = SheetFooterHeight(sheet, portrait);
            var footerTop = height - SheetPadding / 2f - footerHeight;
            var bodyHeight = Mathf.Max(100f, footerTop - SheetGap - y);
            var body = Ui.Place(Ui.Rect("Body", root), SheetPadding, y, inner, bodyHeight);
            view.Body = body;
            BuildSheetBody(screen, sheet, view, body, inner, bodyHeight, portrait);
            Divider(root, SheetPadding, footerTop - SheetGap / 2f, inner);
            BuildSheetFooter(screen, sheet, view, root, side, margin, SheetPadding, footerTop, inner, footerHeight, portrait);
            return view;
        }

        private void Divider(RectTransform parent, float x, float y, float width)
        {
            var line = Ui.Panel("Divider", parent, CardPalette.WithAlpha(Tokens.Colors.Text, 0.16f));
            Ui.Place(line.rectTransform, x, y, width, 1f);
        }

        // --- header ---

        private float BuildSheetHeader(ScreenModel screen, PaymentSheet sheet, PaymentSheetView view, RectTransform root, float inner, bool portrait)
        {
            var header = Ui.Rect("Header", root);
            view.Header = header;
            var top = SheetPadding;
            var avatar = PlayerAvatar.Create("Avatar", header, headingFont, CommPodColour(sheet.Creditor), PlayerAvatar.InitialOf(sheet.CreditorName), SheetAvatarSize);
            Ui.Place(avatar.rectTransform, SheetPadding, top, SheetAvatarSize, SheetAvatarSize);
            var textLeft = SheetPadding + SheetAvatarSize + SheetGap;
            var othersWidth = portrait || sheet.OthersLine == null ? 0f : inner * SheetOthersShare;
            var textWidth = SheetPadding + inner - textLeft - (othersWidth > 0f ? othersWidth + SheetGap : 0f);

            var headlineSize = portrait ? Tokens.Type.Lead : Tokens.Type.Subheading;
            var headlineHeight = Mathf.Ceil(Tokens.Type.Scaled(headlineSize) * 1.3f);
            var gold = ColorUtility.ToHtmlStringRGB(CardPalette.Crystal);
            var amount = Crystals.Format(sheet.Owed);
            var headline = _style.Heading("Headline", header, sheet.Headline.Replace(amount, $"<color=#{gold}>{amount}</color>"), headlineSize,
                TextAlignmentOptions.Left, Tokens.Colors.Text);
            headline.richText = true;
            headline.enableAutoSizing = true;
            headline.fontSizeMin = Tokens.Type.Caption;
            headline.fontSizeMax = Tokens.Type.Scaled(headlineSize);
            Ui.Place(headline.rectTransform, textLeft, top, textWidth, headlineHeight);
            view.Headline = headline;

            var cardLineHeight = Mathf.Ceil(Tokens.Type.Scaled(Tokens.Type.Label) * 1.3f);
            var cardLine = _style.Body("Card line", header, sheet.CardLine, Tokens.Type.Label, TextAlignmentOptions.Left, Tokens.Colors.TextMuted);
            cardLine.enableAutoSizing = true;
            cardLine.fontSizeMin = Tokens.Type.Caption;
            cardLine.fontSizeMax = Tokens.Type.Scaled(Tokens.Type.Label);
            Ui.Place(cardLine.rectTransform, textLeft, top + headlineHeight + 2f, textWidth, cardLineHeight);
            view.CardLine = cardLine;

            var headerHeight = Mathf.Max(SheetAvatarSize, headlineHeight + 2f + cardLineHeight);
            if (sheet.OthersLine != null)
            {
                var lineHeight = Mathf.Ceil(Tokens.Type.Scaled(Tokens.Type.Caption) * 1.3f);
                var others = _style.Body("Other payers", header, sheet.OthersLine, Tokens.Type.Caption,
                    portrait ? TextAlignmentOptions.Left : TextAlignmentOptions.Right, Tokens.Colors.TextMuted);
                others.richText = true;
                others.textWrappingMode = TextWrappingModes.Normal;
                others.overflowMode = TextOverflowModes.Overflow;
                if (portrait)
                {
                    var wrapped = Mathf.Ceil(others.GetPreferredValues(others.text, inner, float.PositiveInfinity).y);
                    Ui.Place(others.rectTransform, SheetPadding, top + headerHeight + 4f, inner, wrapped);
                    headerHeight += 4f + wrapped;
                }
                else
                {
                    var wrapped = Mathf.Max(lineHeight, Mathf.Ceil(others.GetPreferredValues(others.text, othersWidth, float.PositiveInfinity).y));
                    Ui.Place(others.rectTransform, SheetPadding + inner - othersWidth, top + (headerHeight - wrapped) / 2f, othersWidth, wrapped);
                    headerHeight = Mathf.Max(headerHeight, wrapped);
                }
                view.OthersLine = others;
            }
            Ui.Place(header, 0f, 0f, inner + 2f * SheetPadding, top + headerHeight);
            if (screen.TurnTimeLeft.HasValue) view.Timer = ShowSheetTimer(screen, header, inner, top);
            return top + headerHeight + SheetGap;
        }

        /// <summary>The Turn Timer's seconds, in the header's corner while a payment is timed: the END TURN key that shows them otherwise lies under the sheet.</summary>
        private TMP_Text ShowSheetTimer(ScreenModel screen, RectTransform header, float inner, float top)
        {
            var timer = _style.Heading("Time left", header, SheetTimerText(screen), Tokens.Type.Label, TextAlignmentOptions.Right, Tokens.Colors.Warning);
            Ui.Place(timer.rectTransform, SheetPadding + inner - 140f, top - 6f, 140f, Mathf.Ceil(Tokens.Type.Scaled(Tokens.Type.Label) * 1.3f));
            return timer;
        }

        private static string SheetTimerText(ScreenModel screen) => screen.TurnTimeLeft.HasValue ? $"{screen.TurnTimeLeft.Value}s" : "";

        // --- body ---

        private void BuildSheetBody(ScreenModel screen, PaymentSheet sheet, PaymentSheetView view, RectTransform body, float width, float height, bool portrait)
        {
            var hasVault = sheet.Stacks.Count > 0;
            var hasPlanets = sheet.Groups.Count > 0;
            if (portrait)
            {
                var planetsTop = 0f;
                if (hasVault)
                {
                    var vaultHeight = SheetCaptionHeight + SheetGap / 2f + StackLabelHeight + StackLabelGap +
                        CardHeight * PortraitStackScale(sheet.Stacks.Count, width) * (1f + SheetStackLift);
                    BuildSheetVault(screen, sheet, view, body, new Rect(0f, 0f, width, vaultHeight), portrait: true);
                    planetsTop = vaultHeight + SheetGap;
                }
                if (hasPlanets) BuildSheetPlanets(screen, sheet, view, body, new Rect(0f, planetsTop, width, height - planetsTop), portrait: true);
                return;
            }

            Rect vaultRect, planetRect;
            if (!hasVault) { vaultRect = default; planetRect = new Rect(0f, 0f, width, height); }
            else if (!hasPlanets) { vaultRect = new Rect(0f, 0f, width, height); planetRect = default; }
            else
            {
                var vaultWidth = Mathf.Max(260f, width * SheetVaultShare);
                vaultRect = new Rect(0f, 0f, vaultWidth, height);
                planetRect = new Rect(vaultWidth + SheetGap * 2f, 0f, width - vaultWidth - SheetGap * 2f, height);
                var separator = Ui.Panel("Divider", body, CardPalette.WithAlpha(Tokens.Colors.Text, 0.12f));
                Ui.Place(separator.rectTransform, vaultWidth + SheetGap, 0f, 1f, height);
            }
            if (hasVault) BuildSheetVault(screen, sheet, view, body, vaultRect, portrait);
            if (hasPlanets) BuildSheetPlanets(screen, sheet, view, body, planetRect, portrait);
        }

        private TMP_Text SheetCaption(Transform parent, string name, string text, Color colour, TextAlignmentOptions alignment = TextAlignmentOptions.Left)
        {
            var label = Ui.Text(name, parent, boldFont, Tokens.Type.Caption, colour, alignment, text);
            label.characterSpacing = 3f;
            label.richText = true;
            return label;
        }

        private static float SheetCaptionHeight => Mathf.Ceil(Tokens.Type.Scaled(Tokens.Type.Caption) * 1.35f);
        private static float StackLabelHeight => Mathf.Ceil(Tokens.Type.Scaled(Tokens.Type.Label) * 1.3f);
        private const float StackLabelGap = 4f;

        private static float PortraitStackWidth(int count, float width) => (width - (count - 1) * PortraitStackGap) / count;

        private static float PortraitStackScale(int count, float width) =>
            Mathf.Min(SheetStackMaxScale, PortraitStackWidth(count, width) / (CardWidth * PortraitStackPileWidth));

        /// <summary>The Vault: its total, then the Value Stacks, each label over its own pile of cards laid sideways.</summary>
        private void BuildSheetVault(ScreenModel screen, PaymentSheet sheet, PaymentSheetView view, RectTransform body, Rect rect, bool portrait)
        {
            var column = Ui.Place(Ui.Rect("Vault", body), rect.x, rect.y, rect.width, rect.height);
            view.VaultColumn = column;
            var captionHeight = SheetCaptionHeight;
            var total = SheetCaption(column, "Vault total", "VAULT " + Crystals.Format(sheet.VaultTotal), CardPalette.Crystal);
            Ui.Place(total.rectTransform, 0f, 0f, rect.width, captionHeight);
            view.VaultTotal = total;

            var stacks = sheet.Stacks;
            var labelSize = Tokens.Type.Label;
            var labelHeight = StackLabelHeight;
            var labelGap = StackLabelGap;
            var top = captionHeight + SheetGap / 2f;
            var room = new Vector2(rect.width, rect.height - top);
            var gap = portrait ? PortraitStackGap : SheetGap;
            var fit = portrait
                ? (Columns: stacks.Count, CellWidth: PortraitStackWidth(stacks.Count, rect.width), CellHeight: room.y,
                    Scale: PortraitStackScale(stacks.Count, rect.width))
                : FitStacks(stacks, room, labelHeight + labelGap);
            var cardWidth = CardWidth * fit.Scale;
            var cardHeight = CardHeight * fit.Scale;
            for (var i = 0; i < stacks.Count; i++)
            {
                var stack = stacks[i];
                var cellColumn = i % fit.Columns;
                var cellRow = i / fit.Columns;
                var x = cellColumn * (fit.CellWidth + gap);
                var cellTop = top + cellRow * (fit.CellHeight + SheetGap / 2f);
                var cell = Ui.Place(Ui.Rect($"Stack {stack.CashValue}", column), x, cellTop, fit.CellWidth, fit.CellHeight);
                var stackView = new SheetStackView { Pile = cell };
                var label = Ui.Text("Label", cell, headingFont, labelSize, CardPalette.Crystal,
                    portrait ? TextAlignmentOptions.Center : TextAlignmentOptions.Left, stack.Label);
                label.richText = true;
                label.enableAutoSizing = true;
                label.fontSizeMin = Tokens.Type.Small;
                label.fontSizeMax = Tokens.Type.Scaled(labelSize);
                var inset = portrait ? PortraitStackLabelInset : 0f;
                Ui.Place(label.rectTransform, inset, 0f, fit.CellWidth - 2f * inset, labelHeight);
                stackView.Label = label;

                var step = stack.Count > 1 ? Mathf.Min(SheetPileStep * cardWidth, (fit.CellWidth - cardWidth) / (stack.Count - 1)) : 0f;
                var left = portrait ? (fit.CellWidth - cardWidth - (stack.Count - 1) * step) / 2f : 0f;
                var lift = SheetStackLift * cardHeight;
                for (var c = 0; c < stack.Count; c++)
                {
                    var card = stack.Cards[c];
                    var picked = sheet.Picked.Contains(card.InstanceId);
                    var click = ClickFor(screen, card);
                    // A picked card stands lifted out of its pile; the room for it is kept free above the pile.
                    var cardView = AddCard(cell, card, left + c * step, labelHeight + labelGap + (picked ? 0f : lift), fit.Scale, click, plateOnTop: true);
                    if (picked) MarkPicked(cardView, atLeft: true);
                    else if (!sheet.Payable.Contains(card.InstanceId)) Dim(cardView.gameObject);
                    stackView.Cards.Add(card.InstanceId);
                }
                view.Stacks.Add(stackView);
            }
        }

        /// <summary>How the stacks lie in <paramref name="room"/>: the columns of cells, the cell size and the card scale of every pile.</summary>
        private static (int Columns, float CellWidth, float CellHeight, float Scale) FitStacks(IReadOnlyList<VaultStack> stacks, Vector2 room,
            float labelRoom)
        {
            var most = stacks.Max(s => s.Count);
            var maxColumns = Mathf.Min(2, stacks.Count);
            var best = (Columns: 1, CellWidth: room.x, CellHeight: room.y, Scale: 0f);
            for (var columns = 1; columns <= maxColumns; columns++)
            {
                var rows = (stacks.Count + columns - 1) / columns;
                var cellWidth = (room.x - (columns - 1) * SheetGap) / columns;
                var cellHeight = (room.y - (rows - 1) * SheetGap / 2f) / rows;
                var byHeight = (cellHeight - labelRoom) / (CardHeight * (1f + SheetStackLift));
                var byWidth = cellWidth / (CardWidth * (1f + (most - 1) * SheetPileStep));
                var scale = Mathf.Min(SheetStackMaxScale, byHeight, byWidth);
                if (scale > best.Scale * 1.05f) best = (columns, cellWidth, cellHeight, scale);
            }
            return (best.Columns, best.CellWidth, best.CellHeight, Mathf.Max(0.12f, best.Scale));
        }

        /// <summary>The Planet Groups and the Unassigned Rogue Planets in a grid, each column under its Group Header; it scrolls when it cannot fit readably.</summary>
        private void BuildSheetPlanets(ScreenModel screen, PaymentSheet sheet, PaymentSheetView view, RectTransform body, Rect rect, bool portrait)
        {
            var grid = Ui.Place(Ui.Rect("Planets", body), rect.x, rect.y, rect.width, rect.height);
            view.PlanetGrid = grid;
            var captionHeight = SheetCaptionHeight;
            var caption = SheetCaption(grid, "Planets caption", "PLANETS", Tokens.Colors.Accent);
            Ui.Place(caption.rectTransform, 0f, 0f, rect.width, captionHeight);

            var columns = sheet.Groups;
            var top = captionHeight + SheetGap / 2f;
            var room = new Vector2(rect.width, rect.height - top);
            var fit = portrait ? PortraitPlanets(columns, room.x) : FitPlanets(columns, room);
            var content = grid;
            var viewportWidth = rect.width;
            if (fit.ContentHeight > room.y + 0.01f)
            {
                viewportWidth = rect.width - 2f * PaymentScrollbarWidth;
                fit = portrait ? PortraitPlanets(columns, viewportWidth) : FitPlanets(columns, new Vector2(viewportWidth, room.y));
                view.PlanetScroll = ShowSheetScroll(grid, top, rect.width, viewportWidth, room.y, fit.ContentHeight);
                content = view.PlanetScroll.content;
                top = 0f;
            }
            var cardWidth = CardWidth * fit.Scale;
            for (var i = 0; i < columns.Count; i++)
            {
                var column = columns[i];
                var cellColumn = i % fit.Columns;
                var cellRow = i / fit.Columns;
                var rowsBefore = Enumerable.Range(0, cellRow).Sum(r => fit.RowHeights[r] + SheetRowGap);
                var x = (viewportWidth - fit.Columns * fit.CellWidth - (fit.Columns - 1) * SheetColumnGap) / 2f
                    + cellColumn * (fit.CellWidth + SheetColumnGap);
                var cell = Ui.Place(Ui.Rect(column.IsUnassigned ? "Column Unassigned" : $"Column {column.System}", content), x, top + rowsBefore,
                    fit.CellWidth, fit.RowHeights[cellRow]);
                var groupView = new SheetGroupView { Column = cell };
                var centre = fit.CellWidth / 2f;
                if (column.IsUnassigned)
                {
                    var label = Ui.Text("Label", cell, headingFont, Tokens.Type.Label, Tokens.Colors.TextMuted, TextAlignmentOptions.Center, "UNASSIGNED");
                    label.overflowMode = TextOverflowModes.Overflow;
                    Ui.Place(label.rectTransform, 0f, 0f, fit.CellWidth, GroupHeaderHeight);
                    groupView.Header = label.rectTransform;
                }
                else
                {
                    ShowGroupHeader(cell, column, centre, 0f);
                    groupView.Header = cell.Find(GroupHeaderName) as RectTransform;
                }
                var cards = column.Stack;
                var shown = new List<(CardView View, Card Card)>();
                var step = CardView.PlateOnTopReveal * fit.Scale;
                var cardsTop = GroupHeaderHeight + SheetColumnGap / 2f;
                var left = (fit.CellWidth - cardWidth) / 2f;
                for (var c = 0; c < cards.Count; c++)
                {
                    var card = cards[c];
                    var cardView = AddCard(cell, card, left, cardsTop + c * step, fit.Scale, ClickFor(screen, card),
                        column.IsUnassigned ? CardPlacement.Unassigned : CardPlacement.In(column.Group, card), plateOnTop: true);
                    if (portrait) cardView.SetFloorNameFont(boldFont);
                    var picked = sheet.Picked.Contains(card.InstanceId);
                    if (picked) MarkPicked(cardView, atLeft: false);
                    else if (!sheet.Payable.Contains(card.InstanceId)) Dim(cardView.gameObject);
                    shown.Add((cardView, card));
                    groupView.Cards.Add(card.InstanceId);
                }
                foreach (var (cardView, card) in shown)
                    if (!sheet.Payable.Contains(card.InstanceId) && !sheet.Picked.Contains(card.InstanceId))
                        ShowCantPay(cell, (RectTransform)cardView.transform, card, fit.Scale);
                view.Groups.Add(groupView);
            }
        }

        /// <summary>
        /// How the Planet columns lie in <paramref name="room"/>: the number of columns across, the card scale that every column shares (the largest at
        /// which the grid fits, never past <see cref="SheetPlanetMaxScale"/>, and at least <see cref="SheetPlanetMinScale"/> however many groups there are, which
        /// then scroll) and the height each row needs.
        /// </summary>
        private static (int Columns, float CellWidth, float Scale, float[] RowHeights, float ContentHeight) FitPlanets(IReadOnlyList<FloorColumn> columns, Vector2 room)
        {
            var best = (Columns: 1, CellWidth: room.x, Scale: 0f, RowHeights: new float[0], ContentHeight: 0f);
            var headerRoom = GroupHeaderHeight + SheetColumnGap / 2f;
            for (var across = 1; across <= columns.Count; across++)
            {
                var rows = (columns.Count + across - 1) / across;
                var slots = Enumerable.Range(0, rows)
                    .Select(r => columns.Skip(r * across).Take(across).Max(c => Mathf.Max(1, c.Stack.Count))).ToArray();
                var cellWidth = (room.x - (across - 1) * SheetColumnGap) / across;
                var byWidth = cellWidth / CardWidth;
                var extents = slots.Sum(s => CardHeight + (s - 1) * CardView.PlateOnTopReveal);
                var byHeight = (room.y - rows * headerRoom - (rows - 1) * SheetRowGap) / extents;
                var scale = Mathf.Min(SheetPlanetMaxScale, byWidth, byHeight);
                if (scale > best.Scale * 1.02f)
                {
                    var heights = slots.Select(s => headerRoom + CardHeight * scale + (s - 1) * CardView.PlateOnTopReveal * scale).ToArray();
                    best = (across, cellWidth, scale, heights, heights.Sum() + (rows - 1) * SheetRowGap);
                }
            }
            if (best.Scale >= SheetPlanetMinScale) return best;
            // Too many groups for a readable size: keep the least readable size and let the grid scroll.
            var minimum = SheetPlanetMinScale;
            var perRow = Mathf.Max(1, Mathf.FloorToInt((room.x + SheetColumnGap) / (CardWidth * minimum + SheetColumnGap)));
            perRow = Mathf.Min(perRow, columns.Count);
            var rowCount = (columns.Count + perRow - 1) / perRow;
            var rowHeights = Enumerable.Range(0, rowCount)
                .Select(r => headerRoom + minimum * (CardHeight + (columns.Skip(r * perRow).Take(perRow).Max(c => Mathf.Max(1, c.Stack.Count)) - 1) * CardView.PlateOnTopReveal))
                .ToArray();
            return (perRow, (room.x - (perRow - 1) * SheetColumnGap) / perRow, minimum, rowHeights, rowHeights.Sum() + (rowCount - 1) * SheetRowGap);
        }

        private static (int Columns, float CellWidth, float Scale, float[] RowHeights, float ContentHeight) PortraitPlanets(
            IReadOnlyList<FloorColumn> groups, float width)
        {
            // Choose columns by width. Keeping the row heights when vertical room runs out makes the grid scroll at a readable size.
            var across = Mathf.Clamp(Mathf.FloorToInt((width + SheetColumnGap) / (CardWidth * PortraitPlanetMinScale + SheetColumnGap)),
                1, Mathf.Min(3, groups.Count));
            var cellWidth = (width - (across - 1) * SheetColumnGap) / across;
            var scale = Mathf.Clamp(cellWidth / CardWidth, PortraitPlanetMinScale, PortraitPlanetMaxScale);
            var rows = (groups.Count + across - 1) / across;
            var heights = new float[rows];
            for (var row = 0; row < rows; row++)
            {
                var mostCards = groups.Skip(row * across).Take(across).Max(group => Mathf.Max(1, group.Stack.Count));
                heights[row] = GroupHeaderHeight + SheetColumnGap / 2f +
                    scale * (CardHeight + (mostCards - 1) * CardView.PlateOnTopReveal);
            }
            return (across, cellWidth, scale, heights, heights.Sum() + (rows - 1) * SheetRowGap);
        }

        private ScrollRect ShowSheetScroll(RectTransform grid, float top, float width, float viewportWidth, float height, float contentHeight)
        {
            var image = Ui.Panel("Planet viewport", grid, Color.clear);
            image.raycastTarget = true;
            var viewport = Ui.Place(image.rectTransform, 0f, top, viewportWidth, height);
            viewport.gameObject.AddComponent<RectMask2D>();
            var content = Ui.Place(Ui.Rect("Planet contents", viewport), 0f, 0f, viewportWidth, contentHeight);

            var track = Ui.Panel("Planet scrollbar", grid, Tokens.Colors.SurfaceRaised);
            track.raycastTarget = true;
            Ui.Place(track.rectTransform, width - PaymentScrollbarWidth, top, PaymentScrollbarWidth, height);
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
            return scroll;
        }

        private const float PaymentScrollbarWidth = 8f;

        // --- picked marks ---

        /// <summary>A picked card glows and shows a check where it lies: at the left of its strip in a sideways pile, at its right in a Planet column.</summary>
        private static void MarkPicked(CardView view, bool atLeft)
        {
            MarkChosen((RectTransform)view.transform, atLeft);
            Highlight(view.gameObject, 4f, Tokens.Colors.Accent);
        }

        private static void MarkChosen(RectTransform card, bool atLeft)
        {
            var badge = Ui.Panel("Chosen check", card, Tokens.Colors.Accent);
            badge.sprite = Surfaces.Disc;
            Ui.Place(badge.rectTransform, atLeft ? 8f : CardWidth - 64f, 8f, 56f, 56f);
            // The tick: a short and a long stroke.
            Stroke(badge.transform, new Vector2(-7f, -2f), 16f, -45f);
            Stroke(badge.transform, new Vector2(5f, 2f), 28f, 50f);
        }

        private static void Stroke(Transform parent, Vector2 centre, float length, float angle)
        {
            var stroke = Ui.Panel("Tick", parent, Tokens.Colors.Background);
            var rect = stroke.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = centre;
            rect.sizeDelta = new Vector2(length, 7f);
            rect.localRotation = Quaternion.Euler(0f, 0f, angle);
        }

        /// <summary>
        /// "CAN'T PAY" on a card that cannot pay. It lies in <paramref name="column"/>, at the card's place, and catches no clicks.
        /// </summary>
        private RectTransform ShowCantPay(RectTransform column, RectTransform card, Card data, float scale)
        {
            const float height = 36f, width = 124f, inset = 4f;
            var id = data.InstanceId;
            var origin = card.anchoredPosition;
            var top = -origin.y;
            var pill = Ui.Panel($"Cant pay {id}", column, CardPalette.WithAlpha(Tokens.Colors.Background, 0.94f), roundedSprite);
            pill.pixelsPerUnitMultiplier = Tokens.Radius.Control;
            pill.raycastTarget = false;
            Highlight(pill.gameObject, 2f, Tokens.Colors.TextMuted);
            Ui.Place(pill.rectTransform, origin.x + (CardWidth - width - inset) * scale,
                top + (CardView.PlateOnTopReveal - height - inset) * scale, width, height);
            pill.rectTransform.localScale = new Vector3(scale, scale, 1f);
            var text = Ui.Text("Cant pay text", pill.transform, boldFont, 24f, Tokens.Colors.Text, TextAlignmentOptions.Center, "CAN'T PAY");
            text.raycastTarget = false;
            text.overflowMode = TextOverflowModes.Overflow;
            Ui.Stretch(text.rectTransform);
            Ui.CentrePillText(text, pill.rectTransform);
            return pill.rectTransform;
        }

        // --- footer ---

        private static float SheetButtonHeight => GameAreas.HandButtonHeight;

        private static float SheetMeterHeight => Mathf.Ceil(Tokens.Type.Scaled(Tokens.Type.Subheading) * 1.3f);

        private static float SheetReasonHeight(PaymentSheet sheet) =>
            sheet.RaiseShieldsReason != null ? Mathf.Ceil(Tokens.Type.Scaled(Tokens.Type.Small) * 1.4f) + 2f : 0f;

        private const float SheetFooterRowGap = 8f;

        /// <summary>
        /// The footer's height. Landscape: one row, the buttons and, over Raise Shields, why it is dimmed, or the meter and its bar, whichever is
        /// taller. Portrait: the meter over the secondary controls, with Pay taking the bottom row.
        /// </summary>
        private static float SheetFooterHeight(PaymentSheet sheet, bool portrait)
        {
            var meter = SheetMeterHeight + 6f + SheetMeterBarHeight;
            if (!portrait) return Mathf.Max(SheetButtonHeight + SheetReasonHeight(sheet), meter) + 6f;
            return meter + SheetFooterRowGap + SheetReasonHeight(sheet) + SheetButtonHeight + SheetFooterRowGap + SheetButtonHeight + 6f;
        }

        private void BuildSheetFooter(ScreenModel screen, PaymentSheet sheet, PaymentSheetView view, RectTransform root, float sheetLeft, float sheetTop,
            float x, float top, float inner, float height, bool portrait)
        {
            var footer = Ui.Place(Ui.Rect("Footer", root), x, top, inner, height);
            view.Footer = footer;
            var undo = Quiet("UNDO", () => Undone?.Invoke(), 0f, sheet.CanUndo);
            var autoPick = Outlined("AUTO-PICK", Tokens.Colors.Accent, () => PaymentAutoPicked?.Invoke(), 0f, sheet.CanAutoPick);
            var shieldsColour = sheet.CanRaiseShields ? CardPalette.Shield : Tokens.Colors.TextMuted;
            var shields = sheet.ShowsRaiseShields
                ? Outlined("RAISE SHIELDS", shieldsColour, () => ShieldsRaised?.Invoke(), 0f, sheet.CanRaiseShields) : null;
            var pay = Tinted("PAY", CardPalette.Crystal, () => Confirmed?.Invoke(), 0f, sheet.CanPay);
            if (sheet.CanPay) ShowPayAmount(pay, sheet.PickedTotal);
            view.Undo = undo;
            view.AutoPick = autoPick;
            view.RaiseShields = shields;
            view.Pay = pay;

            // Left to right: Undo, Auto-Pick, Raise Shields, HAND, Pay. The HAND button lies in the screen's own layer and is put in its slot.
            var handWidth = Mathf.Max(SheetHandMinWidth, MeasuredWidth(headingFont, Tokens.Type.Caption, $"HAND {screen.HandCount}") + 2f * ButtonPadding);
            if (portrait)
            {
                var meterBlock = SheetMeterHeight + 6f + SheetMeterBarHeight;
                BuildSheetMeter(sheet, view, footer, inner, meterBlock);
                var controlsTop = meterBlock + SheetFooterRowGap;
                var payTop = controlsTop + SheetButtonHeight + SheetReasonHeight(sheet) + SheetFooterRowGap;
                PlaceSheetButtons(sheet, view, footer, sheetLeft, sheetTop + top, x, inner, controlsTop,
                    shields != null ? new[] { undo, autoPick, shields, null } : new[] { undo, autoPick, null }, handWidth, portrait: true);
                PlaceSheetButtons(sheet, view, footer, sheetLeft, sheetTop + top, x, inner, payTop, new[] { pay }, handWidth, portrait: true);
                return;
            }
            // The meter keeps a share of the footer; the buttons take the rest, shrinking together when they do not fit.
            var meterRoom = Mathf.Min(inner * 0.34f, 420f);
            var buttonsRoom = inner - meterRoom - SheetGap;
            var buttons = shields != null ? new[] { undo, autoPick, shields, null, pay } : new[] { undo, autoPick, null, pay };
            PlaceSheetButtons(sheet, view, footer, sheetLeft, sheetTop + top, x, buttonsRoom, height - SheetButtonHeight, buttons, handWidth, inner);
            BuildSheetMeter(sheet, view, footer, meterRoom, height);
        }

        /// <summary>
        /// Lays one row of the footer's buttons from the right edge of the footer leftwards, a null standing for the HAND button's slot. They
        /// shrink together when they do not fit <paramref name="room"/> wide.
        /// </summary>
        private void PlaceSheetButtons(PaymentSheet sheet, PaymentSheetView view, RectTransform footer, float sheetLeft, float footerTop, float x, float room,
            float rowTop, HoloButton[] buttons, float handWidth, float rightEdge = -1f, bool portrait = false)
        {
            var gap = portrait ? Tokens.Space.S : SheetGap;
            if (rightEdge < 0f) rightEdge = room;
            var wanted = buttons.Select(b => b == null ? handWidth : LabelRoom(b) + 2f * (portrait ? Tokens.Space.Xs : Tokens.Space.M)).ToArray();
            var widths = SheetButtonWidths(wanted, room - (buttons.Length - 1) * gap, fill: portrait);
            var buttonX = rightEdge;
            for (var i = buttons.Length - 1; i >= 0; i--)
            {
                buttonX -= widths[i];
                if (buttons[i] == null)
                    view.HandSlot = new Rect(x + sheetLeft + buttonX, footerTop + rowTop, widths[i], SheetButtonHeight);
                else
                {
                    buttons[i].transform.SetParent(footer, false);
                    Ui.Place((RectTransform)buttons[i].transform, buttonX, rowTop, widths[i], SheetButtonHeight);
                    if (buttons[i] == view.RaiseShields && sheet.RaiseShieldsReason != null)
                    {
                        var reason = Ui.Text("Raise Shields reason", footer, bodyFont, Tokens.Type.Small, Tokens.Colors.TextMuted, TextAlignmentOptions.Center,
                            sheet.RaiseShieldsReason);
                        var reasonTop = portrait ? rowTop + SheetButtonHeight : rowTop - SheetReasonHeight(sheet);
                        Ui.Place(reason.rectTransform, buttonX, reasonTop, widths[i], SheetReasonHeight(sheet));
                        view.RaiseShieldsReason = reason;
                    }
                }
                buttonX -= gap;
            }
        }

        private static float[] SheetButtonWidths(float[] wanted, float room, bool fill)
        {
            var total = wanted.Sum();
            if (total <= room)
            {
                var extra = fill ? (room - total) / wanted.Length : 0f;
                return wanted.Select(width => width + extra).ToArray();
            }
            var shrink = room / total;
            return wanted.Select(w => w * shrink).ToArray();
        }

        private void BuildSheetMeter(PaymentSheet sheet, PaymentSheetView view, RectTransform footer, float width, float height)
        {
            var colour = sheet.Covered ? SheetCovered : CardPalette.Crystal;
            var meterHeight = SheetMeterHeight;
            var meter = _style.Heading("Meter", footer, sheet.Meter, Tokens.Type.Subheading, TextAlignmentOptions.Left, colour);
            meter.richText = true;
            var meterWidth = Mathf.Min(width, Mathf.Ceil(meter.GetPreferredValues(meter.text).x) + 8f);
            Ui.Place(meter.rectTransform, 0f, 0f, meterWidth, meterHeight);
            view.Meter = meter;
            var barTop = meterHeight + 6f;
            var track = Ui.Panel("Meter track", footer, CardPalette.Hex("#2A3354"), roundedSprite);
            Ui.Place(track.rectTransform, 0f, barTop, width, SheetMeterBarHeight);
            var fill = Ui.Panel("Meter fill", track.transform, colour, roundedSprite);
            Ui.Place(fill.rectTransform, 0f, 0f, width * Mathf.Clamp01((float)sheet.PickedTotal / Mathf.Max(1, sheet.Owed)), SheetMeterBarHeight);
            view.MeterTrack = track.rectTransform;
            view.MeterFill = fill.rectTransform;
            // A locked payment or a held Raise Shields says whom it waits for in the note's place, with the overpay after it when there is one.
            var noteText = sheet.ReadyLine == null ? sheet.OverpayNote
                : sheet.OverpayNote == null ? sheet.ReadyLine : sheet.ReadyLine + " · " + sheet.OverpayNote;
            if (noteText == null) return;
            var note = _style.Body("Overpay note", footer, noteText, Tokens.Type.Caption, TextAlignmentOptions.Left,
                sheet.ReadyLine == null ? Tokens.Colors.Warning : Tokens.Colors.Accent);
            note.richText = true;
            note.enableAutoSizing = true;
            note.fontSizeMin = Tokens.Type.Small;
            note.fontSizeMax = Tokens.Type.Scaled(Tokens.Type.Caption);
            Ui.Place(note.rectTransform, meterWidth + SheetGap, 0f, Mathf.Max(60f, width - meterWidth - SheetGap), meterHeight);
            view.OverpayNote = note;
        }

        /// <summary>Lights Pay with what it pays: the picked cards' total after the word, in the button's dark label colour.</summary>
        private void ShowPayAmount(HoloButton pay, int total)
        {
            var label = pay.GetComponentInChildren<TMP_Text>();
            label.alignment = TextAlignmentOptions.Right;
            var labelRect = label.rectTransform;
            labelRect.anchorMin = new Vector2(0f, 0f);
            labelRect.anchorMax = new Vector2(0.5f, 1f);
            labelRect.offsetMin = Vector2.zero;
            labelRect.offsetMax = new Vector2(-4f, 0f);
            var amount = Ui.Text("Amount", pay.transform, headingFont, Tokens.Type.Caption, Tokens.Colors.Background, TextAlignmentOptions.Left,
                Crystals.Format(total));
            var amountRect = amount.rectTransform;
            amountRect.anchorMin = new Vector2(0.5f, 0f);
            amountRect.anchorMax = new Vector2(1f, 1f);
            amountRect.offsetMin = new Vector2(4f, 0f);
            amountRect.offsetMax = Vector2.zero;
        }

        /// <summary>The width <paramref name="button"/> needs for its label (and, on Pay, the amount beside it) to show whole.</summary>
        private static float LabelRoom(HoloButton button)
        {
            var label = button.GetComponentInChildren<TMP_Text>();
            var own = label.GetPreferredValues(label.text).x;
            var amount = button.transform.Find("Amount");
            if (amount == null) return own + 2f * Tokens.Space.S;
            var text = amount.GetComponent<TMP_Text>();
            return 2f * Mathf.Max(own, text.GetPreferredValues(text.text).x) + 2f * Tokens.Space.S + 8f;
        }

        /// <summary>The width one line of <paramref name="sample"/> needs in <paramref name="font"/> at <paramref name="fontSize"/>, as the type scale draws it.</summary>
        private static float MeasuredWidth(TMP_FontAsset font, float fontSize, string sample)
        {
            var parent = new GameObject("Measure", typeof(RectTransform)).transform;
            var text = Ui.Text("Measure", parent, font, fontSize, Color.clear, TextAlignmentOptions.Center, sample);
            text.textWrappingMode = TextWrappingModes.NoWrap;
            var width = text.GetPreferredValues(sample).x;
            parent.gameObject.SetActive(false);
            UnityEngine.Object.Destroy(parent.gameObject);
            return Mathf.Ceil(width);
        }

        /// <summary>Puts the HAND button in the footer's slot while the sheet is up; false when there is no sheet to hold it.</summary>
        private bool PlaceHandButtonInSheet(RectTransform button, RectTransform glow)
        {
            var sheet = Sheet;
            if (sheet == null) return false;
            var slot = sheet.HandSlot;
            button.anchorMin = button.anchorMax = new Vector2(0f, 1f);
            button.pivot = new Vector2(0f, 1f);
            button.anchoredPosition = new Vector2(slot.x, -slot.y);
            button.sizeDelta = new Vector2(slot.width, slot.height);
            glow.anchorMin = glow.anchorMax = new Vector2(0f, 1f);
            glow.pivot = new Vector2(0f, 1f);
            glow.sizeDelta = button.sizeDelta + 2f * HandButtonGlowReach * Vector2.one;
            glow.anchoredPosition = new Vector2(slot.x - HandButtonGlowReach, -slot.y + HandButtonGlowReach);
            return true;
        }

        /// <summary>The Turn Timer's seconds on the sheet follow the clock without drawing the sheet again.</summary>
        private void ShowSheetTimeLeft(ScreenModel screen)
        {
            var sheet = Sheet;
            if (sheet?.Timer != null) sheet.Timer.text = SheetTimerText(screen);
        }
    }
}
