using System.Collections.Generic;
using System.Linq;
using PrimeTween;
using StarCartel.GameCore;
using StarCartel.Interaction;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StarCartel.Presentation
{
    /// <summary>
    /// The Payment Ledger of <see cref="ScreenRenderer"/>: one panel for every Tax Levy, Bounty and Galactic Gala, with the
    /// played card and a row per payer. Landscape draws it over the upper middle, portrait as a sheet at the top. It draws
    /// what a <see cref="PaymentLedger"/> states and decides nothing; the <see cref="EventPlayer"/> flies the cards in and
    /// out. While the viewer pays, their row holds the chosen cards, "Paid x / y", Pay, Undo and Raise Shields, and is the
    /// Drop Zone for paying.
    /// </summary>
    public sealed partial class ScreenRenderer
    {
        private const float LedgerMaxWidth = 1120f;
        private const float LedgerTop = 236f;

        /// <summary>Where the ledger starts on the Handoff Screen, from the top of the safe area.</summary>
        private const float HandoffLedgerTop = 24f;
        private const float LedgerGutter = 24f;
        private const float LedgerPadding = Tokens.Space.L;
        private const float LedgerHeaderHeight = 64f;
        private const float LedgerBracket = 30f;
        private const float LedgerBracketWidth = 4f;
        private static readonly Color LedgerStampColour = CardPalette.Hex("#E24BD8");
        private static readonly Color LedgerSheetColour = CardPalette.WithAlpha(CardPalette.Hex("#080E1E"), 0.9f);
        private const float LedgerRowHeight = 92f;
        private const float LedgerViewerRowHeight = 172f;
        private const float LedgerRowGap = Tokens.Space.S;
        private const float LedgerCardScale = 0.28f;
        private const float LedgerChosenScale = 0.45f;
        private const float LedgerPlayedScale = 0.62f;
        private const float LedgerPortraitPlayedScale = 0.36f;
        private const float LedgerNameWidth = 190f;
        private const float LedgerPortraitNameWidth = 150f;
        private const float LedgerTotalWidth = 230f;
        private const float LedgerPaidWidth = 230f;
        private const float LedgerButtonsWidth = 240f;
        private const float LedgerButtonHeight = 44f;
        private const float LedgerSwatch = 44f;
        private const float LedgerCardGap = 8f;
        private const int LedgerLeastSlots = 3;

        /// <summary>The room left free under the ledger: the hand's place, where the Holo Floor lies while the viewer pays.</summary>
        private const float LedgerBottomGap = 12f;

        [Header("Payment Ledger art (placeholder in Art/Placeholders, see docs/art-list.md)")]
        [SerializeField] private Sprite paymentSparkSprite;

        private LedgerView _ledger;
        private RectTransform _ledgerLayer;

        /// <summary>The soft dot the payment trails and bursts are made of; null before the scene is built.</summary>
        public Sprite PaymentSpark => paymentSparkSprite != null ? paymentSparkSprite : Surfaces.Disc;

        /// <summary>The tint of a player's Comm Pod, the same on the Comm Pod itself and wherever the player is shown by it.</summary>
        internal static Color CommPodColour(PlayerId player) => Color.HSVToRGB((0.52f + 0.17f * player.Index) % 1f, 0.5f, 0.85f);

        /// <summary>The Payment Ledger on screen; null when none is.</summary>
        public LedgerView Ledger => _ledger != null && _ledger.Root != null ? _ledger : null;

        /// <summary>
        /// Whether the <see cref="EventPlayer"/> is playing payments into the ledger or sending its cards on, so drawing the
        /// screen again leaves the ledger as it is.
        /// </summary>
        internal bool LedgerInPlayback { get; set; }

        /// <summary>
        /// The layer the ledger lies on: over the Holo Floor, under the Vault and its drawer (whose cards are picked to pay
        /// with), the hand, the Comm Pod drawers and the overlay, so a Shields Window or a choice bar still shows over it.
        /// </summary>
        private RectTransform LedgerLayer
        {
            get
            {
                if (_ledgerLayer != null) return _ledgerLayer;
                _ledgerLayer = Ui.Stretch(Ui.Rect("Payment Ledger", tableArea.parent));
                _ledgerLayer.SetSiblingIndex(tableArea.GetSiblingIndex() + 1);
                return _ledgerLayer;
            }
        }

        /// <summary>
        /// Draws the ledger of <paramref name="screen"/>: the first ledger its events play, else the ledger still open. A
        /// ledger that still holds cards for another demand stays until the event player sends them on.
        /// </summary>
        private void ShowLedger(ScreenModel screen)
        {
            if (LedgerInPlayback) return;
            var playing = screen.LedgersToPlay.Count > 0;
            var shown = playing ? screen.LedgersToPlay[0] : screen.Ledger;
            var current = Ledger;
            if (shown == null)
            {
                if (current != null && !current.HoldsCards) CloseLedger();
                return;
            }
            if (current != null && current.HoldsCards && !SameDemand(current.Ledger, shown)) return;
            var fresh = current == null || !SameDemand(current.Ledger, shown);
            current?.Destroy();
            _ledger = BuildLedger(screen, shown, playing);
            _ledger.IsNew = fresh;
            if (!playing) _ledger.MarkCharged();
            SetBannerUnderLedger(true);
        }

        private static bool SameDemand(PaymentLedger a, PaymentLedger b) => a.DemandId != 0 && a.DemandId == b.DemandId;

        /// <summary>
        /// The ledger to play <paramref name="ledger"/>'s payments into: the one on screen when it shows the same demand and
        /// payers, otherwise a new one in its place (<see cref="LedgerView.IsNew"/>).
        /// </summary>
        public LedgerView LedgerFor(PaymentLedger ledger)
        {
            var current = Ledger;
            if (current != null && SameDemand(current.Ledger, ledger) && current.RowCount == ledger.Rows.Count && current.IsPlaying)
                return current;
            var fresh = current == null || !SameDemand(current.Ledger, ledger);
            current?.Destroy();
            _ledger = BuildLedger(_screen, ledger, true);
            _ledger.IsNew = fresh;
            SetBannerUnderLedger(true);
            return _ledger;
        }

        /// <summary><paramref name="view"/> was taken away: it is no longer the ledger on screen.</summary>
        internal void Forget(LedgerView view)
        {
            if (_ledger != view) return;
            _ledger = null;
            SetBannerUnderLedger(false);
        }

        /// <summary>Takes the ledger away at once.</summary>
        public void CloseLedger()
        {
            _ledger?.Destroy();
            _ledger = null;
            SetBannerUnderLedger(false);
        }

        /// <summary>
        /// In landscape the ledger lies over the banner's second line (the prompt and the Systems count) and over the turn line, which its own rows
        /// say again; the glass would let the line shine through behind the ledger's title, so the line goes while the ledger
        /// is up.
        /// </summary>
        private void SetBannerUnderLedger(bool ledgerUp)
        {
            var hidden = ledgerUp && GetComponent<DeviceLayout>()?.Layout != ScreenLayout.Portrait;
            if (promptText != null) promptText.gameObject.SetActive(!hidden);
            if (systemsText != null) systemsText.gameObject.SetActive(!hidden);
            if (turnText != null) turnText.gameObject.SetActive(!hidden);
            if (playsArea != null) playsArea.gameObject.SetActive(!hidden);
        }

        /// <summary>
        /// Draws the open ledger on the Handoff Screen, above the name of the player to take the screen, as any viewer may
        /// see it: its rows, their states, the cards already paid and the totals. The model holds no one's chosen cards then.
        /// It lies in <see cref="handoffArea"/> down to <paramref name="bottom"/> and is not kept as the screen's ledger.
        /// </summary>
        private void ShowHandoffLedger(ScreenModel screen, float bottom)
        {
            if (screen.Ledger == null) return;
            BuildLedger(screen, screen.Ledger, false, handoffArea, bottom);
        }

        /// <summary>
        /// Lays out a ledger for <paramref name="ledger"/>. <paramref name="playing"/>: its rows paid by the events being
        /// played start empty and fill as the cards land; otherwise every paid row shows its cards, and the viewer's row
        /// while they pay holds their chosen cards and controls.
        /// </summary>
        private LedgerView BuildLedger(ScreenModel screen, PaymentLedger ledger, bool playing, RectTransform into = null, float intoBottom = 0f)
        {
            var layer = into != null ? into : LedgerLayer;
            var area = layer.rect;
            var portrait = GetComponent<DeviceLayout>()?.Layout == ScreenLayout.Portrait;
            var viewerRow = !playing && screen != null && screen.ViewerPays && screen.Ledger.DemandId == ledger.DemandId
                ? ledger.RowOf(screen.Viewer) : null;
            var shields = viewerRow != null && screen.ShieldPrompt != null;

            var width = portrait ? area.width - 2f * Tokens.Space.M : Mathf.Min(LedgerMaxWidth, area.width - 2f * LedgerGutter);
            var hasPlayed = ledger.PlayedCard != null;
            var playedScale = portrait ? LedgerPortraitPlayedScale : LedgerPlayedScale;
            // Landscape shows the played card large in a column of its own; portrait puts it small in the header.
            var playedColumn = hasPlayed && !portrait ? CardWidth * playedScale + LedgerPadding : 0f;
            var header = portrait && hasPlayed ? CardHeight * playedScale : LedgerHeaderHeight;
            var viewerHeight = portrait ? 120f + 2f * Tokens.Space.S + (shields ? 2f : 1f) * (LedgerButtonHeight + Tokens.Space.S) : LedgerViewerRowHeight;
            var heights = ledger.Rows.Select(r => r == viewerRow ? viewerHeight : LedgerRowHeight).ToArray();
            var rowsHeight = heights.Sum() + Mathf.Max(0, heights.Length - 1) * LedgerRowGap;
            var height = LedgerPadding * 2f + header + Tokens.Space.S + Mathf.Max(rowsHeight, playedColumn > 0f ? CardHeight * playedScale - header : 0f);

            // Portrait: a sheet under the Pause button and the Move Log pill. While the viewer pays the Holo Floor lies in
            // the hand's place, which the ledger leaves free; otherwise it may cover the floor down to the hand.
            var top = into != null ? HandoffLedgerTop : portrait ? GameAreas.PortraitLedgerTop : LedgerTop;
            var bottom = into != null ? intoBottom : viewerRow != null ? TopLeft(tableArea).y : TopLeft(handArea).y;
            var room = Mathf.Max(200f, bottom - LedgerBottomGap - top);
            var fit = Mathf.Min(1f, room / height);

            var panel = Ui.Panel("Payment Ledger", layer, LedgerSheetColour, Surfaces.HoloSheet);
            panel.raycastTarget = true;
            var root = panel.rectTransform;
            Ui.Place(root, (area.width - width * fit) / 2f, top, width, height);
            root.localScale = new Vector3(fit, fit, 1f);
            var group = root.gameObject.AddComponent<CanvasGroup>();
            var view = new LedgerView(this, ledger, root, group, playing);
            ShowHoloSheet(root, width, height);

            ShowLedgerHeader(screen, ledger, root, width, portrait ? (hasPlayed ? CardWidth * playedScale + LedgerPadding : 0f) : playedColumn, header);
            var rule = Ui.Panel("Header rule", root, CardPalette.WithAlpha(Tokens.Colors.Accent, 0.5f), Surfaces.Dots);
            rule.type = Image.Type.Tiled;
            Ui.Place(rule.rectTransform, LedgerPadding + playedColumn, LedgerPadding + header + Tokens.Space.S / 2f - 2f,
                width - 2f * LedgerPadding - playedColumn, 4f);
            if (hasPlayed) ShowPlayedCard(ledger, root, playedScale);

            var left = LedgerPadding + playedColumn;
            var rowTop = LedgerPadding + header + Tokens.Space.S;
            for (var r = 0; r < ledger.Rows.Count; r++)
            {
                var row = ledger.Rows[r];
                var rowWidth = width - left - LedgerPadding;
                if (row == viewerRow) ShowViewerRow(screen, row, view, root, left, rowTop, rowWidth, heights[r], portrait);
                else ShowLedgerRow(screen, ledger, row, r, view, root, left, rowTop, rowWidth, portrait, playing);
                rowTop += heights[r] + LedgerRowGap;
            }
            return view;
        }

        /// <summary>
        /// The hologram sheet the ledger lies on: a glow over the dark body, scanlines, the teal rim and a bracket in each
        /// corner. They lie under everything the ledger shows.
        /// </summary>
        private static void ShowHoloSheet(RectTransform root, float width, float height)
        {
            var glow = Ui.Panel("Holo sheet", root, CardPalette.WithAlpha(Tokens.Colors.Accent, 0.1f), Surfaces.HoloSheet);
            Ui.Stretch(glow.rectTransform);
            var lines = Ui.Panel("Scanlines", root, CardPalette.WithAlpha(Tokens.Colors.Accent, 0.1f), Surfaces.Scanlines);
            lines.type = Image.Type.Tiled;
            Ui.Stretch(lines.rectTransform, LedgerBracket / 2f, 2f, LedgerBracket / 2f, 2f);
            var rim = Ui.Panel("Holo rim", root, CardPalette.WithAlpha(Tokens.Colors.Accent, 0.85f), Surfaces.HoloRim);
            Ui.Stretch(rim.rectTransform);
            foreach (var right in new[] { false, true })
            foreach (var bottom in new[] { false, true })
            {
                var bracket = Ui.Rect("Bracket", root);
                Ui.Place(bracket, right ? width - LedgerBracket : 0f, bottom ? height - LedgerBracket : 0f, LedgerBracket, LedgerBracket);
                var across = Ui.Panel("Bar", bracket, Tokens.Colors.Accent);
                Ui.Place(across.rectTransform, 0f, bottom ? LedgerBracket - LedgerBracketWidth : 0f, LedgerBracket, LedgerBracketWidth);
                var along = Ui.Panel("Bar", bracket, Tokens.Colors.Accent);
                Ui.Place(along.rectTransform, right ? LedgerBracket - LedgerBracketWidth : 0f, 0f, LedgerBracketWidth, LedgerBracket);
            }
        }

        /// <summary>
        /// The invoice's head: "INVOICE", what is charged, such as "TAX LEVY  Draco  6 each  DOUBLE TAX x1", and "PAYABLE TO" the
        /// creditor.
        /// </summary>
        private void ShowLedgerHeader(ScreenModel screen, PaymentLedger ledger, RectTransform root, float width, float left, float height)
        {
            const float kickerHeight = 20f;
            var number = ledger.DemandId != 0 ? $"  \u00B7  \u2116{ledger.DemandId:0000}" : "";
            var kicker = _style.Heading("Invoice", root, "INVOICE" + number, Tokens.Type.Interface(12f), colour: Tokens.Colors.TextMuted);
            kicker.characterSpacing = 6f;
            Ui.Place(kicker.rectTransform, LedgerPadding + left, LedgerPadding, (width - left) * 0.5f, kickerHeight);
            var heading = _style.Heading("Title", root, Notifications.PaymentTitle(ledger), Tokens.Type.Label, colour: Tokens.Colors.Text);
            heading.alignment = TextAlignmentOptions.Left;
            heading.enableAutoSizing = true;
            heading.fontSizeMin = Tokens.Type.Caption;
            heading.fontSizeMax = Tokens.Type.Lead;
            var titleWidth = (width - left - LedgerPadding) * 0.68f;
            Ui.Place(heading.rectTransform, LedgerPadding + left, LedgerPadding + kickerHeight, titleWidth, height - kickerHeight);
            var payableWidth = width - left - 2f * LedgerPadding - titleWidth;
            var payable = _style.Heading("Payable to", root, "PAYABLE TO", Tokens.Type.Interface(12f), TextAlignmentOptions.Right, Tokens.Colors.TextMuted);
            payable.characterSpacing = 6f;
            Ui.Place(payable.rectTransform, LedgerPadding + left + titleWidth, LedgerPadding, payableWidth, kickerHeight);
            var name = screen != null ? screen.NameOf(ledger.Creditor) : ledger.Creditor.ToString();
            var receiver = _style.Heading("Receiver", root, name, Tokens.Type.Lead, TextAlignmentOptions.Right, CommPodColour(ledger.Creditor));
            receiver.fontStyle = FontStyles.UpperCase;
            receiver.enableAutoSizing = true;
            receiver.fontSizeMin = Tokens.Type.Caption;
            receiver.fontSizeMax = Tokens.Type.Lead;
            Ui.Place(receiver.rectTransform, LedgerPadding + left + titleWidth, LedgerPadding + kickerHeight, payableWidth, height - kickerHeight);
        }

        /// <summary>The Tax Levy, Bounty or Galactic Gala that is being paid, at the top left of the ledger.</summary>
        private void ShowPlayedCard(PaymentLedger ledger, RectTransform root, float scale)
        {
            var card = CreateGhost(ledger.PlayedCard, root);
            card.name = "Played card";
            card.anchorMin = card.anchorMax = new Vector2(0f, 1f);
            card.pivot = new Vector2(0.5f, 0.5f);
            card.anchoredPosition = new Vector2(LedgerPadding + CardWidth * scale / 2f, -(LedgerPadding + CardHeight * scale / 2f));
            card.localScale = new Vector3(scale, scale, 1f);
        }

        /// <summary>The payer's Comm Pod colour with their initial, and their name, at the left of a row.</summary>
        private void ShowPayer(ScreenModel screen, PlayerId payer, Transform body, float top, float nameWidth, string owes)
        {
            var swatch = Ui.Panel("Comm Pod", body, CommPodColour(payer));
            swatch.sprite = Surfaces.Disc;
            Ui.Place(swatch.rectTransform, Tokens.Space.S, top, LedgerSwatch, LedgerSwatch);
            var name = screen != null ? screen.NameOf(payer) : payer.ToString();
            var initial = Ui.Text("Initial", swatch.transform, headingFont, Tokens.Type.Interface(22f), Tokens.Colors.Background, TextAlignmentOptions.Center,
                name.Substring(0, 1).ToUpperInvariant());
            Ui.Stretch(initial.rectTransform);

            var textLeft = Tokens.Space.S + LedgerSwatch + Tokens.Space.S;
            var label = _style.Heading("Name", body, name, Tokens.Type.Caption, colour: Tokens.Colors.Text);
            label.fontStyle = FontStyles.UpperCase;
            label.alignment = TextAlignmentOptions.Left;
            label.enableAutoSizing = true;
            label.fontSizeMin = Tokens.Type.Interface(12f);
            label.fontSizeMax = Tokens.Type.Caption;
            Ui.Place(label.rectTransform, textLeft, top, nameWidth - textLeft, 24f);
            if (owes == null) return;
            var owing = _style.Body("Owes", body, owes, Tokens.Type.Caption, TextAlignmentOptions.Left, Tokens.Colors.TextMuted);
            Ui.Place(owing.rectTransform, textLeft, top + 24f, nameWidth - textLeft, 22f);
        }

        /// <summary>A payer's row as everyone sees it: their state, the cards they gave in places, their total and notes.</summary>
        private void ShowLedgerRow(ScreenModel screen, PaymentLedger ledger, LedgerRow row, int index, LedgerView view, RectTransform root,
            float left, float top, float width, bool portrait, bool playing)
        {
            var body = Ui.Panel($"Row {index}", root, Color.clear, roundedSprite);
            Ui.Place(body.rectTransform, left, top, width, LedgerRowHeight);
            var nameWidth = portrait ? LedgerPortraitNameWidth : LedgerNameWidth;
            ShowPayer(screen, row.Payer, body.transform, (LedgerRowHeight - LedgerSwatch) / 2f, nameWidth, Notifications.PaymentOwes(row));

            var totalWidth = portrait ? LedgerTotalWidth * 0.7f : LedgerTotalWidth;
            var slotsWidth = width - nameWidth - totalWidth - Tokens.Space.M;
            var cardWidth = CardWidth * LedgerCardScale;
            var count = row.Given.Count;
            var step = count > 1 ? Mathf.Min(cardWidth + LedgerCardGap, (slotsWidth - cardWidth) / (count - 1)) : 0f;
            var totalLeft = width - totalWidth - Tokens.Space.M;

            // The dotted leader runs from the name to the amount, under the cards.
            var leader = Ui.Panel("Leader", body.transform, CardPalette.WithAlpha(Tokens.Colors.TextMuted, 0.55f), Surfaces.Dots);
            leader.type = Image.Type.Tiled;
            Ui.Place(leader.rectTransform, nameWidth, LedgerRowHeight / 2f + 14f, totalLeft - nameWidth - Tokens.Space.S, 4f);

            var slots = new List<RectTransform>();
            for (var i = 0; i < count; i++)
            {
                var slot = Ui.Rect($"Slot {i}", body.transform);
                slot.anchorMin = slot.anchorMax = new Vector2(0f, 0.5f);
                slot.pivot = new Vector2(0.5f, 0.5f);
                slot.sizeDelta = Vector2.zero;
                slot.anchoredPosition = new Vector2(nameWidth + cardWidth / 2f + i * step, 0f);
                slots.Add(slot);
            }

            var total = _style.Heading("Total", body.transform, "", Tokens.Type.Lead, colour: Tokens.Colors.Text);
            total.alignment = TextAlignmentOptions.Right;
            Ui.Place(total.rectTransform, totalLeft, 8f, totalWidth, 36f);
            // "waiting…" or "deciding…" sits on the leader, left of the amount.
            var state = _style.Body("State", body.transform, "", Tokens.Type.Caption, TextAlignmentOptions.Right, Tokens.Colors.TextMuted);
            Ui.Place(state.rectTransform, totalLeft - 230f, LedgerRowHeight / 2f - 14f, 220f, 26f);
            var stamp = ShowStamp(body.transform, totalLeft - 120f, LedgerRowHeight / 2f - 8f);
            var note = _style.Body("Note", body.transform, "", Tokens.Type.Caption, TextAlignmentOptions.Right, Tokens.Colors.TextMuted);
            note.textWrappingMode = TextWrappingModes.Normal;
            note.overflowMode = TextOverflowModes.Truncate;
            note.fontSizeMin = Tokens.Type.Interface(12f);
            note.enableAutoSizing = true;
            note.fontSizeMax = Tokens.Type.Caption;
            Ui.Place(note.rectTransform, totalLeft - 80f, 46f, totalWidth + 80f, LedgerRowHeight - 50f);
            view.AddRow(slots, LedgerCardScale, total, note, state, stamp);

            // A row its events pay fills as the cards land; one paid earlier shows its cards at once.
            var paidNow = playing && row.Event != null && index >= ledger.FirstNewRow;
            if (row.Owed != null) total.text = Crystals.Format(row.Owed.Value);
            if (paidNow) state.text = Notifications.LedgerState(PayerState.Paying);
            else if (row.State == PayerState.Paid) view.Fill(index);
            else if (row.State == PayerState.Paying)
            {
                // A payer still choosing what to pay with.
                state.text = Notifications.Deciding;
                state.color = Tokens.Colors.Warning;
            }
            else
            {
                state.text = Notifications.LedgerState(row.State);
                if (row.State == PayerState.Shielded) total.text = Crystals.Format(0);
            }
        }

        /// <summary>A rotated "NOTHING TO PAY" stamp, hidden until a payer's row shows they had nothing to pay with.</summary>
        private TMP_Text ShowStamp(Transform body, float centreX, float centreY)
        {
            const float stampWidth = 190f, stampHeight = 38f;
            var stamp = Ui.Text("Stamp", body, boldFont, Tokens.Type.Caption, LedgerStampColour, TextAlignmentOptions.Center, "NOTHING TO PAY");
            stamp.characterSpacing = 4f;
            stamp.textWrappingMode = TextWrappingModes.NoWrap;
            Ui.Place(stamp.rectTransform, centreX - stampWidth / 2f, centreY - stampHeight / 2f, stampWidth, stampHeight);
            stamp.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 8f);
            var frame = Ui.Panel("Stamp frame", stamp.transform, LedgerStampColour, Surfaces.StampFrame);
            Ui.Stretch(frame.rectTransform, -4f, -2f, -4f, -2f);
            stamp.gameObject.SetActive(false);
            return stamp;
        }

        /// <summary>
        /// The viewer's row while they pay, highlighted: places for the cards chosen so far (a chosen card is tapped to
        /// unchoose it), a large "Paid x / y" with a fill bar, and Pay, Undo and Raise Shields. Dropping a card on it chooses it.
        /// </summary>
        private void ShowViewerRow(ScreenModel screen, LedgerRow row, LedgerView view, RectTransform root, float left, float top,
            float width, float height, bool portrait)
        {
            var body = Ui.Panel("Your row", root, CardPalette.WithAlpha(Tokens.Colors.Accent, 0.1f), roundedSprite);
            Ui.Place(body.rectTransform, left, top, width, height);
            Highlight(body.gameObject, 1.5f, CardPalette.WithAlpha(Tokens.Colors.Accent, 0.7f));
            body.raycastTarget = true;
            var rect = body.rectTransform;
            _paymentDropArea = rect;
            _playControls.Add(rect);
            view.ViewerRow = rect;

            const float lineHeight = 120f;
            var nameWidth = portrait ? LedgerPortraitNameWidth : LedgerNameWidth;
            var lineTop = portrait ? Tokens.Space.S : (height - lineHeight) / 2f;
            ShowPayer(screen, row.Payer, rect, lineTop + (lineHeight - LedgerSwatch) / 2f - 12f, nameWidth, Notifications.PaymentOwes(row));

            var controlsWidth = portrait ? 0f : LedgerButtonsWidth + Tokens.Space.M;
            var paidWidth = portrait ? 190f : LedgerPaidWidth;
            var slotsLeft = nameWidth;
            var slotsWidth = width - nameWidth - paidWidth - controlsWidth - 2f * Tokens.Space.M;
            var cardWidth = CardWidth * LedgerChosenScale;
            var cardHeight = CardHeight * LedgerChosenScale;
            var slotCount = Mathf.Max(LedgerLeastSlots, row.Chosen.Count + 1);
            var step = Mathf.Min(cardWidth + LedgerCardGap, slotCount > 1 ? (slotsWidth - cardWidth) / (slotCount - 1) : 0f);
            var scale = Mathf.Min(LedgerChosenScale, (lineHeight - 8f) / CardHeight);
            cardWidth = CardWidth * scale;
            cardHeight = CardHeight * scale;
            var slots = Ui.Rect("Chosen", rect);
            Ui.Place(slots, slotsLeft, lineTop, slotsWidth, lineHeight);
            for (var i = 0; i < slotCount; i++)
            {
                var x = i * step;
                if (i < row.Chosen.Count)
                {
                    var card = row.Chosen[i];
                    var ghost = CreateGhost(card, slots);
                    ghost.name = $"Chosen {card}";
                    ghost.anchorMin = ghost.anchorMax = new Vector2(0f, 0.5f);
                    ghost.anchoredPosition = new Vector2(x + cardWidth / 2f, 0f);
                    ghost.localScale = new Vector3(scale, scale, 1f);
                    // A chosen card is tapped again, here as where it lies, to unchoose it.
                    var tap = Ui.Panel($"Unchoose {card.InstanceId}", slots, Color.clear);
                    tap.raycastTarget = true;
                    Ui.Place(tap.rectTransform, x, (lineHeight - cardHeight) / 2f, cardWidth, cardHeight);
                    var id = card.InstanceId;
                    tap.gameObject.AddComponent<Button>().onClick.AddListener(() => CardClicked?.Invoke(id));
                }
                else
                {
                    var outline = Ui.Panel("Empty slot", slots, CardPalette.WithAlpha(Tokens.Colors.Accent, 0.5f), Surfaces.DashedCardOutline);
                    Ui.Place(outline.rectTransform, x, (lineHeight - cardHeight) / 2f, cardWidth, cardHeight);
                }
            }

            var owed = row.Owed ?? 0;
            var paidLeft = width - controlsWidth - paidWidth - Tokens.Space.M;
            var paid = _style.Heading("Paid", rect, Notifications.LedgerPaid(row), Tokens.Type.Lead, colour: CardPalette.Crystal);
            paid.enableAutoSizing = true;
            paid.fontSizeMin = Tokens.Type.Caption;
            paid.fontSizeMax = Tokens.Type.Lead;
            Ui.Place(paid.rectTransform, paidLeft, lineTop + 30f, paidWidth, 44f);
            var track = Ui.Panel("Payment progress", rect, Tokens.Colors.Background, roundedSprite);
            Ui.Place(track.rectTransform, paidLeft, lineTop + 82f, paidWidth, 8f);
            var fill = Ui.Panel("Paid amount", track.transform, CardPalette.Crystal, roundedSprite);
            Ui.Place(fill.rectTransform, 0f, 0f, paidWidth * Mathf.Clamp01((float)row.ChosenTotal / Mathf.Max(1, owed)), 8f);

            var buttons = new List<HoloButton>
            {
                Tinted("PAY", CardPalette.Crystal, () => Confirmed?.Invoke(), StandardButtonWidth, screen.CanConfirm),
                Plain("UNDO", () => Undone?.Invoke(), 110f, screen.ChosenCards.Count > 0),
            };
            if (screen.ShieldPrompt != null) buttons.Add(RaiseShieldsButton(screen.CanRaiseShields));
            foreach (var button in buttons) button.transform.SetParent(rect, false);
            if (portrait)
            {
                // Pay and Undo side by side under the line, Raise Shields across the row under them.
                var buttonsTop = lineTop + lineHeight + Tokens.Space.S;
                var half = (width - 2f * Tokens.Space.M - Tokens.Space.S) / 2f;
                Ui.Place((RectTransform)buttons[0].transform, Tokens.Space.M + half + Tokens.Space.S, buttonsTop, half, LedgerButtonHeight);
                Ui.Place((RectTransform)buttons[1].transform, Tokens.Space.M, buttonsTop, half, LedgerButtonHeight);
                if (buttons.Count > 2)
                    Ui.Place((RectTransform)buttons[2].transform, Tokens.Space.M, buttonsTop + LedgerButtonHeight + Tokens.Space.S,
                        width - 2f * Tokens.Space.M, LedgerButtonHeight);
            }
            else
            {
                var buttonsLeft = width - LedgerButtonsWidth - Tokens.Space.M;
                var stack = buttons.Count * LedgerButtonHeight + (buttons.Count - 1) * Tokens.Space.S;
                var y = (height - stack) / 2f;
                foreach (var button in buttons)
                {
                    Ui.Place((RectTransform)button.transform, buttonsLeft, y, LedgerButtonsWidth, LedgerButtonHeight);
                    y += LedgerButtonHeight + Tokens.Space.S;
                }
            }
            view.AddRow(new List<RectTransform>(), LedgerChosenScale, null, null, null, null);
        }

        /// <summary>
        /// Marks the Planet Group a Tax Levy charged with its Tax: a frame and the amount over its column on the Holo Floor, or
        /// over its group under the Comm Pod of an opponent. Null when the group is not on screen.
        /// </summary>
        public GameObject MarkChargedGroup(PaymentLedger ledger)
        {
            if (ledger.ChargedSystem == null) return null;
            // The Tax Levy names the Star System, not which of the creditor's groups of it; the first is the one marked.
            var area = PlanetGroupOf(ledger.Creditor, ledger.ChargedSystem.Value, 0);
            if (area == null || area == TableOf(ledger.Creditor)) return null;
            var marker = Ui.Panel("Charged", area, CardPalette.WithAlpha(Tokens.Colors.Accent, 0.16f), roundedSprite);
            Ui.Stretch(marker.rectTransform, -4f, -4f, -4f, -4f);
            var outline = marker.gameObject.AddComponent<Outline>();
            outline.effectColor = Tokens.Colors.Accent;
            outline.effectDistance = new Vector2(3f, -3f);
            outline.useGraphicAlpha = false;
            var tag = Ui.Text("Tax", marker.transform, boldFont, Tokens.Type.Label, Tokens.Colors.Accent, TextAlignmentOptions.Center,
                $"TAX {Crystals.Format(ledger.ChargedTax)}");
            tag.enableAutoSizing = true;
            tag.fontSizeMin = Tokens.Type.Interface(10f);
            tag.fontSizeMax = Tokens.Type.Label;
            Ui.Place(tag.rectTransform, 0f, area.rect.height - 28f, area.rect.width, 24f);
            return marker.gameObject;
        }

        /// <summary>
        /// A chosen payment card lifts a little and shows a check in its corner, on the Holo Floor or in the Vault, so it
        /// reads as picked; tapping it again unchooses it.
        /// </summary>
        private static void MarkChosen(RectTransform card, bool lift = true)
        {
            if (lift) card.anchoredPosition += new Vector2(0f, ChosenLift);
            var badge = Ui.Panel("Chosen check", card, Tokens.Colors.Accent);
            badge.sprite = Surfaces.Disc;
            Ui.Place(badge.rectTransform, CardWidth - 64f, 8f, 56f, 56f);
            // The tick: a short and a long stroke.
            Stroke(badge.transform, new Vector2(-7f, -2f), 16f, -45f);
            Stroke(badge.transform, new Vector2(5f, 2f), 28f, 50f);
        }

        private const float ChosenLift = 18f;

        private static void Stroke(Transform parent, Vector2 centre, float length, float angle)
        {
            var stroke = Ui.Panel("Tick", parent, Tokens.Colors.Background);
            var rect = stroke.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = centre;
            rect.sizeDelta = new Vector2(length, 7f);
            rect.localRotation = Quaternion.Euler(0f, 0f, angle);
        }

        /// <summary>Opens the viewer's Vault bubble so cards can land in it, or closes it again; no effect while it is not drawn.</summary>
        public void SetVaultOpen(bool open) => _vaultBubble?.SetOpen(open);

        /// <summary>Whether the viewer's Vault bubble is open.</summary>
        public bool IsVaultOpen => _vaultBubble != null && _vaultBubble.IsOpen;

        /// <summary>The Planet Group <paramref name="owner"/> holds <paramref name="card"/> in now, as drawn, or their whole Table when it is not on screen.</summary>
        public RectTransform GroupAreaHolding(PlayerId owner, Card card)
        {
            var groups = _screen?.View != null && _screen.View.Tables.TryGetValue(owner, out var tables) ? tables : null;
            var index = groups == null ? -1 : groups.ToList().FindIndex(g => g.Cards.Any(c => c.InstanceId == card.InstanceId));
            return index < 0 ? PlanetGroupOf(owner, null, 0) : PlanetGroupOf(owner, groups[index].System, TableGroup.IndexInSystem(groups, index));
        }
    }

    /// <summary>
    /// The Payment Ledger on screen: a place for each card every payer handed over, their totals, states and notes, and,
    /// while the viewer pays, their row with its controls. Paid cards land in their places one by one and the totals follow.
    /// </summary>
    public sealed class LedgerView
    {
        private const float OpenDuration = 0.25f;
        private const float OpenScale = 0.92f;

        private readonly ScreenRenderer _renderer;
        private readonly CanvasGroup _group;
        private readonly List<List<RectTransform>> _slots = new List<List<RectTransform>>();
        private readonly List<float> _scales = new List<float>();
        private readonly List<List<int>> _landed = new List<List<int>>();
        private readonly List<TMP_Text> _totals = new List<TMP_Text>();
        private readonly List<TMP_Text> _notes = new List<TMP_Text>();
        private readonly List<TMP_Text> _states = new List<TMP_Text>();
        private readonly List<TMP_Text> _stamps = new List<TMP_Text>();
        private readonly Vector3 _fullScale;
        private GameObject _marker;

        public RectTransform Root { get; }

        /// <summary>The ledger this view draws.</summary>
        public PaymentLedger Ledger { get; }

        /// <summary>Whether it was laid out to play payments into (its newly paid rows start empty), rather than as it stands.</summary>
        public bool IsPlaying { get; }

        /// <summary>Whether it shows a demand that was not on screen before, so it opens with its animation.</summary>
        public bool IsNew { get; internal set; }

        /// <summary>The viewer's row while they pay: the Drop Zone for paying, with the chosen cards and the controls; null otherwise.</summary>
        public RectTransform ViewerRow { get; internal set; }

        public int RowCount => _slots.Count;

        /// <summary>Whether cards have landed in it: they are drawn at the receiver, hidden, until the ledger sends them on.</summary>
        public bool HoldsCards => _landed.Any(l => l.Count > 0);

        /// <summary>The instance ids of every card that has landed in it.</summary>
        public IEnumerable<int> HeldCards => _landed.SelectMany(l => l);

        internal LedgerView(ScreenRenderer renderer, PaymentLedger ledger, RectTransform root, CanvasGroup group, bool playing)
        {
            _renderer = renderer;
            Ledger = ledger;
            Root = root;
            _group = group;
            IsPlaying = playing;
            _fullScale = root.localScale;
        }

        internal void AddRow(List<RectTransform> slots, float scale, TMP_Text total, TMP_Text note, TMP_Text state, TMP_Text stamp)
        {
            _landed.Add(new List<int>());
            _slots.Add(slots);
            _scales.Add(scale);
            _totals.Add(total);
            _notes.Add(note);
            _states.Add(state);
            _stamps.Add(stamp);
        }

        /// <summary>The instance ids of the cards that have landed in row <paramref name="row"/> so far, in the order they landed.</summary>
        public IReadOnlyList<int> LandedCards(int row) => _landed[row];

        /// <summary>The total shown for row <paramref name="row"/>, as the text of its Total label.</summary>
        public string TotalText(int row) => _totals[row]?.text ?? "";

        /// <summary>The notes shown for row <paramref name="row"/> (overpaid, Planets, nothing to pay with); empty until its cards have landed.</summary>
        public string NoteText(int row) => _notes[row]?.text ?? "";

        /// <summary>Where the payer of row <paramref name="row"/> stands, as its State label says ("waiting…", "paid"…).</summary>
        public string StateText(int row) => _states[row]?.text ?? "";

        /// <summary>The place for the <paramref name="index"/>th card of row <paramref name="row"/>.</summary>
        public RectTransform Slot(int row, int index) => _slots[row][index];

        /// <summary>How large a card in a place of row <paramref name="row"/> is drawn, against <paramref name="layer"/>.</summary>
        public float CardScaleOn(int row, RectTransform layer) =>
            _scales[row] * Root.lossyScale.x / Mathf.Max(layer.lossyScale.x, 0.0001f);

        /// <summary>Marks the Planet Group the Tax Levy charged; removed with the ledger.</summary>
        public void MarkCharged()
        {
            if (_marker == null) _marker = _renderer.MarkChargedGroup(Ledger);
        }

        /// <summary>The ledger appearing: it grows and fades in, or only appears with Reduce Motion.</summary>
        public Sequence Open(bool animate)
        {
            if (!animate) return default;
            _group.alpha = 0f;
            return Sequence.Create()
                .Group(Tween.Alpha(_group, 0f, 1f, OpenDuration, Ease.OutCubic))
                .Group(Tween.Scale(Root, _fullScale * OpenScale, _fullScale, OpenDuration, Ease.OutCubic));
        }

        /// <summary>The ledger disappearing: it fades out, or goes at once with Reduce Motion.</summary>
        public Sequence Close(bool animate)
        {
            if (_marker != null) Object.Destroy(_marker);
            _marker = null;
            if (!animate)
            {
                _group.alpha = 0f;
                return default;
            }
            return Sequence.Create(Tween.Alpha(_group, _group.alpha, 0f, OpenDuration, Ease.InCubic));
        }

        /// <summary>Fills row <paramref name="row"/> at once with what its payer gave, and writes its notes.</summary>
        internal void Fill(int row)
        {
            for (var i = 0; i < Ledger.Rows[row].Given.Count; i++) Land(row, i);
            ShowNotes(row);
        }

        /// <summary>
        /// The <paramref name="index"/>th card of row <paramref name="row"/> has arrived: it stays in its place and the row's
        /// total counts up to it.
        /// </summary>
        public void Land(int row, int index)
        {
            var paid = Ledger.Rows[row];
            var face = _renderer.CreateGhost(paid.Given[index], _slots[row][index]);
            face.localPosition = Vector3.zero;
            face.localScale = new Vector3(_scales[row], _scales[row], 1f);
            _landed[row].Add(paid.Given[index].InstanceId);
            if (_totals[row] != null) _totals[row].text = Crystals.Format(paid.RunningTotals[index]);
        }

        /// <summary>Writes the total, state and notes of row <paramref name="row"/>: that the payer overpaid (no change is given), paid with Planets, or had nothing.</summary>
        public void ShowNotes(int row)
        {
            var paid = Ledger.Rows[row];
            if (_totals[row] != null) _totals[row].text = Crystals.Format(paid.Total);
            if (_notes[row] != null) _notes[row].text = Notifications.PaymentNotes(paid);
            // A payer with nothing to pay with gets the stamp instead of the note (the Rogue Planet note still explains why).
            var stamped = paid.GaveNothing && _stamps[row] != null;
            if (_stamps[row] != null) _stamps[row].gameObject.SetActive(stamped);
            if (stamped && _notes[row] != null) _notes[row].gameObject.SetActive(paid.HeldOnlyRoguePlanets);
            if (_states[row] != null)
                _states[row].text = stamped || (_notes[row] != null && _notes[row].text.Length > 0) ? "" : Notifications.LedgerState(paid.State);
        }

        /// <summary>Takes the ledger and its mark away at once.</summary>
        public void Destroy()
        {
            if (_marker != null) Object.Destroy(_marker);
            _marker = null;
            if (Root != null) Object.Destroy(Root.gameObject);
            _renderer.Forget(this);
        }
    }
}
