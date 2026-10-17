using System;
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
        /// <summary>The share of a swap's flight spent flying to the middle, and again flying on to the new places.</summary>
        private const float SwapMeetShare = 0.3f;

        /// <summary>The share spent circling in the middle; without circling the Planets only pause there.</summary>
        private const float SwapCircleShare = 0.4f;

        private const float SwapPauseShare = 0.1f;

        /// <summary>How long a swap's flight takes at normal speed.</summary>
        private const float SwapFlightTime = 1.4f;

        /// <summary>How far from the middle of the sky each Planet of a swap circles, in canvas units.</summary>
        private const float SwapRadius = 90f;

        private sealed class SwapDrawing
        {
            public Vector3 TakenStart;
            public Vector3 GivenStart;
            public FeedbackCue Cue;
            public IReadOnlyList<FeedbackCue> Arrival;
        }

        private readonly Dictionary<PlanetsSwapped, SwapDrawing> _swaps = new Dictionary<PlanetsSwapped, SwapDrawing>();

        /// <summary>Playback starts: the places the swapped Planets leave are read now, before the next render replaces them.</summary>
        private void PrepareSwaps()
        {
            _swaps.Clear();
            for (var i = 0; i < _events.Count; i++)
            {
                if (!(_events[i] is PlanetsSwapped swapped)) continue;
                _swaps[swapped] = new SwapDrawing
                {
                    TakenStart = screenRenderer.PlanetGroupBefore(swapped.Taken)
                        ?? screenRenderer.PlanetGroupBefore(swapped.Opponent, swapped.TakenFrom, 0)
                        ?? Centre(screenRenderer.TableOf(swapped.Opponent)),
                    GivenStart = screenRenderer.PlanetGroupBefore(swapped.Given)
                        ?? screenRenderer.PlanetGroupBefore(swapped.Player, swapped.GivenFrom, 0)
                        ?? Centre(screenRenderer.TableOf(swapped.Player)),
                    Cue = _cues[i].Single(c => c.Motion == MotionCueKind.PlanetSwap),
                    Arrival = _cues[i].Where(IsArrivalCue).ToArray(),
                };
            }
        }

        /// <summary>
        /// The two Planets leave their Planet Groups together, meet in the middle of the sky, circle each other once and fly on
        /// to the groups of their new owners; then the cues of those groups (completions, Tax, a lost star) play. Reduce Motion
        /// leaves out the circling and the trails; the Planets still fly.
        /// </summary>
        private Sequence MoveSwap(PlanetsSwapped swapped)
        {
            var drawing = _swaps[swapped];
            var cue = drawing.Cue;
            var scale = cue.DurationScale;
            var taken = screenRenderer.CreateGhost(swapped.Taken, flightLayer);
            var given = screenRenderer.CreateGhost(swapped.Given, flightLayer);
            var takenLanding = Target(swapped.Taken, screenRenderer.PlanetGroupOf(swapped.Player, swapped.TakenFrom, cue.GroupIndex));
            var givenLanding = Target(swapped.Given, screenRenderer.PlanetGroupOf(swapped.Opponent, swapped.GivenFrom, cue.CounterpartGroupIndex));
            var centre = Centre(flightLayer);
            var radius = SwapRadius * flightLayer.lossyScale.y;
            Action<Vector3> takenTrail = null, givenTrail = null;
            if (cue.LeavesTrail)
            {
                _sparks ??= new PaymentSparks(screenRenderer, flightLayer);
                takenTrail = _sparks.NewTrail();
                givenTrail = _sparks.NewTrail();
            }
            taken.localScale = given.localScale = Vector3.one * SmallScale;
            taken.position = drawing.TakenStart;
            given.position = drawing.GivenStart;
            taken.gameObject.SetActive(false);
            given.gameObject.SetActive(false);

            var middle = cue.Circles ? SwapCircleShare : SwapPauseShare;
            var total = SwapMeetShare * 2f + middle;
            var meet = SwapMeetShare / total;
            var around = (SwapMeetShare + middle) / total;
            return Sequence.Create()
                .ChainCallback(() => { taken.gameObject.SetActive(true); given.gameObject.SetActive(true); })
                .Chain(Tween.Custom(0f, 1f, SwapFlightTime * scale, t =>
                {
                    if (taken == null || given == null) return;
                    taken.position = SwapPosition(drawing.TakenStart, takenLanding.Position, centre, radius, 0f, t, meet, around, cue.Circles);
                    given.position = SwapPosition(drawing.GivenStart, givenLanding.Position, centre, radius, Mathf.PI, t, meet, around, cue.Circles);
                    taken.localScale = Vector3.one * SwapScale(takenLanding.Scale, t, around);
                    given.localScale = Vector3.one * SwapScale(givenLanding.Scale, t, around);
                    takenTrail?.Invoke(taken.position);
                    givenTrail?.Invoke(given.position);
                }, Ease.Linear))
                .ChainCallback(() =>
                {
                    Reveal(swapped.Taken.InstanceId);
                    Reveal(swapped.Given.InstanceId);
                    if (taken != null) Destroy(taken.gameObject);
                    if (given != null) Destroy(given.gameObject);
                    _effects.Play(drawing.Arrival);
                })
                .ChainDelay(0.5f * scale);
        }

        private static Vector3 SwapPosition(Vector3 start, Vector3 end, Vector3 centre, float radius, float side, float t,
            float meet, float around, bool circles)
        {
            var at = new Vector3(Mathf.Cos(side), Mathf.Sin(side), 0f) * radius;
            if (t < meet) return Vector3.Lerp(start, centre + at, Mathf.SmoothStep(0f, 1f, t / meet));
            if (t < around)
            {
                var angle = side + (circles ? Mathf.PI * 2f * (t - meet) / (around - meet) : 0f);
                return centre + new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * radius;
            }
            return Vector3.Lerp(centre + at, end, Mathf.SmoothStep(0f, 1f, (t - around) / (1f - around)));
        }

        private static float SwapScale(float landing, float t, float around) =>
            t < around ? Mathf.Lerp(SmallScale, HeldScale, Mathf.SmoothStep(0f, 1f, t / around))
                : Mathf.Lerp(HeldScale, landing, Mathf.SmoothStep(0f, 1f, (t - around) / (1f - around)));
    }
}
