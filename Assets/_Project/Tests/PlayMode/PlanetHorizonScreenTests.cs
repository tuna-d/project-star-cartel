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
        public IEnumerator AmbientSky_IsVisibleInBothLayouts_AndStopsUnderReduceMotion([Values(false, true)] bool portrait)
        {
            GameLaunch.Setup = new GameSetup(2, seed: 7UL, openHands: true,
                seats: new[] { SeatKind.HumanPlayer, SeatKind.HumanPlayer });
            SceneManager.LoadScene(GameLaunch.GameScene);
            yield return null;
            yield return null;
            var playback = Object.FindFirstObjectByType<EventPlayer>();
            for (var elapsed = 0f; playback.IsPlaying && elapsed < 30f; elapsed += Time.unscaledDeltaTime) yield return null;
            Assert.IsFalse(playback.IsPlaying);
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var layout = Object.FindFirstObjectByType<DeviceLayout>();
            var width = portrait ? 720 : 1920;
            var height = portrait ? 1280 : 1080;
            layout.Simulate(portrait ? DevicePlatform.Mobile : DevicePlatform.Desktop, portrait ? 360f : 800f,
                new Vector2Int(width, height), new Rect(0f, 0f, width, height));
            yield return null;
            var sky = Object.FindFirstObjectByType<PlanetHorizon>().transform.Find("Ambient sky");
            Assert.IsNotNull(sky, "The distant planet, moon, asteroids, comets and satellite fill the sky.");
            var pictures = sky.GetComponentsInChildren<Image>();
            foreach (var name in new[] { "Ringed planet", "Ambient moon", "Asteroid 1", "Comet 1", "Comet 2", "Satellite", "Satellite light", "Horizon glow" })
                Assert.IsTrue(pictures.Any(image => image.name == name && image.isActiveAndEnabled && image.sprite != null), name);
            Assert.IsTrue(pictures.All(image => !image.raycastTarget), "The sky leaves every control reachable.");

            var parts = sky.GetComponentsInChildren<RectTransform>();
            renderer.ReduceMotion = false;
            var before = parts.Select(part => part.position).ToArray();
            yield return new WaitForSecondsRealtime(0.3f);
            Assert.IsTrue(parts.Where((part, i) => Vector3.Distance(before[i], part.position) > 0.05f).Any(),
                "Ambient objects drift while motion is enabled.");

            renderer.ReduceMotion = true;
            yield return null;
            var positions = parts.Select(part => part.position).ToArray();
            var rotations = parts.Select(part => part.localRotation).ToArray();
            var scales = parts.Select(part => part.localScale).ToArray();
            var colours = pictures.Select(picture => picture.color).ToArray();
            yield return new WaitForSecondsRealtime(0.3f);
            for (var i = 0; i < parts.Length; i++)
            {
                Assert.AreEqual(positions[i], parts[i].position, parts[i].name);
                Assert.AreEqual(rotations[i], parts[i].localRotation, parts[i].name);
                Assert.AreEqual(scales[i], parts[i].localScale, parts[i].name);
            }
            CollectionAssert.AreEqual(colours, pictures.Select(picture => picture.color).ToArray(),
                "The satellite light and all glows also stop changing.");
        }

        [UnityTest]
        public IEnumerator DeckDiscardPileAndWarpRing_ReplaceThePilesAndEndTurn()
        {
            GameLaunch.Setup = new GameSetup(2, new[] { "Ada", "Grace" }, seed: 7UL, openHands: true, seats: new[] { SeatKind.HumanPlayer, SeatKind.HumanPlayer });
            SceneManager.LoadScene(GameLaunch.GameScene);
            yield return null;
            yield return null;
            var playback = Object.FindFirstObjectByType<EventPlayer>();
            for (var elapsed = 0f; playback.IsPlaying && elapsed < 30f; elapsed += Time.unscaledDeltaTime) yield return null;
            Assert.IsFalse(playback.IsPlaying);
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            Assert.IsNotNull(renderer.DrawPile.Find("Deck card"), "The draw pile is a deck.");
            Assert.IsNotNull(renderer.DiscardPile.Find("Empty discard"), "The empty discard pile is a dashed outline.");
            var warp = renderer.GetComponentsInChildren<Button>().Single(b => b.name == "EndTurn");
            Assert.IsNotNull(warp.transform.Find("Warp ring"));
            Assert.IsTrue(renderer.GetComponentsInChildren<TMP_Text>().Any(t => t.text == "DECK"));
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
