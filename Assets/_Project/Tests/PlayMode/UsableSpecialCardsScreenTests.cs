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
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace StarCartel.Tests
{
    /// <summary>Usable special cards in the hand glow and hop on a regular rhythm; Reduce Motion keeps the glow and drops the hop.</summary>
    public class UsableSpecialCardsScreenTests : PlayModeInputFixture
    {
        private static readonly PlayerId P0 = new PlayerId(0);
        private static readonly PlayerId P1 = new PlayerId(1);
        private bool _reduceMotionBefore;
        private Func<float> _clockBefore;

        [SetUp]
        public void Remember()
        {
            _reduceMotionBefore = GameLaunch.Settings.ReduceMotion;
            _clockBefore = CardJuice.Clock;
        }

        [TearDown]
        public void Restore()
        {
            CardJuice.Clock = _clockBefore;
            GameLaunch.Settings.ReduceMotion = _reduceMotionBefore;
            GameLaunch.ApplyMotionSettings();
            GameLaunch.Setup = null;
        }

        [Test]
        public void AHop_LastsHalfASecond_EveryFiveSeconds_AndTwoCardsTakeTurns2Point5SecondsApart()
        {
            Assert.AreEqual(5f, CardJuice.HopPeriod);
            Assert.Greater(CardJuice.HopAt(0.25f, 0, 1), 0f, "A lone card hops at the start of the period.");
            Assert.AreEqual(0f, CardJuice.HopAt(1f, 0, 1), "And rests the rest of it.");
            Assert.AreEqual(CardJuice.HopAt(0.25f, 0, 1), CardJuice.HopAt(5.25f, 0, 1), 0.0001f, "It repeats every 5 seconds.");
            Assert.Greater(CardJuice.HopAt(0.25f, 0, 2), 0f);
            Assert.AreEqual(0f, CardJuice.HopAt(0.25f, 1, 2), "The second of two rests while the first hops.");
            Assert.Greater(CardJuice.HopAt(2.75f, 1, 2), 0f, "It hops 2.5 seconds later.");
            Assert.AreEqual(0f, CardJuice.HopAt(2.75f, 0, 2));
        }

        [UnityTest]
        public IEnumerator UsableRaiseShields_GlowAndHop_OtherCardsDoNot()
        {
            GameLaunch.Settings.ReduceMotion = false;
            yield return OpenWithTwoShieldsToAnswer();
            var hand = Object.FindFirstObjectByType<ScreenRenderer>().HandOf(P1);
            var shields = hand.GetComponentsInChildren<CardJuice>().Where(IsShield).ToArray();
            Assert.AreEqual(2, shields.Length);
            foreach (var card in shields) Assert.IsNotNull(card.transform.Find(ScreenRenderer.UsableGlowName), "A usable card glows.");
            foreach (var other in hand.GetComponentsInChildren<CardJuice>().Where(c => !IsShield(c)))
                Assert.IsNull(other.transform.Find(ScreenRenderer.UsableGlowName), "A card that cannot be used does not.");

            CardJuice.Clock = () => 0.25f;
            yield return null;
            yield return null;
            Assert.AreEqual(1, shields.Count(c => c.Hop > 0f), "One of the two hops now.");
            var first = shields.Single(c => c.Hop > 0f);

            CardJuice.Clock = () => 1.5f;
            yield return null;
            Assert.IsTrue(shields.All(c => c.Hop == 0f), "Both rest between hops.");

            CardJuice.Clock = () => 2.75f;
            yield return null;
            var second = shields.Single(c => c.Hop > 0f);
            Assert.AreNotSame(first, second, "The other card hops 2.5 seconds later.");
        }

        [UnityTest]
        public IEnumerator ReduceMotion_KeepsTheGlow_ButTheCardsDoNotHop()
        {
            GameLaunch.Settings.ReduceMotion = true;
            yield return OpenWithTwoShieldsToAnswer();
            var hand = Object.FindFirstObjectByType<ScreenRenderer>().HandOf(P1);
            var shields = hand.GetComponentsInChildren<CardJuice>().Where(IsShield).ToArray();
            Assert.AreEqual(2, shields.Length);
            foreach (var card in shields) Assert.IsNotNull(card.transform.Find(ScreenRenderer.UsableGlowName));

            foreach (var time in new[] { 0.25f, 2.75f })
            {
                CardJuice.Clock = () => time;
                yield return null;
                yield return null;
                Assert.IsTrue(shields.All(c => c.Hop == 0f), "No hop under Reduce Motion.");
            }
        }

        [UnityTest]
        public IEnumerator DoubleTax_GlowsAndHops_OnlyWhileOfferedForAChosenLevy()
        {
            GameLaunch.Settings.ReduceMotion = false;
            CardJuice.Clock = () => 0.25f;
            var mouse = InputSystem.AddDevice<Mouse>();
            var deck = Enumerable.Repeat(DeckFactory.CreateDeck().First(c => c.Id == "money.1"), 40).ToList();
            var cards = DeckFactory.CreateDeck();
            deck[0] = cards.First(c => c.Id == "planet.draco");
            deck[2] = cards.First(c => c.Id == "tax.regional.draco-andromeda");
            deck[4] = cards.First(c => c.ActionType == ActionType.DoubleTax);
            var scenario = new Scenario("Double Tax offer", "A levy and Double Tax with two plays left.", 2, deck,
                new Func<Game, Command>[] { game => new PlacePlanet(P0,
                    game.ViewFor(P0).Hand.First(c => c.Definition.Id == "planet.draco").InstanceId, StarSystemId.Draco) });
            GameLaunch.Setup = new GameSetup(scenario, openHands: true,
                seats: new[] { SeatKind.HumanPlayer, SeatKind.HumanPlayer });
            SceneManager.LoadScene(GameLaunch.GameScene);
            yield return WaitFor(() => Object.FindFirstObjectByType<EventPlayer>() != null
                && !Object.FindFirstObjectByType<EventPlayer>().IsPlaying
                && Object.FindFirstObjectByType<ScreenRenderer>().HandOf(P0).GetComponentsInChildren<CardJuice>().Length > 0);
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            CardJuice DoubleTaxCard() => renderer.HandOf(P0).GetComponentsInChildren<CardJuice>()
                .Single(c => c.name.StartsWith("action.double-tax#"));

            // Let CardJuice apply the controlled hop clock in LateUpdate.
            yield return null;
            Assert.IsNull(DoubleTaxCard().transform.Find(ScreenRenderer.UsableGlowName), "No glow before choosing a Tax Levy.");
            Assert.AreEqual(0f, DoubleTaxCard().Hop, "No hop before choosing a Tax Levy.");

            var levy = renderer.HandOf(P0).GetComponentsInChildren<CardJuice>()
                .Single(c => c.name.StartsWith("tax.regional.draco-andromeda#"));
            yield return Click(mouse, (RectTransform)levy.transform);
            yield return WaitFor(() => ButtonLabelled("Charge every opponent Tax") != null);
            yield return Click(mouse, (RectTransform)ButtonLabelled("Charge every opponent Tax").transform);
            yield return WaitFor(() => DoubleTaxCard().transform.Find(ScreenRenderer.UsableGlowName) != null);
            yield return WaitFor(() => DoubleTaxCard().Hop > 0f);
            Assert.IsNotNull(DoubleTaxCard().transform.Find(ScreenRenderer.UsableGlowName), "The offered Double Tax glows.");
            Assert.Greater(DoubleTaxCard().Hop, 0f, "The offered Double Tax hops.");
        }

        private static Button ButtonLabelled(string label) => Object.FindObjectsByType<Button>(FindObjectsSortMode.None)
            .FirstOrDefault(b => b.GetComponentInChildren<TMP_Text>() != null && b.GetComponentInChildren<TMP_Text>().text == label);

        private IEnumerator Click(Mouse mouse, RectTransform rect)
        {
            var point = Vector2.zero;
            yield return WaitFor(() => TryReachablePoint(rect, out point));
            Set(mouse.position, point);
            yield return null;
            Press(mouse.leftButton);
            yield return null;
            Release(mouse.leftButton);
            yield return null;
        }

        private static bool TryReachablePoint(RectTransform rect, out Vector2 point)
        {
            var hits = new List<RaycastResult>();
            foreach (var y in new[] { 0.5f, 0.75f, 0.9f, 0.25f, 0.1f })
            foreach (var x in new[] { 0.5f, 0.25f, 0.75f, 0.1f })
            {
                var local = rect.rect.min + Vector2.Scale(rect.rect.size, new Vector2(x, y));
                point = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(local));
                hits.Clear();
                EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = point }, hits);
                if (hits.Count > 0 && hits[0].gameObject.transform.IsChildOf(rect)) return true;
            }
            point = default;
            return false;
        }

        private static IEnumerator WaitFor(Func<bool> ready)
        {
            var deadline = Time.realtimeSinceStartup + 30f;
            while (!ready() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(ready(), "The expected screen state did not arrive.");
        }

        [UnityTest]
        public IEnumerator WithNothingUsable_NoCardGlowsOrHops()
        {
            GameLaunch.Settings.ReduceMotion = false;
            var deck = DeckFactory.CreateDeck()
                .Where(c => c.ActionType != ActionType.RaiseShields && c.ActionType != ActionType.DoubleTax).ToList();
            GameLaunch.Setup = new GameSetup(new Scenario("Plain", "No special cards.", 2, deck, new Func<Game, Command>[0]),
                openHands: true, seats: new[] { SeatKind.HumanPlayer, SeatKind.HumanPlayer });
            SceneManager.LoadScene(GameLaunch.GameScene);
            yield return null;
            yield return null;
            var playback = Object.FindFirstObjectByType<EventPlayer>();
            for (var waited = 0f; playback.IsPlaying && waited < 30f; waited += Time.unscaledDeltaTime) yield return null;
            yield return null;
            var hand = Object.FindFirstObjectByType<ScreenRenderer>().HandOf(new PlayerId(0));
            Assert.IsNotEmpty(hand.GetComponentsInChildren<CardJuice>());
            Assert.IsNull(hand.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name == ScreenRenderer.UsableGlowName));
            CardJuice.Clock = () => 0.25f;
            yield return null;
            Assert.IsTrue(hand.GetComponentsInChildren<CardJuice>().All(c => c.Hop == 0f));
        }

        private static bool IsShield(CardJuice card) => card.name.StartsWith("action.raise-shields#");

        /// <summary>P0 plays Bounty on P1; P1 holds two Raise Shields to answer it with.</summary>
        private static IEnumerator OpenWithTwoShieldsToAnswer()
        {
            var deck = DeckFactory.CreateDeck().ToList();
            var bounty = deck.First(c => c.ActionType == ActionType.Bounty);
            var shields = deck.Where(c => c.ActionType == ActionType.RaiseShields).Take(2).ToList();
            var orion = deck.First(c => c.Id == "planet.orion");
            deck.Remove(bounty);
            foreach (var shield in shields) deck.Remove(shield);
            deck.Remove(orion);
            deck.Insert(0, bounty);
            deck.Insert(1, shields[0]);
            deck.Insert(3, shields[1]);
            deck.Insert(5, orion);
            // Player 2 needs something payable on the table, or Bounty asks them nothing (Nothing to Pay).
            var scenario = new Scenario("Two shields", "Player 2 answers Bounty with one of two Raise Shields.", 2, deck,
                new Func<Game, Command>[]
                {
                    game => new EndTurn(P0),
                    game => new PlacePlanet(P1, game.ViewFor(P1).Hand.First(c => c.Definition == orion).InstanceId, StarSystemId.Orion),
                    game => new EndTurn(P1),
                    game => new PlayAction(P0,
                        game.ViewFor(P0).Hand.First(c => c.Definition.ActionType == ActionType.Bounty).InstanceId, P1),
                });
            GameLaunch.Setup = new GameSetup(scenario, openHands: true, seats: new[] { SeatKind.HumanPlayer, SeatKind.HumanPlayer });
            SceneManager.LoadScene(GameLaunch.GameScene);
            yield return null;
            yield return null;
            var playback = Object.FindFirstObjectByType<EventPlayer>();
            for (var waited = 0f; playback.IsPlaying && waited < 30f; waited += Time.unscaledDeltaTime) yield return null;
            yield return null;
            Assert.AreEqual(P1, Object.FindFirstObjectByType<ScreenRenderer>().Viewer);
        }
    }
}
