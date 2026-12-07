using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using StarCartel.Presentation;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace StarCartel.Tests
{
    /// <summary>How to Play opened from the main menu, with a simulated mouse and keyboard.</summary>
    public class HowToPlayScreenTests : PlayModeInputFixture
    {
        private Mouse _mouse;
        private Keyboard _keyboard;

        [UnityTest]
        public IEnumerator ReferenceAt552By900_ShowsAllPointsBelowTheCards()
        {
            yield return OpenMainMenu();
            var menu = Object.FindFirstObjectByType<MainMenuScreen>();
            var canvas = menu.GetComponent<Canvas>();
            var scaler = canvas.GetComponent<CanvasScaler>();
            var scale = Mathf.Exp(Mathf.Lerp(Mathf.Log(552f / scaler.referenceResolution.x),
                Mathf.Log(900f / scaler.referenceResolution.y), scaler.matchWidthOrHeight));
            canvas.renderMode = RenderMode.WorldSpace;
            ((RectTransform)canvas.transform).sizeDelta = new Vector2(552f, 900f) / scale;
            menu.Rebuild();
            yield return PlayModeWait.Until(() => ButtonLabelled("HOW TO PLAY") != null, "the resized main menu");
            ButtonLabelled("HOW TO PLAY").onClick.Invoke();
            yield return PlayModeWait.Until(() => ButtonLabelled("Reference") != null, "the How to Play tabs");
            ButtonLabelled("Reference").onClick.Invoke();
            yield return PlayModeWait.Until(() => Shows("Three ways to play a card"), "the Reference page");
            Canvas.ForceUpdateCanvases();

            var viewport = (RectTransform)GameObject.Find("Page viewport").transform;
            var points = viewport.GetComponentsInChildren<TMP_Text>().Single(label => label.name == "Points");
            points.ForceMeshUpdate();
            Assert.That(points.text.Count(character => character == '•'), Is.EqualTo(4));
            Assert.That(points.isTextTruncated, Is.False);
            var text = BoundsIn(viewport, points.rectTransform);
            Assert.That(text.min.y, Is.GreaterThanOrEqualTo(viewport.rect.yMin - 0.01f), "All bullets fit above the viewport edge.");
            var cards = viewport.GetComponentsInChildren<CardView>();
            Assert.That(cards.Length, Is.EqualTo(3));
            foreach (var card in cards)
                Assert.That(BoundsIn(viewport, (RectTransform)card.transform).min.y, Is.GreaterThan(text.max.y));
        }

        private static Bounds BoundsIn(RectTransform viewport, RectTransform element)
        {
            var corners = new Vector3[4];
            element.GetWorldCorners(corners);
            var bounds = new Bounds(viewport.InverseTransformPoint(corners[0]), Vector3.zero);
            foreach (var corner in corners) bounds.Encapsulate(viewport.InverseTransformPoint(corner));
            return bounds;
        }

        [UnityTest]
        public IEnumerator HowToPlayFromTheMainMenu_HasAnOpaqueSurface()
        {
            yield return OpenMainMenu();
            yield return Click("HOW TO PLAY");

            var surface = Object.FindObjectsByType<Image>(FindObjectsSortMode.None).Single(image => image.name == "How to Play");
            yield return PlayModeWait.Until(() => surface.canvasRenderer.GetInheritedAlpha() == 1f, "How to Play to finish opening");
            Canvas.ForceUpdateCanvases();
            var texture = surface.sprite.texture;
            var opacity = texture.GetPixel(texture.width / 2, texture.height / 2).a
                * surface.color.a * surface.canvasRenderer.GetInheritedAlpha();
            Assert.That(opacity, Is.GreaterThanOrEqualTo(0.95f));
        }

        [UnityTest]
        public IEnumerator TheMainMenu_HasHowToPlay_BetweenStartGameAndSettings_OpeningAtPageOne()
        {
            yield return OpenMainMenu();

            var start = ButtonLabelled("LAUNCH");
            var howToPlay = ButtonLabelled("HOW TO PLAY");
            var settings = ButtonLabelled("SETTINGS");
            Assert.IsNotNull(howToPlay, "The main menu has a HOW TO PLAY button.");
            Assert.Less(X(start), X(howToPlay), "HOW TO PLAY comes after LAUNCH.");
            Assert.Less(X(howToPlay), X(settings), "HOW TO PLAY comes before SETTINGS.");

            yield return Click("HOW TO PLAY");

            Assert.IsTrue(Shows("Goal"), "How to Play opens at its first page.");
            Assert.IsTrue(Shows("1 / 6"), "The counter reads page 1 of the 6 Basics pages.");
            foreach (var tab in new[] { "Basics", "Reference" })
                Assert.IsNotNull(ButtonLabelled(tab), $"The tab list shows {tab}.");
            var heading = Object.FindObjectsByType<TMP_Text>(FindObjectsSortMode.None).Single(t => t.name == "Heading" && t.text == "HOW TO PLAY");
            heading.ForceMeshUpdate();
            Assert.IsFalse(heading.isTextTruncated, "The How to Play heading is shown in full.");
            Assert.LessOrEqual(heading.preferredWidth, heading.rectTransform.rect.width + 1f);

        }

        [UnityTest]
        public IEnumerator TheNextButton_TheArrowKeys_AndTheTabs_TurnThePages()
        {
            yield return OpenMainMenu();
            yield return Click("HOW TO PLAY");

            yield return Click((RectTransform)ButtonNamed("Next").transform);
            Assert.IsTrue(Shows("2 / 6") && Shows("Your Turn"), "Clicking > moves to page 2.");

            yield return Tap(_keyboard.rightArrowKey);
            Assert.IsTrue(Shows("3 / 6") && Shows("Planets & Star Systems"), "The right arrow key turns to the next page.");

            yield return Tap(_keyboard.leftArrowKey);
            Assert.IsTrue(Shows("2 / 6"), "The left arrow key turns to the previous page.");

            yield return Click("Reference");
            Assert.IsTrue(Shows("1 / 14") && Shows("Three ways to play a card"), "Clicking a tab opens its first page, counted within the tab.");

            yield return Tap(_keyboard.rightArrowKey);
            Assert.IsTrue(Shows("2 / 14") && Shows("Dual Planet"), "The arrow keys page within the Reference tab.");

            yield return Click("Basics");
            Assert.IsTrue(Shows("1 / 6") && Shows("Goal"), "Going back to Basics opens its first page.");
            yield return Tap(_keyboard.leftArrowKey);
            Assert.IsTrue(Shows("1 / 6"), "The first page has no page before it.");

            for (var i = 0; i < 8; i++) yield return Tap(_keyboard.rightArrowKey);
            Assert.IsTrue(Shows("6 / 6") && Shows("Raise Shields"), "Paging stops at the last Basics page and does not run on into Reference.");
        }

        [UnityTest]
        public IEnumerator EscapeAndTheX_CloseHowToPlay_BackToTheMainMenu()
        {
            yield return OpenMainMenu();
            yield return Click("HOW TO PLAY");
            yield return Click((RectTransform)ButtonNamed("Next").transform);

            yield return Tap(_keyboard.escapeKey);
            Assert.IsFalse(Shows("2 / 6"), "Escape closes How to Play.");
            Assert.IsNotNull(ButtonLabelled("LAUNCH"), "Back on the main menu.");

            yield return Click("HOW TO PLAY");
            Assert.IsTrue(Shows("1 / 6"), "How to Play opens at page 1 again.");

            yield return Click((RectTransform)ButtonNamed("Close").transform);
            Assert.IsFalse(Shows("1 / 6"), "The X closes How to Play.");
            Assert.IsNotNull(ButtonLabelled("LAUNCH"), "Back on the main menu.");
        }

        [UnityTest]
        public IEnumerator TheCardsOnAPage_CatchNoClicks()
        {
            yield return OpenMainMenu();
            yield return Click("HOW TO PLAY");

            var cards = Object.FindObjectsByType<CardView>(FindObjectsSortMode.None).Where(card => card.isActiveAndEnabled).ToArray();
            Assert.AreEqual(2, cards.Length, "The Goal page shows two cards.");
            foreach (var card in cards)
            {
                var rect = (RectTransform)card.transform;
                var hits = new List<RaycastResult>();
                EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current)
                {
                    position = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center)),
                }, hits);
                Assert.IsFalse(hits.Any(hit => hit.gameObject.transform.IsChildOf(card.transform)), $"{card.name} catches no pointer.");

                yield return Click(rect);
                yield return Click(rect, _mouse.rightButton);
                Assert.IsTrue(Shows("1 / 6") && Shows("Goal"), $"Clicking {card.name} leaves How to Play as it is.");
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

        private static float X(Component button)
        {
            var rect = (RectTransform)button.transform;
            return rect.TransformPoint(rect.rect.center).x;
        }

        private IEnumerator Tap(ButtonControl key)
        {
            Press(key);
            yield return null;
            Release(key);
            yield return null;
        }

        private IEnumerator Click(string label) => Click((RectTransform)ButtonLabelled(label).transform);

        private IEnumerator Click(RectTransform target, ButtonControl button = null)
        {
            button = button ?? _mouse.leftButton;
            Set(_mouse.position, RectTransformUtility.WorldToScreenPoint(null, target.TransformPoint(target.rect.center)));
            yield return null;
            Press(button);
            yield return null;
            Release(button);
            yield return null;
            yield return null;
        }
    }
}
