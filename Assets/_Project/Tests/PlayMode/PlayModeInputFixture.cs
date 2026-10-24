using System;
using System.Reflection;
using UnityEngine.InputSystem;

namespace StarCartel.Tests
{
    /// <summary>
    /// An <see cref="InputTestFixture"/> whose simulated input clock starts at the real input clock's time.
    /// <para>
    /// In the Editor the Input System discards every state event timestamped between leaving Edit Mode and entering Play
    /// Mode, a window it records on the real input clock (seconds since the Editor started). The fixture's own clock
    /// starts at zero and moves 1/60 s every frame, so after some hundreds of frames it runs into that window, and the
    /// mouse moves and clicks a test makes there are silently dropped. How many frames that takes depends on how long
    /// the Editor took to start and how fast batchmode runs frames, which made UI tests fail on some runs only.
    /// Starting the clock at the real clock's time, which is past Play Mode entry, keeps it out of the window.
    /// </para>
    /// </summary>
    public abstract class PlayModeInputFixture : InputTestFixture
    {
        public override void Setup()
        {
            var realInputTime = RealInputTime();
            base.Setup();
            currentTime = realInputTime;
        }

        /// <summary>Waits until the Vault Shelf, if one is opening, has laid its cards in place and they can be picked.</summary>
        protected static System.Collections.IEnumerator ShelfSettled()
        {
            var renderer = UnityEngine.Object.FindFirstObjectByType<StarCartel.Presentation.ScreenRenderer>();
            for (var waited = 0f; renderer != null && renderer.VaultShelf != null && !renderer.VaultShelf.IsSettled && waited < 5f;
                waited += UnityEngine.Time.unscaledDeltaTime)
                yield return null;
        }

        /// <summary>The real input clock, which Unity keeps internal: <c>UnityEngineInternal.Input.NativeInputSystem.currentTime</c>.</summary>
        private static double RealInputTime()
        {
            var clock = Type.GetType("UnityEngineInternal.Input.NativeInputSystem, UnityEngine.InputModule")
                ?.GetProperty("currentTime", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            if (clock == null)
                throw new InvalidOperationException("NativeInputSystem.currentTime was not found; this Unity version moved the real input clock.");
            return (double)clock.GetValue(null);
        }
    }
}
