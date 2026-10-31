using System.Collections;
using System.Linq;
using NUnit.Framework;
using StarCartel.Interaction;
using StarCartel.Presentation;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace StarCartel.Tests
{
    /// <summary>The splash the game opens on, and the fades and panel transitions between its screens.</summary>
    public class SplashAndTransitionTests : PlayModeInputFixture
    {
        private const float Patience = 6f;

        [UnityTest]
        public IEnumerator Launching_ShowsEclipseOutlineWordmarkAndHorizon([Values(false, true)] bool portrait)
        {
            SceneManager.LoadScene(GameLaunch.SplashScene);
            yield return null;
            yield return null;

            Assert.AreEqual(GameLaunch.SplashScene, SceneManager.GetActiveScene().name);
            var splash = Object.FindFirstObjectByType<SplashScreen>();
            Assert.IsNotNull(splash, "The splash scene runs the splash.");
            splash.enabled = false;
            var canvas = splash.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var canvasRect = (RectTransform)canvas.transform;
            canvasRect.sizeDelta = portrait ? new Vector2(720f, 1280f) : new Vector2(1920f, 1080f);
            canvasRect.localScale = Vector3.one;
            yield return null;
            yield return WaitSeconds(1.2f);
            Canvas.ForceUpdateCanvases();
            var sprites = Object.FindObjectsByType<Image>(FindObjectsSortMode.None).Select(image => image.sprite != null ? image.sprite.name : null).ToArray();
            CollectionAssert.Contains(sprites, "Eclipse", "The emblem is the single replaceable Eclipse sprite.");
            CollectionAssert.DoesNotContain(sprites, "Emblem");
            CollectionAssert.DoesNotContain(sprites, "Wordmark");
            var title = splash.GetComponentsInChildren<TMP_Text>().Single(t => t.text == "STAR CARTEL");
            Assert.That(title.font.name, Does.Contain("Orbitron"));
            Assert.GreaterOrEqual(title.characterSpacing, 18f, "The wordmark has the mockup's wide tracking.");
            Assert.AreEqual(0f, title.fontSharedMaterial.GetColor("_FaceColor").a, 0.001f);
            Assert.Greater(title.fontSharedMaterial.GetFloat("_OutlineWidth"), 0f);
            Assert.IsTrue(title.fontSharedMaterial.HasProperty("_GlowOuter"), "The shader supports a real glow.");
            Assert.IsTrue(title.fontSharedMaterial.IsKeywordEnabled("GLOW_ON"));
            title.ForceMeshUpdate();
            Assert.IsFalse(title.isTextTruncated, "The whole wordmark fits in both layouts.");
            var backdrop = splash.GetComponentsInChildren<TableSurface>().Single();
            var rim = backdrop.transform.Find("Planet rim").GetComponent<Image>();
            Assert.AreEqual("planet-rim", rim.sprite.texture.name);
            var rimRect = rim.rectTransform;
            Assert.AreEqual(0f, rimRect.anchoredPosition.x, 0.1f);
            Assert.GreaterOrEqual(rimRect.rect.width, canvasRect.rect.width);
            Assert.IsFalse(splash.GetComponentsInChildren<Image>().Any(i => i.sprite != null && i.sprite.name.StartsWith("menu.")),
                "The splash uses the game-screen horizon instead of the old menu key art.");
        }

        [UnityTest]
        public IEnumerator Splash_WithoutInput_GoesToTheMainMenuAfterAboutTwoSeconds()
        {
            SceneManager.LoadScene(GameLaunch.SplashScene);
            yield return null;
            var start = Time.realtimeSinceStartup;

            yield return UntilScene(GameLaunch.MainMenuScene);

            Assert.GreaterOrEqual(Time.realtimeSinceStartup - start, SplashScreen.Duration, "The logo animation plays out.");
            Assert.Less(Time.realtimeSinceStartup - start, SplashScreen.Duration + 2f);
        }

        [UnityTest]
        public IEnumerator Splash_AnyKey_SkipsToTheMainMenu()
        {
            SceneManager.LoadScene(GameLaunch.SplashScene);
            yield return null;
            yield return null;
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var start = Time.realtimeSinceStartup;

            Press(keyboard.qKey);
            yield return null;
            Release(keyboard.qKey);

            yield return UntilScene(GameLaunch.MainMenuScene);
            Assert.Less(Time.realtimeSinceStartup - start, SplashScreen.Duration, "A key press does not wait for the animation.");
            yield return null;
            Assert.IsNotNull(Object.FindFirstObjectByType<MainMenuScreen>());
        }

        [UnityTest]
        public IEnumerator Splash_AMouseClick_SkipsToTheMainMenu()
        {
            SceneManager.LoadScene(GameLaunch.SplashScene);
            yield return null;
            yield return null;
            var mouse = InputSystem.AddDevice<Mouse>();

            Press(mouse.leftButton);
            yield return null;
            Release(mouse.leftButton);

            yield return UntilScene(GameLaunch.MainMenuScene);
        }

        [UnityTest]
        public IEnumerator LeavingTheGame_FadesToTheMainMenuInsteadOfCutting()
        {
            GameLaunch.Setup = new GameSetup(2, seed: 7UL);
            SceneManager.LoadScene(GameLaunch.GameScene);
            yield return null;
            yield return null;

            GameLaunch.ToMainMenu();
            yield return null;
            Assert.AreEqual(GameLaunch.GameScene, SceneManager.GetActiveScene().name, "The scene is not cut away at once.");
            Assert.IsTrue(ScreenFade.IsFading);

            var darkestBeforeTheChange = 0f;
            var start = Time.realtimeSinceStartup;
            while (SceneManager.GetActiveScene().name != GameLaunch.MainMenuScene && Time.realtimeSinceStartup - start < Patience)
            {
                darkestBeforeTheChange = Mathf.Max(darkestBeforeTheChange, ScreenFade.Alpha);
                yield return null;
            }
            Assert.AreEqual(GameLaunch.MainMenuScene, SceneManager.GetActiveScene().name);
            Assert.Greater(darkestBeforeTheChange, 0.5f, "The screen fades to the background colour before the scene changes.");

            start = Time.realtimeSinceStartup;
            while (ScreenFade.IsFading && Time.realtimeSinceStartup - start < Patience) yield return null;
            Assert.IsFalse(ScreenFade.IsFading, "The new scene fades in.");
            Assert.AreEqual(0f, ScreenFade.Alpha);
        }

        [UnityTest]
        public IEnumerator MainMenu_SettingsFadesInAndOut()
        {
            SceneManager.LoadScene(GameLaunch.MainMenuScene);
            yield return null;
            yield return null;

            ButtonLabelled("SETTINGS").onClick.Invoke();
            yield return null;
            var settings = GameObject.Find("Settings page").GetComponent<CanvasGroup>();
            Assert.IsNotNull(settings, "The Settings page is faded as a whole.");
            Assert.Less(settings.alpha, 1f, "Settings starts from transparent instead of popping in.");
            yield return WaitSeconds(PanelMotion.OpenDuration + 0.2f);
            Assert.AreEqual(1f, settings.alpha, 0.001f);

            ButtonLabelled("BACK").onClick.Invoke();
            yield return null;
            Assert.IsFalse(Shows("AI SPEED"), "Back closes Settings at once.");
            var closing = GameObject.Find(PanelMotion.ClosingName);
            Assert.IsNotNull(closing, "The closed page fades out.");
            Assert.IsEmpty(closing.GetComponentsInChildren<Selectable>(), "A closing page cannot be clicked.");
            yield return WaitSeconds(PanelMotion.CloseDuration + 0.2f);
            Assert.IsNull(GameObject.Find(PanelMotion.ClosingName), "The faded page is gone.");
        }

        [UnityTest]
        public IEnumerator MainMenu_HowToPlayFadesIn()
        {
            SceneManager.LoadScene(GameLaunch.MainMenuScene);
            yield return null;
            yield return null;

            ButtonLabelled("HOW TO PLAY").onClick.Invoke();
            yield return null;
            var page = GameObject.Find("How to Play page").GetComponent<CanvasGroup>();
            Assert.Less(page.alpha, 1f);
            yield return WaitSeconds(PanelMotion.OpenDuration + 0.2f);
            Assert.AreEqual(1f, page.alpha, 0.001f);
        }

        [UnityTest]
        public IEnumerator PauseMenu_FadesInAndOut()
        {
            GameLaunch.Setup = new GameSetup(2, seed: 7UL);
            SceneManager.LoadScene(GameLaunch.GameScene);
            yield return null;
            yield return null;

            var pause = Object.FindFirstObjectByType<PauseScreen>();
            pause.Open();
            yield return null;
            var page = GameObject.Find("Pause page").GetComponent<CanvasGroup>();
            Assert.Less(page.alpha, 1f, "The pause menu starts from transparent.");
            yield return WaitSeconds(PanelMotion.OpenDuration + 0.2f);
            Assert.AreEqual(1f, page.alpha, 0.001f);
            Assert.IsTrue(Shows("PAUSED"));

            pause.Back();
            yield return null;
            Assert.IsFalse(Shows("PAUSED"), "Resuming closes the menu at once.");
            Assert.IsNotNull(GameObject.Find(PanelMotion.ClosingName), "The closed menu fades out.");
            yield return WaitSeconds(PanelMotion.CloseDuration + 0.2f);
            Assert.IsNull(GameObject.Find(PanelMotion.ClosingName));
        }

        private static IEnumerator UntilScene(string scene)
        {
            var start = Time.realtimeSinceStartup;
            while (SceneManager.GetActiveScene().name != scene && Time.realtimeSinceStartup - start < Patience) yield return null;
            Assert.AreEqual(scene, SceneManager.GetActiveScene().name, $"The {scene} scene opens.");
        }

        private static IEnumerator WaitSeconds(float seconds)
        {
            var start = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - start < seconds) yield return null;
        }

        private static Button ButtonLabelled(string label) => Object.FindObjectsByType<Button>(FindObjectsSortMode.None)
            .First(button => button.GetComponentInChildren<TMP_Text>()?.text == label);

        private static bool Shows(string text) =>
            Object.FindObjectsByType<TMP_Text>(FindObjectsSortMode.None).Any(label => label.isActiveAndEnabled && label.text == text);
    }
}
