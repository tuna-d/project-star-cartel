using System.Collections;
using System.Linq;
using NUnit.Framework;
using StarCartel.Presentation;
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
    /// <summary>The pause menu on the Game scene and the Settings screen on the MainMenu scene, with a simulated mouse and keyboard.</summary>
    public class PauseMenuScreenTests : PlayModeInputFixture
    {
        private Mouse _mouse;
        private Keyboard _keyboard;

        [UnityTest]
        public IEnumerator Escape_PausesTheGame_AndClosesThePauseMenuAgain()
        {
            yield return Open(GameLaunch.GameScene);

            yield return Tap(_keyboard.escapeKey);
            Assert.IsTrue(Shows("PAUSED"), "Escape opens the pause menu.");
            Assert.AreEqual(0f, Time.timeScale, "Nothing moves in the game while it is paused.");

            yield return Tap(_keyboard.escapeKey);
            Assert.IsFalse(Shows("PAUSED"), "Escape closes the pause menu again.");
            Assert.AreEqual(1f, Time.timeScale);
        }

        [UnityTest]
        public IEnumerator ThePauseButton_OpensTheMenu_AndMainMenuAsksForConfirmation()
        {
            yield return Open(GameLaunch.GameScene);

            var pause = Object.FindObjectsByType<Button>(FindObjectsSortMode.None).First(button => button.name == "Pause");
            yield return Click((RectTransform)pause.transform);
            Assert.IsTrue(Shows("PAUSED"), "The pause button opens the pause menu.");

            yield return Click("MAIN MENU");
            Assert.IsTrue(Shows("MAIN MENU?"), "Main Menu asks before leaving the game.");

            yield return Click("STAY");
            Assert.IsTrue(Shows("PAUSED"), "Staying returns to the pause menu.");

            yield return Click("QUIT");
            Assert.IsTrue(Shows("QUIT?"), "Quit asks before quitting.");

            yield return Tap(_keyboard.escapeKey);
            yield return Click("SETTINGS");
            Assert.IsTrue(Shows("AI SPEED"), "Settings opens from the pause menu.");

            yield return Click("BACK");
            yield return Click("RESUME");
            Assert.IsFalse(Shows("PAUSED"));
            Assert.AreEqual(1f, Time.timeScale);
        }

        [UnityTest]
        public IEnumerator TheMainMenu_OpensTheSettingsScreen()
        {
            yield return Open(GameLaunch.MainMenuScene);

            yield return Click("SETTINGS");
            Assert.IsTrue(Shows("AI SPEED") && Shows("AUTO END TURN"), "The main menu opens the Settings screen.");

            yield return Click("BACK");
            Assert.IsFalse(Shows("AI SPEED"), "Back closes it.");
        }

        private IEnumerator Open(string scene)
        {
            SceneManager.LoadScene(scene);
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

        private IEnumerator Tap(ButtonControl key)
        {
            Press(key);
            yield return null;
            Release(key);
            yield return null;
        }

        private IEnumerator Click(string label)
        {
            var button = Object.FindObjectsByType<Button>(FindObjectsSortMode.None)
                .First(b => b.isActiveAndEnabled && b.GetComponentInChildren<TMP_Text>()?.text == label);
            yield return Click((RectTransform)button.transform);
        }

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
