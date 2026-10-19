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
    /// The Player Orbs of <see cref="ScreenRenderer"/>: one orb per opponent in turn order, closed showing the opponent's
    /// name, Difficulty, hand size, Vault value and a small orbit per Planet Group, and opened into a drawer below the row
    /// with their Table card by card and their Vault. Opening is the viewer's choice and lives here, not in the rules:
    /// orbs open independently, or one at a time (<see cref="OneOrbAtATime"/>, on a phone). While a play chooses cards on
    /// a Table, the orbs holding them open by themselves. Only what the Player View allows is drawn: no hand cards, except
    /// the open hands of the Spectator View.
    /// </summary>
    public sealed partial class ScreenRenderer
    {
        private const float OrbMaxWidth = 360f;
        private const float OrbGap = 16f;
        private const float SphereSize = 72f;
        private const float OrbNameTop = SphereSize + 2f;
        private const float OrbStatsTop = OrbNameTop + 24f;
        private const float OrbMiniTop = OrbStatsTop + 26f;
        private const float OrbMiniWidth = 58f;
        private const float OrbMiniGap = 6f;
        private const float OrbMiniHeight = 86f;
        private const float OrbitSize = 44f;
        private const float OrbitDotSize = 9f;
        private const float NextWidth = 52f;

        private const float DrawerMinWidth = 460f;
        private const float DrawerHeaderHeight = 38f;
        private const float DrawerSpectatorHeaderHeight = 68f;
        private const float DrawerTableHeight = 176f;
        private const float DrawerCloseWidth = 110f;
        private const float OrbVaultStep = 40f;
        private const float OrbOpenDuration = 0.18f;
        private const float OrbCloseDuration = 0.12f;
        private const float PulseDuration = 0.9f;
        private const float PulseGrow = 1.14f;
        private const float OrbGlowShare = 1.55f;

        [Header("Player Orbs")]
        [Tooltip("Holds the drawers the Player Orbs open into, over the screen's middle and under the overlay.")]
        [SerializeField] private RectTransform orbDrawersArea;

        /// <summary>The orbs the viewer opened.</summary>
        private readonly HashSet<PlayerId> _openedOrbs = new HashSet<PlayerId>();

        /// <summary>The orbs whose drawer is open now: the ones the viewer opened and the ones holding cards to choose.</summary>
        private readonly HashSet<PlayerId> _shownOrbs = new HashSet<PlayerId>();
        private readonly HashSet<PlayerId> _activeOrbs = new HashSet<PlayerId>();
        private readonly Dictionary<PlayerId, RectTransform> _orbDrawers = new Dictionary<PlayerId, RectTransform>();
        private readonly Dictionary<PlayerId, Tween> _orbPulses = new Dictionary<PlayerId, Tween>();
        private PlayerId? _orbViewer;

        /// <summary>The glowing sphere inside <paramref name="player"/>'s orb; null when no orb is shown.</summary>
        public RectTransform SphereOf(PlayerId player) => OrbOf(player)?.Find(SphereName) as RectTransform;

        private const string SphereName = "Sphere";

        /// <summary>Whether opening an orb closes the others (a phone), instead of orbs opening independently.</summary>
        public bool OneOrbAtATime { get; set; }

        /// <summary>The orb of <paramref name="player"/>, an opponent of the viewer; null when none is shown.</summary>
        public RectTransform OrbOf(PlayerId player) => _playerOrbs.TryGetValue(player, out var orb) && orb != null ? orb : null;

        /// <summary>Whether <paramref name="player"/>'s orb is open (its drawer shows, or is still closing out).</summary>
        public bool IsOrbOpen(PlayerId player) => _shownOrbs.Contains(player);

        /// <summary>The drawer of an open orb with the Table and Vault of <paramref name="player"/>; null while it is closed.</summary>
        public RectTransform OrbDrawerOf(PlayerId player) => _orbDrawers.TryGetValue(player, out var drawer) && drawer != null ? drawer : null;

        /// <summary>Whether it is <paramref name="player"/>'s turn and their orb marks it.</summary>
        public bool OrbIsActive(PlayerId player) => _activeOrbs.Contains(player);

        /// <summary>Whether the active orb of <paramref name="player"/> is pulsing now; false under Reduce Motion, when it glows steadily.</summary>
        public bool OrbPulses(PlayerId player) => _orbPulses.TryGetValue(player, out var pulse) && pulse.isAlive;

        /// <summary>Opens the orb of <paramref name="player"/> if it is closed and closes it if it is open.</summary>
        public void ToggleOrb(PlayerId player)
        {
            if (_screen == null || !_playerOrbs.ContainsKey(player)) return;
            if (!_openedOrbs.Remove(player))
            {
                if (OneOrbAtATime) _openedOrbs.Clear();
                _openedOrbs.Add(player);
            }
            ShowOrbDrawers(_screen, animate: true);
        }

        /// <summary>Whether <paramref name="hit"/> lies in one of the drawers; a click there is not a click elsewhere.</summary>
        private bool IsInOrbDrawer(Transform hit) => _orbDrawers.Values.Any(drawer => drawer != null && hit.IsChildOf(drawer));

        /// <summary>Forgets the drawers; the Handoff Screen has taken them down.</summary>
        private void ForgetOrbDrawers()
        {
            _orbDrawers.Clear();
            _shownOrbs.Clear();
            _activeOrbs.Clear();
            _orbPulses.Clear();
        }

        /// <summary>
        /// One orb per opponent, in the turn order the screen lists them, centred along the top. Clicking an orb chooses
        /// the player as the target of the play being made when they are one to choose, and opens or closes it otherwise.
        /// An orb holding cards to choose is highlighted and the others are dimmed.
        /// </summary>
        private void ShowOpponents(ScreenModel screen, PlayerView view)
        {
            Ui.Clear(orbsArea);
            Ui.Clear(orbDrawersArea);
            ForgetOrbDrawers();
            _playerOrbs.Clear();
            if (_orbViewer != screen.Viewer)
            {
                _openedOrbs.Clear();
                _orbViewer = screen.Viewer;
            }
            var opponents = screen.Opponents;
            if (opponents.Count == 0) return;

            var areaWidth = orbsArea.rect.width;
            var width = Mathf.Min(OrbMaxWidth, (areaWidth - OrbGap * (opponents.Count - 1)) / opponents.Count);
            var left = (areaWidth - opponents.Count * width - (opponents.Count - 1) * OrbGap) / 2f;
            var height = orbsArea.rect.height;
            for (var i = 0; i < opponents.Count; i++)
                ShowOrb(screen, view, opponents[i], i, left + i * (width + OrbGap), width, height);
            ShowOrbDrawers(screen, animate: false);
        }

        private void ShowOrb(ScreenModel screen, PlayerView view, OpponentTable table, int seat, float x, float width, float height)
        {
            var player = table.Player;
            var body = Ui.Panel(screen.NameOf(player), orbsArea, Color.clear);
            Ui.Place(body.rectTransform, x, 0f, width, height);
            _playerOrbs[player] = body.rectTransform;
            var holdsTargets = HoldsTargets(screen, table);
            var sphereColour = OrbColour(player);

            if (table.IsActive) _activeOrbs.Add(player);
            var sphereX = (width - SphereSize) / 2f;
            if (table.IsActive) ShowOrbPulse(player, body.transform, sphereX, width);
            var lit = Ui.Panel("Lit", body.transform, CardPalette.WithAlpha(Tokens.Colors.Accent, OrbLitAlpha));
            lit.sprite = Or(playerOrbSprite, roundedSprite);
            lit.raycastTarget = false;
            lit.enabled = false;
            var litSize = SphereSize * OrbGlowShare;
            Ui.Place(lit.rectTransform, sphereX - (litSize - SphereSize) / 2f, -(litSize - SphereSize) / 2f, litSize, litSize);
            var sphere = Ui.Panel(SphereName, body.transform, sphereColour);
            sphere.sprite = Or(playerOrbSprite, roundedSprite);
            Ui.Place(sphere.rectTransform, sphereX, 0f, SphereSize, SphereSize);
            var initial = Ui.Text("Initial", sphere.transform, headingFont, 28f, Tokens.Colors.Background, TextAlignmentOptions.Center,
                screen.NameOf(player).Substring(0, 1).ToUpperInvariant());
            Ui.Place(initial.rectTransform, 0f, 10f, SphereSize, 34f);
            var systems = Ui.Text("Systems", sphere.transform, boldFont, 17f, Tokens.Colors.Background, TextAlignmentOptions.Center,
                $"{table.CompleteSystems}/{CoreInfo.CompleteSystemsToWin}");
            Ui.Place(systems.rectTransform, 0f, 44f, SphereSize, 22f);
            RememberOrbCounter(player, lit, systems, table.CompleteSystems);

            if (screen.SelectablePlayers.Contains(player))
            {
                Highlight(sphere.gameObject, 4f, Tokens.Colors.Accent);
                Clickable(body, () => PlayerChosen?.Invoke(player));
            }
            else
            {
                if (screen.SelectablePlayers.Count > 0 || (ChoosingCards(screen) && !holdsTargets)) Dim(body.gameObject);
                else if (holdsTargets) Highlight(sphere.gameObject, 4f, Tokens.Colors.Accent);
                Clickable(body, () => ToggleOrb(player));
            }

            ShowOrbTags(table, body.transform, width);
            ShowOrbTexts(screen, table, body.transform, width);
            ShowOrbits(table, body.transform, width, height);
        }

        /// <summary>The NEXT tag when they play next, and a pip per play this turn (filled for each left) while it is their turn.</summary>
        private void ShowOrbTags(OpponentTable table, Transform orb, float width)
        {
            if (table.IsNext)
            {
                var next = Ui.Panel("Next", orb, Tokens.Colors.Accent, roundedSprite);
                Ui.Place(next.rectTransform, width - NextWidth, 2f, NextWidth, 22f);
                next.pixelsPerUnitMultiplier = Tokens.Radius.Control;
                var label = Ui.Text("Label", next.transform, boldFont, Tokens.Type.Caption - 4f, Tokens.Colors.Background, TextAlignmentOptions.Center, "NEXT");
                label.characterSpacing = 3f;
                Ui.Stretch(label.rectTransform);
            }
            if (table.PlaysLeft is int left) Pips(orb, left, 2f, 6f, 10f, 3f);
        }

        /// <summary>Their name and Difficulty under the orb, then their hand size and Vault value.</summary>
        private void ShowOrbTexts(ScreenModel screen, OpponentTable table, Transform orb, float width)
        {
            var player = table.Player;
            var name = _style.Heading("Name", orb, screen.NameOf(player), Tokens.Type.Label, colour: Tokens.Colors.Text);
            name.fontStyle = FontStyles.UpperCase;
            var difficulty = screen.DifficultyOf(player);
            if (difficulty != null)
                name.text += $"  <size=70%><color=#{ColorUtility.ToHtmlStringRGB(Tokens.Colors.TextMuted)}>{difficulty}</color></size>";
            name.alignment = TextAlignmentOptions.Center;
            name.enableAutoSizing = true;
            name.fontSizeMin = 12f;
            name.fontSizeMax = Tokens.Type.Label;
            Ui.Place(name.rectTransform, 0f, OrbNameTop, width, 24f);

            string Stats(int vault) => $"Hand {table.HandSize}  Vault {Crystals.Format(vault)}";
            var stats = _style.Body("Stats", orb, Stats(table.VaultTotal), Tokens.Type.Caption, TextAlignmentOptions.Center, Tokens.Colors.TextMuted);
            stats.enableAutoSizing = true;
            stats.fontSizeMin = 11f;
            stats.fontSizeMax = Tokens.Type.Caption;
            _vaultReadouts[player] = new VaultReadout(stats, Stats, table.VaultTotal);
            Ui.Place(stats.rectTransform, 0f, OrbStatsTop, width, 24f);
        }

        /// <summary>
        /// A small orbit per Planet Group in the order of their Table, then one for the Unassigned Rogue Planets, scrolling
        /// sideways when they do not fit. Each carries its Planets as dots, how many it holds of how many and its Tax.
        /// </summary>
        private void ShowOrbits(OpponentTable table, Transform orb, float width, float height)
        {
            var count = table.Groups.Count + (table.UnassignedRoguePlanets.Count > 0 ? 1 : 0);
            if (count == 0) return;
            var contentWidth = count * OrbMiniWidth + (count - 1) * OrbMiniGap;
            var viewportHeight = Mathf.Min(OrbMiniHeight, height - OrbMiniTop);
            var content = HorizontalScroll(orb, "Orbits", 0f, OrbMiniTop, width, viewportHeight, contentWidth);
            var start = (content.rect.width - contentWidth) / 2f;
            var groups = table.Groups.Select(t => t.Group).ToList();
            for (var g = 0; g < table.Groups.Count; g++)
                ShowOrbit(table.Player, table.Groups[g], TableGroup.IndexInSystem(groups, g), content, start + g * (OrbMiniWidth + OrbMiniGap));
            if (table.UnassignedRoguePlanets.Count > 0)
                ShowUnassignedOrbit(table.Player, table.UnassignedRoguePlanets.Count, content, start + table.Groups.Count * (OrbMiniWidth + OrbMiniGap));
        }

        private void ShowOrbit(PlayerId owner, TableGroup entry, int zone, Transform parent, float x)
        {
            var group = entry.Group;
            var system = StarSystems.Get(group.System);
            var colour = CardPalette.SystemColour(group.System);
            var ringColour = group.IsComplete ? Tokens.Colors.Accent : colour;
            var root = Ui.Rect(system.Name, parent);
            Ui.Place(root, x, 0f, OrbMiniWidth, OrbMiniHeight);
            RememberGroupArea(owner, group, root);
            RememberPlanetGroup(owner, group.System, zone, root, group.Cards);

            var ringX = (OrbMiniWidth - OrbitSize) / 2f;
            if (group.IsComplete)
            {
                var glow = Art("Complete", root, playerOrbSprite, CardPalette.WithAlpha(Tokens.Colors.Accent, 0.28f));
                Ui.Place(glow.rectTransform, ringX, 0f, OrbitSize, OrbitSize);
            }
            var ring = Art("Orbit", root, orbitRingSprite, ringColour);
            Ui.Place(ring.rectTransform, ringX, 0f, OrbitSize, OrbitSize);
            var radius = OrbitSize / 2f * 0.93f;
            for (var p = 0; p < entry.SystemSize; p++)
            {
                var angle = (-90f + p * 360f / entry.SystemSize) * Mathf.Deg2Rad;
                var dot = Art(p < entry.PlanetCount ? "Planet" : "Empty", root, planetDotSprite,
                    p < entry.PlanetCount ? colour : CardPalette.WithAlpha(colour, 0.25f));
                Ui.Place(dot.rectTransform, ringX + OrbitSize / 2f + radius * Mathf.Cos(angle) - OrbitDotSize / 2f,
                    OrbitSize / 2f + radius * Mathf.Sin(angle) - OrbitDotSize / 2f, OrbitDotSize, OrbitDotSize);
            }

            if (entry.Number != null)
            {
                var number = Ui.Text("Number", root, boldFont, 13f, Tokens.Colors.TextMuted, TextAlignmentOptions.Left, $"#{entry.Number}");
                Ui.Place(number.rectTransform, 0f, 0f, 22f, 16f);
            }
            var addOns = (group.SpaceStation != null ? " +S" : "") + (group.OrbitalColony != null ? " +C" : "");
            OrbText("Held", root, $"{entry.PlanetCount}/{entry.SystemSize}{addOns}", group.IsComplete ? Tokens.Colors.Accent : Tokens.Colors.Text, 46f);
            var taxLabel = OrbText("Tax", root, Crystals.Format(entry.Tax), group.IsComplete ? Tokens.Colors.Accent : Tokens.Colors.TextMuted, 64f);
            RememberTaxLabel(owner, group.System, zone, taxLabel, taxLabel.text);
        }

        private void ShowUnassignedOrbit(PlayerId owner, int count, Transform parent, float x)
        {
            var root = Ui.Rect("Unassigned", parent);
            RememberPlanetGroup(owner, null, 0, root);
            Ui.Place(root, x, 0f, OrbMiniWidth, OrbMiniHeight);
            var ringX = (OrbMiniWidth - OrbitSize) / 2f;
            var ring = Art("Orbit", root, orbitRingSprite, Tokens.Colors.TextMuted);
            Ui.Place(ring.rectTransform, ringX, 0f, OrbitSize, OrbitSize);
            var number = Ui.Text("Count", root, boldFont, 20f, Tokens.Colors.Text, TextAlignmentOptions.Center, count.ToString());
            Ui.Place(number.rectTransform, ringX, 0f, OrbitSize, OrbitSize);
            OrbText("Held", root, "Unassigned", Tokens.Colors.TextMuted, 46f);
        }

        private TMP_Text OrbText(string name, Transform parent, string text, Color colour, float top)
        {
            var label = Ui.Text(name, parent, boldFont, 15f, colour, TextAlignmentOptions.Center, text);
            label.enableAutoSizing = true;
            label.fontSizeMin = 9f;
            label.fontSizeMax = 15f;
            Ui.Place(label.rectTransform, 0f, top, OrbMiniWidth, 18f);
            return label;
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
        /// The glow behind the sphere of the orb whose turn it is: it pulses, or under Reduce Motion stays lit without moving.
        /// </summary>
        private void ShowOrbPulse(PlayerId player, Transform orb, float sphereX, float width)
        {
            var glow = Art("Pulse", orb, playerOrbSprite, CardPalette.WithAlpha(Tokens.Colors.Accent, 0.45f));
            var size = SphereSize * OrbGlowShare;
            Ui.Place(glow.rectTransform, sphereX - (size - SphereSize) / 2f, -(size - SphereSize) / 2f, size, size);
            if (ReduceMotion) return;
            _orbPulses[player] = Tween.Scale(glow.transform, 1f / PulseGrow, 1f, PulseDuration, Ease.InOutSine, -1, CycleMode.Yoyo, useUnscaledTime: true);
        }

        private static bool HoldsTargets(ScreenModel screen, OpponentTable table) =>
            TableCards(table.Groups.Select(g => g.Group)).Any(c => IsTarget(screen, c.InstanceId));

        /// <summary>The orbs that should be open now: the viewer's choice, and those holding cards to choose in the play being made.</summary>
        private HashSet<PlayerId> OrbsToShow(ScreenModel screen)
        {
            var wanted = new HashSet<PlayerId>(_openedOrbs.Where(p => _playerOrbs.ContainsKey(p)));
            if (OneOrbAtATime && wanted.Count > 1)
            {
                // A switch from landscape: keep the first of the open orbs, in turn order.
                var first = screen.Opponents.First(t => wanted.Contains(t.Player)).Player;
                _openedOrbs.IntersectWith(new[] { first });
                wanted.IntersectWith(new[] { first });
            }
            if (!ChoosingCards(screen)) return wanted;
            var holding = screen.Opponents.Where(t => HoldsTargets(screen, t)).Select(t => t.Player).ToList();
            if (!OneOrbAtATime)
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
        private void ShowOrbDrawers(ScreenModel screen, bool animate)
        {
            var wanted = OrbsToShow(screen);
            foreach (var player in _shownOrbs.Where(p => !wanted.Contains(p)).ToList()) CloseOrb(player, animate);
            foreach (var table in screen.Opponents.Where(t => wanted.Contains(t.Player) && !_shownOrbs.Contains(t.Player)))
            {
                _shownOrbs.Add(table.Player);
                OpenOrb(screen, table, animate);
            }
        }

        private void CloseOrb(PlayerId player, bool animate)
        {
            _shownOrbs.Remove(player);
            if (!_orbDrawers.TryGetValue(player, out var drawer)) return;
            _orbDrawers.Remove(player);
            if (drawer == null) return;
            var group = drawer.gameObject.TryGetComponent<CanvasGroup>(out var existing) ? existing : drawer.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            if (!animate || ReduceMotion)
            {
                Destroy(drawer.gameObject);
                return;
            }
            Tween.Alpha(group, 0f, OrbCloseDuration, useUnscaledTime: true).OnComplete(drawer.gameObject, d => { if (d != null) Destroy(d); }, warnIfTargetDestroyed: false);
        }

        /// <summary>The drawer of an opened orb below the row of orbs: the opponent's Table card by card, then their Vault.</summary>
        private void OpenOrb(ScreenModel screen, OpponentTable table, bool animate)
        {
            var player = table.Player;
            var orb = _playerOrbs[player];
            var spectating = screen.IsSpectatorView;
            var headerHeight = spectating ? DrawerSpectatorHeaderHeight : DrawerHeaderHeight;
            var vaultTop = headerHeight + DrawerTableHeight + 8f;
            var height = vaultTop + 24f + MiniCardHeight + 16f;

            var rowLeft = TopLeftIn(orbDrawersArea, orbsArea);
            var width = OneOrbAtATime ? orbsArea.rect.width
                : Mathf.Min(Mathf.Max(orb.rect.width, DrawerMinWidth), orbDrawersArea.rect.width);
            var x = OneOrbAtATime ? rowLeft.x
                : Mathf.Clamp(TopLeftIn(orbDrawersArea, orb).x + (orb.rect.width - width) / 2f, 0f, orbDrawersArea.rect.width - width);
            var y = rowLeft.y + orbsArea.rect.height + 4f;

            var drawer = _style.Panel($"{screen.NameOf(player)} drawer", orbDrawersArea, catchesClicks: true);
            Glow(drawer.gameObject);
            Ui.Place(drawer.rectTransform, x, y, width, height);
            _orbDrawers[player] = drawer.rectTransform;

            var title = _style.Heading("Title", drawer.transform, $"{screen.NameOf(player)}'s Table".ToUpperInvariant(), Tokens.Type.Label);
            Ui.Place(title.rectTransform, 16f, 6f, (spectating ? width * OpenHandLeft - 24f : width - DrawerCloseWidth - 40f), 30f);
            if (spectating) ShowOpenHand(drawer.rectTransform, screen.Hands[player], width);
            var close = Plain("CLOSE", () => ToggleOrb(player), DrawerCloseWidth);
            close.transform.SetParent(drawer.transform, false);
            Ui.Place((RectTransform)close.transform, width - DrawerCloseWidth - 12f, spectating ? vaultTop - 4f : 4f, DrawerCloseWidth, 36f);

            if (table.Groups.Count + (table.UnassignedRoguePlanets.Count > 0 ? 1 : 0) == 0)
            {
                var none = _style.Body("No Planets", drawer.transform, "No Planets yet", Tokens.Type.Caption, TextAlignmentOptions.Left, Tokens.Colors.TextMuted);
                Ui.Place(none.rectTransform, 16f, headerHeight + 8f, width - 32f, 28f);
            }
            else ShowOpponentTable(screen, table, drawer.rectTransform, headerHeight, width, DrawerTableHeight);
            ShowOrbVault(screen, table, drawer.rectTransform, vaultTop, width);

            if (!animate || ReduceMotion) return;
            var group = drawer.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            drawer.rectTransform.localScale = new Vector3(1f, 0.92f, 1f);
            Sequence.Create(useUnscaledTime: true)
                .Group(Tween.Alpha(group, 1f, OrbOpenDuration, Ease.OutCubic))
                .Group(Tween.ScaleY(drawer.rectTransform, 1f, OrbOpenDuration, Ease.OutCubic));
        }

        /// <summary>The cards of an opponent's Vault in a row, from the highest Cash Value, scrolling sideways when they do not fit.</summary>
        private void ShowOrbVault(ScreenModel screen, OpponentTable table, RectTransform drawer, float top, float width)
        {
            var label = _style.Body("Vault", drawer, $"VAULT  {Crystals.Format(table.VaultTotal)}", Tokens.Type.Caption, TextAlignmentOptions.Left, Tokens.Colors.TextMuted);
            Ui.Place(label.rectTransform, 16f, top, width - DrawerCloseWidth - 40f, 24f);
            var cards = table.VaultCards;
            if (cards.Count == 0)
            {
                label.text += "  empty";
                return;
            }
            var contentWidth = 2f * MiniPadding + MiniCardWidth + (cards.Count - 1) * OrbVaultStep;
            var content = HorizontalScroll(drawer, "Vault cards", 0f, top + 24f, width, MiniCardHeight + 8f, contentWidth);
            for (var c = 0; c < cards.Count; c++)
            {
                var card = MiniCard(content, cards[c], default, ClickFor(screen, cards[c]));
                Ui.Place(card, MiniPadding + c * OrbVaultStep, 4f, MiniCardWidth, MiniCardHeight);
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
