using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    public class HotSeatSessionTests
    {
        [Test]
        public void Start_ShowsTheFirstPlayerTheirOwnViewOfTheOpeningTurn()
        {
            var session = HotSeatSession.Start(3, 7UL, openHands: true);

            var screen = session.Screen;

            Assert.AreEqual(P0, screen.Viewer);
            Assert.AreEqual(P0, screen.View.Viewer);
            Assert.AreEqual(P0, screen.View.ActivePlayer);
            Assert.AreEqual(CoreInfo.StartingHandSize + CoreInfo.CardsDrawnPerTurn, screen.View.Hand.Count);
            Assert.AreEqual(CoreInfo.MaxPlaysPerTurn, screen.View.PlaysLeft);
            Assert.AreEqual(DecisionPanel.None, screen.Panel);
            Assert.IsFalse(screen.ShowsHandoffScreen);
            Assert.IsEmpty(screen.Prompt);
        }

        [Test]
        public void Start_PlaysTheDealAndFirstDrawAsTheFirstPlayerMaySeeThem()
        {
            var session = HotSeatSession.Start(3, 7UL, openHands: true);

            var screen = session.Screen;

            Assert.IsTrue(screen.InputLocked);
            var deals = screen.EventsToPlay.OfType<CardsDealt>().ToList();
            Assert.AreEqual(3, deals.Count);
            Assert.IsNotNull(deals.Single(e => e.Player == P0).Cards);
            Assert.IsTrue(deals.Where(e => e.Player != P0).All(e => e.Cards == null && e.Count == CoreInfo.StartingHandSize));
            Assert.AreEqual(P0, screen.EventsToPlay.OfType<CardsDrawn>().Single().Player);
        }

        [Test]
        public void PlaybackFinished_UnlocksInputAndClearsTheEvents()
        {
            var session = HotSeatSession.Start(3, 7UL, openHands: true);

            session.PlaybackFinished();

            Assert.IsFalse(session.Screen.InputLocked);
            Assert.IsEmpty(session.Screen.EventsToPlay);
            Assert.IsTrue(session.Screen.CanEndTurn);
        }

        [Test]
        public void OnTheirTurn_EveryCardWithALegalPlayIsSelectable_AndNothingIsHighlighted()
        {
            // With plays left, every card can at least go into the Vault or, for a Planet, onto the Table.
            var session = HotSeatSession.Start(3, 7UL, openHands: true);
            session.PlaybackFinished();

            var screen = session.Screen;

            CollectionAssert.AreEquivalent(screen.View.Hand.Select(c => c.InstanceId), screen.SelectableCards);
            Assert.IsEmpty(screen.HighlightedCards);
        }

        [Test]
        public void WhileInputIsLocked_NothingIsSelectableAndTheTurnCannotEnd()
        {
            var session = HotSeatSession.Start(3, 7UL, openHands: true);

            session.EndTurn();

            var screen = session.Screen;
            Assert.AreEqual(P0, screen.View.ActivePlayer);
            Assert.IsFalse(screen.CanEndTurn);
            Assert.IsEmpty(screen.SelectableCards);
        }

        [Test]
        public void EndTurn_PassesTheScreenToTheNextPlayer()
        {
            var session = HotSeatSession.Start(3, 7UL, openHands: true);
            session.PlaybackFinished();

            session.EndTurn();

            var screen = session.Screen;
            Assert.AreEqual(P1, screen.Viewer);
            Assert.AreEqual(P1, screen.View.Viewer);
            Assert.AreEqual(P1, screen.View.ActivePlayer);
            Assert.AreEqual(CoreInfo.MaxPlaysPerTurn, screen.View.PlaysLeft);
            Assert.AreEqual(CoreInfo.StartingHandSize + CoreInfo.CardsDrawnPerTurn, screen.View.Hand.Count);
            Assert.AreEqual(CoreInfo.StartingHandSize + CoreInfo.CardsDrawnPerTurn, screen.View.OpponentHandSizes[P0]);
            Assert.IsEmpty(screen.Prompt);
            Assert.IsNull(screen.Rejection);
        }

        [Test]
        public void EndTurn_PlaysTheTurnChangeWithTheNewPlayersDraw()
        {
            var session = HotSeatSession.Start(3, 7UL, openHands: true);
            session.PlaybackFinished();

            session.EndTurn();

            var screen = session.Screen;
            Assert.IsTrue(screen.InputLocked);
            Assert.AreEqual(P0, screen.EventsToPlay.OfType<TurnEnded>().Single().Player);
            Assert.AreEqual(P1, screen.EventsToPlay.OfType<TurnStarted>().Single().Player);
            var drawn = screen.EventsToPlay.OfType<CardsDrawn>().Single();
            Assert.AreEqual(P1, drawn.Player);
            CollectionAssert.IsSubsetOf(drawn.Cards, screen.View.Hand);
        }

        [Test]
        public void EndTurn_AfterTheLastPlayer_ComesBackToTheFirstWithTwoMoreCards()
        {
            var session = HotSeatSession.Start(2, 7UL, openHands: true);
            session.PlaybackFinished();
            session.EndTurn();
            session.PlaybackFinished();

            session.EndTurn();

            Assert.AreEqual(P0, session.Screen.Viewer);
            Assert.AreEqual(CoreInfo.StartingHandSize + 2 * CoreInfo.CardsDrawnPerTurn, session.Screen.View.Hand.Count);
        }

        [Test]
        public void EndTurn_OverTheHandLimit_AsksTheSamePlayerToDiscard()
        {
            var session = HotSeatSession.Start(2, 7UL, openHands: true, turnTimerSeconds: 60);
            for (var i = 0; i < 2; i++)
            {
                session.PlaybackFinished();
                session.EndTurn();
            }
            session.PlaybackFinished();

            // Nine cards with plays left: only the Turn Timer ends the turn.
            session.TimePassed(60);

            var screen = session.Screen;
            Assert.AreEqual(P0, screen.Viewer);
            Assert.AreEqual(DecisionPanel.Discard, screen.Panel);
            StringAssert.Contains("discard 2", screen.Prompt);
            Assert.IsFalse(screen.CanEndTurn);
        }

        [Test]
        public void ViewerCompleteSystems_CountsOnlyTheViewersCompleteSystems()
        {
            var game = GameWhereP0Holds(Lyra, Lyra, Draco);
            Assert.AreEqual(0, HotSeatSession.Start(game, openHands: true).Screen.ViewerCompleteSystems);

            GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, Lyra).InstanceId, StarSystemId.Lyra));
            GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, Lyra).InstanceId, StarSystemId.Lyra));
            GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, Draco).InstanceId, StarSystemId.Draco));

            Assert.AreEqual(1, HotSeatSession.Start(game, openHands: true).Screen.ViewerCompleteSystems,
                "Two Lyra make a Complete System; one Draco of two does not.");
        }

        [Test]
        public void PlayerNames_AreAvailableWithoutAnIdlePrompt()
        {
            var session = HotSeatSession.Start(2, 7UL, new[] { "Ada", "Grace" }, openHands: true);

            Assert.AreEqual("Grace", session.Screen.NameOf(P1));
            Assert.AreEqual("Ada", session.Screen.NameOf(P0));
            Assert.IsEmpty(session.Screen.Prompt);
        }

        [Test]
        public void Start_WithTheWrongNumberOfNames_Throws()
        {
            Assert.Throws<System.ArgumentException>(() => HotSeatSession.Start(3, 7UL, new[] { "Ada", "Grace" }, openHands: true));
        }
    }
}
