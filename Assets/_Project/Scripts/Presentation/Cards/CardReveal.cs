using UnityEngine;

namespace StarCartel.Presentation
{
    /// <summary>
    /// The one timing every reveal of a covered card shares (the payment Accordion and the lift of a card in a Vault row):
    /// how long it takes and the curve it follows (see <see cref="RevealMotion"/>). With Reduce Motion the card still moves,
    /// but evenly, without easing.
    /// </summary>
    public static class CardReveal
    {
        /// <summary>Seconds a card takes to slide or lift all the way into place, and to go all the way back.</summary>
        public const float Seconds = 0.22f;

        // The curve is cubic-bezier(0.2, 0.8, 0.3, 1): a fast start and a soft landing.
        private const float X1 = 0.2f, Y1 = 0.8f, X2 = 0.3f, Y2 = 1f;

        /// <summary>How far along its way a card is when <paramref name="time"/> (0 to 1) of the reveal time has passed.</summary>
        public static float Ease(float time)
        {
            if (time <= 0f) return 0f;
            if (time >= 1f) return 1f;
            // Solve x(u) = time for the curve's parameter u by bisection, then read y(u). x grows with u, so this converges.
            var low = 0f;
            var high = 1f;
            for (var i = 0; i < 20; i++)
            {
                var middle = (low + high) / 2f;
                if (Bezier(X1, X2, middle) < time) low = middle;
                else high = middle;
            }
            return Bezier(Y1, Y2, (low + high) / 2f);
        }

        /// <summary>One coordinate of the curve (from 0 to 1 with control values <paramref name="a"/> and <paramref name="b"/>) at parameter <paramref name="u"/>.</summary>
        private static float Bezier(float a, float b, float u)
        {
            var inverse = 1f - u;
            return 3f * inverse * inverse * u * a + 3f * inverse * u * u * b + u * u * u;
        }

        /// <summary>
        /// How far along its way a card is at <paramref name="progress"/> of a one-way ease-out: even with Reduce Motion, eased otherwise.
        /// For the one-way rises that are not a reveal (the pick value, the growth of a hovered card); a reveal uses <see cref="RevealMotion"/>.
        /// </summary>
        public static float Shape(float progress, bool reduceMotion) =>
            reduceMotion ? progress : 1f - (1f - progress) * (1f - progress);
    }

    /// <summary>
    /// How far a covered card is on its way between its two places (0 = in its place, 1 = moved out), for a card whose target may
    /// change at any time. One curve (<see cref="CardReveal.Ease"/>) in <see cref="CardReveal.Seconds"/> covers the whole way;
    /// when the target changes mid-way the card goes on from where it is now toward the new one, in the share of the time that
    /// the rest of the way is of the whole, so it never jumps and never restarts from rest.
    /// </summary>
    public struct RevealMotion
    {
        private float _from, _target, _elapsed, _duration;

        /// <summary>How far along it is, from 0 to 1.</summary>
        public float Value { get; private set; }

        /// <summary>True when the card is at <paramref name="target"/> and has nowhere left to go.</summary>
        public bool IsAt(float target) => Mathf.Approximately(Value, target) && Mathf.Approximately(_target, target);

        /// <summary>Moves on by <paramref name="deltaTime"/> seconds toward <paramref name="target"/> (0 or 1).</summary>
        public float Advance(float target, float deltaTime, bool reduceMotion)
        {
            if (!Mathf.Approximately(target, _target))
            {
                _from = Value;
                _target = target;
                _elapsed = 0f;
                _duration = CardReveal.Seconds * Mathf.Abs(target - _from);
            }
            if (_duration <= 0f) return Value;
            _elapsed += deltaTime;
            var time = Mathf.Clamp01(_elapsed / _duration);
            Value = Mathf.Lerp(_from, _target, reduceMotion ? time : CardReveal.Ease(time));
            return Value;
        }
    }
}
