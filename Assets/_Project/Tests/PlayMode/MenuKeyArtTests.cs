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

            Assert.Less(MenuKeyArt.Offset(0, shift).x, MenuKeyArt.Offset(1, shift).x, "The mid layer moves more than the background.");
            Assert.Less(MenuKeyArt.Offset(1, shift).x, MenuKeyArt.Offset(2, shift).x, "The foreground moves most.");
            // The art is 12.5 % larger than the view; at the narrowest screen the margin is still wider than the largest shift.
            var narrowestMargin = (MenuKeyArt.LayerSize.x / MenuKeyArt.ViewSize.x - 1f) / 2f * 1280f;
            Assert.Less(MenuKeyArt.Reach[2], narrowestMargin, "No edge of a layer shows at the largest shift down to a 1280-wide canvas.");
        }

        [UnityTest]
        public IEnumerator MainMenu_ShowsTheThreeLayers_BehindTheTitleAndTheButtons()
        {
            SceneManager.LoadScene(GameLaunch.MainMenuScene);
            yield return null;
            yield return null;

            var art = Object.FindFirstObjectByType<MenuKeyArt>();
            Assert.IsNotNull(art, "The menu shows the key art.");
            var sprites = art.GetComponentsInChildren<Image>().Where(image => image.name.StartsWith("Key art ") && image.sprite != null).Select(image => image.sprite.name).ToArray();
            CollectionAssert.AreEqual(new[] { "menu.bg", "menu.core", "menu.fg" }, sprites, "Background, nebula core and foreground, back to front.");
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

            Set(mouse.position, new Vector2(Screen.width * 0.95f, Screen.height * 0.5f));
            // The shift eases by real time, and frames can be sub-millisecond in a batch run.
            var art = Object.FindFirstObjectByType<MenuKeyArt>();
            var until = Time.realtimeSinceStartup + 5f;
            while (art.Shift.x > -0.8f && Time.realtimeSinceStartup < until) yield return null;

            var layers = LayerRects();
            Assert.Less(layers[0].anchoredPosition.x, 0f, "A pointer at the right moves the art left.");
            Assert.Less(layers[2].anchoredPosition.x, layers[1].anchoredPosition.x, "The foreground moves more than the mid layer.");
            Assert.Less(layers[1].anchoredPosition.x, layers[0].anchoredPosition.x, "The mid layer moves more than the background.");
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

            foreach (var layer in LayerRects()) Assert.AreEqual(Vector2.zero, layer.anchoredPosition, "Reduce Motion stops the parallax.");
        }

        private static RectTransform[] LayerRects()
        {
            var art = Object.FindFirstObjectByType<MenuKeyArt>();
            return new[] { "Key art background", "Key art mid", "Key art foreground" }.Select(name => (RectTransform)art.transform.Find(name)).ToArray();
        }
    }
}
