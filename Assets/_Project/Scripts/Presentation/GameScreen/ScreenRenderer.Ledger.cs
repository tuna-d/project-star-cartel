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
    /// played card and a row per payer. Both orientations draw a compact glass strip below the Comm Pods. It draws
    /// what a <see cref="PaymentLedger"/> states and decides nothing; the <see cref="EventPlayer"/> flies the cards in and
    /// out. While the viewer pays, their row holds the chosen cards, "Selected x / owes y", Undo, Auto-Pick, Raise Shields
    /// and Pay, and is the Drop Zone for paying.
    /// </summary>
    public sealed partial class ScreenRenderer
    {
        private const float LedgerMaxWidth = 1120f;
        private const float LedgerTop = 244f;
        private const float HandoffLedgerTop = 24f;
        private const float LedgerGutter = 24f;
        private const float LedgerPadding = 18f;
        private static readonly Color LedgerStampColour = CardPalette.Hex("#E24BD8");
        private const float LedgerRowHeight = 64f;
        private const float LedgerViewerRowHeight = 132f;

        /// <summary>
        /// The compact Ledger a paying viewer gets in landscape, which gives the Table tray under it the room: a slimmer header, little air between
        /// the header and the viewer's row, and less under the buttons. Its tiers are as tall as their content (see <see cref="ViewerRowHeight"/>).
        /// </summary>
        private const float LedgerCompactHeader = 40f, LedgerCompactHeaderGap = 6f, LedgerCompactBottomPadding = 10f;

        /// <summary>The air between the progress bar and the buttons under it, and under the buttons, in the compact Ledger.</summary>
        private const float LedgerTierGap = 10f, LedgerButtonsBottom = 12f;
        private const float LedgerRowGap = 12f;

        /// <summary>The extra room between the header and the first row.</summary>
        private const float LedgerHeaderGap = 6f;
        private const float LedgerCardScale = 0.18f;
        private const float LedgerChosenScale = 0.24f;
        private const float LedgerPlayedScale = 0.16f;
        private const float LedgerPortraitPlayedScale = 0.24f;
        private const float LedgerNameWidthCap = 170f;
        private const float LedgerNameCardGap = 12f;
        private const float LedgerUndoWidth = 100f, LedgerAutoPickWidth = 160f, LedgerShieldsWidth = 230f, LedgerPayWidth = 240f;
        private const float LedgerButtonHeight = 44f;
        private const float LedgerViewerEdge = 16f;
        private const float LedgerProgressHeight = 6f;

        /// <summary>The viewer row's "Selected x / owes y" line: its top, and its height at the default Text Size.</summary>
        private const float LedgerSelectedTop = 14f, LedgerSelectedBaseHeight = 32f;

        /// <summary>The air between the "Selected" line and the progress bar under it.</summary>
        private const float LedgerSelectedGap = 23f;

        /// <summary>The same air in the compact Ledger.</summary>
        private const float LedgerCompactSelectedGap = 10f;

        /// <summary>The "Selected" line's height: it grows with the player's Text Size like its type.</summary>
        private static float LedgerSelectedHeight => Tokens.Type.Scaled(LedgerSelectedBaseHeight);

        /// <summary>Where the payment progress bar lies: under the "Selected" line, which the Text Size makes taller.</summary>
        private float LedgerProgressTop => LedgerSelectedTop + LedgerSelectedHeight + (IsPortrait ? LedgerSelectedGap : LedgerCompactSelectedGap);

        /// <summary>
        /// The viewer's row without its outcome line: in portrait a fixed height, in landscape as tall as its two tiers need
        /// (the "Selected" line and the bar under it, then the buttons), so a larger Text Size grows it instead of crowding the buttons.
        /// </summary>
        private float ViewerRowHeight => IsPortrait
            ? LedgerViewerRowHeight
            : LedgerProgressTop + LedgerProgressHeight + LedgerTierGap + LedgerButtonHeight + LedgerButtonsBottom;

        /// <summary>The widest a payer pill grows in landscape, and the share of it the payer's name may take.</summary>
        private const float LedgerPillMaxWidth = 560f, LedgerNameShare = 0.42f;
        private const float LedgerOutcomeGap = 6f;
        private const float LedgerSwatch = 36f;
        private const float LedgerPayerInset = 12f;
        private const float LedgerNameLeft = LedgerPayerInset + LedgerSwatch + Tokens.Space.S;
        private const float LedgerCardGap = 8f;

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
            var hidden = ledgerUp && !IsPortrait;
            if (promptText != null) promptText.gameObject.SetActive(!hidden && !string.IsNullOrEmpty(promptText.text));
            if (systemsText != null) systemsText.gameObject.SetActive(!hidden);
            if (turnText != null) turnText.gameObject.SetActive(!hidden);
            if (playsArea != null) playsArea.gameObject.SetActive(!hidden);
            if (turnText != null && turnText.rectTransform.parent.Find(HudBand.Name) is Transform band) band.gameObject.SetActive(!hidden);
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
            var portrait = IsPortrait;
            var viewerRow = !playing && screen != null && screen.ViewerPays && screen.Ledger.DemandId == ledger.DemandId
                ? ledger.RowOf(screen.Viewer) : null;

            // Landscape: in a narrow window the sheet would reach over the Pause button and the Move Log pill, so it stays clear of them.
            var landscapeSide = into != null ? LedgerGutter : Mathf.Max(LedgerGutter, GameAreas.SideControlsInset);
            var width = portrait ? area.width - 2f * Tokens.Space.M : Mathf.Min(LedgerMaxWidth, area.width - 2f * landscapeSide);
            var hasPlayed = ledger.PlayedCard != null;
            var playedScale = portrait ? LedgerPortraitPlayedScale : LedgerPlayedScale;
            var compact = viewerRow != null && !portrait;
            var header = portrait ? 80f : compact ? LedgerCompactHeader : 48f;
            var headerToRows = compact ? LedgerCompactHeaderGap : LedgerRowGap + LedgerHeaderGap;
            var bottomPadding = compact ? LedgerCompactBottomPadding : LedgerPadding;
            var otherCount = ledger.Rows.Count - (viewerRow != null ? 1 : 0);
            // Two pills per line on desktop; a phone keeps each payer's cards and notes readable on a full line.
            var columns = portrait ? 1 : Mathf.Min(2, Mathf.Max(1, otherCount));
            var pillLines = Mathf.CeilToInt((float)otherCount / columns);
            var innerWidth = width - 2f * LedgerPadding;
            var pillWidth = (innerWidth - (columns - 1) * LedgerRowGap) / columns;
            if (!portrait) pillWidth = Mathf.Min(LedgerPillMaxWidth, pillWidth);
            var root = Ui.Rect("Payment Ledger", layer);
            var names = ledger.Rows.Select(row => CreatePayerName(screen, row.Payer, root)).ToArray();
            // Leave room for the cards, state and total even in the narrowest row.
            var nameCap = Mathf.Clamp(pillWidth * LedgerNameShare - LedgerNameLeft, 24f, LedgerNameWidthCap);
            var widestName = names.Select(name => name.GetPreferredValues().x).DefaultIfEmpty().Max();
            var nameRight = LedgerNameLeft + Mathf.Min(nameCap, Mathf.Ceil(widestName));
            var cardLeft = nameRight + LedgerNameCardGap;
            var outcome = viewerRow != null ? CreateLedgerOutcome(screen, root) : null;
            var outcomeWidth = innerWidth - cardLeft - LedgerViewerEdge;
            var outcomeHeight = outcome != null
                ? Mathf.Ceil(outcome.GetPreferredValues(outcome.text, outcomeWidth, float.PositiveInfinity).y) : 0f;
            var viewerHeight = ViewerRowHeight + (outcome != null ? outcomeHeight + 2f * LedgerOutcomeGap : 0f)
                + LedgerShieldsReasonRoom(screen);
            var height = LedgerPadding + bottomPadding + header + headerToRows
                + (viewerRow != null ? viewerHeight + (otherCount > 0 ? LedgerRowGap : 0f) : 0f)
                + pillLines * LedgerRowHeight + Mathf.Max(0, pillLines - 1) * LedgerRowGap;
            var portraitTop = viewerRow != null ? GameAreas.PortraitPayingLedgerTop : GameAreas.PortraitLedgerTop;
            var top = into != null ? HandoffLedgerTop : portrait ? portraitTop : LedgerTop;
            var bottom = into != null ? intoBottom : viewerRow != null ? TopLeft(tableArea).y : TopLeft(handArea).y;
            var room = Mathf.Max(200f, bottom - LedgerBottomGap - top);
            var fit = Mathf.Min(1f, room / height);

            Ui.Place(root, (area.width - width * fit) / 2f, top, width, height);
            root.localScale = new Vector3(fit, fit, 1f);
            var group = root.gameObject.AddComponent<CanvasGroup>();
            var view = new LedgerView(this, ledger, root, group, playing);
            ModalGlass.Add(root, ledger.ChargedSystem.HasValue ? CardPalette.SystemColour(ledger.ChargedSystem.Value) : CardPalette.Action);

            ShowLedgerHeader(screen, ledger, root, width, hasPlayed ? CardWidth * playedScale + 12f : 0f, header);
            if (hasPlayed) ShowPlayedCard(ledger, root, playedScale);
            var rowTop = LedgerPadding + header + headerToRows;
            var pill = 0;
            // Keep the model's row indexes for payment playback even though the viewer is drawn first.
            for (var r = 0; r < ledger.Rows.Count; r++)
            {
                var row = ledger.Rows[r];
                if (row == viewerRow)
                {
                    ShowViewerRow(screen, row, view, root, LedgerPadding, rowTop, innerWidth, viewerHeight, names[r], nameRight);
                    if (outcome != null)
                    {
                        outcome.transform.SetParent(view.ViewerRow, false);
                        Ui.Place(outcome.rectTransform, cardLeft, LedgerProgressTop + LedgerProgressHeight + LedgerOutcomeGap,
                            outcomeWidth, outcomeHeight);
                    }
                }
                else
                {
                    var y = rowTop + (viewerRow != null ? viewerHeight + LedgerRowGap : 0f)
                        + pill / columns * (LedgerRowHeight + LedgerRowGap);
                    ShowLedgerRow(ledger, row, r, view, root,
                        LedgerPadding + pill % columns * (pillWidth + LedgerRowGap), y, pillWidth, names[r], nameRight, playing);
                    pill++;
                }
            }
            return view;
        }

        /// <summary>A hairline round a ledger row, so its lighter fill reads as a surface on the glass.</summary>
        private static void AddHairline(RectTransform row)
        {
            var line = Ui.Panel("Hairline", row, CardPalette.WithAlpha(Color.white, 0.08f), Surfaces.StampFrame);
            Ui.Stretch(line.rectTransform);
        }

        /// <summary>The compact title and the creditor, sharing a line on desktop and wrapping on a phone.</summary>
        private void ShowLedgerHeader(ScreenModel screen, PaymentLedger ledger, RectTransform root, float width, float left, float height)
        {
            var contentLeft = LedgerPadding + left;
            var available = width - contentLeft - LedgerPadding;
            var portrait = height > 48f;
            var titleWidth = portrait ? available : available * 0.6f;
            var heading = _style.Heading("Title", root, Notifications.PaymentTitle(ledger), Tokens.Type.Lead, colour: Tokens.Colors.Text);
            heading.alignment = TextAlignmentOptions.Left;
            heading.enableAutoSizing = true;
            heading.fontSizeMin = Tokens.Type.Caption;
            heading.fontSizeMax = Tokens.Type.Scaled(Tokens.Type.Lead);
            Ui.Place(heading.rectTransform, contentLeft, LedgerPadding, titleWidth, portrait ? 38f : height);
            var payableLeft = portrait ? contentLeft : contentLeft + titleWidth + 8f;
            var payableTop = LedgerPadding + (portrait ? 42f : 0f);
            var payableWidth = portrait ? available : available - titleWidth - 8f;
            var payable = _style.Heading("Payable to", root, "PAYABLE TO", Tokens.Type.Interface(12f), TextAlignmentOptions.Left, Tokens.Colors.TextMuted);
            payable.characterSpacing = 2f;
            Ui.Place(payable.rectTransform, payableLeft, payableTop, 116f, portrait ? 30f : height);
            var name = screen != null ? screen.NameOf(ledger.Creditor) : ledger.Creditor.ToString();
            var receiver = _style.Heading("Receiver", root, name, Tokens.Type.Label, TextAlignmentOptions.Right, CommPodColour(ledger.Creditor));
            receiver.fontStyle = FontStyles.UpperCase;
            receiver.enableAutoSizing = true;
            receiver.fontSizeMin = Tokens.Type.Caption;
            receiver.fontSizeMax = Tokens.Type.Scaled(Tokens.Type.Label);
            Ui.Place(receiver.rectTransform, payableLeft + 120f, payableTop, payableWidth - 120f, portrait ? 30f : height);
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

        private TMP_Text CreatePayerName(ScreenModel screen, PlayerId payer, Transform root)
        {
            var name = screen != null ? screen.NameOf(payer) : payer.ToString();
            var label = _style.Heading("Name", root, name, Tokens.Type.Caption, colour: Tokens.Colors.Text);
            label.fontStyle = FontStyles.UpperCase;
            label.richText = false;
            label.enableAutoSizing = false;
            return label;
        }

        /// <summary>The payer's Comm Pod and name at the left of a row.</summary>
        private void ShowPayer(PlayerId payer, Transform body, float top, TMP_Text name, float nameRight)
        {
            var avatar = PlayerAvatar.Create("Comm Pod", body, headingFont, CommPodColour(payer), PlayerAvatar.InitialOf(name.text), LedgerSwatch);
            Ui.Place(avatar.rectTransform, LedgerPayerInset, top, LedgerSwatch, LedgerSwatch);
            name.transform.SetParent(body, false);
            Ui.Place(name.rectTransform, LedgerNameLeft, top, nameRight - LedgerNameLeft, LedgerSwatch);
        }

        /// <summary>A payer's row as everyone sees it: their state, the cards they gave in places, their total and notes.</summary>
        private void ShowLedgerRow(PaymentLedger ledger, LedgerRow row, int index, LedgerView view, RectTransform root,
            float left, float top, float width, TMP_Text name, float nameRight, bool playing)
        {
            var body = Ui.Panel($"Row {index}", root, new Color(1f, 1f, 1f, 0.05f), roundedSprite);
            AddHairline(body.rectTransform);
            Ui.Place(body.rectTransform, left, top, width, LedgerRowHeight);
            ShowPayer(row.Payer, body.transform, 8f, name, nameRight);
            var cardLeft = nameRight + LedgerNameCardGap;
            const float totalWidth = 62f;
            var totalLeft = width - totalWidth - 8f;
            var slotsWidth = Mathf.Max(40f, width * 0.22f);
            var cardWidth = CardWidth * LedgerCardScale;
            var count = row.Given.Count;
            var step = count > 1 ? Mathf.Min(cardWidth + LedgerCardGap, (slotsWidth - cardWidth) / (count - 1)) : 0f;

            var slots = new List<RectTransform>();
            for (var i = 0; i < count; i++)
            {
                var slot = Ui.Rect($"Slot {i}", body.transform);
                slot.anchorMin = slot.anchorMax = new Vector2(0f, 0.5f);
                slot.pivot = new Vector2(0.5f, 0.5f);
                slot.sizeDelta = Vector2.zero;
                slot.anchoredPosition = new Vector2(cardLeft + cardWidth / 2f + i * step, 0f);
                slots.Add(slot);
            }

            var total = _style.Heading("Total", body.transform, "", Tokens.Type.Caption, colour: Tokens.Colors.Text);
            total.alignment = TextAlignmentOptions.Right;
            Ui.Place(total.rectTransform, totalLeft, 8f, totalWidth, 26f);
            var detailLeft = cardLeft + slotsWidth + 8f;
            var detailWidth = Mathf.Max(60f, totalLeft - detailLeft - 4f);
            var state = _style.Body("State", body.transform, "", Tokens.Type.Interface(16f), TextAlignmentOptions.Left, Tokens.Colors.TextMuted);
            Ui.Place(state.rectTransform, detailLeft, 8f, detailWidth, 26f);
            var stamp = ShowStamp(body.transform, detailLeft + detailWidth / 2f, 32f, row.State == PayerState.Shielded);
            stamp.enableAutoSizing = true;
            stamp.fontSizeMin = Tokens.Type.Interface(12f);
            stamp.fontSizeMax = Tokens.Type.Scaled(Tokens.Type.Interface(16f));
            Ui.Place(stamp.rectTransform, detailLeft, 8f, detailWidth, 44f);
            var note = _style.Body("Note", body.transform, "", Tokens.Type.Interface(14f), TextAlignmentOptions.Left, Tokens.Colors.TextMuted);
            note.textWrappingMode = TextWrappingModes.Normal;
            note.overflowMode = TextOverflowModes.Truncate;
            note.fontSizeMin = Tokens.Type.Interface(12f);
            note.enableAutoSizing = true;
            note.fontSizeMax = Tokens.Type.Scaled(Tokens.Type.Interface(14f));
            Ui.Place(note.rectTransform, detailLeft, 6f, detailWidth, 52f);
            view.AddRow(slots, LedgerCardScale, total, note, state, stamp);

            // A row its events pay fills as the cards land; one paid earlier shows its cards at once.
            var paidNow = playing && row.Event != null && index >= ledger.FirstNewRow;
            if (row.Owed != null) total.text = Crystals.Format(row.Owed.Value);
            if (paidNow) state.text = Notifications.LedgerState(PayerState.Paying);
            else if (row.State == PayerState.Paid) view.Fill(index);
            else if (row.State == PayerState.Shielded) view.ShowNotes(index);
            else if (row.State == PayerState.Paying)
            {
                // A payer still choosing what to pay with.
                state.text = Notifications.Deciding;
                state.color = Tokens.Colors.Warning;
            }
            else
            {
                state.text = Notifications.LedgerState(row.State);
            }
        }

        /// <summary>A rotated, framed stamp for a payer who gave nothing or whose shields cancelled the demand.</summary>
        private TMP_Text ShowStamp(Transform body, float centreX, float centreY, bool shielded)
        {
            const float stampWidth = 190f, stampHeight = 38f;
            var colour = shielded ? CardPalette.Shield : LedgerStampColour;
            var stamp = Ui.Text("Stamp", body, boldFont, Tokens.Type.Caption, colour, TextAlignmentOptions.Center,
                shielded ? "SHIELDED" : "NOTHING TO PAY");
            stamp.characterSpacing = 4f;
            stamp.textWrappingMode = TextWrappingModes.NoWrap;
            Ui.Place(stamp.rectTransform, centreX - stampWidth / 2f, centreY - stampHeight / 2f, stampWidth, stampHeight);
            stamp.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 8f);
            var frame = Ui.Panel("Stamp frame", stamp.transform, colour, Surfaces.StampFrame);
            Ui.Stretch(frame.rectTransform, -4f, -2f, -4f, -2f);
            if (shielded)
            {
                const float iconSize = 16f;
                stamp.margin = new Vector4(iconSize + 12f, 0f, 0f, 0f);
                var visual = library != null ? library.Find("action.raise-shields") : null;
                var icon = Ui.Panel("Shield icon", stamp.transform, colour, visual != null ? visual.IconForSize(iconSize) : null);
                icon.type = Image.Type.Simple;
                icon.preserveAspect = true;
                icon.rectTransform.anchorMin = icon.rectTransform.anchorMax = new Vector2(0f, 0.5f);
                icon.rectTransform.pivot = new Vector2(0f, 0.5f);
                icon.rectTransform.anchoredPosition = new Vector2(6f, 0f);
                icon.rectTransform.sizeDelta = new Vector2(iconSize, iconSize);
            }
            stamp.gameObject.SetActive(false);
            return stamp;
        }

        private TMP_Text CreateLedgerOutcome(ScreenModel screen, RectTransform root)
        {
            var outcome = screen.PaymentOutcome;
            if (outcome == null) return null;
            var line = _style.Body("Outcome", root, outcome, Tokens.Type.Interface(14f), TextAlignmentOptions.Left, Tokens.Colors.Warning);
            line.textWrappingMode = TextWrappingModes.Normal;
            line.enableAutoSizing = false;
            return line;
        }

        private static float LedgerShieldsReasonRoom(ScreenModel screen) =>
            screen?.RaiseShieldsDisabledReason != null ? RaiseShieldsReasonGap + RaiseShieldsReasonHeight : 0f;

        /// <summary>
        /// The viewer's row while they pay, in two tiers (docs/art/v0774-polish, tab 8, option 2). Top: their name,
        /// the cards picked so far as small cards each with a × that takes it back (nothing, no empty slots, until
        /// something is picked) and "Selected x / owes y" over a wide bar, gold until the picks cover the debt and green after.
        /// Bottom, right-aligned 16 px apart: Undo, Auto-Pick, Raise Shields when it is offered and Pay, the largest, dimmed until
        /// the picks cover the debt or every payable card is picked. Dropping a card on the row picks it.
        /// </summary>
        private void ShowViewerRow(ScreenModel screen, LedgerRow row, LedgerView view, RectTransform root, float left, float top,
            float width, float height, TMP_Text name, float nameRight)
        {
            var body = Ui.Panel("Your row", root, new Color(1f, 1f, 1f, 0.05f), roundedSprite);
            Ui.Place(body.rectTransform, left, top, width, height);
            body.raycastTarget = true;
            AddHairline(body.rectTransform);
            var rect = body.rectTransform;
            _paymentDropArea = rect;
            _playControls.Add(rect);
            view.ViewerRow = rect;

            const float edge = LedgerViewerEdge, gap = 16f, topTier = LedgerSelectedTop, cardTop = 6f;
            ShowPayer(row.Payer, rect, topTier, name, nameRight);

            // The picked cards sit between the name and "Selected"; with none, "Selected" starts at once.
            var scale = Mathf.Min(LedgerChosenScale, 62f / CardHeight);
            var cardWidth = CardWidth * scale;
            var cardHeight = CardHeight * scale;
            var zoneLeft = nameRight + LedgerNameCardGap;
            var count = row.Chosen.Count;
            var zoneRoom = (width - zoneLeft - edge) * 0.4f;
            var step = count > 1 ? Mathf.Max(14f, Mathf.Min(cardWidth + LedgerCardGap, (zoneRoom - cardWidth) / (count - 1))) : 0f;
            var paidLeft = zoneLeft + (count == 0 ? 0f : cardWidth + (count - 1) * step + 24f);
            var paidWidth = width - paidLeft - edge - 4f;
            for (var i = 0; i < count; i++)
            {
                var card = row.Chosen[i];
                var x = zoneLeft + i * step;
                var ghost = CreateGhost(card, rect);
                ghost.name = $"Chosen {card}";
                ghost.anchorMin = ghost.anchorMax = new Vector2(0f, 1f);
                ghost.pivot = new Vector2(0.5f, 0.5f);
                ghost.anchoredPosition = new Vector2(x + cardWidth / 2f, -(cardTop + cardHeight / 2f));
                ghost.localScale = new Vector3(scale, scale, 1f);
                var id = card.InstanceId;
                // The card itself is tapped to take it back too, as the card lying lifted in the Table is.
                var tap = Ui.Panel($"Unchoose {id}", rect, Color.clear);
                tap.raycastTarget = true;
                Ui.Place(tap.rectTransform, x, cardTop, cardWidth, cardHeight);
                tap.gameObject.AddComponent<Button>().onClick.AddListener(() => CardClicked?.Invoke(id));
                ShowTakeBack(rect, x + cardWidth, cardTop, id);
            }

            var owed = row.Owed ?? 0;
            var covered = row.ChosenTotal >= owed;
            var paidColour = covered ? CardPalette.Hex("#5FD36A") : CardPalette.Crystal;
            // "Selected x / owes y": "Paid" is only for after the payment is made. Once something is selected, a line says where
            // it goes and what is overpaid.
            var selected = _style.Heading("Selected", rect, Notifications.LedgerSelected(row), Tokens.Type.Lead, TextAlignmentOptions.Left, paidColour);
            selected.enableAutoSizing = true;
            selected.fontSizeMin = Tokens.Type.Caption;
            selected.fontSizeMax = Tokens.Type.Scaled(Tokens.Type.Lead);
            Ui.Place(selected.rectTransform, paidLeft, topTier, paidWidth, LedgerSelectedHeight);
            var track = Ui.Panel("Payment progress", rect, CardPalette.Hex("#2A3354"), roundedSprite);
            Ui.Place(track.rectTransform, paidLeft, LedgerProgressTop, paidWidth, LedgerProgressHeight);
            var fill = Ui.Panel("Paid amount", track.transform, paidColour, roundedSprite);
            Ui.Place(fill.rectTransform, 0f, 0f, paidWidth * Mathf.Clamp01((float)row.ChosenTotal / Mathf.Max(1, owed)), LedgerProgressHeight);

            // Bottom tier: right-aligned, 16 px apart, Pay widest. A phone's narrower room shrinks them together.
            var undo = Quiet("UNDO", () => Undone?.Invoke(), LedgerUndoWidth, screen.ChosenCards.Count > 0);
            var autoPick = Outlined("AUTO-PICK", Tokens.Colors.Accent, () => PaymentAutoPicked?.Invoke(),
                LedgerAutoPickWidth, screen.CanAutoPickPayment);
            var pay = Tinted("PAY", CardPalette.Crystal, () => Confirmed?.Invoke(), LedgerPayWidth, screen.CanConfirm);
            if (screen.CanConfirm) ShowPayAmount(pay, row.ChosenTotal);
            var shieldsColour = screen.CanRaiseShields ? CardPalette.Shield : Tokens.Colors.TextMuted;
            var shields = screen.ShieldPrompt != null
                ? Outlined("RAISE SHIELDS", shieldsColour, () => ShieldsRaised?.Invoke(), LedgerShieldsWidth, screen.CanRaiseShields) : null;
            var buttons = shields != null ? new[] { undo, autoPick, shields, pay } : new[] { undo, autoPick, pay };
            var room = width - 2f * edge - (buttons.Length - 1) * gap;
            var widths = LedgerButtonWidths(buttons, room);
            var buttonX = width - edge;
            var buttonsTop = height - LedgerButtonHeight - LedgerButtonsBottom - LedgerShieldsReasonRoom(screen);
            for (var i = buttons.Length - 1; i >= 0; i--)
            {
                var buttonWidth = widths[i];
                buttonX -= buttonWidth;
                buttons[i].transform.SetParent(rect, false);
                Ui.Place((RectTransform)buttons[i].transform, buttonX, buttonsTop, buttonWidth, LedgerButtonHeight);
                if (buttons[i] == shields)
                    ShowRaiseShieldsReason(screen, rect, buttonX, buttonsTop + LedgerButtonHeight, buttonWidth);
                buttonX -= gap;
            }
            view.AddRow(new List<RectTransform>(), LedgerChosenScale, null, null, null, null);
        }

        /// <summary>
        /// The widths of the row's buttons, left to right, in <paramref name="room"/>: each as wide as it wants to be when they all fit.
        /// Otherwise the room each has to spare beyond its label is taken back in proportion (Pay, the widest, gives the most), so no
        /// label is cut; only when even the bare labels do not fit do all of them shrink together.
        /// </summary>
        private static float[] LedgerButtonWidths(HoloButton[] buttons, float room)
        {
            var wanted = buttons.Select(b => ((RectTransform)b.transform).sizeDelta.x).ToArray();
            var least = buttons.Select((b, i) => Mathf.Min(wanted[i], LabelRoom(b))).ToArray();
            var over = wanted.Sum() - room;
            if (over <= 0f) return wanted;
            var slack = wanted.Sum() - least.Sum();
            if (slack >= over) return wanted.Select((w, i) => w - (w - least[i]) * over / slack).ToArray();
            var shrink = room / least.Sum();
            return least.Select(w => w * shrink).ToArray();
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

        /// <summary>The × at the top right of a picked card in the viewer's row, which takes that card back.</summary>
        private void ShowTakeBack(RectTransform row, float cardRight, float cardTop, int cardId)
        {
            const float size = 22f;
            var button = Ui.Panel($"Take back {cardId}", row, Tokens.Colors.SurfaceRaised, Surfaces.Disc);
            button.raycastTarget = true;
            Ui.Place(button.rectTransform, cardRight - size * 0.6f, cardTop - size * 0.4f, size, size);
            foreach (var angle in new[] { 45f, -45f })
            {
                var stroke = Ui.Panel("Cross", button.transform, Tokens.Colors.Text);
                var strokeRect = stroke.rectTransform;
                strokeRect.anchorMin = strokeRect.anchorMax = strokeRect.pivot = new Vector2(0.5f, 0.5f);
                strokeRect.anchoredPosition = Vector2.zero;
                strokeRect.sizeDelta = new Vector2(10f, 2f);
                strokeRect.localRotation = Quaternion.Euler(0f, 0f, angle);
            }
            var click = button.gameObject.AddComponent<Button>();
            click.targetGraphic = button;
            click.onClick.AddListener(() => CardClicked?.Invoke(cardId));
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
        public void SetVaultOpen(bool open)
        {
            if (_vaultBubble != null) _vaultBubble.SetOpen(open);
        }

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

        /// <summary>The ledger of the viewer's own payment glides back up: how long it takes, and how far past the screen's top edge it goes.</summary>
        private const float GlideDuration = 0.4f, GlideMargin = 40f;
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
        public string TotalText(int row) => _totals[row] != null ? _totals[row].text : "";

        /// <summary>The notes shown for row <paramref name="row"/> (overpaid, Planets, nothing to pay with); empty until its cards have landed.</summary>
        public string NoteText(int row) => _notes[row] != null ? _notes[row].text : "";

        /// <summary>Where the payer of row <paramref name="row"/> stands, as its State label says ("waiting…", "paid"…).</summary>
        public string StateText(int row) => _states[row] != null ? _states[row].text : "";

        /// <summary>The place for the <paramref name="index"/>th card of row <paramref name="row"/>.</summary>
        public RectTransform Slot(int row, int index) => _slots[row][index];

        /// <summary>How large a card in a place of row <paramref name="row"/> is drawn, against <paramref name="layer"/>.</summary>
        public float CardScaleOn(int row, RectTransform layer) =>
            _scales[row] * Root.lossyScale.x / Mathf.Max(layer.lossyScale.x, 0.0001f);

        /// <summary>The ledger appearing: it grows and fades in, or only appears with Reduce Motion.</summary>
        public Sequence Open(bool animate)
        {
            if (!animate) return default;
            _group.alpha = 0f;
            return Sequence.Create()
                .Group(Tween.Alpha(_group, 0f, 1f, OpenDuration, Ease.OutCubic))
                .Group(Tween.Scale(Root, _fullScale * OpenScale, _fullScale, OpenDuration, Ease.OutCubic));
        }

        /// <summary>
        /// The ledger disappearing: it fades out, or goes at once with Reduce Motion. With <paramref name="glideUp"/> (the
        /// viewer's own payment, whose ledger glided down to open) it glides back up off the top of the screen instead, the
        /// opening played backwards.
        /// </summary>
        public Sequence Close(bool animate, bool glideUp = false)
        {
            if (!animate)
            {
                _group.alpha = 0f;
                return default;
            }
            if (!glideUp) return Sequence.Create(Tween.Alpha(_group, _group.alpha, 0f, OpenDuration, Ease.InCubic));
            var from = Root.anchoredPosition;
            var above = -from.y + Root.rect.height * Mathf.Abs(Root.localScale.y) + GlideMargin;
            return Sequence.Create(Tween.UIAnchoredPosition(Root, from, from + new Vector2(0f, above), GlideDuration, Ease.InCubic));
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
            // Stamps occupy the space used by the row's state and notes.
            var stamped = (paid.GaveNothing || paid.State == PayerState.Shielded) && _stamps[row] != null;
            if (_stamps[row] != null) _stamps[row].gameObject.SetActive(stamped);
            if (_notes[row] != null) _notes[row].gameObject.SetActive(!stamped);
            if (_states[row] != null)
                _states[row].text = stamped || (_notes[row] != null && _notes[row].text.Length > 0) ? "" : Notifications.LedgerState(paid.State);
        }

        /// <summary>Takes the ledger away at once.</summary>
        public void Destroy()
        {
            if (Root != null)
            {
                // Destroy is deferred; a replaced pane must stop accepting input in this frame.
                Root.gameObject.SetActive(false);
                Object.Destroy(Root.gameObject);
            }
            _renderer.Forget(this);
        }
    }
}
