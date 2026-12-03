using System.Collections;
using System.Linq;
using NUnit.Framework;
using StarCartel.Interaction;
using StarCartel.Presentation;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace StarCartel.Tests
{
    /// <summary>
    /// A Tip on the game screen, with the Dual Planet Tip as the example: a glass note over the table that closes on a click and is not
    /// drawn again; with Tips off it never shows.
    /// </summary>
    public class TipsScreenTests : PlayModeInputFixture
    {
        private static readonly bool[] CloseLocations = { true, false };

        [TearDown]
        public void Clean()
        {
            GameLaunch.Setup = null;
            GameLaunch.Settings.Tips.On = false;
            GameLaunch.Settings.Tips.Reset();
        }

        private static IEnumerator OpenShowcase(bool tipsOn)
        {
            GameLaunch.Settings.Tips.Reset();
            GameLaunch.Settings.Tips.On = tipsOn;
            GameLaunch.Setup = new GameSetup(Scenarios.Find(Scenarios.ScreenShowcase));
            yield return PlayModeWait.OpenGameScene();
        }

        private static RectTransform TipNote() => Object.FindObjectsByType<RectTransform>(FindObjectsSortMode.None)
            .FirstOrDefault(t => t.gameObject.activeInHierarchy && t.name == "Tip");

        [UnityTest]
        public IEnumerator ADualPlanetTip_ClosesFromTheXOrTheBody([ValueSource(nameof(CloseLocations))] bool clickX)
        {
            var mouse = InputSystem.AddDevice<Mouse>();
            yield return OpenShowcase(tipsOn: true);
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();

            var note = TipNote();
            Assert.IsNotNull(note, "The Dual Planet in hand shows its Tip.");
            Assert.IsTrue(renderer.ShowsTip);
            Assert.AreEqual("TIP · DUAL PLANET", note.Find("Title").GetComponent<TMP_Text>().text);
            StringAssert.Contains("either of the two Star Systems", note.Find("Body").GetComponent<TMP_Text>().text);
            Assert.IsNotNull(note.Find("Glass"), "The note is on the shared modal glass.");
            Assert.IsTrue(GameLaunch.Settings.Tips.IsSeen(Tip.DualPlanet), "A Tip shown is seen for good.");
            var close = note.Find("Close").GetComponent<TMP_Text>();
            Assert.AreEqual("X", close.text);
            Assert.IsFalse(note.GetComponentsInChildren<TMP_Text>().Any(t => t.text == "Tap to close"));
            Assert.Greater(close.rectTransform.localPosition.x, note.Find("Title").localPosition.x);

            var target = clickX ? close.rectTransform : (RectTransform)note.Find("Body");
            var dismissed = false;
            renderer.TipDismissed += () => dismissed = true;
            Set(mouse.position, RectTransformUtility.WorldToScreenPoint(null, target.TransformPoint(target.rect.center)));
            yield return null;
            Press(mouse.leftButton);
            yield return null;
            Release(mouse.leftButton);
            yield return PlayModeWait.Until(() => !renderer.ShowsTip, "the clicked Tip to close");

            Assert.IsFalse(renderer.ShowsTip);
            Assert.IsTrue(dismissed, "The click dismisses the Tip.");
            Assert.IsNull(TipNote(), "Clicking the note closes it.");
        }

        [UnityTest]
        public IEnumerator WithTipsOff_NoNoteIsShown()
        {
            yield return OpenShowcase(tipsOn: false);

            Assert.IsNull(TipNote());
            Assert.IsFalse(GameLaunch.Settings.Tips.IsSeen(Tip.DualPlanet));
        }
    }
}
