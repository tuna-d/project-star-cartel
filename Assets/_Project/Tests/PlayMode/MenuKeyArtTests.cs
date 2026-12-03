using System.Collections;
using System.Linq;
using NUnit.Framework;
using StarCartel.Presentation;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace StarCartel.Tests
{
    /// <summary>The main menu's layered key art and parallax, with a separate game horizon on the splash.</summary>
    public class MenuKeyArtTests : PlayModeInputFixture
    {
        private bool _reduceMotion;

        public override void Setup()
        {
            base.Setup();
            _reduceMotion = GameLaunch.Settings.ReduceMotion;
        }

        public override void TearDown()
        {
            GameLaunch.Settings.ReduceMotion = _reduceMotion;
            base.TearDown();
        }

        [Test]
        public void Target_UnderReduceMotion_IsStill()
        {
            Assert.AreEqual(Vector2.zero, MenuKeyArt.Target(new Vector2(0.8f, -0.4f), 12f, reduceMotion: true));
            Assert.AreEqual(Vector2.zero, MenuKeyArt.Target(null, 12f, reduceMotion: true));
        }

        [Test]
        public void Target_WithAPointer_HeadsAwayFromIt()
        {
            var target = MenuKeyArt.Target(new Vector2(0.5f, -1f), 3f, reduceMotion: false);

            Assert.AreEqual(-0.5f, target.x, 0.001f);
            Assert.AreEqual(1f, target.y, 0.001f);
        }

        [Test]
        public void Target_WithoutAPointer_DriftsSlowlyWithinBounds()
        {
            var previous = MenuKeyArt.Target(null, 0f, reduceMotion: false);
            for (var time = 0.5f; time < 200f; time += 0.5f)
            {
                var target = MenuKeyArt.Target(null, time, reduceMotion: false);
                Assert.LessOrEqual(Mathf.Abs(target.x), 1f);
                Assert.LessOrEqual(Mathf.Abs(target.y), 1f);
                Assert.Less((target - previous).magnitude, 0.06f, "The drift is slow.");
                previous = target;
            }
        }

        [Test]
        public void Offset_GrowsWithTheLayersNearness_AndStaysInsideTheArtsMargin()
        {
            var shift = Vector2.one;
            for (var layer = 1; layer < 6; layer++)
                Assert.Greater(MenuKeyArt.Offset(layer, shift).x, MenuKeyArt.Offset(layer - 1, shift).x);

            Assert.Less(MenuKeyArt.Offset(0, shift).x, MenuKeyArt.Offset(1, shift).x, "The station moves more than the background.");
            Assert.Less(MenuKeyArt.Offset(1, shift).x, MenuKeyArt.Offset(2, shift).x, "The foreground moves most.");
            // The art is 12.5 % larger than the view; at the narrowest screen the margin is still wider than the largest shift.
            var narrowestMargin = (MenuKeyArt.LayerSize.x / MenuKeyArt.ViewSize.x - 1f) / 2f * 1280f;
            Assert.Less(MenuKeyArt.Reach[5], narrowestMargin, "No edge of a layer shows at the largest shift down to a 1280-wide canvas.");
        }

        [UnityTest]
        public IEnumerator MainMenu_ShowsTheSixArenaLayers_BehindTheTitleAndTheButtons()
        {
            SceneManager.LoadScene(GameLaunch.MainMenuScene);
            yield return null;
            yield return null;

            var art = Object.FindFirstObjectByType<MenuKeyArt>();
            Assert.IsNotNull(art, "The menu shows the key art.");
            var sprites = art.GetComponentsInChildren<Image>().Where(image => image.name.StartsWith("Key art ") && image.sprite != null).Select(image => image.sprite.name).ToArray();
            CollectionAssert.AreEqual(new[] { "menu.bg", "menu.station", "menu.gasgiant", "menu.moon", "menu.horizon", "menu.fg" }, sprites, "The six Horizon Arena images, back to front.");
            Assert.IsNotNull(art.transform.Find("Key art scrim"), "A scrim keeps the text readable over the art.");
            var title = GameObject.Find("Title").transform;
            Assert.Less(art.transform.GetSiblingIndex(), title.GetSiblingIndex(), "The wordmark is drawn over the art.");
            Assert.AreEqual(0, art.transform.GetSiblingIndex(), "The art is the backmost thing in the menu.");
        }

        [UnityTest]
        public IEnumerator Splash_ShowsTheGameHorizon_WithoutMenuKeyArt()
        {
            SceneManager.LoadScene(GameLaunch.SplashScene);
            yield return null;
            yield return null;

            Assert.IsNull(Object.FindFirstObjectByType<MenuKeyArt>(), "The splash has its own horizon backdrop.");
            var backdrop = Object.FindFirstObjectByType<SplashScreen>().GetComponentsInChildren<TableSurface>().Single();
            var rim = backdrop.transform.Find("Planet rim").GetComponent<Image>();
            Assert.AreEqual("planet-rim", rim.sprite.texture.name, "The game-screen planet is present behind the logo.");
        }

        [UnityTest]
        public IEnumerator Layers_FollowThePointer_DeeperLayersLessThanNearerOnes()
        {
            GameLaunch.Settings.ReduceMotion = false;
            var mouse = InputSystem.AddDevice<Mouse>();
            SceneManager.LoadScene(GameLaunch.MainMenuScene);
            yield return null;
            yield return null;

            var before = LayerRects().Select(layer => layer.anchoredPosition).ToArray();
            Set(mouse.position, new Vector2(Screen.width * 0.95f, Screen.height * 0.5f));
            // The shift eases by real time, and frames can be sub-millisecond in a batch run.
            var art = Object.FindFirstObjectByType<MenuKeyArt>();
            var until = Time.realtimeSinceStartup + 5f;
            while (art.Shift.x > -0.8f && Time.realtimeSinceStartup < until) yield return null;

            var layers = LayerRects();
            Assert.Less(layers[0].anchoredPosition.x, 0f, "A pointer at the right moves the art left.");
            for (var i = 1; i < layers.Length; i++)
                Assert.Less(layers[i].anchoredPosition.x - before[i].x, layers[i - 1].anchoredPosition.x - before[i - 1].x, "Nearer layers move further left.");
        }

        [UnityTest]
        public IEnumerator ReduceMotion_HoldsTheLayersStill()
        {
            GameLaunch.Settings.ReduceMotion = true;
            var mouse = InputSystem.AddDevice<Mouse>();
            SceneManager.LoadScene(GameLaunch.MainMenuScene);
            yield return null;
            yield return null;

            Set(mouse.position, new Vector2(Screen.width * 0.95f, Screen.height * 0.1f));
            var until = Time.realtimeSinceStartup + 1f;
            while (Time.realtimeSinceStartup < until) yield return null;

            var layers = LayerRects();
            var positions = layers.Select(layer => layer.anchoredPosition).ToArray();
            yield return new WaitForSecondsRealtime(0.2f);
            CollectionAssert.AreEqual(positions, layers.Select(layer => layer.anchoredPosition).ToArray(), "Reduce Motion stops drift and parallax without changing placement.");
        }

        [UnityTest]
        public IEnumerator Arena_LandmarksStayVisibleAtTheirOwnEdges([Values(false, true)] bool portrait)
        {
            GameLaunch.Settings.ReduceMotion = true;
            SceneManager.LoadScene(GameLaunch.MainMenuScene);
            yield return null;
            yield return null;
            var menu = Object.FindFirstObjectByType<MainMenuScreen>();
            var canvas = menu.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var canvasRect = (RectTransform)canvas.transform;
            canvasRect.sizeDelta = portrait ? new Vector2(1080, 2340) : new Vector2(1920, 1080);
            Canvas.ForceUpdateCanvases();
            menu.Rebuild();
            yield return null;
            var layers = LayerRects();
            Assert.Less(layers[1].anchoredPosition.x, 0, "Station at the left.");
            Assert.Greater(layers[2].anchoredPosition.x, 0, "Gas giant at the right.");
            Assert.Less(layers[3].anchoredPosition.x, 0, "Moon at the left.");
            foreach (var layer in layers.Skip(1).Take(3))
            {
                var bounds = new Rect(layer.anchoredPosition - layer.sizeDelta / 2, layer.sizeDelta);
                Assert.IsTrue(bounds.Overlaps(canvasRect.rect), layer.name + " remains on screen.");
            }
            Assert.Less(layers[4].anchoredPosition.y, 0, "The horizon fills the bottom.");
        }

        private static RectTransform[] LayerRects()
        {
            var art = Object.FindFirstObjectByType<MenuKeyArt>();
            return new[] { "Key art background", "Key art station", "Key art gas giant", "Key art moon", "Key art horizon", "Key art foreground" }.Select(name => (RectTransform)art.transform.Find(name)).ToArray();
        }
    }
}
