using PrimeTween;
using UnityEngine;

namespace StarCartel.Presentation
{
    internal static class TweenSetup
    {
        // The five-player AI-only baseline (seed 1, Normal) peaked at 798 live tweens.
        // Reserve 1.5 times that peak, rounded up to the next power of two.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSplashScreen)]
        private static void ReserveTweens() => PrimeTweenConfig.SetTweensCapacity(2048);

        // Input interrupts UI transitions (a click while a panel fades, a card dropped mid-flight), and the tween the interrupted
        // state ends then runs from the value it already shows. That is expected and the result is right, so PrimeTween's
        // warning about it is muted for the whole game. Durations scaled by a cue (which can reach zero) go through Tweens instead.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void ConfigureWarnings() => PrimeTweenConfig.warnEndValueEqualsCurrent = false;
    }

    /// <summary>
    /// Tweens whose duration is scaled by a cue and so can be zero: a zero-length tween is a plain assignment of its end value
    /// (PrimeTween warns about zero-length tweens), and a zero-length pause is no pause.
    /// </summary>
    internal static class Tweens
    {
        /// <summary>Chains a 0 to 1 tween that calls <paramref name="apply"/> each frame; with no duration, calls it once with 1.</summary>
        public static Sequence ChainCustom(this Sequence sequence, float duration, System.Action<float> apply, Ease ease = Ease.Default) =>
            duration > 0f ? sequence.Chain(Tween.Custom(0f, 1f, duration, apply, ease)) : sequence.ChainCallback(() => apply(1f));

        /// <summary>Chains a pause of <paramref name="seconds"/>, or nothing when there is none.</summary>
        public static Sequence ChainPause(this Sequence sequence, float seconds) => seconds > 0f ? sequence.ChainDelay(seconds) : sequence;
    }
}
