using System;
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
    /// The Comm Pods of <see cref="ScreenRenderer"/>: one commPod per opponent in turn order, closed showing the opponent's
    /// name, Difficulty, hand size, Vault value and a small orbit per Planet Group, and opened into a drawer below the row
    /// with their Table card by card and their Vault. Opening is the viewer's choice and lives here, not in the rules:
    /// commPods open independently, or one at a time (<see cref="OneCommPodAtATime"/>, on a phone). While a play chooses cards on
    /// a Table, the commPods holding them open by themselves. Only what the Player View allows is drawn: no hand cards, except
    /// the open hands of the Spectator View.
    /// </summary>
    public sealed partial class ScreenRenderer
    {
        private const float CommPodMaxWidth = 360f;
        private const float CommPodGap = 16f;
        // Glow, pulse and ring are drawn as multiples of the sphere; the ring is a wide, flat ellipse tilted off level.
        // The always-on soft glow in the seat colour behind the sphere (the commPod's surface); not the cue highlight.
        private const float CommPodSurfaceGlowShare = 2.1f;
        private const float CommPodPulseShare = 2.3f;
        private const float CommPodRingWidthShare = 1.4f;
        private const float CommPodRingHeightShare = 0.8f;
        private const float CommPodRingTilt = -18f;
        private const float SphereSize = 96f;
        private const float CommPodNameTop = SphereSize;
        private const float CommPodNameHeight = 18f;
        private const float CommPodStatsTop = CommPodNameTop + CommPodNameHeight;
        private const float CommPodMiniTop = CommPodStatsTop + 18f;
        private static float CommPodMiniWidth => OrbitNode.SizeOf(OrbitNodeSize.Small).x;
        private const float CommPodMiniGap = 6f;
        // Tilted rings, glow outlines and stars extend beyond the shared node's nominal top edge.
        private const float CommPodMiniTopPadding = 10f;
        private const float CommPodMiniBottomPadding = 2f;
        private static float CommPodMiniHeight => OrbitNode.SizeOf(OrbitNodeSize.Small).y;
        private const float NextWidth = 52f;

        private const float DrawerMinWidth = 460f;
        private const float DrawerHeaderHeight = 38f;
        private const float DrawerSpectatorHeaderHeight = 68f;
        private const float DrawerTableHeight = 176f;
        private const float DrawerCloseWidth = 110f;
        private const float CommPodVaultStep = 40f;
        private const float CommPodOpenDuration = 0.18f;
        private const float CommPodCloseDuration = 0.12f;
        private const float PulseDuration = 0.9f;
        private const float PulseGrow = 1.14f;
        // The accent disc behind the sphere that a cue switches on to light the commPod up; hidden otherwise.
        private const float CommPodLitShare = 1.55f;

        [Header("Comm Pods")]
        [Tooltip("Holds the drawers the Comm Pods open into, over the screen's middle and under the overlay.")]
        [SerializeField] private RectTransform commPodDrawersArea;

        /// <summary>The commPods the viewer opened.</summary>
        private readonly HashSet<PlayerId> _openedCommPods = new HashSet<PlayerId>();

        /// <summary>The commPods whose drawer is open now: the ones the viewer opened and the ones holding cards to choose.</summary>
        private readonly HashSet<PlayerId> _shownCommPods = new HashSet<PlayerId>();
        private readonly HashSet<PlayerId> _activeCommPods = new HashSet<PlayerId>();
        private readonly Dictionary<PlayerId, RectTransform> _commPodDrawers = new Dictionary<PlayerId, RectTransform>();
        private readonly Dictionary<PlayerId, Tween> _commPodPulses = new Dictionary<PlayerId, Tween>();
        private PlayerId? _commPodViewer;

        /// <summary>The glowing sphere inside <paramref name="player"/>'s commPod; null when no commPod is shown.</summary>
        public RectTransform SphereOf(PlayerId player) => CommPodOf(player)?.Find(SphereName) as RectTransform;

        private const string SphereName = "Sphere";

        /// <summary>Whether opening an commPod closes the others (a phone), instead of commPods opening independently.</summary>
        public bool OneCommPodAtATime { get; set; }

        /// <summary>The commPod of <paramref name="player"/>, an opponent of the viewer; null when none is shown.</summary>
        public RectTransform CommPodOf(PlayerId player) => _commPods.TryGetValue(player, out var commPod) && commPod != null ? commPod : null;

        /// <summary>Whether <paramref name="player"/>'s commPod is open (its drawer shows, or is still closing out).</summary>
        public bool IsCommPodOpen(PlayerId player) => _shownCommPods.Contains(player);

        /// <summary>The drawer of an open commPod with the Table and Vault of <paramref name="player"/>; null while it is closed.</summary>
        public RectTransform CommPodDrawerOf(PlayerId player) => _commPodDrawers.TryGetValue(player, out var drawer) && drawer != null ? drawer : null;

        /// <summary>Whether it is <paramref name="player"/>'s turn and their commPod marks it.</summary>
        public bool CommPodIsActive(PlayerId player) => _activeCommPods.Contains(player);

        /// <summary>Whether the active commPod of <paramref name="player"/> is pulsing now; false under Reduce Motion, when it glows steadily.</summary>
        public bool CommPodPulses(PlayerId player) => _commPodPulses.TryGetValue(player, out var pulse) && pulse.isAlive;

        /// <summary>Opens the commPod of <paramref name="player"/> if it is closed and closes it if it is open.</summary>
        public void ToggleCommPod(PlayerId player)
        {
            if (_screen == null || !_commPods.ContainsKey(player)) return;
            if (!_openedCommPods.Remove(player))
            {
                if (OneCommPodAtATime) _openedCommPods.Clear();
                _openedCommPods.Add(player);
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
        /// One commPod per opponent, in the turn order the screen lists them, centred along the top. Clicking an commPod chooses
        /// the player as the target of the play being made when they are one to choose, and opens or closes it otherwise.
        /// An commPod holding cards to choose is highlighted and the others are dimmed.
        /// </summary>
        private void ShowOpponents(ScreenModel screen, PlayerView view)
        {
            Ui.Clear(commPodsArea);
            Ui.Clear(commPodDrawersArea);
            ForgetCommPodDrawers();
            _commPods.Clear();
            if (_commPodViewer != screen.Viewer)
            {
                _openedCommPods.Clear();
                _commPodViewer = screen.Viewer;
            }
            var opponents = screen.Opponents;
            if (opponents.Count == 0) return;

            var areaWidth = commPodsArea.rect.width;
            var width = Mathf.Min(CommPodMaxWidth, (areaWidth - CommPodGap * (opponents.Count - 1)) / opponents.Count);
            var left = (areaWidth - opponents.Count * width - (opponents.Count - 1) * CommPodGap) / 2f;
            var height = commPodsArea.rect.height;
            for (var i = 0; i < opponents.Count; i++)
                ShowCommPod(screen, view, opponents[i], i, left + i * (width + CommPodGap), width, height);
            ShowCommPodDrawers(screen, animate: false);
        }

        private void ShowCommPod(ScreenModel screen, PlayerView view, OpponentTable table, int seat, float x, float width, float height)
        {
            var player = table.Player;
            var body = Ui.Panel(screen.NameOf(player), commPodsArea, Color.clear);
            Ui.Place(body.rectTransform, x, 0f, width, height);
            _commPods[player] = body.rectTransform;
            var holdsTargets = HoldsTargets(screen, table);
            var sphereColour = CommPodColour(player);

            if (table.IsActive) _activeCommPods.Add(player);
            var sphereX = (width - SphereSize) / 2f;
            if (table.IsActive) ShowCommPodPulse(player, body.transform, sphereX, width);
            var lit = Ui.Panel("Lit", body.transform, CardPalette.WithAlpha(Tokens.Colors.Accent, CommPodLitAlpha));
            lit.sprite = Or(commPodSprite, roundedSprite);
            lit.raycastTarget = false;
            lit.enabled = false;
            var litSize = SphereSize * CommPodLitShare;
            Ui.Place(lit.rectTransform, sphereX - (litSize - SphereSize) / 2f, -(litSize - SphereSize) / 2f, litSize, litSize);
            ShowCommPodSurface(body.transform, sphereX, sphereColour);
            var sphere = Ui.Panel(SphereName, body.transform, sphereColour);
            sphere.sprite = Or(commPodSprite, roundedSprite);
            Ui.Place(sphere.rectTransform, sphereX, 0f, SphereSize, SphereSize);
            var initial = Ui.Text("Initial", sphere.transform, headingFont, 36f, Tokens.Colors.Background, TextAlignmentOptions.Center,
                screen.NameOf(player).Substring(0, 1).ToUpperInvariant());
            // Orbitron's line metrics exceed its font size. Leave room for the glyph, not just the nominal point size.
            initial.textWrappingMode = TextWrappingModes.NoWrap;
            initial.overflowMode = TextOverflowModes.Overflow;
            Ui.Place(initial.rectTransform, 0f, 4f, SphereSize, 68f);
            var systems = Ui.Text("Systems", sphere.transform, boldFont, 12f, Tokens.Colors.Text, TextAlignmentOptions.Center,
                $"{table.CompleteSystems}/{CoreInfo.CompleteSystemsToWin}");
            systems.textWrappingMode = TextWrappingModes.NoWrap;
            systems.overflowMode = TextOverflowModes.Overflow;
            Ui.Place(systems.rectTransform, 0f, 72f, SphereSize, 18f);
            RememberCommPodCounter(player, lit, systems, table.CompleteSystems);

            if (screen.SelectablePlayers.Contains(player))
            {
                Highlight(sphere.gameObject, 4f, Tokens.Colors.Accent);
                Clickable(body, () => PlayerChosen?.Invoke(player));
            }
            else
            {
                if (screen.SelectablePlayers.Count > 0 || (ChoosingCards(screen) && !holdsTargets)) Dim(body.gameObject);
                else if (holdsTargets) Highlight(sphere.gameObject, 4f, Tokens.Colors.Accent);
                Clickable(body, () => ToggleCommPod(player));
            }

            ShowCommPodTags(table, body.transform, width);
            ShowCommPodTexts(screen, table, body.transform, width);
            ShowOrbits(table, body.transform, width, height);
        }

        /// <summary>The NEXT tag when they play next, and a pip per play this turn (filled for each left) while it is their turn.</summary>
        private void ShowCommPodTags(OpponentTable table, Transform commPod, float width)
        {
            if (table.IsNext)
            {
                var next = Ui.Panel("Next", commPod, Tokens.Colors.Accent, roundedSprite);
                Ui.Place(next.rectTransform, width - NextWidth, 2f, NextWidth, 22f);
                next.pixelsPerUnitMultiplier = Tokens.Radius.Control;
                var label = Ui.Text("Label", next.transform, boldFont, Tokens.Type.Caption - 4f, Tokens.Colors.Background, TextAlignmentOptions.Center, "NEXT");
                label.characterSpacing = 3f;
                Ui.Stretch(label.rectTransform);
            }
            if (table.PlaysLeft is int left) Pips(commPod, left, 2f, 6f, 10f, 3f);
        }

        /// <summary>Their name and Difficulty under the commPod, then their hand size and Vault value.</summary>
        private void ShowCommPodTexts(ScreenModel screen, OpponentTable table, Transform commPod, float width)
        {
            var player = table.Player;
            var name = _style.Heading("Name", commPod, screen.NameOf(player), Tokens.Type.Label, colour: Tokens.Colors.Text);
            name.fontStyle = FontStyles.UpperCase;
            var difficulty = screen.DifficultyOf(player);
            if (difficulty != null)
                name.text += $"  <size=70%><color=#{ColorUtility.ToHtmlStringRGB(Tokens.Colors.TextMuted)}>{difficulty}</color></size>";
            name.alignment = TextAlignmentOptions.Center;
            name.enableAutoSizing = true;
            name.fontSizeMin = 12f;
            name.fontSizeMax = Tokens.Type.Label;
            name.overflowMode = TextOverflowModes.Overflow;
            Ui.Place(name.rectTransform, 0f, CommPodNameTop, width, CommPodNameHeight);

            string Stats(int vault) => $"Hand {table.HandSize}  Vault {Crystals.Format(vault)}";
            var stats = _style.Body("Stats", commPod, Stats(table.VaultTotal), Tokens.Type.Caption, TextAlignmentOptions.Center, Tokens.Colors.TextMuted);
            stats.enableAutoSizing = true;
            stats.fontSizeMin = 11f;
            stats.fontSizeMax = Tokens.Type.Caption;
            _vaultReadouts[player] = new VaultReadout(stats, Stats, table.VaultTotal);
            Ui.Place(stats.rectTransform, 0f, CommPodStatsTop, width, 18f);
        }

        /// <summary>
        /// A small orbit per Planet Group in the order of their Table, then one for the Unassigned Rogue Planets, scrolling
        /// sideways when they do not fit. Each carries its Planets as dots, how many it holds of how many and its Tax.
        /// </summary>
        private void ShowOrbits(OpponentTable table, Transform commPod, float width, float height)
        {
            var count = table.Groups.Count + (table.UnassignedRoguePlanets.Count > 0 ? 1 : 0);
            if (count == 0) return;
            var contentWidth = count * CommPodMiniWidth + (count - 1) * CommPodMiniGap;
            var viewportHeight = Mathf.Min(CommPodMiniHeight + CommPodMiniTopPadding + CommPodMiniBottomPadding, height - CommPodMiniTop);
            var content = HorizontalScroll(commPod, "Orbits", 0f, CommPodMiniTop, width, viewportHeight, contentWidth);
            var start = (content.rect.width - contentWidth) / 2f;
            var groups = table.Groups.Select(t => t.Group).ToList();
            for (var g = 0; g < table.Groups.Count; g++)
                ShowOrbit(table.Player, table.Groups[g], TableGroup.IndexInSystem(groups, g), content, start + g * (CommPodMiniWidth + CommPodMiniGap));
            if (table.UnassignedRoguePlanets.Count > 0)
                ShowUnassignedOrbit(table.Player, table.UnassignedRoguePlanets.Count, content, start + table.Groups.Count * (CommPodMiniWidth + CommPodMiniGap));
            if (contentWidth > width) ShowCommPodScrollHints(commPod, content, width);
        }

        private void ShowCommPodScrollHints(Transform commPod, RectTransform content, float width)
        {
            var previous = Ui.Text("Previous systems", commPod, boldFont, 20f, Tokens.Colors.Accent, TextAlignmentOptions.Center, "<");
            var next = Ui.Text("More systems", commPod, boldFont, 20f, Tokens.Colors.Accent, TextAlignmentOptions.Center, ">");
            previous.overflowMode = next.overflowMode = TextOverflowModes.Overflow;
            Ui.Place(previous.rectTransform, 0f, CommPodMiniTop + CommPodMiniTopPadding + 4f, 16f, 32f);
            Ui.Place(next.rectTransform, width - 16f, CommPodMiniTop + CommPodMiniTopPadding + 4f, 16f, 32f);
            var scroll = content.GetComponentInParent<ScrollRect>();
            void UpdateHints(Vector2 position)
            {
                var remaining = content.rect.width - scroll.viewport.rect.width;
                var offset = -content.anchoredPosition.x;
                previous.gameObject.SetActive(offset > 1f);
                next.gameObject.SetActive(offset < remaining - 1f);
            }
            scroll.onValueChanged.AddListener(UpdateHints);
            UpdateHints(Vector2.zero);
        }

        private void ShowOrbit(PlayerId owner, TableGroup entry, int zone, Transform parent, float x)
        {
            var group = entry.Group;
            var system = StarSystems.Get(group.System);
            var label = system.Name + (entry.Number != null ? $" #{entry.Number}" : "");
            var data = OrbitNodeData.ForGroup(label, CardPalette.SystemColour(group.System), entry.SystemSize,
                entry.PlanetCount, group.IsComplete, group.SpaceStation != null || group.OrbitalColony != null, Crystals.Format(entry.Tax));
            var root = OrbitNode.Build(parent, NodeStyle, data, OrbitNodeSize.Small, x, CommPodMiniTopPadding);
            ShowFullNodeName(root);
            root.name = system.Name;
            RememberGroupArea(owner, group, root);
            RememberPlanetGroup(owner, group.System, zone, root, group.Cards);
            var tax = OrbitNode.TaxLabel(root);
            RememberTaxLabel(owner, group.System, zone, tax, tax.text);
        }

        private void ShowUnassignedOrbit(PlayerId owner, int count, Transform parent, float x)
        {
            var root = OrbitNode.Build(parent, NodeStyle, OrbitNodeData.ForUnassigned(Tokens.Colors.TextMuted, count),
                OrbitNodeSize.Small, x, CommPodMiniTopPadding);
            ShowFullNodeName(root);
            root.name = "Unassigned";
            RememberPlanetGroup(owner, null, 0, root);
        }

        /// <summary>The shared Small label has tight line metrics; keep its full name visible in the commPod's scroll viewport.</summary>
        private static void ShowFullNodeName(Transform node) =>
            node.Find("System").GetComponent<TMP_Text>().overflowMode = TextOverflowModes.Overflow;

        /// <summary>Separate soft light and a tilted ring leave the sphere's replaceable art and cue target intact.</summary>
        private void ShowCommPodSurface(Transform parent, float sphereX, Color colour)
        {
            var glow = Art("Glow", parent, PaymentSpark, CardPalette.WithAlpha(colour, 0.65f));
            PlaceCommPodDecoration(glow.rectTransform, sphereX, SphereSize * CommPodSurfaceGlowShare, SphereSize * CommPodSurfaceGlowShare);
            var ring = Art("Ring", parent, orbitRingSprite, Color.Lerp(colour, Color.white, 0.3f));
            PlaceCommPodDecoration(ring.rectTransform, sphereX, SphereSize * CommPodRingWidthShare, SphereSize * CommPodRingHeightShare);
            ring.rectTransform.localRotation = Quaternion.Euler(0f, 0f, CommPodRingTilt);
            ring.raycastTarget = false;
        }

        /// <summary>Centres a glow or ring of any size on the sphere, with its pivot in the middle so it can tilt or pulse.</summary>
        private static void PlaceCommPodDecoration(RectTransform decoration, float sphereX, float width, float height)
        {
            Ui.Place(decoration, sphereX - (width - SphereSize) / 2f, (SphereSize - height) / 2f, width, height);
            decoration.pivot = new Vector2(0.5f, 0.5f);
            decoration.anchoredPosition += new Vector2(width / 2f, -height / 2f);
        }

        private Image Art(string name, Transform parent, Sprite sprite, Color colour)
        {
            var image = Ui.Panel(name, parent, colour);
            image.sprite = sprite;
            image.type = Image.Type.Simple;
            if (sprite == null) image.enabled = false;
            return image;
        }

        /// <summary>
        /// The glow behind the sphere of the commPod whose turn it is: it pulses, or under Reduce Motion stays lit without moving.
        /// </summary>
        private void ShowCommPodPulse(PlayerId player, Transform commPod, float sphereX, float width)
        {
            var glow = Art("Pulse", commPod, PaymentSpark, CardPalette.WithAlpha(Tokens.Colors.Accent, 0.65f));
            var size = SphereSize * CommPodPulseShare;
            PlaceCommPodDecoration(glow.rectTransform, sphereX, size, size);
            if (ReduceMotion) return;
            _commPodPulses[player] = Tween.Scale(glow.transform, 1f / PulseGrow, 1f, PulseDuration, Ease.InOutSine, -1, CycleMode.Yoyo, useUnscaledTime: true);
        }

        private static bool HoldsTargets(ScreenModel screen, OpponentTable table) =>
            TableCards(table.Groups.Select(g => g.Group)).Any(c => IsTarget(screen, c.InstanceId));

        /// <summary>The commPods that should be open now: the viewer's choice, and those holding cards to choose in the play being made.</summary>
        private HashSet<PlayerId> CommPodsToShow(ScreenModel screen)
        {
            var wanted = new HashSet<PlayerId>(_openedCommPods.Where(p => _commPods.ContainsKey(p)));
            if (OneCommPodAtATime && wanted.Count > 1)
            {
                // A switch from landscape: keep the first of the open commPods, in turn order.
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
                OpenCommPod(screen, table, animate);
            }
        }

        private void CloseCommPod(PlayerId player, bool animate)
        {
            _shownCommPods.Remove(player);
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

        /// <summary>The drawer of an opened commPod below the row of commPods: the opponent's Table card by card, then their Vault.</summary>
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
