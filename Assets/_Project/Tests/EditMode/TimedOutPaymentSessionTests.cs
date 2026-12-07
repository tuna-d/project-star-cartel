using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    /// <summary>
    /// A payment the Turn Timer made: it uses Auto-Pick, which leaves Complete Systems alone, and says so in the Action
    /// Summary, the Turn Recap and the Move Log. A payment the player chose does not.
    /// </summary>
    public class TimedOutPaymentSessionTests
    {
        private const string Note = "time ran out, Auto-Pick paid";
        private const int Minute = 60;
        private static readonly string[] Names = { "Ada", "Vex" };

        /// <summary>
        /// Vex (an AI Player, P1) plays a Bounty on Ada (P0, a Human Player), who is asked to pay. Ada's Vault holds 3◆
        /// and 1◆, she has a Lyra Complete System (2 Lyra, 1◆ each) and a Phoenix (2◆) outside one, so with 5◆ owed Auto-Pick
        /// gives the Vault and the Phoenix.
        /// </summary>
        private static HotSeatSession AdaIsAskedToPay()
        {
            var game = GameWhere(new[] { Money3, Money1, Lyra, Lyra, Phoenix }, new[] { Bounty });
            GameAssert.Accepted(game, new PlayToVault(P0, InHand(game, P0, Money3).InstanceId));
            GameAssert.Accepted(game, new PlayToVault(P0, InHand(game, P0, Money1).InstanceId));
            GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, Lyra).InstanceId, StarSystemId.Lyra));
            GameAssert.Accepted(game, new EndTurn(P0));
            GameAssert.Accepted(game, new EndTurn(P1));
            GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, Lyra).InstanceId, StarSystemId.Lyra));
            GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, Phoenix).InstanceId, StarSystemId.Phoenix));
            GameAssert.Accepted(game, new EndTurn(P0));
            var session = HotSeatSession.Start(game, Names, openHands: true, seats: new[] { SeatKind.HumanPlayer, SeatKind.AIPlayer },
                turnTimerSeconds: Minute);
            for (var i = 0; i < 20 && !session.Screen.ViewerPays; i++)
            {
                if (session.Screen.EventsToPlay.Count > 0) session.PlaybackFinished();
                else session.StepAI();
            }
            Assert.IsTrue(session.Screen.ViewerPays, "Vex was expected to charge Ada with the Bounty.");
            session.PlaybackFinished();
            Assert.AreEqual(DecisionPanel.Payment, session.Screen.Panel);
            return session;
        }

        /// <summary>Lets Vex play out their turn until it is Ada's and every event has played.</summary>
        private static void UntilAdasTurn(HotSeatSession session)
        {
            for (var i = 0; i < 60; i++)
            {
                if (session.Screen.EventsToPlay.Count > 0) session.PlaybackFinished();
                else if (session.Screen.WaitingOnAI != null) session.StepAI();
                else return;
            }
            Assert.Fail("Vex's turn was expected to end, so it is Ada's.");
        }

        private static void AssertTheBountyWasPaidWithTheVaultAndThePhoenix(HotSeatSession session)
        {
            var paid = session.Screen.EventsToPlay.OfType<PaymentMade>().Single();
            CollectionAssert.AreEquivalent(new[] { Money3, Money1, Phoenix }, paid.Cards.Select(c => c.Definition));
        }

        [Test]
        public void ATimedOutPayment_KeepsTheCompleteSystemWhenOtherPlanetsCover()
        {
            var session = AdaIsAskedToPay();

            session.TimePassed(Minute / 2);

            AssertTheBountyWasPaidWithTheVaultAndThePhoenix(session);
        }

        [Test]
        public void AutoPickBeforeTheTimeRunsOut_MakesTheSameChoice()
        {
            var session = AdaIsAskedToPay();

            session.AutoPickPayment();
            session.Confirm();

            AssertTheBountyWasPaidWithTheVaultAndThePhoenix(session);
        }

        [Test]
        public void ATimedOutPayment_SaysSoInItsActionSummaryAndMoveLogLine()
        {
            var session = AdaIsAskedToPay();

            session.TimePassed(Minute / 2);

            var summary = session.Screen.SummariesToPlay.Single();
            StringAssert.EndsWith(Note + ".", summary.Text);
            session.PlaybackFinished();
            StringAssert.EndsWith(Note + ".", session.Screen.MoveLog[summary.LogIndex]);
        }

        [Test]
        public void ATimedOutPayment_SaysSoInTheTurnRecapOfItsPayer()
        {
            var session = AdaIsAskedToPay();
            session.TimePassed(Minute / 2);
            UntilAdasTurn(session);

            Assert.AreEqual(P0, session.Screen.Viewer);
            var line = session.Screen.TurnRecap.Lines.Single(l => l.Contains("Bounty"));
            StringAssert.EndsWith(Note, line);
        }

        [Test]
        public void APaymentThePlayerChose_DoesNotSayTimeRanOut()
        {
            var session = AdaIsAskedToPay();

            session.AutoPickPayment();
            session.Confirm();

            var summary = session.Screen.SummariesToPlay.Single();
            StringAssert.DoesNotContain("Auto-Pick paid", summary.Text);
            session.PlaybackFinished();
            StringAssert.DoesNotContain("Auto-Pick paid", session.Screen.MoveLog[summary.LogIndex]);
            UntilAdasTurn(session);
            StringAssert.DoesNotContain("Auto-Pick paid", session.Screen.TurnRecap.Lines.Single(l => l.Contains("Bounty")));
        }
    }
}
