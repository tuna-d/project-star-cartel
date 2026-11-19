using PrimeTween;
using UnityEngine;

namespace StarCartel.Presentation
{
    internal static class TweenSetup
    {
        // Leave room for a five-player Table and overlapping card flights, Payment Ledger effects and UI transitions.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSplashScreen)]
        private static void ReserveTweens() => PrimeTweenConfig.SetTweensCapacity(512);

        // Ending a UI transition at its current value is expected when input interrupts it.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void ConfigureWarnings() => PrimeTweenConfig.warnEndValueEqualsCurrent = false;
    }
}
