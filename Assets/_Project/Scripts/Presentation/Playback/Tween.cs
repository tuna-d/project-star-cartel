using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace StarCartel.Presentation
{
    /// <summary>How fast tweens run: <see cref="Speed"/> times real time, or straight to their end once <see cref="Skipping"/>.</summary>
    public sealed class PlaybackClock
    {
        public float Speed { get; set; } = 1f;
        public bool Skipping { get; set; }
    }

    /// <summary>
    /// A small in-house tween helper (no external packages, ADR-0002): each tween is a coroutine that eases a value
    /// from 0 to 1 over a duration on a <see cref="PlaybackClock"/> and yields once per frame, so tweens can be run one
    /// after another or side by side with <see cref="Together"/>.
    /// </summary>
    public static class Tween
    {
        /// <summary>How long one card takes to move.</summary>
        public const float MoveDuration = 0.3f;

        /// <summary>Calls <paramref name="step"/> with an eased progress from 0 to 1 over <paramref name="duration"/> seconds; always ends on 1.</summary>
        public static IEnumerator Run(float duration, PlaybackClock clock, Action<float> step)
        {
            var progress = 0f;
            while (progress < 1f && !clock.Skipping)
            {
                step(EaseOutCubic(progress));
                yield return null;
                progress += Time.deltaTime * clock.Speed / Mathf.Max(duration, 0.0001f);
            }
            step(1f);
        }

        /// <summary>Moves <paramref name="target"/>'s pivot from <paramref name="from"/> to <paramref name="to"/>, in world space.</summary>
        public static IEnumerator Move(Transform target, Vector3 from, Vector3 to, float duration, PlaybackClock clock) =>
            Run(duration, clock, t => target.position = Vector3.LerpUnclamped(from, to, t));

        /// <summary>Scales <paramref name="target"/> uniformly from <paramref name="from"/> to <paramref name="to"/>.</summary>
        public static IEnumerator Scale(Transform target, float from, float to, float duration, PlaybackClock clock) =>
            Run(duration, clock, t =>
            {
                var scale = Mathf.LerpUnclamped(from, to, t);
                target.localScale = new Vector3(scale, scale, 1f);
            });

        /// <summary>Fades <paramref name="target"/> from alpha <paramref name="from"/> to <paramref name="to"/>.</summary>
        public static IEnumerator Fade(CanvasGroup target, float from, float to, float duration, PlaybackClock clock) =>
            Run(duration, clock, t => target.alpha = Mathf.LerpUnclamped(from, to, t));

        /// <summary>Waits <paramref name="seconds"/> of playback time.</summary>
        public static IEnumerator Wait(float seconds, PlaybackClock clock) => Run(seconds, clock, _ => { });

        /// <summary>Runs <paramref name="tweens"/> side by side until the last one ends; null entries are left out.</summary>
        public static IEnumerator Together(IEnumerable<IEnumerator> tweens)
        {
            var running = new List<IEnumerator>();
            foreach (var tween in tweens)
                if (tween != null) running.Add(tween);
            while (running.Count > 0)
            {
                for (var i = running.Count - 1; i >= 0; i--)
                    if (!Step(running[i])) running.RemoveAt(i);
                if (running.Count > 0) yield return null;
            }
        }

        public static IEnumerator Together(params IEnumerator[] tweens) => Together((IEnumerable<IEnumerator>)tweens);

        /// <summary>Runs <paramref name="tweens"/> one after another.</summary>
        public static IEnumerator Sequence(params IEnumerator[] tweens)
        {
            foreach (var tween in tweens)
                while (tween != null && Step(tween)) yield return null;
        }

        /// <summary>Advances a tween by one frame, stepping into the tweens it yields; false once it has ended.</summary>
        private static bool Step(IEnumerator tween)
        {
            if (tween.Current is IEnumerator inner && Step(inner)) return true;
            return tween.MoveNext();
        }

        private static float EaseOutCubic(float t)
        {
            var inverse = 1f - Mathf.Clamp01(t);
            return 1f - inverse * inverse * inverse;
        }
    }
}
