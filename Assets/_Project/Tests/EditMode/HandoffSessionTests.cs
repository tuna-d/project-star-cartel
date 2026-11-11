using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    /// <summary>When the Handoff Screen hides the game, and what the screen shows before and after it, through the <see cref="HotSeatSession"/>.</summary>
    public class HandoffSessionTests
    {
        /// <summary>A three-player session whose deal P0 has confirmed and played, on P0's first turn.</summary>
        private static HotSeatSession SessionOnP0sFirstTurn()
        {
            var session = HotSeatSession.Start(3, 7UL);
            session.ConfirmHandoff();
            session.PlaybackFinished();
            return session;
        }

        private static void AssertHidden(ScreenModel screen, PlayerId next)
        {
            Assert.IsTrue(screen.ShowsHandoffScreen);
            Assert.AreEqual(next, screen.Viewer);
            Assert.IsNull(screen.View);
            Assert.IsEmpty(screen.EventsToPlay);
            Assert.IsEmpty(screen.SelectableCards);
            Assert.IsFalse(screen.CanEndTurn);
            Assert.IsFalse(screen.CanConfirm);
            Assert.AreEqual(DecisionPanel.None, screen.Panel);
        }

        [Test]
        public void Start_HidesTheGame_UntilTheFirstPlayerConfirms()
        {
            var session = HotSeatSession.Start(3, 7UL);

            AssertHidden(session.Screen, P0);
            Assert.AreEqual("Pass the screen to Player 1.", session.Screen.Prompt);
        }

        [Test]
        public void ConfirmHandoff_ShowsOnlyTheFirstPlayersView_AndPlaysTheDealAsTheyMaySeeIt()
        {
            var session = HotSeatSession.Start(3, 7UL);

            session.ConfirmHandoff();

            var screen = session.Screen;
            Assert.IsFalse(screen.ShowsHandoffScreen);
            Assert.AreEqual(P0, screen.View.Viewer);
            Assert.IsTrue(screen.InputLocked);
            var deals = screen.EventsToPlay.OfType<CardsDealt>().ToList();
            Assert.AreEqual(3, deals.Count);
            Assert.IsNotNull(deals.Single(e => e.Player == P0).Cards);
            Assert.IsTrue(deals.Where(e => e.Player != P0).All(e => e.Cards == null));
        }

        [Test]
        public void EndTurn_HidesTheGame_ForTheNextPlayer()
        {
            var session = SessionOnP0sFirstTurn();

            session.EndTurn();

            AssertHidden(session.Screen, P1);
            Assert.AreEqual("Pass the screen to Player 2.", session.Screen.Prompt);
        }

        [Test]
        public void WhileHidden_IntentsAreIgnored()
        {
            var session = SessionOnP0sFirstTurn();
            session.EndTurn();

            session.EndTurn();
            session.PlaybackFinished();
            session.SetSpeedUpHeld(true);
            session.Confirm();
            session.Cancel();

            AssertHidden(session.Screen, P1);
            session.ConfirmHandoff();
            Assert.AreEqual(P1, session.Screen.View.ActivePlayer);
        }

        [Test]
        public void ConfirmHandoff_ShowsTheNextPlayersView_AndPlaysWhatHappenedWhileHiddenAsTheyMaySeeIt()
        {
            var session = SessionOnP0sFirstTurn();
            session.EndTurn();

            session.ConfirmHandoff();

            var screen = session.Screen;
            Assert.IsFalse(screen.ShowsHandoffScreen);
            Assert.AreEqual(P1, screen.Viewer);
            Assert.AreEqual(P1, screen.View.Viewer);
            Assert.IsTrue(screen.InputLocked);
            Assert.AreEqual(PlaybackSpeed.Normal, screen.Playback);
            Assert.AreEqual(P0, screen.EventsToPlay.OfType<TurnEnded>().Single().Player);
            var drawn = screen.EventsToPlay.OfType<CardsDrawn>().Single();
            Assert.AreEqual(P1, drawn.Player);
            CollectionAssert.IsSubsetOf(drawn.Cards, screen.View.Hand);
            StringAssert.StartsWith("Player 2", screen.Prompt);
        }

        [Test]
        public void AfterConfirming_TheNewViewerCanPlayOnceTheEventsHavePlayed()
        {
            var session = SessionOnP0sFirstTurn();
            session.EndTurn();
            session.ConfirmHandoff();

            session.PlaybackFinished();

            Assert.IsFalse(session.Screen.InputLocked);
            Assert.IsTrue(session.Screen.CanEndTurn);
            CollectionAssert.AreEquivalent(session.Screen.View.Hand.Select(c => c.InstanceId), session.Screen.SelectableCards);
        }

        [Test]
        public void ConfirmHandoff_WhenNothingIsHidden_IsIgnored()
        {
            var session = SessionOnP0sFirstTurn();

            session.ConfirmHandoff();

            Assert.IsFalse(session.Screen.ShowsHandoffScreen);
            Assert.IsFalse(session.Screen.InputLocked);
            Assert.AreEqual(P0, session.Screen.View.Viewer);
        }

        [Test]
        public void ADecisionForTheSamePlayer_KeepsTheScreen()
        {
            var session = HotSeatSession.Start(2, 7UL, turnTimerSeconds: 60);
            for (var turn = 0; turn < 2; turn++)
            {
                session.ConfirmHandoff();
                session.PlaybackFinished();
                session.EndTurn();
            }
            session.ConfirmHandoff();
            session.PlaybackFinished();

            // Nine cards with plays left: only the Turn Timer ends the turn.
            session.TimePassed(60);

            var screen = session.Screen;
            Assert.IsFalse(screen.ShowsHandoffScreen);
            Assert.AreEqual(P0, screen.View.Viewer);
            Assert.AreEqual(DecisionPanel.Discard, screen.Panel);
        }

        [Test]
        public void ADecisionInTheMiddleOfAnotherPlayersTurn_HidesTheGameForThePlayerItWaitsOn()
        {
            var game = GameWhereOpponentsHaveBanked(new[] { Bounty }, new[] { RaiseShields });
            GameAssert.Accepted(game, new PlayAction(P0, InHand(game, P0, Bounty).InstanceId, P1));
            var session = HotSeatSession.Start(game);

            AssertHidden(session.Screen, P1);

            session.ConfirmHandoff();

            Assert.AreEqual(P1, session.Screen.View.Viewer);
            Assert.AreEqual(P0, session.Screen.View.ActivePlayer);
        }

        [Test]
        public void OnceTheGameIsWon_NothingIsHidden()
        {
            var session = HotSeatSession.Start(GameWhereP0HasWon());

            Assert.IsFalse(session.Screen.ShowsHandoffScreen);
            CollectionAssert.AreEqual(new[] { P0 }, session.Screen.View.Outcome.Winners);
        }

        [Test]
        public void WithOpenHands_TheGameIsNeverHidden_AndTheScreenFollowsTheDecision()
        {
            var session = HotSeatSession.Start(3, 7UL, openHands: true);

            Assert.IsFalse(session.Screen.ShowsHandoffScreen);
            Assert.AreEqual(P0, session.Screen.View.Viewer);
            Assert.IsNotNull(session.Screen.EventsToPlay.OfType<CardsDealt>().Single(e => e.Player == P0).Cards);

            session.PlaybackFinished();
            session.EndTurn();

            var screen = session.Screen;
            Assert.IsFalse(screen.ShowsHandoffScreen);
            Assert.AreEqual(P1, screen.View.Viewer);
            Assert.IsNotNull(screen.EventsToPlay.OfType<CardsDrawn>().Single().Cards);
        }
    }
}
