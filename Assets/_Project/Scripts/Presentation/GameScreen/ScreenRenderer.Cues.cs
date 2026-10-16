using System.Collections.Generic;
using System.Linq;
using StarCartel.GameCore;
using StarCartel.Interaction;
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
        private readonly Dictionary<(PlayerId Owner, StarSystemId System, int Zone), RectTransform> _planetGroups =
            new Dictionary<(PlayerId, StarSystemId, int), RectTransform>();

        private readonly Dictionary<(PlayerId Owner, StarSystemId System, int Zone), (TMP_Text Label, string Drawn)> _taxLabels =
            new Dictionary<(PlayerId, StarSystemId, int), (TMP_Text, string)>();

        /// <summary>The HUD stars held dark while a star flies to them, in the order they light.</summary>
        private readonly Queue<Image> _heldStars = new Queue<Image>();

        private readonly List<Image> _litStars = new List<Image>();

        private void ForgetPlanetGroups()
        {
            _planetGroups.Clear();
            _taxLabels.Clear();
            _heldStars.Clear();
            _litStars.Clear();
        }

        private void RememberPlanetGroup(PlayerId owner, StarSystemId system, int zone, RectTransform area) =>
            _planetGroups[(owner, system, zone)] = area;

        private void RememberTaxLabel(PlayerId owner, StarSystemId system, int zone, TMP_Text label, string drawn) =>
            _taxLabels[(owner, system, zone)] = (label, drawn);

        /// <summary>
        /// Where <paramref name="player"/>'s <paramref name="zone"/>th Planet Group of <paramref name="system"/> is drawn: the
        /// rail node for the viewer, the small orbit in the Player Orb for an opponent. Their Table when it is not on screen.
        /// </summary>
        public RectTransform PlanetGroupOf(PlayerId player, StarSystemId system, int zone) =>
            _planetGroups.TryGetValue((player, system, zone), out var area) && area != null ? area : GroupAreaOf(player, system);

        /// <summary>The ring and star art the cues reuse from the Orbit Rail.</summary>
        public Sprite RingSprite => Or(orbitRingSprite, roundedSprite);

        public Sprite StarSprite => Or(nodeStarSprite, roundedSprite);

        /// <summary>
        /// Where a star flies to for <paramref name="player"/>: the next dark star of the HUD counter for the viewer, the
        /// sphere of their Player Orb for an opponent.
        /// </summary>
        public RectTransform CounterOf(PlayerId player)
        {
            if (player == _viewer)
            {
                if (_heldStars.Count > 0) return _heldStars.Peek().rectTransform;
                var progress = HudProgress();
                return progress != null ? progress : turnText.rectTransform;
            }
            var orb = OpponentPanel(player);
            var sphere = orb != null ? orb.Find("Sphere") : null;
            return sphere != null ? (RectTransform)sphere : orb;
        }

        private RectTransform HudProgress() => turnText.rectTransform.parent.Find("Complete Systems") as RectTransform;

        /// <summary>Playback starts: the newest <paramref name="stars"/> lit HUD stars go dark until their star lands, and the Tax pills of the cues show what they were.</summary>
        public void HoldPlayback(int stars, IEnumerable<FeedbackCue> taxUpdates)
        {
            ReleasePlayback();
            var progress = HudProgress();
            if (progress != null && stars > 0)
            {
                var lit = progress.GetComponentsInChildren<Image>().Where(i => i.color == Tokens.Colors.Accent).ToList();
                foreach (var star in lit.Skip(Mathf.Max(0, lit.Count - stars)))
                {
                    star.color = Tokens.Colors.TextMuted;
                    _heldStars.Enqueue(star);
                    _litStars.Add(star);
                }
            }
            foreach (var cue in taxUpdates)
                if (cue.Player.HasValue && cue.System.HasValue
                    && _taxLabels.TryGetValue((cue.Player.Value, cue.System.Value, cue.GroupIndex), out var entry) && entry.Label != null)
                    entry.Label.text = Crystals.Format(cue.Amount);
        }

        /// <summary>The next held HUD star lights; returns it so the flight can punch it, or null when none is held.</summary>
        public Image LightNextStar()
        {
            if (_heldStars.Count == 0) return null;
            var star = _heldStars.Dequeue();
            if (star != null) star.color = Tokens.Colors.Accent;
            return star;
        }

        /// <summary>The Tax pill of a Planet Group shows what it is drawn with now.</summary>
        public void ShowTaxNow(PlayerId player, StarSystemId system, int zone)
        {
            if (_taxLabels.TryGetValue((player, system, zone), out var entry) && entry.Label != null) entry.Label.text = entry.Drawn;
        }

        /// <summary>Playback ended or was skipped: every held star is lit and every Tax pill shows what it is drawn with.</summary>
        public void ReleasePlayback()
        {
            foreach (var star in _litStars)
                if (star != null) star.color = Tokens.Colors.Accent;
            _litStars.Clear();
            _heldStars.Clear();
            foreach (var entry in _taxLabels.Values)
                if (entry.Label != null) entry.Label.text = entry.Drawn;
        }
    }
}
