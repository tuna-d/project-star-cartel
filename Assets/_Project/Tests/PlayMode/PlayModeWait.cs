using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using StarCartel.Presentation;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace StarCartel.Tests
{
    /// <summary>
    /// Waits for the state a PlayMode test is about to check instead of for a number of frames or seconds: each wait is bounded
    /// and fails the test with what it waited for when the state never arrives.
    /// </summary>
    internal static class PlayModeWait
    {
        /// <summary>How long a wait lasts at most, in real seconds.</summary>
        public const float Seconds = 30f;

        /// <summary>Waits until <paramref name="ready"/> holds, and fails the test naming <paramref name="what"/> when it does not within <paramref name="seconds"/>.</summary>
        public static IEnumerator Until(Func<bool> ready, string what, float seconds = Seconds)
        {
            var deadline = Time.realtimeSinceStartup + seconds;
            while (!ready() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(ready(), $"Timed out waiting for {what}.");
        }

        /// <summary>
        /// Loads the game scene and waits until its screen is drawn for the first time: the scene's own renderer (not the one of a
        /// scene that is still unloading) has drawn the viewer's hand. Its first playback may still be running.
        /// </summary>
        public static IEnumerator LoadGameScene()
        {
            var previous = Object.FindFirstObjectByType<ScreenRenderer>();
            SceneManager.LoadScene(GameLaunch.GameScene);
            yield return Until(() =>
            {
                var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
                return renderer != null && renderer != previous && Object.FindFirstObjectByType<EventPlayer>() != null
                    && HandIsDrawn(renderer);
            }, "the game screen to be drawn");
        }

        /// <summary>Waits until the first playback of the game scene has ended and its screen is drawn again.</summary>
        public static IEnumerator ForPlaybackToEnd()
        {
            var playback = Object.FindFirstObjectByType<EventPlayer>();
            yield return Until(() => !playback.IsPlaying, "the playback to end");
        }

        /// <summary>
        /// Waits for the screen to be drawn for a layout the test just simulated: when the layout (or safe area) changed, the game
        /// screen draws again on its own once nothing plays; when it did not, nothing is drawn again and there is nothing to wait for.
        /// </summary>
        /// <param name="layoutVersionBefore"><see cref="DeviceLayout.Version"/> before the simulation.</param>
        /// <param name="drawsBefore"><see cref="ScreenRenderer.DrawCount"/> before the simulation.</param>
        public static IEnumerator ForRedrawAfterSimulating(int layoutVersionBefore, int drawsBefore)
        {
            var layout = Object.FindFirstObjectByType<DeviceLayout>();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            if (layout.Version == layoutVersionBefore) yield break;
            yield return Until(() => renderer.DrawCount > drawsBefore, "the screen to be drawn again for the simulated layout");
        }

        /// <summary>Loads the game scene and waits until it is drawn and nothing plays.</summary>
        public static IEnumerator OpenGameScene()
        {
            yield return LoadGameScene();
            yield return ForPlaybackToEnd();
        }

        private static bool HandIsDrawn(ScreenRenderer renderer) => renderer.HandOf(renderer.Viewer).GetComponentsInChildren<CardView>().Length > 0;
    }
}
