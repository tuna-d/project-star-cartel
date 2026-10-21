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
    public class TurnBannerScreenTests : PlayModeInputFixture
    {
        private ScreenRenderer _renderer;

        [TearDown] public void Cleanup() => GameLaunch.Setup = null;

        private IEnumerator Open(bool portrait = false)
        {
            GameLaunch.Setup = new GameSetup(2, new[] { "Ada", "Grace" }, seed: 7UL, openHands: true,
                seats: new[] { SeatKind.HumanPlayer, SeatKind.HumanPlayer });
            SceneManager.LoadScene(GameLaunch.GameScene);
            yield return null;
            yield return null;
            var playback = Object.FindFirstObjectByType<EventPlayer>();
            for (var waited = 0f; playback.IsPlaying && waited < 30f; waited += Time.unscaledDeltaTime) yield return null;
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            _renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var layout = Object.FindFirstObjectByType<DeviceLayout>();
            var canvas = layout.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var width = portrait ? 720 : 1920;
            var height = portrait ? 1280 : 1080;
            layout.Simulate(portrait ? DevicePlatform.Mobile : DevicePlatform.Desktop, portrait ? 360f : 800f,
                new Vector2Int(width, height), new Rect(0f, 0f, width, height));
            ((RectTransform)canvas.transform).sizeDelta = new Vector2(width, height);
            yield return null;
            yield return null;
            Canvas.ForceUpdateCanvases();
        }

        [UnityTest]
        public IEnumerator Banner_ShowsActivePlayerUsedPlaysAndViewerSystems_WithoutHudStars([Values(false, true)] bool portrait)
        {
            yield return Open(portrait);
            var game = Scenarios.Find(Scenarios.OneMoveFromWinning).CreateGame();
            _renderer.Render(HotSeatSession.Start(game, openHands: true).Screen, false);
            yield return null;
            Assert.That(_renderer.TurnText.GetComponent<TMP_Text>().text, Does.EndWith("'S TURN"));
            var count = _renderer.TurnText.parent.Find("Systems count");
            Assert.IsNotNull(count, "The banner shows progress as a readable count.");
            Assert.AreEqual("SYSTEMS 2 / 3", count.GetComponent<TMP_Text>().text);
            Assert.IsNull(_renderer.TurnText.parent.Find("Complete Systems"), "The loose HUD stars are removed.");
            Assert.IsFalse(_renderer.GetComponentsInChildren<TMP_Text>().Any(t => t.text == "MY SYSTEMS"));
            var pips = _renderer.TurnText.parent.Find("Plays");
            Assert.AreEqual(3, pips.childCount);
            Assert.AreEqual(0, pips.Cast<Transform>().Count(p => p.name == "Used"));
            var player = new PlayerId(0);
            var card = game.ViewFor(player).Hand.Single(c => c.Definition.Id == "planet.draco");
            Assert.IsTrue(game.Execute(new PlacePlanet(player, card.InstanceId, StarSystemId.Draco)).Accepted);
            _renderer.Render(HotSeatSession.Start(game, openHands: true).Screen, false);
            yield return null;
            Assert.AreEqual("SYSTEMS 3 / 3", count.GetComponent<TMP_Text>().text);
            Assert.AreEqual(1, pips.Cast<Transform>().Count(p => p.name == "Used"));
        }
    }
}
