using System;
using System.Collections.Generic;
using System.Linq;
using PrimeTween;
using StarCartel.AI;
using StarCartel.GameCore;
using StarCartel.Interaction;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace StarCartel.Presentation
{
    /// <summary>
    /// The Comm Pods of <see cref="ScreenRenderer"/>: one Comm Pod per opponent in turn order, closed showing the opponent's
    /// name, avatar arcs, hand size, Vault value and a miniature Holo Floor, and opened into a drawer below the row
    /// with their Table card by card and their Vault. Opening is the viewer's choice and lives here, not in the rules:
    /// Comm Pods open independently, or one at a time (<see cref="OneCommPodAtATime"/>, on a phone). While a play chooses cards on
    /// a Table, no drawer opens by itself: the Comm Pods holding them light up, the others dim, and clicking a lit one zooms its
    /// Holo Floor down from the pod to full card size while everything else dims; a click outside or Esc shrinks it back. Only what the Player View allows is drawn: no hand cards, except
    /// the open hands of the Spectator View.
    /// </summary>
    public sealed partial class ScreenRenderer
    {
        private const float CommPodMaxWidth = 360f;
        private const float CommPodGap = 16f;
        private const float AvatarSize = 64f;
        private const float AvatarPadding = 8f;
        private const float CommPodPillHeight = AvatarSize + 2f * AvatarPadding;
        private const float CommPodPillMaxWidth = 268f;
        private const float CommPodGlowMargin = 8f;
        private const float NextWidth = 52f;
        private const float MatchPointWidth = 104f;
        private const float TagNameGap = 6f;
        private const float TagHeight = 16f;
        private static float TurnTagFontSize => Tokens.Type.Interface(11f);
        private const float TabInset = 16f;
        /// <summary>The width of the dark outline that cuts the NEXT / MATCH POINT tab out of the pill's edge behind it.</summary>
        private const float TabOutlineWidth = 1.5f;
        private const float PortraitTagGap = 6f;
        /// <summary>
        /// The rows of a portrait pod under its pill, from the pod's top: the name starts under the Last Move Tag, which reaches
        /// <see cref="PortraitLastMoveTagHeight"/> / 2 below the pill; the Vault row follows, and the miniature floor under it, clear of
        /// the Vault row by the reach of a Complete System's glow, keeps the height two-card stacks need above the minimum scale.
        /// </summary>
        private const float PortraitNameTop = 88f;
        private const float PortraitNameHeight = 20f;
        private const float PortraitVaultTop = PortraitNameTop + PortraitNameHeight;
        private const float PortraitVaultHeight = 16f;
        private const float PortraitFloorTop = PortraitVaultTop + PortraitVaultHeight + 4f;

        /// <summary>
        /// The Last Move Tag: how far it reaches inside its pill's right of the avatar, and the room around its text.
        /// It is centred on the pill's bottom edge, so half of it lies inside the pill; in portrait the name below the pill starts
        /// under it.
        /// </summary>
        private const float LastMoveTagInset = 12f;
        /// <summary>The room around a Last Move Tag's text: on each side, and above and below; the tag is as tall and wide as its text and this.</summary>
        private const float LastMoveTagPaddingX = 6f;
        private const float LastMoveTagPaddingY = 1f;
        /// <summary>Where the texts of a Comm Pod start, right of its avatar.</summary>
        private const float CommPodTextLeft = AvatarPadding + AvatarSize + 10f;
        private const float PortraitLastMoveTagMaxWidth = 150f;

        /// <summary>
        /// A portrait Last Move Tag is as tall as the pill's padding under the avatar is wide, twice less a pixel, so the half of it
        /// inside the pill stays clear of the avatar; its words shrink to fit it, as those of the NEXT and MATCH POINT tags do.
        /// </summary>
        private const float PortraitLastMoveTagHeight = 2f * AvatarPadding - 1f;

        /// <summary>The room between a Last Move Tag and the miniature floor under it in landscape.</summary>
        private const float LastMoveTagFloorGap = 1f;
        internal const string LastMoveTagName = "Last Move Tag";
        private const float LastMoveTagEnter = 0.22f;
        private const float LastMoveTagHold = 4f;
        private const float LastMoveTagFade = 0.25f;
        private const float LastMoveTagRise = 12f;
        private readonly Dictionary<PlayerId, (int? Sequence, string Text, float Started)> _lastMoveTagTimes =
            new Dictionary<PlayerId, (int?, string, float)>();
        private readonly List<(RectTransform Rect, CanvasGroup Fade, Vector2 Position, float Started)> _visibleLastMoveTags =
            new List<(RectTransform, CanvasGroup, Vector2, float)>();
        private const float PlayingPodLift = 6f;

        private const float DrawerMinWidth = 460f;
        private const float DrawerHeaderHeight = 38f;
        private const float DrawerSpectatorHeaderHeight = 68f;
        private const float DrawerTableHeight = 176f;
        private const float DrawerCloseWidth = 110f;
        private const float CommPodVaultStep = 40f;
        private const float CommPodVaultLift = 4f;
        private const float CommPodOpenDuration = 0.18f;
        private const float CommPodCloseDuration = 0.12f;
        private const float CommPodZoomDuration = 0.25f;
        private const float PulseDuration = 0.9f;

        /// <summary>The miniature Holo Floor of a Comm Pod: the card scale, how much of a covered card shows (the top strip; Crystals have no Cash Value badge), and the breathing rim of a Complete System.</summary>
        private const float MiniatureScale = 0.28f;

        /// <summary>The height of a miniature card at <see cref="MiniatureScale"/>.</summary>
        private const float MiniatureCardHeight = CardHeight * MiniatureScale;
        private const float MinimumMiniatureScale = 0.22f;

        /// <summary>The gap between two miniature columns, and between one beside a Complete System (whose glow reaches into it).</summary>
        private const float MiniatureGap = 6f, MiniatureCompleteGap = 8f;

        /// <summary>How far a miniature's Complete System glow reaches inside its column's room.</summary>
        private const float MiniatureRimReach = 4f;
        private const float MiniatureReveal = CardView.BadgeInset + CardView.BadgeHeight;


        [Header("Comm Pods")]
        [Tooltip("Holds the drawers the Comm Pods open into, over the screen's middle and under the overlay.")]
        [SerializeField] private RectTransform commPodDrawersArea;

        /// <summary>The Comm Pods the viewer opened.</summary>
        private readonly HashSet<PlayerId> _openedCommPods = new HashSet<PlayerId>();

        /// <summary>The Comm Pods whose drawer is open now: the ones the viewer opened and the ones holding cards to choose.</summary>
        private readonly HashSet<PlayerId> _shownCommPods = new HashSet<PlayerId>();
        private readonly HashSet<PlayerId> _activeCommPods = new HashSet<PlayerId>();
        private readonly Dictionary<PlayerId, RectTransform> _commPodDrawers = new Dictionary<PlayerId, RectTransform>();
        private Image _aiStepUnderline;
        private PlayerId? _commPodViewer;
        private readonly List<PlayerId> _commPodOpenOrder = new List<PlayerId>();
        private readonly HashSet<PlayerId> _foldedCommPods = new HashSet<PlayerId>();
        private readonly HashSet<PlayerId> _glowedFolds = new HashSet<PlayerId>();

        /// <summary>The lit Comm Pod zoomed to choose a card of the opponent's Table in the play being made; null while none is.</summary>
        private PlayerId? _targetZoom;
        private const float ZoomStartScale = 0.25f;
        private const float DimmedAlpha = 0.45f;
        private const float ZoomMinScale = 0.35f;
        private const float ZoomPadding = 14f;
        private const float ZoomGap = 14f;
        private const float ZoomMaxTableHeight = 340f;
        private const float DrawerGroupHeaderTop = Tokens.Space.S;
        private const float DrawerCardTop = DrawerGroupHeaderTop + GroupHeaderHeight + Tokens.Space.Xs;
        private const float TableScrollbarHeight = 8f;
        private const float TableScrollSensitivity = 40f;

        /// <summary>
        /// Closes the newest open drawer before the back action cancels or opens Pause; a zoomed Comm Pod shrinks back to
        /// choosing another opponent. Returns false when no drawer is open.
        /// </summary>
        public bool CloseNewestCommPodDrawer()
        {
            var newest = _commPodOpenOrder.Where(p => _shownCommPods.Contains(p)).Select(p => (PlayerId?)p).LastOrDefault();
            if (newest == null) return false;
            _openedCommPods.Remove(newest.Value);
            CloseCommPod(newest.Value, true);
            return true;
        }

        /// <summary>A click on empty space closes the open drawers, or shrinks the zoomed Comm Pod; cards, controls and drawers keep them open.</summary>
        public void CloseCommPodDrawersOutside(Vector2 position)
        {
            if (_shownCommPods.Count == 0 || EventSystem.current == null || zoom.IsOpen) return;
            _pointerHits.Clear();
            EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = position }, _pointerHits);
            if (_pointerHits.Count > 0)
            {
                var hit = _pointerHits[0].gameObject.transform;
                if (IsInCommPodDrawer(hit) || hit.GetComponentInParent<Selectable>() != null
                    || hit.GetComponentInParent<CardPointer>() != null || hit.GetComponentInParent<CardDrag>() != null
                    || _commPods.Values.Any(p => hit.IsChildOf(p))) return;
            }
            foreach (var player in _shownCommPods.ToArray())
            {
                _openedCommPods.Remove(player);
                CloseCommPod(player, true);
            }
        }

        /// <summary>Whether the play being made chooses cards on an opponent's Table: their Comm Pods light up or dim and open only when zoomed.</summary>
        private static bool Targeting(ScreenModel screen) => screen.ChoiceSide == CardChoiceSide.Opponent && ChoosingCards(screen);

        /// <summary>The letter avatar inside <paramref name="player"/>'s Comm Pod; null when no Comm Pod is shown.</summary>
        public RectTransform AvatarOf(PlayerId player)
        {
            var pod = CommPodOf(player);
            return pod != null ? pod.Find(AvatarName) as RectTransform : null;
        }

        private const string AvatarName = "Avatar";
        
        /// <summary>The layer of a Comm Pod over its miniature Holo Floor that holds the Complete Systems' rims, each named <see cref="RimNamePrefix"/> and its Star System.</summary>
        internal const string RimLayerName = "Miniature rims", RimNamePrefix = "Complete frame ";
        private const string FoldGlowName = "Fold glow";

        /// <summary>Whether opening a Comm Pod closes the others (a phone), instead of Comm Pods opening independently.</summary>
        public bool OneCommPodAtATime { get; set; }

        /// <summary>The Comm Pod of <paramref name="player"/>, an opponent of the viewer; null when none is shown.</summary>
        public RectTransform CommPodOf(PlayerId player) => _commPods.TryGetValue(player, out var commPod) && commPod != null ? commPod : null;

        internal RectTransform CommPodRow => commPodsArea;

        /// <summary>Whether <paramref name="player"/>'s Comm Pod is open (its drawer shows, or is still closing out).</summary>
        public bool IsCommPodOpen(PlayerId player) => _shownCommPods.Contains(player);

        /// <summary>The drawer of an open Comm Pod with the Table and Vault of <paramref name="player"/>; null while it is closed.</summary>
        public RectTransform CommPodDrawerOf(PlayerId player) => _commPodDrawers.TryGetValue(player, out var drawer) && drawer != null ? drawer : null;

        /// <summary>Whether it is <paramref name="player"/>'s turn and their Comm Pod marks it.</summary>
        public bool CommPodIsActive(PlayerId player) => _activeCommPods.Contains(player);

        /// <summary>Fills the playing AI Player's underline using the same remaining delay as the step scheduler.</summary>
        public void ShowAIStepProgress(float secondsLeft, float stepDelay)
        {
            if (_aiStepUnderline == null) return;
            _aiStepUnderline.fillAmount = ReduceMotion || stepDelay <= 0f ? 1f : Mathf.Clamp01(1f - secondsLeft / stepDelay);
        }

        /// <summary>Opens the Comm Pod of <paramref name="player"/> if it is closed and closes it if it is open.</summary>
        public void ToggleCommPod(PlayerId player)
        {
            if (_screen == null || !_commPods.ContainsKey(player)) return;
            if (Targeting(_screen))
            {
                // Only a lit Comm Pod zooms, one at a time; zooming it again shrinks it back.
                if (!_screen.Opponents.Any(t => t.Player == player && HoldsTargets(_screen, t))) return;
                _targetZoom = _targetZoom == player ? (PlayerId?)null : player;
                ShowCommPodDrawers(_screen, animate: true);
                return;
            }
            if (!_openedCommPods.Remove(player))
            {
                if (OneCommPodAtATime) _openedCommPods.Clear();
                _openedCommPods.Add(player);
                _commPodOpenOrder.Remove(player);
                _commPodOpenOrder.Add(player);
            }
            ShowCommPodDrawers(_screen, animate: true);
        }

        /// <summary>Whether <paramref name="hit"/> lies in one of the drawers; a click there is not a click elsewhere.</summary>
        private bool IsInCommPodDrawer(Transform hit) => _commPodDrawers.Values.Any(drawer => drawer != null && hit.IsChildOf(drawer));

        /// <summary>Forgets the drawers; the Handoff Screen has taken them down.</summary>
        private void ForgetCommPodDrawers()
        {
            _commPodDrawers.Clear();
            _shownCommPods.Clear();
            _activeCommPods.Clear();
            _aiStepUnderline = null;
        }

        /// <summary>
        /// One Comm Pod per opponent, in the turn order the screen lists them, centred along the top. Clicking an Comm Pod chooses
        /// the player as the target of the play being made when they are one to choose, and opens or closes it otherwise.
        /// An Comm Pod holding cards to choose is highlighted and the others are dimmed.
        /// </summary>
        private void ShowOpponents(ScreenModel screen, PlayerView view)
        {
            if (screen.ChoiceSide != CardChoiceSide.Own)
            {
                _foldedCommPods.Clear();
                _glowedFolds.Clear();
            }
            else _foldedCommPods.UnionWith(_shownCommPods);
            ClearArea(commPodsArea);
            ClearArea(commPodDrawersArea);
            ForgetCommPodDrawers();
            _commPods.Clear();
            if (_commPodViewer != screen.Viewer)
            {
                _openedCommPods.Clear();
                _commPodOpenOrder.Clear();
                _foldedCommPods.Clear();
                _glowedFolds.Clear();
                _commPodViewer = screen.Viewer;
            }
            var opponents = screen.Opponents;
            if (opponents.Count == 0) return;

            var areaWidth = commPodsArea.rect.width;
            var share = areaWidth / opponents.Count;
            var width = Mathf.Min(CommPodMaxWidth, share - CommPodGap);
            var left = (share - width) / 2f;
            var height = commPodsArea.rect.height;
            for (var i = 0; i < opponents.Count; i++)
                ShowCommPod(screen, view, opponents[i], i, left + i * share, width, height);
            ShowCommPodDrawers(screen, animate: false);
        }

        private void ShowCommPod(ScreenModel screen, PlayerView view, OpponentTable table, int seat, float x, float width, float height)
        {
            var player = table.Player;
            var body = Ui.Panel(screen.NameOf(player), commPodsArea, Color.clear);
            var difficulty = screen.DifficultyOf(player);
            var playingAI = table.IsActive && difficulty.HasValue;
            var portrait = OneCommPodAtATime;
            Ui.Place(body.rectTransform, x, 0f, width, height);
            _commPods[player] = body.rectTransform;
            var colour = CommPodColour(player);
            var pillWidth = portrait ? CommPodPillHeight : Mathf.Min(width - 8f, CommPodPillMaxWidth);
            var pillX = (width - pillWidth) / 2f;
            var avatarX = pillX + AvatarPadding;
            var pill = Ui.Panel("Pill", body.transform, Tokens.Colors.Surface, roundedSprite);
            Ui.Place(pill.rectTransform, pillX, 0f, pillWidth, CommPodPillHeight);
            var outline = pill.gameObject.AddComponent<Outline>();
            outline.effectColor = table.IsMatchPoint ? CardPalette.Attack : CardPalette.WithAlpha(colour, playingAI ? 1f : 0.7f);
            outline.effectDistance = Vector2.one * (playingAI ? 2f : 1f);
            pill.raycastTarget = false;
            var lit = Art("Lit", body.transform, PaymentSpark, CardPalette.WithAlpha(colour, CommPodLitAlpha));
            PlaceCommPodGlow(lit.rectTransform, pillX, pillWidth);
            lit.enabled = false;
            if (table.IsActive) _activeCommPods.Add(player);
            if (playingAI)
            {
                _aiStepUnderline = Ui.Panel("AI step underline", body.transform, colour, roundedSprite);
                Ui.Place(_aiStepUnderline.rectTransform, pillX, CommPodPillHeight - 4f, pillWidth, 4f);
                _aiStepUnderline.type = Image.Type.Filled;
                _aiStepUnderline.fillMethod = Image.FillMethod.Horizontal;
                _aiStepUnderline.fillOrigin = (int)Image.OriginHorizontal.Left;
                _aiStepUnderline.fillAmount = ReduceMotion ? 1f : 0f;
                _aiStepUnderline.raycastTarget = false;
            }
            // A folded drawer's pod glows once, as the drawer folds into it; Reduce Motion leaves the glow out.
            if (screen.ChoiceSide == CardChoiceSide.Own && _foldedCommPods.Contains(player) && _glowedFolds.Add(player) && !ReduceMotion)
            {
                var fold = Art(FoldGlowName, body.transform, PaymentSpark, CardPalette.WithAlpha(Tokens.Colors.Accent, 0.65f));
                PlaceCommPodGlow(fold.rectTransform, pillX, pillWidth);
                fold.raycastTarget = false;
                Tween.Alpha(fold, 0f, 0.6f, useUnscaledTime: true);
            }
            // The shared Dial; its three segments are the Complete Systems, a segment not yet earned drawn dim.
            var avatar = PlayerAvatar.Create(AvatarName, body.transform, headingFont, colour, PlayerAvatar.InitialOf(screen.NameOf(player)), AvatarSize);
            Ui.Place(avatar.rectTransform, avatarX, AvatarPadding, AvatarSize, AvatarSize);
            for (var i = 0; i < PlayerAvatar.SegmentCount; i++) avatar.SetSegment(i, i < table.CompleteSystems);
            // Playback owns when the segments advance; keep its counter beside the avatar without drawing a second counter.
            var systems = Ui.Text("Systems", avatar.transform, boldFont, Tokens.Type.Interface(12f), Color.clear, TextAlignmentOptions.Center,
                $"{table.CompleteSystems}/{CoreInfo.CompleteSystemsToWin}");
            systems.enabled = false;
            RememberCommPodCounter(player, lit, systems, table.CompleteSystems, avatar);
            var name = _style.Heading("Name", body.transform, screen.NameOf(player), Tokens.Type.Interface(portrait ? 16f : 20f), colour: Tokens.Colors.Text);
            name.fontStyle = FontStyles.UpperCase;
            name.enableAutoSizing = true;
            name.fontSizeMin = Tokens.Type.Interface(10f);
            name.fontSizeMax = Tokens.Type.Scaled(Tokens.Type.Interface(portrait ? 16f : 20f));
            name.overflowMode = TextOverflowModes.Ellipsis;
            name.textWrappingMode = TextWrappingModes.NoWrap;
            name.alignment = portrait ? TextAlignmentOptions.Center : TextAlignmentOptions.Left;
            // The NEXT and MATCH POINT tab sits on the pill's top edge, so the landscape name row holds only the name and the Difficulty tag.
            var nameX = portrait ? 0f : pillX + CommPodTextLeft;
            var nameWidth = portrait ? width : pillWidth - 90f;
            if (difficulty.HasValue)
                PlaceCommPodNameAndDifficulty(name, difficulty.Value, portrait, nameX, nameWidth);
            else
                Ui.Place(name.rectTransform, nameX, portrait ? PortraitNameTop : 15f, nameWidth, portrait ? PortraitNameHeight : 24f);
            string Stats(int vault) => $"Vault {Crystals.Format(vault)}";
            var stats = _style.Body("Vault", body.transform, Stats(table.VaultTotal), Tokens.Type.Interface(portrait ? 12f : 16f),
                portrait ? TextAlignmentOptions.Center : TextAlignmentOptions.Left, Tokens.Colors.TextMuted);
            Ui.Place(stats.rectTransform, portrait ? width / 2f + 2f : pillX + CommPodTextLeft, portrait ? PortraitVaultTop : 42f,
                portrait ? width / 2f - 6f : pillWidth - 166f, portrait ? PortraitVaultHeight : 20f);
            _vaultReadouts[player] = new VaultReadout(stats, Stats, table.VaultTotal);
            var handX = portrait ? width / 2f - 70f : pillX + pillWidth - 78f;
            var handTop = portrait ? PortraitVaultTop + 4f : 46f;
            var handSize = portrait ? 12f : 14f;
            var hand = Ui.Text("Hand size", body.transform, bodyFont, Tokens.Type.Interface(handSize), Tokens.Colors.Text, TextAlignmentOptions.Left,
                table.HandSize == 1 ? "1 card" : $"{table.HandSize} cards");
            hand.enableAutoSizing = true;
            hand.fontSizeMin = Tokens.Type.Interface(10f);
            hand.fontSizeMax = Tokens.Type.Scaled(Tokens.Type.Interface(handSize));
            Ui.Place(hand.rectTransform, handX, handTop - 4f, portrait ? 64f : 72f, portrait ? PortraitVaultHeight : 20f);
            ShowCommPodTags(table, body.transform, width, portrait, x, seat, screen.Opponents.Count);
            // Lift only the badge inside its existing area; the miniature floor keeps its size and position.
            // Landscape has six pixels before the floor; portrait uses all its height and has no lift room.
            var headerRoom = portrait ? 0f : PlayingPodLift;
            var lift = playingAI && !ReduceMotion ? Mathf.Min(PlayingPodLift, headerRoom) : 0f;
            foreach (RectTransform child in body.transform)
                child.anchoredPosition += Vector2.down * (headerRoom - lift);
            ShowLastMoveTag(table, body.transform, pillX, pillWidth, width, portrait, headerRoom - lift);
            ShowCommPodFloor(table, body.transform, width, height, portrait);
            var holdsTargets = HoldsTargets(screen, table);
            if (Targeting(screen) && holdsTargets) outline.effectDistance = Vector2.one * 3f;
            if (screen.SelectablePlayers.Contains(player))
            {
                HighlightAvatar(avatar.rectTransform);
                Clickable(body, () => PlayerChosen?.Invoke(player));
            }
            else
            {
                if (screen.SelectablePlayers.Count > 0) Dim(body.gameObject);
                else if (holdsTargets)
                {
                    HighlightAvatar(avatar.rectTransform);
                    if (Targeting(screen)) outline.effectColor = Tokens.Colors.Accent;
                }
                Clickable(body, () => ToggleCommPod(player));
            }
        }

        private void PlaceCommPodNameAndDifficulty(TMP_Text name, Difficulty difficulty, bool portrait, float x, float width)
        {
            const float padding = 4f;
            var tag = Ui.Panel("Difficulty tag", name.transform.parent, Tokens.Colors.Surface, roundedSprite);
            var rim = tag.gameObject.AddComponent<Outline>();
            rim.effectColor = CardPalette.WithAlpha(Tokens.Colors.TextMuted, 0.55f);
            rim.effectDistance = Vector2.one;
            var label = Ui.Text("Difficulty", tag.transform, boldFont, Tokens.Type.Interface(11f), Tokens.Colors.TextMuted,
                TextAlignmentOptions.Center, difficulty.ToString().ToUpperInvariant());
            var preferred = label.GetPreferredValues(label.text);
            var tagWidth = Mathf.Ceil(preferred.x) + 2f * padding;
            var tagHeight = Mathf.Max(14f, Mathf.Ceil(preferred.y));
            var top = portrait ? PortraitNameTop : 15f;
            var height = portrait ? PortraitNameHeight : 24f;

            var nameWidth = Mathf.Clamp(width - tagWidth - TagNameGap, 0f, Mathf.Ceil(name.GetPreferredValues(name.text).x));
            if (portrait) x += (width - nameWidth - TagNameGap - tagWidth) / 2f;
            name.alignment = TextAlignmentOptions.Left;
            Ui.Place(name.rectTransform, x, top, nameWidth, height);
            Ui.Place(tag.rectTransform, x + nameWidth + TagNameGap, top + (height - tagHeight) / 2f, tagWidth, tagHeight);
            Ui.Stretch(label.rectTransform);
            Ui.CentrePillText(label, tag.rectTransform);
        }

        /// <summary>
        /// A transparent accent ring outside the Dial. Parenting it to the avatar keeps their centres together through
        /// every header shift; its clear centre leaves the Dial's segment gaps untouched.
        /// </summary>
        private static void HighlightAvatar(RectTransform avatar)
        {
            var ring = Ui.Panel("Avatar highlight", avatar, Tokens.Colors.Accent, Surfaces.Ring);
            // At 80 px the ring's inner radius is 35.2 px, clear of the Dial's 31 px outer segments.
            const float margin = 8f;
            Ui.Stretch(ring.rectTransform, -margin, -margin, -margin, -margin);
            ring.raycastTarget = false;
        }

        /// <summary>Places a glow so it extends past the pill by the glow margin on every side.</summary>
        private static void PlaceCommPodGlow(RectTransform glow, float pillX, float pillWidth) =>
            Ui.Place(glow, pillX - CommPodGlowMargin, -CommPodGlowMargin, pillWidth + 2f * CommPodGlowMargin, CommPodPillHeight + 2f * CommPodGlowMargin);

        /// <summary>
        /// The NEXT or MATCH POINT tag. In landscape it is a tab at the pill's right end, half inside the pill and half above its top edge. In portrait the pill is only the avatar, so
        /// the tag sits beside it in the avatar's row, on the side with more room, and may reach into the empty margin beside the
        /// neighbouring Comm Pod's avatar; where that is narrower than the tag, its words shrink to fit.
        /// </summary>
        private void ShowCommPodTags(OpponentTable table, Transform parent, float width, bool portrait, float podX, int seat, int seats)
        {
            if (!table.IsNext && !table.IsMatchPoint) return;
            var tagWidth = table.IsMatchPoint ? MatchPointWidth : NextWidth;
            var tag = Ui.Panel(table.IsMatchPoint ? "Match Point" : "Next", parent,
                table.IsMatchPoint ? CardPalette.Attack : Tokens.Colors.Accent, roundedSprite);
            var pillWidth = portrait ? CommPodPillHeight : Mathf.Min(width - 8f, CommPodPillMaxWidth);
            if (portrait)
            {
                var areaWidth = commPodsArea.rect.width;
                var share = areaWidth / seats;
                var pillX = (width - pillWidth) / 2f;
                var pillRight = pillX + pillWidth;
                // Pod coordinates: how far the free strip beside the avatar runs to the right and to the left, up to the next
                // avatar's pill and the edge of the Comm Pods area.
                var rightEnd = seat < seats - 1 ? share + pillX - PortraitTagGap : areaWidth - podX - PortraitTagGap;
                var leftStart = seat > 0 ? pillX + pillWidth - share + PortraitTagGap : PortraitTagGap - podX;
                var rightRoom = rightEnd - (pillRight + PortraitTagGap);
                var leftRoom = pillX - PortraitTagGap - leftStart;
                var onRight = rightRoom >= leftRoom;
                tagWidth = Mathf.Min(tagWidth, Mathf.Max(onRight ? rightRoom : leftRoom, 0f));
                Ui.Place(tag.rectTransform, onRight ? pillRight + PortraitTagGap : pillX - PortraitTagGap - tagWidth,
                    AvatarPadding + (AvatarSize - TagHeight) / 2f, tagWidth, TagHeight);
            }
            else
            {
                // The pods start 16 px below the screen top and the pill at least 0 px further down, so half the tab fits above the pill.
                tagWidth = Mathf.Min(tagWidth, pillWidth - 2f * TabInset);
                Ui.Place(tag.rectTransform, (width + pillWidth) / 2f - tagWidth - TabInset, -TagHeight / 2f, tagWidth, TagHeight);
                var edge = tag.gameObject.AddComponent<Outline>();
                edge.effectColor = Tokens.Colors.Background;
                edge.effectDistance = Vector2.one * TabOutlineWidth;
            }
            TurnTagLabel(tag, table.IsMatchPoint ? "MATCH POINT" : "NEXT");
            if (!table.IsMatchPoint) return;
            var opacity = tag.gameObject.AddComponent<CanvasGroup>();
            if (!ReduceMotion)
                Tween.Alpha(opacity, 1f, 0.45f, PulseDuration, Ease.InOutSine, cycles: -1, cycleMode: CycleMode.Yoyo, useUnscaledTime: true);
        }

        private TMP_Text TurnTagLabel(Image tag, string label)
        {
            var text = Ui.Text("Label", tag.transform, boldFont, TurnTagFontSize, Tokens.Colors.Background,
                TextAlignmentOptions.Center, label);
            text.enableAutoSizing = true;
            text.fontSizeMin = Tokens.Type.Interface(7f);
            text.fontSizeMax = Tokens.Type.Scaled(TurnTagFontSize);
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Overflow;
            Ui.Stretch(text.rectTransform);
            Ui.CentrePillText(text, tag.rectTransform);
            return text;
        }

        /// <summary>
        /// The Last Move Tag of the opponent's latest move, centred on the pill's bottom edge so that half of it lies inside the pill.
        /// In landscape it stands right of the avatar, under the Vault and hand size; in portrait it is centred under the avatar,
        /// above the name, which starts below it. Its clock is preserved when the pod is redrawn.
        /// </summary>
        private void ShowLastMoveTag(OpponentTable table, Transform parent, float pillX, float pillWidth, float width, bool portrait, float headerTop)
        {
            if (string.IsNullOrEmpty(table.LastMoveTag)) return;
            if (!_lastMoveTagTimes.TryGetValue(table.Player, out var timing) || timing.Sequence != table.LastMoveTagSequence
                || (timing.Sequence == null && timing.Text != table.LastMoveTag))
            {
                timing = (table.LastMoveTagSequence, table.LastMoveTag, Time.unscaledTime);
                _lastMoveTagTimes[table.Player] = timing;
            }
            if (Time.unscaledTime - timing.Started >= LastMoveTagEnter + LastMoveTagHold + LastMoveTagFade) return;

            var tag = Ui.Panel(LastMoveTagName, parent, Tokens.Colors.Surface, roundedSprite);
            tag.raycastTarget = false;
            var rim = tag.gameObject.AddComponent<Outline>();
            rim.effectColor = CardPalette.WithAlpha(Tokens.Colors.TextMuted, 0.7f);
            rim.effectDistance = Vector2.one;
            var size = portrait ? Tokens.Type.Interface(11f) : Tokens.Type.Small;
            var text = Ui.Text("Label", tag.transform, boldFont, size, Tokens.Colors.Text, TextAlignmentOptions.Center, table.LastMoveTag);
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Ellipsis;
            text.raycastTarget = false;
            Ui.Stretch(text.rectTransform);
            // A tag longer than its room shrinks its words before it is cut; in portrait the
            // pill's padding is all the height the tag has inside the pill, so a long tag or a larger Text Size shrinks the words too.
            text.enableAutoSizing = true;
            text.fontSizeMin = Tokens.Type.Interface(7f);
            text.fontSizeMax = Tokens.Type.Scaled(size);

            // In landscape the tag is as large as its text at the type scale (the miniature floor below keeps clear of the same
            // height); a tag still longer than the room at the smallest size is cut with an ellipsis.
            var room = portrait ? Mathf.Min(width - 8f, PortraitLastMoveTagMaxWidth) : pillWidth - CommPodTextLeft - LastMoveTagInset;
            var preferred = text.GetPreferredValues(text.text);
            var tagWidth = Mathf.Min(room, Mathf.Ceil(preferred.x) + 2f * LastMoveTagPaddingX);
            var height = portrait ? PortraitLastMoveTagHeight : LastMoveTagHeight();
            var left = portrait ? (width - tagWidth) / 2f : pillX + CommPodTextLeft;
            Ui.Place(tag.rectTransform, left, headerTop + CommPodPillHeight - height / 2f, tagWidth, height);
            Ui.CentrePillText(text, tag.rectTransform);

            var fade = tag.gameObject.AddComponent<CanvasGroup>();
            fade.blocksRaycasts = false;
            var rest = tag.rectTransform.anchoredPosition;
            _visibleLastMoveTags.Add((tag.rectTransform, fade, rest, timing.Started));
            AnimateLastMoveTag(tag.rectTransform, fade, rest, Time.unscaledTime - timing.Started);
        }

        private void LateUpdate()
        {
            for (var i = _visibleLastMoveTags.Count - 1; i >= 0; i--)
            {
                var (rect, fade, rest, started) = _visibleLastMoveTags[i];
                var age = Time.unscaledTime - started;
                if (age >= LastMoveTagEnter + LastMoveTagHold + LastMoveTagFade)
                {
                    Destroy(rect.gameObject);
                    _visibleLastMoveTags.RemoveAt(i);
                }
                else AnimateLastMoveTag(rect, fade, rest, age);
            }
        }

        private void AnimateLastMoveTag(RectTransform rect, CanvasGroup fade, Vector2 rest, float age)
        {
            var enter = Mathf.Clamp01(age / LastMoveTagEnter);
            var exit = Mathf.Clamp01((age - LastMoveTagEnter - LastMoveTagHold) / LastMoveTagFade);
            fade.alpha = enter * (1f - exit);
            var rise = ReduceMotion ? 0f : LastMoveTagRise * (1f - Mathf.SmoothStep(0f, 1f, enter));
            rect.anchoredPosition = rest - Vector2.up * rise;
        }

        internal void ResetLastMoveTagTiming() => _lastMoveTagTimes.Clear();

        /// <summary>The height of a landscape Last Move Tag: one line of its words at the type scale and the room around it.</summary>
        private float LastMoveTagHeight()
        {
            var face = boldFont.faceInfo;
            return Mathf.Ceil(face.lineHeight / face.pointSize * Tokens.Type.Scaled(Tokens.Type.Small)) + 2f * LastMoveTagPaddingY;
        }

        /// <summary>
        /// Where the miniature floor of a landscape pod starts: under the lower half of a Last Move Tag, which is centred on the foot of the
        /// pill, whether the pill is lifted or not.
        /// </summary>
        private float LandscapeFloorTop() =>
            Mathf.Ceil(CommPodPillHeight + PlayingPodLift + LastMoveTagHeight() / 2f + LastMoveTagFloorGap);

        /// <summary>The opponent's public Table drawn from the same columns as the viewer's Holo Floor.</summary>
        private void ShowCommPodFloor(OpponentTable table, Transform parent, float width, float podHeight, bool portrait)
        {
            var columns = table.Floor;
            // The floor takes all the height under the Vault row (in landscape under the Last Move Tag) down to the pod's bottom edge.
            var top = portrait ? PortraitFloorTop : LandscapeFloorTop();
            var height = podHeight - top;
            if (columns.Count == 0)
            {
                var none = Ui.Text("No systems", parent, bodyFont, Tokens.Type.Interface(portrait ? 11f : 16f), Tokens.Colors.TextMuted,
                    TextAlignmentOptions.Center, "No systems yet");
                Ui.Place(none.rectTransform, 0f, top, width, 24f);
                return;
            }
            var floor = Ui.Rect("Miniature Holo Floor", parent);
            Ui.Place(floor, 4f, top, width - 8f, height);
            var padding = portrait ? 2f : 4f;
            var gaps = Enumerable.Range(0, columns.Count - 1)
                .Select(i => columns[i].IsComplete || columns[i + 1].IsComplete ? MiniatureCompleteGap : MiniatureGap).ToArray();
            var totalGap = gaps.Sum();
            var labelHeight = portrait ? 16f : 20f;
            var labelGap = portrait ? 2f : 6f;
            // Covered cards show only their top strip; Crystal values stay in their centre chip. A stack is little taller than one card; the scale is as large
            // as the pod's height allows, up to MiniatureScale. At the minimum a full stack may use the floor's bottom padding, but
            // never reaches past the floor; below that the scale shrinks under the minimum.
            var slots = columns.Max(c => c.Stack.Count);
            var stackUnits = CardHeight + (slots - 1) * MiniatureReveal;
            var heightScale = (height - labelHeight - labelGap - 2f * padding) / stackUnits;
            var heightScaleUsingPadding = (height - labelHeight - labelGap - padding) / stackUnits;
            var scale = Mathf.Min(MiniatureScale, Mathf.Max(heightScale, Mathf.Min(MinimumMiniatureScale, heightScaleUsingPadding)));
            var room = floor.rect.width - 2f * padding;
            var widthScale = (room - totalGap) / columns.Count / CardWidth;
            scale = Mathf.Min(scale, Mathf.Clamp(widthScale, MinimumMiniatureScale, MiniatureScale));
            var cardWidth = CardWidth * scale;
            var step = MiniatureReveal * scale;
            var stackHeight = CardHeight * scale + (slots - 1) * step;
            var columnWidth = cardWidth;
            var cardLeft = (columnWidth - cardWidth) / 2f;
            // At the minimum scale the ordinary gaps give way first; the gaps beside a Complete System keep their room for its glow.
            // Only when the cards themselves would touch do they overlap at an even step, and the glows may touch too.
            var completeGaps = gaps.Count(g => g == MiniatureCompleteGap);
            var ordinaryGaps = gaps.Length - completeGaps;
            var spare = room - columns.Count * columnWidth - completeGaps * MiniatureCompleteGap;
            var fits = spare >= 0f;
            if (fits && ordinaryGaps > 0 && spare < ordinaryGaps * MiniatureGap)
                for (var i = 0; i < gaps.Length; i++)
                    if (gaps[i] == MiniatureGap) gaps[i] = spare / ordinaryGaps;
            totalGap = gaps.Sum();
            var columnStep = (room - columnWidth) / Mathf.Max(1, columns.Count - 1);
            var left = fits ? (floor.rect.width - (columns.Count * columnWidth + totalGap)) / 2f : padding;
            var rims = new List<RectTransform>();
            var labelWidth = fits ? columnWidth : Mathf.Min(columnWidth, columnStep - 1f);
            for (var i = 0; i < columns.Count; i++)
            {
                if (i > 0) left += fits ? columnWidth + gaps[i - 1] : columnStep;
                var column = columns[i];
                var colour = column.IsUnassigned ? Tokens.Colors.TextMuted : CardPalette.SystemColour(column.System.Value);
                var root = Ui.Rect(column.IsUnassigned ? "Unassigned" : StarSystems.Get(column.System.Value).Name, floor);
                Ui.Place(root, left, padding, columnWidth, stackHeight + labelGap + labelHeight);
                // Each rim wraps its own column's cards (add-ons included), not the tallest column's.
                var ownHeight = CardHeight * scale + (column.Stack.Count - 1) * step;
                var rim = column.IsComplete ? ShowCompleteFrame(root, colour, cardLeft, cardWidth, ownHeight, MiniatureRimReach) : null;
                for (var c = 0; c < column.Stack.Count; c++)
                {
                    var card = column.Stack[c];
                    var cardScope = FrameSpikeLog.Measure(FramePart.Cards);
                    var visual = library != null ? library.Find(card.Definition.Id) : null;
                    var placement = column.IsUnassigned ? CardPlacement.Unassigned : CardPlacement.In(column.Group, card);
                    var view = _pool.Acquire(card.InstanceId, card.Definition, visual, placement, root);
                    view.name = card.ToString();
                    Ui.Place((RectTransform)view.transform, cardLeft, c * step, CardWidth, CardHeight);
                    view.transform.localScale = new Vector3(scale, scale, 1f);
                    _pool.Show(view, card.Definition, visual, placement);
                    view.PlateOnTop = false;
                    _podCards[card.InstanceId] = view;
                    MarkForShields(view, card.InstanceId, ShieldsMarkWidth / Mathf.Max(scale, 0.1f));
                    cardScope.Dispose();
                    // The miniature belongs to the pod's button; touching a card still opens the drawer.
                    _pool.IgnorePointer(view);
                }
                if (rim != null)
                {
                    rim.name = RimNamePrefix + root.name;
                    rims.Add(rim);
                }
                var labelLeft = (columnWidth - labelWidth) / 2f;
                Image pill = null;
                if (column.IsComplete)
                {
                    pill = Ui.Panel("Complete pill", root, colour, roundedSprite);
                    Ui.Place(pill.rectTransform, labelLeft, stackHeight + labelGap, labelWidth, labelHeight);
                    pill.raycastTarget = false;
                }
                var held = Ui.Text(column.IsUnassigned ? "Held" : "Amount", root, boldFont, Tokens.Type.Interface(portrait ? 11f : 14f),
                    column.IsComplete ? Tokens.Colors.Background : colour, TextAlignmentOptions.Center,
                    column.IsUnassigned ? $"{column.Planets}" : $"{column.Planets}/{column.Size}");
                held.textWrappingMode = TextWrappingModes.NoWrap;
                held.enableAutoSizing = true;
                held.fontSizeMin = Tokens.Type.Interface(6f);
                held.fontSizeMax = Tokens.Type.Scaled(Tokens.Type.Interface(portrait ? 11f : 14f));
                Ui.Place(held.rectTransform, labelLeft, stackHeight + labelGap, labelWidth, labelHeight);
                if (pill != null) Ui.CentrePillText(held, pill.rectTransform);
                if (column.IsUnassigned) RememberPlanetGroup(table.Player, null, 0, root);
                else
                {
                    RememberGroupArea(table.Player, column.Group, root);
                    RememberPlanetGroup(table.Player, column.System, column.ZoneIndex, root, column.Cards);
                }
            }
            // The rims lie in a layer over all the columns: overlapping neighbours, complete or not, never cover a Complete
            // System's rim, whichever column is drawn first.
            if (rims.Count == 0) return;
            var layer = Ui.Rect(RimLayerName, parent);
            Ui.Place(layer, 4f, top, width - 8f, height);
            foreach (var rim in rims) rim.SetParent(layer, true);
        }
        private Image Art(string name, Transform parent, Sprite sprite, Color colour)
        {
            var image = Ui.Panel(name, parent, colour);
            image.sprite = sprite;
            image.type = Image.Type.Simple;
            if (sprite == null) image.enabled = false;
            return image;
        }

        private static bool HoldsTargets(ScreenModel screen, OpponentTable table) =>
            TableCards(table.Floor.Where(c => !c.IsUnassigned).Select(c => c.Group)).Any(c => IsTarget(screen, c.InstanceId));

        private static bool HoldsPicked(ScreenModel screen, OpponentTable table) =>
            TableCards(table.Floor.Where(c => !c.IsUnassigned).Select(c => c.Group)).Any(c => screen.TargetedCards.Contains(c.InstanceId));

        /// <summary>The Comm Pods that should be open now: the viewer's choice, and those holding cards to choose in the play being made.</summary>
        private HashSet<PlayerId> CommPodsToShow(ScreenModel screen)
        {
            if (screen.ChoiceSide == CardChoiceSide.Own) return new HashSet<PlayerId>();
            if (Targeting(screen))
            {
                // Nothing opens by itself: the viewer's drawers fold away and only the zoomed lit Comm Pod shows.
                if (_targetZoom != null && !screen.Opponents.Any(t => t.Player == _targetZoom.Value && HoldsTargets(screen, t))) _targetZoom = null;
                return _targetZoom != null ? new HashSet<PlayerId> { _targetZoom.Value } : new HashSet<PlayerId>();
            }
            _targetZoom = null;
            var wanted = new HashSet<PlayerId>(_openedCommPods.Where(p => _commPods.ContainsKey(p)));
            if (OneCommPodAtATime && wanted.Count > 1)
            {
                // A switch from landscape: keep the first of the open Comm Pods, in turn order.
                var first = screen.Opponents.First(t => wanted.Contains(t.Player)).Player;
                _openedCommPods.IntersectWith(new[] { first });
                wanted.IntersectWith(new[] { first });
            }
            if (!ChoosingCards(screen)) return wanted;
            // At the confirm step (the choice side is Neither: every pick is made) only the drawer of the opponent whose card was
            // picked stays open. Until then, and when no pick lies on an opponent's Table, the opponents holding cards to choose
            // keep their drawers.
            if (screen.ChoiceSide == CardChoiceSide.Neither && screen.TargetedCards.Count > 0)
            {
                var picked = screen.Opponents.Where(t => HoldsPicked(screen, t)).Select(t => t.Player).ToList();
                if (picked.Count > 0)
                {
                    if (OneCommPodAtATime && picked.Count > 1) picked.RemoveRange(1, picked.Count - 1);
                    _openedCommPods.IntersectWith(picked);
                    return new HashSet<PlayerId>(picked);
                }
            }
            var holding = screen.Opponents.Where(t => HoldsTargets(screen, t)).Select(t => t.Player).ToList();
            if (!OneCommPodAtATime)
            {
                wanted.UnionWith(holding);
                return wanted;
            }
            // One drawer at a time: the one the viewer opened if it holds cards to choose, otherwise the first that does.
            var chosen = holding.Where(wanted.Contains).Select(p => (PlayerId?)p).FirstOrDefault();
            wanted.Clear();
            if (chosen != null) wanted.Add(chosen.Value);
            else if (holding.Count > 0) wanted.Add(holding[0]);
            return wanted;
        }

        /// <summary>Opens the drawers that should be open and closes the others, animated unless this is a redraw of the whole screen.</summary>
        private void ShowCommPodDrawers(ScreenModel screen, bool animate)
        {
            var wanted = CommPodsToShow(screen);
            foreach (var player in _shownCommPods.Where(p => !wanted.Contains(p)).ToList()) CloseCommPod(player, animate);
            foreach (var table in screen.Opponents.Where(t => wanted.Contains(t.Player) && !_shownCommPods.Contains(t.Player)))
            {
                _shownCommPods.Add(table.Player);
                if (!_commPodOpenOrder.Contains(table.Player)) _commPodOpenOrder.Add(table.Player);
                OpenCommPod(screen, table, animate);
            }
            LightTargetPods(screen);
        }

        /// <summary>
        /// While a play chooses cards on an opponent's Table, the Comm Pods holding them are lit and the others dim; once one is
        /// zoomed, every other Comm Pod dims, so the zoomed Table stands out.
        /// </summary>
        private void LightTargetPods(ScreenModel screen)
        {
            if (screen == null || !Targeting(screen)) return;
            foreach (var table in screen.Opponents)
            {
                if (!_commPods.TryGetValue(table.Player, out var pod) || pod == null) continue;
                var lit = HoldsTargets(screen, table) && (_targetZoom == null || _targetZoom == table.Player);
                var group = pod.TryGetComponent<CanvasGroup>(out var existing) ? existing : lit ? null : pod.gameObject.AddComponent<CanvasGroup>();
                if (group != null) group.alpha = lit ? 1f : DimmedAlpha;
            }
        }

        private void CloseCommPod(PlayerId player, bool animate)
        {
            _shownCommPods.Remove(player);
            _commPodOpenOrder.Remove(player);
            if (_targetZoom == player) _targetZoom = null;
            LightTargetPods(_screen);
            if (!_commPodDrawers.TryGetValue(player, out var drawer)) return;
            _commPodDrawers.Remove(player);
            if (drawer == null) return;
            // The zoomed Table's cards go back to the pool instead of being destroyed with the drawer.
            _pool.ParkWithin(drawer, null, ForgetParked);
            var group = drawer.gameObject.TryGetComponent<CanvasGroup>(out var existing) ? existing : drawer.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            if (!animate || ReduceMotion)
            {
                Destroy(drawer.gameObject);
                return;
            }
            Tween.Alpha(group, 0f, CommPodCloseDuration, useUnscaledTime: true).OnComplete(drawer.gameObject, d => { if (d != null) Destroy(d); }, warnIfTargetDestroyed: false);
        }

        /// <summary>The drawer of an opened Comm Pod below the row of Comm Pods: the opponent's Table card by card, then their Vault.</summary>
        private void OpenCommPod(ScreenModel screen, OpponentTable table, bool animate)
        {
            var player = table.Player;
            var commPod = _commPods[player];
            var spectating = screen.IsSpectatorView;
            var headerHeight = spectating ? DrawerSpectatorHeaderHeight : DrawerHeaderHeight;
            // A zoomed Comm Pod shows its Holo Floor at full card size, as wide as the cards need.
            var confirmingTarget = screen.CanConfirm && screen.SelectedCard is int selected
                && screen.Hand.Any(card => card.InstanceId == selected
                    && (card.Definition.ActionType == ActionType.PlanetSwap || card.Definition.ActionType == ActionType.SpySatellite))
                && HoldsPicked(screen, table);
            var zoomed = (Targeting(screen) || confirmingTarget) && !spectating && table.Floor.Count > 0;
            var zoomScale = zoomed ? ZoomScaleFor(table, OneCommPodAtATime ? commPodsArea.rect.width : commPodDrawersArea.rect.width) : 0f;
            var tableHeight = zoomed ? ZoomTableHeight(table, zoomScale) : DrawerTableHeight;
            var vaultTop = headerHeight + tableHeight + 8f;
            var height = vaultTop + 24f + (table.VaultCards.Count > 0 ? MiniatureCardHeight + 16f : 8f);

            var rowLeft = TopLeftIn(commPodDrawersArea, commPodsArea);
            var zoomWidth = zoomed ? 2f * ZoomPadding + table.Floor.Count * CardWidth * zoomScale + (table.Floor.Count - 1) * ZoomGap : 0f;
            var width = OneCommPodAtATime ? commPodsArea.rect.width
                : Mathf.Min(Mathf.Max(commPod.rect.width, DrawerMinWidth, zoomWidth), commPodDrawersArea.rect.width);
            var x = OneCommPodAtATime ? rowLeft.x
                : Mathf.Clamp(TopLeftIn(commPodDrawersArea, commPod).x + (commPod.rect.width - width) / 2f, 0f, commPodDrawersArea.rect.width - width);
            var y = rowLeft.y + commPodsArea.rect.height + 4f;

            var drawer = _style.Panel($"{screen.NameOf(player)} drawer", commPodDrawersArea, catchesClicks: true, opaque: true);
            Glow(drawer.gameObject);
            Ui.Place(drawer.rectTransform, x, y, width, height);
            _commPodDrawers[player] = drawer.rectTransform;

            var title = _style.Heading("Title", drawer.transform, $"{screen.NameOf(player)}'s Table".ToUpperInvariant(), Tokens.Type.Label);
            Ui.Place(title.rectTransform, 16f, 6f, (spectating ? width * OpenHandLeft - 24f : width - DrawerCloseWidth - 40f), 30f);
            if (spectating) ShowOpenHand(drawer.rectTransform, screen.Hands[player], width);
            var close = Plain("CLOSE", () => ToggleCommPod(player), DrawerCloseWidth);
            close.transform.SetParent(drawer.transform, false);
            Ui.Place((RectTransform)close.transform, width - DrawerCloseWidth - 12f, spectating ? vaultTop - 4f : 4f, DrawerCloseWidth, 36f);

            if (table.Floor.Count == 0)
            {
                var none = _style.Body("No Planets", drawer.transform, "No Planets yet", Tokens.Type.Caption, TextAlignmentOptions.Left, Tokens.Colors.TextMuted);
                Ui.Place(none.rectTransform, 16f, headerHeight + 8f, width - 32f, 28f);
            }
            else if (zoomed) ShowZoomedTable(screen, table, drawer.rectTransform, headerHeight, width, tableHeight, zoomScale, confirmingTarget);
            else ShowOpponentTable(screen, table, drawer.rectTransform, headerHeight, width, DrawerTableHeight);
            ShowCommPodVault(screen, table, drawer.rectTransform, vaultTop, width);

            if (!animate || ReduceMotion) return;
            var group = drawer.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            // A zoomed Comm Pod grows down from the pod to full card size; its pivot is the top edge.
            var zooming = Targeting(screen);
            var duration = zooming ? CommPodZoomDuration : CommPodOpenDuration;
            drawer.rectTransform.localScale = new Vector3(1f, zooming ? ZoomStartScale : 0.92f, 1f);
            Sequence.Create(useUnscaledTime: true)
                .Group(Tween.Alpha(group, 1f, duration, Ease.OutCubic))
                .Group(Tween.ScaleY(drawer.rectTransform, 1f, duration, Ease.OutCubic));
        }

        /// <summary>The card scale of a zoomed Table: the Holo Floor's own, smaller only so that its columns fit <paramref name="room"/>, never under <see cref="ZoomMinScale"/> (it scrolls then).</summary>
        private static float ZoomScaleFor(OpponentTable table, float room)
        {
            var columns = table.Floor.Count;
            var fit = (room - 2f * ZoomPadding - (columns - 1) * ZoomGap) / columns / CardWidth;
            return Mathf.Clamp(fit, ZoomMinScale, TableCardScale);
        }

        private static float ZoomStep(int cards, float scale) =>
            OverlapStep(TableCardStep, ZoomMaxTableHeight - ZoomPadding - DrawerCardTop - CardHeight * scale, cards, scale);

        private static float ZoomTableHeight(OpponentTable table, float scale)
        {
            var tallest = table.Floor.Max(c => c.Stack.Count);
            return DrawerCardTop + CardHeight * scale + Mathf.Max(0, tallest - 1) * ZoomStep(tallest, scale) + ZoomPadding;
        }

        /// <summary>
        /// The opponent's Holo Floor at full card size in a zoomed Comm Pod: a column of cards for every Planet Group, the cards to
        /// choose in the play being made lit and the others dimmed; clicking a card does what clicking it does. Wide Tables scroll sideways.
        /// </summary>
        private void ShowZoomedTable(ScreenModel screen, OpponentTable table, RectTransform panel, float viewportTop, float width, float height, float scale, bool revealPickedGroup)
        {
            var columns = table.Floor;
            var cardWidth = CardWidth * scale;
            var contentWidth = 2f * ZoomPadding + columns.Count * cardWidth + (columns.Count - 1) * ZoomGap;
            var content = ScrollableTable(panel, viewportTop, width, height, contentWidth);
            var left = Mathf.Max(0f, (width - contentWidth) / 2f);
            for (var i = 0; i < columns.Count; i++)
            {
                var column = columns[i];
                var x = left + ZoomPadding + i * (cardWidth + ZoomGap);
                var cards = column.Stack;
                if (revealPickedGroup && contentWidth > width && cards.Any(card => screen.TargetedCards.Contains(card.InstanceId)))
                {
                    var scroll = content.parent.GetComponent<ScrollRect>();
                    scroll.horizontalNormalizedPosition = Mathf.Clamp01((x + cardWidth / 2f - width / 2f) / (contentWidth - width));
                }
                var step = ZoomStep(cards.Count, scale);
                if (column.IsUnassigned) MiniCaption(content, "Unassigned", Tokens.Colors.TextMuted, x, 0f, cardWidth);
                else ShowGroupHeader(content, column, x + cardWidth / 2f, DrawerGroupHeaderTop);
                if (!column.IsUnassigned && column.IsComplete)
                {
                    var frame = Ui.Panel("Complete", content, Tokens.Colors.Accent, roundedSprite);
                    frame.raycastTarget = false;
                    Ui.Place(frame.rectTransform, x - 3f, DrawerCardTop - 3f, cardWidth + 6f, CardHeight * scale + (cards.Count - 1) * step + 6f);
                }
                for (var c = 0; c < cards.Count; c++)
                {
                    var card = cards[c];
                    var placement = column.IsUnassigned ? CardPlacement.Unassigned : CardPlacement.In(column.Group, card);
                    var view = AddCard(content, card, x, DrawerCardTop + c * step, scale, ClickFor(screen, card), placement, plateOnTop: true);
                    if (screen.TargetedCards.Contains(card.InstanceId)) Highlight(view.gameObject, 8f, CardPalette.Action);
                    else if (screen.HighlightedCards.Contains(card.InstanceId)) Highlight(view.gameObject, 8f, Tokens.Colors.Accent);
                    else if (ChoosingCards(screen)) Dim(view.gameObject);
                }
            }
        }

        private RectTransform ScrollableTable(Transform parent, float top, float width, float height, float contentWidth)
        {
            var needsScrollbar = contentWidth > width + 0.01f;
            var viewHeight = needsScrollbar ? height - TableScrollbarHeight : height;
            var content = HorizontalScroll(parent, "Table viewport", 0f, top, width, viewHeight,
                needsScrollbar ? contentWidth : width);
            if (!needsScrollbar) return content;

            var track = Ui.Panel("Table scroll", parent, Tokens.Colors.SurfaceRaised, roundedSprite);
            track.raycastTarget = true;
            Ui.Place(track.rectTransform, ZoomPadding, top + viewHeight, width - 2f * ZoomPadding, TableScrollbarHeight);
            var handle = Ui.Panel("Handle", track.transform, Tokens.Colors.Accent, roundedSprite);
            Ui.Stretch(handle.rectTransform);
            var scrollbar = track.gameObject.AddComponent<Scrollbar>();
            scrollbar.handleRect = handle.rectTransform;
            scrollbar.targetGraphic = handle;
            var scroll = content.parent.GetComponent<ScrollRect>();
            scroll.horizontalScrollbar = scrollbar;
            scroll.scrollSensitivity = TableScrollSensitivity;
            return content;
        }

        /// <summary>The cards of an opponent's Vault in a row, from the highest Cash Value, scrolling sideways when they do not fit.</summary>
        private void ShowCommPodVault(ScreenModel screen, OpponentTable table, RectTransform drawer, float top, float width)
        {
            var label = _style.Body("Vault", drawer, $"VAULT  {Crystals.Format(table.VaultTotal)}", Tokens.Type.Caption, TextAlignmentOptions.Left, Tokens.Colors.TextMuted);
            Ui.Place(label.rectTransform, 16f, top, width - DrawerCloseWidth - 40f, 24f);
            var cards = table.VaultCards;
            if (cards.Count == 0)
            {
                label.text += "  empty";
                return;
            }
            var contentWidth = 2f * MiniPadding + CardWidth * MiniatureScale + (cards.Count - 1) * CommPodVaultStep;
            var content = HorizontalScroll(drawer, "Vault cards", 0f, top + 24f, width, MiniatureCardHeight + 8f, contentWidth);
            for (var c = 0; c < cards.Count; c++)
            {
                var view = AddCard(content, cards[c], MiniPadding + c * CommPodVaultStep, 4f, MiniatureScale, ClickFor(screen, cards[c]));
                var card = (RectTransform)view.transform;
                // Hovering or holding a covered card lifts it into the row's top margin and in front of the next card.
                if (c < cards.Count - 1) card.gameObject.AddComponent<CoveredCardLift>().Init(CommPodVaultLift, () => ReduceMotion);
            }
        }

        /// <summary>A sideways scrolling strip of <paramref name="width"/> by <paramref name="height"/> at (<paramref name="x"/>, <paramref name="y"/>); returns the contents, as wide as <paramref name="contentWidth"/> if that is more.</summary>
        private static RectTransform HorizontalScroll(Transform parent, string name, float x, float y, float width, float height, float contentWidth)
        {
            var image = Ui.Panel(name, parent, Color.clear);
            image.raycastTarget = true;
            var viewport = image.rectTransform;
            viewport.gameObject.AddComponent<RectMask2D>();
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            Ui.Place(viewport, x, y, width, height);
            var content = Ui.Rect("Contents", viewport);
            Ui.Place(content, 0f, 0f, Mathf.Max(width, contentWidth), height);
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = contentWidth > width;
            scroll.vertical = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            return content;
        }

        /// <summary>Where <paramref name="rect"/>'s top-left corner is in <paramref name="area"/>, measured right and down from the area's.</summary>
        private static Vector2 TopLeftIn(RectTransform area, RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            var corner = area.InverseTransformPoint(corners[1]);
            return new Vector2(corner.x - area.rect.xMin, area.rect.yMax - corner.y);
        }
    }
}
