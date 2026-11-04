using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    /// <summary>Looking at the face-up Played Pile, through the <see cref="HotSeatSession"/>.</summary>
    public class PlayedPileSessionTests
    {
        /// <summary>A two-player session on P0's first turn, after P0 played a Warp Jump into the Played Pile; a Lyra Planet is in hand.</summary>
        private static HotSeatSession SessionWithAWarpJumpPlayed(out Card warpJump)
        {
            var game = GameWhereP0Holds(WarpJump, Lyra);
            warpJump = InHand(game, P0, WarpJump);
            GameAssert.Accepted(game, new PlayAction(P0, warpJump.InstanceId));
            var session = HotSeatSession.Start(game, openHands: true);
            return session;
        }

        [Test]
        public void ThePlayedPile_IsClosedAtFirst()
        {
            var session = SessionWithAWarpJumpPlayed(out _);

            Assert.IsNull(session.Screen.PlayedPile);
            Assert.IsFalse(session.Screen.CanCancel);
        }

        [Test]
        public void InspectPlayedPile_ShowsItsCards_UntilClosed()
        {
            var session = SessionWithAWarpJumpPlayed(out var warpJump);

            session.InspectPlayedPile();

            CollectionAssert.AreEqual(new[] { warpJump }, session.Screen.PlayedPile);
            Assert.IsTrue(session.Screen.CanCancel);

            session.CloseInspection();

            Assert.IsNull(session.Screen.PlayedPile);
        }

        [Test]
        public void Cancel_ClosesThePlayedPile()
        {
            var session = SessionWithAWarpJumpPlayed(out _);
            session.InspectPlayedPile();

            session.Cancel();

            Assert.IsNull(session.Screen.PlayedPile);
        }

        [Test]
        public void AnEmptyPlayedPile_OpensEmpty()
        {
            var session = HotSeatSession.Start(GameWhereP0Holds(Lyra), openHands: true);

            session.InspectPlayedPile();

            CollectionAssert.IsEmpty(session.Screen.PlayedPile);
        }

        [Test]
        public void APlay_ClosesThePlayedPile()
        {
            var session = SessionWithAWarpJumpPlayed(out _);
            session.InspectPlayedPile();

            var lyra = session.Screen.View.Hand.First(c => c.Definition == Lyra);
            session.SelectCard(lyra.InstanceId);
            session.ChoosePlay(session.Screen.PlayOptions.Select(o => o.Label).ToList().IndexOf("Place in Lyra"));

            Assert.IsNull(session.Screen.PlayedPile);
        }

        [Test]
        public void ThePlayedPile_CannotBeOpenedWhileTheHandoffScreenHidesTheGame()
        {
            var game = GameWhereP0Holds(WarpJump);
            GameAssert.Accepted(game, new PlayAction(P0, InHand(game, P0, WarpJump).InstanceId));
            var session = HotSeatSession.Start(game);
            Assert.IsTrue(session.Screen.ShowsHandoffScreen);

            session.InspectPlayedPile();

            Assert.IsNull(session.Screen.PlayedPile);
        }
    }
}
