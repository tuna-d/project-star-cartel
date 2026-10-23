using System;
using System.Collections.Generic;
using System.Linq;
using PrimeTween;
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
    /// name, avatar arcs, hand size, Vault value and a mini card or chip per Planet Group, and opened into a drawer below the row
    /// with their Table card by card and their Vault. Opening is the viewer's choice and lives here, not in the rules:
    /// Comm Pods open independently, or one at a time (<see cref="OneCommPodAtATime"/>, on a phone). While a play chooses cards on
    /// a Table, the Comm Pods holding them open by themselves. Only what the Player View allows is drawn: no hand cards, except
    /// the open hands of the Spectator View.
    /// </summary>
    public sealed partial class ScreenRenderer
    {
        private const float CommPodMaxWidth = 360f;
        private const float CommPodGap = 16f;
        private const float AvatarSize = 64f;
        private const float NextWidth = 52f;
        private const float MatchPointWidth = 104f;
        private const float TagNameGap = 6f;

        private const float DrawerMinWidth = 460f;
        private const float DrawerHeaderHeight = 38f;
        private const float DrawerSpectatorHeaderHeight = 68f;
        private const float DrawerTableHeight = 176f;
        private const float DrawerCloseWidth = 110f;
        private const float CommPodVaultStep = 40f;
        private const float CommPodOpenDuration = 0.18f;
        private const float CommPodCloseDuration = 0.12f;
        private const float PulseDuration = 0.9f;

        [Header("Comm Pods")]
        [Tooltip("Holds the drawers the Comm Pods open into, over the screen's middle and under the overlay.")]
        [SerializeField] private RectTransform commPodDrawersArea;

        /// <summary>The Comm Pods the viewer opened.</summary>
        private readonly HashSet<PlayerId> _openedCommPods = new HashSet<PlayerId>();

        /// <summary>The Comm Pods whose drawer is open now: the ones the viewer opened and the ones holding cards to choose.</summary>
        private readonly HashSet<PlayerId> _shownCommPods = new HashSet<PlayerId>();
        private readonly HashSet<PlayerId> _activeCommPods = new HashSet<PlayerId>();
        private readonly Dictionary<PlayerId, RectTransform> _commPodDrawers = new Dictionary<PlayerId, RectTransform>();
        private readonly Dictionary<PlayerId, Tween> _commPodPulses = new Dictionary<PlayerId, Tween>();
        private PlayerId? _commPodViewer;
        private readonly List<PlayerId> _commPodOpenOrder = new List<PlayerId>();
        private readonly HashSet<PlayerId> _foldedCommPods = new HashSet<PlayerId>();
        private readonly HashSet<PlayerId> _glowedFolds = new HashSet<PlayerId>();

        /// <summary>
        /// Closes the newest open drawer before the back action cancels or opens Pause. A drawer holding cards the play being
        /// made chooses stays open; returns false when no other drawer is open.
        /// </summary>
        public bool CloseNewestCommPodDrawer()
        {
            var newest = _commPodOpenOrder.Where(p => _shownCommPods.Contains(p) && !HoldsChoice(p)).Select(p => (PlayerId?)p).LastOrDefault();
            if (newest == null) return false;
            _openedCommPods.Remove(newest.Value);
            CloseCommPod(newest.Value, true);
            return true;
        }

        /// <summary>
        /// A click on empty space closes the open drawers, except those holding cards the play being made chooses; cards,
        /// controls and drawers keep them open.
        /// </summary>
        public void CloseCommPodDrawersOutside(Vector2 position)
        {
            if (!_shownCommPods.Any(p => !HoldsChoice(p)) || EventSystem.current == null || zoom.IsOpen) return;
            _pointerHits.Clear();
            EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = position }, _pointerHits);
            if (_pointerHits.Count > 0)
            {
                var hit = _pointerHits[0].gameObject.transform;
                if (IsInCommPodDrawer(hit) || hit.GetComponentInParent<Selectable>() != null
                    || hit.GetComponentInParent<CardPointer>() != null || hit.GetComponentInParent<CardDrag>() != null
                    || _commPods.Values.Any(p => hit.IsChildOf(p))) return;
            }
            foreach (var player in _shownCommPods.Where(p => !HoldsChoice(p)).ToArray())
            {
                _openedCommPods.Remove(player);
                CloseCommPod(player, true);
            }
        }

        /// <summary>Whether <paramref name="player"/>'s Table holds cards the play being made chooses; their drawer stays open until the choice ends.</summary>
        private bool HoldsChoice(PlayerId player) =>
            _screen != null && ChoosingCards(_screen) && _screen.ChoiceSide != CardChoiceSide.Own
            && _screen.Opponents.Any(t => t.Player == player && HoldsTargets(_screen, t));

        /// <summary>The letter avatar inside <paramref name="player"/>'s Comm Pod; null when no Comm Pod is shown.</summary>
        public RectTransform AvatarOf(PlayerId player) => CommPodOf(player)?.Find(AvatarName) as RectTransform;

        private const string AvatarName = "Avatar";
        private const string FoldGlowName = "Fold glow";

        /// <summary>Whether opening a Comm Pod closes the others (a phone), instead of Comm Pods opening independently.</summary>
        public bool OneCommPodAtATime { get; set; }

        /// <summary>The Comm Pod of <paramref name="player"/>, an opponent of the viewer; null when none is shown.</summary>
        public RectTransform CommPodOf(PlayerId player) => _commPods.TryGetValue(player, out var commPod) && commPod != null ? commPod : null;

        /// <summary>Whether <paramref name="player"/>'s Comm Pod is open (its drawer shows, or is still closing out).</summary>
        public bool IsCommPodOpen(PlayerId player) => _shownCommPods.Contains(player);

        /// <summary>The drawer of an open Comm Pod with the Table and Vault of <paramref name="player"/>; null while it is closed.</summary>
        public RectTransform CommPodDrawerOf(PlayerId player) => _commPodDrawers.TryGetValue(player, out var drawer) && drawer != null ? drawer : null;

        /// <summary>Whether it is <paramref name="player"/>'s turn and their Comm Pod marks it.</summary>
        public bool CommPodIsActive(PlayerId player) => _activeCommPods.Contains(player);

        /// <summary>Whether the active Comm Pod of <paramref name="player"/> is pulsing now; false under Reduce Motion, when it glows steadily.</summary>
        public bool CommPodPulses(PlayerId player) => _commPodPulses.TryGetValue(player, out var pulse) && pulse.isAlive;

        /// <summary>Opens the Comm Pod of <paramref name="player"/> if it is closed and closes it if it is open.</summary>
        public void ToggleCommPod(PlayerId player)
        {
            if (_screen == null || !_commPods.ContainsKey(player)) return;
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
            _commPodPulses.Clear();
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
            Ui.Clear(commPodsArea);
            Ui.Clear(commPodDrawersArea);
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
            Ui.Place(body.rectTransform, x, 0f, width, height);
            _commPods[player] = body.rectTransform;
            var colour = CommPodColour(player);
            var portrait = OneCommPodAtATime;
            var pillWidth = Mathf.Min(width - 8f, 252f);
            var pillX = (width - pillWidth) / 2f;
            var avatarX = portrait ? (width - AvatarSize) / 2f : pillX + 2f;
            if (!portrait)
            {
                var pill = Ui.Panel("Pill", body.transform, Tokens.Colors.Surface, roundedSprite);
                Ui.Place(pill.rectTransform, pillX, 0f, pillWidth, AvatarSize);
                var outline = pill.gameObject.AddComponent<Outline>();
                outline.effectColor = CardPalette.WithAlpha(colour, 0.7f);
                outline.effectDistance = Vector2.one;
                pill.raycastTarget = false;
            }
            var lit = Art("Lit", body.transform, PaymentSpark, CardPalette.WithAlpha(colour, CommPodLitAlpha));
            Ui.Place(lit.rectTransform, pillX - 8f, -8f, pillWidth + 16f, AvatarSize + 16f);
            lit.enabled = false;
            if (table.IsActive)
            {
                _activeCommPods.Add(player);
                var pulse = Art("Pulse", body.transform, PaymentSpark, CardPalette.WithAlpha(colour, 0.55f));
                Ui.Place(pulse.rectTransform, pillX - 8f, -8f, pillWidth + 16f, AvatarSize + 16f);
                pulse.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                pulse.rectTransform.anchoredPosition += new Vector2((pillWidth + 16f) / 2f, -(AvatarSize + 16f) / 2f);
                if (!ReduceMotion)
                    _commPodPulses[player] = Tween.Scale(pulse.transform, 1f, 1.08f, PulseDuration, Ease.InOutSine, -1, CycleMode.Yoyo, useUnscaledTime: true);
            }
            // A folded drawer's pod glows once, as the drawer folds into it; Reduce Motion leaves the glow out.
            if (screen.ChoiceSide == CardChoiceSide.Own && _foldedCommPods.Contains(player) && _glowedFolds.Add(player) && !ReduceMotion)
            {
                var fold = Art(FoldGlowName, body.transform, PaymentSpark, CardPalette.WithAlpha(Tokens.Colors.Accent, 0.65f));
                Ui.Place(fold.rectTransform, pillX - 8f, -8f, pillWidth + 16f, AvatarSize + 16f);
                fold.raycastTarget = false;
                Tween.Alpha(fold, 0f, 0.6f, useUnscaledTime: true);
            }
            var avatar = Ui.Panel(AvatarName, body.transform, Color.Lerp(Tokens.Colors.Surface, colour, 0.45f), planetDotSprite);
            Ui.Place(avatar.rectTransform, avatarX, 0f, AvatarSize, AvatarSize);
            var initial = Ui.Text("Initial", avatar.transform, headingFont, 28f, Tokens.Colors.Text, TextAlignmentOptions.Center,
                screen.NameOf(player).Substring(0, 1).ToUpperInvariant());
            Ui.Stretch(initial.rectTransform);
            initial.overflowMode = TextOverflowModes.Overflow;
            var arcs = new Image[CoreInfo.CompleteSystemsToWin];
            for (var i = 0; i < arcs.Length; i++)
            {
                var arc = Ui.Panel($"Complete System {i + 1}", avatar.transform,
                    i < table.CompleteSystems ? Tokens.Colors.Accent : Tokens.Colors.TextMuted, orbitRingSprite);
                Ui.Stretch(arc.rectTransform);
                arc.type = Image.Type.Filled;
                arc.fillMethod = Image.FillMethod.Radial360;
                arc.fillOrigin = (int)Image.Origin360.Top;
                arc.fillAmount = 0.30f;
                arc.rectTransform.localRotation = Quaternion.Euler(0, 0, -120f * i);
                arc.raycastTarget = false;
                arcs[i] = arc;
            }
            // Playback owns when the arcs advance; keep its counter beside the avatar without drawing a second counter.
            var systems = Ui.Text("Systems", avatar.transform, boldFont, 12f, Color.clear, TextAlignmentOptions.Center,
                $"{table.CompleteSystems}/{CoreInfo.CompleteSystemsToWin}");
            systems.enabled = false;
            RememberCommPodCounter(player, lit, systems, table.CompleteSystems, arcs);
            var name = _style.Heading("Name", body.transform, screen.NameOf(player), portrait ? 16f : 20f, colour: Tokens.Colors.Text);
            name.fontStyle = FontStyles.UpperCase;
            name.enableAutoSizing = true;
            name.fontSizeMin = 10f;
            name.overflowMode = TextOverflowModes.Ellipsis;
            name.textWrappingMode = TextWrappingModes.NoWrap;
            name.alignment = portrait ? TextAlignmentOptions.Center : TextAlignmentOptions.Left;
            var tagWidth = table.IsMatchPoint ? MatchPointWidth + TagNameGap : table.IsNext ? NextWidth + TagNameGap : 0f;
            Ui.Place(name.rectTransform, portrait ? 0f : pillX + 76f, portrait ? 66f : 7f, portrait ? width : pillWidth - 84f - tagWidth, 24f);
            string Stats(int vault) => $"Vault {Crystals.Format(vault)}";
            var stats = _style.Body("Vault", body.transform, Stats(table.VaultTotal), portrait ? 13f : 16f,
                portrait ? TextAlignmentOptions.Center : TextAlignmentOptions.Left, Tokens.Colors.TextMuted);
            Ui.Place(stats.rectTransform, portrait ? 0f : pillX + 76f, portrait ? 110f : 34f, portrait ? width : pillWidth - 84f, 20f);
            _vaultReadouts[player] = new VaultReadout(stats, Stats, table.VaultTotal);
            if (portrait)
            {
                var icon = Ui.Panel("Hand icon", body.transform, Tokens.Colors.Accent, roundedSprite);
                Ui.Place(icon.rectTransform, width / 2f - 24f, 94f, 10f, 14f);
                var hand = Ui.Text("Hand size", body.transform, bodyFont, 14f, Tokens.Colors.Text, TextAlignmentOptions.Left, table.HandSize.ToString());
                Ui.Place(hand.rectTransform, width / 2f - 10f, 90f, 40f, 20f);
            }
            else ShowHandBacks(table.HandSize, body.transform, width);
            ShowCommPodTags(table, body.transform, width, portrait);
            ShowCommPodSystems(table, body.transform, width, portrait);
            var holdsTargets = HoldsTargets(screen, table);
            if (screen.SelectablePlayers.Contains(player))
            {
                Highlight(avatar.gameObject, 4f, Tokens.Colors.Accent);
                Clickable(body, () => PlayerChosen?.Invoke(player));
            }
            else
            {
                if (screen.SelectablePlayers.Count > 0 || (screen.ChoiceSide == CardChoiceSide.Opponent && !holdsTargets)) Dim(body.gameObject);
                else if (holdsTargets) Highlight(avatar.gameObject, 4f, Tokens.Colors.Accent);
                Clickable(body, () => ToggleCommPod(player));
            }
        }

        private void ShowCommPodTags(OpponentTable table, Transform parent, float width, bool portrait)
        {
            if (!table.IsNext && !table.IsMatchPoint) return;
            var tagWidth = table.IsMatchPoint ? MatchPointWidth : NextWidth;
            var tag = Ui.Panel(table.IsMatchPoint ? "Match Point" : "Next", parent,
                table.IsMatchPoint ? CardPalette.Attack : Tokens.Colors.Accent, roundedSprite);
            var pillWidth = Mathf.Min(width - 8f, 252f);
            Ui.Place(tag.rectTransform, portrait ? (width - tagWidth) / 2f : (width + pillWidth) / 2f - tagWidth - 6f,
                portrait ? 194f : 10f, tagWidth, 16f);
            var text = Ui.Text("Label", tag.transform, boldFont, 11f, Tokens.Colors.Background, TextAlignmentOptions.Center,
                table.IsMatchPoint ? "MATCH POINT" : "NEXT");
            Ui.Stretch(text.rectTransform);
            if (!table.IsMatchPoint) return;
            var opacity = tag.gameObject.AddComponent<CanvasGroup>();
            if (!ReduceMotion)
                Tween.Alpha(opacity, 1f, 0.45f, PulseDuration, Ease.InOutSine, cycles: -1, cycleMode: CycleMode.Yoyo, useUnscaledTime: true);
        }

        private void ShowHandBacks(int count, Transform parent, float width)
        {
            var shown = Mathf.Min(count, 7);
            const float cardWidth = 28f, gap = 5f;
            var total = shown * (cardWidth + gap) - gap + (count > shown ? 34f : 0f);
            var left = (width - total) / 2f;
            for (var i = 0; i < shown; i++)
            {
                var back = Ui.Panel("Card back", parent, Color.white);
                back.sprite = Surfaces.CardBack;
                back.raycastTarget = false;
                Ui.Place(back.rectTransform, left + i * (cardWidth + gap), 72f, cardWidth, 38f);
            }
            if (count <= shown) return;
            var more = Ui.Text("More cards", parent, boldFont, 16f, Tokens.Colors.Text, TextAlignmentOptions.Center, $"+{count - shown}");
            Ui.Place(more.rectTransform, left + shown * (cardWidth + gap), 72f, 34f, 38f);
        }

        private void ShowCommPodSystems(OpponentTable table, Transform parent, float width, bool portrait)
        {
            var rogueOnly = table.Groups.Count == 0 && table.UnassignedRoguePlanets.Count > 0;
            if (!portrait)
            {
                var label = Ui.Text("Systems label", parent, headingFont, 12f, Tokens.Colors.Accent, TextAlignmentOptions.Center, "SYSTEMS");
                Ui.Place(label.rectTransform, 0f, 112f, width, 18f);
            }
            if (table.Groups.Count == 0)
            {
                var none = Ui.Text("No systems", parent, bodyFont, portrait ? 11f : 16f, Tokens.Colors.TextMuted,
                    TextAlignmentOptions.Center, "No systems yet");
                Ui.Place(none.rectTransform, 0f, rogueOnly ? 132f : 136f, width, rogueOnly ? 20f : 24f);
            }
            var count = table.Groups.Count + (table.UnassignedRoguePlanets.Count > 0 ? 1 : 0);
            if (count == 0) return;
            var cardWidth = portrait ? 32f : 58f;
            var cardHeight = portrait ? (rogueOnly ? 32f : 52f) : (rogueOnly ? 48f : 76f);
            const float gap = 8f;
            var contentWidth = count * (cardWidth + gap) - gap + 8f;
            var content = HorizontalScroll(parent, "Systems row", 0f, rogueOnly ? 154f : 132f, width, cardHeight + 8f, contentWidth);
            var start = (content.rect.width - (contentWidth - 8f)) / 2f;
            var groups = table.Groups.Select(t => t.Group).ToList();
            for (var i = 0; i < table.Groups.Count; i++)
            {
                var entry = table.Groups[i];
                var group = entry.Group;
                var colour = CardPalette.SystemColour(group.System);
                var root = Ui.Panel(StarSystems.Get(group.System).Name, content, Color.Lerp(Tokens.Colors.Surface, colour, 0.15f), roundedSprite);
                Ui.Place(root.rectTransform, start + i * (cardWidth + gap), 4f, cardWidth, cardHeight);
                if (group.IsComplete) Glow(root.gameObject);
                var art = Art("System colour", root.transform, planetDotSprite, colour);
                Ui.Place(art.rectTransform, portrait ? 7f : 17f, 5f, portrait ? 18f : 24f, portrait ? 18f : 24f);
                var tax = Ui.Rect("Tax", root.transform);
                Ui.Place(tax, 0f, portrait ? 30f : 0f, cardWidth, 18f);
                var amount = Ui.Text("Amount", tax, boldFont, portrait ? 11f : 10f, portrait ? Tokens.Colors.Text : Tokens.Colors.Accent,
                    TextAlignmentOptions.Center, Crystals.Format(entry.Tax));
                Ui.Stretch(amount.rectTransform);
                if (!portrait)
                {
                    var name = Ui.Text("System", root.transform, headingFont, 8f, colour, TextAlignmentOptions.Center, StarSystems.Get(group.System).Name.ToUpperInvariant());
                    Ui.Place(name.rectTransform, 1f, 32f, cardWidth - 2f, 20f);
                    name.enableAutoSizing = true;
                    name.fontSizeMin = 5f;
                    name.fontSizeMax = 8f;
                    for (var dot = 0; dot < entry.SystemSize; dot++)
                    {
                        var held = dot < entry.PlanetCount;
                        var planet = Art(held ? "Planet" : "Empty", root.transform, held ? planetDotSprite : planetRingSprite, colour);
                        Ui.Place(planet.rectTransform, (cardWidth - entry.SystemSize * 8f) / 2f + dot * 8f, 62f, 6f, 6f);
                    }
                }
                if (group.IsComplete)
                {
                    var star = Art("Star", root.transform, nodeStarSprite, Tokens.Colors.Accent);
                    Ui.Place(star.rectTransform, cardWidth - 12f, -2f, 14f, 14f);
                }
                RememberGroupArea(table.Player, group, root.rectTransform);
                var zone = TableGroup.IndexInSystem(groups, i);
                RememberPlanetGroup(table.Player, group.System, zone, root.rectTransform, group.Cards);
                RememberTaxLabel(table.Player, group.System, zone, amount, amount.text);
            }
            if (table.UnassignedRoguePlanets.Count > 0)
            {
                var rogue = Ui.Panel("Unassigned", content, Tokens.Colors.Surface, roundedSprite);
                Ui.Place(rogue.rectTransform, start + table.Groups.Count * (cardWidth + gap), 4f, cardWidth, cardHeight);
                var countLabel = Ui.Text("Held", rogue.transform, bodyFont, 12f, Tokens.Colors.TextMuted, TextAlignmentOptions.Center,
                    $"{table.UnassignedRoguePlanets.Count} Rogue");
                Ui.Stretch(countLabel.rectTransform);
                RememberPlanetGroup(table.Player, null, 0, rogue.rectTransform);
            }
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
            TableCards(table.Groups.Select(g => g.Group)).Any(c => IsTarget(screen, c.InstanceId));

        /// <summary>The Comm Pods that should be open now: the viewer's choice, and those holding cards to choose in the play being made.</summary>
        private HashSet<PlayerId> CommPodsToShow(ScreenModel screen)
        {
            if (screen.ChoiceSide == CardChoiceSide.Own) return new HashSet<PlayerId>();
            var wanted = new HashSet<PlayerId>(_openedCommPods.Where(p => _commPods.ContainsKey(p)));
            if (OneCommPodAtATime && wanted.Count > 1)
            {
                // A switch from landscape: keep the first of the open Comm Pods, in turn order.
                var first = screen.Opponents.First(t => wanted.Contains(t.Player)).Player;
                _openedCommPods.IntersectWith(new[] { first });
                wanted.IntersectWith(new[] { first });
            }
            if (!ChoosingCards(screen)) return wanted;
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
        }

        private void CloseCommPod(PlayerId player, bool animate)
        {
            _shownCommPods.Remove(player);
            _commPodOpenOrder.Remove(player);
            if (!_commPodDrawers.TryGetValue(player, out var drawer)) return;
            _commPodDrawers.Remove(player);
            if (drawer == null) return;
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
            var vaultTop = headerHeight + DrawerTableHeight + 8f;
            var height = vaultTop + 24f + MiniCardHeight + 16f;

            var rowLeft = TopLeftIn(commPodDrawersArea, commPodsArea);
            var width = OneCommPodAtATime ? commPodsArea.rect.width
                : Mathf.Min(Mathf.Max(commPod.rect.width, DrawerMinWidth), commPodDrawersArea.rect.width);
            var x = OneCommPodAtATime ? rowLeft.x
                : Mathf.Clamp(TopLeftIn(commPodDrawersArea, commPod).x + (commPod.rect.width - width) / 2f, 0f, commPodDrawersArea.rect.width - width);
            var y = rowLeft.y + commPodsArea.rect.height + 4f;

            var drawer = _style.Panel($"{screen.NameOf(player)} drawer", commPodDrawersArea, catchesClicks: true);
            Glow(drawer.gameObject);
            Ui.Place(drawer.rectTransform, x, y, width, height);
            _commPodDrawers[player] = drawer.rectTransform;

            var title = _style.Heading("Title", drawer.transform, $"{screen.NameOf(player)}'s Table".ToUpperInvariant(), Tokens.Type.Label);
            Ui.Place(title.rectTransform, 16f, 6f, (spectating ? width * OpenHandLeft - 24f : width - DrawerCloseWidth - 40f), 30f);
            if (spectating) ShowOpenHand(drawer.rectTransform, screen.Hands[player], width);
            var close = Plain("CLOSE", () => ToggleCommPod(player), DrawerCloseWidth);
            close.transform.SetParent(drawer.transform, false);
            Ui.Place((RectTransform)close.transform, width - DrawerCloseWidth - 12f, spectating ? vaultTop - 4f : 4f, DrawerCloseWidth, 36f);

            if (table.Groups.Count + (table.UnassignedRoguePlanets.Count > 0 ? 1 : 0) == 0)
            {
                var none = _style.Body("No Planets", drawer.transform, "No Planets yet", Tokens.Type.Caption, TextAlignmentOptions.Left, Tokens.Colors.TextMuted);
                Ui.Place(none.rectTransform, 16f, headerHeight + 8f, width - 32f, 28f);
            }
            else ShowOpponentTable(screen, table, drawer.rectTransform, headerHeight, width, DrawerTableHeight);
            ShowCommPodVault(screen, table, drawer.rectTransform, vaultTop, width);

            if (!animate || ReduceMotion) return;
            var group = drawer.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            drawer.rectTransform.localScale = new Vector3(1f, 0.92f, 1f);
            Sequence.Create(useUnscaledTime: true)
                .Group(Tween.Alpha(group, 1f, CommPodOpenDuration, Ease.OutCubic))
                .Group(Tween.ScaleY(drawer.rectTransform, 1f, CommPodOpenDuration, Ease.OutCubic));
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
            var contentWidth = 2f * MiniPadding + MiniCardWidth + (cards.Count - 1) * CommPodVaultStep;
            var content = HorizontalScroll(drawer, "Vault cards", 0f, top + 24f, width, MiniCardHeight + 8f, contentWidth);
            for (var c = 0; c < cards.Count; c++)
            {
                var card = MiniCard(content, cards[c], default, ClickFor(screen, cards[c]));
                Ui.Place(card, MiniPadding + c * CommPodVaultStep, 4f, MiniCardWidth, MiniCardHeight);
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
