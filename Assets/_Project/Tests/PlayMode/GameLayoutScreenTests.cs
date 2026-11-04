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
        public IEnumerator HandAndStrip_AreCentredWithThreeSevenAndTenCards_AndClearEndTurn([Values(false, true)] bool portrait)
        {
            GameLaunch.Setup = new GameSetup(2, seed: 7UL, openHands: true);
            yield return Open();
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            renderer.ReduceMotion = true;
            renderer.HandSways = false;
            var layout = renderer.GetComponent<DeviceLayout>();
            var canvas = renderer.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var width = portrait ? 720 : 1920;
            var height = portrait ? 1280 : 1080;
            layout.Simulate(portrait ? DevicePlatform.Mobile : DevicePlatform.Desktop, portrait ? 360f : 800f,
                new Vector2Int(width, height), new Rect(0f, 0f, width, height));
            var screenRect = (RectTransform)canvas.transform;
            screenRect.sizeDelta = new Vector2(width, height);
            screenRect.localScale = Vector3.one;
            Canvas.ForceUpdateCanvases();

            var warp = DeckFactory.CreateDeck().First(d => d.Id == "action.warp-jump");
            var viewer = new PlayerId(0);
            foreach (var count in new[] { 3, 7, 10 })
            {
                var game = Game.Create(2, Enumerable.Repeat(warp, 50).ToArray(), new Pcg32(1));
                void Execute(Command command) => Assert.IsTrue(game.Execute(command).Accepted);
                void BankThree()
                {
                    for (var i = 0; i < 3; i++) Execute(new PlayToVault(viewer, game.ViewFor(viewer).Hand.First().InstanceId));
                }
                if (count == 3)
                {
                    BankThree();
                    Execute(new EndTurn(viewer));
                    Execute(new EndTurn(new PlayerId(1)));
                    BankThree();
                }
                else if (count == 10)
                    for (var i = 0; i < 3; i++) Execute(new PlayAction(viewer, game.ViewFor(viewer).Hand.First().InstanceId));
                var session = HotSeatSession.Start(game, openHands: true);
                renderer.Render(session.Screen, false);
                Canvas.ForceUpdateCanvases();
                var hand = renderer.HandOf(viewer);
                var cards = hand.GetComponentsInChildren<CardView>().Select(c => Bounds((RectTransform)c.transform)).ToArray();
                Assert.AreEqual(count, cards.Length);
                var centre = Bounds(screenRect).center.x;
                Assert.AreEqual(centre, (cards.Min(c => c.xMin) + cards.Max(c => c.xMax)) / 2f, 2f, $"{count} cards");
                Assert.AreEqual(centre, Bounds((RectTransform)hand.Find("Hand pip strip")).center.x, 2f);
                var endTurn = Bounds((RectTransform)renderer.GetComponentsInChildren<Button>().Single(b => b.name == "EndTurn").transform);
                Assert.IsFalse(cards.Any(c => c.Overlaps(endTurn)), "The fan narrows to clear END TURN.");
            }
        }

        private static Rect Bounds(RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            return Rect.MinMaxRect(corners.Min(c => c.x), corners.Min(c => c.y), corners.Max(c => c.x), corners.Max(c => c.y));
        }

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
                var pay = (HoloButton)buttons.Single(b => b.LabelText() == "PAY");
                var shields = (HoloButton)buttons.Single(b => b.LabelText() == "RAISE SHIELDS");
                // The design system gives a button that cannot be pressed its own, faded look: gold and teal when it can.
                Assert.AreEqual("F2C14E", ColorUtility.ToHtmlStringRGB(pay.LookFor(ButtonState.Normal).Fill));
                Assert.AreEqual("0A0E1A", ColorUtility.ToHtmlStringRGB(pay.LookFor(ButtonState.Normal).Label));
                Assert.AreEqual(ButtonKind.Outlined, shields.Kind, "Raise Shields in the Ledger is the outlined choice.");
                Assert.AreEqual("2FE6C4", ColorUtility.ToHtmlStringRGB(shields.LookFor(ButtonState.Normal).Label));
                Assert.AreEqual(choosePayment, pay.interactable);
                if (choosePayment) Assert.AreEqual("F2C14E", ColorUtility.ToHtmlStringRGB(((Image)pay.targetGraphic).color));
                else Assert.AreEqual(ColorUtility.ToHtmlStringRGB(pay.LookFor(ButtonState.Disabled).Fill), ColorUtility.ToHtmlStringRGB(((Image)pay.targetGraphic).color));
            }
        }

        /// <summary>Touches the first column of the Holo Floor, which opens its popover with the cards.</summary>
        private static void OpenFirstColumn(ScreenRenderer renderer) => UnityEngine.EventSystems.ExecuteEvents.Execute(renderer.FloorColumns[0].gameObject,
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
            OpenFirstColumn(renderer);
            Assert.AreEqual("F1F4FA", ColorUtility.ToHtmlStringRGB(renderer.FindCard(dual.InstanceId).GetComponent<Image>().color));

            Assert.IsTrue(game.Execute(new MovePlanet(player, dual.InstanceId, StarSystemId.Phoenix)).Accepted);
            renderer.Render(HotSeatSession.Start(game, openHands: true).Screen, false);
            yield return null;
            OpenFirstColumn(renderer);
            Assert.AreEqual("B5E61D", ColorUtility.ToHtmlStringRGB(renderer.FindCard(dual.InstanceId).GetComponent<Image>().color));

            Assert.IsTrue(game.Execute(new EndTurn(player)).Accepted);
            renderer.Render(HotSeatSession.Start(game, openHands: true).Screen, false);
            yield return null;
            renderer.ToggleCommPod(player);
            var opponentCard = renderer.CommPodDrawerOf(player).GetComponentsInChildren<CardPointer>()
                .Single(p => p.name == dual.ToString());
            Assert.AreEqual("B5E61D", ColorUtility.ToHtmlStringRGB(opponentCard.GetComponent<Image>().color));
        }

        [UnityTest]
        public IEnumerator PlayedPile_ShowsTheCount_AndClickingItOpensEveryCard()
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

            var pile = Object.FindFirstObjectByType<ScreenRenderer>().PlayedPile;
            Assert.AreEqual(1, pile.GetComponentsInChildren<CardView>().Length, "Only the top card shows on the pile.");
            Assert.IsTrue(pile.GetComponentsInChildren<TMP_Text>().Any(t => t.text == "2 cards"));
            yield return Click((RectTransform)pile.Find("Open"));
            var overlay = Object.FindObjectsByType<Image>(FindObjectsSortMode.None)
                .Single(i => i.isActiveAndEnabled && i.name == "Played Pile" && i.transform.parent.name == "Overlay");
            Assert.AreEqual(2, overlay.GetComponentsInChildren<CardView>().Length, "The whole Played Pile still opens.");
        }

        [UnityTest]
        public IEnumerator PlayedPile_CountUpdatesFromOneToThree_AndClearsAfterReshuffling()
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
                Assert.IsTrue(renderer.PlayedPile.GetComponentsInChildren<TMP_Text>().Any(t => t.text == (count == 1 ? "1 card" : $"{count} cards")));
            }

            Assert.IsTrue(game.Execute(new EndTurn(player)).Accepted);
            var discarded = game.ViewFor(player).Hand.Take(3).Select(c => c.InstanceId).ToArray();
            var result = game.Execute(new DiscardCards(player, discarded));
            Assert.IsTrue(result.Accepted);
            Assert.IsTrue(result.Events.Any(e => e is DrawPileReshuffled));
            renderer.Render(HotSeatSession.Start(game, openHands: true).Screen, false);
            yield return null;
            Assert.IsEmpty(renderer.PlayedPile.GetComponentsInChildren<CardView>());
            Assert.IsTrue(renderer.PlayedPile.GetComponentsInChildren<TMP_Text>().Any(t => t.text == "0 cards"));
        }

        [UnityTest]
        public IEnumerator PlayedPile_OpensAllDiscardedCards_InDiscardOrder()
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
            Func<Game, Command> end = _ => new EndTurn(player, forced: true);
            Func<Game, Command> playWarp = game => new PlayAction(player,
                game.ViewFor(player).Hand.First(c => c.Definition.Id == "action.warp-jump").InstanceId);
            GameLaunch.Setup = new GameSetup(new Scenario("Four discards", "Four Money cards discarded.", 2,
                ordered, new Func<Game, Command>[] { end, _ => new EndTurn(new PlayerId(1)), playWarp, playWarp, end,
                    game => new DiscardCards(player, game.ViewFor(player).Hand.Take(4).Select(c => c.InstanceId).ToArray()) }),
                openHands: true, seats: new[] { SeatKind.HumanPlayer, SeatKind.HumanPlayer });
            yield return Open();

            var pile = Object.FindFirstObjectByType<ScreenRenderer>().PlayedPile;
            Assert.AreEqual(1, pile.GetComponentsInChildren<CardView>().Length, "Only the top card shows on the pile.");
            yield return Click((RectTransform)pile.Find("Open"));
            var overlay = Object.FindObjectsByType<Image>(FindObjectsSortMode.None)
                .Single(i => i.isActiveAndEnabled && i.name == "Played Pile" && i.transform.parent.name == "Overlay");
            Assert.AreEqual(6, overlay.GetComponentsInChildren<CardView>().Length, "Four discards and the two Warp Jumps all open.");
        }

        [UnityTest]
        public IEnumerator EmptyPlayedPile_ShowsEmpty_AndOpensAnEmptyPile()
        {
            GameLaunch.Setup = new GameSetup(2, seed: 7UL);
            yield return Open();
            var pile = Object.FindFirstObjectByType<ScreenRenderer>().PlayedPile;
            Assert.IsEmpty(pile.GetComponentsInChildren<CardPointer>());
            Assert.IsTrue(pile.GetComponentsInChildren<TMP_Text>().Any(t => t.text == "0 cards"));
            yield return Click(pile);
            Assert.IsTrue(Object.FindObjectsByType<TMP_Text>(FindObjectsSortMode.None)
                .Any(t => t.isActiveAndEnabled && t.text == "PLAYED PILE · 0 · TOP CARD LAST"));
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
