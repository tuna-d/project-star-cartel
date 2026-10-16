using System;
using System.Collections.Generic;
using System.Linq;
using PrimeTween;
using StarCartel.GameCore;
using StarCartel.Interaction;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace StarCartel.Presentation
{
    /// <summary>
    /// Draws a <see cref="ScreenModel"/> on the Game scene: the opponents' compact panels along the top, the turn and
    /// piles in the middle, the viewer's Table above their hand along the bottom and their Vault as one stack down the
    /// right edge beside both, and over them the inspected
    /// opponent's Table enlarged, the discard pile's cards or the whole Move Log, the selected card enlarged beside its play menu and the
    /// bar for choosing a Star System, a player or a card on a Table, confirming a play, discarding or paying, or
    /// the shield prompt, or once the game is over the winner screen; or, instead of all that, the
    /// Handoff Screen. Redraws everything on each call, holds no rules and reports clicks through its events; a card
    /// can be enlarged in the <see cref="CardZoom"/> with right click or a touch long press. While auto-play is on, a
    /// badge over everything says so. In the Spectator View every opponent's hand shows small in their panel, and a badge says so.
    /// The areas are laid out by Star Cartel → Build Game Scene.
    /// </summary>
    public sealed class ScreenRenderer : MonoBehaviour
    {
        private const float CardWidth = 200f;
        private const float CardHeight = 280f;
        private const float TableCardScale = 0.5f;
        private const float DiscardCardScale = 0.8f;

        /// <summary>The width of the outline on a card an AI Player played, as it shows: that of a selected Table card.</summary>
        private const float PlayedOutlineWidth = 8f * TableCardScale;
        private const float ChipWidth = 176f;
        private const float ChipHeight = 56f;
        /// <summary>Height of the larger heading row above the Vault and the Hand.</summary>
        private const float AreaHeadingHeight = 32f;
        private const float Gap = Tokens.Space.M;
        private const float Raised = 28f;
        private const float MenuWidth = 300f;
        private const float ButtonHeight = 52f;

        /// <summary>The room a bar button leaves around its label, on each side.</summary>
        private const float ButtonPadding = Tokens.Space.L;
        private const float BarHeight = 68f;
        private const float BarBottom = 350f;

        /// <summary>How large the selected card is drawn beside its play menu, as a share of the zoomed card.</summary>
        private const float SelectedCardScale = 0.85f;

        /// <summary>How small an opponent's open hand is drawn in their panel's header, in the Spectator View.</summary>
        private const float OpenHandScale = 0.19f;

        /// <summary>The widest an opponent's panel grows when there are few opponents.</summary>
        private const float MaxPanelWidth = 900f;

        /// <summary>Where an opponent's Table starts in their panel, under the header.</summary>
        private const float OpponentTableTop = 66f;

        private const float MiniCaptionHeight = 18f;
        private const float MiniCardWidth = 78f;
        private const float MiniCardHeight = 46f;

        /// <summary>The name plate across the top of a small card: each card of a fan shows it, and a little of its body.</summary>
        private const float MiniPlateHeight = 20f;

        /// <summary>A small card's face lies this far inside its frame; its name's size range, and how far it lies in from the plate's edge (less on a split plate).</summary>
        private const float MiniFaceInset = 2f;
        private const float MiniNameSize = 13f;
        private const float MiniNameMinSize = 8f;
        private const float MiniNameInset = 7f;
        private const float MiniSplitNameInset = 2f;

        /// <summary>
        /// How far each small card of a fan lies below the one before, at most: enough to show its name plate. The
        /// small cards are short, so a Planet Group of four fans out in full under the panel's header.
        /// </summary>
        private const float MiniCardStep = 24f;

        /// <summary>Where a Table column starts under the area label.</summary>
        private const float ColumnTop = 32f;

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

        /// <summary>The size of the "SC" mark on a flying card back.</summary>
        private const float CardBackMarkSize = 30f;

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
        [SerializeField] private RectTransform opponentsArea;
        [SerializeField] private RectTransform tableArea;
        [SerializeField] private RectTransform vaultArea;
        [SerializeField] private Sprite vaultBubbleSprite;
        private VaultBubble _vaultBubble;
        [SerializeField] private RectTransform handArea;

        [Header("Middle")]
        [SerializeField] private TMP_Text turnText;
        [Tooltip("The pips of the plays this turn, a child of the turn title that follows its right edge.")]
        [SerializeField] private RectTransform playsArea;
        [SerializeField] private RectTransform drawPileArea;
        [SerializeField] private RectTransform discardPileArea;
        [SerializeField] private TMP_Text drawPileText;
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

        /// <summary>The player continued from the Shields Window, raising no shields.</summary>
        public event Action ActionAccepted;

        /// <summary>The player to answer an action played a Raise Shields.</summary>
        public event Action ShieldsRaised;

        /// <summary>The player who received a Planet chose where it goes: true on an Unassigned Rogue Planet, false as usual.</summary>
        public event Action<bool> ReceivedPlanetPlaced;

        /// <summary>The player the Handoff Screen names confirmed they are at the screen.</summary>
        public event Action HandoffConfirmed;

        /// <summary>An opponent's panel was clicked while they were not a player to choose: their Table is to be enlarged.</summary>
        public event Action<PlayerId> PlayerInspected;

        /// <summary>The piles in the middle were clicked: the discard pile's cards are to be shown.</summary>
        public event Action DiscardPileInspected;

        /// <summary>The enlarged Table or the discard pile was closed.</summary>
        public event Action InspectionClosed;

        /// <summary>"Play again" was clicked on the winner screen.</summary>
        public event Action PlayAgainChosen;

        /// <summary>"Main menu" was clicked on the winner screen.</summary>
        public event Action MainMenuChosen;

        /// <summary>Whether the cards in the viewer's hand sway; the game screen turns it off for Reduce Motion (see <see cref="Feedback.HandSways"/>).</summary>
        public bool HandSways { get; set; } = true;

        /// <summary>Whether Reduce Motion is on: a dragged card that is let go on no Drop Zone then snaps back instead of flying.</summary>
        public bool ReduceMotion { get; set; }

        /// <summary>The Drop Zones lit while a card is held; made on first use, once the scene's areas and fonts are set.</summary>
        private DropLights _dropLights;

        private DropLights Lights => _dropLights ??= new DropLights(DropAreaOf, roundedSprite, boldFont, Highlight);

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


        /// <summary>Every card drawn face up on the screen, by instance id.</summary>
        private readonly Dictionary<int, CardView> _cards = new Dictionary<int, CardView>();

        private readonly Dictionary<PlayerId, RectTransform> _opponentPanels = new Dictionary<PlayerId, RectTransform>();

        /// <summary>Each player's Vault total as the screen shows it, so it can count up or down while events play.</summary>
        private readonly Dictionary<PlayerId, VaultReadout> _vaultReadouts = new Dictionary<PlayerId, VaultReadout>();
        private readonly Dictionary<(PlayerId Owner, StarSystemId System), RectTransform> _groupAreas = new Dictionary<(PlayerId, StarSystemId), RectTransform>();

        /// <summary>The columns of the viewer's own Planet Groups, by Drop Zone, and the one of their Unassigned Rogue Planets, as the Table draws them.</summary>
        private readonly Dictionary<DropZone, RectTransform> _groupDropAreas = new Dictionary<DropZone, RectTransform>();
        private RectTransform _unassignedDropArea;
        private PlayerId _viewer;
        private ScreenModel _screen;
        private bool _previewingDiscard;
        private RectTransform _discardPreview;
        private readonly List<RectTransform> _playControls = new List<RectTransform>();
        private readonly List<RaycastResult> _pointerHits = new List<RaycastResult>();

        /// <summary>The width the scene gives the turn title, which it shares with the plays pips.</summary>
        private float _turnRowWidth;

        /// <summary>Where the scene ends the prompt's row, as the prompt's right offset, without a rejection beside it.</summary>
        private float _promptRight;

        /// <summary>The Shields Window's time bar, which shrinks as its time runs out; null while the window is not shown.</summary>
        private RectTransform _shieldsWindowBar;

        /// <summary>The design system's components, made of the fonts and rounded sprite set up in the scene.</summary>
        private UiStyle _style;

        /// <param name="autoPlaying">Whether auto-play is on, which the badge shows.</param>
        public void Render(ScreenModel screen, bool autoPlaying)
        {
            if (screen.ShowsHandoffScreen || screen.Viewer != _viewer
                || screen.DiscardPile != null || screen.InspectedPlayer != null) CloseDiscardPreview();
            StopHandSlide();
            _returnFlight.Stop();
            Lights.Clear();
            _screen = screen;
            _playControls.Clear();
            _shieldsWindowBar = null;
            // A card enlarged for the last player must not stay on screen for the next.
            if (screen.ShowsHandoffScreen) zoom.Close();
            Ui.Clear(handoffArea);
            if (screen.ShowsHandoffScreen) ShowHandoff(screen);
            else ShowGame(screen);
            var badges = 0;
            if (autoPlaying) ShowBadge("AUTO-PLAY ON · A TO STOP", badges++);
            if (screen.IsSpectatorView) ShowBadge("SPECTATOR VIEW · EVERY HAND OPEN", badges);
        }

        /// <summary>
        /// Shows the time <paramref name="screen"/> has left, shrinking the Shields Window's time bar and counting the
        /// Turn Timer beside the turn title, without drawing anything else again: the screen is otherwise the one drawn
        /// last.
        /// </summary>
        public void ShowTimeLeft(ScreenModel screen)
        {
            _screen = screen;
            if (screen.View != null) ShowTurn(screen, screen.View);
            if (_shieldsWindowBar == null || screen.ShieldsWindowTimeLeft == null) return;
            var left = Mathf.Clamp01(screen.ShieldsWindowTimeLeft.Value / HotSeatSession.ShieldsWindowSeconds);
            _shieldsWindowBar.anchorMax = new Vector2(left, 1f);
        }

        /// <summary>
        /// Where the status text (the prompt, left-aligned) ends on the screen, vertically centred on it, and its line
        /// height, as fractions of the screen with the origin at the top left.
        /// </summary>
        public ThinkingSpot PromptEnd()
        {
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

        /// <summary>
        /// Cancels a selected card on a click outside its menu, current play controls or target players. A play choosing
        /// its target cards is never cancelled this way, only by Cancel or Esc: a click on a target card picks it,
        /// wherever it is drawn, even small in an opponent's panel, and a click elsewhere cancels nothing.
        /// Hand cards keep their own click and drag, so changing cards or reordering does not lose the pointer.
        /// </summary>
        public void CancelSelectionOutside(Vector2 position)
        {
            _vaultBubble?.CloseOutside(position);
            if (_screen == null || _screen.InputLocked || _screen.SelectedCard == null || !_screen.CanCancel
                || ChoosingCards(_screen) || zoom.IsOpen || EventSystem.current == null) return;
            _pointerHits.Clear();
            EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = position }, _pointerHits);
            if (_pointerHits.Count > 0)
            {
                var hit = _pointerHits[0].gameObject.transform;
                if (_playControls.Any(control => hit.IsChildOf(control))) return;
                if (_handCards.Values.Any(card => hit.IsChildOf(card))) return;
                if (_screen.SelectablePlayers.Any(player => _opponentPanels.TryGetValue(player, out var panel)
                    && hit.IsChildOf(panel))) return;
            }
            Cancelled?.Invoke();
        }

        private void ShowGame(ScreenModel screen)
        {
            var view = screen.View;
            if (view == null) return;

            _viewer = screen.Viewer;
            _cards.Clear();
            _vaultReadouts.Clear();
            _groupAreas.Clear();
            _groupDropAreas.Clear();
            _unassignedDropArea = null;
            _paymentDropArea = null;
            ShowMiddle(screen, view);
            ShowPiles(view);
            moveLogView.Show(screen.MoveLog);
            ShowOpponents(screen, view);
            ShowTable(tableArea, TableTitle(screen, screen.Viewer), screen, view, screen.Viewer);
            ShowVault(screen, view);
            ShowHand(screen);
            ShowOverlay(screen);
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
            foreach (var area in new[] { opponentsArea, tableArea, vaultArea, handArea, overlayArea, drawPileArea, discardPileArea }) Ui.Clear(area);
            _cards.Clear();
            _handCards.Clear();
            _opponentPanels.Clear();
            _vaultReadouts.Clear();
            _groupAreas.Clear();
            _groupDropAreas.Clear();
            _unassignedDropArea = null;
            _paymentDropArea = null;
            moveLogView.Show(screen.MoveLog);

            // The cover hides the whole screen; the panel with the name and the button lies in the safe area.
            var cover = Ui.Panel("Handoff cover", handoffArea, Tokens.Colors.Background);
            cover.raycastTarget = true;
            Ui.StretchOverScreen(cover.rectTransform);
            var panel = Ui.Panel("Handoff", handoffArea, Color.clear);
            Ui.Stretch(panel.rectTransform);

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
        }

        private void ShowMiddle(ScreenModel screen, PlayerView view)
        {
            ShowTurn(screen, view);
            promptText.text = screen.Prompt;
            rejectionText.text = screen.Rejection ?? "";
            // The prompt shares its row with a rejection, right-aligned at its end, and stops short of it.
            var rejectionWidth = screen.Rejection == null ? 0f
                : Mathf.Min(rejectionText.GetPreferredValues(screen.Rejection).x, rejectionText.rectTransform.rect.width) + Gap;
            var prompt = promptText.rectTransform;
            prompt.offsetMax = new Vector2(_promptRight - rejectionWidth, prompt.offsetMax.y);
            endTurnButton.interactable = screen.CanEndTurn;
        }

        /// <summary>
        /// The turn title with the Turn Timer's time left beside it, as wide as its text but leaving room for the plays
        /// pips beside it, shrinking a long name to fit; then a pip per play this turn, filled for each the active player
        /// has left.
        /// </summary>
        private void ShowTurn(ScreenModel screen, PlayerView view)
        {
            turnText.text = $"{screen.NameOf(view.ActivePlayer)}'s turn{TurnTime(screen)}";
            var title = turnText.rectTransform;
            var room = _turnRowWidth - playsArea.anchoredPosition.x - playsArea.sizeDelta.x;
            title.sizeDelta = new Vector2(Mathf.Min(turnText.GetPreferredValues(turnText.text).x + 4f, room), title.sizeDelta.y);

            var progress = title.parent.Find("Complete Systems");
            if (progress != null)
            {
                var stars = progress.GetComponentsInChildren<Image>();
                for (var i = 0; i < stars.Length; i++)
                    stars[i].color = i < screen.ViewerCompleteSystems ? Tokens.Colors.Accent : Tokens.Colors.TextMuted;
            }
            Ui.Clear(playsArea);
            var pip = playsArea.sizeDelta.y;
            var gap = (playsArea.sizeDelta.x - CoreInfo.MaxPlaysPerTurn * pip) / (CoreInfo.MaxPlaysPerTurn - 1);
            Pips(playsArea, view.PlaysLeft, 0f, 0f, pip, gap);
        }

        /// <summary>
        /// The Turn Timer's time left as minutes and seconds, after a gap: muted, then bold in the Attack colour for the
        /// last <see cref="HotSeatSession.TurnTimerWarningSeconds"/>. Empty while it times nothing.
        /// </summary>
        private static string TurnTime(ScreenModel screen)
        {
            if (!(screen.TurnTimeLeft is int left)) return "";
            var time = $"{left / 60}:{left % 60:00}";
            return left <= HotSeatSession.TurnTimerWarningSeconds
                ? $"  <b><color=#{ColorUtility.ToHtmlStringRGB(CardPalette.Attack)}>{time}</color></b>"
                : $"  <color=#{ColorUtility.ToHtmlStringRGB(Tokens.Colors.TextMuted)}>{time}</color>";
        }

        /// <summary>A row of pips, one per play this turn: filled in the accent colour for each of the <paramref name="left"/>, hollow for each used.</summary>
        private void Pips(Transform parent, int left, float x, float y, float size, float gap)
        {
            for (var p = 0; p < CoreInfo.MaxPlaysPerTurn; p++)
            {
                var dot = Ui.Panel(p < left ? "Left" : "Used", parent, p < left ? Tokens.Colors.Accent : Tokens.Colors.SurfaceRaised, roundedSprite);
                dot.pixelsPerUnitMultiplier = Tokens.Radius.Control;
                if (p >= left) Highlight(dot.gameObject, 1f, Tokens.Colors.TextMuted);
                Ui.Place(dot.rectTransform, x + p * (size + gap), y, size, size);
            }
        }

        /// <summary>
        /// One panel per opponent, laid out left to right in the turn order the screen lists them, along the right edge:
        /// a header with their name, the NEXT tag and the plays they have left while it is their turn, and their hand size,
        /// Vault total and Complete Systems; below it their Planet Groups and Unassigned Rogue Planets as small fanned
        /// cards. Clicking a panel chooses them as the target of the play being made when they are one to choose, and
        /// enlarges their Table otherwise. The panels holding cards to choose are highlighted.
        /// </summary>
        private void ShowOpponents(ScreenModel screen, PlayerView view)
        {
            Ui.Clear(opponentsArea);
            _opponentPanels.Clear();
            var opponents = screen.Opponents;
            if (opponents.Count == 0) return;
            var areaWidth = opponentsArea.rect.width;
            var width = Mathf.Min(MaxPanelWidth, (areaWidth - Gap * (opponents.Count - 1)) / opponents.Count);
            var height = opponentsArea.rect.height;
            var left = areaWidth - opponents.Count * width - (opponents.Count - 1) * Gap;

            for (var i = 0; i < opponents.Count; i++)
            {
                var table = opponents[i];
                var player = table.Player;
                var panel = _style.Panel(screen.NameOf(player), opponentsArea);
                Ui.Place(panel.rectTransform, left + i * (width + Gap), 0f, width, height);
                _opponentPanels[player] = panel.rectTransform;
                var holdsTargets = TableCards(table.Groups.Select(g => g.Group)).Any(c => IsTarget(screen, c.InstanceId));
                if (screen.SelectablePlayers.Contains(player))
                {
                    Highlight(panel.gameObject, 4f, Tokens.Colors.Accent);
                    Clickable(panel, () => PlayerChosen?.Invoke(player));
                }
                else
                {
                    if (screen.SelectablePlayers.Count > 0 || (ChoosingCards(screen) && !holdsTargets)) Dim(panel.gameObject);
                    else if (holdsTargets) Highlight(panel.gameObject, 4f, Tokens.Colors.Accent);
                    else if (player == view.ActivePlayer) Highlight(panel.gameObject, 3f, Tokens.Colors.Accent);
                    Clickable(panel, () => PlayerInspected?.Invoke(player));
                }

                // In the Spectator View the open hand takes the right of the header.
                var textWidth = screen.IsSpectatorView ? width * OpenHandLeft - 24f : width - 32f;
                ShowOpponentHeader(screen, table, panel.transform, textWidth);
                if (screen.IsSpectatorView) ShowOpenHand(panel.rectTransform, screen.Hands[player], width);
                ShowOpponentTable(screen, table, panel.rectTransform, width, height);
            }
        }

        /// <summary>
        /// An opponent panel's header: their name and Difficulty, the NEXT tag when they play next, a pip per play this
        /// turn (filled for each used) while it is their turn, and under them their hand size, Vault total and Complete Systems.
        /// </summary>
        private void ShowOpponentHeader(ScreenModel screen, OpponentTable table, Transform panel, float textWidth)
        {
            const float nextWidth = 56f;
            const float pip = 12f;
            var player = table.Player;
            var name = _style.Heading("Name", panel, screen.NameOf(player), Tokens.Type.Label, colour: Tokens.Colors.Text);
            name.fontStyle = FontStyles.UpperCase;
            var difficulty = screen.DifficultyOf(player);
            if (difficulty != null) name.text += $"  <size=70%><color=#{ColorUtility.ToHtmlStringRGB(Tokens.Colors.TextMuted)}>{difficulty}</color></size>";

            // The tags follow the name, which leaves them room when it is long.
            var tagsWidth = (table.IsNext ? nextWidth + 10f : 0f) + (table.PlaysLeft != null ? 10f + CoreInfo.MaxPlaysPerTurn * (pip + 4f) : 0f);
            var nameWidth = Mathf.Min(name.GetPreferredValues(name.text).x + 4f, textWidth - tagsWidth);
            Ui.Place(name.rectTransform, 16f, 8f, nameWidth, 30f);
            var x = 16f + nameWidth + 10f;
            if (table.IsNext)
            {
                var next = Ui.Panel("Next", panel, Tokens.Colors.Accent, roundedSprite);
                Ui.Place(next.rectTransform, x, 12f, nextWidth, 22f);
                next.pixelsPerUnitMultiplier = Tokens.Radius.Control;
                var label = Ui.Text("Label", next.transform, boldFont, Tokens.Type.Caption,Tokens.Colors.Background, TextAlignmentOptions.Center, "NEXT");
                label.characterSpacing = 4f;
                Ui.Stretch(label.rectTransform);
                x += nextWidth + 10f;
            }
            if (table.PlaysLeft is int left) Pips(panel, left, x, 17f, pip, 4f);

            string Stats(int vault) =>
                $"Hand {table.HandSize}  Vault {Crystals.Format(vault)}  Systems {table.CompleteSystems}/{CoreInfo.CompleteSystemsToWin}";
            var stats = _style.Body("Stats", panel, Stats(table.VaultTotal), Tokens.Type.Caption, colour: Tokens.Colors.TextMuted);
            _vaultReadouts[player] = new VaultReadout(stats, Stats, table.VaultTotal);
            Ui.Place(stats.rectTransform, 16f, 38f, textWidth, 24f);
        }

        /// <summary>
        /// An opponent's Planet Groups side by side under the panel's header, then their Unassigned Rogue Planets: each
        /// a column of small cards fanned downwards with its Planets against the Star System's size and its Tax below,
        /// and its number above when its Star System has more than one Planet Group. Every Planet Group is framed, a
        /// Complete System in the accent colour and the others muted, so two groups of one Star System read apart.
        /// Columns keep enough width to read the labels; crowded Tables scroll horizontally within the panel.
        /// </summary>
        private void ShowOpponentTable(ScreenModel screen, OpponentTable table, RectTransform panel, float width, float height)
        {
            var columns = table.Groups.Count + (table.UnassignedRoguePlanets.Count > 0 ? 1 : 0);
            if (columns == 0) return;
            var columnWidth = MiniCardWidth;
            var contentWidth = 2f * MiniPadding + columns * columnWidth + (columns - 1) * MiniGap;
            var viewportImage = Ui.Panel("Table viewport", panel, Color.clear);
            viewportImage.raycastTarget = true;
            var viewport = viewportImage.rectTransform;
            viewport.gameObject.AddComponent<RectMask2D>();
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            Ui.Place(viewport, 0f, OpponentTableTop, width, height - OpponentTableTop);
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

            for (var g = 0; g < table.Groups.Count; g++)
            {
                var group = table.Groups[g].Group;
                var number = table.Groups[g].Number;
                var x = MiniPadding + g * (columnWidth + MiniGap);
                if (number != null) MiniCaption(panel, $"#{number}", Tokens.Colors.TextMuted, x, 0f, columnWidth);
                var cards = TableCards(new[] { group }).ToList();
                var frame = Ui.Panel(group.IsComplete ? "Complete" : "Group", panel, group.IsComplete ? Tokens.Colors.Accent : Tokens.Colors.TextMuted,
                    roundedSprite);
                var fan = cardHeight + (cards.Count - 1) * FanStep(cards.Count, cardHeight, bottom - top);
                Ui.Place(frame.rectTransform, x - 3f, top - 3f, columnWidth + 6f, fan + 6f);
                RememberGroupArea(table.Player, group, frame.rectTransform);
                ShowFan(screen, panel, cards, card => CardPlacement.In(group, card), x, top, columnWidth, cardHeight, bottom);
                MiniCaption(panel, table.Groups[g].Label,
                    group.IsComplete ? Tokens.Colors.Accent : Tokens.Colors.TextMuted, x, top + fan + 4f, columnWidth);
            }

            var unassigned = table.UnassignedRoguePlanets;
            if (unassigned.Count == 0) return;
            var left = MiniPadding + table.Groups.Count * (columnWidth + MiniGap);
            MiniCaption(panel, "Unassigned", Tokens.Colors.TextMuted, left, 0f, columnWidth);
            ShowFan(screen, panel, unassigned, _ => CardPlacement.Unassigned, left, top, columnWidth, cardHeight, bottom);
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
        /// A small card for an opponent's panel in the colours of its <see cref="CardFace"/>: frame, face and its name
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
                    names.Length > 1 ? TextAlignmentOptions.Center : TextAlignmentOptions.Left, names[n]);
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

        /// <summary>A line of small text beside a column of an opponent's Table, sized to fit its width.</summary>
        private void MiniCaption(Transform panel, string text, Color colour, float x, float top, float width)
        {
            var caption = Ui.Text("Caption", panel, boldFont, 15f, colour, TextAlignmentOptions.Left, text);
            caption.enableAutoSizing = true;
            caption.fontSizeMin = 10f;
            caption.fontSizeMax = 15f;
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

            var size = own ? Tokens.Type.Caption + 2f : Tokens.Type.Caption;
            var name = Ui.Text("System", chip.transform, boldFont, size, colour, TextAlignmentOptions.Left,
                number != null ? $"{system.Name} #{number}" : system.Name);
            name.fontStyle = FontStyles.UpperCase;
            Ui.Place(name.rectTransform, 14f, 2f, width - 18f, RowHeight);

            var addOns = (group.SpaceStation != null ? " +S" : "") + (group.OrbitalColony != null ? " +C" : "");
            var detail = Ui.Text("Detail", chip.transform, bodyFont, size, group.IsComplete ? Tokens.Colors.Accent : Tokens.Colors.Text,
                TextAlignmentOptions.Left, $"{group.Cards.Count}/{system.Size} · {Crystals.Format(tax)}{addOns}");
            Ui.Place(detail.rectTransform, 14f, DetailTop, width - 18f, RowHeight);
            return chip.rectTransform;
        }

        /// <summary>
        /// A player's Unassigned Rogue Planets at a glance, in the look of a Planet Group chip with a muted stripe, as they
        /// belong to no Star System: how many lie there, and that they demand no Tax.
        /// </summary>
        private RectTransform UnassignedChip(Transform parent, int count, float width = ChipWidth)
        {
            var chip = _style.Panel("Unassigned", parent, raised: true);

            var stripe = Ui.Panel("Stripe", chip.transform, Tokens.Colors.TextMuted);
            Ui.Place(stripe.rectTransform, 0f, 0f, 8f, ChipHeight);

            var name = Ui.Text("Title", chip.transform, boldFont, Tokens.Type.Caption, Tokens.Colors.Text, TextAlignmentOptions.Left, "Unassigned");
            name.fontStyle = FontStyles.UpperCase;
            Ui.Place(name.rectTransform, 14f, 4f, width - 18f, 22f);

            var detail = Ui.Text("Detail", chip.transform, bodyFont, Tokens.Type.Caption, Tokens.Colors.TextMuted, TextAlignmentOptions.Left,
                count == 1 ? "1 Rogue Planet" : $"{count} Rogue Planets");
            Ui.Place(detail.rectTransform, 14f, 28f, width - 18f, 22f);
            return chip.rectTransform;
        }

        /// <summary>
        /// A player's Planet Groups side by side, then their Unassigned Rogue Planets: a chip above the cards, stacked.
        /// The cards that can be clicked are: on the viewer's Table, Wildcard Planets that can move and the cards to pay
        /// with; on any Table, the cards to choose as the target of a play, which are outlined while the others are
        /// dimmed. On the viewer's Table the chips of the Star Systems to choose from, and of unassigned when it can be
        /// chosen, are clickable too.
        /// </summary>
        private void ShowTable(RectTransform area, string title, ScreenModel screen, PlayerView view, PlayerId owner)
        {
            Ui.Clear(area);
            var own = owner == screen.Viewer;

            AreaLabel(area, title.ToUpperInvariant());

            var choosing = own && (screen.SelectableSystems.Count > 0 || screen.CanSelectUnassigned);
            var groups = view.Tables[owner];
            var unassignedShown = view.UnassignedRoguePlanets[owner].Count > 0 || (own && screen.CanSelectUnassigned);
            var columnWidth = ColumnWidthFor(area.rect.width, groups.Count + (unassignedShown ? 1 : 0));
            for (var g = 0; g < groups.Count; g++)
            {
                var group = groups[g];
                var chip = GroupChip(area, group, view.Tax(owner, group.System), TableGroup.NumberOf(groups, g), own, columnWidth);
                var system = group.System;
                var bounds = ShowColumn(area, screen, own, g, columnWidth, chip, TableCards(new[] { group }).ToList(), card => CardPlacement.In(group, card),
                    own && screen.SelectableSystems.Contains(system) ? () => SystemChosen?.Invoke(system) : (Action)null, choosing);
                if (own)
                {
                    RememberGroupArea(owner, group, bounds);
                    _groupDropAreas[DropZone.OfPlanetGroup(system, TableGroup.IndexInSystem(groups, g))] = bounds;
                }
            }

            var unassigned = view.UnassignedRoguePlanets[owner];
            if (unassigned.Count > 0 || (own && screen.CanSelectUnassigned))
            {
                var bounds = ShowColumn(area, screen, own, groups.Count, columnWidth, UnassignedChip(area, unassigned.Count, columnWidth), unassigned, _ => CardPlacement.Unassigned,
                    own && screen.CanSelectUnassigned ? () => UnassignedChosen?.Invoke() : (Action)null, choosing);
                if (own) _unassignedDropArea = bounds;
            }
        }

        /// <summary>
        /// How wide each of <paramref name="columns"/> Table columns is in an area <paramref name="areaWidth"/> wide: a full
        /// chip, narrowing to a card's width when there are too many to fit side by side, as on a phone held upright.
        /// </summary>
        private static float ColumnWidthFor(float areaWidth, int columns) =>
            columns <= 1 ? ChipWidth : Mathf.Clamp((areaWidth + Gap) / columns - Gap, CardWidth * TableCardScale, ChipWidth);

        /// <summary>
        /// Column <paramref name="index"/> of a Table: <paramref name="chip"/> above <paramref name="cards"/>, stacked, each
        /// drawn as it lies (<paramref name="placementOf"/>). A chip with <paramref name="chosen"/> is outlined and
        /// clickable; while <paramref name="choosing"/>, the others are dimmed.
        /// </summary>
        private RectTransform ShowColumn(RectTransform area, ScreenModel screen, bool own, int index, float columnWidth, RectTransform chip,
            IReadOnlyList<Card> cards, Func<Card, CardPlacement> placementOf, Action chosen, bool choosing)
        {
            var cardWidth = CardWidth * TableCardScale;
            var cardHeight = CardHeight * TableCardScale;
            var x = index * (columnWidth + Gap);
            Ui.Place(chip, x, ColumnTop, columnWidth, ChipHeight);
            if (chosen != null)
            {
                _playControls.Add(chip);
                Highlight(chip.gameObject, 3f, Tokens.Colors.Accent);
                Clickable(chip.GetComponent<Image>(), chosen);
            }
            else if (choosing)
            {
                Dim(chip.gameObject);
            }

            var room = area.rect.height - ColumnTop - ChipHeight - 8f - cardHeight;
            var step = OverlapStep(TableCardStep, room, cards.Count, TableCardScale);
            for (var c = 0; c < cards.Count; c++)
            {
                var id = cards[c].InstanceId;
                var card = AddCard(area, cards[c], x + (columnWidth - cardWidth) / 2f, ColumnTop + ChipHeight + 8f + c * step,
                    TableCardScale, ClickFor(screen, cards[c]), placementOf(cards[c]));
                // The cards fan downwards and overlap: the name must be at the top of each, where it shows.
                card.PlateOnTop = true;
                if (screen.TargetedCards.Contains(id))
                {
                    Highlight(card.gameObject, 8f, CardPalette.Action);
                    Tag(card.transform, own ? "GIVE" : "TAKE");
                }
                else if (screen.SelectedCard == id || screen.HighlightedCards.Contains(id)) Highlight(card.gameObject, 8f, Tokens.Colors.Accent);
                else if (ChoosingCards(screen)) Dim(card.gameObject);
                else if (own) MarkForPayment(screen, card, cards[c]);
                if (own && screen.Panel != DecisionPanel.Payment && screen.DropZones.ContainsKey(id))
                    EnableAssetDrag(screen, card, cards[c]);
            }

            // An empty rectangle around the chip and its cards, for the effects that mark this column.
            var bounds = Ui.Rect("Column area", area);
            var columnHeight = Mathf.Min(area.rect.height - ColumnTop, ChipHeight + 8f + cardHeight + Mathf.Max(0, cards.Count - 1) * step);
            return Ui.Place(bounds, x, ColumnTop, columnWidth, columnHeight);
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

        /// <summary>
        /// The inspected opponent's Table, enlarged over the opponents' panels and the middle, with a button for each
        /// other opponent's Table and one to close it. The viewer's own Table stays in view below.
        /// </summary>
        private void ShowInspectedTable(ScreenModel screen)
        {
            if (!(screen.InspectedPlayer is PlayerId owner)) return;

            var top = TopLeft(opponentsArea).y;
            var bottom = TopLeft(tableArea).y - Gap;
            var panel = _style.Panel("Inspected table", overlayArea, catchesClicks: true);
            Glow(panel.gameObject);
            Ui.Place(panel.rectTransform, TopLeft(opponentsArea).x, top, opponentsArea.rect.width, bottom - top);

            var width = opponentsArea.rect.width;
            var close = Plain("CLOSE", () => InspectionClosed?.Invoke(), DismissButtonWidth);
            close.transform.SetParent(panel.transform, false);
            Ui.Place((RectTransform)close.transform, width - DismissButtonWidth - 12f, 12f, DismissButtonWidth, ButtonHeight);

            var others = _opponentPanels.Keys.Where(p => p != owner).ToList();
            for (var i = 0; i < others.Count; i++)
            {
                var other = others[i];
                var button = Plain(screen.NameOf(other).ToUpperInvariant(), () => PlayerInspected?.Invoke(other), StandardButtonWidth);
                button.transform.SetParent(panel.transform, false);
                Ui.Place((RectTransform)button.transform, width - DismissButtonWidth - 12f - (i + 1) * (StandardButtonWidth + Gap), 12f, StandardButtonWidth, ButtonHeight);
            }

            var table = Ui.Rect("Table", panel.transform);
            Ui.Place(table, 20f, 16f, width - 40f, bottom - top - 24f);
            ShowTable(table, TableTitle(screen, owner), screen, screen.View, owner);
        }

        /// <summary>Remembers the scene's space for the turn title and prompt, and listens to the Move Log.</summary>
        private void Awake()
        {
            _style = new UiStyle(headingFont, bodyFont, boldFont, roundedSprite);
            RememberTurnRow();
        }

        /// <summary>Takes in the space the current layout gives the turn title and the prompt; the layout changing calls this.</summary>
        public void RememberTurnRow()
        {
            _turnRowWidth = turnText.rectTransform.sizeDelta.x;
            _promptRight = promptText.rectTransform.offsetMax.x;
        }

        /// <summary>
        /// The draw pile's back and count, and the last three discards fanned out as card faces, newest in front;
        /// an empty pile shows an empty slot. Clicking the discard opens the whole pile.
        /// </summary>
        private void ShowPiles(PlayerView view)
        {
            Ui.Clear(drawPileArea);
            Ui.Clear(discardPileArea);
            drawPileText.text = $"DRAW  {view.DrawPileSize}";
            var portal = HorizonArt.Image("Portal", drawPileArea, "portal");
            Ui.Stretch(portal.rectTransform);
            portal.gameObject.AddComponent<PortalMotion>();
            var moon = HorizonArt.Image("Moon", discardPileArea, "moon");
            Ui.Stretch(moon.rectTransform);
            Clickable(moon, () => DiscardPileInspected?.Invoke());
            var count = _style.Body("Discard count", moon.transform,
                view.DiscardPileSize == 0 ? "EMPTY" : view.DiscardPileSize.ToString(),
                Tokens.Type.Label, TextAlignmentOptions.Center);
            Ui.Stretch(count.rectTransform);
        }
        /// <summary>A pile's slot filling <paramref name="area"/>, seen when the pile is empty.</summary>
        private Image EmptySlot(RectTransform area)
        {
            var slot = _style.Panel("Empty slot", area, raised: true);
            Ui.Stretch(slot.rectTransform);
            return slot;
        }

        /// <summary>Reads the already visible public discard cards without rebuilding the hand or changing game input.</summary>
        public void PreviewDiscardPile()
        {
            if (_screen?.View == null || _screen.ShowsHandoffScreen) return;
            CloseDiscardPreview();
            _previewingDiscard = true;
            ShowDiscardPile(_screen);
        }

        /// <summary>Closes the read-only preview, including while playback or an AI decision locks game intents.</summary>
        public bool CloseDiscardPreview()
        {
            if (!_previewingDiscard) return false;
            _previewingDiscard = false;
            if (_discardPreview != null)
            {
                _discardPreview.gameObject.SetActive(false);
                Destroy(_discardPreview.gameObject);
                _discardPreview = null;
            }
            return true;
        }

        /// <summary>Draws the public discard cards in order, with the top card last and a button to close the inspection.</summary>
        private void ShowDiscardPile(ScreenModel screen)
        {
            var cards = screen.DiscardPile ?? (_previewingDiscard ? screen.View?.DiscardPile : null);
            if (cards == null) return;

            const float scale = 0.6f;
            const float minStep = 44f;
            const float rowStep = 64f;
            var top = TopLeft(opponentsArea).y;
            var bottom = TopLeft(tableArea).y - Gap;
            var width = opponentsArea.rect.width;
            var panel = _style.Panel("Discard pile", overlayArea, catchesClicks: true);
            if (_previewingDiscard) _discardPreview = panel.rectTransform;
            Glow(panel.gameObject);
            Ui.Place(panel.rectTransform, TopLeft(opponentsArea).x, top, width, bottom - top);

            var label = _style.SectionLabel("Label", panel.transform,
                cards.Count == 0 ? "DISCARD PILE  EMPTY" : $"DISCARD PILE  {cards.Count}  ·  TOP CARD LAST");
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
                var card = AddCard(root, cards[c], 20f + c % perRow * step, 76f + c / perRow * rowStep, scale, null);
                // The rows overlap, and the next row hides the plate under the art: the name goes to the top, where it shows.
                card.PlateOnTop = true;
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
            var content = _vaultBubble.Build(_style, vaultBubbleSprite, screen.Viewer.Index,
                screen.Panel == DecisionPanel.Payment, ReduceMotion);
            var gold = ColorUtility.ToHtmlStringRGB(CardPalette.Crystal);
            string Heading(int total) => $"VAULT\n<color=#{gold}>{Crystals.Format(total)}</color>";
            var vaultTotal = view.VaultValue(screen.Viewer);
            var label = _style.Body("Vault total", vaultArea, Heading(vaultTotal), Tokens.Type.Label,
                TextAlignmentOptions.Center);
            Ui.Stretch(label.rectTransform, 4f, 0f, 4f, 0f);
            _vaultReadouts[screen.Viewer] = new VaultReadout(label, Heading, vaultTotal);
            var cards = screen.Vault;
            var cardWidth = CardWidth * TableCardScale;
            content.sizeDelta = new Vector2(content.sizeDelta.x,
                Mathf.Max(content.rect.height, CardHeight * TableCardScale + Mathf.Max(0, cards.Count - 1) * VaultCardStep));
            for (var c = 0; c < cards.Count; c++)
            {
                var card = AddCard(content, cards[c], (content.rect.width - cardWidth) / 2f, c * VaultCardStep, TableCardScale,
                    ClickFor(screen, cards[c]));
                card.PlateOnTop = true;
                if (ChoosingCards(screen)) Dim(card.gameObject);
                else MarkForPayment(screen, card, cards[c]);
            }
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
            if (screen.ChosenCards.Contains(card.InstanceId)) Tag(view.transform, "PAY", inTopStrip: true);
            else if (!screen.SelectableCards.Contains(card.InstanceId)) Dim(view.gameObject);
            if (screen.SelectableCards.Contains(card.InstanceId)) EnableAssetDrag(screen, view, card);
        }

        /// <summary>A Vault or Table card follows the pointer, then returns to its place and reports its drop.</summary>
        private void EnableAssetDrag(ScreenModel screen, CardView view, Card card)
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
            }, dragged => Lights.ShowLabel(Lights.OfferAt(offers, dragged.ScreenPoint)), () => Lights.LightUp(offers));
        }

        /// <summary>
        /// The viewer's hand in their order, centred and overlapping when it is wide. Cards that cannot be clicked now are
        /// dimmed, except while events play; the selected card is raised and outlined, the cards chosen to discard or the
        /// Double Taxes added to a Tax Levy are raised and tagged. Unless events play, a card dragged along the hand moves
        /// to the place nearest where it is let go, even while an AI Player decides; not in the Spectator View.
        /// </summary>
        private void ShowHand(ScreenModel screen)
        {
            // A card held while the screen is drawn again stays, so the drag carries on; it is given new callbacks below.
            var held = _held != null && screen.EventsToPlay.Count == 0 && !screen.IsSpectatorView
                && screen.Hand.Any(c => c.InstanceId == _heldId) ? _held : null;
            Ui.Clear(handArea, held != null ? held.transform : null);

            AreaLabel(handArea, $"HAND  {screen.Hand.Count}", AreaHeadingHeight);
            if (!screen.IsSpectatorView) ShowAutoSortToggle(screen);

            var hand = screen.Hand;
            var width = handArea.rect.width;
            var step = hand.Count > 1 ? Mathf.Min(CardWidth + Gap, (width - CardWidth) / (hand.Count - 1)) : 0f;
            var start = (width - (step * (hand.Count - 1) + CardWidth)) / 2f;
            var cards = new RectTransform[hand.Count];
            var positions = new Vector2[hand.Count];
            _handCards.Clear();
            for (var i = 0; i < hand.Count; i++)
            {
                var id = hand[i].InstanceId;
                var selected = screen.SelectedCard == id;
                var chosen = screen.ChosenCards.Contains(id);
                var y = selected || chosen ? 36f - Raised : 36f;
                var keeps = held != null && id == _heldId;
                CardView card;
                if (keeps)
                {
                    card = held.GetComponent<CardView>();
                    _cards[id] = card;
                }
                else card = AddCard(handArea, hand[i], start + i * step, y, 1f, ClickFor(screen, hand[i]));
                _handCards[id] = (RectTransform)card.transform;
                cards[i] = (RectTransform)card.transform;
                if (keeps)
                {
                    // Its place in the hand, while it stays under the pointer.
                    var where = cards[i].anchoredPosition;
                    Ui.Place(cards[i], start + i * step, y, CardWidth, CardHeight);
                    positions[i] = cards[i].anchoredPosition;
                    cards[i].anchoredPosition = where;
                }
                else
                {
                    positions[i] = cards[i].anchoredPosition;
                    if (!screen.IsSpectatorView) card.gameObject.AddComponent<CardJuice>().Init(() => HandSways, i * 0.37f);
                }
                if (screen.EventsToPlay.Count == 0 && !screen.IsSpectatorView)
                {
                    var from = i;
                    var previewIndex = i;
                    var drag = keeps ? held : card.gameObject.AddComponent<CardDrag>();
                    screen.DropZones.TryGetValue(id, out var offers);
                    int LandingIndex(Vector2 position) =>
                        step > 0f ? Mathf.Clamp(Mathf.RoundToInt((position.x - start) / step), 0, hand.Count - 1) : 0;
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
                            if (step > 0f) HandCardMoved?.Invoke(id, index);
                        }
                        else if (offer != null)
                        {
                            SettleHand(drag, cards, positions, from, flying: false);
                            CardDropped?.Invoke(id, offer.Zone);
                        }
                        else SettleHand(drag, cards, positions, from, flying: !ReduceMotion);
                    }, dragged =>
                    {
                        // Out of the hand the card is about to be played, not moved: the other cards stay in their places.
                        var overHand = IsOverHand(dragged.ScreenPoint);
                        var index = overHand && step > 0f ? LandingIndex(dragged.Position) : from;
                        if (index != previewIndex)
                        {
                            previewIndex = index;
                            PreviewHandMove(cards, positions, from, index);
                        }
                        Lights.ShowLabel(overHand ? null : Lights.OfferAt(offers, dragged.ScreenPoint));
                    }, () =>
                    {
                        _held = drag;
                        _heldId = id;
                        Lights.LightUp(offers);
                    });
                    if (keeps) drag.Resume();
                }
                if (keeps) continue;
                if (selected) Highlight(card.gameObject, 4f, Tokens.Colors.Accent);
                else if (chosen) Tag(card.transform, screen.Panel == DecisionPanel.Discard ? "DISCARD" : "DOUBLE");
                else if (!screen.InputLocked && ClickFor(screen, hand[i]) == null) Dim(card.gameObject);
            }
        }

        /// <summary>
        /// The Auto-sort toggle at the right end of the hand's label row, lit while it is on; it waits while events play.
        /// </summary>
        private void ShowAutoSortToggle(ScreenModel screen)
        {
            const float width = 190f;
            var on = screen.AutoSort;
            var toggle = _style.SecondaryButton(handArea, on ? "AUTO-SORT  ON" : "AUTO-SORT  OFF", () => AutoSortToggled?.Invoke(!on),
                screen.EventsToPlay.Count == 0, Tokens.Type.Caption, boldFont);
            toggle.name = "AutoSort";
            toggle.Chosen = on;
            Ui.Place((RectTransform)toggle.transform, handArea.rect.width - width - 4f, 1f, width, 30f);
        }

        /// <summary>Whether <paramref name="screenPoint"/> is over the viewer's hand, where a dropped card only changes the Hand order.</summary>
        private bool IsOverHand(Vector2 screenPoint) => Lights.Contains(handArea, screenPoint);

        /// <summary>
        /// Where <paramref name="zone"/> is drawn on the screen, or null when it has no area of its own yet: the Vault is
        /// the viewer's Vault area, the Table the viewer's Table area, a Planet Group or the Unassigned Rogue Planets their
        /// column on it and the discard pile the pile in the middle. To make a new kind of Drop Zone work, give it an
        /// area here.
        /// </summary>
        public RectTransform DropAreaOf(DropZone zone)
        {
            switch (zone.Kind)
            {
                case DropZoneKind.Vault: return vaultArea;
                case DropZoneKind.Table: return tableArea;
                case DropZoneKind.DiscardPile: return discardPileArea;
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
            StopHandSlide();
            _returnFlight.Stop();
        }

        /// <summary>Slides the other cards to the slots they would occupy after the existing hand move.</summary>
        private void PreviewHandMove(RectTransform[] cards, Vector2[] positions, int from, int to)
        {
            StopHandSlide();
            _handSlide = Sequence.Create();
            for (var i = 0; i < cards.Length; i++)
            {
                if (i == from || cards[i] == null) continue;
                var slot = i;
                if (from < to && i > from && i <= to) slot--;
                else if (to < from && i >= to && i < from) slot++;
                var target = new Vector2(positions[slot].x, positions[i].y);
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

        /// <summary>What clicking <paramref name="card"/> does: report it when it is selectable, otherwise nothing.</summary>
        private Action ClickFor(ScreenModel screen, Card card)
        {
            var id = card.InstanceId;
            var canReplace = !screen.InputLocked && screen.SelectedCard != null && screen.SelectedCard != id
                && screen.Hand.Any(c => c.InstanceId == id);
            return screen.SelectableCards.Contains(id) || canReplace ? () => CardClicked?.Invoke(id) : (Action)null;
        }

        /// <summary>
        /// A card lying at <paramref name="placement"/> that reports left clicks and taps to <paramref name="clicked"/>,
        /// if any, and otherwise ignores left clicks.
        /// </summary>
        private CardView AddCard(RectTransform parent, Card card, float x, float y, float scale, Action clicked,
            CardPlacement placement = default)
        {
            var view = Instantiate(cardPrefab, parent, false);
            view.name = card.ToString();
            var rect = (RectTransform)view.transform;
            Ui.Place(rect, x, y, CardWidth, CardHeight);
            rect.localScale = new Vector3(scale, scale, 1f);
            view.Show(card.Definition, library != null ? library.Find(card.Definition.Id) : null, placement);
            view.gameObject.AddComponent<CardPointer>().Init(zoom, clicked);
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

        /// <summary>Where cards leave from or arrive at for <paramref name="player"/>'s hand: the viewer's hand, or the opponent's panel.</summary>
        public RectTransform HandOf(PlayerId player) => player == _viewer ? handArea : OpponentPanel(player);

        /// <summary>Where cards arrive at for <paramref name="player"/>'s Vault: the viewer's Vault, or the opponent's panel.</summary>
        public RectTransform VaultOf(PlayerId player) => player == _viewer ? vaultArea : OpponentPanel(player);

        /// <summary>Where cards leave from or arrive at for <paramref name="player"/>'s Table: the viewer's Table, or the opponent's panel.</summary>
        public RectTransform TableOf(PlayerId player) => player == _viewer ? tableArea : OpponentPanel(player);

        /// <summary>
        /// Where <paramref name="player"/>'s Planet Group of <paramref name="system"/> is drawn (the group's frame in an
        /// opponent's panel, the group's column on the viewer's Table), or their whole Table when it is not on screen.
        /// </summary>
        public RectTransform GroupAreaOf(PlayerId player, StarSystemId system) =>
            _groupAreas.TryGetValue((player, system), out var area) && area != null ? area : TableOf(player);

        /// <summary>Where cards leave the draw pile.</summary>
        public RectTransform DrawPile => drawPileArea;

        /// <summary>Where played actions and discarded cards land.</summary>
        public RectTransform DiscardPile => discardPileArea;

        public RectTransform TurnText => turnText.rectTransform;

        /// <summary>The player at the screen.</summary>
        public PlayerId Viewer => _viewer;

        /// <summary>The font of headings, for the text effects draw.</summary>
        public TMP_FontAsset HeadingFont => headingFont;

        /// <summary>The layer prompts, menus and the Shields Window are drawn on; effects are placed under it.</summary>
        public RectTransform OverlayArea => overlayArea;

        /// <summary>The areas of the game screen that shake together: everything but the backdrop, the overlay and the layers over it.</summary>
        public IEnumerable<RectTransform> ShakeTargets
        {
            get
            {
                yield return opponentsArea;
                yield return tableArea;
                yield return vaultArea;
                yield return handArea;
                yield return (RectTransform)turnText.transform.parent;
                yield return (RectTransform)drawPileArea.parent;
            }
        }

        /// <summary>The Vault total the screen was drawn with for <paramref name="player"/> (0 when it shows none).</summary>
        public int DrawnVaultTotal(PlayerId player) => _vaultReadouts.TryGetValue(player, out var r) ? r.Drawn : 0;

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

        private RectTransform OpponentPanel(PlayerId player) =>
            _opponentPanels.TryGetValue(player, out var panel) ? panel : opponentsArea;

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
            var back = Ui.Panel("Card back", parent, Color.white);
            back.sprite = Surfaces.CardBack;
            back.preserveAspect = true;
            Highlight(back.gameObject, Tokens.Glow.Distance, CardPalette.WithAlpha(Tokens.Colors.Accent, Tokens.Glow.Hover));
            var mark = Ui.Text("Mark", back.transform, headingFont, CardBackMarkSize, Tokens.Colors.Accent, TextAlignmentOptions.Center, "SC");
            Ui.Stretch(mark.rectTransform);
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
            Ui.Clear(overlayArea);
            ShowInspectedTable(screen);
            ShowDiscardPile(screen);
            if (screen.PlayOptions.Count > 0 && screen.SelectedCard != null && _handCards.TryGetValue(screen.SelectedCard.Value, out var card))
                ShowPlayMenu(screen, screen.Hand.First(c => c.InstanceId == screen.SelectedCard), card);

            if (screen.Confirmation != null)
            {
                ShowBar($"{screen.Confirmation}?", Primary("CONFIRM", () => Confirmed?.Invoke(), screen.CanConfirm), CancelButton());
            }
            else if (screen.HighlightedCards.Count > 0)
            {
                ShowBar(screen.TargetText, CancelButton());
            }
            else if (screen.SelectableSystems.Count > 0 || screen.CanSelectUnassigned)
            {
                var systems = StarSystems.All.Where(s => screen.SelectableSystems.Contains(s.Id)).Select(s => SystemButton(s.Id));
                if (screen.CanSelectUnassigned) systems = systems.Append(UnassignedButton());
                ShowBar(screen.CanSelectUnassigned ? "Choose a Star System or unassigned" : "Choose a Star System",
                    systems.Append(CancelButton()).ToArray());
            }
            else if (screen.SelectablePlayers.Count > 0)
            {
                var players = screen.SelectablePlayers.OrderBy(p => p.Index).Select(p => PlayerButton(screen, p));
                ShowBar("Choose a player", players.Append(CancelButton()).ToArray());
            }
            else if (screen.Panel == DecisionPanel.Discard)
            {
                ShowBar(screen.PanelText, Primary("DISCARD", () => Confirmed?.Invoke(), screen.CanConfirm));
            }
            else if (screen.Panel == DecisionPanel.Payment)
            {
                var pay = Tinted("PAY", CardPalette.Crystal, () => Confirmed?.Invoke(), StandardButtonWidth, screen.CanConfirm);
                if (screen.ShieldPrompt != null) ShowBar(screen.PanelText, LowBarBottom, pay, RaiseShieldsButton(screen.CanRaiseShields));
                else ShowBar(screen.PanelText, LowBarBottom, pay);
                _paymentDropArea = (RectTransform)pay.transform.parent;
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

            float systemsBottom;
            if (winner.Winners.Count == 1) systemsBottom = ShowWinningSystems(screen, root, winner.Winners[0], WinnerSystemsTop);
            else
            {
                for (var w = 0; w < winner.Winners.Count; w++)
                    ShowTiedSystems(screen, root, winner.Winners[w], WinnerSystemsTop + w * (ChipHeight + 2f * Gap));
                systemsBottom = WinnerSystemsTop + winner.Winners.Count * (ChipHeight + 2f * Gap) - Gap;
            }
            ShowGameSummary(screen, root, systemsBottom + Gap, area.height - WinnerButtonsBottom - Gap);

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
            var left = (overlayArea.rect.width - systems.Count * columnWidth + Gap) / 2f;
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
                    var card = AddCard(root, cards[c], x + (columnWidth - Gap - CardWidth * scale) / 2f, top + ChipHeight + 12f + c * step, scale, null,
                        CardPlacement.In(group, cards[c]));
                    // The cards fan downwards and overlap: the name must be at the top of each, where it shows.
                    card.PlateOnTop = true;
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
            var left = (overlayArea.rect.width - width) / 2f;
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
            var left = (overlayArea.rect.width - width) / 2f;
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
        /// The Shields Window above the hand: the action played, each Raise Shields of the chain so far, where the action
        /// stands, the buttons to raise shields or continue, and a bar along its bottom edge that runs out with its time.
        /// </summary>
        private void ShowShieldsWindow(ScreenModel screen)
        {
            const float width = 880f;
            const float lineHeight = 32f;
            const float timeBarHeight = 6f;
            var lines = new List<(string Text, TMP_FontAsset Font, Color Colour)> { (screen.PanelText, boldFont, Tokens.Colors.Text) };
            var prompt = screen.ShieldPrompt;
            lines.AddRange(prompt.Chain.Select(line => (line, bodyFont, Tokens.Colors.TextMuted)));
            lines.Add((prompt.Status, boldFont, prompt.ActionIsCancelled ? CardPalette.Action : Tokens.Colors.Accent));

            var height = 20f + lines.Count * lineHeight + Gap + ButtonHeight + 20f;
            var area = overlayArea.rect;
            var panel = _style.Panel("Shields Window", overlayArea, catchesClicks: true);
            Glow(panel.gameObject);
            Ui.Place(panel.rectTransform, (area.width - width) / 2f, area.height - BarBottom - height, width, height);

            for (var i = 0; i < lines.Count; i++)
            {
                var text = Ui.Text("Line", panel.transform, lines[i].Font, Tokens.Type.Body, lines[i].Colour, TextAlignmentOptions.Left, lines[i].Text);
                Ui.Place(text.rectTransform, 24f, 20f + i * lineHeight, width - 48f, lineHeight);
            }

            var buttons = new List<Button>();
            buttons.Add(RaiseShieldsButton(screen.CanRaiseShields));
            buttons.Add(Plain("CONTINUE", () => ActionAccepted?.Invoke(), StandardButtonWidth));
            var x = width - 24f;
            for (var i = buttons.Count - 1; i >= 0; i--)
            {
                var rect = (RectTransform)buttons[i].transform;
                x -= rect.sizeDelta.x;
                rect.SetParent(panel.transform, false);
                Ui.Place(rect, x, height - 20f - ButtonHeight, rect.sizeDelta.x, ButtonHeight);
                x -= Gap;
            }

            var track = Ui.Panel("Time", panel.transform, Tokens.Colors.SurfaceRaised).rectTransform;
            Ui.Place(track, 24f, height - 10f - timeBarHeight, width - 48f, timeBarHeight);
            _shieldsWindowBar = Ui.Panel("Left", track, CardPalette.Shield).rectTransform;
            _shieldsWindowBar.anchorMin = _shieldsWindowBar.pivot = Vector2.zero;
            _shieldsWindowBar.offsetMin = _shieldsWindowBar.offsetMax = Vector2.zero;
            ShowTimeLeft(screen);
        }

        private HoloButton RaiseShieldsButton(bool enabled) =>
            Tinted("RAISE SHIELDS", CardPalette.Shield, () => ShieldsRaised?.Invoke(), RaiseShieldsButtonWidth, enabled);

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
                var button = option.Kind == PlayKind.Vault
                    ? _style.TintedButton(menu.transform, option.Label, CardPalette.Crystal, chosen, size: Tokens.Type.Label, font: boldFont)
                    : _style.PrimaryButton(menu.transform, option.Label, chosen, size: Tokens.Type.Label, font: boldFont);
                buttons.Add((RectTransform)button.transform);
            }
            var cancel = CancelButton();
            cancel.transform.SetParent(menu.transform, false);
            buttons.Add((RectTransform)cancel.transform);
            // Wide enough for the longest entry, such as a placement on an Unassigned Rogue Planet.
            var width = Mathf.Max(MenuWidth, 16f + buttons.Max(b =>
            {
                var label = b.GetComponentInChildren<TextMeshProUGUI>();
                return label.GetPreferredValues(label.text).x + 24f;
            }));

            // The enlarged card and the menu side by side, standing on the hand and centred over the selected card,
            // kept on screen.
            var area = overlayArea.rect;
            var cardSize = zoom.CardSize * SelectedCardScale;
            var bottom = TopLeft(handArea).y - Gap;
            var corners = new Vector3[4];
            inHand.GetWorldCorners(corners);
            var centre = (overlayArea.InverseTransformPoint(corners[1]).x + overlayArea.InverseTransformPoint(corners[2]).x) / 2f - area.xMin;
            var total = cardSize.x + Gap + width;
            var left = Mathf.Max(8f, Mathf.Min(centre - total / 2f, area.width - total - 8f));

            var enlarged = (RectTransform)zoom.Create(overlayArea, selected.Definition).transform;
            _playControls.Add(enlarged);
            enlarged.SetAsFirstSibling();
            // Its HOW IT WORKS button hangs below it, so the card stands that much higher to keep the button off the hand.
            var cardBottom = bottom - CardZoom.ButtonSpace * SelectedCardScale;
            Ui.Place(enlarged, left, Mathf.Max(8f, cardBottom - cardSize.y), cardSize.x / SelectedCardScale, cardSize.y / SelectedCardScale);
            enlarged.localScale = new Vector3(SelectedCardScale, SelectedCardScale, 1f);

            Ui.Place(menu.rectTransform, left + cardSize.x + Gap, Mathf.Max(8f, bottom - height), width, height);
            for (var i = 0; i < buttons.Count; i++)
                Ui.Place(buttons[i], 8f, 8f + i * (ButtonHeight + 8f), width - 16f, ButtonHeight);
        }

        /// <summary>A bar centred above the hand with <paramref name="text"/> and <paramref name="buttons"/> side by side.</summary>
        private void ShowBar(string text, params Button[] buttons) => ShowBar(text, BarBottom, buttons);

        /// <summary>A centred bar <paramref name="bottom"/> above the screen's bottom edge with <paramref name="text"/> and <paramref name="buttons"/> side by side.</summary>
        private void ShowBar(string text, float bottom, params Button[] buttons)
        {
            var area = overlayArea.rect;
            var bar = _style.Panel("Bar", overlayArea, catchesClicks: true);
            _playControls.Add(bar.rectTransform);
            Glow(bar.gameObject);

            var label = Ui.Text("Label", bar.transform, boldFont, Tokens.Type.Body, Tokens.Colors.Text, TextAlignmentOptions.Left, text);
            var labelWidth = label.GetPreferredValues(text).x + 8f;
            var widths = buttons.Select(b => ((RectTransform)b.transform).sizeDelta.x).ToList();
            var width = 24f + labelWidth + widths.Sum(w => Gap + w) + 12f;
            Ui.Place(bar.rectTransform, Mathf.Max(8f, (area.width - width) / 2f), area.height - bottom - BarHeight, width, BarHeight);
            Ui.Place(label.rectTransform, 24f, 0f, labelWidth, BarHeight);

            var x = 24f + labelWidth + Gap;
            for (var i = 0; i < buttons.Length; i++)
            {
                buttons[i].transform.SetParent(bar.transform, false);
                Ui.Place((RectTransform)buttons[i].transform, x, (BarHeight - ButtonHeight) / 2f, widths[i], ButtonHeight);
                x += widths[i] + Gap;
            }
        }

        private HoloButton Primary(string label, Action clicked, bool interactable = true, float minWidth = StandardButtonWidth) =>
            Fit(_style.PrimaryButton(overlayArea, label, () => clicked(), interactable, Tokens.Type.Caption), minWidth);

        private HoloButton Plain(string label, Action clicked, float minWidth, bool interactable = true) =>
            Fit(_style.SecondaryButton(overlayArea, label, () => clicked(), interactable, Tokens.Type.Caption), minWidth);

        /// <summary>A button in a colour that stands for something: Crystal gold for paying, the shield colour for raising shields.</summary>
        private HoloButton Tinted(string label, Color colour, Action clicked, float minWidth, bool interactable = true) =>
            Fit(_style.TintedButton(overlayArea, label, colour, () => clicked(), interactable, Tokens.Type.Caption), minWidth);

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
        private Button SystemButton(StarSystemId id)
        {
            var system = StarSystems.Get(id);
            var button = Plain(system.Name.ToUpperInvariant(), () => SystemChosen?.Invoke(id), SystemButtonWidth);
            button.name = system.Name;
            Stripe(button, CardPalette.SystemColour(id));
            return button;
        }

        /// <summary>Unassigned to choose for a Rogue Planet, in the look of a Star System button with a muted stripe.</summary>
        private Button UnassignedButton()
        {
            var button = Plain("UNASSIGNED", () => UnassignedChosen?.Invoke(), StandardButtonWidth);
            button.name = "Unassigned";
            Stripe(button, Tokens.Colors.TextMuted);
            return button;
        }

        /// <summary>A player to choose, by name.</summary>
        private Button PlayerButton(ScreenModel screen, PlayerId player)
        {
            var name = screen.NameOf(player);
            var button = Plain(name.ToUpperInvariant(), () => PlayerChosen?.Invoke(player), PlayerButtonWidth);
            button.name = name;
            return button;
        }

        /// <summary>The title of a player's Table: their name, and an AI Player's Difficulty.</summary>
        private static string TableTitle(ScreenModel screen, PlayerId owner)
        {
            var difficulty = screen.DifficultyOf(owner);
            return $"{screen.NameOf(owner)}'s Table" + (difficulty == null ? "" : $"  ·  {difficulty}");
        }

        private TMP_Text AreaLabel(RectTransform area, string text, float height = 26f)
        {
            var label = _style.SectionLabel("Label", area, text);
            Ui.Place(label.rectTransform, 4f, 0f, area.rect.width - 8f, height);
            return label;
        }

        /// <summary>
        /// The surface panel behind the viewer's own area, under its label row as the Vault has it, reaching a little past
        /// the area so the cards at its edges do not touch the panel's edge.
        /// </summary>
        private void AreaBackground(RectTransform area)
        {
            var panel = _style.Panel("Background", area);
            Ui.Stretch(panel.rectTransform, -Tokens.Space.S, 28f, -Tokens.Space.S, -Tokens.Space.Xs);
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
