using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;
using StarCartel.Presentation;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace StarCartel.Tests
{
    /// <summary>
    /// While a payment is not covered, PAY looks and is disabled on every frame, whatever the pointer does on the hand:
    /// hovering a hand card lifts it, dragging it redraws the screen on the drop, and neither may flash PAY enabled.
    /// </summary>
    public class PaymentHandCardTests : PlayModeInputFixture
    {
        private Mouse _mouse;

        [TearDown]
        public void ForgetSetup() => GameLaunch.Setup = null;

        [UnityTest]
        public IEnumerator Pay_StaysDisabledOnEveryFrame_WhileAHandCardIsHoveredAndDragged()
        {
            yield return OpenUncoveredPayment();
            AssertPayDisabled("when the payment opens");
            var before = HandCardNames();
            Assert.GreaterOrEqual(before.Length, 2, "The payer has a hand to drag a card along.");

            var card = (RectTransform)Hand().GetComponentsInChildren<CardDrag>().First().transform;
            var grab = ClickablePoint(card);

            // Hover: the card lifts.
            Set(_mouse.position, grab);
            yield return Frames(30, "while a hand card is hovered");

            // Drag it to the far end of the hand and drop it there.
            Press(_mouse.leftButton);
            yield return Frames(2, "while a hand card is pressed");
            var hand = Hand();
            var farEnd = RectTransformUtility.WorldToScreenPoint(null, hand.TransformPoint(new Vector2(hand.rect.xMax - 40f, grabY(hand, card))));
            for (var step = 1; step <= 10; step++)
            {
                Set(_mouse.position, Vector2.Lerp(grab, farEnd, step / 10f));
                yield return Frames(1, "while a hand card is dragged");
            }
            Release(_mouse.leftButton);
            yield return Frames(30, "after a hand card is dropped");

            CollectionAssert.AreEquivalent(before, HandCardNames(), "The dragged card is still in the hand.");
            Assert.IsTrue(PayButton().isActiveAndEnabled, "The Payment Ledger is still open.");
        }

        [UnityTest]
        public IEnumerator VaultAndTableDrops_ChoosePayment_OutsideUnchooses_AndPayCommits()
        {
            yield return OpenUncoveredPayment();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            Assert.IsNotNull(renderer.Ledger?.ViewerRow, "The viewer pays in their row of the Payment Ledger.");
            yield return null;
            var money = Asset("money.3");
            var moneyName = money.name;
            Assert.IsNotNull(Asset("planet.draco"), "The Draco Planet can be chosen on the Holo Floor.");
            var area = renderer.DropAreaOf(DropZone.PaymentArea);
            Assert.IsNotNull(area);

            yield return DragPayment(money, Centre(area));
            AssertPayDisabled("after choosing only 3 Cr");
            Assert.IsNotNull(Trace("money.3").Find("Chosen check"), "The chosen card leaves a ticked trace on the shelf.");
            Assert.IsTrue(Trace("money.3").name == moneyName, "The chosen card stays in the payer's Vault.");

            yield return DragPayment(Asset("planet.draco"), Centre(renderer.DropAreaOf(DropZone.PaymentArea)));
            Assert.IsTrue(PayButton().interactable, "The dropped cards now cover the Bounty.");
            Set(_mouse.position, Centre(Trace("money.3")));
            yield return null;
            Press(_mouse.leftButton);
            yield return null;
            Release(_mouse.leftButton);
            yield return null;
            AssertPayDisabled("after taking the card back by its trace");
            Assert.IsNull(Asset("money.3").Find("Chosen check"), "The unchosen card loses its check.");

            yield return DragPayment(Asset("money.3"), Centre(renderer.DropAreaOf(DropZone.PaymentArea)));
            Set(_mouse.position, Centre((RectTransform)PayButton().transform));
            yield return null;
            Press(_mouse.leftButton);
            yield return null;
            Release(_mouse.leftButton);
            yield return null;
            var playback = Object.FindFirstObjectByType<EventPlayer>();
            for (var waited = 0f; playback.IsPlaying && waited < 30f; waited += Time.unscaledDeltaTime) yield return null;
            yield return null;
            Assert.IsFalse(Object.FindObjectsByType<HoloButton>(FindObjectsSortMode.None)
                .Any(b => b.isActiveAndEnabled && b.GetComponentInChildren<TMP_Text>()?.text == "PAY"));
            renderer.VaultOf(new PlayerId(0)).GetComponent<VaultBubble>()?.SetOpen(true);
            Assert.IsTrue(renderer.VaultOf(new PlayerId(0)).GetComponentsInChildren<CardView>().Any(c => c.name == moneyName));
            // The creditor is at the screen now: the Planet joined their Holo Floor as a column of its own.
            Assert.AreEqual(0, renderer.Viewer.Index);
            Assert.IsTrue(renderer.FloorColumns.Any(n => n.name == "Column Draco"), "The Draco Planet lies on the creditor's Holo Floor.");
        }

        private IEnumerator DragPayment(RectTransform card, Vector2 to, bool lights = true)
        {
            yield return ShelfSettled();
            var from = ClickablePoint(card);
            Set(_mouse.position, from);
            yield return null;
            Press(_mouse.leftButton);
            yield return null;
            for (var step = 1; step <= 10; step++)
            {
                Set(_mouse.position, Vector2.Lerp(from, to, step / 10f));
                yield return null;
            }
            Assert.AreEqual(lights, Object.FindObjectsByType<UnityEngine.UI.Image>(FindObjectsSortMode.None)
                .Any(i => i.isActiveAndEnabled && i.name == "DropHighlight"));
            Release(_mouse.leftButton);
            yield return null;
            yield return null;
        }

        /// <summary>The ticked trace a chosen Vault card leaves on the shelf.</summary>
        private static RectTransform Trace(string definition) => (RectTransform)Object.FindObjectsByType<CardView>(FindObjectsSortMode.None)
            .First(c => c.isActiveAndEnabled && c.name.StartsWith(definition + "#") && c.GetComponent<CardDrag>() == null
                && c.transform.Find("Chosen check") != null).transform;

        private static RectTransform Asset(string definition)
        {
            var overlay = Object.FindFirstObjectByType<ScreenRenderer>().OverlayArea;
            var cards = Object.FindObjectsByType<CardView>(FindObjectsSortMode.None)
                .Where(c => c.isActiveAndEnabled && c.name.StartsWith(definition + "#") && c.GetComponent<CardDrag>() != null).ToArray();
            return (RectTransform)(cards.FirstOrDefault(c => c.transform.IsChildOf(overlay)) ?? cards.Single()).transform;
        }

        private static Vector2 Centre(RectTransform area) => RectTransformUtility.WorldToScreenPoint(null, area.TransformPoint(area.rect.center));

        private static float grabY(RectTransform hand, RectTransform card) => hand.InverseTransformPoint(card.position).y;

        private static RectTransform Hand() => Object.FindFirstObjectByType<ScreenRenderer>().HandOf(new PlayerId(1));

        private static string[] HandCardNames() => Hand().GetComponentsInChildren<CardDrag>().Select(drag => drag.name).ToArray();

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
        }

        private static HoloButton PayButton() => Object.FindObjectsByType<HoloButton>(FindObjectsSortMode.None)
            .Single(b => b.isActiveAndEnabled && b.GetComponentInChildren<TMP_Text>()?.text == "PAY");

        /// <summary>Waits <paramref name="count"/> frames and asserts after each that PAY is disabled and drawn so.</summary>
        private static IEnumerator Frames(int count, string when)
        {
            for (var i = 0; i < count; i++)
            {
                yield return null;
                AssertPayDisabled(when);
            }
        }

        private static void AssertPayDisabled(string when)
        {
            var pay = PayButton();
            Assert.IsFalse(pay.interactable, $"PAY is not interactable {when}.");
            Assert.AreEqual(pay.LookFor(ButtonState.Disabled).Fill, pay.targetGraphic.color, $"PAY is drawn disabled {when}.");
        }

        /// <summary>A screen point on <paramref name="card"/> where the card itself is the first thing the pointer hits.</summary>
        private static Vector2 ClickablePoint(RectTransform card)
        {
            var hits = new List<RaycastResult>();
            foreach (var y in new[] { 0.5f, 0.75f, 0.9f, 0.25f, 0.1f })
            {
                var local = new Vector2(card.rect.center.x, card.rect.yMin + card.rect.height * y);
                var point = RectTransformUtility.WorldToScreenPoint(null, card.TransformPoint(local));
                hits.Clear();
                EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = point }, hits);
                if (hits.Count > 0 && hits[0].gameObject.transform.IsChildOf(card)) return point;
            }
            Assert.Fail("No part of the hand card can be reached by the pointer.");
            return default;
        }
    }
}
