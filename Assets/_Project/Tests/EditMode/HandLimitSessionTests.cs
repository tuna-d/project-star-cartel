using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    /// <summary>
    /// The Hand limit (ADR 0007) through the <see cref="HotSeatSession"/>: END TURN stays pressable over the limit with
    /// plays left but only warns, the <see cref="ScreenModel"/> reports why, and the Turn Timer and Auto end turn follow
    /// the rule.
    /// </summary>
    public class HandLimitSessionTests
    {
        private const int Minute = 60;

        /// <summary>A game on P0's second turn: nine cards in their hand, no play used.</summary>
        private static Game GameWhereP0HoldsNine()
        {
            var game = GameWhereP0Holds();
            GameAssert.Accepted(game, new EndTurn(P0));
            GameAssert.Accepted(game, new EndTurn(P1));
            return game;
        }

        /// <summary>A game on P0's second turn: nine cards in their hand, of which a Wildcard Planet already on the Table needs no card to move.</summary>
        private static Game GameWhereP0HoldsNineAndHasAWildcardPlanetOnTheTable()
        {
            var game = GameWhereP0Holds(PhoenixOrion);
            GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, PhoenixOrion).InstanceId, StarSystemId.Phoenix));
            GameAssert.Accepted(game, new EndTurn(P0));
            GameAssert.Accepted(game, new EndTurn(P1));
            Assert.AreEqual(8, game.ViewFor(P0).Hand.Count);
            return game;
        }

        private static void PutInVault(HotSeatSession session, int cardId)
        {
            session.SelectCard(cardId);
            session.ChoosePlay(session.Screen.PlayOptions.ToList().FindIndex(o => o.Kind == PlayKind.Vault));
            session.PlaybackFinished();
        }

        [Test]
        public void OverTheLimitWithPlaysLeft_TheScreenReportsThePlaysLeftAndTheBlockedEndTurn()
        {
            var session = HotSeatSession.Start(GameWhereP0HoldsNine(), openHands: true);

            var screen = session.Screen;
            Assert.AreEqual(3, screen.PlaysLeft);
            Assert.IsTrue(screen.EndTurnBlocked);
            Assert.AreEqual(2, screen.CardsToPlayFirst);
            Assert.AreEqual(9, screen.Hand.Count);
            Assert.AreEqual(7, screen.HandLimit);
            Assert.IsFalse(screen.CanEndTurn, "End Turn is not a legal move.");
        }

        [Test]
        public void OverTheLimitWithPlaysLeft_EndTurnCarriesItsLockReasonBeforeAnyPress()
        {
            var session = HotSeatSession.Start(GameWhereP0HoldsNine(), openHands: true);

            Assert.AreEqual("Over the Hand limit: play 2 more cards", session.Screen.EndTurnLockReason);
        }

        [Test]
        public void TheLockReasonSaysCardInTheSingular_WhenOneMoreCardMustBePlayed()
        {
            var session = HotSeatSession.Start(GameWhereP0HoldsNineAndHasAWildcardPlanetOnTheTable(), openHands: true);

            Assert.AreEqual("Over the Hand limit: play 1 more card", session.Screen.EndTurnLockReason);
        }

        [Test]
        public void WithinTheLimit_EndTurnHasNoLockReason()
        {
            var session = HotSeatSession.Start(GameWhereP0Holds(Money1), openHands: true);

            Assert.IsNull(session.Screen.EndTurnLockReason);
        }

        [Test]
        public void PressingEndTurnWhenBlocked_KeepsTheTurnRunning_AndRaisesTheNoticeWithTheNumbers()
        {
            var game = GameWhereP0HoldsNine();
            var session = HotSeatSession.Start(game, openHands: true);

            session.EndTurn();

            Assert.AreEqual(P0, game.ActivePlayer);
            Assert.IsEmpty(session.Screen.EventsToPlay);
            Assert.AreEqual("Play 2 more cards first: 9 of 7 in hand", session.Screen.Notice);
            Assert.IsNull(session.Screen.Rejection);
        }

        [Test]
        public void EveryRefusedPress_CountsAsOneRefusal_AndALegalPressDoesNot()
        {
            var session = HotSeatSession.Start(GameWhereP0HoldsNine(), openHands: true);
            Assert.AreEqual(0, session.Screen.EndTurnRefusals);

            session.EndTurn();
            Assert.AreEqual(1, session.Screen.EndTurnRefusals);
            session.TimePassed(1f);
            Assert.AreEqual(1, session.Screen.EndTurnRefusals, "A refresh is no refusal.");
            session.EndTurn();
            Assert.AreEqual(2, session.Screen.EndTurnRefusals, "The same warning refused again counts again.");

            var legal = HotSeatSession.Start(GameWhereP0Holds(), openHands: true);
            legal.EndTurn();
            Assert.AreEqual(0, legal.Screen.EndTurnRefusals);
        }

        [Test]
        public void TheNoticeCountsDown_AsCardsArePlayed_AndGoesWhenTheCardIsPlayed()
        {
            var session = HotSeatSession.Start(GameWhereP0HoldsNine(), openHands: true);
            session.EndTurn();
            Assert.IsNotNull(session.Screen.Notice);

            PutInVault(session, session.Screen.Hand[0].InstanceId);
            Assert.IsNull(session.Screen.Notice);
            Assert.AreEqual(1, session.Screen.CardsToPlayFirst);

            session.EndTurn();
            Assert.AreEqual("Play 1 more card first: 8 of 7 in hand", session.Screen.Notice);
        }

        [Test]
        public void WithFewerPlaysLeftThanCardsOverTheLimit_OnlyThePlaysLeftAreAsked()
        {
            var game = GameWhereP0HoldsNineAndHasAWildcardPlanetOnTheTable();
            var dual = game.ViewFor(P0).Tables[P0].Single().Cards.Single();
            GameAssert.Accepted(game, new MovePlanet(P0, dual.InstanceId, StarSystemId.Orion));
            GameAssert.Accepted(game, new MovePlanet(P0, dual.InstanceId, StarSystemId.Phoenix));
            var session = HotSeatSession.Start(game, openHands: true);

            Assert.AreEqual(1, session.Screen.PlaysLeft);
            Assert.AreEqual(1, session.Screen.CardsToPlayFirst);
        }

        [Test]
        public void WhenEndTurnIsLegal_PressingItEndsTheTurn_WithNoNotice()
        {
            var game = GameWhereP0Holds();
            var session = HotSeatSession.Start(game, openHands: true);
            Assert.IsFalse(session.Screen.EndTurnBlocked);
            Assert.AreEqual(0, session.Screen.CardsToPlayFirst);

            session.EndTurn();

            Assert.AreEqual(P1, game.ActivePlayer);
            Assert.IsNull(session.Screen.Notice);
        }

        [Test]
        public void OnAnotherPlayersTurn_NothingIsBlocked()
        {
            var game = GameWhereP0Holds();
            GameAssert.Accepted(game, new EndTurn(P0));
            var session = HotSeatSession.Start(game, openHands: true, seats: new[] { SeatKind.HumanPlayer, SeatKind.AIPlayer });
            Assert.AreEqual(P0, session.Screen.Viewer);

            Assert.IsNull(session.Screen.PlaysLeft);
            Assert.IsFalse(session.Screen.EndTurnBlocked);
        }

        [Test]
        public void TheTurnTimerRunningOut_OverTheLimitWithPlaysLeft_EndsTheTurn_AndDiscardsTheRightmostExcess()
        {
            var game = GameWhereP0HoldsNine();
            var session = HotSeatSession.Start(game, openHands: true, turnTimerSeconds: Minute);
            var hand = session.Screen.Hand.Select(c => c.InstanceId).ToArray();
            Assert.IsTrue(session.Screen.EndTurnBlocked);

            session.TimePassed(Minute);
            session.PlaybackFinished();
            Assert.AreEqual(DecisionPanel.Discard, session.Screen.Panel);
            session.TimePassed(Minute);

            var discarded = session.Screen.EventsToPlay.OfType<CardsDiscarded>().Single();
            CollectionAssert.AreEquivalent(hand.Skip(7), discarded.Cards.Select(c => c.InstanceId));
            Assert.IsNotEmpty(session.Screen.EventsToPlay.OfType<TurnEnded>());
            Assert.AreEqual(P1, game.ActivePlayer);
        }

        [Test]
        public void AutoEndTurn_NeverEndsABlockedTurn()
        {
            var game = GameWhereP0HoldsNine();
            var session = HotSeatSession.Start(game, openHands: true);

            session.AutoEndTurn = true;
            session.EndTurn();

            Assert.AreEqual(P0, game.ActivePlayer);
            Assert.IsEmpty(session.Screen.EventsToPlay);
        }
    }
}
