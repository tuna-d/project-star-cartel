using System.Collections;
using System.Linq;
using NUnit.Framework;
using StarCartel.Presentation;
using StarCartel.Interaction;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace StarCartel.Tests
{
    public class CreditsScreenTests : PlayModeInputFixture
    {
        private Mouse _mouse;
        private Keyboard _keyboard;

        [UnityTest]
        public IEnumerator CreditsOpenFromTheMenuAndCloseWithEscapeOrX()
        {
            yield return OpenMainMenu();
            Assert.IsNotNull(ButtonLabelled("CREDITS"));
            yield return Click("CREDITS");
            Assert.IsTrue(Shows("Orbitron"));
            Assert.IsTrue(Shows("DESIGN & DEVELOPMENT"));
            Assert.IsTrue(Shows("Tunahan Demirel"));
            Assert.IsNotNull(ButtonLabelled("github.com/tuna-d"));
            yield return Tap(_keyboard.escapeKey);
            yield return new WaitForSecondsRealtime(0.4f);
            Assert.IsFalse(Shows("Orbitron"), "Escape is also Android's back input.");
            yield return Click("CREDITS");
            yield return Click((RectTransform)ButtonNamed("Close").transform);
            yield return new WaitForSecondsRealtime(0.4f);
            Assert.IsFalse(Shows("Orbitron"));
            Assert.IsNotNull(ButtonLabelled("LAUNCH"));
        }

        [UnityTest]
        public IEnumerator DeveloperLink_OpensTheGitHubProfile()
        {
            string opened = null;
            yield return OpenMainMenu();
            var canvas = Object.FindFirstObjectByType<MainMenuScreen>().GetComponent<Canvas>();
            var font = canvas.GetComponentInChildren<TMP_Text>().font;
            var style = new UiStyle(font, font, font, null);
            var root = Ui.Stretch(Ui.Rect("Test Credits", canvas.transform));
            new CreditsPanel(style, Resources.Load<CreditsData>("Credits"), () => { }, url => opened = url).Build(root);

            var link = ButtonLabelled("github.com/tuna-d");
            Assert.IsNotNull(link);
            yield return Click((RectTransform)link.transform);
            Assert.AreEqual("https://github.com/tuna-d", opened);
        }
        [UnityTest]
        public IEnumerator TheMenuShowsTheSharedReleaseVersion()
        {
            yield return OpenMainMenu();
            Assert.IsTrue(Shows("v" + ReleaseVersion.Current));
            Assert.AreEqual(ReleaseVersion.Current, Application.version, "The player settings use the shared release version.");
        }
        [UnityTest]
        public IEnumerator TheCreditsAssetSuppliesAllEntriesAndLongListsScroll()
        {
            var data = Resources.Load<CreditsData>("Credits");
            Assert.IsNotNull(data);
            CollectionAssert.IsSubsetOf(new[] { "Orbitron", "Rajdhani", "PrimeTween", "Unity" }, data.entries.Select(entry => entry.item));
            var original = data.entries;
            try
            {
                data.entries = Enumerable.Range(0, 30).Select(i => new CreditsData.Entry
                {
                    section = "Test section",
                    item = "Sample " + i,
                    authorOrSource = "Sample author/source",
                    licence = "Sample licence",
                }).ToArray();
                yield return OpenMainMenu();
                yield return Click("CREDITS");
                yield return new WaitForSecondsRealtime(PanelMotion.OpenDuration + 0.1f);
                Assert.IsTrue(Shows("Test section"));
                Assert.IsTrue(Shows("Sample 0") && Shows("Sample 29"));
                Assert.IsTrue(Shows("Sample author/source") && Shows("Sample licence"));
                Assert.IsFalse(Shows("Orbitron"), "The screen has no hard-coded attributions.");
                var scroll = Object.FindFirstObjectByType<ScrollRect>();
                Assert.Greater(scroll.content.rect.height, scroll.viewport.rect.height);
                Set(_mouse.position, RectTransformUtility.WorldToScreenPoint(null, scroll.viewport.TransformPoint(scroll.viewport.rect.center)));
                yield return null;
                Set(_mouse.scroll, new Vector2(0f, -120f));
                yield return null;
                Set(_mouse.scroll, Vector2.zero);
                yield return null;
                Assert.Less(scroll.verticalNormalizedPosition, 1f, "The mouse wheel reveals entries below the viewport.");
            }
            finally
            {
                data.entries = original;
            }
        }

        [UnityTest]
        public IEnumerator Credits_AttributeBothMainMenuFontsWithTheirOpenFontLicence()
        {
            yield return OpenMainMenu();
            yield return Click("CREDITS");
            yield return new WaitForSecondsRealtime(PanelMotion.OpenDuration + 0.1f);

            foreach (var fontName in new[] { "Audiowide", "Titillium Web" })
            {
                var fontLabel = Object.FindObjectsByType<TMP_Text>(FindObjectsSortMode.None)
                    .SingleOrDefault(label => label.isActiveAndEnabled && label.text == fontName);
                Assert.IsNotNull(fontLabel, $"Credits lists {fontName}.");
                Assert.IsTrue(fontLabel.transform.parent.GetComponentsInChildren<TMP_Text>()
                    .Any(label => label.text == "SIL Open Font License 1.1"), $"{fontName} has its licence.");
            }
        }
        private IEnumerator OpenMainMenu()
        {
            SceneManager.LoadScene(GameLaunch.MainMenuScene);
            yield return null;
            yield return null;
            _mouse = InputSystem.AddDevice<Mouse>();
            _keyboard = InputSystem.AddDevice<Keyboard>();
            // The input module picks up the mouse added after it was enabled.
            var module = Object.FindFirstObjectByType<InputSystemUIInputModule>();
            module.enabled = false;
            module.enabled = true;
            yield return null;
        }

        private static bool Shows(string text) =>
            Object.FindObjectsByType<TMP_Text>(FindObjectsSortMode.None).Any(label => label.isActiveAndEnabled && label.text == text);

        private static Button ButtonLabelled(string label) =>
            Object.FindObjectsByType<Button>(FindObjectsSortMode.None)
                .FirstOrDefault(b => b.isActiveAndEnabled && b.LabelText() == label);

        private static Button ButtonNamed(string name) =>
            Object.FindObjectsByType<Button>(FindObjectsSortMode.None).First(b => b.isActiveAndEnabled && b.name == name);

        private IEnumerator Tap(ButtonControl key)
        {
            Press(key);
            yield return null;
            Release(key);
            yield return null;
        }

        private IEnumerator Click(string label) => Click((RectTransform)ButtonLabelled(label).transform);

        private IEnumerator Click(RectTransform target)
        {
            Set(_mouse.position, RectTransformUtility.WorldToScreenPoint(null, target.TransformPoint(target.rect.center)));
            yield return null;
            Press(_mouse.leftButton);
            yield return null;
            Release(_mouse.leftButton);
            yield return null;
            yield return null;
        }
    }
}
