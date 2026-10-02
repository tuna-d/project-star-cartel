using System.Collections;
using System.Linq;
using NUnit.Framework;
using StarCartel.Presentation;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace StarCartel.Tests
{
    /// <summary>The MainMenu scene as a player uses it, with a simulated mouse.</summary>
    public class MainMenuTests : InputTestFixture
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

            var nameFields = Object.FindObjectsByType<TMP_InputField>(FindObjectsSortMode.None)
                .Where(field => field.transform.parent.name == "Name").ToArray();
            Assert.AreEqual(2, nameFields.Length, "A new game has two seats.");
            foreach (var field in nameFields)
            {
                var rect = (RectTransform)field.transform;
                Set(mouse.position, RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center)));
                yield return null;
                Press(mouse.leftButton);
                yield return null;
                Release(mouse.leftButton);
                yield return null;
                yield return null;

                var seat = field.transform.parent.parent.name;
                Assert.IsTrue(field.isFocused, $"Clicking {seat}'s name field focuses it.");
                Assert.IsNotNull(field.GetComponentInChildren<TMP_SelectionCaret>(), $"{seat}'s name field shows a caret.");

                field.text = "";
                foreach (var character in "Ada") field.ProcessEvent(new Event { type = EventType.KeyDown, character = character });
                yield return null;
                Assert.AreEqual("Ada", field.text, $"Typing goes into {seat}'s name field.");
            }
        }
    }
}
