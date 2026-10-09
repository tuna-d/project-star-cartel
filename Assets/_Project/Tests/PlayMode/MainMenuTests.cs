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
        public IEnumerator MenuTitle_IsTheWordmark_NotPlainText()
        {
            SceneManager.LoadScene(GameLaunch.MainMenuScene);
            yield return null;
            yield return null;

            var title = GameObject.Find("Title");
            Assert.IsNotNull(title, "The menu has a title.");
            var image = title.GetComponent<Image>();
            Assert.IsNotNull(image, "The title is the wordmark image.");
            Assert.IsNotNull(image.sprite, "The wordmark image has its sprite.");
            Assert.AreEqual("Wordmark", image.sprite.name);
            Assert.IsNull(title.GetComponent<TMP_Text>(), "The wordmark replaces the plain-text title.");
            var rect = ((RectTransform)title.transform).rect;
            Assert.AreEqual(image.sprite.rect.width / image.sprite.rect.height, rect.width / rect.height, 0.01f, "The wordmark keeps its proportions.");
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
