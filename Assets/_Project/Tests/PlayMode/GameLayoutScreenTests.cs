using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;
using StarCartel.Presentation;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace StarCartel.Tests
{
    public class GameLayoutScreenTests : PlayModeInputFixture
    {
        private Mouse _mouse;

        [TearDown]
        public void ForgetSetup() => GameLaunch.Setup = null;

        [UnityTest]
        public IEnumerator PlayAgainButton_RotatesStartingPlayerAndANewMenuSetupResetsIt()
        {
            var names = new[] { "Ada", "Grace", "Linus" };
            var seats = Enumerable.Repeat(SeatKind.HumanPlayer, 3).ToArray();
            GameLaunch.Setup = new GameSetup(3, names, seed: 7UL, seats: seats);
            yield return Open();

            var won = Scenarios.Find(Scenarios.OneMoveFromWinning).CreateGame();
            var player = new PlayerId(0);
            var draco = won.ViewFor(player).Hand.Single(c => c.Definition.Id == "planet.draco");
            Assert.IsTrue(won.Execute(new PlacePlanet(player, draco.InstanceId, StarSystemId.Draco)).Accepted);
            var winnerScreen = HotSeatSession.Start(won, openHands: true).Screen;

            foreach (var nextName in new[] { "Grace", "Linus", "Ada" })
            {
                var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
                renderer.Render(winnerScreen, false);
                yield return null;
                var playAgain = renderer.GetComponentsInChildren<Button>().Single(b => b.name == "PlayAgain");
                yield return Click((RectTransform)playAgain.transform);
                Assert.IsTrue(renderer.GetComponentsInChildren<TMP_Text>()
                    .Any(t => t.text == $"Only {nextName} should look at the screen now."));
            }

            GameLaunch.StartGame(new GameSetup(3, names, seed: 7UL, seats: seats));
            yield return null;
            yield return null;
            Assert.IsTrue(Object.FindFirstObjectByType<ScreenRenderer>().GetComponentsInChildren<TMP_Text>()
                .Any(t => t.text == "Only Ada should look at the screen now."));
        }

        [UnityTest]
        public IEnumerator PaymentButtons_ShowGoldPayAndAccentRaiseShields()
        {
            GameLaunch.Setup = new GameSetup(2, seed: 7UL);
            yield return Open();
            var game = Scenarios.Find(Scenarios.ShieldChainReady).CreateGame();
            var player = new PlayerId(0);
            var bounty = game.ViewFor(player).Hand.First(c => c.Definition.Id == "action.bounty");
            Assert.IsTrue(game.Execute(new PlayAction(player, bounty.InstanceId, new PlayerId(1))).Accepted);
            var session = HotSeatSession.Start(game, openHands: true);
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();

            foreach (var choosePayment in new[] { false, true })
            {
                if (choosePayment)
                    session.ClickCard(session.Screen.Vault.First(c => c.Definition.CashValue == 5).InstanceId);
                renderer.Render(session.Screen, false);
                yield return new WaitForSecondsRealtime(Tokens.Motion.FadeDuration * 3f);
                var buttons = renderer.GetComponentsInChildren<Button>();
                var pay = (HoloButton)buttons.Single(b => b.GetComponentInChildren<TMP_Text>()?.text == "PAY");
                var shields = (HoloButton)buttons.Single(b => b.GetComponentInChildren<TMP_Text>()?.text == "RAISE SHIELDS");
                // The design system gives a button that cannot be pressed its own, faded look: gold and teal when it can.
                Assert.AreEqual("F2C14E", ColorUtility.ToHtmlStringRGB(pay.LookFor(ButtonState.Normal).Fill));
                Assert.AreEqual("0A0E1A", ColorUtility.ToHtmlStringRGB(pay.LookFor(ButtonState.Normal).Label));
                Assert.AreEqual("2FE6C4", ColorUtility.ToHtmlStringRGB(shields.LookFor(ButtonState.Normal).Fill));
                Assert.AreEqual(choosePayment, pay.interactable);
                if (choosePayment) Assert.AreEqual("F2C14E", ColorUtility.ToHtmlStringRGB(((Image)pay.targetGraphic).color));
                else Assert.AreEqual(ColorUtility.ToHtmlStringRGB(pay.LookFor(ButtonState.Disabled).Fill), ColorUtility.ToHtmlStringRGB(((Image)pay.targetGraphic).color));
            }
        }

        /// <summary>Touches the first node of the Orbit Rail, which opens its popover with the cards.</summary>
        private static void OpenFirstNode(ScreenRenderer renderer) => UnityEngine.EventSystems.ExecuteEvents.Execute(renderer.RailNodes[0].gameObject,
            new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current), UnityEngine.EventSystems.ExecuteEvents.pointerClickHandler);

        [UnityTest]
        public IEnumerator DualPlanetFrame_FollowsItsStarSystem_OnOwnAndOpponentTables()
        {
            GameLaunch.Setup = new GameSetup(2, seed: 7UL);
            yield return Open();
            var game = Scenarios.Find(Scenarios.PlanetsToPlace).CreateGame();
            var player = new PlayerId(0);
            var dual = game.ViewFor(player).Tables[player].SelectMany(g => g.Cards)
                .Single(c => c.Definition.Kind == CardKind.DualPlanet);
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();

            renderer.Render(HotSeatSession.Start(game, openHands: true).Screen, false);
            yield return null;
            OpenFirstNode(renderer);
            Assert.AreEqual("F1F4FA", ColorUtility.ToHtmlStringRGB(renderer.FindCard(dual.InstanceId).GetComponent<Image>().color));

            Assert.IsTrue(game.Execute(new MovePlanet(player, dual.InstanceId, StarSystemId.Phoenix)).Accepted);
            renderer.Render(HotSeatSession.Start(game, openHands: true).Screen, false);
            yield return null;
            OpenFirstNode(renderer);
            Assert.AreEqual("B5E61D", ColorUtility.ToHtmlStringRGB(renderer.FindCard(dual.InstanceId).GetComponent<Image>().color));

            Assert.IsTrue(game.Execute(new EndTurn(player)).Accepted);
            renderer.Render(HotSeatSession.Start(game, openHands: true).Screen, false);
            yield return null;
            var opponentCard = renderer.TableOf(player).GetComponentsInChildren<CardPointer>()
                .Single(p => p.name == dual.ToString());
            Assert.AreEqual("B5E61D", ColorUtility.ToHtmlStringRGB(opponentCard.GetComponent<Image>().color));
        }

        [UnityTest]
        public IEnumerator OpponentPanels_FollowTurnOrderLeftToRight_ForTwoThroughFivePlayers()
        {
            for (var count = 2; count <= 5; count++)
            {
                var names = Enumerable.Range(1, count).Select(i => $"Seat {i}").ToArray();
                GameLaunch.Setup = new GameSetup(count, names, seed: 7UL);
                yield return Open();

                var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
                var panels = Enumerable.Range(1, count - 1).Select(i => renderer.TableOf(new PlayerId(i))).ToArray();
                Assert.AreEqual(count - 1, panels.Length);
                Assert.IsTrue(panels[0].GetComponentsInChildren<TMP_Text>().Any(t => t.text == "NEXT"));
                for (var i = 1; i < panels.Length; i++)
                    Assert.Less(panels[i - 1].position.x, panels[i].position.x, $"Turn order in a {count}-player game.");
                if (count == 2)
                    Assert.AreEqual(((RectTransform)panels[0].parent).rect.width,
                        panels[0].anchoredPosition.x + panels[0].rect.width, 0.1f, "The single panel keeps its right-edge position.");
            }
        }

        [UnityTest]
        public IEnumerator DiscardPile_ShowsTwoCardFaces_AndClickingItOpensEveryCard()
        {
            var warp = DeckFactory.CreateDeck().First(d => d.Id == "action.warp-jump");
            var money = DeckFactory.CreateDeck().First(d => d.Id == "money.1");
            var deck = Enumerable.Repeat(money, 40).ToArray();
            deck[0] = deck[2] = warp;
            var player = new PlayerId(0);
            Func<Game, Command> playWarp = game => new PlayAction(player,
                game.ViewFor(player).Hand.First(c => c.Definition.Id == warp.Id).InstanceId);
            GameLaunch.Setup = new GameSetup(new Scenario("Two discards", "Two Warp Jumps played.", 2,
                deck, new[] { playWarp, playWarp }));
            yield return Open();

            var pile = Object.FindFirstObjectByType<ScreenRenderer>().DiscardPile;
            var pointers = pile.GetComponentsInChildren<CardPointer>();
            Assert.AreEqual(2, pointers.Length, "Both discarded cards are on the pile.");
            var faces = pile.GetComponentsInChildren<CardView>();
            Assert.AreEqual(2, faces.Length, "The pile uses real card faces.");
            Assert.AreEqual(0.8f, faces.Last().transform.localScale.x, 0.01f);
            Assert.Less(faces[0].transform.GetSiblingIndex(), faces[1].transform.GetSiblingIndex());
            Assert.IsTrue(pile.GetComponentsInChildren<TMP_Text>().Any(t => t.text == "Warp Jump"));
            Assert.IsTrue(pile.GetComponentsInChildren<TMP_Text>().Any(t => t.text.Contains("Draw 2 cards")));

            yield return Click((RectTransform)pointers.Last().transform);

            var overlay = Object.FindObjectsByType<Image>(FindObjectsSortMode.None)
                .Single(i => i.isActiveAndEnabled && i.name == "Discard pile" && i.transform.parent.name == "Overlay");
            Assert.AreEqual(2, overlay.GetComponentsInChildren<CardView>().Length, "The whole discard pile still opens.");
        }

        [UnityTest]
        public IEnumerator DiscardFan_UpdatesFromOneToThreeCards_AndClearsAfterReshuffling()
        {
            GameLaunch.Setup = new GameSetup(2, seed: 7UL);
            yield return Open();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var warp = DeckFactory.CreateDeck().First(d => d.Id == "action.warp-jump");
            var game = Game.Create(2, Enumerable.Repeat(warp, 18).ToArray(), new Pcg32(1));
            var player = new PlayerId(0);

            for (var count = 1; count <= 3; count++)
            {
                var card = game.ViewFor(player).Hand.First();
                Assert.IsTrue(game.Execute(new PlayAction(player, card.InstanceId)).Accepted);
                renderer.Render(HotSeatSession.Start(game, openHands: true).Screen, false);
                yield return null;
                var faces = renderer.DiscardPile.GetComponentsInChildren<CardView>();
                Assert.AreEqual(count, faces.Length);
                Assert.AreSame(renderer.FindCard(card.InstanceId), faces.Last(), "Newest discard is in front.");
                Assert.AreEqual(Quaternion.identity, faces.Last().transform.localRotation, "Top card stays upright.");
                if (count > 1)
                    Assert.Less(faces[0].transform.position.x, faces.Last().transform.position.x, "Older cards peek out on the left.");
            }

            Assert.IsTrue(game.Execute(new EndTurn(player)).Accepted);
            var discarded = game.ViewFor(player).Hand.Take(3).Select(c => c.InstanceId).ToArray();
            var result = game.Execute(new DiscardCards(player, discarded));
            Assert.IsTrue(result.Accepted);
            Assert.IsTrue(result.Events.Any(e => e is DrawPileReshuffled));
            renderer.Render(HotSeatSession.Start(game, openHands: true).Screen, false);
            yield return null;
            Assert.IsEmpty(renderer.DiscardPile.GetComponentsInChildren<CardView>());
            Assert.IsTrue(renderer.DiscardPile.GetComponentsInChildren<TMP_Text>().Any(t => t.text == "EMPTY"));
        }

        [UnityTest]
        public IEnumerator DiscardFan_ShowsOnlyTheLastThreeCards_InDiscardOrder()
        {
            var deck = DeckFactory.CreateDeck();
            var money = deck.First(d => d.Id == "money.1");
            var ordered = Enumerable.Repeat(money, 40).ToArray();
            ordered[0] = deck.First(d => d.Id == "money.2");
            ordered[2] = deck.First(d => d.Id == "money.3");
            ordered[4] = deck.First(d => d.Id == "money.4");
            ordered[6] = deck.First(d => d.Id == "money.5");
            ordered[8] = ordered[10] = deck.First(d => d.Id == "action.warp-jump");
            var player = new PlayerId(0);
            Func<Game, Command> end = _ => new EndTurn(player);
            Func<Game, Command> playWarp = game => new PlayAction(player,
                game.ViewFor(player).Hand.First(c => c.Definition.Id == "action.warp-jump").InstanceId);
            GameLaunch.Setup = new GameSetup(new Scenario("Four discards", "Four Money cards discarded.", 2,
                ordered, new Func<Game, Command>[] { end, _ => new EndTurn(new PlayerId(1)), playWarp, playWarp, end,
                    game => new DiscardCards(player, game.ViewFor(player).Hand.Take(4).Select(c => c.InstanceId).ToArray()) }),
                openHands: true, seats: new[] { SeatKind.HumanPlayer, SeatKind.HumanPlayer });
            yield return Open();

            var pile = Object.FindFirstObjectByType<ScreenRenderer>().DiscardPile;
            CollectionAssert.AreEqual(new[] { "money.3", "money.4", "money.5" },
                pile.GetComponentsInChildren<CardView>().Select(c => c.Definition.Id).ToArray());
            yield return Click((RectTransform)pile.GetComponentsInChildren<CardView>().Last().transform);
            var overlay = Object.FindObjectsByType<Image>(FindObjectsSortMode.None)
                .Single(i => i.isActiveAndEnabled && i.name == "Discard pile" && i.transform.parent.name == "Overlay");
            Assert.AreEqual(6, overlay.GetComponentsInChildren<CardView>().Length, "Four discards and the two Warp Jumps all open.");
        }

        [UnityTest]
        public IEnumerator EmptyDiscardPile_ShowsEmpty_AndOpensAnEmptyPile()
        {
            GameLaunch.Setup = new GameSetup(2, seed: 7UL);
            yield return Open();
            var pile = Object.FindFirstObjectByType<ScreenRenderer>().DiscardPile;
            Assert.IsEmpty(pile.GetComponentsInChildren<CardPointer>());
            Assert.IsTrue(pile.GetComponentsInChildren<TMP_Text>().Any(t => t.text == "EMPTY"));
            yield return Click(pile);
            Assert.IsTrue(Object.FindObjectsByType<TMP_Text>(FindObjectsSortMode.None)
                .Any(t => t.isActiveAndEnabled && t.text == "DISCARD PILE  EMPTY"));
        }

        private IEnumerator Open()
        {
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
