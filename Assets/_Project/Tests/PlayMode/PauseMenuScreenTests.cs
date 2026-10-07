using System.Collections;
using System.Linq;
using NUnit.Framework;
using StarCartel.Interaction;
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

        [TearDown]
        public void ForgetSetup() => GameLaunch.Setup = null;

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
        public IEnumerator HowToPlay_OpensAtPageOne_AndEscapeAndXReturnToThePauseMenu()
        {
            yield return Open(GameLaunch.GameScene);
            yield return Tap(_keyboard.escapeKey);
            yield return Click("HOW TO PLAY");

            Assert.IsTrue(Shows("Goal") && Shows("1 / 22"));
            Assert.AreEqual(0f, Time.timeScale);
            yield return Tap(_keyboard.rightArrowKey);
            Assert.IsTrue(Shows("2 / 22"));
            yield return Tap(_keyboard.leftArrowKey);
            Assert.IsTrue(Shows("1 / 22"));

            yield return Tap(_keyboard.escapeKey);
            Assert.IsTrue(Shows("PAUSED"));
            Assert.IsFalse(Shows("1 / 22"));
            Assert.AreEqual(0f, Time.timeScale);

            yield return Click("HOW TO PLAY");
            yield return Click("Actions");
            Assert.IsTrue(Shows("11 / 22"));
            yield return Click("X");
            Assert.IsTrue(Shows("PAUSED"));
            Assert.AreEqual(0f, Time.timeScale);

            yield return Click("HOW TO PLAY");
            Assert.IsTrue(Shows("1 / 22"), "Every opening starts at page 1.");
            yield return Click("X");
            yield return Tap(_keyboard.escapeKey);
            Assert.AreEqual(1f, Time.timeScale);
        }

        [UnityTest]
        public IEnumerator HowToPlay_KeepsTheHumanPlayersTurnTimerStill_UntilResuming()
        {
            GameLaunch.Setup = new GameSetup(2, seed: 7UL, turnTimer: 60);
            yield return Open(GameLaunch.GameScene);
            yield return FinishPlayback();
            yield return Tap(_keyboard.escapeKey);
            yield return Click("HOW TO PLAY");
            var turn = Object.FindObjectsByType<TMP_Text>(FindObjectsSortMode.None)
                .Single(label => label.name == "Turn");
            var pausedTime = turn.text;
            StringAssert.Contains(":", pausedTime, "The Turn Timer is displayed.");

            yield return new WaitForSecondsRealtime(1.5f);
            Assert.AreEqual(pausedTime, turn.text, "Reading How to Play costs no time.");

            yield return Click("X");
            yield return Click("RESUME");
            yield return new WaitForSecondsRealtime(1.5f);
            Assert.AreNotEqual(pausedTime, turn.text, "The Turn Timer runs again after resuming.");
        }

        [UnityTest]
        public IEnumerator HowToPlay_KeepsAIPlayersStill_EvenAfterTheirDelayAndTheSpeedUpKey()
        {
            GameLaunch.Setup = new GameSetup(2, seed: 7UL, aiPlayersOnly: true);
            yield return Open(GameLaunch.GameScene);
            yield return FinishPlayback();
            yield return Tap(_keyboard.escapeKey);
            yield return Click("HOW TO PLAY");
            var log = Object.FindFirstObjectByType<MoveLogView>();
            var before = log.GetComponentsInChildren<TMP_Text>().Select(label => label.text).ToArray();

            yield return Tap(_keyboard.spaceKey);
            yield return new WaitForSecondsRealtime(3f);
            CollectionAssert.AreEqual(before, log.GetComponentsInChildren<TMP_Text>().Select(label => label.text).ToArray(),
                "No AI move or playback advances while How to Play is open.");

            yield return Click("X");
            yield return Click("RESUME");
            yield return Tap(_keyboard.spaceKey);
            yield return new WaitForSecondsRealtime(3f);
            CollectionAssert.AreNotEqual(before, log.GetComponentsInChildren<TMP_Text>().Select(label => label.text).ToArray(),
                "AI Players continue after resuming.");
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

        private IEnumerator FinishPlayback()
        {
            var playback = Object.FindFirstObjectByType<EventPlayer>();
            for (var frame = 0; playback.IsPlaying && frame < 120; frame++)
                yield return Tap(_keyboard.spaceKey);
            Assert.IsFalse(playback.IsPlaying, "The initial deal has finished before testing the timer or AI wait.");
        }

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
