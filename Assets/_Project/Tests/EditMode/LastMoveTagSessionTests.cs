using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    /// <summary>The Last Move Tag of each Comm Pod, through the <see cref="HotSeatSession"/>: set by a move once it has played, cleared when that player's turn starts.</summary>
    public class LastMoveTagSessionTests
    {
        private static readonly string[] Names = { "Ada", "Vex" };

        /// <summary>A Human Player (Ada, P0) with money in the Vault, against an AI Player (Vex) holding a Bounty, on Vex's turn.</summary>
        private static HotSeatSession AdaWithMoneyAgainstVexWithABounty()
        {
            var game = GameWhere(new[] { Money3, Money2 }, new[] { Bounty });
            GameAssert.Accepted(game, new PlayToVault(P0, InHand(game, P0, Money3).InstanceId));
            GameAssert.Accepted(game, new PlayToVault(P0, InHand(game, P0, Money2).InstanceId));
            GameAssert.Accepted(game, new EndTurn(P0));
            return HotSeatSession.Start(game, Names, seats: new[] { SeatKind.HumanPlayer, SeatKind.AIPlayer });
        }

        private static string VexsTag(HotSeatSession session) => session.Screen.Opponents.Single(o => o.Player == P1).LastMoveTag;

        /// <summary>Lets Vex decide until Ada is asked to pay; the events of that last step are still to play.</summary>
        private static void UntilAdaIsAskedToPay(HotSeatSession session)
        {
            for (var i = 0; i < 20 && !session.Screen.ViewerPays; i++)
            {
                if (session.Screen.EventsToPlay.Count > 0) session.PlaybackFinished();
                else session.StepAI();
            }
            Assert.IsTrue(session.Screen.ViewerPays, "Vex was expected to charge Ada with the Bounty.");
        }

        [Test]
        public void AMoveSetsItsPlayersTag_OnceItHasPlayed()
        {
            var session = AdaWithMoneyAgainstVexWithABounty();
            for (var i = 0; i < 20 && !session.Screen.EventsToPlay.OfType<ActionPlayed>().Any(); i++)
            {
                if (session.Screen.EventsToPlay.Count > 0) session.PlaybackFinished();
                else session.StepAI();
            }
            Assert.IsTrue(session.Screen.EventsToPlay.OfType<ActionPlayed>().Any(), "Vex was expected to play the Bounty.");

            Assert.IsNull(VexsTag(session), "The Bounty has not played on the screen yet.");
            session.PlaybackFinished();

            Assert.AreEqual("BOUNTY → YOU", VexsTag(session));
        }

        [Test]
        public void ATagStaysThroughTheOthersTurns_AndClearsWhenItsPlayersTurnStarts()
        {
            var session = AdaWithMoneyAgainstVexWithABounty();
            UntilAdaIsAskedToPay(session);
            session.PlaybackFinished();
            foreach (var vaultCard in session.Screen.Vault.ToArray()) session.ClickCard(vaultCard.InstanceId);
            session.Confirm();
            for (var i = 0; i < 40 && (session.Screen.WaitingOnAI != null || session.Screen.EventsToPlay.Count > 0); i++)
            {
                if (session.Screen.EventsToPlay.Count > 0) session.PlaybackFinished();
                else session.StepAI();
            }
            Assert.IsNull(session.Screen.WaitingOnAI, "Vex's turn was expected to end, so it is Ada's.");
            Assert.IsNotEmpty(VexsTag(session), "On Ada's turn the Comm Pod still says what Vex did last.");

            session.EndTurn();
            session.PlaybackFinished();

            Assert.IsNull(VexsTag(session), "Vex's turn has started and Vex has not played yet.");
        }

        [Test]
        public void ThePodOfAPlayerWhoHasNotMoved_HasNoTag()
        {
            var session = AdaWithMoneyAgainstVexWithABounty();

            Assert.IsNull(VexsTag(session));
        }
    }
}
