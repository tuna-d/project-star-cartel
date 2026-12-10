using System.Collections;
using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;
using StarCartel.Presentation;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace StarCartel.Tests
{
    /// <summary>
    /// While a payment is not covered, PAY looks and is disabled: cards are picked by touching them where they lie on the Payment Sheet
    /// (the Vault's and the Planets') and put back by touching them again; the hand has sunk out of the way.
    /// </summary>
    public class PaymentHandCardTests : PlayModeInputFixture
    {
        private Mouse _mouse;

        [TearDown]
        public void ForgetSetup() => GameLaunch.Setup = null;

        [UnityTest]
        public IEnumerator PickingOnTheSheet_ChoosesPayment_PickingAgainUnchooses_AndPayCommits()
        {
            yield return OpenUncoveredPayment();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            Assert.IsNotNull(renderer.Sheet, "The viewer pays on the Payment Sheet.");
            var moneyName = SheetTestSupport.CardOf(renderer, "money.3").name;
            Assert.IsNotNull(SheetTestSupport.CardOf(renderer, "planet.draco"), "The Draco Planet can be picked on the sheet.");

            yield return Tap(renderer, "money.3");
            AssertPayDisabled(renderer, "after picking only 3 Cr");
            Assert.IsNotNull(SheetTestSupport.CardOf(renderer, "money.3").Find("Chosen check"), "The picked card is checked where it lies.");
            Assert.AreEqual(moneyName, SheetTestSupport.CardOf(renderer, "money.3").name, "The picked card stays in its Value Stack.");

            yield return Tap(renderer, "planet.draco");
            Assert.IsTrue(SheetTestSupport.ButtonOf(renderer, "PAY").interactable, "The picked cards now cover the Bounty.");

            yield return Tap(renderer, "money.3");
            AssertPayDisabled(renderer, "after putting the card back by touching it again");
            Assert.IsNull(SheetTestSupport.CardOf(renderer, "money.3").Find("Chosen check"), "The card put back loses its check.");

            yield return Tap(renderer, "money.3");
            yield return Click(SheetTestSupport.Centre((RectTransform)SheetTestSupport.ButtonOf(renderer, "PAY").transform));
            var playback = Object.FindFirstObjectByType<EventPlayer>();
            for (var waited = 0f; playback.IsPlaying && waited < 30f; waited += Time.unscaledDeltaTime) yield return null;
            yield return null;
            Assert.IsNull(renderer.Sheet, "The sheet closed after Pay.");
            Assert.IsFalse(Object.FindObjectsByType<HoloButton>(FindObjectsSortMode.None)
                .Any(b => b.isActiveAndEnabled && b.LabelText() == "PAY"));
            if (renderer.VaultOf(new PlayerId(0)).TryGetComponent<VaultBubble>(out var vault)) vault.SetOpen(true);
            Assert.IsTrue(renderer.VaultOf(new PlayerId(0)).GetComponentsInChildren<CardView>().Any(c => c.name == moneyName));
            // The creditor is at the screen now: the Planet joined their Holo Floor as a column of its own.
            Assert.AreEqual(0, renderer.Viewer.Index);
            Assert.IsTrue(renderer.FloorColumns.Any(n => n.name == "Column Draco"), "The Draco Planet lies on the creditor's Holo Floor.");
        }

        /// <summary>Touches the card of <paramref name="definition"/> on the sheet, once the screen drawn after the last touch is up.</summary>
        private IEnumerator Tap(ScreenRenderer renderer, string definition)
        {
            yield return null;
            yield return null;
            yield return Click(SheetTestSupport.ClickablePoint(SheetTestSupport.CardOf(renderer, definition)));
            yield return null;
        }

        private IEnumerator Click(Vector2 at)
        {
            Set(_mouse.position, at);
            yield return null;
            Press(_mouse.leftButton);
            yield return null;
            Release(_mouse.leftButton);
            yield return null;
        }

        private IEnumerator OpenUncoveredPayment()
        {
            var seats = new[] { SeatKind.HumanPlayer, SeatKind.HumanPlayer };
            GameLaunch.Setup = new GameSetup(Scenarios.Find(Scenarios.PaymentDue), openHands: true, seats: seats);
            SceneManager.LoadScene(GameLaunch.GameScene);
            yield return null;
            yield return null;
            _mouse = InputSystem.AddDevice<Mouse>();
            var module = Object.FindFirstObjectByType<InputSystemUIInputModule>();
            module.enabled = false;
            module.enabled = true;
            var playback = Object.FindFirstObjectByType<EventPlayer>();
            for (var waited = 0f; playback.IsPlaying && waited < 30f; waited += Time.unscaledDeltaTime) yield return null;
            Assert.IsFalse(playback.IsPlaying);
            yield return null;
            // The pointer has to be over the window once before the canvas raycasts.
            Set(_mouse.position, new Vector2(Screen.width / 2f, Screen.height / 2f));
            yield return null;
            yield return null;
        }

        private static void AssertPayDisabled(ScreenRenderer renderer, string when)
        {
            var pay = SheetTestSupport.ButtonOf(renderer, "PAY");
            Assert.IsNotNull(pay, "PAY is on the sheet.");
            Assert.IsFalse(pay.interactable, $"PAY is not interactable {when}.");
            Assert.AreEqual(pay.LookFor(ButtonState.Disabled).Fill, pay.targetGraphic.color, $"PAY is drawn disabled {when}.");
        }
    }
}
