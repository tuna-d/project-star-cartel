using UnityEngine;

namespace StarCartel.Presentation
{
    /// <summary>
    /// The one timing every reveal of a covered card shares (the payment Accordion and the lift of a card in a Vault row):
    /// how long it takes and how it eases. With Reduce Motion the card still moves, but evenly, without easing.
    /// </summary>
    public static class CardReveal
    {
        /// <summary>Seconds a card takes to slide or lift into place, and to go back.</summary>
        public const float Seconds = 0.18f;

        /// <summary>Moves <paramref name="progress"/> toward <paramref name="target"/> (0 or 1) by <paramref name="deltaTime"/>.</summary>
        public static float Advance(float progress, float target, float deltaTime) =>
            Mathf.MoveTowards(progress, target, deltaTime / Seconds);

        /// <summary>How far along its way a card is at <paramref name="progress"/>: even with Reduce Motion, eased out otherwise.</summary>
        public static float Shape(float progress, bool reduceMotion) =>
            reduceMotion ? progress : 1f - (1f - progress) * (1f - progress);
    }
}
