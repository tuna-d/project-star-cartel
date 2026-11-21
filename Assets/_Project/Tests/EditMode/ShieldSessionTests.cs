using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    /// <summary>Answering actions with Raise Shields, Shield Chains and actions against several players, through the <see cref="HotSeatSession"/>.</summary>
    public class ShieldSessionTests
    {
        private static readonly CardDefinition[] Nothing = new CardDefinition[0];

        /// <summary>
        /// An open-hands session where P0, on their second turn holding <paramref name="p0Cards"/>, played Bounty on P1,
        /// who holds <paramref name="p1Cards"/>; P1 is to answer it.
        /// </summary>
        private static HotSeatSession BountyOnP1(CardDefinition[] p0Cards, CardDefinition[] p1Cards)
        {
            var game = GameWhereOpponentsHaveBanked(new[] { Bounty }.Concat(p0Cards).ToArray(), p1Cards);
            GameAssert.Accepted(game, new PlayAction(P0, InHand(game, P0, Bounty).InstanceId, P1));
            return HotSeatSession.Start(game, openHands: true);
        }

        private static ShieldDecision Shield(HotSeatSession session) => (ShieldDecision)session.Screen.View.PendingDecision;

        /// <summary>Raises shields and plays the events that follow.</summary>
        private static void Raise(HotSeatSession session)
        {
            session.RaiseShields();
            session.PlaybackFinished();
        }

        private static void Accept(HotSeatSession session)
        {
            session.AcceptAction();
            session.PlaybackFinished();
        }

        // --- the shield prompt ---

        [Test]
        public void TheTarget_HoldingRaiseShields_CanRaiseThemOrContinue()
        {
            var session = BountyOnP1(Nothing, new[] { RaiseShields });

            // Their payment is asked beside Raise Shields (they have something to pay with).
            var screen = session.Screen;
            Assert.AreEqual(DecisionPanel.Payment, screen.Panel);
            StringAssert.StartsWith("Pay Player 1 5", screen.PanelText);
            Assert.IsTrue(screen.CanRaiseShields);
            Assert.IsFalse(screen.CanAcceptAction, "Paying lets the action through: there is no separate Continue.");
            Assert.IsEmpty(screen.ShieldPrompt.Chain);
            Assert.AreEqual("The Bounty takes effect unless you raise shields.", screen.ShieldPrompt.Status);
        }

        [Test]
        public void TheTarget_WithoutRaiseShields_IsAskedAllTheSame_WithRaisingNotAllowed()
        {
            var session = BountyOnP1(Nothing, Nothing);

            session.PlaybackFinished();
            var screen = session.Screen;
            Assert.AreEqual(DecisionPanel.Payment, screen.Panel);
            Assert.IsNotNull(screen.ShieldPrompt);
            Assert.IsFalse(screen.CanRaiseShields);
            Assert.IsFalse(screen.CanAcceptAction, "Paying lets the action through: there is no separate Continue.");
        }

        [Test]
        public void OutsideAShieldChain_ThereIsNothingToShow_AndRaiseShieldsIsIgnored()
        {
            var session = HotSeatSession.Start(GameWhereP0Holds(RaiseShields), openHands: true);

            var screen = session.Screen;
            Assert.IsFalse(screen.CanRaiseShields);
            Assert.IsNull(screen.ShieldPrompt);
            session.RaiseShields();
            Assert.IsNull(session.Screen.Rejection);
            Assert.IsEmpty(session.Screen.EventsToPlay);
        }

        [Test]
        public void ASpySatellitesPrompt_NamesThePlanetItTakes()
        {
            var game = GameWhere(new[] { SpySatellite }, new[] { Orion, RaiseShields });
            GameAssert.Accepted(game, new EndTurn(P0));
            GameAssert.Accepted(game, new PlacePlanet(P1, InHand(game, P1, Orion).InstanceId, StarSystemId.Orion));
            GameAssert.Accepted(game, new EndTurn(P1));
            var orion = game.ViewFor(P0).Tables[P1].Single().Cards.Single();
            GameAssert.Accepted(game, new PlaySpySatellite(P0, InHand(game, P0, SpySatellite).InstanceId, orion.InstanceId));

            var session = HotSeatSession.Start(game, openHands: true);

            Assert.AreEqual("Player 1 played Spy Satellite on you: they take your Orion Planet", session.Screen.PanelText);
        }

        // --- the Shield Chain ---

        [Test]
        public void RaisingShields_CancelsTheAction_AndAsksItsPlayerWhetherToRestoreIt()
        {
            var session = BountyOnP1(new[] { RaiseShields }, new[] { RaiseShields });

            session.RaiseShields();

            var screen = session.Screen;
            Assert.IsNull(screen.Rejection);
            var raised = screen.EventsToPlay.OfType<ShieldsRaised>().Single();
            Assert.AreEqual(P1, raised.Player);
            session.PlaybackFinished();

            screen = session.Screen;
            Assert.AreEqual(P0, screen.Viewer);
            Assert.AreEqual(DecisionPanel.Shields, screen.Panel);
            Assert.AreEqual("Player 2 raised shields against your Bounty", screen.PanelText);
            CollectionAssert.AreEqual(new[] { "Player 2 raised shields: the Bounty is cancelled" }, screen.ShieldPrompt.Chain);
            Assert.AreEqual("Player 2 raised shields against your Bounty. Raise yours to restore it, or let it go.", screen.ShieldPrompt.Status);
            Assert.IsTrue(screen.CanRaiseShields);
            Assert.IsTrue(screen.CanAcceptAction);
        }

        [Test]
        public void RaisingShieldsAgainstAUniversalTaxLevy_AsksItsPlayerToRestoreItOrLetItGo()
        {
            var game = GameWhereOpponentsHaveBanked(new[] { Draco, Universal }, new[] { RaiseShields, Money5 });
            GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, Draco).InstanceId, StarSystemId.Draco));
            GameAssert.Accepted(game, new PlayTaxLevy(P0, InHand(game, P0, Universal).InstanceId, StarSystemId.Draco, P1));
            var session = HotSeatSession.Start(game, openHands: true);

            Raise(session);

            var screen = session.Screen;
            Assert.AreEqual(P0, screen.Viewer);
            Assert.AreEqual(DecisionPanel.Shields, screen.Panel);
            Assert.AreEqual("Player 2 raised shields against your Universal Tax Levy. Raise yours to restore it, or let it go.",
                screen.ShieldPrompt.Status);
        }

        [Test]
        public void ShieldChainQuestionAgainstATaxLevy_ShowsTheShortStatusLine_AndOffersRaiseShieldsAndLetItGo()
        {
            var game = GameWhereOpponentsHaveBanked(new[] { Draco, Universal, RaiseShields }, new[] { RaiseShields, Money5 });
            GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, Draco).InstanceId, StarSystemId.Draco));
            GameAssert.Accepted(game, new PlayTaxLevy(P0, InHand(game, P0, Universal).InstanceId, StarSystemId.Draco, P1));
            var session = HotSeatSession.Start(game, openHands: true);

            Raise(session);

            var screen = session.Screen;
            Assert.AreEqual(P0, screen.Viewer);
            Assert.AreEqual("Player 1: raise shields or let it go.", screen.Prompt);
            // The window's two buttons: RAISE SHIELDS (CanRaiseShields) and LET IT GO (ActionIsCancelled picks the label).
            Assert.IsTrue(screen.ShieldPrompt.ActionIsCancelled);
            Assert.IsTrue(screen.CanRaiseShields);
            Assert.IsTrue(screen.CanAcceptAction);
        }

        [Test]
        public void RestoringTheAction_ShowsTheWholeChainToTheTarget()
        {
            var session = BountyOnP1(new[] { RaiseShields }, new[] { RaiseShields, RaiseShields });
            Raise(session);

            Raise(session);

            var screen = session.Screen;
            Assert.AreEqual(P1, screen.Viewer);
            StringAssert.StartsWith("Pay Player 1 5", screen.PanelText);
            CollectionAssert.AreEqual(new[]
            {
                "Player 2 raised shields: the Bounty is cancelled",
                "Player 1 raised shields: the Bounty is restored",
            }, screen.ShieldPrompt.Chain);
            Assert.AreEqual("The Bounty takes effect unless you raise shields.", screen.ShieldPrompt.Status);
            Assert.IsTrue(screen.CanRaiseShields);
        }

        [Test]
        public void ThePlayerLettingTheirActionBeCancelled_EndsTheChain_AndNobodyPays()
        {
            var session = BountyOnP1(new[] { RaiseShields }, new[] { RaiseShields });
            Raise(session);

            session.AcceptAction();

            var screen = session.Screen;
            Assert.IsNull(screen.Rejection);
            Assert.IsNotEmpty(screen.EventsToPlay.OfType<ActionCancelled>());
            Assert.IsEmpty(screen.EventsToPlay.OfType<PaymentRequired>());
            session.PlaybackFinished();
            Assert.AreEqual(DecisionPanel.None, session.Screen.Panel);
            Assert.IsNull(session.Screen.View.PendingDecision);
        }

        [Test]
        public void TheTargetAcceptingARestoredAction_LetsItTakeEffect()
        {
            var session = BountyOnP1(new[] { RaiseShields }, new[] { RaiseShields, RaiseShields });
            Raise(session);
            Raise(session);

            // Paying lets the restored action through.
            session.ClickCard(session.Screen.Vault.First().InstanceId);
            session.Confirm();

            var events = session.Screen.EventsToPlay;
            Assert.AreEqual(2, events.OfType<ActionAccepted>().Single().Shields.Count);
            Assert.AreEqual(P1, events.OfType<PaymentMade>().Single().Payer);
        }

        [TestCase(true, "No plays left")]
        [TestCase(false, "Not in hand")]
        public void ThePlayerOfTheAction_WithNoPlaysLeft_IsAskedAllTheSame_ButCannotRestoreIt(bool holdsShields, string reason)
        {
            var hand = holdsShields ? new[] { Bounty, RaiseShields, Money1, Money2 } : new[] { Bounty, Money1, Money2 };
            var game = GameWhereOpponentsHaveBanked(hand, new[] { RaiseShields });
            GameAssert.Accepted(game, new PlayToVault(P0, InHand(game, P0, Money1).InstanceId));
            GameAssert.Accepted(game, new PlayToVault(P0, InHand(game, P0, Money2).InstanceId));
            GameAssert.Accepted(game, new PlayAction(P0, InHand(game, P0, Bounty).InstanceId, P1));
            var session = HotSeatSession.Start(game, openHands: true);

            Assert.AreEqual(P1, session.Screen.Viewer);
            Assert.AreEqual(0, session.Screen.View.PlaysLeft);
            Assert.IsTrue(session.Screen.CanRaiseShields, "Answering an incoming action uses no play.");
            Assert.IsNull(session.Screen.RaiseShieldsDisabledReason);
            session.RaiseShields();
            session.PlaybackFinished();
            Assert.AreEqual(P0, session.Screen.Viewer);
            Assert.AreEqual(DecisionPanel.Shields, session.Screen.Panel);
            Assert.IsFalse(session.Screen.CanRaiseShields);
            Assert.AreEqual(reason, session.Screen.RaiseShieldsDisabledReason);
            session.AcceptAction();

            Assert.IsNotEmpty(session.Screen.EventsToPlay.OfType<ActionCancelled>());
            session.PlaybackFinished();
            Assert.AreEqual(P0, session.Screen.Viewer);
            Assert.IsNull(session.Screen.ShieldPrompt);
            Assert.IsNull(session.Screen.View.PendingDecision);
        }

        // --- actions against several players ---

        [Test]
        public void GalacticGala_GivesEachTargetTheirOwnPrompt_ThroughTheHandoffScreen()
        {
            var game = GameWhereOpponentsHaveBanked(new[] { GalacticGala }, new[] { RaiseShields }, new[] { RaiseShields });
            var session = HotSeatSession.Start(game);
            session.ConfirmHandoff();
            session.SelectCard(game.ViewFor(P0).Hand.First(c => c.Definition == GalacticGala).InstanceId);
            session.ChoosePlay(session.Screen.PlayOptions.Select(o => o.Label).ToList().IndexOf("Charge every opponent 2<sprite=\"CutGem\" name=\"cut-gem\" tint=1>"));
            session.Confirm();

            Assert.IsTrue(session.Screen.ShowsHandoffScreen);
            Assert.AreEqual(P1, session.Screen.Viewer);
            session.ConfirmHandoff();
            session.PlaybackFinished();
            StringAssert.StartsWith("Pay Player 1 2", session.Screen.PanelText);

            // The next target is asked at once.
            session.ClickCard(session.Screen.Vault.First().InstanceId);
            session.Confirm();

            Assert.IsTrue(session.Screen.ShowsHandoffScreen);
            Assert.AreEqual(P2, session.Screen.Viewer);
            session.ConfirmHandoff();
            session.PlaybackFinished();
            Assert.AreEqual(DecisionPanel.Payment, session.Screen.Panel);
            StringAssert.StartsWith("Pay Player 1 2", session.Screen.PanelText);
            Assert.IsEmpty(session.Screen.ShieldPrompt.Chain);
        }

        [Test]
        public void AChainHandsTheScreenBackAndForth()
        {
            var game = GameWhereOpponentsHaveBanked(new[] { Bounty, RaiseShields }, new[] { RaiseShields });
            GameAssert.Accepted(game, new PlayAction(P0, InHand(game, P0, Bounty).InstanceId, P1));
            var session = HotSeatSession.Start(game);
            session.ConfirmHandoff();

            session.RaiseShields();

            Assert.IsTrue(session.Screen.ShowsHandoffScreen);
            Assert.AreEqual(P0, session.Screen.Viewer);
            session.ConfirmHandoff();
            Assert.IsNotEmpty(session.Screen.EventsToPlay.OfType<ShieldsRaised>());
        }

        [Test]
        public void AChainAgainstOneTargetOfGalacticGala_StillAsksTheNextTarget_ThroughTheHandoffScreen()
        {
            var game = GameWhereOpponentsHaveBanked(new[] { GalacticGala, RaiseShields }, new[] { RaiseShields, RaiseShields }, Nothing);
            GameAssert.Accepted(game, new PlayAction(P0, InHand(game, P0, GalacticGala).InstanceId));
            var session = HotSeatSession.Start(game);
            session.ConfirmHandoff();
            session.PlaybackFinished();

            session.RaiseShields();
            session.ConfirmHandoff();
            session.PlaybackFinished();
            Assert.AreEqual(P0, session.Screen.Viewer);
            session.RaiseShields();
            session.ConfirmHandoff();
            session.PlaybackFinished();
            Assert.AreEqual(P1, session.Screen.Viewer);
            Assert.AreEqual(2, session.Screen.ShieldPrompt.Chain.Count);
            session.ClickCard(session.Screen.Vault.First().InstanceId);
            session.Confirm();

            // Player 3, without Raise Shields, is asked all the same (they have something to pay with), and then the turn goes on.
            Assert.IsTrue(session.Screen.ShowsHandoffScreen);
            Assert.AreEqual(P2, session.Screen.Viewer);
            session.ConfirmHandoff();
            session.PlaybackFinished();
            Assert.IsFalse(session.Screen.CanRaiseShields);
            session.ClickCard(session.Screen.Vault.First().InstanceId);
            session.Confirm();
            Assert.IsTrue(session.Screen.ShowsHandoffScreen);
            Assert.AreEqual(P0, session.Screen.Viewer);
            session.ConfirmHandoff();
            Assert.AreEqual(P2, session.Screen.EventsToPlay.OfType<ActionAccepted>().Last().Action.Target);
            session.PlaybackFinished();
            Assert.IsNull(session.Screen.ShieldPrompt);
            Assert.IsNull(session.Screen.View.PendingDecision);
        }

        [Test]
        public void ARegionalTaxLevyWithDoubleTax_IsShieldedAsAWhole_ByOneTarget()
        {
            var game = GameWhereOpponentsHaveBanked(new[] { Draco, Regional, DoubleTax }, new[] { RaiseShields, Money5 }, new[] { RaiseShields, Money5 });
            GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, Draco).InstanceId, StarSystemId.Draco));
            GameAssert.Accepted(game, new PlayTaxLevy(P0, InHand(game, P0, Regional).InstanceId, StarSystemId.Draco, null,
                new[] { InHand(game, P0, DoubleTax).InstanceId }));
            var session = HotSeatSession.Start(game, openHands: true);

            StringAssert.StartsWith("Pay Player 1 6", session.Screen.PanelText);
            Assert.AreEqual("The Regional Tax Levy takes effect unless you raise shields.", session.Screen.ShieldPrompt.Status);
            session.RaiseShields();
            session.PlaybackFinished();
            // Player 0 has no plays left to restore it, but is asked all the same.
            Assert.AreEqual(P0, session.Screen.Viewer);
            Assert.IsFalse(session.Screen.CanRaiseShields);
            session.AcceptAction();

            var cancelled = session.Screen.EventsToPlay.OfType<ActionCancelled>().Single();
            Assert.AreEqual(P1, cancelled.Action.Target);
            Assert.AreEqual(1, cancelled.Action.DoubleTaxes.Count);
            Assert.IsEmpty(session.Screen.EventsToPlay.OfType<PaymentRequired>());
            session.PlaybackFinished();

            // The other opponent still faces the whole levy.
            Assert.AreEqual(P2, session.Screen.Viewer);
            Assert.AreEqual(6, Shield(session).Action.Amount);
            StringAssert.StartsWith("Pay Player 1 6", session.Screen.PanelText);
        }
    }
}
