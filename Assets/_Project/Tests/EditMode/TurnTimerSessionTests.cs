using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    /// <summary>
    /// The Turn Timer through the <see cref="HotSeatSession"/>: a Human Player's turn, a discard and a payment on another
    /// player's turn each counted down by <see cref="HotSeatSession.TimePassed"/>, and what is done for the player when it
    /// runs out.
    /// </summary>
    public class TurnTimerSessionTests
    {
        private static readonly CardDefinition[] Nothing = new CardDefinition[0];
        private const SeatKind Human = SeatKind.HumanPlayer;
        private const SeatKind AI = SeatKind.AIPlayer;
        private const int Minute = 60;

        /// <summary>
        /// A game on P0's second turn: P0 holds <paramref name="p0Cards"/>, P1 holds <paramref name="p1Cards"/> after
        /// putting <paramref name="p1Vault"/> in their Vault and placing an Orion Planet.
        /// </summary>
        private static Game GameOnP0sSecondTurn(CardDefinition[] p0Cards, CardDefinition[] p1Cards, params CardDefinition[] p1Vault)
        {
            var game = GameWhere(p0Cards, new[] { Orion }.Concat(p1Vault).Concat(p1Cards).ToArray());
            GameAssert.Accepted(game, new EndTurn(P0));
            GameAssert.Accepted(game, new PlacePlanet(P1, InHand(game, P1, Orion).InstanceId, StarSystemId.Orion));
            foreach (var money in p1Vault) GameAssert.Accepted(game, new PlayToVault(P1, InHand(game, P1, money).InstanceId));
            GameAssert.Accepted(game, new EndTurn(P1));
            return game;
        }

        /// <summary>P0 plays the Bounty in their hand on P1 through the session.</summary>
        private static void PlayBounty(HotSeatSession session)
        {
            session.SelectCard(session.Screen.View.Hand.First(c => c.Definition == Bounty).InstanceId);
            session.ChoosePlay(0);
            session.Confirm();
        }

        /// <summary>A shuffled two-player open-hands session with a one-minute Turn Timer, on P0's first turn once the deal has played.</summary>
        private static HotSeatSession TimedSession()
        {
            var session = HotSeatSession.Start(2, 7UL, openHands: true, turnTimerSeconds: Minute);
            session.PlaybackFinished();
            return session;
        }

        // --- off ---

        [Test]
        public void WithTheTurnTimerOff_NothingCountsDown()
        {
            var session = HotSeatSession.Start(2, 7UL, openHands: true);
            session.PlaybackFinished();

            Assert.IsNull(session.Screen.TurnTimeLeft);
            session.TimePassed(1000f);
            Assert.IsEmpty(session.Screen.EventsToPlay);
            Assert.IsTrue(session.Screen.CanEndTurn);
        }

        // --- a turn ---

        [Test]
        public void ATimedTurn_CountsDownInWholeSeconds_AndEndsWhenItsTimeRunsOut()
        {
            var session = TimedSession();
            Assert.AreEqual(Minute, session.Screen.TurnTimeLeft);

            session.TimePassed(20.5f);
            Assert.AreEqual(40, session.Screen.TurnTimeLeft);
            session.TimePassed(39f);
            Assert.AreEqual(1, session.Screen.TurnTimeLeft);
            Assert.IsEmpty(session.Screen.EventsToPlay);

            session.TimePassed(0.5f);

            var ended = session.Screen.EventsToPlay.OfType<TurnEnded>().Single();
            Assert.AreEqual(P0, ended.Player);
            Assert.IsNull(session.Screen.Rejection);
        }

        [Test]
        public void TheNextHumanPlayersTurn_GetsTheWholeTimeAgain()
        {
            var session = TimedSession();
            session.TimePassed(30f);
            session.EndTurn();
            session.PlaybackFinished();

            Assert.AreEqual(P1, session.Screen.Viewer);
            Assert.AreEqual(Minute, session.Screen.TurnTimeLeft);
        }

        [Test]
        public void TheTurnTimer_StandsStillWhileEventsPlay()
        {
            var game = GameWhere(new[] { Money5 }, Nothing);
            var session = HotSeatSession.Start(game, openHands: true, turnTimerSeconds: Minute);
            session.TimePassed(10f);
            session.SelectCard(InHand(game, P0, Money5).InstanceId);
            session.ChoosePlay(0);
            Assert.IsNotEmpty(session.Screen.EventsToPlay);

            session.TimePassed(1000f);
            Assert.AreEqual(50, session.Screen.TurnTimeLeft);
            session.PlaybackFinished();

            Assert.AreEqual(50, session.Screen.TurnTimeLeft);
            Assert.IsTrue(session.Screen.CanEndTurn);
        }

        // --- the discard ---

        [Test]
        public void ADiscardAfterTheTimeRanOut_GetsTheSameTimeAgain_ThenTheRightmostCardsInHandOrderGo()
        {
            var session = TimedSession();
            for (var i = 0; i < 2; i++)
            {
                session.EndTurn();
                session.PlaybackFinished();
            }
            // P0's second turn: nine cards in hand.
            session.TimePassed(Minute);
            session.PlaybackFinished();
            Assert.AreEqual(DecisionPanel.Discard, session.Screen.Panel);
            Assert.AreEqual(Minute, session.Screen.TurnTimeLeft);

            // The first card moved to the far right goes with the one that was rightmost.
            var first = session.Screen.Hand[0].InstanceId;
            session.MoveHandCard(first, 99);
            var rightmost = session.Screen.Hand.Skip(session.Screen.Hand.Count - 2).Select(c => c.InstanceId).ToArray();
            CollectionAssert.Contains(rightmost, first);
            session.TimePassed(Minute - 1f);
            Assert.AreEqual(DecisionPanel.Discard, session.Screen.Panel);

            session.TimePassed(1f);

            var discarded = session.Screen.EventsToPlay.OfType<CardsDiscarded>().Single();
            CollectionAssert.AreEquivalent(rightmost, discarded.Cards.Select(c => c.InstanceId));
            Assert.IsNotEmpty(session.Screen.EventsToPlay.OfType<TurnEnded>());
        }

        // --- a payment on another player's turn ---

        [Test]
        public void APaymentOnAnotherPlayersTurn_GetsHalfTheTime_ThenTheCheapestCoveringPaymentIsMade()
        {
            var game = GameOnP0sSecondTurn(new[] { Bounty }, Nothing, Money3, Money2);
            var session = HotSeatSession.Start(game, openHands: true, turnTimerSeconds: Minute);
            session.TimePassed(10f);
            PlayBounty(session);
            session.PlaybackFinished();
            Assert.AreEqual(P1, session.Screen.Viewer);
            Assert.AreEqual(DecisionPanel.Payment, session.Screen.Panel);
            Assert.AreEqual(Minute / 2, session.Screen.TurnTimeLeft);

            session.TimePassed(29.5f);
            Assert.AreEqual(DecisionPanel.Payment, session.Screen.Panel);
            session.TimePassed(0.5f);

            // The 3 and the 2 cover the 5 owed; the Orion Planet stays.
            var paid = session.Screen.EventsToPlay.OfType<PaymentMade>().Single();
            CollectionAssert.AreEquivalent(new[] { Money3, Money2 }, paid.Cards.Select(c => c.Definition));
            session.PlaybackFinished();
            // P0's own turn stood still meanwhile.
            Assert.AreEqual(P0, session.Screen.Viewer);
            Assert.AreEqual(50, session.Screen.TurnTimeLeft);
        }

        [Test]
        public void APaymentBesideRaiseShields_LetsTheDemandThroughAndPays_WhenItsTimeRunsOut()
        {
            var game = GameOnP0sSecondTurn(new[] { Bounty }, new[] { RaiseShields }, Money5);
            var session = HotSeatSession.Start(game, openHands: true, turnTimerSeconds: Minute);
            PlayBounty(session);
            session.PlaybackFinished();
            Assert.IsTrue(session.Screen.CanRaiseShields);
            Assert.AreEqual(Minute / 2, session.Screen.TurnTimeLeft);

            session.TimePassed(Minute / 2);

            var events = session.Screen.EventsToPlay;
            Assert.IsNull(session.Screen.Rejection);
            Assert.IsNotEmpty(events.OfType<ActionAccepted>());
            CollectionAssert.AreEqual(new[] { Money5 }, events.OfType<PaymentMade>().Single().Cards.Select(c => c.Definition));
        }

        [Test]
        public void TheShieldsWindow_HasNoTurnTimer()
        {
            var game = GameOnP0sSecondTurn(new[] { SpySatellite }, new[] { RaiseShields });
            var orion = game.ViewFor(P0).Tables[P1].Single().Cards.Single().InstanceId;
            GameAssert.Accepted(game, new PlaySpySatellite(P0, InHand(game, P0, SpySatellite).InstanceId, orion));
            var session = HotSeatSession.Start(game, openHands: true, turnTimerSeconds: Minute);

            Assert.AreEqual(DecisionPanel.Shields, session.Screen.Panel);
            Assert.IsNull(session.Screen.TurnTimeLeft);
        }

        // --- received Wildcard Planets ---

        [Test]
        public void ReceivedWildcardPlanets_ArePlacedInTheirFirstStarSystem_WhenTheTimeRunsOut()
        {
            var game = GameWhereBothReceiveWildcardPlanetsFromAPlanetSwap(GameWhere, out var given, out var taken);
            var session = HotSeatSession.Start(game, openHands: true, turnTimerSeconds: Minute);
            Assert.AreEqual(P0, session.Screen.Viewer);
            Assert.AreEqual(DecisionPanel.Placement, session.Screen.Panel);

            // P0's turn runs out while they place: the Planet goes into the first Star System offered, then the turn ends.
            var first = session.Screen.SelectableSystems.First();
            session.TimePassed(Minute);
            Assert.IsNull(session.Screen.Rejection);
            Assert.AreEqual(first, PlacedIn(game, P0, taken));
            session.PlaybackFinished();

            // P1 places on P0's turn, in half the time.
            Assert.AreEqual(P1, session.Screen.Viewer);
            Assert.AreEqual(DecisionPanel.Placement, session.Screen.Panel);
            Assert.AreEqual(Minute / 2, session.Screen.TurnTimeLeft);
            first = session.Screen.SelectableSystems.First();
            session.TimePassed(Minute / 2);
            Assert.AreEqual(first, PlacedIn(game, P1, given));
            session.PlaybackFinished();

            Assert.AreEqual(P0, session.Screen.Viewer);
            Assert.AreEqual(0, session.Screen.TurnTimeLeft);
            session.TimePassed(0.1f);
            Assert.AreEqual(P0, session.Screen.EventsToPlay.OfType<TurnEnded>().Single().Player);
        }

        private static StarSystemId PlacedIn(Game game, PlayerId owner, Card planet) =>
            game.ViewFor(owner).Tables[owner].Single(g => g.Cards.Any(c => c.InstanceId == planet.InstanceId)).System;

        // --- AI Players, the Handoff Screen ---

        [Test]
        public void AIPlayers_HaveNoTurnTimer()
        {
            var session = HotSeatSession.Start(GameWhere(Nothing, Nothing), seats: new[] { Human, AI }, turnTimerSeconds: Minute);
            session.EndTurn();
            session.PlaybackFinished();

            Assert.AreEqual(P1, session.Screen.WaitingOnAI);
            Assert.IsNull(session.Screen.TurnTimeLeft);
            session.TimePassed(1000f);
            Assert.IsTrue(session.Screen.AIStepDue);
            Assert.IsEmpty(session.Screen.EventsToPlay);
        }

        [Test]
        public void TheTurnTimer_StandsStillUntilTheHandoffScreenIsConfirmed()
        {
            var session = HotSeatSession.Start(GameWhere(Nothing, Nothing), turnTimerSeconds: Minute);
            Assert.IsTrue(session.Screen.ShowsHandoffScreen);
            Assert.IsNull(session.Screen.TurnTimeLeft);

            session.TimePassed(1000f);
            Assert.IsTrue(session.Screen.ShowsHandoffScreen);

            session.ConfirmHandoff();
            session.PlaybackFinished();
            Assert.AreEqual(Minute, session.Screen.TurnTimeLeft);
        }
    }
}
