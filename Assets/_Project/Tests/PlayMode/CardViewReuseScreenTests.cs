using System.Collections;
using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;
using StarCartel.Presentation;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace StarCartel.Tests
{
    /// <summary>
    /// The game screen is drawn again at every step but does not destroy and rebuild its cards: a card that is still on the
    /// screen keeps its view, a card that leaves hands its view back to a pool, and a view that comes back shows exactly what a
    /// new one would.
    /// </summary>
    public class CardViewReuseScreenTests : PlayModeInputFixture
    {
        private ScreenRenderer _renderer;

        [TearDown] public void Cleanup() => GameLaunch.Setup = null;

        private IEnumerator Open()
        {
            GameLaunch.Setup = new GameSetup(2, seed: 7UL, openHands: true,
                seats: new[] { SeatKind.HumanPlayer, SeatKind.HumanPlayer });
            yield return PlayModeWait.OpenGameScene();
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            _renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            _renderer.ReduceMotion = true;
            _renderer.HandSways = false;
        }

        /// <summary>Waits until every card of <paramref name="cards"/> is drawn in the viewer's hand.</summary>
        private IEnumerator WaitForInTheHand(Card[] cards) => PlayModeWait.Until(() => cards.All(c =>
        {
            var view = _renderer.FindCard(c.InstanceId);
            return view != null && view.gameObject.activeInHierarchy && view.transform.IsChildOf(_renderer.HandOf(_renderer.Viewer));
        }), "the new cards to be drawn in the hand");

        private static int CardViewsInTheScene() => Resources.FindObjectsOfTypeAll<CardView>().Count(c => c.gameObject.scene.IsValid());

        [UnityTest]
        public IEnumerator AViewLeavingPayment_KeepsItsHoloFloorValuePosition()
        {
            yield return Open();
            var session = HotSeatSession.Start(Scenarios.Find(Scenarios.PaymentDue).CreateGame(), openHands: true);
            _renderer.Render(session.Screen, false);
            var planet = session.Screen.Floor.SelectMany(c => c.Stack).First(c => c.Definition.Kind == CardKind.Planet);
            var view = _renderer.FindCard(planet.InstanceId);
            var badge = (RectTransform)view.transform.Find("CashBadge");
            var payingPosition = badge.anchoredPosition;
            foreach (var id in session.Screen.SelectableCards.ToArray())
            {
                session.ClickCard(id);
                if (session.Screen.CanConfirm) break;
            }
            session.Confirm();
            session.PlaybackFinished();
            _renderer.Render(session.Screen, false);
            Assert.AreSame(view, _renderer.FindCard(planet.InstanceId), "The same Planet view returns to the Holo Floor.");
            Assert.Less(badge.anchoredPosition.y, -CardView.BadgeInset, "The Holo Floor value returns below the name band.");
            Assert.AreEqual(badge.anchoredPosition.y, payingPosition.y, 0.01f, "Payment and Holo Floor share the value position.");
        }

        [UnityTest]
        public IEnumerator APooledViewSwitchingBetweenCrystalAndOtherCards_RestoresPillVisibility()
        {
            yield return Open();
            var definitions = DeckFactory.CreateDeck();
            var crystal = definitions.First(d => d.Kind == CardKind.Money);
            var planet = definitions.First(d => d.Kind == CardKind.Planet);
            var action = definitions.First(d => d.Kind == CardKind.Action && d.CashValue > 0);
            var root = new GameObject("Reuse test", typeof(RectTransform));
            var area = (RectTransform)root.transform;
            var parking = new GameObject("Parking", typeof(RectTransform));
            parking.transform.SetParent(area);
            parking.SetActive(false);
            var template = Object.FindFirstObjectByType<CardView>();
            var pool = new CardViewPool(template, (RectTransform)parking.transform, view => { });
            try
            {
                CardView previous = null;
                var id = 9000;
                foreach (var definition in new[] { crystal, planet, crystal, action, crystal })
                {
                    var view = pool.Acquire(id++, definition, null, default, area);
                    pool.Show(view, definition, null, default);
                    view.PlateOnTop = true;
                    if (previous != null) Assert.AreSame(previous, view, "The released view is reused.");
                    Assert.AreEqual(definition.Kind != CardKind.Money,
                        view.transform.Find("CashBadge").gameObject.activeSelf, definition.Id);
                    previous = view;
                    pool.ParkWithin(area, parking.transform, null);
                }
            }
            finally { Object.Destroy(root); }
        }

        [UnityTest]
        public IEnumerator ACardUnchangedBetweenTwoRenders_KeepsTheSameView()
        {
            yield return Open();
            var session = HotSeatSession.Start(Scenarios.Find(Scenarios.TablesInPlay).CreateGame(), openHands: true);
            session.PlaybackFinished();
            _renderer.Render(session.Screen, false);
            var ids = session.Screen.Hand.Select(c => c.InstanceId).Concat(session.Screen.Floor.SelectMany(c => c.Stack).Select(c => c.InstanceId)).ToArray();
            Assert.IsNotEmpty(ids);
            var before = ids.ToDictionary(id => id, id => _renderer.FindCard(id));
            Assert.IsTrue(before.Values.All(v => v != null), "Every card of the hand and the Table is drawn.");

            _renderer.Render(session.Screen, false);

            foreach (var id in ids)
                Assert.AreSame(before[id], _renderer.FindCard(id), $"Card {id} keeps the view it had.");
        }

        [UnityTest]
        public IEnumerator DrawingTheSameScreenAgain_CreatesNoNewCardView()
        {
            yield return Open();
            var session = HotSeatSession.Start(Scenarios.Find(Scenarios.TablesInPlay).CreateGame(), openHands: true);
            session.PlaybackFinished();
            _renderer.Render(session.Screen, false);
            var created = CardViewsInTheScene();

            for (var i = 0; i < 3; i++) _renderer.Render(session.Screen, false);

            Assert.AreEqual(created, CardViewsInTheScene(), "No card view is created or destroyed by drawing the same screen.");
        }

        [UnityTest]
        public IEnumerator ACardThatLeaves_HandsItsViewToACardThatComes()
        {
            yield return Open();
            var session = HotSeatSession.Start(2, 7UL, openHands: true);
            session.PlaybackFinished();
            var money = DeckFactory.CreateDeck().First(d => d.Id == "money.1");
            var first = Enumerable.Range(0, 4).Select(i => new Card(2000 + i, money)).ToArray();
            _renderer.Render(WithHand(session.Screen, first), false);
            yield return WaitForInTheHand(first);
            var created = CardViewsInTheScene();

            var second = Enumerable.Range(0, 4).Select(i => new Card(3000 + i, money)).ToArray();
            _renderer.Render(WithHand(session.Screen, second), false);
            yield return WaitForInTheHand(second);

            Assert.AreEqual(created, CardViewsInTheScene(), "The four new cards used the views of the four that left.");
            foreach (var card in second)
            {
                var view = _renderer.FindCard(card.InstanceId);
                Assert.IsNotNull(view);
                Assert.AreSame(card.Definition, view.Definition);
                Assert.IsTrue(view.gameObject.activeInHierarchy);
                Assert.IsTrue(view.transform.IsChildOf(_renderer.HandOf(_renderer.Viewer)));
            }
            Assert.IsNull(_renderer.FindCard(first[0].InstanceId), "A card that left is no longer drawn.");
        }

        [UnityTest]
        public IEnumerator AMoneyViewReboundToOtherKinds_ShowsOnlyTheNewCardFace()
        {
            yield return Open();
            var session = HotSeatSession.Start(2, 7UL, openHands: true);
            session.PlaybackFinished();
            var deck = DeckFactory.CreateDeck();
            var money = deck.First(d => d.Id == "money.3");
            foreach (var kind in new[] { CardKind.Planet, CardKind.RegionalTaxLevy, CardKind.UniversalTaxLevy, CardKind.Action })
            {
                var oldCard = new Card(5000, money);
                _renderer.Render(WithHand(session.Screen, new[] { oldCard }), false);
                yield return WaitForInTheHand(new[] { oldCard });
                var view = _renderer.FindCard(oldCard.InstanceId);
                // Exercise rebind on the actual pooled view; the pool may otherwise prefer a parked view
                // that already shows this definition instead of the money view.
                view.Show(money, null);
                view.Show(deck.First(d => d.Kind == kind), null);
                Assert.IsFalse(view.GetComponentsInChildren<TMP_Text>().Any(t => t.name.StartsWith("Corner")),
                    kind + " has no old money corner text");
                Assert.IsFalse(view.transform.Find("Face/Chip").gameObject.activeSelf, kind + " has no money chip");
                Assert.IsFalse(view.transform.Find("Face/ChipFrame").gameObject.activeSelf);
                Assert.IsFalse(view.transform.Find("Face/ChipSheen").gameObject.activeSelf);
                Assert.IsTrue(view.transform.Find("Face/Body").gameObject.activeSelf);
                Assert.IsTrue(view.transform.Find("Face/Name").gameObject.activeSelf);
            }
        }

        [UnityTest]
        public IEnumerator AViewThatComesBack_ShowsNoTraceOfWhatItWasBefore()
        {
            yield return Open();
            var session = HotSeatSession.Start(2, 7UL, openHands: true);
            session.PlaybackFinished();
            var card = session.Screen.Hand.First(c => session.Screen.SelectableCards.Contains(c.InstanceId));
            _renderer.Render(session.Screen, false);
            var view = _renderer.FindCard(card.InstanceId);
            session.SelectCard(card.InstanceId);
            _renderer.Render(session.Screen, false);
            Assert.AreSame(view, _renderer.FindCard(card.InstanceId), "The selected card keeps its view.");
            Assert.IsNotNull(view.GetComponent<Outline>(), "The selected card is outlined.");

            session.Cancel();
            _renderer.Render(session.Screen, false);

            Assert.AreSame(view, _renderer.FindCard(card.InstanceId));
            Assert.IsNull(view.GetComponent<Outline>(), "The outline went with the selection.");
            Assert.IsNull(view.GetComponent<CanvasGroup>(), "No dimming stays on the card.");
            Assert.AreEqual(1, view.GetComponents<CardPointer>().Length, "The card has one click handler.");
            Assert.AreEqual(1, view.GetComponents<CardDrag>().Length, "The card has one drag handler.");
            Assert.AreEqual(1, view.GetComponents<CardJuice>().Length, "The card has one juice.");
        }

        [UnityTest]
        public IEnumerator AViewThatFirstWasASmallPodCard_ClicksAgainInTheHand()
        {
            yield return Open();
            var session = HotSeatSession.Start(Scenarios.Find(Scenarios.TablesInPlay).CreateGame(), openHands: true);
            session.PlaybackFinished();
            _renderer.Render(session.Screen, false);
            var money = DeckFactory.CreateDeck().First(d => d.Id == "money.1");
            var fresh = Enumerable.Range(0, 30).Select(i => new Card(4000 + i, money)).ToArray();
            _renderer.Render(WithHand(session.Screen, fresh), false);
            yield return WaitForInTheHand(fresh.Take(3).ToArray());

            foreach (var card in fresh.Take(3))
            {
                var view = _renderer.FindCard(card.InstanceId);
                Assert.IsNotNull(view);
                Assert.IsTrue(view.GetComponentsInChildren<Graphic>().Where(g => g.raycastTarget).Any(),
                    "A card in the hand catches the pointer.");
            }
        }

        /// <summary>The screen with <paramref name="hand"/> as the viewer's hand.</summary>
        private static ScreenModel WithHand(ScreenModel s, Card[] hand) => new ScreenModel(
            s.Viewer, s.View, s.PlayerNames, s.Difficulties, s.Opponents, s.Vault, hand, s.AutoSort,
            s.SelectableCards, s.SelectedCard, s.PlayOptions, s.SelectableSystems, s.CanSelectUnassigned,
            s.SelectablePlayers, s.Confirmation, s.ChosenCards, s.HighlightedCards, s.TargetedCards,
            s.TargetText, s.PlayedPile, s.MoveLog, s.CanEndTurn, s.CanConfirm, s.CanAcceptAction,
            s.CanRaiseShields, s.ShieldPrompt, s.CanCancel, s.Prompt, s.Panel, s.PanelText,
            s.ShieldsWindowTimeLeft, s.TurnTimeLeft, s.EventsToPlay, s.Playback, s.ShowsHandoffScreen,
            s.InputLocked, s.Rejection, s.WinnerScreen, s.WaitingOnAI, s.AIStepDue, s.AIThinking, s.Hands,
            s.DropZones, s.Floor, s.LedgersToPlay, s.Ledger, s.PlayedPileTopOwner, s.TurnTimeLimit);
    }
}
