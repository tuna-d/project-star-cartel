using System;
using System.Collections.Generic;
using System.Linq;
using PrimeTween;
using StarCartel.GameCore;
using StarCartel.Interaction;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Serialization;
using UnityEngine.UI;

namespace StarCartel.Presentation
{
    /// <summary>
    /// Draws a <see cref="ScreenModel"/> on the space game screen: Comm Pods above the Holo Floor, the hand on the
    /// planet rim, the Vault and Move Log bubbles, the deck and the Played Pile. Above them sit the opened drawers,
    /// the Played Pile's cards, the selected card enlarged beside its play menu and the
    /// bar for choosing a Star System, a player or a card on a Table, confirming a play, discarding or paying, or
    /// the shield prompt, or once the game is over the winner screen; or, instead of all that, the
    /// Handoff Screen. Redraws everything on each call, holds no rules and reports clicks through its events; a card
    /// can be enlarged in the <see cref="CardZoom"/> with right click or a touch long press. While auto-play is on, a
    /// badge over everything says so. In the Spectator View every opponent's hand shows in their Comm Pod, and a badge says so.
    /// The areas are laid out by Star Cartel → Build Game Scene.
    /// </summary>
    public sealed partial class ScreenRenderer : MonoBehaviour
    {
        private const float CardWidth = 200f;
        private const float CardHeight = 280f;
        private const float TableCardScale = 0.5f;

        /// <summary>The width of the outline on a card an AI Player played, as it shows: that of a selected Table card.</summary>
        private const float PlayedOutlineWidth = 8f * TableCardScale;
        private const float ChipWidth = 176f;
        private const float ChipHeight = 56f;
        /// <summary>Height of the larger heading row above the Vault and the Hand.</summary>
        private const float AreaHeadingHeight = 32f;
        private const float Gap = Tokens.Space.M;
        private const float Raised = 28f;
        // The hand fans along the planet rim: cards expose FanStepShare of a card, and the fan keeps FanEdgeReserve
        // free across the screen for rotated corners and hover growth. The middle sits FanDip below the ends' curve.
        private const float FanStepShare = 0.8f;
        private const float FanEdgeReserve = 160f;
        private const float FanTiltDegrees = 8f;
        private const float FanDip = 12f;
        // The Auto-sort control keeps a full touch target beside the hand.
        private const float AutoSortSize = 56f;
        private const float HandStripHeight = 30f;

        /// <summary>The least height of the status line, one line of its type at the default Text Size; it grows with the Text Size.</summary>
        private static float StatusLineMinHeight => Tokens.Type.Scaled(30f);
        private const float HandStripGap = 12f;
        private const float MenuWidth = 300f;
        private const float ButtonHeight = 52f;

        /// <summary>The room a bar button leaves around its label, on each side.</summary>
        private const float ButtonPadding = Tokens.Space.L;
        private const float BarHeight = 68f;

        private const float BarButtonMargin = 8f;
        private const float BarBottom = 350f;

        /// <summary>How far a portrait screen's bar reaches down into the hand area's top, over the room the HAND readout leaves there.</summary>
        private const float PortraitBarSink = 36f;

        /// <summary>
        /// How far above the screen's foot the bar of the step a play or decision is at lies: a fixed height in landscape, where the hand has
        /// its fixed place, and in portrait over the top of the taller hand area, so it never lies over the cards.
        /// </summary>
        private float BarBottomNow
        {
            get
            {
                if (!IsPortrait) return BarBottom;
                var hand = GameAreas.LocalRect(overlayArea, handArea);
                return hand.yMax - overlayArea.rect.yMin - PortraitBarSink;
            }
        }

        /// <summary>How large the selected card is drawn beside its play menu, as a share of the zoomed card.</summary>
        private const float SelectedCardScale = 0.85f;

        /// <summary>How small an opponent's open hand is drawn in their panel's header, in the Spectator View.</summary>
        private const float OpenHandScale = 0.19f;

        private const float MiniCaptionHeight = 18f;
        private const float MiniCardWidth = 78f;
        private const float MiniCardHeight = 46f;

        /// <summary>The name plate across the top of a small card: each card of a fan shows it, and a little of its body.</summary>
        private const float MiniPlateHeight = 20f;

        /// <summary>A small card's face lies this far inside its frame; its name's size range, and how far it lies in from the plate's edge (less on a split plate).</summary>
        private const float MiniFaceInset = 2f;
        private const float MiniNameSize = 13f * Tokens.Type.InterfaceScale;
        private const float MiniNameMinSize = 8f * Tokens.Type.InterfaceScale;
        private const float MiniNameInset = 7f;
        private const float MiniSplitNameInset = 2f;

        /// <summary>
        /// How far each small card of a fan lies below the one before, at most: enough to show its name plate. The
        /// small cards are short, so a Planet Group of four fans out in full under the panel's header.
        /// </summary>
        private const float MiniCardStep = 24f;

        private const float MiniGap = 8f;
        private const float MiniPadding = 14f;

        /// <summary>Where an opponent's open hand starts in their panel, as a share of its width.</summary>
        private const float OpenHandLeft = 0.6f;

        /// <summary>How far each card of the Vault lies below the one before, at most: enough to show its value and name.</summary>
        private const float VaultCardStep = 48f;

        /// <summary>How far each card of a Planet Group lies below the one before on the viewer's Table, at most.</summary>
        private const float TableCardStep = 44f;

        /// <summary>Where the payment bar sits: over the hand, which cannot be used while paying, so the Table stays clickable.</summary>
        private const float LowBarBottom = 140f;

        // Minimum widths of the bar and overlay buttons (a longer label widens its button).
        private const float SystemButtonWidth = 132f;
        private const float DismissButtonWidth = 150f;
        private const float PlayerButtonWidth = 160f;
        private const float StandardButtonWidth = 170f;
        private const float RaiseShieldsButtonWidth = 230f;
        private const float ShieldsWindowWidth = 800f;
        private const float RoguePlanetButtonWidth = 250f;

        // The big announcement screens (hand-off, game over): a small heading, a Display title and a note under it.
        private const float HeadingHeight = 36f;
        private const float TitleHeight = 112f;
        private const float NoteHeight = 32f;
        private const float BigButtonHeight = 64f;
        private const float HandoffTop = 170f;
        private const float HandoffTitleOffset = 40f;
        private const float HandoffNoteOffset = 156f;
        private const float HandoffButtonOffset = 236f;
        private const float HandoffButtonWidth = 360f;
        private const float WinnerHeadingTop = 70f;
        private const float WinnerTitleTop = 106f;
        private const float WinnerNoteTop = 222f;
        private const float WinnerSystemsTop = 280f;
        private const float WinnerButtonWidth = 300f;
        private const float WinnerButtonsBottom = 150f;
        private const float WinnerCardScale = 0.85f;
        private const float WinnerCardStep = CardView.PlateOnTopReveal * WinnerCardScale;
        private const float SummaryWidth = 1000f;

        /// <summary>The room kept at each side of the Game Summary on a narrow screen: the winner frame's margin and a little more.</summary>
        private const float SummaryMargin = Tokens.Space.Xl + Tokens.Space.M;
        private const float SummaryColumnWidth = 170f;
        private const float SummaryRowHeight = 44f;
        private const float SummaryMinRowHeight = 28f;
        private const float SummaryWinnerFill = 0.2f;
        private const float SummaryRowFill = 0.6f;


        /// <summary>How long a card let go on no Drop Zone takes to fly back to its place in the hand.</summary>
        private const float ReturnDuration = 0.22f;

        [Header("Cards")]
        [SerializeField] private CardView cardPrefab;
        [SerializeField] private CardVisualLibrary library;

        [Header("Style")]
        [SerializeField] private TMP_FontAsset headingFont;
        [SerializeField] private TMP_FontAsset bodyFont;
        [SerializeField] private TMP_FontAsset boldFont;
        [SerializeField] private Sprite roundedSprite;

        [Header("Areas")]
        [FormerlySerializedAs("opponentsArea")] [SerializeField] private RectTransform commPodsArea;
        [SerializeField] private RectTransform tableArea;
        [SerializeField] private RectTransform vaultArea;
        private VaultBubble _vaultBubble;

        /// <summary>Whether the screen is laid out for portrait; landscape when there is no <see cref="DeviceLayout"/>.</summary>
        private bool IsPortrait => TryGetComponent<DeviceLayout>(out var device) && device.Layout == ScreenLayout.Portrait;
        [SerializeField] private RectTransform handArea;

        [Header("Middle")]
        [SerializeField] private TMP_Text turnText;
        [SerializeField] private TMP_Text systemsText;
        [Tooltip("Three play pips beside the centred turn title, filled for plays left.")]
        [SerializeField] private RectTransform playsArea;
        [SerializeField] private RectTransform drawPileArea;
        [SerializeField] private RectTransform playedPileArea;
        [Tooltip("Placeholders in Art/Placeholders, see docs/art-list.md.")]
        [SerializeField] private Sprite cardBackEmblemSprite;
        [SerializeField] private Sprite cardBackSprite;
        [SerializeField] private Sprite vaultDoorSprite;
        [SerializeField] private MoveLogView moveLogView;
        [SerializeField] private TMP_Text promptText;
        [SerializeField] private TMP_Text rejectionText;
        [SerializeField] private Button endTurnButton;

        [Header("Over the table")]
        [SerializeField] private RectTransform overlayArea;
        [SerializeField] private CardZoom zoom;

        [Tooltip("Covers the safe area while the Handoff Screen hides the game; its cover reaches over the whole screen.")]
        [SerializeField] private RectTransform handoffArea;

        /// <summary>A selectable card was clicked, by instance id.</summary>
        public event Action<int> CardClicked;

        /// <summary>The viewer picked up a hand card to drag it.</summary>
        public event Action HandCardPickedUp;

        /// <summary>A card of the viewer's hand, by instance id, was dragged to a new position in it, by index.</summary>
        public event Action<int, int> HandCardMoved;

        /// <summary>A dragged card was dropped on a Drop Zone, or outside every zone (null) while choosing payment.</summary>
        public event Action<int, DropZone?> CardDropped;

        /// <summary>The Auto-sort toggle over the hand was clicked: Auto-sort is to be turned on (true) or off.</summary>
        public event Action<bool> AutoSortToggled;

        /// <summary>An entry of the play menu was clicked, by index.</summary>
        public event Action<int> PlayChosen;

        public event Action<StarSystemId> SystemChosen;

        /// <summary>Unassigned, outside every Star System, was chosen for the Rogue Planet being moved.</summary>
        public event Action UnassignedChosen;

        /// <summary>A player was chosen as the target of the play being made.</summary>
        public event Action<PlayerId> PlayerChosen;

        public event Action Confirmed;
        public event Action Cancelled;

        /// <summary>Undo was clicked in the Payment Ledger: every card chosen so far goes back.</summary>
        public event Action Undone;

        /// <summary>Auto-Pick was clicked in the viewer's Payment Ledger row.</summary>
        public event Action PaymentAutoPicked;

        /// <summary>The player continued from the Shields Window, raising no shields.</summary>
        public event Action ActionAccepted;

        /// <summary>The player to answer an action played a Raise Shields.</summary>
        public event Action ShieldsRaised;

        /// <summary>The player who received a Planet chose where it goes: true on an Unassigned Rogue Planet, false as usual.</summary>
        public event Action<bool> ReceivedPlanetPlaced;

        /// <summary>The player the Handoff Screen names confirmed they are at the screen.</summary>
        public event Action HandoffConfirmed;

        /// <summary>The piles in the middle were clicked: the Played Pile's cards are to be shown.</summary>
        public event Action PlayedPileInspected;

        /// <summary>The enlarged Table or the Played Pile was closed.</summary>
        public event Action InspectionClosed;

        /// <summary>"Play again" was clicked on the winner screen.</summary>
        public event Action PlayAgainChosen;

        /// <summary>"Main menu" was clicked on the winner screen.</summary>
        public event Action MainMenuChosen;

        /// <summary>Whether the cards in the viewer's hand sway; the game screen turns it off for Reduce Motion (see <see cref="Feedback.HandSways"/>).</summary>
        public bool HandSways { get; set; } = true;

        /// <summary>Whether Reduce Motion is on: a dragged card that is let go on no Drop Zone then snaps back instead of flying.</summary>
        public bool ReduceMotion { get; set; }

        /// <summary>Whether a decision is open on the screen drawn last: the Payment Ledger or a decision panel. Sky Traffic starts no dogfight then.</summary>
        public bool DecisionOpen => _screen != null
            && (_screen.Ledger != null || _screen.LedgersToPlay.Count > 0 || _screen.Panel != DecisionPanel.None);

        /// <summary>The Drop Zones lit while a card is held; made on first use, once the scene's areas and fonts are set.</summary>
        private DropLights _dropLights;

        private DropLights Lights => _dropLights ??= new DropLights(DropAreaOf, roundedSprite, boldFont, Highlight, LandingGhostOf);

        /// <summary>The hand card being dragged now, and its id, so a redraw can hand the drag on to the card drawn in its place.</summary>
        private CardDrag _held;
        private int _heldId;
        private RectTransform _paymentDropArea;

        /// <summary>The flight of a card let go on no Drop Zone back to its place.</summary>
        private Tween _returnFlight;

        private readonly Dictionary<int, RectTransform> _handCards = new Dictionary<int, RectTransform>();
        private Sequence _handSlide;

        /// <summary>A landing slot opens quickly, independently of game event playback.</summary>
        private const float HandSlideDuration = 0.12f;


        /// <summary>The card views the screen draws with; a view is parked when its area is cleared and handed out again.</summary>
        private CardViewPool _pool;

        /// <summary>Every card drawn face up on the screen, by instance id.</summary>
        private readonly Dictionary<int, CardView> _cards = new Dictionary<int, CardView>();

        private readonly Dictionary<PlayerId, RectTransform> _commPods = new Dictionary<PlayerId, RectTransform>();

        /// <summary>Each player's Vault total as the screen shows it, so it can count up or down while events play.</summary>
        private readonly Dictionary<PlayerId, VaultReadout> _vaultReadouts = new Dictionary<PlayerId, VaultReadout>();
        private readonly Dictionary<(PlayerId Owner, StarSystemId System), RectTransform> _groupAreas = new Dictionary<(PlayerId, StarSystemId), RectTransform>();

        /// <summary>The columns of the viewer's own Planet Groups, by Drop Zone, and the one of their Unassigned Rogue Planets, as the Table draws them.</summary>
        private readonly Dictionary<DropZone, RectTransform> _groupDropAreas = new Dictionary<DropZone, RectTransform>();
        private RectTransform _unassignedDropArea;
        private PlayerId _viewer;
        private ScreenModel _screen;
        private bool _previewingPlayedPile;
        private RectTransform _playedPilePreview;
        private readonly List<RectTransform> _playControls = new List<RectTransform>();
        private readonly List<RaycastResult> _pointerHits = new List<RaycastResult>();

        /// <summary>The width the scene gives the turn title, which it shares with the plays pips.</summary>
        private float _turnRowWidth;

        /// <summary>Where the scene ends the prompt's row, as the prompt's right offset, without a rejection beside it.</summary>
        private float _promptRight;

        /// <summary>The Shields Window's countdown ring, which empties as its time runs out; null while the window is not shown.</summary>
        private Image _shieldsWindowRing;

        /// <summary>The whole seconds left, in the middle of <see cref="_shieldsWindowRing"/>.</summary>
        private TMP_Text _shieldsWindowSeconds;

        /// <summary>The design system's components, made of the fonts and rounded sprite set up in the scene.</summary>
        private UiStyle _style;

        /// <param name="autoPlaying">Whether auto-play is on, which the badge shows.</param>
        public void Render(ScreenModel screen, bool autoPlaying)
        {
            PreparePlayPicture(screen);
            if (screen.ShowsHandoffScreen || screen.Viewer != _viewer
                || screen.PlayedPile != null) ClosePlayedPilePreview();
            StopHandSlide();
            _returnFlight.Stop();
            StopPaymentMotion();
            var motion = PlanPaymentMotion(screen);
            Lights.Clear();
            var previous = _screen;
            ForgetSummariesFor(screen);
            ShowTurnRecap(screen);
            _screen = screen;
            _playControls.Clear();
            _shieldsWindowRing = null;
            _shieldsWindowSeconds = null;
            // A card enlarged for the last player must not stay on screen for the next.
            if (screen.ShowsHandoffScreen || screen.Viewer != _viewer) zoom.CloseImmediately();
            Ui.Clear(handoffArea);
            if (screen.ShowsHandoffScreen) ShowHandoff(screen);
            else
            {
                ShowGame(screen);
                PlayPaymentMotion(screen, motion);
                PlayPickRises(previous, screen);
            }
            ReturnPlayPicture();
            var badges = 0;
            if (autoPlaying) ShowBadge("AUTO-PLAY ON · A TO STOP", badges++);
            if (screen.IsSpectatorView) ShowBadge("SPECTATOR VIEW · EVERY HAND OPEN", badges);
            _pool.Trim();
        }

        /// <summary>Draws the viewer's hand again from <paramref name="screen"/> and nothing else, while events play over the rest.</summary>
        public void RedrawHand(ScreenModel screen)
        {
            if (screen.ShowsHandoffScreen || screen.View == null) return;
            _screen = screen;
            ShowHand(screen);
        }

        /// <summary>The words of the speed-up hint drawn during AI turns (see <see cref="SpeedUpHint"/>); the game screen sets them.</summary>
        public string SpeedUpHintText { get; set; } = SpeedUpHint.Text(null, touch: false);

        /// <summary>Name of the speed-up hint's pill in <see cref="handArea"/>.</summary>
        public const string SpeedUpHintName = "Speed-up hint";

        private const float SpeedUpHintHeight = 34f;

        /// <summary>The type tokens the speed-up hint's words may take, largest first; the last is the smallest the hint steps down to.</summary>
        private static readonly float[] SpeedUpHintTypeSteps = { Tokens.Type.Caption, Tokens.Type.Small };

        /// <summary>A small pill above End Turn that names how to speed an AI turn up.</summary>
        private void ShowSpeedUpHint()
        {
            var pill = Ui.Panel(SpeedUpHintName, handoffArea, CardPalette.WithAlpha(Tokens.Colors.Background, 0.9f), roundedSprite);
            pill.pixelsPerUnitMultiplier = Tokens.Radius.Control;
            pill.raycastTarget = false;
            var label = Ui.Text("Label", pill.transform, boldFont, Tokens.Type.Caption, Tokens.Colors.Text, TextAlignmentOptions.Center, SpeedUpHintText);
            label.raycastTarget = false;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            const float padding = 32f;
            var key = GameAreas.LocalRect(handoffArea, (RectTransform)endTurnButton.transform);
            // The pill stays right of the Vault: on a narrow portrait screen with a keyboard its words step down to the next
            // smaller type token that fits on one line, or stay at the smallest one.
            var room = key.xMax - VaultRightEdge(key.yMax, key.yMax + Tokens.Space.S + SpeedUpHintHeight) - Tokens.Space.S;
            Vector2 preferred = default;
            foreach (var token in SpeedUpHintTypeSteps)
            {
                label.fontSize = Tokens.Type.Scaled(token);
                if (label.enableAutoSizing)
                {
                    label.fontSizeMin = token;
                    label.fontSizeMax = label.fontSize;
                }
                preferred = label.GetPreferredValues(SpeedUpHintText);
                if (preferred.x + padding <= room) break;
            }
            var width = Mathf.Ceil(preferred.x) + padding;
            var height = Mathf.Max(SpeedUpHintHeight, Mathf.Ceil(preferred.y) + Tokens.Space.S * 2f);
            var top = handoffArea.rect.yMax - key.yMax - Tokens.Space.S - height;
            Ui.Place(pill.rectTransform, key.xMax - handoffArea.rect.xMin - width, top, width, height);
            Ui.Stretch(label.rectTransform);
            // Keep the screen position, but draw with the hand so a raised card can cover the hint.
            pill.transform.SetParent(handArea, true);
        }

        /// <summary>The right edge, in <see cref="handoffArea"/>, of what the Vault draws between heights <paramref name="bottom"/> and <paramref name="top"/>.</summary>
        private float VaultRightEdge(float bottom, float top)
        {
            var edge = float.NegativeInfinity;
            foreach (var graphic in vaultArea.GetComponentsInChildren<Graphic>())
            {
                if (graphic.color.a <= 0f || (graphic is TMP_Text text && string.IsNullOrEmpty(text.text))) continue;
                var bounds = GameAreas.LocalRect(handoffArea, graphic.rectTransform);
                if (bounds.yMax > bottom && bounds.yMin < top) edge = Mathf.Max(edge, bounds.xMax);
            }
            return edge;
        }

        /// <summary>Clears <paramref name="area"/> of everything but <paramref name="keep"/>; the card views in it are parked to be used again, not destroyed.</summary>
        private void ClearArea(RectTransform area, Transform keep = null)
        {
            _pool.ParkWithin(area, keep, ForgetParked);
            Ui.Clear(area, keep);
        }

        private void ForgetParked(int id, CardView view)
        {
            if (_cards.TryGetValue(id, out var drawn) && drawn == view) _cards.Remove(id);
        }

        /// <summary>
        /// Shows the time <paramref name="screen"/> has left, emptying the Shields Window's ring and counting the
        /// Turn Timer on END TURN, without drawing anything else again: the screen is otherwise the one drawn
        /// last.
        /// </summary>
        public void ShowTimeLeft(ScreenModel screen)
        {
            _screen = screen;
            if (screen.View != null) ShowTurn(screen, screen.View);
            if (_shieldsWindowRing == null || screen.ShieldsWindowTimeLeft == null) return;
            var left = screen.ShieldsWindowTimeLeft.Value;
            _shieldsWindowRing.fillAmount = Mathf.Clamp01(left / HotSeatSession.ShieldsWindowSeconds);
            _shieldsWindowSeconds.text = Mathf.Max(0, Mathf.CeilToInt(left - 1e-3f)).ToString();
        }

        /// <summary>
        /// Where the status text (the prompt, left-aligned) ends on the screen, vertically centred on it, and its line
        /// height, as fractions of the screen with the origin at the top left.
        /// </summary>
        public ThinkingSpot PromptEnd()
        {
            // The measurement below reads the text as drawn last; the draw itself no longer brings the canvas up to date.
            Canvas.ForceUpdateCanvases();
            var rect = promptText.rectTransform;
            var canvas = promptText.canvas.rootCanvas;
            var camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            var bottomLeft = RectTransformUtility.WorldToScreenPoint(camera, corners[0]);
            var topLeft = RectTransformUtility.WorldToScreenPoint(camera, corners[1]);
            var pixelsPerUnit = rect.rect.height > 0f ? (topLeft.y - bottomLeft.y) / rect.rect.height : 1f;
            var preferred = promptText.GetPreferredValues(promptText.text);
            var width = Mathf.Min(preferred.x, rect.rect.width) * pixelsPerUnit;
            var line = Mathf.Min(preferred.y, rect.rect.height) * pixelsPerUnit;
            return new ThinkingSpot((bottomLeft.x + width) / Screen.width,
                1f - (bottomLeft.y + topLeft.y) / 2f / Screen.height, line / Screen.height);
        }

        /// <summary>Dismisses the Vault Shelf, if open.</summary>
        public bool CloseVaultShelf()
        {
            if (_vaultBubble == null || !_vaultBubble.IsOpen) return false;
            _vaultBubble.SetOpen(false);
            return true;
        }

        /// <summary>Dismisses the Move Log window, if open.</summary>
        public bool CloseMoveLog() => moveLogView.Close();

        /// <summary>Closes the open Vault and Move Log when a click or tap lands outside them; a drag's release does not.</summary>
        public void CloseBubblesOutside(Vector2 position)
        {
            if (_vaultBubble != null) _vaultBubble.CloseOutside(position);
            moveLogView.CloseOutside(position);
        }

        /// <summary>
        /// Cancels a selected card on a click outside its menu, current play controls or target players. A play choosing
        /// its target cards is never cancelled this way, only by Cancel or Esc: a click on a target card picks it,
        /// wherever it is drawn, even small in a Comm Pod, and a click elsewhere cancels nothing.
        /// Hand cards keep their own click and drag, so changing cards or reordering does not lose the pointer.
        /// </summary>
        public void CancelSelectionOutside(Vector2 position)
        {
            if (_screen == null || _screen.InputLocked || _screen.SelectedCard == null || !_screen.CanCancel
                || ChoosingCards(_screen) || zoom.IsOpen || EventSystem.current == null) return;
            _pointerHits.Clear();
            EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = position }, _pointerHits);
            if (_pointerHits.Count > 0)
            {
                var hit = _pointerHits[0].gameObject.transform;
                if (_playControls.Any(control => hit.IsChildOf(control))) return;
                // The Turn Recap and the Action Summary card close or turn by their own click; the selection stays.
                if (_turnRecapView != null && hit.IsChildOf(_turnRecapView.Rect)) return;
                if (_summaryCard != null && hit.IsChildOf(_summaryCard.Rect)) return;
                if (_handCards.Values.Any(card => hit.IsChildOf(card))) return;
                if (_screen.SelectablePlayers.Any(player => _commPods.TryGetValue(player, out var panel)
                    && hit.IsChildOf(panel))) return;
                if (IsInCommPodDrawer(hit)) return;
            }
            Cancelled?.Invoke();
        }

        /// <summary>How many times the game has been drawn: a test waits for the screen to be drawn again by watching it grow.</summary>
        public int DrawCount { get; private set; }

        private void ShowGame(ScreenModel screen)
        {
            var view = screen.View;
            if (view == null) return;

            DrawCount++;
            _viewer = screen.Viewer;
            _cards.Clear();
            _vaultReadouts.Clear();
            _groupAreas.Clear();
            RememberPlanetGroupsBefore();
            ForgetPlanetGroups();
            _groupDropAreas.Clear();
            _unassignedDropArea = null;
            _paymentDropArea = null;
            // A hand raised for one payment does not stay raised for the next: it starts lowered.
            if (!screen.ViewerPays) _raisedHandDemand = null;
            PlaceForPayment(screen);
            ShowMiddle(screen, view);
            ShowPiles(screen, view);
            moveLogView.Show(screen.MoveLog);
            ShowOpponents(screen, view);
            ShowFloor(screen);
            ShowVault(screen, view);
            ShowHand(screen);
            ShowOverlay(screen);
            ShowLedger(screen);
            ShowTip(screen);
            ShowCoach(screen);
        }

        /// <summary>
        /// Moves the Holo Floor out from under the Payment Ledger while the viewer pays, so its Planets can be picked,
        /// and back once they have paid.
        /// </summary>
        private (ScreenLayout, bool, bool, int, bool, bool)? _placedFor;

        /// <summary>The height of the status line as last drawn; the Holo Floor's headers keep clear of it (see <see cref="GameAreas.StatusLineDrop"/>).</summary>
        private float _statusLineHeight;

        private void PlaceForPayment(ScreenModel screen)
        {
            var device = GetComponent<DeviceLayout>();
            if (device == null || device.Areas == null) return;
            var raised = HandRaisedFor(screen);
            var paymentHasPlanets = device.Layout != ScreenLayout.Portrait && screen.ViewerPays && screen.Floor.Count > 0;
            device.Areas.PlaceForPayment(device.Layout, screen.ViewerPays, screen.TurnTimeLeft.HasValue, _statusLineHeight, raised, paymentHasPlanets);
            // Moving the areas is the only thing that needs the canvas brought up to date, and only when they actually moved.
            var placement = (device.Layout, screen.ViewerPays, screen.TurnTimeLeft.HasValue, Mathf.RoundToInt(_statusLineHeight), raised, paymentHasPlanets);
            if (_placedFor == placement) return;
            _placedFor = placement;
            Canvas.ForceUpdateCanvases();
        }

        /// <summary>
        /// A small badge at the top of the screen, over everything, the Handoff Screen included; it catches no clicks.
        /// Badges sit side by side, <paramref name="index"/> counting from the first.
        /// </summary>
        private void ShowBadge(string text, int index)
        {
            const float width = 360f;
            var badge = Ui.Panel(text, handoffArea, Tokens.Colors.Accent, roundedSprite);
            badge.pixelsPerUnitMultiplier = Tokens.Radius.Control;
            Ui.Place(badge.rectTransform, (handoffArea.rect.width - width) / 2f + index * (width + Gap), 2f, width, 30f);
            var label = Ui.Text("Label", badge.transform, boldFont, Tokens.Type.Caption, Tokens.Colors.Background, TextAlignmentOptions.Center, text);
            label.raycastTarget = false;
            Ui.Stretch(label.rectTransform);
        }

        /// <summary>
        /// The Handoff Screen: the previous player's hand, Table and Vault are taken down and an opaque panel covering
        /// everything names the player to take the screen, with the button they confirm on.
        /// </summary>
        private void ShowHandoff(ScreenModel screen)
        {
            foreach (var area in new[] { commPodsArea, commPodDrawersArea, tableArea, vaultArea, handArea, overlayArea, drawPileArea, playedPileArea }) ClearArea(area);
            HideHandButton();
            _cards.Clear();
            _handCards.Clear();
            _commPods.Clear();
            ForgetCommPodDrawers();
            _vaultReadouts.Clear();
            _groupAreas.Clear();
            _planetGroupsBefore.Clear();
            ForgetPlanetGroups();
            _groupDropAreas.Clear();
            _unassignedDropArea = null;
            _floorColumns.Clear();
            _paymentDropArea = null;
            if (!LedgerInPlayback) CloseLedger();
            moveLogView.Show(screen.MoveLog);

            // The cover hides the whole screen; the panel with the name and the button lies in the safe area.
            var cover = Ui.Panel("Handoff cover", handoffArea, Tokens.Colors.Background);
            cover.raycastTarget = true;
            Ui.StretchOverScreen(cover.rectTransform);
            var panel = Ui.Stretch(Ui.Rect("Handoff", handoffArea));
            ModalGlass.Add(panel);

            var name = screen.NameOf(screen.Viewer);
            var width = handoffArea.rect.width;
            var top = handoffArea.rect.height / 2f - HandoffTop;
            var heading = _style.SectionLabel("Heading", panel.transform, "PASS THE SCREEN TO");
            heading.alignment = TextAlignmentOptions.Center;
            Ui.Place(heading.rectTransform, 0f, top, width, HeadingHeight);
            var title = _style.Heading("Name", panel.transform, name.ToUpperInvariant(), Tokens.Type.Display, TextAlignmentOptions.Center);
            Ui.Place(title.rectTransform, 0f, top + HandoffTitleOffset, width, TitleHeight);
            var note = _style.Body("Note", panel.transform, $"Only {name} should look at the screen now.", alignment: TextAlignmentOptions.Center);
            Ui.Place(note.rectTransform, 0f, top + HandoffNoteOffset, width, NoteHeight);

            var button = _style.PrimaryButton(panel.transform, $"I'M {name.ToUpperInvariant()}", () => HandoffConfirmed?.Invoke(), size: Tokens.Type.Label);
            button.name = "Confirm";
            Ui.Place((RectTransform)button.transform, (width - HandoffButtonWidth) / 2f, top + HandoffButtonOffset, HandoffButtonWidth, BigButtonHeight);
            var back = CreateCardBack(panel.transform);
            Ui.Place(back, (width - 75f) / 2f, top + HandoffButtonOffset + BigButtonHeight + Tokens.Space.L, 75f, 105f);
            ShowHandoffLedger(screen, top - Tokens.Space.M);
        }

        private void ShowMiddle(ScreenModel screen, PlayerView view)
        {
            ShowTurn(screen, view);
            promptText.text = screen.Notice ?? screen.Prompt;
            rejectionText.text = screen.Rejection ?? "";
            var systemsWidth = Mathf.Ceil(systemsText.GetPreferredValues(systemsText.text).x) + 4f;
            promptText.textWrappingMode = TextWrappingModes.Normal;
            promptText.overflowMode = TextOverflowModes.Overflow;
            var hasStatus = !string.IsNullOrEmpty(promptText.text);
            float statusHeight;
            if (hasStatus)
            {
                // SYSTEMS stands on its own row under the PLAYS LEFT pips; the status line takes the width under the turn title,
                // ends before that right-hand block and wraps to a second line rather than meeting it.
                var middle = (RectTransform)promptText.rectTransform.parent;
                var caption = (RectTransform)playsArea.parent.Find("Plays left label");
                var pipsCentre = playsArea.anchoredPosition.x + playsArea.sizeDelta.x / 2f;
                var blockWidth = Mathf.Max(playsArea.sizeDelta.x, caption != null ? caption.sizeDelta.x : 0f, systemsWidth);
                var systems = systemsText.rectTransform;
                systems.anchorMin = systems.anchorMax = new Vector2(0.5f, 1f);
                systems.pivot = new Vector2(0f, 1f);
                systems.sizeDelta = new Vector2(systemsWidth, systems.sizeDelta.y);
                systems.anchoredPosition = new Vector2(pipsCentre - systemsWidth / 2f, playsArea.anchoredPosition.y - playsArea.sizeDelta.y - SystemsGap);
                var blockLeft = pipsCentre - blockWidth / 2f;
                var maxRight = blockLeft - StatusLineGap;
                var width = Mathf.Min(promptText.GetPreferredValues(promptText.text).x + 4f, StatusLineMaxWidth);
                var floor = -middle.rect.width / 2f + StatusLineMargin;
                var left = Mathf.Max(turnText.rectTransform.anchoredPosition.x, floor);
                var top = GameAreas.StatusLineTop;
                if (maxRight - floor < StatusLineMinWidth)
                {
                    // Too little room beside the block (a long title in a narrow window): the line goes under SYSTEMS instead.
                    top = -systems.anchoredPosition.y + systems.sizeDelta.y + SystemsGap;
                    width = Mathf.Min(width, middle.rect.width - 2f * StatusLineMargin);
                    left = Mathf.Max(floor, Mathf.Min(left, middle.rect.width / 2f - StatusLineMargin - width));
                }
                else
                {
                    if (left + width > maxRight) left = Mathf.Max(floor, maxRight - width);
                    width = Mathf.Min(width, maxRight - left);
                }
                var lines = Mathf.Max(promptText.GetPreferredValues(promptText.text, width, float.PositiveInfinity).y, StatusLineMinHeight);
                var rect = promptText.rectTransform;
                rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
                rect.pivot = new Vector2(0f, 1f);
                rect.anchoredPosition = new Vector2(left, -top);
                rect.sizeDelta = new Vector2(width, lines);
                // The Holo Floor's headers move down when the status line, or SYSTEMS under the pips, would sit on them.
                statusHeight = Mathf.Max(top - GameAreas.StatusLineTop + lines, -systems.anchoredPosition.y + systems.sizeDelta.y - GameAreas.StatusLineTop);
            }
            else
            {
                // Nothing asked: SYSTEMS alone, centred.
                var room = promptText.rectTransform.parent.GetComponent<RectTransform>().rect.width - systemsWidth - 40f;
                GameAreas.BannerRow(promptText.rectTransform, systemsText.rectTransform, Mathf.Min(room, StatusLineMaxWidth), systemsWidth, GameAreas.StatusLineTop, StatusLineMinHeight);
                systemsText.rectTransform.anchoredPosition = new Vector2(-systemsWidth / 2f, systemsText.rectTransform.anchoredPosition.y);
                statusHeight = 0f;
            }
            promptText.gameObject.SetActive(hasStatus);
            if (!Mathf.Approximately(statusHeight, _statusLineHeight))
            {
                _statusLineHeight = statusHeight;
                PlaceForPayment(screen);
            }
            FitHudBand();
            // In the Tutorial Game a press END TURN refuses is still answered: the coach shakes (the key itself stays quiet).
            endTurnButton.interactable = screen.CanEndTurn || screen.EndTurnBlocked || AnswersRefusals(screen);
            endTurnButton.GetComponent<ThrusterKey>().Show(screen, ReduceMotion);
        }

        /// <summary>The widest the status line grows before it wraps to a second line.</summary>
        private const float StatusLineMaxWidth = 520f;

        /// <summary>The air between the status line and the right-hand block (PLAYS LEFT and SYSTEMS), the block and its pips, and the screen's edge.</summary>
        private const float StatusLineGap = 12f, SystemsGap = 4f, StatusLineMargin = 24f;

        /// <summary>Beside the right-hand block the status line needs at least this width; with less it goes under SYSTEMS.</summary>
        private const float StatusLineMinWidth = 240f;

        /// <summary>Lays the soft band behind the turn heading, PLAYS LEFT, status line and SYSTEMS.</summary>
        private void FitHudBand()
        {
            var parent = (RectTransform)turnText.rectTransform.parent;
            var band = HudBand.In(parent);
            var caption = playsArea.parent.Find("Plays left label");
            HudBand.Fit(band, turnText.rectTransform, playsArea, caption != null ? (RectTransform)caption : null,
                promptText.rectTransform, systemsText.rectTransform);
        }

        /// <summary>The active player and plays left, centred as one banner row, above the viewer's progress.</summary>
        private void ShowTurn(ScreenModel screen, PlayerView view)
        {
            turnText.text = $"{screen.NameOf(view.ActivePlayer).ToUpperInvariant()}'S TURN";
            turnText.color = view.ActivePlayer == screen.Viewer ? Tokens.Colors.Accent : CommPodColour(view.ActivePlayer);
            var room = turnText.rectTransform.parent.GetComponent<RectTransform>().rect.width - 120f;
            var width = Mathf.Min(turnText.GetPreferredValues(turnText.text).x + 4f, Mathf.Min(620f, room));
            var captionTransform = playsArea.parent.Find("Plays left label");
            var caption = captionTransform != null ? captionTransform.GetComponent<TMP_Text>()
                : _style.Heading("Plays left label", playsArea.parent, "PLAYS LEFT", Tokens.Type.Caption,
                    TextAlignmentOptions.Center, Tokens.Colors.TextMuted);
            var captionSize = caption.GetPreferredValues(caption.text) + new Vector2(4f, 4f);
            GameAreas.BannerRow(turnText.rectTransform, playsArea, width, captionSize.x, 12f, 40f);
            playsArea.anchoredPosition += new Vector2((captionSize.x - 66f) / 2f, -captionSize.y);
            playsArea.sizeDelta = new Vector2(66f, playsArea.sizeDelta.y);
            var captionRect = caption.rectTransform;
            captionRect.anchorMin = captionRect.anchorMax = new Vector2(0.5f, 1f);
            captionRect.pivot = new Vector2(0.5f, 0f);
            captionRect.sizeDelta = captionSize;
            captionRect.anchoredPosition = playsArea.anchoredPosition + new Vector2(33f, 4f);
            RememberHudSystems(screen.ViewerCompleteSystems);
            endTurnButton.GetComponent<ThrusterKey>().ShowTimer(screen, ReduceMotion);
            Ui.Clear(playsArea);
            var pip = playsArea.sizeDelta.y;
            var gap = (playsArea.sizeDelta.x - CoreInfo.MaxPlaysPerTurn * pip) / (CoreInfo.MaxPlaysPerTurn - 1);
            Pips(playsArea, view.PlaysLeft, 0f, 0f, pip, gap);
        }

        /// <summary>A pip per play, filled for each play left.</summary>
        private void Pips(Transform parent, int left, float x, float y, float size, float gap)
        {
            for (var p = 0; p < CoreInfo.MaxPlaysPerTurn; p++)
            {
                var dot = Ui.Panel(p < left ? "Left" : "Spent", parent, p < left ? Tokens.Colors.Accent : Tokens.Colors.SurfaceRaised, roundedSprite);
                dot.pixelsPerUnitMultiplier = Tokens.Radius.Control;
                if (p >= left) Highlight(dot.gameObject, 1f, Tokens.Colors.TextMuted);
                Ui.Place(dot.rectTransform, x + p * (size + gap), y, size, size);
            }
        }

        /// <summary>
        /// An opponent's Planet Groups side by side under the panel's header, then their Unassigned Rogue Planets: each
        /// a column of small cards fanned downwards with its Planets against the Star System's size and its Tax below,
        /// and its number above when its Star System has more than one Planet Group. Every Planet Group is framed, a
        /// Complete System in the accent colour and the others muted, so two groups of one Star System read apart.
        /// Columns keep enough width to read the labels; crowded Tables scroll horizontally within the panel.
        /// </summary>
        private void ShowOpponentTable(ScreenModel screen, OpponentTable table, RectTransform panel, float viewportTop, float width, float height)
        {
            var columns = table.Floor.Count;
            if (columns == 0) return;
            var columnWidth = MiniCardWidth;
            var contentWidth = 2f * MiniPadding + columns * columnWidth + (columns - 1) * MiniGap;
            var viewportImage = Ui.Panel("Table viewport", panel, Color.clear);
            viewportImage.raycastTarget = true;
            var viewport = viewportImage.rectTransform;
            viewport.gameObject.AddComponent<RectMask2D>();
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            Ui.Place(viewport, 0f, viewportTop, width, height);
            var content = Ui.Rect("Table contents", viewport);
            Ui.Place(content, 0f, 0f, Mathf.Max(width, contentWidth), viewport.rect.height);
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = contentWidth > width;
            scroll.vertical = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            panel = content;
            var top = MiniCaptionHeight;
            var bottom = viewport.rect.height - MiniCaptionHeight - 8f;
            var cardHeight = Mathf.Min(MiniCardHeight, bottom - top);

            for (var g = 0; g < columns; g++)
            {
                var column = table.Floor[g];
                var x = MiniPadding + g * (columnWidth + MiniGap);
                if (column.IsUnassigned)
                {
                    MiniCaption(panel, "Unassigned", Tokens.Colors.TextMuted, x, 0f, columnWidth);
                    ShowFan(screen, panel, column.Cards, _ => CardPlacement.Unassigned, x, top, columnWidth, cardHeight, bottom);
                    continue;
                }
                var group = column.Group;
                var number = column.Number;
                if (number != null) MiniCaption(panel, $"#{number}", Tokens.Colors.TextMuted, x, 0f, columnWidth);
                var cards = TableCards(new[] { group }).ToList();
                var frame = Ui.Panel(group.IsComplete ? "Complete" : "Group", panel, group.IsComplete ? Tokens.Colors.Accent : Tokens.Colors.TextMuted,
                    roundedSprite);
                var fan = cardHeight + (cards.Count - 1) * FanStep(cards.Count, cardHeight, bottom - top);
                Ui.Place(frame.rectTransform, x - 3f, top - 3f, columnWidth + 6f, fan + 6f);
                ShowFan(screen, panel, cards, card => CardPlacement.In(group, card), x, top, columnWidth, cardHeight, bottom);
                GroupCaption(panel, column, x, top + fan + 4f, columnWidth);
            }
        }

        /// <summary>How far each of <paramref name="count"/> small cards lies below the one before, closer together to fit <paramref name="room"/>.</summary>
        private static float FanStep(int count, float cardHeight, float room) =>
            count > 1 ? Mathf.Min(MiniCardStep, (room - cardHeight) / (count - 1)) : 0f;

        /// <summary>
        /// Small cards fanned downwards from (<paramref name="x"/>, <paramref name="top"/>), each lying as
        /// <paramref name="placementOf"/> says, so the top of every card shows its colours and name. A card to pick as
        /// the target of the play being made is outlined in the accent colour and one picked in red, while the others
        /// are dimmed; clicking one does what clicking the card does now, or enlarges it.
        /// </summary>
        private void ShowFan(ScreenModel screen, RectTransform panel, IReadOnlyList<Card> cards, Func<Card, CardPlacement> placementOf,
            float x, float top, float width, float cardHeight, float bottom)
        {
            var step = FanStep(cards.Count, cardHeight, bottom - top);
            for (var c = 0; c < cards.Count; c++)
            {
                var id = cards[c].InstanceId;
                var card = MiniCard(panel, cards[c], placementOf(cards[c]), ClickFor(screen, cards[c]));
                Ui.Place(card, x, top + c * step, width, cardHeight);
                if (screen.TargetedCards.Contains(id)) Highlight(card.gameObject, 3f, CardPalette.Action);
                else if (screen.HighlightedCards.Contains(id)) Highlight(card.gameObject, 3f, Tokens.Colors.Accent);
                else if (ChoosingCards(screen)) Dim(card.gameObject);
            }
        }

        /// <summary>
        /// A small card for a Comm Pod in the colours of its <see cref="CardFace"/>: frame, face and its name
        /// plate, which show where the cards fan out. Clicking it reports <paramref name="clicked"/>,
        /// if any, and otherwise shows the card enlarged.
        /// </summary>
        private RectTransform MiniCard(Transform parent, Card card, CardPlacement placement, Action clicked)
        {
            var definition = card.Definition;
            var visual = library != null ? library.Find(definition.Id) : null;
            var defaults = CardVisualDefaults.For(definition);
            var look = CardFace.For(definition, visual != null && visual.HasCurrentLayout ? visual.Colours : defaults.Colours, placement);

            var frame = Ui.Panel(card.ToString(), parent, look.FrameColour, roundedSprite);
            frame.raycastTarget = true;
            var face = Ui.Panel("Face", frame.transform, look.FaceColour, roundedSprite);
            Ui.Stretch(face.rectTransform, MiniFaceInset, MiniFaceInset, MiniFaceInset, MiniFaceInset);

            // The name plate, drawn by the same CardFace rules as on the full card: its colour segments and rainbow, the split of
            // a Dual Planet, the ink of the name. A Crystal chip has no plate (its value stands there instead, in the chip's
            // colour) and a card filled with its colour has none either (its name lies on the face).
            var filled = look.Layout == CardLayout.FullColourAction;
            if (!look.CrystalChip && !filled)
            {
                var segments = look.PlateSegments;
                var shares = segments.Count + (look.PlateEndsInRainbow ? 1 : 0);
                for (var s = 0; s < segments.Count; s++)
                    TopStrip(Ui.Panel("Plate", face.transform, segments[s]).rectTransform, (float)s / shares, (float)(s + 1) / shares, 0f, MiniPlateHeight, 0f);
                if (look.PlateEndsInRainbow)
                {
                    var rainbow = new GameObject("Rainbow", typeof(RectTransform), typeof(RainbowBand));
                    rainbow.transform.SetParent(face.transform, false);
                    rainbow.GetComponent<RainbowBand>().raycastTarget = false;
                    TopStrip((RectTransform)rainbow.transform, (float)segments.Count / shares, 1f, 0f, MiniPlateHeight, 0f);
                }
            }

            var title = look.CrystalChip
                ? definition.CashValue.ToString()
                : CardVisualDefaults.OrDefault(visual != null ? visual.DisplayName : null, defaults.DisplayName);
            var names = CardView.NameParts(title, look.PlateSplit);
            for (var n = 0; n < names.Length; n++)
            {
                var ink = look.CrystalChip ? look.ChipColour : look.NameInk(n, filled);
                var name = Ui.Text("Name", face.transform, boldFont, MiniNameSize, ink,
                    names.Length > 1 ? TextAlignmentOptions.Center : TextAlignmentOptions.Left, names[n], scaled: false);
                name.fontStyle = FontStyles.UpperCase;
                name.enableAutoSizing = true;
                name.fontSizeMin = MiniNameMinSize;
                name.fontSizeMax = MiniNameSize;
                name.textWrappingMode = TextWrappingModes.NoWrap;
                TopStrip(name.rectTransform, (float)n / names.Length, (float)(n + 1) / names.Length, 0f, MiniPlateHeight,
                    names.Length > 1 ? MiniSplitNameInset : MiniNameInset);
            }

            frame.gameObject.AddComponent<CardPointer>().Init(zoom, clicked, definition, placement);
            return frame.rectTransform;
        }

        /// <summary>
        /// Lays <paramref name="rect"/> along its parent's top edge, <paramref name="top"/> below it and
        /// <paramref name="height"/> tall, from <paramref name="from"/> to <paramref name="to"/> of the parent's width
        /// less <paramref name="inset"/> at each end.
        /// </summary>
        private static void TopStrip(RectTransform rect, float from, float to, float top, float height, float inset)
        {
            rect.anchorMin = new Vector2(from, 1f);
            rect.anchorMax = new Vector2(to, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.offsetMin = new Vector2(from == 0f ? inset : 0f, -top - height);
            rect.offsetMax = new Vector2(to == 1f ? -inset : 0f, -top);
        }

        /// <summary>The drawer's group label, filled in its Star System colour only when complete.</summary>
        private void GroupCaption(Transform panel, FloorColumn column, float x, float top, float width)
        {
            if (!column.IsComplete)
            {
                MiniCaption(panel, column.IsUnassigned ? "Unassigned" : column.Label, Tokens.Colors.TextMuted, x, top, width);
                return;
            }
            var pill = CompleteLabelPill("Complete pill", panel, CardPalette.SystemColour(column.System.Value));
            var caption = Ui.Text("Caption", pill, boldFont, Tokens.Type.Interface(15f), Tokens.Colors.Background,
                TextAlignmentOptions.Center, column.Label);
            caption.raycastTarget = false;
            caption.enableAutoSizing = true;
            caption.fontSizeMin = Tokens.Type.Interface(10f);
            caption.fontSizeMax = Tokens.Type.Interface(15f);
            var height = Mathf.Max(MiniCaptionHeight, caption.GetPreferredValues(column.Label, width - 8f, Mathf.Infinity).y);
            Ui.Place(pill, x, top, width, height);
            Ui.Stretch(caption.rectTransform, left: 4f, right: 4f);
        }

        /// <summary>A line of small text beside a column of an opponent's Table, sized to fit its width.</summary>
        private void MiniCaption(Transform panel, string text, Color colour, float x, float top, float width)
        {
            var caption = Ui.Text("Caption", panel, boldFont, Tokens.Type.Interface(15f), colour, TextAlignmentOptions.Left, text);
            caption.enableAutoSizing = true;
            caption.fontSizeMin = Tokens.Type.Interface(10f);
            caption.fontSizeMax = Tokens.Type.Scaled(Tokens.Type.Interface(15f));
            Ui.Place(caption.rectTransform, x, top, width, MiniCaptionHeight);
        }

        /// <summary>
        /// An opponent's hand in the Spectator View: small cards overlapping in the top right of their panel, beside their
        /// name and stats; each is enlarged when clicked.
        /// </summary>
        private void ShowOpenHand(RectTransform panel, IReadOnlyList<Card> hand, float panelWidth)
        {
            const float cardWidth = CardWidth * OpenHandScale;
            var left = panelWidth * OpenHandLeft;
            var room = panelWidth - 16f - left;
            var step = hand.Count > 1 ? Mathf.Min(cardWidth + 4f, (room - cardWidth) / (hand.Count - 1)) : 0f;
            for (var i = 0; i < hand.Count; i++) AddCard(panel, hand[i], left + i * step, 6f, OpenHandScale, null);
        }

        /// <summary>
        /// A Planet Group at a glance: its Star System's colour and name, with its <paramref name="number"/> when the Star
        /// System has more than one Planet Group (see <see cref="TableGroup.NumberOf"/>), Planets against the system's
        /// size, Tax and add-ons.
        /// </summary>
        private RectTransform GroupChip(Transform parent, PlanetGroup group, int tax, int? number = null, bool own = false, float width = ChipWidth)
        {
            const float StripeWidth = 8f;
            const float RowHeight = 26f;          // Each of the chip's two text rows; the second starts at DetailTop.
            const float DetailTop = 28f;
            var system = StarSystems.Get(group.System);
            var colour = CardPalette.SystemColour(group.System);
            var chip = _style.Panel(system.Name, parent, raised: true);
            if (group.IsComplete) Highlight(chip.gameObject, 2f, Tokens.Colors.Accent);

            var stripe = Ui.Panel("Stripe", chip.transform, colour);
            Ui.Place(stripe.rectTransform, 0f, 0f, StripeWidth, ChipHeight);

            var size = own ? Tokens.Type.Caption + Tokens.Type.Interface(2f) : Tokens.Type.Caption;
            var name = Ui.Text("System", chip.transform, boldFont, size, colour, TextAlignmentOptions.Left,
                number != null ? $"{system.Name} #{number}" : system.Name);
            name.fontStyle = FontStyles.UpperCase;
            Ui.Place(name.rectTransform, 14f, 2f, width - 18f, RowHeight);

            const float iconSize = 22f;
            var iconLeft = width - group.AddOns.Count() * (iconSize + 4f) - 4f;
            foreach (var addOn in group.AddOns)
            {
                var visual = library != null ? library.Find(addOn.Definition.Id) : null;
                var icon = Ui.Panel(addOn.Definition.ActionType == ActionType.SpaceStation ? "Space Station icon" : "Orbital Colony icon",
                    chip.transform, Tokens.Colors.Accent, visual != null ? visual.IconForSize(iconSize) : null);
                icon.preserveAspect = true;
                Ui.Place(icon.rectTransform, iconLeft, DetailTop + 2f, iconSize, iconSize);
                iconLeft += iconSize + 4f;
            }
            var detail = Ui.Text("Detail", chip.transform, bodyFont, size, group.IsComplete ? Tokens.Colors.Accent : Tokens.Colors.Text,
                TextAlignmentOptions.Left, $"{group.Cards.Count}/{system.Size} · {Crystals.Format(tax)}");
            Ui.Place(detail.rectTransform, 14f, DetailTop, width - 18f - group.AddOns.Count() * (iconSize + 4f), RowHeight);
            return chip.rectTransform;
        }

        /// <summary>Remembers the rectangle <paramref name="group"/> is drawn in, for <see cref="GroupAreaOf"/>; a Complete System's wins over another group of its Star System.</summary>
        private void RememberGroupArea(PlayerId owner, PlanetGroup group, RectTransform area)
        {
            var key = (owner, group.System);
            if (group.IsComplete || !_groupAreas.TryGetValue(key, out var known) || known == null) _groupAreas[key] = area;
        }

        /// <summary>Whether the play being made targets cards on the Tables: some are highlighted to pick or already picked.</summary>
        private static bool ChoosingCards(ScreenModel screen) => screen.HighlightedCards.Count > 0 || screen.TargetedCards.Count > 0;

        /// <summary>Whether the card can be picked as a target of the play being made, or already is.</summary>
        private static bool IsTarget(ScreenModel screen, int id) => screen.HighlightedCards.Contains(id) || screen.TargetedCards.Contains(id);

        /// <summary>The Planets and add-ons of <paramref name="groups"/>, each group's Planets before its add-ons.</summary>
        private static IEnumerable<Card> TableCards(IEnumerable<PlanetGroup> groups) =>
            groups.SelectMany(g => g.Cards.Concat(g.AddOns));

        /// <summary>Remembers the scene's space for the turn title and prompt, and listens to the Move Log.</summary>
        private void Awake()
        {
            _style = new UiStyle(headingFont, bodyFont, boldFont, roundedSprite);
            var parking = Ui.Rect("Card pool", transform);
            parking.gameObject.SetActive(false);
            _pool = new CardViewPool(cardPrefab, parking, view => view.gameObject.AddComponent<CardPointer>());
            RememberTurnRow();
        }

        /// <summary>Takes in the space the current layout gives the turn title and the prompt; the layout changing calls this.</summary>
        public void RememberTurnRow()
        {
            _turnRowWidth = turnText.rectTransform.sizeDelta.x;
            _promptRight = promptText.rectTransform.offsetMax.x;
        }

        /// <summary>Reads the already visible public Played Pile cards without rebuilding the hand or changing game input.</summary>
        public void PreviewPlayedPile()
        {
            if (_screen?.View == null || _screen.ShowsHandoffScreen) return;
            ClosePlayedPilePreview();
            _previewingPlayedPile = true;
            ShowPlayedPile(_screen);
        }

        /// <summary>Closes the read-only preview, including while playback or an AI decision locks game intents.</summary>
        public bool ClosePlayedPilePreview()
        {
            if (!_previewingPlayedPile) return false;
            _previewingPlayedPile = false;
            if (_playedPilePreview != null)
            {
                ForgetCardsOf(_playedPilePreview);
                _playedPilePreview.gameObject.SetActive(false);
                Destroy(_playedPilePreview.gameObject);
                _playedPilePreview = null;
            }
            return true;
        }

        /// <summary>Draws the public Played Pile cards in order, with the top card last and a button to close the inspection.</summary>
        private void ShowPlayedPile(ScreenModel screen)
        {
            var cards = screen.PlayedPile ?? (_previewingPlayedPile ? screen.View?.PlayedPile : null);
            if (cards == null) return;

            const float scale = 0.6f;
            const float minStep = 44f;
            const float rowStep = 64f;
            var top = TopLeft(commPodsArea).y;
            var bottom = TopLeft(tableArea).y - Gap;
            var width = commPodsArea.rect.width;
            var panel = _style.Panel("Played Pile", overlayArea, catchesClicks: true);
            if (_previewingPlayedPile) _playedPilePreview = panel.rectTransform;
            Glow(panel.gameObject);
            Ui.Place(panel.rectTransform, TopLeft(commPodsArea).x, top, width, bottom - top);

            var label = _style.SectionLabel("Label", panel.transform,
                $"PLAYED PILE · {cards.Count} · TOP CARD LAST");
            Ui.Place(label.rectTransform, 20f, 22f, width - 200f, 30f);
            var close = Plain("CLOSE", () => InspectionClosed?.Invoke(), DismissButtonWidth);
            close.transform.SetParent(panel.transform, false);
            Ui.Place((RectTransform)close.transform, width - DismissButtonWidth - 12f, 12f, DismissButtonWidth, ButtonHeight);

            var cardWidth = CardWidth * scale;
            var room = width - 40f - cardWidth;
            var perRow = Mathf.Max(1, Mathf.Min(cards.Count, Mathf.FloorToInt(room / minStep) + 1));
            var step = perRow > 1 ? Mathf.Min(cardWidth + 8f, room / (perRow - 1)) : 0f;
            var root = panel.rectTransform;
            for (var c = 0; c < cards.Count; c++)
            {
                // The rows overlap, and the next row hides the plate under the art: the name goes to the top, where it shows.
                AddCard(root, cards[c], 20f + c % perRow * step, 76f + c / perRow * rowStep, scale, null, plateOnTop: true);
            }
        }

        /// <summary>Where <paramref name="area"/>'s top-left corner is in the overlay, measured right and down from the overlay's.</summary>
        private Vector2 TopLeft(RectTransform area)
        {
            var corners = new Vector3[4];
            area.GetWorldCorners(corners);
            var corner = overlayArea.InverseTransformPoint(corners[1]);
            return new Vector2(corner.x - overlayArea.rect.xMin, overlayArea.rect.yMax - corner.y);
        }

        /// <summary>
        /// The viewer's Vault crystal and its drawer, in the screen's order from the highest Cash Value: each card lies over the
        /// one before it and shows its top strip, its value and name, as far as the stack fits; the total heads it in Crystal gold.
        /// </summary>
        private void ShowVault(ScreenModel screen, PlayerView view)
        {
            if (_vaultBubble == null) _vaultBubble = vaultArea.gameObject.AddComponent<VaultBubble>();
            // While the viewer pays, the Vault's cards are the Table's first column under the Ledger: no Vault drawer opens
            // and the Vault door stays shut, so the same cards never show in two places.
            var paying = screen.ViewerPays;
            ClearArea(vaultArea);
            var content = _vaultBubble.Build(_style, screen.Viewer.Index, paying, ReduceMotion, vaultDoorSprite);
            // The total counts what the Vault shows: the money a Payment Ledger still holds for the viewer is added as it lands.
            var vaultTotal = view.VaultValue(screen.Viewer)
                - view.Vaults[screen.Viewer].Where(c => screen.ReceivedCards.Contains(c.InstanceId)).Sum(c => c.Definition.CashValue);
            var label = _style.Heading("Vault total", vaultArea, vaultTotal.ToString(), Tokens.Type.Interface(34f),
                TextAlignmentOptions.Center, Tokens.Colors.Text);
            label.rectTransform.anchorMin = label.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            label.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            label.rectTransform.sizeDelta = new Vector2(88f, 52f);
            label.enableAutoSizing = true;
            label.fontSizeMin = Tokens.Type.Interface(18f);
            label.fontSizeMax = Tokens.Type.Scaled(Tokens.Type.Interface(34f));
            label.rectTransform.anchoredPosition = Vector2.zero;
            var shadow = label.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.95f);
            shadow.effectDistance = new Vector2(2f, -3f);
            _vaultReadouts[screen.Viewer] = new VaultReadout(label, total => total.ToString(), vaultTotal);
            var cards = _showingArrived ? screen.VaultOnArrival : screen.Vault;
            var title = _style.Heading("Vault label", vaultArea, "VAULT", Tokens.Type.Label,
                TextAlignmentOptions.Center, Tokens.Colors.TextMuted);
            title.characterSpacing = 6f;
            var height = Mathf.Ceil(title.GetPreferredValues(title.text).y) + 4f;
            var rect = title.rectTransform;
            rect.anchorMin = new Vector2(0f, 0f);
            rect.anchorMax = new Vector2(1f, 0f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.offsetMin = new Vector2(-12f, -6f - height);
            rect.offsetMax = new Vector2(12f, -6f);
            title.textWrappingMode = TextWrappingModes.NoWrap;
            if (paying)
            {
                var safe = (RectTransform)vaultArea.parent;
                var foot = safe.rect.yMin + Tokens.Space.M;
                // The ring and its label keep the place they had with the caption that used to lie under the label: its room stays reserved.
                var bottom = GameAreas.LocalRect(safe, title.rectTransform).yMin - VaultCaptionRoom();
                vaultArea.anchoredPosition += Vector2.up * Mathf.Max(0f, foot - bottom);
            }
            if (paying) return;
            var cardWidth = CardWidth * TableCardScale;
            content.sizeDelta = new Vector2(content.sizeDelta.x,
                Mathf.Max(content.rect.height, CardHeight * TableCardScale + Mathf.Max(0, cards.Count - 1) * VaultCardStep));
            for (var c = 0; c < cards.Count; c++)
            {
                var card = AddCard(content, cards[c], (content.rect.width - cardWidth) / 2f, c * VaultCardStep, TableCardScale,
                    ClickFor(screen, cards[c]), plateOnTop: true);
                if (ChoosingCards(screen)) Dim(card.gameObject);
                else MarkForPayment(screen, card, cards[c]);
                // Hovering or holding a covered card shows it whole; the first has no room above it to rise into.
                if (c < cards.Count - 1)
                    card.gameObject.AddComponent<CoveredCardLift>().Init(c == 0 ? 0f : VaultShelfLift, () => ReduceMotion);
            }
        }

        /// <summary>How far a covered card of the Vault Shelf rises while hovered or held, in the shelf's pixels.</summary>
        private const float VaultShelfLift = 10f;

        /// <summary>
        /// The height the line "x · n cards" under the VAULT label took before the label stood alone (its text height and four
        /// pixels), which the Vault keeps free below the label so the ring and the label keep their place on every layout.
        /// </summary>
        private float VaultCaptionRoom()
        {
            var probe = _style.Body("Vault caption room", vaultArea, Crystals.Format(0) + " · 0 cards", Tokens.Type.Label,
                TextAlignmentOptions.Center, Tokens.Colors.TextMuted);
            var room = Mathf.Ceil(probe.GetPreferredValues(probe.text).y) + 4f;
            DestroyImmediate(probe.gameObject);
            return room;
        }

        /// <summary>
        /// How far each of <paramref name="count"/> overlapping cards lies below the one before: <paramref name="preferred"/>, closer
        /// together to fit <paramref name="room"/>, but never so close that a card's name plate and Cash Value badge (see
        /// <see cref="CardView.PlateOnTop"/>) hide under the next card.
        /// </summary>
        private static float OverlapStep(float preferred, float room, int count, float scale) =>
            count > 1 ? Mathf.Max(Mathf.Min(preferred, room / (count - 1)), CardView.PlateOnTopReveal * scale) : 0f;

        /// <summary>
        /// While paying, tags a card of the Vault or Table chosen to pay with, in its top strip, which shows even under
        /// the next card of a stack, and dims one that cannot pay (a Rogue Planet).
        /// </summary>
        private void MarkForPayment(ScreenModel screen, CardView view, Card card)
        {
            if (screen.Panel != DecisionPanel.Payment) return;
            if (screen.ChosenCards.Contains(card.InstanceId)) MarkChosen((RectTransform)view.transform);
            else if (!screen.SelectableCards.Contains(card.InstanceId)) Dim(view.gameObject);
            if (screen.SelectableCards.Contains(card.InstanceId)) EnableAssetDrag(screen, view, card);
        }

        /// <summary>A Vault or Table card follows the pointer, then returns to its place and reports its drop.</summary>
        private void EnableAssetDrag(ScreenModel screen, CardView view, Card card, ScrollRect touchScroll = null)
        {
            var rect = (RectTransform)view.transform;
            var home = rect.anchoredPosition;
            var sibling = rect.GetSiblingIndex();
            var drag = view.gameObject.AddComponent<CardDrag>();
            screen.DropZones.TryGetValue(card.InstanceId, out var offers);
            drag.Init(dropped =>
            {
                var offer = Lights.OfferAt(offers, dropped.ScreenPoint);
                // Chosen payment cards have no offer; staying over the payment area keeps them chosen.
                var zone = offer?.Zone ?? (_paymentDropArea != null && Lights.Contains(_paymentDropArea, dropped.ScreenPoint)
                    ? DropZone.PaymentArea : (DropZone?)null);
                Lights.Clear();
                void Settle()
                {
                    if (rect == null) return;
                    rect.anchoredPosition = home;
                    rect.SetSiblingIndex(sibling);
                    drag.PutDown();
                }
                if (zone.HasValue || screen.ChosenCards.Contains(card.InstanceId) || ReduceMotion)
                    Settle();
                else _returnFlight = Tween.UIAnchoredPosition(rect, rect.anchoredPosition, home, ReturnDuration, Ease.OutCubic)
                    .OnComplete(Settle);
                CardDropped?.Invoke(card.InstanceId, zone);
            }, dragged =>
            {
                var offer = Lights.OfferAt(offers, dragged.ScreenPoint);
                drag.SetOverDropZone(offer != null);
                Lights.ShowLabel(offer, rect);
            }, () =>
            {
                Lights.LightUp(offers);
            }, touchScroll);
        }

        /// <summary>
        /// The hand is one circular arc: a card <paramref name="dx"/> from the middle of the fan has its centre on a circle
        /// whose radius makes the tilt at the edge (<paramref name="halfSpan"/> away) <paramref name="tiltDegrees"/>, and is tilted to the
        /// circle's tangent there. Returns the tilt in degrees and the centre's depth below the fan's top, downwards.
        /// </summary>
        private static (float Angle, float Y) FanArc(float dx, float halfSpan, float tiltDegrees)
        {
            if (halfSpan <= 0f) return (0f, -FanDip);
            var radius = halfSpan / Mathf.Sin(tiltDegrees * Mathf.Deg2Rad);
            var sine = Mathf.Clamp(dx / radius, -1f, 1f);
            var drop = radius * (1f - Mathf.Sqrt(1f - sine * sine));
            return (-Mathf.Asin(sine) * Mathf.Rad2Deg, -FanDip + drop);
        }

        /// <summary>Where the top-left pivot of a card drawn at <paramref name="scale"/> goes so its centre lands on (<paramref name="centreX"/>, <paramref name="centreY"/>) once it is tilted by <paramref name="angle"/>.</summary>
        private static Vector2 FanPivot(float centreX, float centreY, float angle, float scale = 1f)
        {
            var sin = Mathf.Sin(angle * Mathf.Deg2Rad);
            var cos = Mathf.Cos(angle * Mathf.Deg2Rad);
            var half = new Vector2(CardWidth / 2f, CardHeight / 2f) * scale;
            return new Vector2(centreX - (half.x * cos + half.y * sin), centreY - (half.y * cos - half.x * sin));
        }

        /// <summary>
        /// The viewer's hand in their order, centred and overlapping when it is wide. Cards that cannot be clicked now are
        /// dimmed, except while events play; the selected card is raised and outlined, the cards chosen to discard or the
        /// Double Taxes added to a Tax Levy are raised and tagged. A card dragged along the hand moves
        /// to the place nearest where it is let go, even while an AI Player decides and while events play; it can be played by
        /// dropping it only while no events play. Not in the Spectator View.
        /// </summary>
        private void ShowHand(ScreenModel screen)
        {
            var opponentTurn = !screen.IsSpectatorView && screen.View.ActivePlayer != screen.Viewer;
            if (!handArea.TryGetComponent<CanvasGroup>(out var handGroup)) handGroup = handArea.gameObject.AddComponent<CanvasGroup>();
            // While the viewer pays the hand sinks below the screen edge (see GameAreas.PlaceForPayment) until the HAND button raises it.
            handGroup.alpha = 1f;
            // A card held while the screen is drawn again stays, so the drag carries on; it is given new callbacks below.
            var held = _held != null && !screen.IsSpectatorView
                && screen.Hand.Any(c => c.InstanceId == _heldId) ? _held : null;
            // A pointer resting on a hand card is carried over to the card's new juice: the pointer never learns the hand was drawn again.
            var pointerOn = new Dictionary<int, CardJuice.PointerState>();
            foreach (var pair in _handCards)
                if (pair.Value != null && pair.Value.TryGetComponent<CardJuice>(out var old) && old.Capture() is { } state) pointerOn[pair.Key] = state;
            // The Auto-sort button outlives the redraw: a click already begun on it still lands on the same object.
            var showsToggle = !screen.IsSpectatorView && !screen.ViewerPays;
            var toggleKept = showsToggle && handArea.Find("AutoSort") is { } found ? found.GetComponent<HoloButton>() : null;
            if (toggleKept != null) toggleKept.transform.SetParent(transform, false);
            ClearArea(handArea, held != null ? held.transform : null);

            var hand = screen.Hand;
            var layout = IsPortrait ? ScreenLayout.Portrait : ScreenLayout.Landscape;
            var plan = PlanHand(hand.Count, handArea.rect.width, handArea.rect.height, IsPortrait,
                HandRows.IsTwoRows(hand.Count, screen.HandPeakThisTurn, layout));
            if (showsToggle) ShowAutoSortToggle(screen, toggleKept);
            ShowHandPipStrip(screen, plan.StripY);
            if (HandRaisedFor(screen)) ShowHandScrim();
            ShowHandButton(screen);

            var cards = new RectTransform[hand.Count];
            var positions = new Vector2[hand.Count];
            // Where each place of the hand lies at rest, as an anchored position; a card of two rows moves on into the place of its new neighbour.
            var slots = plan.Origins.Select(o => new Vector2(o.x, -o.y)).ToArray();
            // Usable special cards, in hand order: they glow, and hop in turn.
            var usableInHand = hand.Where(c => screen.UsableSpecialCards.Contains(c.InstanceId)).Select(c => c.InstanceId).ToList();
            _handCards.Clear();
            var resumes = new List<(CardJuice Juice, CardJuice.PointerState State)>();
            for (var i = 0; i < hand.Count; i++)
            {
                var id = hand[i].InstanceId;
                var selected = screen.SelectedCard == id;
                var chosen = screen.ChosenCards.Contains(id);
                var winning = screen.WinningHint.CompletingCardIds.Contains(id);
                var angle = plan.Angles[i];
                var pivot = plan.Origins[i];
                // A selected, chosen or winning card stands out of its place, along the card's own up.
                if (selected || chosen || winning) pivot.y -= Raised;
                var keeps = held != null && id == _heldId;
                CardView card;
                if (keeps)
                {
                    card = held.GetComponent<CardView>();
                    _cards[id] = card;
                }
                else card = AddCard(handArea, hand[i], pivot.x, pivot.y, plan.Scale, ClickFor(screen, hand[i]) ?? RefusalClick(screen, id));
                _handCards[id] = (RectTransform)card.transform;
                cards[i] = (RectTransform)card.transform;
                if (keeps)
                {
                    // Its place in the hand, while it stays under the pointer.
                    var where = cards[i].anchoredPosition;
                    Ui.Place(cards[i], pivot.x, pivot.y, CardWidth, CardHeight);
                    positions[i] = cards[i].anchoredPosition;
                    cards[i].anchoredPosition = where;
                }
                else
                {
                    cards[i].localRotation = Quaternion.Euler(0f, 0f, angle);
                    positions[i] = cards[i].anchoredPosition;
                    if (!screen.IsSpectatorView)
                    {
                        var juice = card.gameObject.AddComponent<CardJuice>();
                        juice.Init(() => HandSways, i * 0.37f);
                        var slot = usableInHand.IndexOf(id);
                        if (slot >= 0) juice.HopInTurn(slot, usableInHand.Count);
                        if (pointerOn.TryGetValue(id, out var resting)) resumes.Add((juice, resting));
                    }
                }
                if (!screen.IsSpectatorView)
                {
                    var from = i;
                    var previewIndex = i;
                    var drag = keeps ? held : card.gameObject.AddComponent<CardDrag>();
                    IReadOnlyList<DropOffer> offers = null;
                    if (screen.EventsToPlay.Count == 0) screen.DropZones.TryGetValue(id, out offers);
                    int LandingIndex(Vector2 position) => LandingIndexOf(plan, position);
                    drag.Init(dropped =>
                    {
                        var overHand = IsOverHand(dropped.ScreenPoint);
                        var offer = overHand ? null : Lights.OfferAt(offers, dropped.ScreenPoint);
                        Lights.Clear();
                        _held = null;
                        if (overHand)
                        {
                            var index = LandingIndex(dropped.Position);
                            SettleHand(drag, cards, positions, from, flying: false);
                            if (hand.Count > 1) HandCardMoved?.Invoke(id, index);
                        }
                        else if (offer != null)
                        {
                            SettleHand(drag, cards, positions, from, flying: false);
                            // A Raise Shields played from a raised hand lowers it.
                            if (screen.HandAnswersOnly) _raisedHandDemand = null;
                            CardDropped?.Invoke(id, offer.Zone);
                        }
                        else if (AnswersRefusals(screen))
                        {
                            // The Tutorial Game answers a drop on no offered zone: the card goes home at once and the session refuses it.
                            SettleHand(drag, cards, positions, from, flying: false);
                            CardDropped?.Invoke(id, UnofferedZoneAt(screen, dropped.ScreenPoint));
                        }
                        else SettleHand(drag, cards, positions, from, flying: !ReduceMotion);
                    }, dragged =>
                    {
                        // Out of the hand the card is about to be played, not moved: the other cards stay in their places.
                        var overHand = IsOverHand(dragged.ScreenPoint);
                        var index = overHand && hand.Count > 1 ? LandingIndex(dragged.Position) : from;
                        if (index != previewIndex)
                        {
                            previewIndex = index;
                            PreviewHandMove(cards, positions, from, index, plan.TwoRows ? slots : null);
                        }
                        var over = overHand ? null : Lights.OfferAt(offers, dragged.ScreenPoint);
                        drag.SetOverDropZone(over != null);
                        Lights.ShowLabel(over, cards[from]);
                    }, () =>
                    {
                        CloseTurnRecap();
                        HandCardPickedUp?.Invoke();
                        _held = drag;
                        _heldId = id;
                        Lights.LightUp(offers);
                    });
                    if (keeps) drag.Resume();
                }
                // A card still held keeps the glow it has, and gains or loses it as the hint comes and goes.
                var glow = card.transform.Find(WinningGlowName);
                if (winning && glow == null) MarkWinningCard(card);
                else if (!winning && glow != null) Destroy(glow.gameObject);
                var usable = usableInHand.Contains(id);
                var usableGlow = card.transform.Find(UsableGlowName);
                if (usable && usableGlow == null) MarkUsableCard(card);
                else if (!usable && usableGlow != null) Destroy(usableGlow.gameObject);
                if (keeps) continue;
                if (selected) Highlight(card.gameObject, 4f, Tokens.Colors.Accent);
                else if (chosen) Tag(card.transform, screen.Panel == DecisionPanel.Discard ? "DISCARD" : "DOUBLE");
                // Answering an action played on the viewer, on the opponent's turn, only the usable cards are lit.
                else if (!screen.InputLocked && !usable && (screen.HandAnswersOnly || (!opponentTurn && ClickFor(screen, hand[i]) == null))) Dim(card.gameObject);
            }
            if (screen.ShowsSpeedUpHint) ShowSpeedUpHint();
            // Last, so a hovered card draws above the cards and hint added after it.
            foreach (var (juice, state) in resumes) juice.Resume(state);
        }

        /// <summary>The hand readout follows the fan's crest, behind cards that lift out of it.</summary>
        private void ShowHandPipStrip(ScreenModel screen, float top)
        {
            const float height = HandStripHeight, pipWidth = 11f, pipHeight = 16f, pipStep = 14f;
            const float padding = 18f, headingWidth = 64f, countWidth = 48f, gap = HandStripGap;
            var count = screen.HandCount;
            var places = Mathf.Max(count, screen.HandLimit);
            var pipsWidth = places * pipStep - (pipStep - pipWidth);
            var width = padding * 2f + headingWidth + countWidth + gap * 2f + pipsWidth;
            var strip = Ui.Panel("Hand pip strip", handArea, CardPalette.WithAlpha(Tokens.Colors.Background, 0.95f), roundedSprite);
            Ui.Place(strip.rectTransform, (handArea.rect.width - width) / 2f, top, width, height);
            Highlight(strip.gameObject, 1f, new Color32(42, 55, 96, 255));
            var heading = Ui.Text("Heading", strip.transform, _style.HeadingFont, Tokens.Type.Interface(15f), Tokens.Colors.TextMuted, TextAlignmentOptions.Center, "HAND");
            heading.characterSpacing = 2f;
            Ui.Place(heading.rectTransform, padding, 0f, headingWidth, height);
            var pips = Ui.Rect("Pips", strip.transform);
            Ui.Place(pips, padding + headingWidth + gap, (height - pipHeight) / 2f, pipsWidth, pipHeight);
            for (var i = 0; i < places; i++)
            {
                var filled = i < count;
                var excess = i >= screen.HandLimit;
                var colour = excess ? Tokens.Colors.Warning : filled ? Tokens.Colors.Accent : new Color32(58, 72, 112, 255);
                var pip = Ui.Panel(excess ? "Excess pip" : filled ? "Filled pip" : "Empty pip", pips, colour, roundedSprite);
                Ui.Place(pip.rectTransform, i * pipStep, 0f, pipWidth, pipHeight);
                if (filled) Highlight(pip.gameObject, 2f, CardPalette.WithAlpha(colour, 0.2f));
                else
                {
                    var empty = Ui.Panel("Empty centre", pip.transform, Tokens.Colors.Background, roundedSprite);
                    Ui.Stretch(empty.rectTransform, 1f, 1f, 1f, 1f);
                }
            }
            var total = Ui.Text("Count", strip.transform, _style.HeadingFont, Tokens.Type.Interface(15f), Tokens.Colors.TextMuted, TextAlignmentOptions.Center,
                $"{count}/{screen.HandLimit}");
            Ui.Place(total.rectTransform, width - padding - countWidth, 0f, countWidth, height);
            strip.rectTransform.SetAsFirstSibling();
        }

        private const string WinningGlowName = "Winning glow";

        /// <summary>The name of the glow on a usable special card in hand (Raise Shields, Double Tax).</summary>
        public const string UsableGlowName = "Usable glow";

        /// <summary>
        /// A usable special card in hand: a warm glow around it, pulsing unless Reduce Motion is on. Its hop is the card
        /// juice's (<see cref="CardJuice.HopInTurn"/>), which Reduce Motion also drops.
        /// </summary>
        private void MarkUsableCard(CardView card)
        {
            var glow = Ui.Panel(UsableGlowName, card.transform, CardPalette.WithAlpha(Tokens.Colors.Warning, UsableGlowAlpha), roundedSprite);
            Ui.Stretch(glow.rectTransform, -UsableGlowReach, -UsableGlowReach, -UsableGlowReach, -UsableGlowReach);
            glow.rectTransform.SetAsFirstSibling();
            glow.gameObject.AddComponent<HintPulse>().Configure(UsableGlowLowAlpha);
        }

        /// <summary>The usable-card glow's opacity at rest, its lowest opacity while pulsing, and how far it reaches beyond the card.</summary>
        private const float UsableGlowAlpha = 0.45f, UsableGlowLowAlpha = 0.35f, UsableGlowReach = 8f;

        /// <summary>The glow's opacity at rest, its lowest opacity while pulsing, and how far it reaches beyond the card.</summary>
        private const float WinGlowAlpha = 0.45f, WinGlowLowAlpha = 0.35f, WinGlowReach = 8f;

        /// <summary>
        /// The winning hint on a hand card: it glows in the accent colour, pulsing unless Reduce Motion is on.
        /// </summary>
        private void MarkWinningCard(CardView card)
        {
            var glow = Ui.Panel(WinningGlowName, card.transform, CardPalette.WithAlpha(Tokens.Colors.Accent, WinGlowAlpha), roundedSprite);
            Ui.Stretch(glow.rectTransform, -WinGlowReach, -WinGlowReach, -WinGlowReach, -WinGlowReach);
            glow.rectTransform.SetAsFirstSibling();
            glow.gameObject.AddComponent<HintPulse>().Configure(WinGlowLowAlpha);
        }

        /// <summary>
        /// The Auto-sort icon beside the hand in landscape, or between the Played Pile and Vault in portrait; it can be used
        /// whenever it is shown. A <paramref name="kept"/> button from the last draw is reused, so a click survives a redraw.
        /// </summary>
        private void ShowAutoSortToggle(ScreenModel screen, HoloButton kept)
        {
            var on = screen.AutoSort;
            HoloButton toggle;
            if (kept != null)
            {
                toggle = kept;
                toggle.transform.SetParent(handArea, false);
                for (var i = toggle.transform.childCount - 1; i >= 0; i--)
                {
                    var child = toggle.transform.GetChild(i);
                    if (child.name != "Sort arrow" && child.name != "Arrow head" && child.name != "Auto-sort tooltip") continue;
                    child.gameObject.SetActive(false);
                    Destroy(child.gameObject);
                }
                toggle.onClick.RemoveAllListeners();
                toggle.onClick.AddListener(() => AutoSortToggled?.Invoke(!on));
                toggle.interactable = true;
                toggle.Chosen = on;
                toggle.GetComponent<HandAutoSortAccessibility>().Init(on);
            }
            else
            {
                toggle = _style.SecondaryButton(handArea, "", () => AutoSortToggled?.Invoke(!on), true, Tokens.Type.Caption, boldFont);
                toggle.name = "AutoSort";
                toggle.Chosen = on;
                toggle.gameObject.AddComponent<HandAutoSortAccessibility>().Init(on);
            }
            // The round surface and horizontal arrows follow the row of hand cards.
            var surface = toggle.GetComponent<Image>();
            surface.sprite = Surfaces.Disc;
            surface.type = Image.Type.Simple;
            surface.preserveAspect = true;
            var color = on ? Tokens.Colors.Background : Tokens.Colors.Text;
            for (var arrow = 0; arrow < 2; arrow++)
            {
                var y = 18f + arrow * 16f;
                var stem = Ui.Panel("Sort arrow", toggle.transform, color);
                Ui.Place(stem.rectTransform, 16f, y, 24f, 3f);
                for (var side = -1; side <= 1; side += 2)
                {
                    var head = Ui.Panel("Arrow head", toggle.transform, color);
                    Ui.Place(head.rectTransform, 0f, 0f, 11f, 3f);
                    head.rectTransform.pivot = new Vector2(0f, 0.5f);
                    head.rectTransform.anchoredPosition = new Vector2(arrow == 0 ? 16f : 40f, -y - 1.5f);
                    head.rectTransform.localRotation = Quaternion.Euler(0f, 0f, (arrow == 0 ? 0f : 180f) + side * 45f);
                }
            }
            var portrait = GetComponent<DeviceLayout>().Layout == ScreenLayout.Portrait;
            Vector2 InHand(RectTransform area, Vector2 point) => handArea.InverseTransformPoint(area.TransformPoint(point));
            Vector2 centre;
            if (portrait)
            {
                var afterPlayedPile = InHand(playedPileArea, new Vector2(playedPileArea.rect.xMax, playedPileArea.rect.center.y));
                var beforeVault = InHand(vaultArea, new Vector2(vaultArea.rect.xMin, vaultArea.rect.center.y));
                centre = new Vector2((afterPlayedPile.x + beforeVault.x) / 2f, beforeVault.y);
            }
            else
            {
                var endTurn = (RectTransform)endTurnButton.transform;
                var beforeEndTurn = InHand(endTurn, new Vector2(endTurn.rect.xMin, endTurn.rect.center.y));
                centre = new Vector2(beforeEndTurn.x - Tokens.Space.L - AutoSortSize / 2f, handArea.rect.yMax);
            }
            var rect = (RectTransform)toggle.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(AutoSortSize, AutoSortSize);
            rect.anchoredPosition = centre - handArea.rect.center;
            var tip = LockTip.Create(toggle.transform, boldFont, $"Auto-sort hand · {(on ? "ON" : "OFF")}", 280f);
            tip.name = "Auto-sort tooltip";
            tip.anchorMin = tip.anchorMax = new Vector2(0.5f, 1f);
            tip.pivot = new Vector2(0.5f, 0f);
            tip.anchoredPosition = new Vector2(0f, 8f);
            LockTip.Attach(toggle.gameObject, tip);
        }

        /// <summary>Whether <paramref name="screenPoint"/> is over the viewer's hand, where a dropped card only changes the Hand order.</summary>
        private bool IsOverHand(Vector2 screenPoint) => Lights.Contains(handArea, screenPoint);

        /// <summary>
        /// Where <paramref name="zone"/> is drawn on the screen, or null when it has no area of its own yet: the Vault is
        /// the viewer's Vault area, the Table the surface of the whole Holo Floor (where a new Planet Group starts), a
        /// Planet Group or the Unassigned Rogue Planets their column on it and the Played Pile the pile in the middle. To make a new kind of Drop Zone work, give it an
        /// area here.
        /// </summary>
        public RectTransform DropAreaOf(DropZone zone)
        {
            switch (zone.Kind)
            {
                case DropZoneKind.Vault: return vaultArea;
                case DropZoneKind.Table: return _floorSurface;
                case DropZoneKind.PlayedPile: return playedPileArea;
                case DropZoneKind.PaymentArea: return _paymentDropArea;
                case DropZoneKind.PlanetGroup: return _groupDropAreas.TryGetValue(zone, out var group) ? group : null;
                // All the viewer's Unassigned Rogue Planets lie in one column, and the first goes with the Planet.
                case DropZoneKind.UnassignedRoguePlanet: return _unassignedDropArea;
                default: return null;
            }
        }

        /// <summary>
        /// Puts a card that was held back in the hand's order, over the other cards as they were: flying from where it was let
        /// go when <paramref name="flying"/>, else at once.
        /// </summary>
        private void SettleHand(CardDrag drag, RectTransform[] cards, Vector2[] positions, int from, bool flying)
        {
            StopHandSlide();
            _returnFlight.Stop();
            // Restore even on a no-op drop, which need not produce a new screen model.
            for (var c = 0; c < cards.Length; c++)
                if (c != from) cards[c].anchoredPosition = positions[c];
            var card = cards[from];
            void Settle()
            {
                if (card == null) return;
                card.anchoredPosition = positions[from];
                // The held card was drawn last; stack the hand in its order again, over the area's background and labels.
                foreach (var each in cards) each.SetAsLastSibling();
                drag.PutDown();
            }
            if (flying) _returnFlight = Tween.UIAnchoredPosition(card, card.anchoredPosition, positions[from], ReturnDuration, Ease.OutCubic)
                .OnComplete(Settle);
            else Settle();
        }

        private void StopHandSlide()
        {
            _handSlide.Stop();
        }

        private void OnDisable()
        {
            StopPlayPicture();
            StopHandSlide();
            _returnFlight.Stop();
        }

        /// <summary>Slides the other cards to the slots they would occupy after the existing hand move.</summary>
        private void PreviewHandMove(RectTransform[] cards, Vector2[] positions, int from, int to, Vector2[] rowSlots)
        {
            StopHandSlide();
            _handSlide = Sequence.Create();
            for (var i = 0; i < cards.Length; i++)
            {
                if (i == from || cards[i] == null) continue;
                var slot = i;
                if (from < to && i > from && i <= to) slot--;
                else if (to < from && i >= to && i < from) slot++;
                // An arc keeps each card's own height and tilt; in two rows a card moves on into the row of the place it takes.
                var target = rowSlots != null ? rowSlots[slot] : new Vector2(positions[slot].x, positions[i].y);
                _handSlide.Insert(0f, Tween.UIAnchoredPosition(cards[i], cards[i].anchoredPosition,
                    target, HandSlideDuration, Ease.OutCubic));
            }
        }

        /// <summary>Marks a card chosen to discard or pay with, or picked as a target, with a tag across it, which the card's own frame colour cannot hide.</summary>
        /// <param name="inTopStrip">Whether the tag goes over the name plate, beside the Cash Value, rather than across the middle.</param>
        private void Tag(Transform card, string text, bool inTopStrip = false)
        {
            var tag = Ui.Panel("Tag", card, CardPalette.Action, roundedSprite);
            if (inTopStrip) Ui.Place(tag.rectTransform, 56f, 6f, CardWidth - 66f, 40f);
            else Ui.Place(tag.rectTransform, 16f, (CardHeight - 48f) / 2f, CardWidth - 32f, 48f);
            var label = Ui.Text("Label", tag.transform, headingFont, Tokens.Type.Label, Tokens.Colors.Background, TextAlignmentOptions.Center, text);
            Ui.Stretch(label.rectTransform);
        }

        /// <summary>Whether a move the open step refuses is reported to the session, which counts it for the coach: the Tutorial Game while its coach shows and input is open.</summary>
        private static bool AnswersRefusals(ScreenModel screen) => screen.Coach != null && !screen.InputLocked;

        /// <summary>The click of a dimmed hand card in the Tutorial Game: reported, so the coach answers it; otherwise nothing.</summary>
        private Action RefusalClick(ScreenModel screen, int id) => AnswersRefusals(screen) ? () => CardClicked?.Invoke(id) : (Action)null;

        /// <summary>
        /// Where a hand card let go at <paramref name="screenPoint"/> landed among the Drop Zones the card is not offered (the Vault, the Table,
        /// the Played Pile, a Planet Group), or null when on none of them. The session answers a drop on a zone the card is not offered, in
        /// the Tutorial Game, with a refusal.
        /// </summary>
        private DropZone? UnofferedZoneAt(ScreenModel screen, Vector2 screenPoint)
        {
            var zones = new List<DropZone> { DropZone.Vault, DropZone.PlayedPile };
            zones.AddRange(_groupDropAreas.Keys);
            zones.Add(DropZone.OfUnassignedRoguePlanet(0));
            zones.Add(DropZone.Table);
            foreach (var zone in zones)
            {
                var area = DropAreaOf(zone);
                if (area != null && Lights.Contains(area, screenPoint)) return zone;
            }
            return null;
        }

        /// <summary>What clicking <paramref name="card"/> does: report it when it is selectable, otherwise nothing.</summary>
        private Action ClickFor(ScreenModel screen, Card card)
        {
            var id = card.InstanceId;
            // Answering an action, the one hand card that reacts is a Raise Shields that can answer; playing it lowers a raised hand.
            if (screen.HandAnswersOnly && screen.Hand.Any(c => c.InstanceId == id))
            {
                if (screen.InputLocked || !screen.IsUsableWhileAnswering(id)) return null;
                return () =>
                {
                    _raisedHandDemand = null;
                    CardClicked?.Invoke(id);
                };
            }
            var canReplace = !screen.InputLocked && screen.SelectedCard != null && screen.SelectedCard != id
                && screen.Hand.Any(c => c.InstanceId == id);
            return screen.SelectableCards.Contains(id) || canReplace ? () => CardClicked?.Invoke(id) : (Action)null;
        }

        /// <summary>
        /// A card lying at <paramref name="placement"/> that reports left clicks and taps to <paramref name="clicked"/>,
        /// if any, and otherwise ignores left clicks.
        /// </summary>
        private CardView AddCard(RectTransform parent, Card card, float x, float y, float scale, Action clicked,
            CardPlacement placement = default, bool plateOnTop = false)
        {
            using var cardScope = FrameSpikeLog.Measure(FramePart.Cards);
            var visual = library != null ? library.Find(card.Definition.Id) : null;
            var view = _pool.Acquire(card.InstanceId, card.Definition, visual, placement, parent);
            view.name = card.ToString();
            var rect = (RectTransform)view.transform;
            Ui.Place(rect, x, y, CardWidth, CardHeight);
            rect.localScale = new Vector3(scale, scale, 1f);
            _pool.Show(view, card.Definition, visual, placement);
            view.PlateOnTop = plateOnTop;
            view.GetComponent<CardPointer>().Init(zoom, clicked);
            _cards[card.InstanceId] = view;
            return view;
        }

        /// <summary>Closes the card enlarged in the middle of the screen; false when none is.</summary>
        public bool CloseZoom()
        {
            if (!zoom.IsOpen) return false;
            zoom.Close();
            return true;
        }

        /// <summary>The card drawn face up with instance id <paramref name="cardId"/> in the last render, or null.</summary>
        public CardView FindCard(int cardId) => _cards.TryGetValue(cardId, out var card) ? card : null;

        /// <summary>Where cards leave from or arrive at for <paramref name="player"/>'s hand: the viewer's hand, or their Comm Pod.</summary>
        public RectTransform HandOf(PlayerId player) => player == _viewer ? handArea : CommPodArea(player);

        /// <summary>Where cards arrive at for <paramref name="player"/>'s Vault: the viewer's Vault, or their Comm Pod.</summary>
        public RectTransform VaultOf(PlayerId player) => player == _viewer ? vaultArea : CommPodArea(player);

        /// <summary>Where cards leave from or arrive at for <paramref name="player"/>'s Table: the viewer's Table, or their Comm Pod.</summary>
        public RectTransform TableOf(PlayerId player) => player == _viewer ? tableArea : CommPodArea(player);

        /// <summary>
        /// Where <paramref name="player"/>'s Planet Group of <paramref name="system"/> is drawn (the group's frame in a
        /// Comm Pod, the group's column on the Holo Floor), or their whole Table when it is not on screen.
        /// </summary>
        public RectTransform GroupAreaOf(PlayerId player, StarSystemId system) =>
            _groupAreas.TryGetValue((player, system), out var area) && area != null ? area : TableOf(player);

        /// <summary>Where cards leave the draw pile.</summary>
        public RectTransform DrawPile => drawPileArea;

        /// <summary>Where played actions and discarded cards land.</summary>
        public RectTransform PlayedPile => playedPileArea;

        public RectTransform TurnText => turnText.rectTransform;

        public TMP_Text SystemsCount => systemsText;
        public TMP_Text PromptText => promptText;

        /// <summary>The player at the screen.</summary>
        public PlayerId Viewer => _viewer;

        /// <summary>The font of headings, for the text effects draw.</summary>
        public TMP_FontAsset HeadingFont => headingFont;

        public TMP_FontAsset BodyFont => bodyFont;

        /// <summary>The layer prompts, menus and the Shields Window are drawn on; effects are placed under it.</summary>
        public RectTransform OverlayArea => overlayArea;

        /// <summary>The areas of the game screen that shake together: everything but the backdrop, the overlay and the layers over it.</summary>
        public IEnumerable<RectTransform> ShakeTargets
        {
            get
            {
                yield return commPodsArea;
                yield return tableArea;
                yield return vaultArea;
                yield return handArea;
                yield return (RectTransform)turnText.transform.parent;
                yield return (RectTransform)drawPileArea.parent;
            }
        }

        /// <summary>The Vault total the screen was drawn with for <paramref name="player"/> (0 when it shows none).</summary>
        public int DrawnVaultTotal(PlayerId player) => _vaultReadouts.TryGetValue(player, out var r) ? r.Drawn : 0;

        /// <summary>Turns the viewer's Vault door dial when a receipt lands, unless Reduce Motion is on.</summary>
        public void TurnVaultDial(PlayerId player)
        {
            if (player == _viewer && _vaultBubble != null) _vaultBubble.TurnDial(ReduceMotion);
        }

        /// <summary>Shows <paramref name="total"/> as <paramref name="player"/>'s Vault total, while it counts up or down.</summary>
        public void ShowVaultTotal(PlayerId player, int total)
        {
            if (_vaultReadouts.TryGetValue(player, out var readout) && readout.Label != null) readout.Label.text = readout.Format(total);
        }

        /// <summary>One Vault total's text, how it is written for a given total, and the total it was drawn with.</summary>
        private readonly struct VaultReadout
        {
            public TMP_Text Label { get; }
            public System.Func<int, string> Format { get; }
            public int Drawn { get; }

            public VaultReadout(TMP_Text label, System.Func<int, string> format, int drawn)
            {
                Label = label;
                Format = format;
                Drawn = drawn;
            }
        }

        private RectTransform CommPodArea(PlayerId player) =>
            _commPods.TryGetValue(player, out var panel) ? panel : commPodsArea;

        /// <summary>A card face that only shows <paramref name="card"/>, centred on its pivot, for animations under <paramref name="parent"/>.</summary>
        public RectTransform CreateGhost(Card card, Transform parent)
        {
            var view = Instantiate(cardPrefab, parent, false);
            view.name = $"Ghost {card}";
            view.Show(card.Definition, library != null ? library.Find(card.Definition.Id) : null);
            return Centred((RectTransform)view.transform);
        }

        /// <summary>
        /// Outlines the flying copy of a card an AI Player played as it stays where it landed, drawn at
        /// <paramref name="scale"/>: <see cref="PlayedOutlineWidth"/> wide whatever the scale.
        /// </summary>
        public void HighlightPlayed(GameObject ghost, float scale) =>
            Highlight(ghost, PlayedOutlineWidth / Mathf.Max(scale, 0.1f), Tokens.Colors.Accent);

        /// <summary>A card back, for animating cards whose faces the viewer may not see, under <paramref name="parent"/>.</summary>
        public RectTransform CreateCardBack(Transform parent)
        {
            var back = CardBackLayer("Card back", parent);
            return Centred(back.rectTransform);
        }

        private static RectTransform Centred(RectTransform rect)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(CardWidth, CardHeight);
            rect.gameObject.AddComponent<CanvasGroup>().blocksRaycasts = false;
            return rect;
        }

        /// <summary>
        /// The inspected opponent's Table, the selected card enlarged beside its play menu above the hand, and the bar
        /// above the hand for the step a play or decision is at.
        /// </summary>
        private void ShowOverlay(ScreenModel screen)
        {
            ClearArea(overlayArea);
            ShowPlayedPile(screen);
            if (screen.PlayOptions.Count > 0 && screen.SelectedCard != null && _handCards.TryGetValue(screen.SelectedCard.Value, out var card))
                ShowPlayMenu(screen, screen.Hand.First(c => c.InstanceId == screen.SelectedCard), card);

            if (screen.Confirmation != null)
            {
                if (screen.ConfirmationOutcome != null) ShowOutcomeConfirmation(screen);
                else ShowBar($"{screen.Confirmation}?", screen.ConfirmationHint, BarBottomNow, Primary("CONFIRM", () => Confirmed?.Invoke(), screen.CanConfirm), CancelButton());
            }
            else if (screen.HighlightedCards.Count > 0)
            {
                ShowBar(screen.TargetText, CancelButton());
            }
            else if (screen.SelectableSystems.Count > 0 || screen.CanSelectUnassigned)
            {
                var systems = screen.SystemTaxOffers.Count > 0
                    ? screen.SystemTaxOffers.Select(offer => SystemButton(offer.System, offer))
                    : StarSystems.All.Where(s => screen.SelectableSystems.Contains(s.Id)).Select(s => SystemButton(s.Id));
                if (screen.CanSelectUnassigned) systems = systems.Append(UnassignedButton());
                ShowBar(screen.TargetText ?? (screen.CanSelectUnassigned ? "Choose a Star System or unassigned" : "Choose a Star System"),
                    systems.Append(CancelButton()).ToArray());
            }
            else if (screen.SelectablePlayers.Count > 0)
            {
                var players = screen.SelectablePlayers.OrderBy(p => p.Index).Select(p => PlayerButton(screen, p));
                ShowBar("Choose a player", players.Append(CancelButton()).ToArray());
            }
            else if (screen.Panel == DecisionPanel.Discard)
            {
                var bar = ShowBar(screen.PanelText, Primary("DISCARD", () => Confirmed?.Invoke(), screen.CanConfirm));
                ShowDiscardSelection(screen, bar);
            }
            else if (screen.Panel == DecisionPanel.RoguePlanet)
            {
                ShowBar(screen.PanelText, LowBarBottom,
                    Primary("ON ROGUE PLANET", () => ReceivedPlanetPlaced?.Invoke(true), minWidth: RoguePlanetButtonWidth),
                    Plain("AS USUAL", () => ReceivedPlanetPlaced?.Invoke(false), StandardButtonWidth));
            }
            else if (screen.Panel == DecisionPanel.Shields && screen.CanAcceptAction)
            {
                ShowShieldsWindow(screen);
            }

            if (screen.WinnerScreen != null) ShowWinner(screen);
            ShowTutorialComplete(screen);
        }

        private void ShowDiscardSelection(ScreenModel screen, RectTransform bar)
        {
            if (screen.ChosenCards.Count == 0) return;
            var names = screen.ChosenCards.Select(id =>
            {
                var definition = screen.Hand.First(card => card.InstanceId == id).Definition;
                var visual = library != null ? library.Find(definition.Id) : null;
                return CardVisualDefaults.OrDefault(visual != null ? visual.DisplayName : null, CardVisualDefaults.For(definition).DisplayName);
            });
            var selection = _style.Body("Discard selection", bar, string.Join(" · ", names), Tokens.Type.Caption, TextAlignmentOptions.Center);
            selection.textWrappingMode = TextWrappingModes.Normal;
            selection.raycastTarget = false;
            var height = selection.GetPreferredValues(selection.text, bar.rect.width, float.PositiveInfinity).y;
            Ui.Place(selection.rectTransform, 0f, -height - Gap, bar.rect.width, height);
        }

        /// <summary>A confirmation that explains the play's cost and outcome before committing it.</summary>
        private void ShowOutcomeConfirmation(ScreenModel screen)
        {
            var backdrop = Ui.Panel("Confirmation backdrop", overlayArea, Tokens.Colors.Overlay);
            Ui.Stretch(backdrop.rectTransform);
            backdrop.raycastTarget = true;
            var panel = Ui.Rect("Outcome confirmation", backdrop.transform);
            ModalGlass.Add(panel);
            _playControls.Add(panel);
            var width = Mathf.Min(800f, overlayArea.rect.width - 32f);
            var inner = width - 48f;
            var top = 24f;

            var title = _style.Heading("Confirmation title", panel.transform, $"{screen.Confirmation.ToUpperInvariant()}?", Tokens.Type.Label);
            PlaceText(title);
            top += 12f;
            var outcome = _style.Body("Confirmation outcome", panel.transform, screen.ConfirmationOutcome);
            PlaceText(outcome);
            foreach (var group in screen.ConfirmationGroups)
            {
                top += 12f;
                var row = _style.Body("Group outcome", panel.transform, group.Text);
                var pillWidth = 0f;
                TMP_Text complete = null;
                if (group.CompleteAfter)
                {
                    var pill = Ui.Panel("Complete pill", panel.transform, CardPalette.SystemColour(group.System), roundedSprite);
                    pill.pixelsPerUnitMultiplier = Tokens.Radius.Control;
                    complete = _style.Body("Complete", pill.transform, "COMPLETE", Tokens.Type.Caption,
                        TextAlignmentOptions.Center, Tokens.Colors.Background);
                    pillWidth = complete.GetPreferredValues().x + 24f;
                    var pillHeight = complete.GetPreferredValues().y + 8f;
                    Ui.Place(pill.rectTransform, width - 24f - pillWidth, top, pillWidth, pillHeight);
                    Ui.Stretch(complete.rectTransform, 8f, 4f, 8f, 4f);
                }
                var rowHeight = Mathf.Max(row.GetPreferredValues(group.Text, inner - pillWidth - 12f, float.PositiveInfinity).y,
                    complete != null ? complete.GetPreferredValues().y + 8f : 0f);
                row.textWrappingMode = TextWrappingModes.Normal;
                Ui.Place(row.rectTransform, 24f, top, inner - pillWidth - 12f, rowHeight);
                top += rowHeight;
            }

            var confirm = Primary(screen.ConfirmLabel, () => Confirmed?.Invoke(), screen.CanConfirm);
            var cancel = CancelButton();
            top += 24f;
            var buttons = new[] { confirm, cancel };
            var x = 24f;
            var rowBottom = top;
            foreach (var button in buttons)
            {
                button.transform.SetParent(panel.transform, false);
                var buttonWidth = Mathf.Min(((RectTransform)button.transform).sizeDelta.x, inner);
                if (x > 24f && x + buttonWidth > width - 24f)
                {
                    x = 24f;
                    top = rowBottom + Gap;
                }
                var label = button.GetComponentInChildren<TMP_Text>();
                label.textWrappingMode = TextWrappingModes.Normal;
                var height = Mathf.Max(ButtonHeight, label.GetPreferredValues(label.text, buttonWidth - 32f, float.PositiveInfinity).y + 16f);
                Ui.Place((RectTransform)button.transform, x, top, buttonWidth, height);
                rowBottom = Mathf.Max(rowBottom, top + height);
                x += buttonWidth + Gap;
            }
            var panelHeight = rowBottom + 24f;
            Ui.Place(panel, (overlayArea.rect.width - width) / 2f,
                (overlayArea.rect.height - panelHeight) / 2f, width, panelHeight);

            void PlaceText(TMP_Text text)
            {
                text.textWrappingMode = TextWrappingModes.Normal;
                var height = text.GetPreferredValues(text.text, inner, float.PositiveInfinity).y + 4f;
                Ui.Place(text.rectTransform, 24f, top, inner, height);
                top += height;
            }
        }

        /// <summary>
        /// The winner screen over the whole table: the winners' names, how the game ended, and their Complete Systems,
        /// each a chip above its Planets and add-ons for a single winner, or one row of chips per winner in a Tie, and the
        /// buttons to play again or return to the main menu.
        /// </summary>
        private void ShowWinner(ScreenModel screen)
        {
            var winner = screen.WinnerScreen;
            var area = overlayArea.rect;
            // The dimmed backdrop catches every click; the frame on it holds the result in a glowing panel.
            var panel = Ui.Panel("Winner", overlayArea, Tokens.Colors.Overlay);
            panel.raycastTarget = true;
            Ui.Stretch(panel.rectTransform);
            var root = panel.rectTransform;
            var frame = _style.Panel("Frame", root);
            Ui.Stretch(frame.rectTransform, Tokens.Space.Xl, Tokens.Space.Xl, Tokens.Space.Xl, Tokens.Space.Xl);
            Glow(frame.gameObject);

            var heading = _style.SectionLabel("Heading", root, "GAME OVER");
            heading.alignment = TextAlignmentOptions.Center;
            Ui.Place(heading.rectTransform, 0f, WinnerHeadingTop, area.width, HeadingHeight);
            var title = _style.Heading("Title", root, winner.Title.ToUpperInvariant(),
                winner.Winners.Count > 2 ? Tokens.Type.Heading : Tokens.Type.Display, TextAlignmentOptions.Center);
            Ui.Place(title.rectTransform, 0f, WinnerTitleTop, area.width, TitleHeight);
            var note = _style.Body("Note", root, winner.Note, alignment: TextAlignmentOptions.Center);
            Ui.Place(note.rectTransform, 0f, WinnerNoteTop, area.width, NoteHeight);

            var systemsTop = WinnerSystemsTop;
            if (winner.WinningMove != null)
            {
                var line = _style.Body("Winning move", root, winner.WinningMove,
                    alignment: TextAlignmentOptions.Center, colour: Tokens.Colors.Accent);
                var lineWidth = area.width - 2f * SummaryMargin;
                var lineTop = WinnerNoteTop + Mathf.Max(NoteHeight, note.preferredHeight);
                var lineHeight = Mathf.Ceil(line.GetPreferredValues(line.text, lineWidth, Mathf.Infinity).y);
                Ui.Place(line.rectTransform, SummaryMargin, lineTop, lineWidth, lineHeight);
                systemsTop = Mathf.Max(systemsTop, lineTop + lineHeight + Gap);
            }

            // Reserve every summary row and the buttons before fitting the systems into the remaining room.
            var summaryBottom = area.height - WinnerButtonsBottom - Gap;
            var systemsLimit = summaryBottom - (winner.Summary.Count + 1) * SummaryMinRowHeight - Gap;
            var systems = Ui.Rect("Winning systems", root);
            var systemsWidth = winner.Winners.Count == 1
                ? winner.CompleteSystems[winner.Winners[0]].Count * (CardWidth * WinnerCardScale + 72f) - Gap
                : winner.Winners.Max(p => 260f + winner.CompleteSystems[p].Count * (ChipWidth + Gap));
            Ui.Place(systems, 0f, 0f, Mathf.Max(1f, systemsWidth), 0f);
            float systemsHeight;
            if (winner.Winners.Count == 1) systemsHeight = ShowWinningSystems(screen, systems, winner.Winners[0], 0f);
            else
            {
                for (var w = 0; w < winner.Winners.Count; w++)
                    ShowTiedSystems(screen, systems, winner.Winners[w], w * (ChipHeight + 2f * Gap));
                systemsHeight = winner.Winners.Count * (ChipHeight + 2f * Gap) - 2f * Gap;
            }
            var systemsScale = Mathf.Min(1f, (area.width - 2f * SummaryMargin) / systems.rect.width,
                Mathf.Max(0f, systemsLimit - systemsTop) / systemsHeight);
            Ui.Place(systems, (area.width - systems.rect.width * systemsScale) / 2f, systemsTop, systems.rect.width, systemsHeight);
            systems.localScale = Vector3.one * systemsScale;
            ShowGameSummary(screen, root, systemsTop + systemsHeight * systemsScale + Gap, summaryBottom);

            var playAgain = _style.PrimaryButton(root, "PLAY AGAIN", () => PlayAgainChosen?.Invoke(), size: Tokens.Type.Label);
            playAgain.name = "PlayAgain";
            Ui.Place((RectTransform)playAgain.transform, area.width / 2f - WinnerButtonWidth - Gap, area.height - WinnerButtonsBottom, WinnerButtonWidth, BigButtonHeight);
            var mainMenu = _style.SecondaryButton(root, "MAIN MENU", () => MainMenuChosen?.Invoke(), size: Tokens.Type.Label);
            mainMenu.name = "MainMenu";
            Ui.Place((RectTransform)mainMenu.transform, area.width / 2f + Gap, area.height - WinnerButtonsBottom, WinnerButtonWidth, BigButtonHeight);
        }

        /// <summary>A single winner's Complete Systems side by side, each a chip above its Planets and add-ons.</summary>
        private float ShowWinningSystems(ScreenModel screen, RectTransform root, PlayerId player, float top)
        {
            const float scale = WinnerCardScale;
            const float columnWidth = CardWidth * scale + 72f;
            const float step = WinnerCardStep;
            var systems = screen.WinnerScreen.CompleteSystems[player];
            var left = (root.rect.width - systems.Count * columnWidth + Gap) / 2f;
            var bottom = top + ChipHeight;
            for (var g = 0; g < systems.Count; g++)
            {
                var group = systems[g];
                var x = left + g * columnWidth;
                var chip = GroupChip(root, group, screen.View.Tax(player, group.System));
                Ui.Place(chip, x + (columnWidth - Gap - ChipWidth) / 2f, top, ChipWidth, ChipHeight);

                var cards = TableCards(new[] { group }).ToList();
                for (var c = 0; c < cards.Count; c++)
                {
                    // The cards fan downwards and overlap: the name must be at the top of each, where it shows.
                    AddCard(root, cards[c], x + (columnWidth - Gap - CardWidth * scale) / 2f, top + ChipHeight + 12f + c * step, scale, null,
                        CardPlacement.In(group, cards[c]), plateOnTop: true);
                }

                var columnBottom = cards.Count == 0 ? top + ChipHeight : top + ChipHeight + 12f + (cards.Count - 1) * step + CardHeight * scale;
                bottom = Mathf.Max(bottom, columnBottom);
                // The sparks and the glow of the celebration are aimed at the whole column.
                var bounds = Ui.Rect("Column area", root);
                Ui.Place(bounds, x + (columnWidth - Gap - CardWidth * scale) / 2f, top, CardWidth * scale, columnBottom - top);
                RememberGroupArea(player, group, bounds);
            }
            return bottom;
        }

        /// <summary>
        /// The Game Summary under the winners' Complete Systems: a header and one row per player in seat order with the four
        /// numbers, each winner's row highlighted (every winner's, after a Tie). The rows share the room between
        /// <paramref name="top"/> and <paramref name="bottom"/>, so the buttons below stay where they are.
        /// </summary>
        private void ShowGameSummary(ScreenModel screen, RectTransform root, float top, float bottom)
        {
            var rows = screen.WinnerScreen.Summary;
            if (rows.Count == 0) return;
            var rowHeight = Mathf.Clamp((bottom - top) / (rows.Count + 1), SummaryMinRowHeight, SummaryRowHeight);
            var width = SummaryTableWidth();
            var left = (root.rect.width - width) / 2f;
            var table = Ui.Rect("Game Summary", root);
            Ui.Place(table, left, top, width, rowHeight * (rows.Count + 1));

            var columns = new[] { "PLAYER", "TURNS", "CRYSTALS", "PLANETS TAKEN", "BLOCKED" };
            SummaryRow(table, 0, rowHeight, width, columns, false, true);
            foreach (var row in rows)
            {
                var cells = new[]
                {
                    screen.NameOf(row.Player).ToUpperInvariant(),
                    row.TurnsPlayed.ToString(),
                    Crystals.Format(row.CrystalsCollected),
                    row.PlanetsTaken.ToString(),
                    row.ActionsBlocked.ToString(),
                };
                SummaryRow(table, row.Player.Index + 1, rowHeight, width, cells, row.IsWinner, false);
            }
        }

        /// <summary>The Game Summary's width: <see cref="SummaryWidth"/>, or what is left of the screen between the winner frame's margins when it is narrower.</summary>
        private float SummaryTableWidth() => Mathf.Min(SummaryWidth, overlayArea.rect.width - 2f * SummaryMargin);

        private void SummaryRow(RectTransform table, int index, float height, float width, string[] cells, bool winner, bool header)
        {
            var row = Ui.Rect(header ? "Header" : winner ? "Winner row" : "Row", table);
            Ui.Place(row, 0f, index * height, width, height);
            if (!header)
            {
                var back = Ui.Panel("Back", row, winner ? CardPalette.WithAlpha(Tokens.Colors.Accent, SummaryWinnerFill) : CardPalette.WithAlpha(Tokens.Colors.SurfaceRaised, SummaryRowFill));
                Ui.Stretch(back.rectTransform, 0f, 1f, 0f, 1f);
                if (winner)
                {
                    var stripe = Ui.Panel("Stripe", row, Tokens.Colors.Accent);
                    Ui.Place(stripe.rectTransform, 0f, 1f, 6f, height - 2f);
                }
            }

            var columnWidth = SummaryColumnWidth * width / SummaryWidth;
            var nameWidth = width - 4f * columnWidth;
            for (var c = 0; c < cells.Length; c++)
            {
                var first = c == 0;
                var font = header ? bodyFont : first || winner ? boldFont : bodyFont;
                var colour = header ? Tokens.Colors.TextMuted : winner ? Tokens.Colors.Accent : Tokens.Colors.Text;
                var text = Ui.Text("Cell", row, font, header ? Tokens.Type.Caption : Tokens.Type.Label, colour,
                    first ? TextAlignmentOptions.Left : TextAlignmentOptions.Center, cells[c]);
                text.overflowMode = TextOverflowModes.Ellipsis;
                Ui.Place(text.rectTransform, first ? Tokens.Space.L : nameWidth + (c - 1) * columnWidth, 0f,
                    first ? nameWidth - Tokens.Space.L : columnWidth, height);
            }
        }


        /// <summary>One row for a winner of a Tie: their name, then a chip for each of their Complete Systems.</summary>
        private void ShowTiedSystems(ScreenModel screen, RectTransform root, PlayerId player, float top)
        {
            const float nameWidth = 260f;
            var systems = screen.WinnerScreen.CompleteSystems[player];
            var width = nameWidth + systems.Count * (ChipWidth + Gap);
            var left = (root.rect.width - width) / 2f;
            var name = Ui.Text("Name", root, boldFont, Tokens.Type.Lead, Tokens.Colors.Text, TextAlignmentOptions.Right,
                screen.NameOf(player).ToUpperInvariant());
            Ui.Place(name.rectTransform, left, top, nameWidth - 2f * Gap, ChipHeight);
            for (var g = 0; g < systems.Count; g++)
            {
                var chip = GroupChip(root, systems[g], screen.View.Tax(player, systems[g].System));
                Ui.Place(chip, left + nameWidth + g * (ChipWidth + Gap), top, ChipWidth, ChipHeight);
                RememberGroupArea(player, systems[g], (RectTransform)chip);
            }
        }

        /// <summary>
        /// The Shields Window, centred on the shared modal glass: who the action comes from, the action and what it is aimed
        /// at, a ring that counts the seconds down, where the action stands, and the buttons to raise shields or let it
        /// through. A disabled Raise Shields shows the session's reason underneath.
        /// </summary>
        private void ShowShieldsWindow(ScreenModel screen)
        {
            const float pad = 28f, lineHeight = 32f, titleHeight = 46f, ringSize = 76f, buttonHeight = 64f;
            var prompt = screen.ShieldPrompt;
            var area = overlayArea.rect;
            var width = Mathf.Min(ShieldsWindowWidth, area.width - 32f);
            var textWidth = width - 2f * pad - ringSize - Gap;
            var root = Ui.Rect("Shields Window", overlayArea);
            ModalGlass.Add(root, CardPalette.Action);

            var source = Ui.Text("Source", root, boldFont, Tokens.Type.Caption, CardPalette.Action, TextAlignmentOptions.Left, prompt.Source.ToUpperInvariant());
            Ui.Place(source.rectTransform, pad, 24f, textWidth, 26f);
            var action = Ui.Text("Action", root, headingFont, Tokens.Type.Interface(34f), Tokens.Colors.Text, TextAlignmentOptions.Left, prompt.Action.ToUpperInvariant());
            action.enableAutoSizing = true;
            action.fontSizeMax = Tokens.Type.Scaled(Tokens.Type.Interface(34f));
            action.fontSizeMin = Tokens.Type.Interface(18f);
            action.textWrappingMode = TextWrappingModes.NoWrap;
            Ui.Place(action.rectTransform, pad, 52f, textWidth, titleHeight);
            var top = 52f + titleHeight;

            var lines = new[]
            {
                (Text: $"on {prompt.Target}", Colour: Tokens.Colors.Text),
                (Text: prompt.Status, Colour: prompt.ActionIsCancelled ? CardPalette.Action : Tokens.Colors.Accent),
            };
            foreach (var line in lines)
            {
                var text = Ui.Text("Line", root, boldFont, Tokens.Type.Body, line.Colour, TextAlignmentOptions.Left, line.Text);
                text.textWrappingMode = TextWrappingModes.Normal;
                var heightOfLine = Mathf.Max(lineHeight, text.GetPreferredValues(line.Text, width - 2f * pad, float.PositiveInfinity).y);
                Ui.Place(text.rectTransform, pad, top, width - 2f * pad, heightOfLine);
                top += heightOfLine;
            }

            var buttonsTop = top + Gap;
            var height = buttonsTop + buttonHeight + RaiseShieldsReasonGap + RaiseShieldsReasonHeight + 20f;
            Ui.Place(root, (area.width - width) / 2f, (area.height - height) / 2f, width, height);

            // The ring: a faint track and, over it, the time left, with the whole seconds in the middle.
            var track = Ui.Panel("Time track", root, CardPalette.WithAlpha(Color.white, 0.12f), Surfaces.ThickRing);
            Ui.Place(track.rectTransform, width - pad - ringSize, 24f, ringSize, ringSize);
            track.raycastTarget = false;
            _shieldsWindowRing = Ui.Panel("Time ring", root, CardPalette.Action, Surfaces.ThickRing);
            Ui.Place(_shieldsWindowRing.rectTransform, width - pad - ringSize, 24f, ringSize, ringSize);
            _shieldsWindowRing.type = Image.Type.Filled;
            _shieldsWindowRing.fillMethod = Image.FillMethod.Radial360;
            _shieldsWindowRing.fillOrigin = (int)Image.Origin360.Top;
            _shieldsWindowRing.fillClockwise = false;
            _shieldsWindowRing.raycastTarget = false;
            _shieldsWindowSeconds = Ui.Text("Seconds", root, headingFont, Tokens.Type.Interface(30f), CardPalette.Action, TextAlignmentOptions.Center, "");
            Ui.Place(_shieldsWindowSeconds.rectTransform, width - pad - ringSize, 24f, ringSize, ringSize);
            _shieldsWindowSeconds.raycastTarget = false;

            var buttonWidth = (width - 2f * pad - Gap) / 2f;
            var raise = RaiseShieldsButton(screen.CanRaiseShields);
            var letThrough = Plain(prompt.ActionIsCancelled ? "LET IT GO" : "LET IT THROUGH", () => ActionAccepted?.Invoke(), buttonWidth);
            var buttons = new[] { raise, letThrough };
            for (var i = 0; i < buttons.Length; i++)
            {
                var rect = (RectTransform)buttons[i].transform;
                rect.SetParent(root, false);
                Ui.Place(rect, pad + i * (buttonWidth + Gap), buttonsTop, buttonWidth, buttonHeight);
            }
            ShowRaiseShieldsReason(screen, root, pad, buttonsTop + buttonHeight, buttonWidth);
            ShowTimeLeft(screen);
        }

        private const float RaiseShieldsReasonGap = 4f;
        private static float RaiseShieldsReasonHeight => Tokens.Type.Scaled(24f);

        private void ShowRaiseShieldsReason(ScreenModel screen, RectTransform parent, float left, float buttonBottom, float width)
        {
            var reason = screen.RaiseShieldsDisabledReason;
            if (reason == null) return;
            var note = Ui.Text(reason, parent, bodyFont, Tokens.Type.Caption, Tokens.Colors.TextMuted, TextAlignmentOptions.Center, reason);
            Ui.Place(note.rectTransform, left, buttonBottom + RaiseShieldsReasonGap, width, RaiseShieldsReasonHeight);
        }

        private HoloButton RaiseShieldsButton(bool enabled) =>
            enabled
                ? Tinted("RAISE SHIELDS", CardPalette.Shield, () => ShieldsRaised?.Invoke(), RaiseShieldsButtonWidth)
                : Outlined("RAISE SHIELDS", Tokens.Colors.TextMuted, () => ShieldsRaised?.Invoke(), RaiseShieldsButtonWidth, false);

        /// <summary>
        /// The selected card enlarged above the hand, over <paramref name="inHand"/> where it can, with its play menu
        /// beside it: one button per play in the screen's order, the plays in the accent teal and putting it in the Vault
        /// in Crystal gold, then Cancel.
        /// </summary>
        private void ShowPlayMenu(ScreenModel screen, Card selected, RectTransform inHand)
        {
            var menu = _style.Panel("PlayMenu", overlayArea, catchesClicks: true);
            _playControls.Add(menu.rectTransform);
            Glow(menu.gameObject);
            var entries = screen.PlayOptions.Count + 1;
            var height = 8f + entries * (ButtonHeight + 8f);

            var buttons = new List<RectTransform>();
            for (var i = 0; i < screen.PlayOptions.Count; i++)
            {
                var index = i;
                var option = screen.PlayOptions[i];
                UnityEngine.Events.UnityAction chosen = () => PlayChosen?.Invoke(index);
                var enabled = !option.IsLocked;
                var button = option.Kind == PlayKind.Vault
                    ? _style.TintedButton(menu.transform, option.Label, CardPalette.Crystal, chosen, enabled, Tokens.Type.Label, boldFont)
                    : _style.PrimaryButton(menu.transform, option.Label, chosen, enabled, Tokens.Type.Label, boldFont);
                if (option.IsLocked) MarkLocked(button);
                buttons.Add((RectTransform)button.transform);
            }
            var cancel = CancelButton();
            cancel.transform.SetParent(menu.transform, false);
            buttons.Add((RectTransform)cancel.transform);
            // Wide enough for the longest entry, such as a placement on an Unassigned Rogue Planet.
            var width = Mathf.Max(MenuWidth, 16f + buttons.Max(b =>
            {
                var label = b.GetComponentInChildren<TextMeshProUGUI>();
                return label.GetPreferredValues(label.text).x + 24f + (b.Find("Lock") != null ? LockedLabelShift : 0f);
            }));

            // The enlarged card and the menu side by side, standing on the hand and centred over the selected card,
            // kept on screen.
            var area = overlayArea.rect;
            width = Mathf.Min(width, area.width - 16f);
            var buttonHeights = buttons.Select(b =>
            {
                var label = b.GetComponentInChildren<TMP_Text>();
                label.textWrappingMode = TextWrappingModes.Normal;
                return Mathf.Max(ButtonHeight, label.GetPreferredValues(label.text, width - 48f, float.PositiveInfinity).y + 12f);
            }).ToArray();
            height = 8f + buttonHeights.Sum(h => h + 8f);
            var bottom = TopLeft(handArea).y - Gap;
            var caption = (RectTransform)playsArea.parent.Find("Plays left label");
            var hudBottom = new[] { promptText.rectTransform, caption, playsArea, systemsText.rectTransform }
                .Where(rect => rect != null && rect.gameObject.activeSelf)
                .Max(rect => area.yMax - GameAreas.LocalRect(overlayArea, rect).yMin) + Gap;
            var stacked = zoom.CardSize.x * SelectedCardScale + Gap + width > area.width - 16f;
            var menuTop = Mathf.Max(8f, bottom - height);
            var pictureBottom = stacked ? menuTop - Gap : bottom;
            var selectedScale = Mathf.Clamp((pictureBottom - hudBottom) / (zoom.CardSize.y + CardZoom.ButtonSpace),
                0.1f, SelectedCardScale);
            var cardSize = zoom.CardSize * selectedScale;
            var centre = GameAreas.LocalRect(overlayArea, inHand).center.x - area.xMin;
            var total = cardSize.x + Gap + width;
            var left = stacked ? (area.width - width) / 2f : Mathf.Clamp(centre - total / 2f, 8f, area.width - total - 8f);

            var enlarged = (RectTransform)zoom.Create(overlayArea, selected.Definition).transform;
            _playControls.Add(enlarged);
            enlarged.SetAsFirstSibling();
            // Its HOW IT WORKS button hangs below it, so the card stands that much higher to keep the button off the hand.
            var cardBottom = pictureBottom - CardZoom.ButtonSpace * selectedScale;
            Ui.Place(enlarged, stacked ? (area.width - cardSize.x) / 2f : left, Mathf.Max(8f, cardBottom - cardSize.y), zoom.CardSize.x, zoom.CardSize.y);
            enlarged.localScale = new Vector3(selectedScale, selectedScale, 1f);

            Ui.Place(menu.rectTransform, stacked ? left : left + cardSize.x + Gap, menuTop, width, height);
            var buttonTop = 8f;
            for (var i = 0; i < buttons.Count; i++)
            {
                Ui.Place(buttons[i], 8f, buttonTop, width - 16f, buttonHeights[i]);
                if (i < screen.PlayOptions.Count && screen.PlayOptions[i].IsLocked)
                    ShowLockTip(buttons[i], buttonTop + buttonHeights[i] + 2f, screen.PlayOptions[i].LockReason);
                buttonTop += buttonHeights[i] + 8f;
            }
            LiftPlayPicture(enlarged, inHand, selected.InstanceId, menu.rectTransform);
        }

        /// <summary>How far the label of a locked play menu entry moves right to make room for its lock.</summary>
        private const float LockedLabelShift = Tokens.Space.M + 16f;

        /// <summary>Marks a play menu entry that is not legal now with a lock before its label; the button is already dimmed and cannot be pressed.</summary>
        private static void MarkLocked(HoloButton button)
        {
            var glyph = LockGlyph.Create(button.transform, Tokens.Colors.DisabledButtonLabel, 16f);
            glyph.anchoredPosition = new Vector2(Tokens.Space.M, 0f);
            button.GetComponentInChildren<TMP_Text>().rectTransform.offsetMin = new Vector2(Tokens.Space.S + LockedLabelShift, 0f);
        }

        /// <summary>
        /// The tooltip of the locked play menu entry <paramref name="button"/>, hidden until it is hovered or tapped: it
        /// reads <paramref name="reason"/> and hangs <paramref name="top"/> down the menu with the button's left edge and width.
        /// </summary>
        private void ShowLockTip(RectTransform button, float top, string reason)
        {
            var tip = LockTip.Create(button.parent, boldFont, reason, button.rect.width);
            Ui.Place(tip, button.anchoredPosition.x, top, button.rect.width, tip.rect.height);
            LockTip.Attach(button.gameObject, tip);
        }

        /// <summary>A bar centred above the hand with <paramref name="text"/> and <paramref name="buttons"/> side by side.</summary>
        private RectTransform ShowBar(string text, params Button[] buttons) => ShowBar(text, null, BarBottomNow, buttons);

        /// <summary>A centred bar <paramref name="bottom"/> above the screen's bottom edge with <paramref name="text"/> and <paramref name="buttons"/> side by side.</summary>
        private void ShowBar(string text, float bottom, params Button[] buttons) => ShowBar(text, null, bottom, buttons);

        /// <summary>A bar like <see cref="ShowBar(string, float, Button[])"/> with a line of <paramref name="hint"/> under its text, when there is one.</summary>
        private RectTransform ShowBar(string text, string hint, float bottom, params Button[] buttons)
        {
            var area = overlayArea.rect;
            var hasHint = !string.IsNullOrEmpty(hint);
            TMP_Text hintLabel = null;
            var bar = _style.Panel("Bar", overlayArea, catchesClicks: true);
            _playControls.Add(bar.rectTransform);
            Glow(bar.gameObject);

            var label = Ui.Text("Label", bar.transform, boldFont, Tokens.Type.Body, Tokens.Colors.Text, TextAlignmentOptions.Left, text);
            if (hasHint) hintLabel = _style.Body("Hint", bar.transform, hint, Tokens.Type.Caption, TextAlignmentOptions.Left, Tokens.Colors.Text);
            var labelWidth = Mathf.Max(label.GetPreferredValues(text).x, hasHint ? hintLabel.GetPreferredValues(hint).x : 0f) + 8f;
            var widths = buttons.Select(b => ((RectTransform)b.transform).sizeDelta.x).ToList();
            var heights = buttons.Select(b => Mathf.Max(ButtonHeight, ((RectTransform)b.transform).sizeDelta.y)).ToList();
            var width = 24f + labelWidth + widths.Sum(w => Gap + w) + 12f;
            if (width > area.width - 16f)
            {
                width = area.width - 16f;
                label.textWrappingMode = TextWrappingModes.Normal;
                var labelHeight = Mathf.Max(32f, label.GetPreferredValues(text, width - 48f, float.PositiveInfinity).y);
                Ui.Place(label.rectTransform, 24f, 12f, width - 48f, labelHeight);
                var column = 24f;
                var row = 12f + labelHeight + Gap;
                if (hasHint)
                {
                    hintLabel.textWrappingMode = TextWrappingModes.Normal;
                    var wrappedHintHeight = hintLabel.GetPreferredValues(hint, width - 48f, float.PositiveInfinity).y;
                    Ui.Place(hintLabel.rectTransform, 24f, row - Gap / 2f, width - 48f, wrappedHintHeight);
                    row += wrappedHintHeight;
                }
                var rowHeight = ButtonHeight;
                for (var i = 0; i < buttons.Length; i++)
                {
                    var buttonWidth = Mathf.Min(widths[i], width - 48f);
                    var buttonLabel = buttons[i].GetComponentInChildren<TMP_Text>();
                    buttonLabel.textWrappingMode = TextWrappingModes.Normal;
                    var buttonHeight = Mathf.Max(heights[i],
                        buttonLabel.GetPreferredValues(buttonLabel.text, buttonWidth - 32f, float.PositiveInfinity).y + 12f);
                    if (column > 24f && column + buttonWidth > width - 24f)
                    {
                        column = 24f;
                        row += rowHeight + Gap;
                        rowHeight = ButtonHeight;
                    }
                    buttons[i].transform.SetParent(bar.transform, false);
                    Ui.Place((RectTransform)buttons[i].transform, column, row, buttonWidth, buttonHeight);
                    rowHeight = Mathf.Max(rowHeight, buttonHeight);
                    column += buttonWidth + Gap;
                }
                var height = row + rowHeight + 12f;
                Ui.Place(bar.rectTransform, 8f, Mathf.Clamp(area.height - bottom - height, 8f, area.height - height - 8f), width, height);
                return bar.rectTransform;
            }
            var barHeight = Mathf.Max(BarHeight, heights.DefaultIfEmpty(0f).Max() + 2f * BarButtonMargin);
            var lineHeight = label.GetPreferredValues(text).y;
            var hintHeight = hasHint ? hintLabel.GetPreferredValues(hint).y : 0f;
            if (hasHint) barHeight = Mathf.Max(barHeight, lineHeight + hintHeight + 20f);
            Ui.Place(bar.rectTransform, Mathf.Max(8f, (area.width - width) / 2f), area.height - bottom - barHeight, width, barHeight);
            if (hasHint)
            {
                var top = (barHeight - lineHeight - hintHeight) / 2f;
                Ui.Place(label.rectTransform, 24f, top, labelWidth, lineHeight);
                Ui.Place(hintLabel.rectTransform, 24f, top + lineHeight, labelWidth, hintHeight);
            }
            else Ui.Place(label.rectTransform, 24f, 0f, labelWidth, barHeight);

            var x = 24f + labelWidth + Gap;
            for (var i = 0; i < buttons.Length; i++)
            {
                buttons[i].transform.SetParent(bar.transform, false);
                Ui.Place((RectTransform)buttons[i].transform, x, (barHeight - heights[i]) / 2f, widths[i], heights[i]);
                x += widths[i] + Gap;
            }
            return bar.rectTransform;
        }

        private HoloButton Primary(string label, Action clicked, bool interactable = true, float minWidth = StandardButtonWidth) =>
            Fit(_style.PrimaryButton(overlayArea, label, () => clicked(), interactable, Tokens.Type.Caption), minWidth);

        private HoloButton Plain(string label, Action clicked, float minWidth, bool interactable = true) =>
            Fit(_style.SecondaryButton(overlayArea, label, () => clicked(), interactable, Tokens.Type.Caption), minWidth);

        /// <summary>A button in a colour that stands for something: Crystal gold for paying, the shield colour for raising shields.</summary>
        private HoloButton Tinted(string label, Color colour, Action clicked, float minWidth, bool interactable = true) =>
            Fit(_style.TintedButton(overlayArea, label, colour, () => clicked(), interactable, Tokens.Type.Caption), minWidth);

        /// <summary>A button with only its label, for a low-key action such as Undo.</summary>
        private HoloButton Quiet(string label, Action clicked, float minWidth, bool interactable = true) =>
            Fit(_style.QuietButton(overlayArea, label, () => clicked(), interactable, Tokens.Type.Caption), minWidth);

        /// <summary>A button drawn as a frame and label in <paramref name="colour"/>, ranking under a filled button.</summary>
        private HoloButton Outlined(string label, Color colour, Action clicked, float minWidth, bool interactable = true) =>
            Fit(_style.OutlinedButton(overlayArea, label, colour, () => clicked(), interactable, Tokens.Type.Caption), minWidth);

        private HoloButton CancelButton() => Plain("CANCEL", () => Cancelled?.Invoke(), DismissButtonWidth);

        /// <summary>Sizes a bar button: at least <paramref name="minWidth"/> wide, wider when its label needs the room.</summary>
        private static HoloButton Fit(HoloButton button, float minWidth)
        {
            var label = button.GetComponentInChildren<TMP_Text>();
            var width = Mathf.Max(minWidth, label.GetPreferredValues(label.text).x + 2f * ButtonPadding);
            ((RectTransform)button.transform).sizeDelta = new Vector2(width, ButtonHeight);
            return button;
        }

        /// <summary>A strip of <paramref name="colour"/> down the left edge of <paramref name="button"/>.</summary>
        private static void Stripe(Button button, Color colour)
        {
            var stripe = Ui.Panel("Stripe", button.transform, colour).rectTransform;
            stripe.anchorMin = stripe.pivot = new Vector2(0f, 0f);
            stripe.anchorMax = new Vector2(0f, 1f);
            stripe.offsetMin = Vector2.zero;
            stripe.offsetMax = new Vector2(8f, 0f);
        }

        /// <summary>A Star System to choose, in the look of a Planet Group chip: a stripe of its colour beside its name.</summary>
        private Button SystemButton(StarSystemId id, SystemTaxOffer offer = null)
        {
            var system = StarSystems.Get(id);
            var button = Plain(system.Name.ToUpperInvariant(), () => SystemChosen?.Invoke(id), SystemButtonWidth);
            button.name = system.Name;
            Stripe(button, CardPalette.SystemColour(id));
            if (offer != null) AddTaxLine(button, offer);
            return button;
        }

        /// <summary>
        /// The Tax a Tax Levy on a Star System would charge under the name on its button, in smaller gold, followed in a
        /// dimmer colour by who pays it. The button grows to fit the line.
        /// </summary>
        private void AddTaxLine(HoloButton button, SystemTaxOffer offer)
        {
            var who = offer.Payers == TaxPayers.EveryOpponent ? "each" : "from one opponent";
            var dim = ColorUtility.ToHtmlStringRGB(Tokens.Colors.TextMuted);
            // Double Taxes chosen so far are already in the amount; the multiplier beside it says why it is larger.
            var multiplier = offer.DoubleTaxes > 0
                ? $" <color=#{ColorUtility.ToHtmlStringRGB(Tokens.Colors.Accent)}>×{offer.Multiplier}</color>" : "";
            AddChoiceDetail(button, "Tax", $"{Crystals.Format(offer.Tax)}{multiplier} <color=#{dim}>{who}</color>", CardPalette.Crystal);
        }

        private void AddChoiceDetail(HoloButton button, string detailName, string text, Color colour)
        {
            var name = button.GetComponentInChildren<TMP_Text>();
            var detail = Ui.Text(detailName, button.transform, boldFont, Tokens.Type.Small, colour, TextAlignmentOptions.Center, text);
            detail.textWrappingMode = TextWrappingModes.NoWrap;
            detail.raycastTarget = false;
            // The two lines take the height their type needs, with the button's usual margin around them and at least a
            // little more than a one-line button, so a larger type scale or Text Size grows the button instead of clipping.
            var nameHeight = name.GetPreferredValues(name.text).y;
            var detailSize = detail.GetPreferredValues(detail.text);
            var height = Mathf.Max(ButtonHeight + Tokens.Space.S, nameHeight + detailSize.y + 2f * Tokens.Space.S);
            var margin = (height - nameHeight - detailSize.y) / 2f;

            detail.rectTransform.anchorMin = Vector2.zero;
            detail.rectTransform.anchorMax = new Vector2(1f, 0f);
            detail.rectTransform.offsetMin = new Vector2(Tokens.Space.S, margin);
            detail.rectTransform.offsetMax = new Vector2(-Tokens.Space.S, margin + detailSize.y);

            name.rectTransform.anchorMin = Vector2.zero;
            name.rectTransform.anchorMax = Vector2.one;
            name.rectTransform.offsetMin = new Vector2(name.rectTransform.offsetMin.x, margin + detailSize.y);
            name.rectTransform.offsetMax = new Vector2(name.rectTransform.offsetMax.x, -margin);
            name.verticalAlignment = VerticalAlignmentOptions.Middle;

            var rect = (RectTransform)button.transform;
            var width = Mathf.Max(rect.sizeDelta.x, detailSize.x + 2f * ButtonPadding);
            rect.sizeDelta = new Vector2(width, height);
        }

        /// <summary>Unassigned to choose for a Rogue Planet, in the look of a Star System button with a muted stripe.</summary>
        private Button UnassignedButton()
        {
            var button = Plain("UNASSIGNED", () => UnassignedChosen?.Invoke(), StandardButtonWidth);
            button.name = "Unassigned";
            Stripe(button, Tokens.Colors.TextMuted);
            return button;
        }

        /// <summary>A player to choose, with a payment hint when the play charges them.</summary>
        private Button PlayerButton(ScreenModel screen, PlayerId player)
        {
            var name = screen.NameOf(player);
            var button = Plain(name.ToUpperInvariant(), () => PlayerChosen?.Invoke(player), PlayerButtonWidth);
            button.name = name;
            var offer = screen.PlayerPaymentOffers.FirstOrDefault(o => o.Player == player);
            if (offer != null)
            {
                var colour = offer.Coverage switch
                {
                    PaymentCoverage.Nothing => Tokens.Colors.TextMuted,
                    PaymentCoverage.Full => CardPalette.Crystal,
                    _ => Tokens.Colors.Warning,
                };
                AddChoiceDetail(button, "Payment offer", offer.Text, colour);
            }
            return button;
        }
        private TMP_Text AreaLabel(RectTransform area, string text, float height = 26f)
        {
            var label = _style.SectionLabel("Label", area, text);
            Ui.Place(label.rectTransform, 4f, 0f, area.rect.width - 8f, height);
            return label;
        }

        private static void Clickable(Image image, Action clicked)
        {
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(() => clicked());
        }

        /// <summary>Fades out something that cannot be clicked now.</summary>
        private static void Dim(GameObject target) => target.AddComponent<CanvasGroup>().alpha = 0.45f;

        /// <summary>The soft accent glow around a panel the player decides on (a prompt, an enlarged Table): the design system's hover glow.</summary>
        private static void Glow(GameObject target)
        {
            var outline = target.AddComponent<Outline>();
            outline.effectColor = CardPalette.WithAlpha(Tokens.Colors.Accent, Tokens.Glow.Hover);
            outline.effectDistance = new Vector2(Tokens.Glow.Distance, -Tokens.Glow.Distance);
            outline.useGraphicAlpha = false;
        }

        private static void Highlight(GameObject target, float width, Color colour)
        {
            var outline = target.AddComponent<Outline>();
            outline.effectColor = colour;
            outline.effectDistance = new Vector2(width, -width);
        }
    }
}
