using System;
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
    public class DropShieldScreenTests : PlayModeInputFixture
    {
        private static readonly PlayerId P0 = new PlayerId(0);
        private static readonly PlayerId P1 = new PlayerId(1);
        private Mouse _mouse;

        [TearDown]
        public void ForgetSetup() => GameLaunch.Setup = null;

        [UnityTest]
        public IEnumerator InTheShieldsWindow_DroppingRaiseShieldsOnDiscard_RaisesShields()
        {
            var deck = DeckFactory.CreateDeck().ToList();
            var bounty = deck.First(c => c.ActionType == ActionType.Bounty);
            var shields = deck.First(c => c.ActionType == ActionType.RaiseShields);
            deck.Remove(bounty);
            deck.Remove(shields);
            deck.Insert(0, bounty);
            deck.Insert(1, shields);
            var scenario = new Scenario("Shield drop", "Player 2 answers Bounty with Raise Shields.", 2, deck,
                new Func<Game, Command>[] { game => new PlayAction(P0,
                    game.ViewFor(P0).Hand.First(c => c.Definition.ActionType == ActionType.Bounty).InstanceId, P1) });
            GameLaunch.Setup = new GameSetup(scenario, openHands: true, seats: new[] { SeatKind.HumanPlayer, SeatKind.HumanPlayer });
            SceneManager.LoadScene(GameLaunch.GameScene);
            yield return null;
            yield return null;
            _mouse = InputSystem.AddDevice<Mouse>();
            var module = Object.FindFirstObjectByType<InputSystemUIInputModule>();
            module.enabled = false;
            module.enabled = true;
            yield return null;
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            Assert.AreEqual(P1, renderer.Viewer);
            Assert.IsTrue(Object.FindObjectsByType<Button>(FindObjectsSortMode.None).Any(b => b.isActiveAndEnabled
                && b.GetComponentInChildren<TMP_Text>()?.text == "RAISE SHIELDS" && b.interactable), "The existing button stays available.");
            var card = (RectTransform)renderer.HandOf(P1).GetComponentsInChildren<CardDrag>()
                .First(d => d.name.StartsWith("action.raise-shields#")).transform;
            var cardName = card.name;
            var grab = ClickablePoint(card);
            var discard = renderer.DropAreaOf(DropZone.DiscardPile);
            var destination = RectTransformUtility.WorldToScreenPoint(null, discard.TransformPoint(discard.rect.center));
            Set(_mouse.position, grab);
            yield return null;
            Press(_mouse.leftButton);
            yield return null;
            for (var step = 1; step <= 10; step++)
            {
                Set(_mouse.position, Vector2.Lerp(grab, destination, step / 10f));
                yield return null;
            }
            Assert.IsTrue(discard.GetComponentsInChildren<Image>().Any(i => i.name == "DropHighlight"), "The discard pile lights up.");
            Assert.IsTrue(Object.FindObjectsByType<TMP_Text>(FindObjectsSortMode.None).Any(t => t.isActiveAndEnabled && t.text == "Raise Shields"));
            Release(_mouse.leftButton);
            yield return null;
            var playback = Object.FindFirstObjectByType<EventPlayer>();
            for (var waited = 0f; playback.IsPlaying && waited < 30f; waited += Time.unscaledDeltaTime) yield return null;
            Assert.IsFalse(playback.IsPlaying);
            yield return null;
            yield return null;
            renderer.DiscardPile.GetComponentInChildren<Button>().onClick.Invoke();
            yield return null;
            Assert.IsTrue(renderer.OverlayArea.GetComponentsInChildren<CardView>().Any(c => c.isActiveAndEnabled && c.name == cardName), "The discard pile drawer shows the discarded Raise Shields.");
            Assert.AreEqual(P0, renderer.Viewer, "The Shield Chain passes back to the action's player.");
        }

        private static Vector2 ClickablePoint(RectTransform card)
        {
            var hits = new List<RaycastResult>();
            foreach (var y in new[] { 0.5f, 0.75f, 0.9f, 0.25f, 0.1f })
            {
                var point = RectTransformUtility.WorldToScreenPoint(null,
                    card.TransformPoint(new Vector2(card.rect.center.x, card.rect.yMin + card.rect.height * y)));
                hits.Clear();
                EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = point }, hits);
                if (hits.Count > 0 && hits[0].gameObject.transform.IsChildOf(card)) return point;
            }
            Assert.Fail("No part of Raise Shields can be reached by the pointer.");
            return default;
        }
    }
}
