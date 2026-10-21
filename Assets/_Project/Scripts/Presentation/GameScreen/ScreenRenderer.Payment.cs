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
    /// The payment panel of <see cref="ScreenRenderer"/>: the middle-of-the-screen panel that plays back a Tax Levy, Bounty or
    /// Galactic Gala being paid. It draws what a <see cref="PaymentScene"/> states and decides nothing; the
    /// <see cref="EventPlayer"/> flies the cards in and out.
    /// </summary>
    public sealed partial class ScreenRenderer
    {
        private const float PaymentMaxWidth = 900f;
        private const float PaymentGutter = 24f;
        private const float PaymentPadding = Tokens.Space.L;
        private const float PaymentHeaderHeight = 40f;
        private const float PaymentRowHeight = 128f;
        private const float PaymentRowGap = Tokens.Space.S;
        private const float PaymentCardScale = 0.42f;
        private const float PaymentPlayedScale = 0.7f;
        private const float PaymentNameWidth = 190f;
        private const float PaymentTotalWidth = 160f;
        private const float PaymentSwatch = 56f;
        private const float PaymentCardGap = 6f;
        private static readonly Vector2 PaymentTagSize = new Vector2(300f, 52f);

        [Header("Payment panel art (placeholder in Art/Placeholders, see docs/art-list.md)")]
        [SerializeField] private Sprite paymentSparkSprite;

        /// <summary>The soft dot the payment trails and bursts are made of; null before the scene is built.</summary>
        public Sprite PaymentSpark => paymentSparkSprite != null ? paymentSparkSprite : planetDotSprite;

        /// <summary>The tint of a player's commPod, the same on the commPod itself and wherever the player is shown by it.</summary>
        internal static Color CommPodColour(PlayerId player) => Color.HSVToRGB((0.52f + 0.17f * player.Index) % 1f, 0.5f, 0.85f);

        /// <summary>The existing payment choice, over the map or in a phone's bottom sheet.</summary>
        private void ShowPaymentDecision(ScreenModel screen)
        {
            var payment = screen.View.PendingDecision as PaymentDecision;
            var action = (screen.View.PendingDecision as ShieldDecision)?.Action;
            var creditor = payment != null ? payment.Creditor : action.Player;
            var amount = payment != null ? payment.Amount : action.Amount;
            var played = action?.Card ?? screen.View.DiscardPile.LastOrDefault(c =>
                c.Definition.Kind == CardKind.RegionalTaxLevy || c.Definition.Kind == CardKind.UniversalTaxLevy
                || c.Definition.ActionType == ActionType.Bounty || c.Definition.ActionType == ActionType.GalacticGala);
            var planets = TableCards(screen.View.Tables[screen.Viewer]).ToArray();
            var paid = screen.Vault.Concat(planets).Where(c => screen.ChosenCards.Contains(c.InstanceId))
                .Sum(c => c.Definition.CashValue);
            var portrait = GetComponent<DeviceLayout>().Layout == ScreenLayout.Portrait;
            var area = overlayArea.rect;
            var width = Mathf.Min(780f, area.width - 32f);
            const float height = 608f;
            var dim = Ui.Panel("Payment dim", overlayArea, Tokens.Colors.Overlay);
            Ui.Stretch(dim.rectTransform);
            var panel = _style.Panel(portrait ? "Payment bottom sheet" : "Payment decision", overlayArea, raised: true, catchesClicks: true);
            var root = panel.rectTransform;
            Ui.Place(root, (area.width - width) / 2f, portrait ? area.height - height - 8f : (area.height - height) / 2f, width, height);
            _playControls.Add(root);
            _paymentDropArea = root;
            Glow(panel.gameObject);

            if (played != null)
            {
                var card = CreateGhost(played, root);
                card.name = "Played card";
                Ui.Place(card, 24f, 24f, CardWidth, CardHeight);
                card.localScale = Vector3.one * PaymentCardScale;
            }
            var title = _style.Heading("Charger", root, $"{screen.NameOf(creditor).ToUpperInvariant()} CHARGES YOU",
                Tokens.Type.Label, colour: CommPodColour(creditor));
            title.enableAutoSizing = true;
            title.fontSizeMin = Tokens.Type.Caption;
            title.fontSizeMax = Tokens.Type.Label;
            Ui.Place(title.rectTransform, 132f, 24f, width - 156f, 36f);
            var debt = _style.Heading("Amount", root, Crystals.Format(amount), Tokens.Type.Heading, colour: CardPalette.Crystal);
            Ui.Place(debt.rectTransform, 132f, 64f, width - 156f, 40f);
            var progress = _style.Body("Paid", root, $"Paid {Crystals.Format(paid)} / {Crystals.Format(amount)}", Tokens.Type.Label);
            Ui.Place(progress.rectTransform, 132f, 108f, width - 156f, 28f);
            var track = Ui.Panel("Payment progress", root, Tokens.Colors.Background, roundedSprite);
            Ui.Place(track.rectTransform, 132f, 144f, width - 156f, 8f);
            var fill = Ui.Panel("Paid amount", track.transform, CardPalette.Crystal, roundedSprite);
            Ui.Place(fill.rectTransform, 0f, 0f, (width - 156f) * Mathf.Clamp01((float)paid / Mathf.Max(1, amount)), 8f);

            var vaultLabel = _style.SectionLabel("Vault label", root, "YOUR VAULT");
            Ui.Place(vaultLabel.rectTransform, 24f, 176f, width - 48f, 28f);
            ShowPaymentAssets(screen, root, "Vault cards", screen.Vault, 208f, width);
            var planetLabel = _style.SectionLabel("Planets label", root, "OR YOUR PLANETS");
            Ui.Place(planetLabel.rectTransform, 24f, 352f, width - 48f, 28f);
            ShowPaymentAssets(screen, root, "Planet cards", planets, 384f, width);

            var buttons = new List<Button>
            {
                Plain("UNDO", () => CardClicked?.Invoke(screen.ChosenCards.Last()), 110f, screen.ChosenCards.Count > 0),
            };
            if (screen.ShieldPrompt != null) buttons.Add(RaiseShieldsButton(screen.CanRaiseShields));
            buttons.Add(Tinted("PAY", CardPalette.Crystal, () => Confirmed?.Invoke(), StandardButtonWidth, screen.CanConfirm));
            var buttonWidth = (width - 48f - (buttons.Count - 1) * 12f) / buttons.Count;
            for (var i = 0; i < buttons.Count; i++)
            {
                buttons[i].transform.SetParent(root, false);
                Ui.Place((RectTransform)buttons[i].transform, 24f + i * (buttonWidth + 12f), 532f, buttonWidth, ButtonHeight);
            }
        }

        private void ShowPaymentAssets(ScreenModel screen, RectTransform panel, string name, IReadOnlyList<Card> cards, float top, float width)
        {
            var viewport = Ui.Panel(name, panel, Color.clear);
            Ui.Place(viewport.rectTransform, 24f, top, width - 48f, 132f);
            viewport.raycastTarget = true;
            viewport.gameObject.AddComponent<RectMask2D>();
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            var content = Ui.Rect("Cards", viewport.transform);
            var cardWidth = CardWidth * PaymentCardScale;
            var contentWidth = Mathf.Max(width - 48f, cards.Count * (cardWidth + 12f));
            Ui.Place(content, 0f, 0f, contentWidth, 132f);
            scroll.viewport = viewport.rectTransform;
            scroll.content = content;
            scroll.horizontal = contentWidth > width - 48f;
            scroll.vertical = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            for (var i = 0; i < cards.Count; i++)
            {
                var placement = default(CardPlacement);
                foreach (var group in screen.View.Tables[screen.Viewer])
                    if (TableCards(new[] { group }).Any(c => c.InstanceId == cards[i].InstanceId)) placement = CardPlacement.In(group, cards[i]);
                var card = AddCard(content, cards[i], i * (cardWidth + 12f), 4f, PaymentCardScale, ClickFor(screen, cards[i]), placement);
                card.PlateOnTop = true;
                MarkForPayment(screen, card, cards[i]);
            }
            if (cards.Count == 0)
            {
                var empty = _style.Body("Empty", content, "No cards", Tokens.Type.Caption, colour: Tokens.Colors.TextMuted);
                Ui.Stretch(empty.rectTransform);
            }
        }

        /// <summary>
        /// Opens the payment panel for <paramref name="scene"/> in the middle of the overlay area, on <paramref name="layer"/>:
        /// the played card large, a header saying what is charged, and a row per payer with their commPod, name, what they owed
        /// and an empty place for each card they will hand over. The cards come in one by one (<see cref="PaymentPanelView.Land"/>).
        /// </summary>
        public PaymentPanelView CreatePaymentPanel(PaymentScene scene, RectTransform layer)
        {
            var screen = _screen;
            var scale = overlayArea.lossyScale.x / Mathf.Max(layer.lossyScale.x, 0.0001f);
            var available = overlayArea.rect.size * scale;
            var hasPlayed = scene.PlayedCard != null;
            var playedColumn = hasPlayed ? CardWidth * PaymentPlayedScale + PaymentPadding : 0f;
            var width = Mathf.Min(PaymentMaxWidth, available.x - 2f * PaymentGutter);
            var rows = scene.Rows.Count;
            var rowsHeight = rows * PaymentRowHeight + (rows - 1) * PaymentRowGap;
            var height = PaymentPadding * 2f + PaymentHeaderHeight + Mathf.Max(rowsHeight, hasPlayed ? CardHeight * PaymentPlayedScale : 0f);
            var fit = Mathf.Min(1f, (available.y - 2f * PaymentGutter) / height);

            var panel = _style.Panel("Payment panel", layer, raised: true);
            Highlight(panel.gameObject, 2f, CardPalette.WithAlpha(Tokens.Colors.Accent, 0.5f));
            var root = panel.rectTransform;
            root.anchorMin = root.anchorMax = new Vector2(0.5f, 0.5f);
            root.pivot = new Vector2(0.5f, 0.5f);
            root.sizeDelta = new Vector2(width, height);
            var centre = layer.InverseTransformPoint(overlayArea.TransformPoint(overlayArea.rect.center));
            root.anchoredPosition = (Vector2)centre - layer.rect.center;
            root.localScale = new Vector3(fit, fit, 1f);
            var group = root.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;

            var tagAt = layer.InverseTransformPoint(overlayArea.TransformPoint(
                new Vector3(overlayArea.rect.center.x, overlayArea.rect.yMax - PaymentTagSize.y, 0f)));
            var view = new PaymentPanelView(this, scene, root, group, PaymentCardScale * fit, ((Vector2)tagAt - layer.rect.center, PaymentTagSize));
            ShowPaymentHeader(screen, scene, root, width);
            if (hasPlayed) ShowPlayedCard(scene, root, height);

            var rowsLeft = PaymentPadding + playedColumn;
            var slotsLeft = rowsLeft + PaymentNameWidth;
            var slotsWidth = width - slotsLeft - PaymentTotalWidth - PaymentPadding;
            for (var r = 0; r < rows; r++)
            {
                var layout = new PaymentRowLayout(rowsLeft, PaymentPadding + PaymentHeaderHeight + r * (PaymentRowHeight + PaymentRowGap),
                    width - rowsLeft - PaymentPadding, slotsLeft - rowsLeft, slotsWidth);
                ShowPaymentRow(screen, scene.Rows[r], r, view, root, layout);
            }
            view.FillRowsBefore(scene.FirstNewRow);
            return view;
        }

        /// <summary>The label of a payment panel that has faded down to a tag: it fills the tag.</summary>
        internal TMP_Text CreatePaymentTag(RectTransform root, string text)
        {
            var tag = _style.Heading("Tag", root, text, Tokens.Type.Label, colour: Tokens.Colors.Accent);
            tag.alignment = TextAlignmentOptions.Center;
            Ui.Stretch(tag.rectTransform);
            return tag;
        }

        /// <summary>What is charged, such as "TAX LEVY  Draco  6 each  DOUBLE TAX x1", and who receives it.</summary>
        private void ShowPaymentHeader(ScreenModel screen, PaymentScene scene, RectTransform root, float width)
        {
            var title = Notifications.PaymentTitle(scene);
            var heading = _style.Heading("Title", root, title, Tokens.Type.Label, colour: Tokens.Colors.Accent);
            heading.alignment = TextAlignmentOptions.Left;
            Ui.Place(heading.rectTransform, PaymentPadding, PaymentPadding, width * 0.65f, PaymentHeaderHeight);
            var receiver = _style.Body("Receiver", root, $"to {screen.NameOf(scene.Creditor)}", Tokens.Type.Label, TextAlignmentOptions.Right,
                Tokens.Colors.TextMuted);
            Ui.Place(receiver.rectTransform, width * 0.65f, PaymentPadding, width * 0.35f - PaymentPadding, PaymentHeaderHeight);
        }

        /// <summary>The Tax Levy, Bounty or Galactic Gala that is being paid, large in the panel's left column.</summary>
        private void ShowPlayedCard(PaymentScene scene, RectTransform root, float height)
        {
            var card = CreateGhost(scene.PlayedCard, root);
            card.name = "Played card";
            card.anchorMin = card.anchorMax = new Vector2(0f, 0.5f);
            card.pivot = new Vector2(0.5f, 0.5f);
            card.anchoredPosition = new Vector2(PaymentPadding + CardWidth * PaymentPlayedScale / 2f, -PaymentHeaderHeight / 2f);
            card.localScale = new Vector3(PaymentPlayedScale, PaymentPlayedScale, 1f);
        }

        /// <summary>Where a payment panel row and its parts lie, in the panel's own units.</summary>
        private readonly struct PaymentRowLayout
        {
            public float Left { get; }
            public float Top { get; }
            public float Width { get; }
            public float NameWidth { get; }
            public float SlotsWidth { get; }

            public PaymentRowLayout(float left, float top, float width, float nameWidth, float slotsWidth)
            {
                Left = left;
                Top = top;
                Width = width;
                NameWidth = nameWidth;
                SlotsWidth = slotsWidth;
            }
        }

        private void ShowPaymentRow(ScreenModel screen, PaymentRow row, int index, PaymentPanelView view, RectTransform root, PaymentRowLayout layout)
        {
            var left = layout.Left;
            var top = layout.Top;
            var width = layout.Width;
            var nameWidth = layout.NameWidth;
            var slotsWidth = layout.SlotsWidth;
            var body = Ui.Panel($"Row {index}", root, CardPalette.WithAlpha(Tokens.Colors.Background, 0.45f), roundedSprite);
            Ui.Place(body.rectTransform, left, top, width, PaymentRowHeight);

            var swatch = Ui.Panel("Comm Pod", body.transform, CommPodColour(row.Payer));
            swatch.sprite = Or(planetDotSprite, roundedSprite);
            Ui.Place(swatch.rectTransform, Tokens.Space.S, (PaymentRowHeight - PaymentSwatch) / 2f, PaymentSwatch, PaymentSwatch);
            var initial = Ui.Text("Initial", swatch.transform, headingFont, 26f, Tokens.Colors.Background, TextAlignmentOptions.Center,
                screen.NameOf(row.Payer).Substring(0, 1).ToUpperInvariant());
            Ui.Stretch(initial.rectTransform);

            var textLeft = Tokens.Space.S + PaymentSwatch + Tokens.Space.S;
            var name = _style.Heading("Name", body.transform, screen.NameOf(row.Payer), Tokens.Type.Label, colour: Tokens.Colors.Text);
            name.fontStyle = FontStyles.UpperCase;
            name.alignment = TextAlignmentOptions.Left;
            Ui.Place(name.rectTransform, textLeft, PaymentRowHeight / 2f - 30f, nameWidth - textLeft, 28f);
            var owesText = Notifications.PaymentOwes(row);
            if (owesText != null)
            {
                var owes = _style.Body("Owes", body.transform, owesText, Tokens.Type.Caption, TextAlignmentOptions.Left, Tokens.Colors.TextMuted);
                Ui.Place(owes.rectTransform, textLeft, PaymentRowHeight / 2f + 2f, nameWidth - textLeft, 26f);
            }

            var cardWidth = CardWidth * view.CardScaleInPanel;
            var step = row.Given.Count > 1 ? Mathf.Min(cardWidth + PaymentCardGap, (slotsWidth - cardWidth) / (row.Given.Count - 1)) : 0f;
            var slots = new List<RectTransform>();
            for (var i = 0; i < row.Given.Count; i++)
            {
                var slot = Ui.Rect($"Slot {i}", body.transform);
                slot.anchorMin = slot.anchorMax = new Vector2(0f, 0.5f);
                slot.pivot = new Vector2(0.5f, 0.5f);
                slot.sizeDelta = Vector2.zero;
                slot.anchoredPosition = new Vector2(nameWidth + cardWidth / 2f + i * step, 0f);
                slots.Add(slot);
            }

            var totalLeft = nameWidth + slotsWidth;
            var total = _style.Heading("Total", body.transform, Crystals.Format(0), Tokens.Type.Lead, colour: Tokens.Colors.Accent);
            total.alignment = TextAlignmentOptions.Right;
            Ui.Place(total.rectTransform, totalLeft, 14f, width - totalLeft - Tokens.Space.M, 36f);
            var note = _style.Body("Note", body.transform, "", Tokens.Type.Caption, TextAlignmentOptions.Right, Tokens.Colors.TextMuted);
            note.textWrappingMode = TextWrappingModes.Normal;
            note.overflowMode = TextOverflowModes.Truncate;
            Ui.Place(note.rectTransform, totalLeft - 40f, 54f, width - totalLeft + 40f - Tokens.Space.M, PaymentRowHeight - 58f);
            view.AddRow(slots, total, note);
        }

        /// <summary>
        /// Marks the Planet Group a Tax Levy charged with its Tax: a frame and the amount over its node on the rail, or over
        /// its small orbit under the commPod of an opponent. Null when the group is not on screen.
        /// </summary>
        public GameObject MarkChargedGroup(PaymentScene scene)
        {
            if (scene.ChargedSystem == null) return null;
            // The Tax Levy names the Star System, not which of the creditor's groups of it; the first is the one marked.
            var area = PlanetGroupOf(scene.Creditor, scene.ChargedSystem.Value, 0);
            if (area == null || area == TableOf(scene.Creditor)) return null;
            var marker = Ui.Panel("Charged", area, CardPalette.WithAlpha(Tokens.Colors.Accent, 0.16f), roundedSprite);
            Ui.Stretch(marker.rectTransform, -4f, -4f, -4f, -4f);
            var outline = marker.gameObject.AddComponent<Outline>();
            outline.effectColor = Tokens.Colors.Accent;
            outline.effectDistance = new Vector2(3f, -3f);
            outline.useGraphicAlpha = false;
            var tag = Ui.Text("Tax", marker.transform, boldFont, Tokens.Type.Label, Tokens.Colors.Accent, TextAlignmentOptions.Center,
                $"TAX {Crystals.Format(scene.ChargedTax)}");
            tag.enableAutoSizing = true;
            tag.fontSizeMin = 10f;
            tag.fontSizeMax = Tokens.Type.Label;
            Ui.Place(tag.rectTransform, 0f, area.rect.height - 28f, area.rect.width, 24f);
            return marker.gameObject;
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
    /// The open payment panel: places for the cards each payer hands over, their running totals and notes. The cards land in
    /// the places one by one and the totals follow.
    /// </summary>
    public sealed class PaymentPanelView
    {
        private const float OpenDuration = 0.25f;
        private const float OpenScale = 0.92f;

        private readonly ScreenRenderer _renderer;
        private readonly PaymentScene _scene;
        private readonly CanvasGroup _group;
        private readonly List<List<RectTransform>> _slots = new List<List<RectTransform>>();
        private readonly List<List<int>> _landed = new List<List<int>>();
        private readonly List<TMP_Text> _totals = new List<TMP_Text>();
        private readonly List<TMP_Text> _notes = new List<TMP_Text>();
        private const float TagAlpha = 0.85f;

        private readonly Vector3 _fullScale;
        private readonly Vector2 _tagPosition;
        private readonly Vector2 _tagSize;
        private Vector2 _fullPosition;
        private Vector2 _fullSize;
        private TMP_Text _tag;
        private readonly List<GameObject> _hiddenForTag = new List<GameObject>();
        private GameObject _marker;

        public RectTransform Root { get; }

        /// <summary>How large a card in a place is drawn, against the layer the panel lies on.</summary>
        public float CardScale { get; }

        internal float CardScaleInPanel { get; }

        public int RowCount => _slots.Count;

        internal PaymentPanelView(ScreenRenderer renderer, PaymentScene scene, RectTransform root, CanvasGroup group, float cardScale,
            (Vector2 Position, Vector2 Size) tag)
        {
            _tagPosition = tag.Position;
            _tagSize = tag.Size;
            _renderer = renderer;
            _scene = scene;
            Root = root;
            _group = group;
            _fullScale = root.localScale;
            CardScale = cardScale;
            CardScaleInPanel = cardScale / Mathf.Max(root.localScale.x, 0.0001f);
        }

        /// <summary>Whether the panel is faded down to a small tag, because a decision is up.</summary>
        public bool IsTag => _tag != null && _tag.gameObject.activeSelf;

        /// <summary>
        /// Fades the panel down to a small tag at the top of the overlay area, naming the demand and how many have paid, so
        /// a Shields Window or payment decision can use the middle of the screen. <see cref="ShowFull"/> brings it back.
        /// </summary>
        public void ShowAsTag()
        {
            if (IsTag) return;
            _hiddenForTag.Clear();
            foreach (Transform child in Root)
            {
                if (!child.gameObject.activeSelf) continue;
                _hiddenForTag.Add(child.gameObject);
                child.gameObject.SetActive(false);
            }
            if (_tag == null) _tag = _renderer.CreatePaymentTag(Root, Notifications.PaymentTag(_scene));
            _tag.gameObject.SetActive(true);
            _fullSize = Root.sizeDelta;
            _fullPosition = Root.anchoredPosition;
            Root.sizeDelta = _tagSize;
            Root.anchoredPosition = _tagPosition;
            Root.localScale = Vector3.one;
            _group.alpha = TagAlpha;
        }

        /// <summary>The panel in full again, as it was before <see cref="ShowAsTag"/>.</summary>
        public void ShowFull()
        {
            if (!IsTag) return;
            _tag.gameObject.SetActive(false);
            foreach (var child in _hiddenForTag)
                if (child != null) child.SetActive(true);
            _hiddenForTag.Clear();
            Root.sizeDelta = _fullSize;
            Root.anchoredPosition = _fullPosition;
            Root.localScale = _fullScale;
            _group.alpha = 1f;
        }

        /// <summary>Fills the rows before <paramref name="row"/> at once with what their payers gave in earlier batches of events.</summary>
        internal void FillRowsBefore(int row)
        {
            for (var r = 0; r < row && r < RowCount; r++)
            {
                for (var i = 0; i < _scene.Rows[r].Given.Count; i++) Land(r, i);
                ShowNotes(r);
            }
        }

        /// <summary>The scene this panel plays.</summary>
        public PaymentScene Scene => _scene;

        /// <summary>The instance ids of the cards that have landed in row <paramref name="row"/> so far, in the order they landed.</summary>
        public IReadOnlyList<int> LandedCards(int row) => _landed[row];

        /// <summary>The total shown for row <paramref name="row"/>, as the text of its Total label.</summary>
        public string TotalText(int row) => _totals[row].text;

        /// <summary>The notes shown for row <paramref name="row"/> (overpaid, Planets, nothing to pay with); empty until its cards have landed.</summary>
        public string NoteText(int row) => _notes[row].text;

        internal void AddRow(List<RectTransform> slots, TMP_Text total, TMP_Text note)
        {
            _landed.Add(new List<int>());
            _slots.Add(slots);
            _totals.Add(total);
            _notes.Add(note);
        }

        /// <summary>The place for the <paramref name="index"/>th card of row <paramref name="row"/>.</summary>
        public RectTransform Slot(int row, int index) => _slots[row][index];

        /// <summary>Marks the Planet Group the Tax Levy charged; removed with the panel.</summary>
        public void MarkCharged() => _marker = _renderer.MarkChargedGroup(_scene);

        /// <summary>
        /// The panel appearing: it grows and fades in, or only appears with Reduce Motion, which leaves the cards moving.
        /// </summary>
        public Sequence Open(bool animate)
        {
            if (!animate) return default;
            _group.alpha = 0f;
            return Sequence.Create()
                .Group(Tween.Alpha(_group, 0f, 1f, OpenDuration, Ease.OutCubic))
                .Group(Tween.Scale(Root, _fullScale * OpenScale, _fullScale, OpenDuration, Ease.OutCubic));
        }

        /// <summary>The panel disappearing: it fades out, or goes at once with Reduce Motion.</summary>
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

        /// <summary>
        /// The <paramref name="index"/>th card of row <paramref name="row"/> has arrived: it stays in its place and the row's
        /// total counts up to it.
        /// </summary>
        public void Land(int row, int index)
        {
            var paid = _scene.Rows[row];
            var face = _renderer.CreateGhost(paid.Given[index], _slots[row][index]);
            face.localPosition = Vector3.zero;
            face.localScale = new Vector3(CardScaleInPanel, CardScaleInPanel, 1f);
            _landed[row].Add(paid.Given[index].InstanceId);
            _totals[row].text = Crystals.Format(paid.RunningTotals[index]);
        }

        /// <summary>Writes the notes of row <paramref name="row"/>: that the payer overpaid (no change is given), paid with Planets, or had nothing.</summary>
        public void ShowNotes(int row)
        {
            var paid = _scene.Rows[row];
            _totals[row].text = Crystals.Format(paid.Total);
            _notes[row].text = Notifications.PaymentNotes(paid);
        }

        /// <summary>Takes the panel and its mark away at once.</summary>
        public void Destroy()
        {
            if (_marker != null) Object.Destroy(_marker);
            _marker = null;
            if (Root != null) Object.Destroy(Root.gameObject);
        }
    }
}
