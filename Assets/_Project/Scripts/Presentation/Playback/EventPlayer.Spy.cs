using System;
using System.Collections.Generic;
using System.Linq;
using PrimeTween;
using StarCartel.GameCore;
using StarCartel.Interaction;
using UnityEngine;
using UnityEngine.UI;

namespace StarCartel.Presentation
{
    public sealed partial class EventPlayer
    {
        /// <summary>How long a Spy Satellite's trip takes at normal speed: it flies out, beams the Planet up and carries it back.</summary>
        private const float SatelliteTripTime = 1.9f;

        /// <summary>The shares of the trip at which the satellite has arrived above the Planet, the beam has lifted the Planet and the carrying starts.</summary>
        private const float SatelliteArrivedShare = 0.3f;

        private const float SatelliteLiftedShare = 0.5f;

        private const float SatelliteCarryShare = 0.58f;

        /// <summary>How high above its Planet the satellite hovers, and how far above the satellite's middle the lifted Planet hangs, in canvas units.</summary>
        private const float SatelliteHover = 80f;

        private const float SatelliteHang = 24f;

        private sealed class SatelliteDrawing
        {
            public Vector3 Launch;
            public Vector3 PlanetStart;
            public FeedbackCue Cue;
            public IReadOnlyList<FeedbackCue> Arrival;
        }

        private readonly Dictionary<PlanetStolen, SatelliteDrawing> _satellites = new Dictionary<PlanetStolen, SatelliteDrawing>();

        /// <summary>Playback starts: where each satellite launches from and where its Planet is are read now, before the next render replaces them.</summary>
        private void PrepareSatellites()
        {
            _satellites.Clear();
            for (var i = 0; i < _events.Count; i++)
            {
                if (!(_events[i] is PlanetStolen stolen)) continue;
                var cue = _cues[i].Single(c => c.Motion == MotionCueKind.SpySatellite);
                _satellites[stolen] = new SatelliteDrawing
                {
                    Launch = screenRenderer.PlanetGroupBefore(stolen.Player, stolen.System, cue.GroupIndex)
                        ?? Centre(screenRenderer.PlanetGroupOf(stolen.Player, stolen.System, cue.GroupIndex)),
                    PlanetStart = screenRenderer.PlanetGroupBefore(stolen.Card)
                        ?? screenRenderer.PlanetGroupBefore(stolen.Victim, stolen.System, 0)
                        ?? Centre(screenRenderer.TableOf(stolen.Victim)),
                    Cue = cue,
                    Arrival = _cues[i].Where(IsArrivalCue).ToArray(),
                };
            }
        }

        /// <summary>
        /// A small satellite launches from the thief's matching Planet Group, flies to the Planet, hovers and beams it up, then
        /// carries it back to the thief's group, where the arrival cues (burst, "+1 Planet", Tax, completions) play. Reduce Motion
        /// leaves out the trail, the beam's flicker and the burst; the satellite and the Planet still move.
        /// </summary>
        private Sequence MoveSatellite(PlanetStolen stolen)
        {
            var drawing = _satellites[stolen];
            var cue = drawing.Cue;
            var scale = cue.DurationScale;
            var satellite = screenRenderer.CreateSatellite(flightLayer);
            var beam = screenRenderer.CreateBeam(flightLayer);
            var planet = screenRenderer.CreateGhost(stolen.Card, flightLayer);
            satellite.SetAsLastSibling();
            var landing = Target(stolen.Card, screenRenderer.PlanetGroupOf(stolen.Player, stolen.System, cue.GroupIndex));
            var up = Vector3.up * flightLayer.lossyScale.y;
            var hover = SatelliteHover * up;
            var hang = SatelliteHang * up;
            var launch = drawing.Launch;
            var start = drawing.PlanetStart;
            Action<Vector3> trail = null;
            if (cue.LeavesTrail)
            {
                _sparks ??= new PaymentSparks(screenRenderer, flightLayer);
                trail = _sparks.NewTrail();
            }
            var flicker = !_feedback.ReduceMotion;
            satellite.position = launch;
            planet.position = start;
            planet.localScale = Vector3.one * SmallScale;
            satellite.gameObject.SetActive(false);
            beam.gameObject.SetActive(false);
            planet.gameObject.SetActive(false);

            return Sequence.Create()
                .ChainCallback(() =>
                {
                    satellite.gameObject.SetActive(true);
                    planet.gameObject.SetActive(true);
                })
                .Chain(Tween.Custom(0f, 1f, SatelliteTripTime * scale, t =>
                {
                    if (satellite == null || planet == null || beam == null) return;
                    Vector3 at, carried;
                    if (t < SatelliteArrivedShare)
                    {
                        at = Vector3.Lerp(launch, start + hover, Mathf.SmoothStep(0f, 1f, t / SatelliteArrivedShare));
                        carried = start;
                    }
                    else if (t < SatelliteLiftedShare)
                    {
                        at = start + hover;
                        carried = Vector3.Lerp(start, at - hang, Mathf.SmoothStep(0f, 1f, (t - SatelliteArrivedShare) / (SatelliteLiftedShare - SatelliteArrivedShare)));
                    }
                    else if (t < SatelliteCarryShare)
                    {
                        at = start + hover;
                        carried = at - hang;
                    }
                    else
                    {
                        var s = Mathf.SmoothStep(0f, 1f, (t - SatelliteCarryShare) / (1f - SatelliteCarryShare));
                        carried = Vector3.Lerp(start + hover - hang, landing.Position, s);
                        at = carried + hang;
                    }
                    satellite.position = at;
                    planet.position = carried;
                    var held = t >= SatelliteArrivedShare;
                    beam.gameObject.SetActive(held);
                    if (held) PlaceBeam(beam, at, carried, flicker, t);
                    var size = t < SatelliteLiftedShare ? SmallScale : Mathf.Lerp(SmallScale, landing.Scale,
                        Mathf.SmoothStep(0f, 1f, (t - SatelliteCarryShare) / (1f - SatelliteCarryShare)));
                    planet.localScale = Vector3.one * Mathf.Max(size, SmallScale);
                    trail?.Invoke(at);
                }, Ease.Linear))
                .ChainCallback(() =>
                {
                    Reveal(stolen.Card.InstanceId);
                    if (satellite != null) Destroy(satellite.gameObject);
                    if (beam != null) Destroy(beam.gameObject);
                    if (planet != null) Destroy(planet.gameObject);
                    _effects.Play(drawing.Arrival);
                })
                .ChainDelay(0.5f * scale);
        }

        /// <summary>The beam stretched from the satellite down to the Planet it lifts; it flickers unless Reduce Motion is on.</summary>
        private void PlaceBeam(Image beam, Vector3 from, Vector3 to, bool flicker, float t)
        {
            var rect = beam.rectTransform;
            rect.position = (from + to) / 2f;
            rect.sizeDelta = new Vector2(10f, Vector3.Distance(from, to) / flightLayer.lossyScale.y);
            var alpha = flicker ? 0.3f + 0.15f * Mathf.Sin(t * 120f) : 0.35f;
            beam.color = CardPalette.WithAlpha(Tokens.Colors.Accent, alpha);
        }
    }
}
