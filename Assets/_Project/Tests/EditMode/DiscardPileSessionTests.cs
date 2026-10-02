using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    /// <summary>Looking at the face-up discard pile, through the <see cref="HotSeatSession"/>.</summary>
    public class DiscardPileSessionTests
    {
        /// <summary>A two-player session on P0's first turn, after P0 played a Warp Jump into the discard pile; a Lyra Planet is in hand.</summary>
        private static HotSeatSession SessionWithAWarpJumpDiscarded(out Card warpJump)
        {
            var game = GameWhereP0Holds(WarpJump, Lyra);
            warpJump = InHand(game, P0, WarpJump);
            GameAssert.Accepted(game, new PlayAction(P0, warpJump.InstanceId));
            var session = HotSeatSession.Start(game, openHands: true);
            return session;
        }

        [Test]
        public void TheDiscardPile_IsClosedAtFirst()
        {
            var session = SessionWithAWarpJumpDiscarded(out _);

            Assert.IsNull(session.Screen.DiscardPile);
            Assert.IsFalse(session.Screen.CanCancel);
        }

        [Test]
        public void InspectDiscardPile_ShowsItsCards_UntilClosed()
        {
            var session = SessionWithAWarpJumpDiscarded(out var warpJump);

            session.InspectDiscardPile();

            CollectionAssert.AreEqual(new[] { warpJump }, session.Screen.DiscardPile);
            Assert.IsTrue(session.Screen.CanCancel);

            session.CloseInspection();

            Assert.IsNull(session.Screen.DiscardPile);
        }

        [Test]
        public void Cancel_ClosesTheDiscardPile()
        {
            var session = SessionWithAWarpJumpDiscarded(out _);
            session.InspectDiscardPile();

            session.Cancel();

            Assert.IsNull(session.Screen.DiscardPile);
        }

        [Test]
        public void InspectingAPlayer_ClosesTheDiscardPile_AndInspectingTheDiscardPileClosesTheTable()
        {
            var session = SessionWithAWarpJumpDiscarded(out _);
            session.InspectDiscardPile();

            session.InspectPlayer(P1);

            Assert.IsNull(session.Screen.DiscardPile);
            Assert.AreEqual(P1, session.Screen.InspectedPlayer);

            session.InspectDiscardPile();

            Assert.IsNotNull(session.Screen.DiscardPile);
            Assert.IsNull(session.Screen.InspectedPlayer);
        }

        [Test]
        public void AnEmptyDiscardPile_OpensEmpty()
        {
            var session = HotSeatSession.Start(GameWhereP0Holds(Lyra), openHands: true);

            session.InspectDiscardPile();

            CollectionAssert.IsEmpty(session.Screen.DiscardPile);
        }

        [Test]
        public void APlay_ClosesTheDiscardPile()
        {
            var session = SessionWithAWarpJumpDiscarded(out _);
            session.InspectDiscardPile();

            var lyra = session.Screen.View.Hand.First(c => c.Definition == Lyra);
            session.SelectCard(lyra.InstanceId);
            session.ChoosePlay(session.Screen.PlayOptions.Select(o => o.Label).ToList().IndexOf("Place in Lyra"));

            Assert.IsNull(session.Screen.DiscardPile);
        }

        [Test]
        public void TheDiscardPile_CannotBeOpenedWhileTheHandoffScreenHidesTheGame()
        {
            var game = GameWhereP0Holds(WarpJump);
            GameAssert.Accepted(game, new PlayAction(P0, InHand(game, P0, WarpJump).InstanceId));
            var session = HotSeatSession.Start(game);
            Assert.IsTrue(session.Screen.ShowsHandoffScreen);

            session.InspectDiscardPile();

            Assert.IsNull(session.Screen.DiscardPile);
        }
    }
}
