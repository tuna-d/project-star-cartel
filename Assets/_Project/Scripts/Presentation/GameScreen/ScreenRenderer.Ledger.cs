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
    /// played card and a row per payer, at its full size below the Comm Pods. It is the panel for watching the payments: the viewer
    /// pays on the Payment Sheet (<c>ScreenRenderer.PaymentSheet.cs</c>), which keeps the Ledger out of sight while it is up. It draws
    /// what a <see cref="PaymentLedger"/> states and decides nothing; the <see cref="EventPlayer"/> flies the cards in and out.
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

        private const float LedgerRowGap = 12f;

        /// <summary>The extra room between the header and the first row.</summary>
        private const float LedgerHeaderGap = 6f;
        private const float LedgerCardScale = 0.18f;
        private const float LedgerPlayedScale = 0.16f;
        private const float LedgerPortraitPlayedScale = 0.24f;
        private const float LedgerNameWidthCap = 170f;
        private const float LedgerNameCardGap = 12f;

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
            // The viewer pays on the Payment Sheet, which covers the Ledger: it is not drawn (or kept out of sight, when the cards earlier
            // payers gave are still in it) until the viewer has paid.
            if (!playing && screen.PaymentSheet != null)
            {
                if (current != null && current.HoldsCards && shown != null && SameDemand(current.Ledger, shown)) current.SetHidden(true);
                else CloseLedger();
                return;
            }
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

            // Landscape: in a narrow window the sheet would reach over the Pause button and the Move Log pill, so it stays clear of them.
            var landscapeSide = into != null ? LedgerGutter : Mathf.Max(LedgerGutter, GameAreas.SideControlsInset);
            var width = portrait ? area.width - 2f * Tokens.Space.M : Mathf.Min(LedgerMaxWidth, area.width - 2f * landscapeSide);
            var hasPlayed = ledger.PlayedCard != null;
            var playedScale = portrait ? LedgerPortraitPlayedScale : LedgerPlayedScale;
            var header = portrait ? 80f : 48f;
            var headerToRows = LedgerRowGap + LedgerHeaderGap;
            var bottomPadding = LedgerPadding;
            var otherCount = ledger.Rows.Count;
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
            var height = LedgerPadding + bottomPadding + header + headerToRows
                + pillLines * LedgerRowHeight + Mathf.Max(0, pillLines - 1) * LedgerRowGap;
            var top = into != null ? HandoffLedgerTop : portrait ? GameAreas.PortraitLedgerTop : LedgerTop;
            var bottom = into != null ? intoBottom : TopLeft(handArea).y;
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
            for (var r = 0; r < ledger.Rows.Count; r++)
            {
                var y = rowTop + r / columns * (LedgerRowHeight + LedgerRowGap);
                ShowLedgerRow(ledger, ledger.Rows[r], r, view, root, LedgerPadding + r % columns * (pillWidth + LedgerRowGap), y, pillWidth,
                    names[r], nameRight, playing);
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

        /// <summary>Keeps the ledger out of sight (and out of the way of clicks) while the Payment Sheet covers it, or shows it again.</summary>
        internal void SetHidden(bool hidden)
        {
            _group.alpha = hidden ? 0f : 1f;
            _group.blocksRaycasts = !hidden;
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
