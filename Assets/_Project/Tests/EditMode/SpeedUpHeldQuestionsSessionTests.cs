using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    /// <summary>
    /// Holding the speed-up key makes AI Players and playback fast, but never answers a question that waits for the
    /// viewer: a payment, the Shields Window and the Handoff Screen, through the <see cref="HotSeatSession"/>.
    /// </summary>
    public class SpeedUpHeldQuestionsSessionTests
    {
        /// <summary>A session in which P1, with 3 Cr in their Vault, must pay P0 a Bounty, the payment waiting for P1.</summary>
        private static HotSeatSession SessionWhereP1MustPayABounty()
        {
            var game = GameWhere(new[] { Bounty }, new[] { Money3 });
            GameAssert.Accepted(game, new EndTurn(P0));
            GameAssert.Accepted(game, new PlayToVault(P1, InHand(game, P1, Money3).InstanceId));
            GameAssert.Accepted(game, new EndTurn(P1));
            GameAssert.AcceptedUnshielded(game, new PlayAction(P0, InHand(game, P0, Bounty).InstanceId, P1));
            var session = HotSeatSession.Start(game, openHands: true);
            Assert.AreEqual(DecisionPanel.Payment, session.Screen.Panel);
            return session;
        }

        /// <summary>An open-hands session in which P0 has just played Spy Satellite on P1's Orion Planet, the Shields Window open for P1.</summary>
        private static HotSeatSession SessionInP1sShieldsWindow(int turnTimerSeconds = 0)
        {
            var game = GameWhere(new[] { SpySatellite }, new[] { Orion });
            GameAssert.Accepted(game, new EndTurn(P0));
            GameAssert.Accepted(game, new PlacePlanet(P1, InHand(game, P1, Orion).InstanceId, StarSystemId.Orion));
            GameAssert.Accepted(game, new EndTurn(P1));
            var orion = game.ViewFor(P0).Tables[P1].Single().Cards.Single().InstanceId;
            GameAssert.Accepted(game, new PlaySpySatellite(P0, InHand(game, P0, SpySatellite).InstanceId, orion));
            var session = HotSeatSession.Start(game, openHands: true, turnTimerSeconds: turnTimerSeconds);
            session.PlaybackFinished();
            Assert.AreEqual(DecisionPanel.Shields, session.Screen.Panel);
            return session;
        }

        [Test]
        public void HoldingTheKey_NeverAnswersAPayment()
        {
            var session = SessionWhereP1MustPayABounty();

            session.SetSpeedUpHeld(true);
            session.TimePassed(1f);

            var screen = session.Screen;
            Assert.AreEqual(DecisionPanel.Payment, screen.Panel);
            Assert.IsEmpty(screen.EventsToPlay);
            Assert.IsNotNull(screen.View.PendingDecision);
            Assert.IsFalse(screen.AIStepDue);
        }

        [Test]
        public void HoldingTheKey_NeverAnswersTheShieldsWindow_AndDoesNotShortenIt()
        {
            var session = SessionInP1sShieldsWindow(turnTimerSeconds: 60);
            var left = session.Screen.ShieldsWindowTimeLeft;
            Assert.IsNotNull(left);

            session.SetSpeedUpHeld(true);

            var screen = session.Screen;
            Assert.AreEqual(DecisionPanel.Shields, screen.Panel);
            Assert.IsEmpty(screen.EventsToPlay);
            Assert.AreEqual(left, screen.ShieldsWindowTimeLeft);
            Assert.IsNotNull(screen.View.PendingDecision);
        }

        [Test]
        public void HoldingTheKey_WithTheTurnTimerOff_NeverAnswersTheShieldsWindow_HoweverLongItIsHeld()
        {
            var session = SessionInP1sShieldsWindow();

            session.SetSpeedUpHeld(true);
            for (var second = 0; second < 600; second++) session.TimePassed(1f);

            var screen = session.Screen;
            Assert.AreEqual(DecisionPanel.Shields, screen.Panel);
            Assert.IsTrue(screen.CanAcceptAction);
            Assert.IsEmpty(screen.EventsToPlay);
            Assert.IsNotNull(screen.View.PendingDecision);
            Assert.IsFalse(screen.AIStepDue);
        }

        [Test]
        public void HoldingTheKey_NeverConfirmsTheHandoffScreen()
        {
            var session = HotSeatSession.Start(3, 7UL);
            session.ConfirmHandoff();
            session.PlaybackFinished();
            session.EndTurn();
            Assert.IsTrue(session.Screen.ShowsHandoffScreen);

            session.SetSpeedUpHeld(true);
            session.TimePassed(1f);

            Assert.IsTrue(session.Screen.ShowsHandoffScreen);
            Assert.AreEqual(P1, session.Screen.Viewer);
            Assert.IsNull(session.Screen.View);
            Assert.IsFalse(session.Screen.AIStepDue);
        }
    }
}
