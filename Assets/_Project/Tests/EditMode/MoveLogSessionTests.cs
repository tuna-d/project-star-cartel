using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    /// <summary>The Move Log: what happened in the game as the viewer may see it, through the <see cref="HotSeatSession"/>.</summary>
    public class MoveLogSessionTests
    {
        private static void Play(HotSeatSession session, CardDefinition card, string option)
        {
            session.SelectCard(session.Screen.View.Hand.First(c => c.Definition == card).InstanceId);
            session.ChoosePlay(session.Screen.PlayOptions.Select(o => o.Label).ToList().IndexOf(option));
        }

        /// <summary>A two-player session on P0's first turn, the deal played, P0's hand open.</summary>
        private static HotSeatSession SessionAfterTheDeal()
        {
            var session = HotSeatSession.Start(2, 7UL, openHands: true);
            session.PlaybackFinished();
            return session;
        }

        [Test]
        public void TheMoveLog_StartsWithTheDeal_OnceItHasPlayed()
        {
            var session = SessionAfterTheDeal();

            CollectionAssert.AreEqual(
                new[] { "Player 1 was dealt 5 cards.", "Player 2 was dealt 5 cards.", "Player 1's turn.", "Player 1 drew 2 cards." },
                session.Screen.MoveLog);
        }

        [Test]
        public void EventsStillPlaying_AreNotInTheMoveLogYet()
        {
            var session = HotSeatSession.Start(2, 7UL, openHands: true);

            Assert.IsNotEmpty(session.Screen.EventsToPlay);
            CollectionAssert.IsEmpty(session.Screen.MoveLog);
        }

        [Test]
        public void APlay_JoinsTheMoveLog_OnceItsEventsHavePlayed()
        {
            var session = HotSeatSession.Start(GameWhereP0Holds(WarpJump), openHands: true);
            Play(session, WarpJump, "Draw 2 cards");

            CollectionAssert.IsEmpty(session.Screen.MoveLog);

            session.PlaybackFinished();

            CollectionAssert.AreEqual(new[] { "Player 1 played Warp Jump.", "Player 1 drew 2 cards." }, session.Screen.MoveLog);
        }

        [Test]
        public void TheMoveLog_KeepsEveryEntryBackToTheStart()
        {
            var session = SessionAfterTheDeal();
            session.EndTurn();
            session.PlaybackFinished();

            var log = session.Screen.MoveLog;
            Assert.AreEqual("Player 1 was dealt 5 cards.", log[0]);
            CollectionAssert.IsSubsetOf(new[] { "Player 1 ended their turn.", "Player 2's turn.", "Player 2 drew 2 cards." }, log);
            Assert.AreEqual("Player 2 drew 2 cards.", log[log.Count - 1]);
        }

        [Test]
        public void InHotSeat_TheGameHiddenByTheHandoffScreen_ShowsNoMoveLog()
        {
            var session = HotSeatSession.Start(2, 7UL);

            Assert.IsTrue(session.Screen.ShowsHandoffScreen);
            CollectionAssert.IsEmpty(session.Screen.MoveLog);
        }

        [Test]
        public void InHotSeat_EachPlayerSeesTheMovesTheyMissed_WithAnotherPlayersDrawsAsACount()
        {
            var session = HotSeatSession.Start(2, 7UL);
            session.ConfirmHandoff();
            session.PlaybackFinished();
            session.EndTurn();

            session.ConfirmHandoff();
            Assert.AreEqual(P1, session.Screen.Viewer);
            session.PlaybackFinished();

            var log = session.Screen.MoveLog;
            Assert.AreEqual("Player 1 was dealt 5 cards.", log[0]);
            CollectionAssert.IsSubsetOf(new[] { "Player 1 drew 2 cards.", "Player 1 ended their turn.", "Player 2 drew 2 cards." }, log);
        }

        [Test]
        public void TheMoveLog_IsBuiltFromTheEventsTheViewerMaySee()
        {
            var game = Game.Create(2, 7UL);
            var session = HotSeatSession.Start(2, 7UL, openHands: true);
            session.PlaybackFinished();

            var seen = game.InitialEvents.Select(e => Notifications.Describe(e.SeenBy(P0), new[] { "Player 1", "Player 2" }))
                .Where(line => line != null);
            CollectionAssert.AreEqual(seen, session.Screen.MoveLog);
        }

    }
}
