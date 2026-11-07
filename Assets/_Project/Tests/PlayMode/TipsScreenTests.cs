using System.Collections;
using System.Linq;
using NUnit.Framework;
using StarCartel.Interaction;
using StarCartel.Presentation;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace StarCartel.Tests
{
    /// <summary>
    /// A Tip on the game screen, with the Dual Planet Tip as the example: a glass note over the table that closes on a click and is not
    /// drawn again; with Tips off it never shows.
    /// </summary>
    public class TipsScreenTests : PlayModeInputFixture
    {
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
        public IEnumerator ADualPlanetInHand_ShowsTheTipAsAGlassNote_ThatClosesOnAClick_AndStaysClosed()
        {
            yield return OpenShowcase(tipsOn: true);
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();

            var note = TipNote();
            Assert.IsNotNull(note, "The Dual Planet in hand shows its Tip.");
            Assert.IsTrue(renderer.ShowsTip);
            Assert.AreEqual("TIP · DUAL PLANET", note.Find("Title").GetComponent<TMP_Text>().text);
            StringAssert.Contains("either of the two Star Systems", note.Find("Body").GetComponent<TMP_Text>().text);
            Assert.IsNotNull(note.Find("Glass"), "The note is on the shared modal glass.");
            Assert.IsTrue(GameLaunch.Settings.Tips.IsSeen(Tip.DualPlanet), "A Tip shown is seen for good.");

            var draws = renderer.DrawCount;
            note.GetComponent<Button>().onClick.Invoke();
            yield return PlayModeWait.Until(() => renderer.DrawCount > draws, "the screen to be drawn without the Tip");

            Assert.IsFalse(renderer.ShowsTip);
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
