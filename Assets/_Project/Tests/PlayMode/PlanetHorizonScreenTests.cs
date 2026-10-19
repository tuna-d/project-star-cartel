using System.Collections;
using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;
using StarCartel.Presentation;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace StarCartel.Tests
{
    public class PlanetHorizonScreenTests : PlayModeInputFixture
    {
        [TearDown] public void Cleanup() => GameLaunch.Setup = null;

        [UnityTest]
        public IEnumerator Portal_KeepsSpinningUnderReduceMotion_WhileItsGlowPulseStops()
        {
            GameLaunch.Setup = new GameSetup(2, new[] { "Ada", "Grace" }, seed: 7UL, openHands: true,
                seats: new[] { SeatKind.HumanPlayer, SeatKind.HumanPlayer });
            SceneManager.LoadScene(GameLaunch.GameScene);
            yield return null;
            yield return null;
            var playback = Object.FindFirstObjectByType<EventPlayer>();
            for (var elapsed = 0f; playback.IsPlaying && elapsed < 30f; elapsed += Time.unscaledDeltaTime) yield return null;
            Assert.IsFalse(playback.IsPlaying);
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            // The final playback redraw retires its previous portal until the end of the frame.
            yield return null;
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            renderer.ReduceMotion = false;
            var portal = renderer.DrawPile.GetComponentsInChildren<Image>().Single(i => i.name == "Portal");
            var count = renderer.GetComponentsInChildren<TMP_Text>().Single(t => t.text.StartsWith("DRAW  "));
            var drawCount = count.text;
            // Sample several times so the assertion does not depend on the pulse's starting phase.
            var faintest = 1f;
            var brightest = 0f;
            for (var sample = 0; sample < 8; sample++)
            {
                yield return new WaitForSecondsRealtime(0.1f);
                faintest = Mathf.Min(faintest, portal.color.a);
                brightest = Mathf.Max(brightest, portal.color.a);
            }
            Assert.Greater(brightest - faintest, 0.03f, "The portal's glow breathes while full motion is enabled.");
            renderer.ReduceMotion = true;
            yield return null;
            var rotation = portal.transform.localRotation;
            var opacity = portal.color.a;
            yield return new WaitForSecondsRealtime(0.4f);
            Assert.Greater(Quaternion.Angle(rotation, portal.transform.localRotation), 1f,
                "Reduce Motion preserves the portal's slow spin.");
            Assert.AreEqual(opacity, portal.color.a, 0.001f, "Reduce Motion leaves the glow steady.");
            Assert.AreEqual(drawCount, count.text, "Decorative motion leaves the draw count unchanged.");
        }

        [UnityTest]
        public IEnumerator PortalMoonAndWarpRing_ReplaceThePilesAndEndTurn()
        {
            GameLaunch.Setup = new GameSetup(2, new[] { "Ada", "Grace" }, seed: 7UL, openHands: true, seats: new[] { SeatKind.HumanPlayer, SeatKind.HumanPlayer });
            SceneManager.LoadScene(GameLaunch.GameScene);
            yield return null;
            yield return null;
            var playback = Object.FindFirstObjectByType<EventPlayer>();
            for (var elapsed = 0f; playback.IsPlaying && elapsed < 30f; elapsed += Time.unscaledDeltaTime) yield return null;
            Assert.IsFalse(playback.IsPlaying);
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            Assert.IsNotNull(renderer.DrawPile.Find("Portal"), "The draw pile is a portal.");
            Assert.IsNotNull(renderer.DiscardPile.Find("Moon"), "The discard pile is a moon.");
            Assert.IsEmpty(renderer.DiscardPile.GetComponentsInChildren<CardView>(), "Card faces are inside the moon drawer.");
            var warp = renderer.GetComponentsInChildren<Button>().Single(b => b.name == "EndTurn");
            Assert.IsNotNull(warp.transform.Find("Warp ring"));
            Assert.IsTrue(renderer.GetComponentsInChildren<TMP_Text>().Any(t => t.text.StartsWith("DRAW  ")));
            Assert.IsFalse(renderer.HandOf(new PlayerId(0)).GetComponentsInChildren<Image>().Any(i => i.name == "Background"));
            warp.onClick.Invoke();
            yield return null;
            Assert.That(renderer.TurnText.GetComponent<TMP_Text>().text, Does.Contain("Grace"));
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var won = Scenarios.Find(Scenarios.OneMoveFromWinning).CreateGame();
            renderer.Render(HotSeatSession.Start(won, openHands: true).Screen, false);
            yield return null;
            var stars = renderer.TurnText.parent.Find("Complete Systems").GetComponentsInChildren<Image>();
            Assert.AreEqual(3, stars.Length, "Complete Systems are visible star images rather than font-dependent glyphs.");
            Assert.IsTrue(stars.All(star => star.sprite != null && star.enabled && star.gameObject.activeInHierarchy));
            Assert.AreEqual(2, stars.Count(t => t.color == Tokens.Colors.Accent));
            var player = new PlayerId(0);
            var draco = won.ViewFor(player).Hand.Single(c => c.Definition.Id == "planet.draco");
            Assert.IsTrue(won.Execute(new PlacePlanet(player, draco.InstanceId, StarSystemId.Draco)).Accepted);
            renderer.Render(HotSeatSession.Start(won, openHands: true).Screen, false);
            yield return null;
            Assert.AreEqual(3, stars.Count(t => t.color == Tokens.Colors.Accent));

        }
    }
}
