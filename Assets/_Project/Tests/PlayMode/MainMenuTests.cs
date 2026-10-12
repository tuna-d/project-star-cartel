using System.Collections;
using System.Linq;
using NUnit.Framework;
using StarCartel.Presentation;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.TestTools;

namespace StarCartel.Tests
{
    /// <summary>The MainMenu scene as a player uses it, with a simulated mouse.</summary>
    public class MainMenuTests : PlayModeInputFixture
    {
        [UnityTest]
        public IEnumerator EverySeatsNameField_CanBeClickedAndTypedInto()
        {
            SceneManager.LoadScene(GameLaunch.MainMenuScene);
            yield return null;
            yield return null;
            var mouse = InputSystem.AddDevice<Mouse>();
            // The input module picks up the mouse added after it was enabled.
            var module = Object.FindFirstObjectByType<InputSystemUIInputModule>();
            module.enabled = false;
            module.enabled = true;

            var fivePlayers = Object.FindObjectsByType<Button>(FindObjectsSortMode.None)
                .First(button => button.GetComponentInChildren<TMP_Text>().text == "5");
            yield return Click(mouse, (RectTransform)fivePlayers.transform);

            var nameFields = Object.FindObjectsByType<TMP_InputField>(FindObjectsSortMode.None)
                .Where(field => field.transform.parent.name == "Name").ToArray();
            Assert.AreEqual(5, nameFields.Length, "Every seat of a five-player game, the Human Player's and the AI Players', has a name field.");
            foreach (var field in nameFields)
            {
                yield return Click(mouse, (RectTransform)field.transform);

                var seat = field.transform.parent.parent.name;
                Assert.IsTrue(field.isFocused, $"Clicking {seat}'s name field focuses it.");
                Assert.IsNotNull(field.GetComponentInChildren<TMP_SelectionCaret>(), $"{seat}'s name field shows a caret.");

                field.text = "";
                foreach (var character in "Ada") field.ProcessEvent(new Event { type = EventType.KeyDown, character = character });
                yield return null;
                Assert.AreEqual("Ada", field.text, $"Typing goes into {seat}'s name field.");
            }
        }

        [UnityTest]
        public IEnumerator MenuTitle_UsesAudiowidePlainText()
        {
            SceneManager.LoadScene(GameLaunch.MainMenuScene);
            yield return null;
            yield return null;

            var title = GameObject.Find("Title");
            Assert.IsNotNull(title);
            var text = title.GetComponent<TMP_Text>();
            Assert.IsNotNull(text, "The title is plain text.");
            Assert.AreEqual("STAR CARTEL", text.text);
            Assert.AreEqual("Audiowide-Regular SDF", text.font.name);
            Assert.AreEqual("2FE6C4", ColorUtility.ToHtmlStringRGB(text.color));
            Assert.IsNull(title.GetComponent<Image>(), "No wordmark sprite is shown.");
        }

        [UnityTest]
        public IEnumerator MenuSubtitle_UsesTitilliumWebWithItsOriginalText()
        {
            SceneManager.LoadScene(GameLaunch.MainMenuScene);
            yield return null;
            yield return null;

            var subtitle = GameObject.Find("Tagline").GetComponent<TMP_Text>();
            Assert.AreEqual("Collect three Complete Systems to rule the galaxy.", subtitle.text);
            Assert.AreEqual("TitilliumWeb-Regular SDF", subtitle.font.name);
        }

        [UnityTest]
        public IEnumerator TopButtons_StandClearOfTheTitle()
        {
            SceneManager.LoadScene(GameLaunch.MainMenuScene);
            yield return null;
            yield return null;

            var titleCorners = new Vector3[4];
            ((RectTransform)GameObject.Find("Title").transform).GetWorldCorners(titleCorners);
            var titleTop = titleCorners[1].y;
            var scale = GameObject.Find("Title").GetComponentInParent<Canvas>().rootCanvas.transform.lossyScale.y;
            foreach (var label in new[] { "CREDITS", "HOW TO PLAY", "SETTINGS" })
            {
                var button = Object.FindObjectsByType<Button>(FindObjectsSortMode.None)
                    .First(b => b.GetComponentInChildren<TMP_Text>()?.text == label);
                var corners = new Vector3[4];
                ((RectTransform)button.transform).GetWorldCorners(corners);
                Assert.Greater((corners[0].y - titleTop) / scale, 20f, $"{label} stands clear of the title's top edge.");
            }
        }

        [UnityTest]
        public IEnumerator StartGame_IsFullyOnScreen()
        {
            SceneManager.LoadScene(GameLaunch.MainMenuScene);
            yield return null;
            yield return null;

            var start = Object.FindObjectsByType<Button>(FindObjectsSortMode.None)
                .First(b => b.GetComponentInChildren<TMP_Text>()?.text == "START GAME");
            var corners = new Vector3[4];
            ((RectTransform)start.transform).GetWorldCorners(corners);
            var canvas = start.GetComponentInParent<Canvas>().rootCanvas;
            var bounds = ((RectTransform)canvas.transform).rect;
            var scale = canvas.transform.lossyScale.y;
            Assert.GreaterOrEqual(corners[0].y, 0f, "START GAME's bottom edge is on screen.");
            Assert.LessOrEqual(corners[1].y, bounds.height * scale + 0.5f, "START GAME's top edge is on screen.");
        }

        private IEnumerator Click(Mouse mouse, RectTransform target)
        {
            Set(mouse.position, RectTransformUtility.WorldToScreenPoint(null, target.TransformPoint(target.rect.center)));
            yield return null;
            Press(mouse.leftButton);
            yield return null;
            Release(mouse.leftButton);
            yield return null;
            yield return null;
        }
    }
}
