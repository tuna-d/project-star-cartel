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
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace StarCartel.Tests
{
    /// <summary>
    /// The HAND button's raised hand with real input in the game scene while the viewer pays: the dimmed area catches the clicks meant for the
    /// Table tray (a Table card cannot be chosen with the hand raised), a click on it and Esc lower the hand, and Esc lowers it before it does
    /// anything else.
    /// </summary>
    public class HandButtonInputTests : PlayModeInputFixture
    {
        private Mouse _mouse;
        private Keyboard _keyboard;
        private ScreenRenderer _renderer;

        [TearDown]
        public void ForgetSetup() => GameLaunch.Setup = null;

        private IEnumerator OpenPayment()
        {
            var seats = new[] { SeatKind.HumanPlayer, SeatKind.HumanPlayer };
            GameLaunch.Setup = new GameSetup(Scenarios.Find(Scenarios.PaymentDue), openHands: true, seats: seats);
            SceneManager.LoadScene(GameLaunch.GameScene);
            yield return null;
            yield return null;
            _mouse = InputSystem.AddDevice<Mouse>();
            _keyboard = InputSystem.AddDevice<Keyboard>();
            var module = Object.FindFirstObjectByType<InputSystemUIInputModule>();
            module.enabled = false;
            module.enabled = true;
            _renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var playback = Object.FindFirstObjectByType<EventPlayer>();
            for (var waited = 0f; playback.IsPlaying && waited < 30f; waited += Time.unscaledDeltaTime) yield return null;
            Assert.IsFalse(playback.IsPlaying);
            yield return null;
            // The pointer has to be over the window once before the canvas raycasts.
            Set(_mouse.position, new Vector2(Screen.width / 2f, Screen.height / 2f));
            yield return null;
            yield return null;
            Assert.IsNotNull(_renderer.HandButton, "The viewer pays, so the HAND button is shown.");
        }

        private static Vector2 Centre(RectTransform area) => RectTransformUtility.WorldToScreenPoint(null, area.TransformPoint(area.rect.center));

        /// <summary>A screen point on <paramref name="card"/> where the card itself is the first thing the pointer hits (cards of a column overlap), or the point over its top strip when none is.</summary>
        private static Vector2 PointOn(RectTransform card)
        {
            foreach (var y in new[] { 0.9f, 0.75f, 0.5f, 0.25f, 0.1f })
            {
                var local = new Vector2(card.rect.center.x, card.rect.yMin + card.rect.height * y);
                var point = RectTransformUtility.WorldToScreenPoint(null, card.TransformPoint(local));
                var hit = HitAt(point);
                if (hit != null && hit.transform.IsChildOf(card)) return point;
            }
            Assert.Fail($"No part of {card.name} can be reached by the pointer.");
            return default;
        }

        private IEnumerator Click(Vector2 at)
        {
            Set(_mouse.position, at);
            yield return null;
            Press(_mouse.leftButton);
            yield return null;
            Release(_mouse.leftButton);
            yield return null;
            yield return null;
        }

        /// <summary>The first object the pointer would hit at <paramref name="at"/>, or null.</summary>
        private static GameObject HitAt(Vector2 at)
        {
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = at }, hits);
            return hits.Count > 0 ? hits[0].gameObject : null;
        }

        private IEnumerator Escape()
        {
            Press(_keyboard.escapeKey);
            yield return null;
            Release(_keyboard.escapeKey);
            yield return null;
            yield return null;
        }

        private static RectTransform PayableCard() =>
            (RectTransform)Object.FindObjectsByType<CardView>(FindObjectsSortMode.None)
                .First(c => c.isActiveAndEnabled && c.name.StartsWith("planet.draco#") && c.GetComponent<CardDrag>() != null).transform;

        [UnityTest]
        public IEnumerator ARealClickOnTheHandButton_RaisesTheHand_AndAnotherLowersIt()
        {
            yield return OpenPayment();

            yield return Click(Centre((RectTransform)_renderer.HandButton.transform));
            Assert.IsTrue(_renderer.IsHandRaised, "The button raises the hand.");

            yield return Click(Centre((RectTransform)_renderer.HandButton.transform));
            Assert.IsFalse(_renderer.IsHandRaised, "The button again lowers it.");
        }

        [UnityTest]
        public IEnumerator WithTheHandRaised_ATableCardCannotBeChosen_UntilItIsLowered()
        {
            yield return OpenPayment();
            var draco = PayableCard();
            var at = PointOn(draco);
            Assert.IsTrue(HitAt(at).transform.IsChildOf(draco), "Lowered, the pointer reaches the Table card.");

            yield return Click(Centre((RectTransform)_renderer.HandButton.transform));
            Assert.IsTrue(_renderer.IsHandRaised);
            var covered = HitAt(at);
            Assert.AreEqual(ScreenRenderer.HandScrimName, covered.name, "Raised, the dimmed area lies over the tray and takes the click.");

            yield return Click(at);
            Assert.IsFalse(_renderer.IsHandRaised, "A click on the dimmed area lowers the hand.");
            Assert.IsNull(PayableCard().Find("Chosen check"), "...and does not choose the card under it.");
            Assert.IsTrue(HitAt(at).transform.IsChildOf(PayableCard()), "Lowered again, the Table card can be reached.");
        }

        [UnityTest]
        public IEnumerator Escape_LowersARaisedHandBeforeAnythingElse()
        {
            yield return OpenPayment();

            yield return Click(Centre((RectTransform)_renderer.HandButton.transform));
            Assert.IsTrue(_renderer.IsHandRaised);

            yield return Escape();
            Assert.IsFalse(_renderer.IsHandRaised, "Esc lowers the hand.");
            Assert.IsFalse(Shows("RESUME"), "It did not open Pause on top.");
            Assert.IsNotNull(_renderer.Ledger, "The payment is still open.");

            yield return Escape();
            Assert.IsFalse(_renderer.IsHandRaised);
        }

        private static bool Shows(string text) =>
            Object.FindObjectsByType<TMP_Text>(FindObjectsSortMode.None).Any(label => label.isActiveAndEnabled && label.text == text);
    }
}
