using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    /// <summary>What just happened: the summaries of the actions against the viewer, through the <see cref="HotSeatSession"/>.</summary>
    public class ActionSummarySessionTests
    {
        private static readonly string[] Names = { "Ada", "Vex" };

        /// <summary>A Human Player (Ada, P0) who put 3 and 2 Crystals in the Vault, against an AI Player (Vex) holding a Bounty, on Vex's turn.</summary>
        private static HotSeatSession AdaWithMoneyAgainstVexWithABounty()
        {
            var game = GameWhere(new[] { Money3, Money2 }, new[] { Bounty });
            GameAssert.Accepted(game, new PlayToVault(P0, InHand(game, P0, Money3).InstanceId));
            GameAssert.Accepted(game, new PlayToVault(P0, InHand(game, P0, Money2).InstanceId));
            GameAssert.Accepted(game, new EndTurn(P0));
            return HotSeatSession.Start(game, Names, seats: new[] { SeatKind.HumanPlayer, SeatKind.AIPlayer });
        }

        /// <summary>Lets Vex decide, playing what each decision plays, until Ada is asked to pay.</summary>
        private static void UntilAdaIsAskedToPay(HotSeatSession session)
        {
            for (var i = 0; i < 20 && !session.Screen.ViewerPays; i++)
            {
                if (session.Screen.EventsToPlay.Count > 0) session.PlaybackFinished();
                else session.StepAI();
            }
            Assert.IsTrue(session.Screen.ViewerPays, "Vex was expected to charge Ada with the Bounty.");
            session.PlaybackFinished();
        }

        [Test]
        public void APaymentTheViewerMade_HasASummaryOnceItIsPlayed_PointingAtItsMoveLogEntry()
        {
            var session = AdaWithMoneyAgainstVexWithABounty();
            UntilAdaIsAskedToPay(session);
            CollectionAssert.IsEmpty(session.Screen.SummariesToPlay, "Nothing has happened to Ada yet; the demand alone is not a summary.");

            foreach (var vaultCard in session.Screen.Vault.ToArray()) session.ClickCard(vaultCard.InstanceId);
            session.Confirm();

            var summary = session.Screen.SummariesToPlay.Single();
            Assert.AreEqual(Crystals.ToTmp("Vex charged you 5 Cr (Bounty) · you paid 3 Cr and 2 Cr."), summary.Text);
            Assert.AreEqual(P1, summary.Actor);
            CollectionAssert.AreEquivalent(new[] { Money3, Money2 }, summary.Cards.Select(c => c.Definition));
            session.PlaybackFinished();
            StringAssert.Contains("paid Vex", session.Screen.MoveLog[summary.LogIndex]);
            CollectionAssert.IsEmpty(session.Screen.SummariesToPlay, "Played summaries are not offered again.");
        }
    }
}
