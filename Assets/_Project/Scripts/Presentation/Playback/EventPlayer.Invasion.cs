using System.Collections.Generic;
using System.Linq;
using PrimeTween;
using StarCartel.GameCore;
using StarCartel.Interaction;
using UnityEngine;

namespace StarCartel.Presentation
{
    public sealed partial class EventPlayer
    {
        private sealed class InvasionDrawing
        {
            public RectTransform Orbit;
            public RectTransform Destination;
            public CanvasGroup DestinationGroup;
            public float Alpha;
            public FeedbackCue Cue;
            public IReadOnlyList<FeedbackCue> Arrival;
        }

        private readonly Dictionary<SystemInvaded, InvasionDrawing> _invasions = new Dictionary<SystemInvaded, InvasionDrawing>();

        /// <summary>Whether a cue marks a Planet Group a moving transfer arrives at: it waits for the landing.</summary>
        private static bool IsArrivalCue(FeedbackCue cue) => cue.Target == CueTarget.PlanetGroup
            && cue.Motion != MotionCueKind.SystemInvasion && cue.Motion != MotionCueKind.PlanetSwap
            && cue.Motion != MotionCueKind.SpySatellite;

        /// <summary>Whether the animation of an event plays the arrival cues itself when its Planets land.</summary>
        private static bool PlaysArrivals(GameEvent gameEvent) => gameEvent is SystemInvaded || gameEvent is PlanetsSwapped || gameEvent is PlanetStolen;

        private static bool IsShownLarge(ActionType? type) => type == ActionType.SystemInvasion || type == ActionType.PlanetSwap || type == ActionType.SpySatellite;

        private static string NameOf(ActionType? type)
        {
            switch (type)
            {
                case ActionType.PlanetSwap: return "Planet Swap";
                case ActionType.SpySatellite: return "Spy Satellite";
                default: return "System Invasion";
            }
        }

        private void PrepareInvasions()
        {
            EndInvasions();
            for (var i = 0; i < _events.Count; i++)
            {
                if (!(_events[i] is SystemInvaded invaded)) continue;
                var cue = _cues[i].Single(c => c.Motion == MotionCueKind.SystemInvasion);
                var destination = screenRenderer.PlanetGroupOf(invaded.Player, invaded.Group.System, cue.GroupIndex);
                var orbit = screenRenderer.CreateInvasionOrbit(invaded.Group, flightLayer);
                orbit.position = screenRenderer.PlanetGroupBefore(invaded.Group.Cards[0])
                    ?? screenRenderer.PlanetGroupBefore(invaded.Victim, invaded.Group.System, 0)
                    ?? Centre(screenRenderer.TableOf(invaded.Victim));
                var group = destination.GetComponent<CanvasGroup>();
                if (group == null) group = destination.gameObject.AddComponent<CanvasGroup>();
                _invasions[invaded] = new InvasionDrawing
                {
                    Orbit = orbit, Destination = destination, DestinationGroup = group, Alpha = group.alpha,
                    Cue = cue, Arrival = _cues[i].Where(IsArrivalCue).ToArray(),
                };
                group.alpha = 0f;
            }
        }

        private Sequence MoveInvasion(SystemInvaded invaded)
        {
            var drawing = _invasions[invaded];
            var orbit = drawing.Orbit;
            var scale = drawing.Cue.DurationScale;
            var start = orbit.position;
            var end = Centre(drawing.Destination);
            System.Action<Vector3> trail = null;
            if (drawing.Cue.LeavesTrail)
            {
                _sparks ??= new PaymentSparks(screenRenderer, flightLayer);
                trail = _sparks.NewTrail();
            }
            var sequence = Sequence.Create().ChainCustom(0.65f * scale, t =>
            {
                if (orbit == null) return;
                orbit.position = Vector3.Lerp(start, end, t) + Vector3.up * (Mathf.Sin(t * Mathf.PI) * 80f * flightLayer.lossyScale.y);
                trail?.Invoke(orbit.position);
            }, Ease.InOutCubic).ChainCallback(() =>
            {
                if (drawing.DestinationGroup != null) drawing.DestinationGroup.alpha = drawing.Alpha;
                foreach (var card in CardsOf(invaded.Group)) Reveal(card.InstanceId);
                if (orbit != null) Destroy(orbit.gameObject);
                _effects.Play(drawing.Arrival);
            });
            if (!_feedback.ReduceMotion)
                sequence.ChainCustom(0.18f * scale, t => { if (drawing.Destination != null) drawing.Destination.localScale = Vector3.LerpUnclamped(Vector3.one * 1.15f, Vector3.one, t); }, Ease.OutBack);
            return sequence.ChainPause(0.75f * scale);
        }

        /// <summary>The action card shown large for a moment before it goes to the Played Pile.</summary>
        private Sequence RevealAction(ActionPlayed action)
        {
            var ghost = screenRenderer.CreateGhost(action.Card, flightLayer);
            ghost.name = "Played " + NameOf(action.Card.Definition.ActionType);
            var start = Centre(screenRenderer.HandOf(action.Player));
            var centre = Centre(flightLayer);
            var fromScale = action.Player == _viewer ? 1f : SmallScale;
            ghost.position = start;
            ghost.localScale = Vector3.one * fromScale;
            var scale = _cues[_next - 1].FirstOrDefault()?.DurationScale ?? 1f;
            return Sequence.Create().ChainCallback(() => ghost.gameObject.SetActive(true))
                .Group(Tween.Position(ghost, start, centre, 0.2f * scale, Ease.OutCubic))
                .Group(Tween.Scale(ghost, Vector3.one * fromScale, Vector3.one * 1.6f, 0.2f * scale, Ease.OutCubic))
                .ChainPause(0.45f * scale)
                .Chain(Tween.Position(ghost, centre, Centre(screenRenderer.PlayedPile), 0.2f * scale, Ease.InCubic))
                .Group(Tween.Alpha(ghost.GetComponent<CanvasGroup>(), 1f, 0f, 0.2f * scale))
                .ChainCallback(() => { Reveal(action.Card.InstanceId); if (ghost != null) Destroy(ghost.gameObject); });
        }

        private void EndInvasions()
        {
            foreach (var drawing in _invasions.Values)
            {
                if (drawing.DestinationGroup != null) drawing.DestinationGroup.alpha = drawing.Alpha;
                if (drawing.Orbit != null) Destroy(drawing.Orbit.gameObject);
            }
            _invasions.Clear();
        }
    }
}
