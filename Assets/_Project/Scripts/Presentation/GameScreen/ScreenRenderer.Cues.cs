using System;
using System.Collections.Generic;
using System.Linq;
using StarCartel.GameCore;
using StarCartel.Interaction;
using StarCartel.GameCore;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StarCartel.Presentation
{
    /// <summary>
    /// What the motion cues aimed at a Planet Group need from the screen: the node or orbit that shows the group, its Tax
    /// pill, and the Complete Systems counter a star flies to. Decides nothing; <see cref="GameEffects"/> performs the cues.
    /// </summary>
    public sealed partial class ScreenRenderer
    {
        /// <summary>The opacity the glow of an opponent's Comm Pod lights with when a star lands on it.</summary>
        private const float CommPodLitAlpha = 0.75f;

        /// <summary>
        /// A Planet Group of a player on screen: its owner, its Star System (null for the Unassigned Rogue Planets, which
        /// lie outside every Star System) and its position among the owner's groups of that system, the index of its Drop Zone.
        /// </summary>
        private readonly struct GroupKey : IEquatable<GroupKey>
        {
            public PlayerId Owner { get; }
            public StarSystemId? System { get; }
            public int Zone { get; }

            public GroupKey(PlayerId owner, StarSystemId? system, int zone)
            {
                Owner = owner;
                System = system;
                Zone = zone;
            }

            public bool Equals(GroupKey other) => Owner.Equals(other.Owner) && System == other.System && Zone == other.Zone;

            public override bool Equals(object obj) => obj is GroupKey other && Equals(other);

            public override int GetHashCode() => HashCode.Combine(Owner, System, Zone);
        }

        /// <summary>An opponent's Comm Pod as the cues need it: the glow that lights it, the count its avatar arcs show, the count it was drawn with and how many of those a flying star still holds back.</summary>
        private sealed class CommPodCounter
        {
            public Image Glow;
            public TMP_Text Label;
            public Image[] Arcs;
            public int Drawn;
            public int Held;

            /// <summary>How many Complete Systems the Comm Pod shows beyond what it is drawn with: a star about to leave it.</summary>
            public int Leaving;
        }

        private readonly Dictionary<GroupKey, RectTransform> _planetGroups = new Dictionary<GroupKey, RectTransform>();

        /// <summary>Where the groups of the render before the last were, in world space: their rectangles are gone with that render.</summary>
        private readonly Dictionary<GroupKey, Vector3> _planetGroupsBefore = new Dictionary<GroupKey, Vector3>();

        private readonly Dictionary<GroupKey, (TMP_Text Label, string Drawn)> _taxLabels = new Dictionary<GroupKey, (TMP_Text, string)>();

        private readonly Dictionary<PlayerId, CommPodCounter> _commPodCounters = new Dictionary<PlayerId, CommPodCounter>();

        /// <summary>The HUD stars as drawn, and how many of them were lit.</summary>
        private Image[] _hudStars = new Image[0];

        private int _hudLit;

        /// <summary>The HUD stars held dark while a star flies to them, in the order they light.</summary>
        private readonly Queue<Image> _heldStars = new Queue<Image>();

        private readonly List<Image> _litStars = new List<Image>();

        /// <summary>The HUD stars kept lit while a star leaves them, in the order they go dark.</summary>
        private readonly Queue<Image> _leavingStars = new Queue<Image>();

        private readonly Dictionary<int, RectTransform> _groupCards = new Dictionary<int, RectTransform>();
        private readonly Dictionary<int, Vector3> _groupCardsBefore = new Dictionary<int, Vector3>();

        private void ForgetPlanetGroups()
        {
            _planetGroups.Clear();
            _groupCards.Clear();
            _taxLabels.Clear();
            _commPodCounters.Clear();
            _heldStars.Clear();
            _leavingStars.Clear();
            _litStars.Clear();
        }

        /// <summary>A new render starts: where every group is now is where it was "before" for the cues of the events that render carries.</summary>
        private void RememberPlanetGroupsBefore()
        {
            _groupCardsBefore.Clear();
            foreach (var pair in _groupCards)
                if (pair.Value != null) _groupCardsBefore[pair.Key] = pair.Value.TransformPoint(pair.Value.rect.center);
            _planetGroupsBefore.Clear();
            foreach (var pair in _planetGroups)
                if (pair.Value != null) _planetGroupsBefore[pair.Key] = pair.Value.TransformPoint(pair.Value.rect.center);
        }

        private void RememberPlanetGroup(PlayerId owner, StarSystemId? system, int zone, RectTransform area, IReadOnlyList<Card> cards = null)
        {
            _planetGroups[new GroupKey(owner, system, zone)] = area;
            if (cards != null) foreach (var card in cards) _groupCards[card.InstanceId] = area;
        }

        /// <summary>The previous rendered group holding this public card, even among several groups of one system.</summary>
        public Vector3? PlanetGroupBefore(Card card) =>
            _groupCardsBefore.TryGetValue(card.InstanceId, out var at) ? at : (Vector3?)null;

        /// <summary>A non-interactive copy of a taken orbit, reusing the rail's ring, Planet dots and star art.</summary>
        public RectTransform CreateInvasionOrbit(PlanetGroup group, Transform parent)
        {
            var root = Ui.Rect("System Invasion orbit", parent, typeof(CanvasGroup));
            var canvasGroup = root.GetComponent<CanvasGroup>();
            canvasGroup.blocksRaycasts = canvasGroup.interactable = false;
            root.sizeDelta = new Vector2(128f, 144f);
            var colour = CardPalette.SystemColour(group.System);
            var ring = Ui.Panel("Orbit", root, colour, RingSprite);
            ring.type = Image.Type.Simple;
            Ui.Place(ring.rectTransform, 16f, 8f, 96f, 96f);
            for (var i = 0; i < group.Cards.Count; i++)
            {
                var angle = i * Mathf.PI * 2f / group.Cards.Count;
                var dot = Ui.Panel("Planet", root, colour, Or(planetDotSprite, roundedSprite));
                Ui.Place(dot.rectTransform, 56f + 48f * Mathf.Cos(angle), 48f + 48f * Mathf.Sin(angle), 16f, 16f);
            }
            var star = Ui.Panel("Star", root, Tokens.Colors.Accent, StarSprite);
            Ui.Place(star.rectTransform, 50f, 40f, 28f, 28f);
            var label = Ui.Text("System", root, headingFont, Tokens.Type.Caption, colour, TextAlignmentOptions.Center,
                StarSystems.Get(group.System).Name);
            Ui.Place(label.rectTransform, 0f, 110f, 128f, 28f);
            return root;
        }

        /// <summary>A small non-interactive satellite, drawn from the rounded sprite: a body with two wings.</summary>
        public RectTransform CreateSatellite(Transform parent)
        {
            var body = Ui.Panel("Spy Satellite", parent, Tokens.Colors.Text, roundedSprite);
            body.raycastTarget = false;
            body.rectTransform.sizeDelta = new Vector2(28f, 20f);
            foreach (var side in new[] { -1f, 1f })
            {
                var wing = Ui.Panel("Wing", body.transform, Tokens.Colors.Accent, roundedSprite);
                wing.raycastTarget = false;
                wing.rectTransform.sizeDelta = new Vector2(22f, 12f);
                wing.rectTransform.anchoredPosition = new Vector2(side * 26f, 0f);
            }
            return body.rectTransform;
        }

        /// <summary>The beam of a satellite: a soft vertical bar from the satellite down to a Planet.</summary>
        public Image CreateBeam(Transform parent)
        {
            var beam = Ui.Panel("Spy Satellite beam", parent, CardPalette.WithAlpha(Tokens.Colors.Accent, 0.35f), roundedSprite);
            beam.raycastTarget = false;
            return beam;
        }

        private void RememberTaxLabel(PlayerId owner, StarSystemId system, int zone, TMP_Text label, string drawn) =>
            _taxLabels[new GroupKey(owner, system, zone)] = (label, drawn);

        private void RememberCommPodCounter(PlayerId owner, Image glow, TMP_Text label, int drawn, Image[] arcs) =>
            _commPodCounters[owner] = new CommPodCounter { Glow = glow, Label = label, Drawn = drawn, Arcs = arcs };

        /// <summary>
        /// Where <paramref name="player"/>'s <paramref name="zone"/>th Planet Group of <paramref name="system"/> is drawn: the
        /// rail node for the viewer, the small orbit in the Comm Pod for an opponent. A null <paramref name="system"/> asks
        /// for their Unassigned Rogue Planets. Their group area (or Table) when it is not on screen.
        /// </summary>
        /// <remarks>
        /// The screen is drawn in the outcome of the events being played, so this finds the group where it is after them: the
        /// destination of a Planet Group that moves (System Invasion, Planet Swap, Spy Satellite). To aim at where it was
        /// before, use <see cref="PlanetGroupBefore"/>.
        /// </remarks>
        public RectTransform PlanetGroupOf(PlayerId player, StarSystemId? system, int zone) =>
            _planetGroups.TryGetValue(new GroupKey(player, system, zone), out var area) && area != null ? area
                : system.HasValue ? GroupAreaOf(player, system.Value) : TableOf(player);

        /// <summary>
        /// The world position the group was drawn at in the render before the one that carries the events being played, or
        /// null when it was not on screen: the source of a Planet Group that leaves its owner (System Invasion), which
        /// <see cref="PlanetGroupOf"/> no longer finds there. Read it when playback starts; the next render replaces it.
        /// </summary>
        public Vector3? PlanetGroupBefore(PlayerId player, StarSystemId? system, int zone) =>
            _planetGroupsBefore.TryGetValue(new GroupKey(player, system, zone), out var position) ? position : (Vector3?)null;

        /// <summary>The ring and star art the cues reuse from the Orbit Rail.</summary>
        public Sprite RingSprite => Or(orbitRingSprite, roundedSprite);

        public Sprite StarSprite => Or(nodeStarSprite, roundedSprite);

        /// <summary>
        /// Where a star flies to for <paramref name="player"/>: the next dark star of the HUD counter for the viewer, the
        /// avatar of their Comm Pod for an opponent.
        /// </summary>
        public RectTransform CounterOf(PlayerId player)
        {
            if (player == _viewer)
            {
                if (_heldStars.Count > 0) return _heldStars.Peek().rectTransform;
                var progress = HudProgress();
                return progress != null ? progress : turnText.rectTransform;
            }
            var commPod = CommPodArea(player);
            var avatar = commPod != null ? commPod.Find(AvatarName) : null;
            return avatar != null ? (RectTransform)avatar : commPod;
        }

        private RectTransform HudProgress() => turnText.rectTransform.parent.Find("Complete Systems") as RectTransform;

        /// <summary>The HUD stars were drawn: <paramref name="lit"/> of them lit.</summary>
        private void RememberHudStars(Image[] stars, int lit)
        {
            _hudStars = stars;
            _hudLit = Mathf.Min(lit, stars.Length);
            foreach (var held in _heldStars)
                if (held != null) held.color = Tokens.Colors.TextMuted;
        }

        /// <summary>
        /// Playback starts: for each star the <paramref name="cues"/> send to a counter, the counter shows one Complete
        /// System fewer (the newest HUD star goes dark; an opponent's Comm Pod counts one less) until the star lands, and the Tax
        /// pills of the Tax updates show what they were.
        /// </summary>
        public void HoldPlayback(IReadOnlyCollection<FeedbackCue> cues)
        {
            ReleasePlayback();
            var flights = cues.Where(c => c.Motion == MotionCueKind.StarFlight && c.Player.HasValue).GroupBy(c => c.Player.Value);
            foreach (var flight in flights)
            {
                if (flight.Key == _viewer) HoldHudStars(flight.Count());
                else HoldCommPod(flight.Key, flight.Count());
            }
            foreach (var loss in cues.Where(c => c.Motion == MotionCueKind.StarLoss && c.Player.HasValue).GroupBy(c => c.Player.Value))
            {
                if (loss.Key == _viewer) HoldLeavingHudStars(loss.Count());
                else HoldLeavingCommPod(loss.Key, loss.Count());
            }
            foreach (var cue in cues.Where(c => c.Motion == MotionCueKind.TaxUpdate))
                if (cue.Player.HasValue && _taxLabels.TryGetValue(new GroupKey(cue.Player.Value, cue.System, cue.GroupIndex), out var entry)
                    && entry.Label != null)
                    entry.Label.text = Crystals.Format(cue.TaxBefore);
        }

        private void HoldHudStars(int count)
        {
            for (var i = Mathf.Max(0, _hudLit - count); i < _hudLit; i++)
            {
                if (_hudStars[i] == null) continue;
                _hudStars[i].color = Tokens.Colors.TextMuted;
                _heldStars.Enqueue(_hudStars[i]);
                _litStars.Add(_hudStars[i]);
            }
        }

        private void HoldLeavingHudStars(int count)
        {
            for (var i = _hudLit; i < Mathf.Min(_hudLit + count, _hudStars.Length); i++)
            {
                if (_hudStars[i] == null) continue;
                _hudStars[i].color = Tokens.Colors.Accent;
                _leavingStars.Enqueue(_hudStars[i]);
            }
        }

        private void HoldLeavingCommPod(PlayerId player, int count)
        {
            if (!_commPodCounters.TryGetValue(player, out var commPod) || commPod.Label == null) return;
            commPod.Leaving = Mathf.Min(count, CoreInfo.CompleteSystemsToWin - commPod.Drawn);
            ShowCommPodCount(commPod, commPod.Drawn + commPod.Leaving);
        }

        /// <summary>Where a star leaves <paramref name="player"/>'s counter from: the lit HUD star about to go dark, or their Comm Pod.</summary>
        public RectTransform LeavingCounterOf(PlayerId player) =>
            player == _viewer && _leavingStars.Count > 0 && _leavingStars.Peek() != null ? _leavingStars.Peek().rectTransform : CounterOf(player);

        /// <summary>A star left <paramref name="player"/>'s counter: the HUD star goes dark, or the Comm Pod counts one less.</summary>
        public void DarkenLeavingStar(PlayerId player)
        {
            if (player == _viewer)
            {
                if (_leavingStars.Count == 0) return;
                var star = _leavingStars.Dequeue();
                if (star != null) star.color = Tokens.Colors.TextMuted;
            }
            else if (_commPodCounters.TryGetValue(player, out var commPod) && commPod.Label != null && commPod.Leaving > 0)
            {
                commPod.Leaving--;
                ShowCommPodCount(commPod, commPod.Drawn + commPod.Leaving);
            }
        }

        private void HoldCommPod(PlayerId player, int count)
        {
            if (!_commPodCounters.TryGetValue(player, out var commPod) || commPod.Label == null) return;
            commPod.Held = Mathf.Min(count, commPod.Drawn);
            ShowCommPodCount(commPod, commPod.Drawn - commPod.Held);
        }

        private static void ShowCommPodCount(CommPodCounter commPod, int count)
        {
            commPod.Label.text = $"{count}/{CoreInfo.CompleteSystemsToWin}";
            for (var i = 0; i < commPod.Arcs.Length; i++)
                if (commPod.Arcs[i] != null)
                    commPod.Arcs[i].color = i < count ? Tokens.Colors.Accent : Tokens.Colors.TextMuted;
        }

        /// <summary>The next held HUD star lights; returns it so the flight can punch it, or null when none is held.</summary>
        public Image LightNextStar()
        {
            if (_heldStars.Count == 0) return null;
            var star = _heldStars.Dequeue();
            if (star != null) star.color = Tokens.Colors.Accent;
            return star;
        }

        /// <summary>
        /// A star landed on <paramref name="player"/>'s Comm Pod: its count rises by one and its glow lights. Returns the glow so
        /// the flight can fade it, or null when the Comm Pod is not on screen.
        /// </summary>
        public Image LightCommPod(PlayerId player)
        {
            if (!_commPodCounters.TryGetValue(player, out var commPod) || commPod.Label == null) return null;
            if (commPod.Held > 0)
            {
                commPod.Held--;
                ShowCommPodCount(commPod, commPod.Drawn - commPod.Held);
            }
            if (commPod.Glow == null) return null;
            commPod.Glow.enabled = true;
            commPod.Glow.color = CardPalette.WithAlpha(Tokens.Colors.Accent, CommPodLitAlpha);
            return commPod.Glow;
        }

        /// <summary>The Tax pill of a Planet Group shows the Tax <paramref name="cue"/> says it has after the events.</summary>
        public void ShowTaxNow(FeedbackCue cue)
        {
            if (cue.Player.HasValue && _taxLabels.TryGetValue(new GroupKey(cue.Player.Value, cue.System, cue.GroupIndex), out var entry)
                && entry.Label != null)
                entry.Label.text = Crystals.Format(cue.TaxAfter);
        }

        /// <summary>Playback ended or was skipped: every held star is lit, every Comm Pod shows what it is drawn with and every Tax pill too.</summary>
        public void ReleasePlayback()
        {
            foreach (var star in _litStars)
                if (star != null) star.color = Tokens.Colors.Accent;
            _litStars.Clear();
            _heldStars.Clear();
            foreach (var star in _leavingStars)
                if (star != null) star.color = Tokens.Colors.TextMuted;
            _leavingStars.Clear();
            foreach (var commPod in _commPodCounters.Values)
            {
                if (commPod.Label != null) ShowCommPodCount(commPod, commPod.Drawn);
                if (commPod.Glow != null) commPod.Glow.enabled = false;
                commPod.Held = 0;
                commPod.Leaving = 0;
            }
            foreach (var entry in _taxLabels.Values)
                if (entry.Label != null) entry.Label.text = entry.Drawn;
        }
    }
}
