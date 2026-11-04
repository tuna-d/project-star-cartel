using System.Collections;
using System.Linq;
using NUnit.Framework;
using StarCartel.Interaction;
using StarCartel.Presentation;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace StarCartel.Tests
{
    /// <summary>
    /// The moving layers behind the game (Sky Traffic, the horizon ambience) draw from Canvases of their own, so what moves
    /// there every frame does not rebuild the main game Canvas; the sky's draw order stays as it was.
    /// </summary>
    public class MovingLayerCanvasTests : PlayModeInputFixture
    {
        [TearDown] public void Cleanup() => GameLaunch.Setup = null;

        private static IEnumerator OpenGame()
        {
            GameLaunch.Setup = new GameSetup(2, seed: 7UL, openHands: true,
                seats: new[] { SeatKind.HumanPlayer, SeatKind.HumanPlayer });
            yield return PlayModeWait.LoadGameScene();
            yield return PlayModeWait.Until(() => Object.FindFirstObjectByType<SkyTraffic>() != null
                && Object.FindFirstObjectByType<HorizonAmbient>() != null && Object.FindFirstObjectByType<PlanetHorizon>() != null,
                "the backdrop layers to exist");
        }

        private static Canvas OwnCanvas(Component part)
        {
            var canvas = part.GetComponent<Canvas>();
            Assert.IsNotNull(canvas, $"{part.name} draws from a Canvas of its own.");
            Assert.IsFalse(canvas.isRootCanvas);
            return canvas;
        }

        [UnityTest]
        public IEnumerator SkyTrafficAndTheAmbience_HaveCanvasesOfTheirOwn_WithoutRaycasters()
        {
            yield return OpenGame();
            var traffic = Object.FindFirstObjectByType<SkyTraffic>();
            var ambient = Object.FindFirstObjectByType<HorizonAmbient>();

            foreach (var layer in new Component[] { traffic, ambient })
            {
                Assert.IsTrue(OwnCanvas(layer).overrideSorting);
                Assert.IsNull(layer.GetComponent<GraphicRaycaster>(), $"{layer.name} catches no clicks, so it needs no raycaster.");
            }
        }

        [UnityTest]
        public IEnumerator TheBackdrop_DrawsInTheOrderItHadBehindEverythingElse()
        {
            yield return OpenGame();
            var horizon = Object.FindFirstObjectByType<PlanetHorizon>();
            var root = horizon.GetComponentInParent<Canvas>().rootCanvas;
            var backdrop = OwnCanvas(horizon);
            var ambient = OwnCanvas(Object.FindFirstObjectByType<HorizonAmbient>());
            var traffic = OwnCanvas(Object.FindFirstObjectByType<SkyTraffic>());
            var rim = OwnCanvas(horizon.transform.Find("Planet rim"));

            var orders = new[] { backdrop, ambient, traffic, rim }.Select(c => c.sortingOrder).ToArray();
            CollectionAssert.AreEqual(orders.OrderBy(o => o).ToArray(), orders, "Table surface, ambience, Sky Traffic, planet rim: bottom to top.");
            Assert.AreEqual(4, orders.Distinct().Count());
            Assert.Less(orders.Max(), root.sortingOrder, "The whole backdrop stays behind the screen's own content.");
        }

        [UnityTest]
        public IEnumerator TheBackdropCanvases_KeepTheScreenSizeOfTheirContent()
        {
            yield return OpenGame();
            var horizon = Object.FindFirstObjectByType<PlanetHorizon>();
            var rim = (RectTransform)horizon.transform.Find("Planet rim");
            var sprite = rim.GetComponent<Image>().sprite;

            Assert.AreEqual(PlanetHorizon.RimSize(((RectTransform)horizon.transform).rect.size, sprite).x, rim.sizeDelta.x, 0.5f);
            Assert.AreEqual(horizon.GetComponentInParent<Canvas>().rootCanvas.scaleFactor, OwnCanvas(rim).scaleFactor, 0.0001f);
        }
    }
}
