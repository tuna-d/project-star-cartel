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
    /// <summary>The Move Log beside the piles on the Game scene, with a simulated mouse and keyboard.</summary>
    public class MoveLogScreenTests : InputTestFixture
    {
        private Mouse _mouse;
        private Keyboard _keyboard;

        [TearDown]
        public void ForgetSetup() => GameLaunch.Setup = null;

        [UnityTest]
        public IEnumerator WhileEventsPlay_TheHeaderNamesTheSpeedUpKey_InsteadOfSeeAll()
        {
            GameLaunch.Setup = new GameSetup(3, seed: 7UL);
            yield return Open(GameLaunch.GameScene);

            Assert.IsTrue(Object.FindFirstObjectByType<EventPlayer>().IsPlaying, "The deal plays as the game opens.");
            StringAssert.EndsWith(": FASTER", Hint().text);

            yield return WaitForEventsToPlay();
            Assert.AreEqual("SEE ALL", Hint().text);
        }

        [UnityTest]
        public IEnumerator ClickingSeeAll_OpensTheWholeMoveLog_AndEscapeOrCloseClosesIt()
        {
            GameLaunch.Setup = new GameSetup(3, seed: 7UL);
            yield return Open(GameLaunch.GameScene);
            yield return WaitForEventsToPlay();

            yield return ClickSeeAll();
            AssertShowsEveryEntry();

            yield return Tap(_keyboard.escapeKey);
            Assert.IsNull(WholeMoveLog(), "Escape closes the whole Move Log.");
            Assert.IsFalse(Shows("PAUSED"), "Escape closes the Move Log before it pauses.");

            yield return ClickSeeAll();
            Assert.IsNotNull(WholeMoveLog(), "SEE ALL opens it again.");
            yield return Click("CLOSE");
            Assert.IsNull(WholeMoveLog(), "Its close control closes it.");
        }

        [UnityTest]
        public IEnumerator ClickingSeeAll_WhileAnAIPlayerDecides_OpensTheWholeMoveLog()
        {
            GameLaunch.Setup = new GameSetup(3, seed: 7UL);
            yield return Open(GameLaunch.GameScene);
            yield return WaitForEventsToPlay();
            yield return Click("END TURN");
            yield return WaitForEventsToPlay();
            Assert.AreEqual("SEE ALL", Hint().text, "Between the AI Player's moves the header offers the whole log.");

            yield return ClickSeeAll();
            AssertShowsEveryEntry();
        }

        /// <summary>The whole Move Log is open and lists as many entries as its label counts.</summary>
        private static void AssertShowsEveryEntry()
        {
            var panel = WholeMoveLog();
            Assert.IsNotNull(panel, "Clicking SEE ALL opens the whole Move Log.");
            var label = panel.GetComponentsInChildren<TMP_Text>().First(t => t.name == "Label").text;
            var count = int.Parse(label.Split(' ', System.StringSplitOptions.RemoveEmptyEntries)[2]);
            Assert.Greater(count, 0, label);
            Assert.AreEqual(count, panel.GetComponentsInChildren<TMP_Text>().Count(t => t.name == "Entry"), "It shows every entry back to the start.");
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

        private static IEnumerator WaitForEventsToPlay()
        {
            var player = Object.FindFirstObjectByType<EventPlayer>();
            for (var waited = 0f; player.IsPlaying && waited < 30f; waited += Time.unscaledDeltaTime) yield return null;
            Assert.IsFalse(player.IsPlaying, "The opening events finish playing.");
            yield return null;
        }

        /// <summary>The Move Log header's hint, SEE ALL or the speed-up key.</summary>
        private static TMP_Text Hint() =>
            Object.FindFirstObjectByType<MoveLogView>().GetComponentsInChildren<TMP_Text>().First(t => t.name == "Hint");

        /// <summary>The panel of the whole Move Log, or null while it is closed.</summary>
        private static Image WholeMoveLog() =>
            Object.FindObjectsByType<Image>(FindObjectsSortMode.None).FirstOrDefault(i => i.isActiveAndEnabled && i.name == "Move Log");

        private static bool Shows(string text) =>
            Object.FindObjectsByType<TMP_Text>(FindObjectsSortMode.None).Any(label => label.isActiveAndEnabled && label.text == text);

        private IEnumerator Tap(ButtonControl key)
        {
            Press(key);
            yield return null;
            Release(key);
            yield return null;
            yield return null;
        }

        private IEnumerator Click(string label)
        {
            var button = Object.FindObjectsByType<Button>(FindObjectsSortMode.None)
                .First(b => b.isActiveAndEnabled && b.GetComponentInChildren<TMP_Text>()?.text == label);
            yield return Click((RectTransform)button.transform);
        }

        /// <summary>Clicks the words SEE ALL, at the right of the header.</summary>
        private IEnumerator ClickSeeAll()
        {
            var hint = Hint().rectTransform;
            yield return Click(hint, new Vector2(hint.rect.xMax - 30f, hint.rect.center.y));
        }

        private IEnumerator Click(RectTransform target) => Click(target, target.rect.center);

        private IEnumerator Click(RectTransform target, Vector2 local)
        {
            Set(_mouse.position, RectTransformUtility.WorldToScreenPoint(null, target.TransformPoint(local)));
            yield return null;
            Press(_mouse.leftButton);
            yield return null;
            Release(_mouse.leftButton);
            yield return null;
            yield return null;
        }
    }
}
