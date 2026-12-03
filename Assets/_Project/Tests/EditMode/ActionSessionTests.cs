using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    /// <summary>Playing Warp Jump, Bounty and Galactic Gala, and accepting an action played against you, through the <see cref="HotSeatSession"/>.</summary>
    public class ActionSessionTests
    {
        private static HotSeatSession SessionWhereP0Holds(params CardDefinition[] cards) =>
            HotSeatSession.Start(GameWhereP0Holds(cards), openHands: true);

        /// <summary>
        /// A three-player session on P0's second turn, P0 holding <paramref name="cards"/> and each opponent a Raise
        /// Shields, so they are asked to answer an action.
        /// </summary>
        private static HotSeatSession ThreePlayerSessionWhereP0Holds(params CardDefinition[] cards) =>
            HotSeatSession.Start(GameWhereOpponentsHaveBanked(cards, new[] { RaiseShields }, new[] { RaiseShields }), openHands: true);

        /// <summary>A two-player session on P0's second turn, P0 holding a Bounty and P1 a Raise Shields.</summary>
        private static HotSeatSession BountyAgainstRaiseShields() =>
            HotSeatSession.Start(GameWhereOpponentsHaveBanked(new[] { Bounty }, new[] { RaiseShields }), openHands: true);

        private static int IdOf(HotSeatSession session, CardDefinition definition) =>
            session.Screen.View.Hand.First(c => c.Definition == definition).InstanceId;

        private static void Play(HotSeatSession session, CardDefinition card, string option)
        {
            session.SelectCard(IdOf(session, card));
            session.ChoosePlay(session.Screen.PlayOptions.Select(o => o.Label).ToList().IndexOf(option));
        }

        [Test]
        public void AWarpJumpsMenu_OffersPlayingIt()
        {
            var session = SessionWhereP0Holds(WarpJump);

            session.SelectCard(IdOf(session, WarpJump));

            CollectionAssert.AreEqual(new[] { "Draw 2 cards", "Put in Vault (1<sprite=\"CutGem\" name=\"cut-gem\" tint=1>)" }, session.Screen.PlayOptions.Select(o => o.Label));
        }

        [Test]
        public void PlayingWarpJump_DrawsTwoCardsAndUsesAPlay()
        {
            var session = SessionWhereP0Holds(WarpJump);
            var handBefore = session.Screen.View.Hand.Count;
            var id = IdOf(session, WarpJump);

            Play(session, WarpJump, "Draw 2 cards");

            var screen = session.Screen;
            Assert.IsNull(screen.Rejection);
            Assert.AreEqual(handBefore - 1 + CoreInfo.CardsDrawnByWarpJump, screen.View.Hand.Count);
            Assert.AreEqual(CoreInfo.MaxPlaysPerTurn - 1, screen.View.PlaysLeft);
            Assert.AreEqual(id, screen.EventsToPlay.OfType<ActionPlayed>().Single().Card.InstanceId);
            Assert.AreEqual(CoreInfo.CardsDrawnByWarpJump, screen.EventsToPlay.OfType<CardsDrawn>().Single().Count);
        }

        [Test]
        public void ABountysMenu_OffersChargingAPlayer()
        {
            var session = SessionWhereP0Holds(Bounty);

            session.SelectCard(IdOf(session, Bounty));

            CollectionAssert.AreEqual(new[] { "Charge a player 5<sprite=\"CutGem\" name=\"cut-gem\" tint=1>", "Put in Vault (3<sprite=\"CutGem\" name=\"cut-gem\" tint=1>)" }, session.Screen.PlayOptions.Select(o => o.Label));
        }

        [Test]
        public void ChargingAPlayer_HighlightsEveryOpponentToChooseFrom()
        {
            var session = ThreePlayerSessionWhereP0Holds(Bounty);

            Play(session, Bounty, "Charge a player 5<sprite=\"CutGem\" name=\"cut-gem\" tint=1>");

            var screen = session.Screen;
            CollectionAssert.AreEquivalent(new[] { P1, P2 }, screen.SelectablePlayers);
            Assert.IsEmpty(screen.SelectableSystems);
            Assert.IsEmpty(screen.PlayOptions);
            Assert.IsEmpty(screen.SelectableCards);
            Assert.AreEqual(IdOf(session, Bounty), screen.SelectedCard);
            Assert.IsFalse(screen.CanConfirm);
            Assert.IsTrue(screen.CanCancel);
            StringAssert.Contains("choose a player", screen.Prompt);
        }

        [Test]
        public void ChoosingAPlayer_AsksToConfirmTheBounty()
        {
            var session = ThreePlayerSessionWhereP0Holds(Bounty);
            Play(session, Bounty, "Charge a player 5<sprite=\"CutGem\" name=\"cut-gem\" tint=1>");

            session.SelectPlayer(P2);

            var screen = session.Screen;
            Assert.AreEqual("Charge Player 3 5<sprite=\"CutGem\" name=\"cut-gem\" tint=1>", screen.Confirmation);
            Assert.AreEqual("Confirm the Bounty", screen.Prompt);
            Assert.IsTrue(screen.CanConfirm);
            Assert.IsEmpty(screen.SelectablePlayers);
        }

        [Test]
        public void WithOneOpponent_ABountyGoesStraightToConfirming()
        {
            var session = SessionWhereP0Holds(Bounty);

            Play(session, Bounty, "Charge a player 5<sprite=\"CutGem\" name=\"cut-gem\" tint=1>");

            Assert.AreEqual("Charge Player 2 5<sprite=\"CutGem\" name=\"cut-gem\" tint=1>", session.Screen.Confirmation);
            Assert.IsEmpty(session.Screen.SelectablePlayers);
        }

        [Test]
        public void BountyAgainstNothing_WarnsThatTheCardAndPlayAreSpent()
        {
            var session = SessionWhereP0Holds(Bounty);
            Play(session, Bounty, "Charge a player 5<sprite=\"CutGem\" name=\"cut-gem\" tint=1>");

            Assert.AreEqual("Player 2 has nothing to pay: you collect 0<sprite=\"CutGem\" name=\"cut-gem\" tint=1>.\nThe card and a play are still spent.", session.Screen.ConfirmationOutcome);
            Assert.AreEqual("CHARGE ANYWAY", session.Screen.ConfirmLabel);
            Assert.IsEmpty(session.Screen.SelectablePlayers);
            Assert.AreEqual(3, session.Screen.View.PlaysLeft);
            Assert.IsEmpty(session.Screen.EventsToPlay);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void BountyWarning_DependsOnPayableCards_NotAnEmptyVaultAlone(bool onlyRogue)
        {
            var planet = onlyRogue ? Rogue : Orion;
            var game = GameWhere(new[] { Bounty }, new[] { planet });
            GameAssert.Accepted(game, new EndTurn(P0, forced: true));
            GameAssert.Accepted(game, new PlacePlanet(P1, InHand(game, P1, planet).InstanceId,
                onlyRogue ? (StarSystemId?)null : StarSystemId.Orion));
            GameAssert.Accepted(game, new EndTurn(P1, forced: true));
            var session = HotSeatSession.Start(game, openHands: true);
            Play(session, Bounty, "Charge a player 5<sprite=\"CutGem\" name=\"cut-gem\" tint=1>");

            Assert.AreEqual(onlyRogue ? "CHARGE ANYWAY" : "CONFIRM", session.Screen.ConfirmLabel);
            if (onlyRogue) StringAssert.Contains("nothing to pay", session.Screen.ConfirmationOutcome);
            else Assert.IsNull(session.Screen.ConfirmationOutcome);
        }

        [Test]
        public void ConfirmingABounty_PlaysItAgainstTheChosenPlayer()
        {
            var session = ThreePlayerSessionWhereP0Holds(Bounty);
            Play(session, Bounty, "Charge a player 5<sprite=\"CutGem\" name=\"cut-gem\" tint=1>");
            session.SelectPlayer(P2);

            session.Confirm();

            var screen = session.Screen;
            Assert.IsNull(screen.Rejection);
            var shield = (ShieldDecision)screen.View.PendingDecision;
            Assert.AreEqual(P2, shield.Action.Target);
            Assert.AreEqual(CoreInfo.BountyAmount, shield.Action.Amount);
            Assert.AreEqual(P2, screen.Viewer);
            Assert.IsNull(screen.SelectedCard);
            Assert.IsNull(screen.Confirmation);
        }

        [Test]
        public void SelectPlayer_IsIgnoredUnlessChoosingAPlayer_AndForPlayersNotOffered()
        {
            var session = ThreePlayerSessionWhereP0Holds(Bounty);

            session.SelectPlayer(P1);
            Assert.IsNull(session.Screen.Confirmation);

            Play(session, Bounty, "Charge a player 5<sprite=\"CutGem\" name=\"cut-gem\" tint=1>");
            session.SelectPlayer(P0);
            Assert.IsNull(session.Screen.Confirmation);
            Assert.IsNotEmpty(session.Screen.SelectablePlayers);
        }

        [Test]
        public void CancellingWhileChoosingAPlayer_PlaysNothing()
        {
            var session = ThreePlayerSessionWhereP0Holds(Bounty);
            Play(session, Bounty, "Charge a player 5<sprite=\"CutGem\" name=\"cut-gem\" tint=1>");

            session.Cancel();

            var screen = session.Screen;
            Assert.IsEmpty(screen.SelectablePlayers);
            Assert.IsNull(screen.SelectedCard);
            Assert.AreEqual(CoreInfo.MaxPlaysPerTurn, screen.View.PlaysLeft);
            Assert.IsTrue(screen.View.Hand.Any(c => c.Definition == Bounty));
        }

        [Test]
        public void AGalacticGalasMenu_OffersChargingEveryOpponent()
        {
            var session = SessionWhereP0Holds(GalacticGala);

            session.SelectCard(IdOf(session, GalacticGala));

            CollectionAssert.AreEqual(new[] { "Charge every opponent 2<sprite=\"CutGem\" name=\"cut-gem\" tint=1>", "Put in Vault (2<sprite=\"CutGem\" name=\"cut-gem\" tint=1>)" }, session.Screen.PlayOptions.Select(o => o.Label));
        }

        [Test]
        public void ChoosingGalacticGalasCharge_AsksToConfirmWithoutUsingAPlay()
        {
            var session = ThreePlayerSessionWhereP0Holds(GalacticGala);

            Play(session, GalacticGala, "Charge every opponent 2<sprite=\"CutGem\" name=\"cut-gem\" tint=1>");

            var screen = session.Screen;
            Assert.AreEqual("Charge every other player 2<sprite=\"CutGem\" name=\"cut-gem\" tint=1>", screen.Confirmation);
            Assert.AreEqual("Confirm the Galactic Gala", screen.Prompt);
            Assert.IsTrue(screen.CanConfirm);
            Assert.IsTrue(screen.CanCancel);
            Assert.AreEqual(CoreInfo.MaxPlaysPerTurn, screen.View.PlaysLeft);
        }

        [Test]
        public void CancellingGalacticGalasConfirmation_KeepsTheCardInHandAndUsesNoPlay()
        {
            var session = ThreePlayerSessionWhereP0Holds(GalacticGala);
            Play(session, GalacticGala, "Charge every opponent 2<sprite=\"CutGem\" name=\"cut-gem\" tint=1>");

            session.Cancel();

            var screen = session.Screen;
            Assert.IsNull(screen.Confirmation);
            Assert.IsTrue(screen.View.Hand.Any(c => c.Definition == GalacticGala));
            Assert.AreEqual(CoreInfo.MaxPlaysPerTurn, screen.View.PlaysLeft);
        }

        [Test]
        public void PlayingGalacticGala_AsksTheFirstOpponentFirst()
        {
            var session = ThreePlayerSessionWhereP0Holds(GalacticGala);

            Play(session, GalacticGala, "Charge every opponent 2<sprite=\"CutGem\" name=\"cut-gem\" tint=1>");
            session.Confirm();

            var screen = session.Screen;
            Assert.IsNull(screen.Rejection);
            Assert.AreEqual(P1, screen.Viewer);
            Assert.AreEqual(P1, ((ShieldDecision)screen.View.PendingDecision).Action.Target);
            Assert.AreEqual(CoreInfo.MaxPlaysPerTurn - 1, screen.View.PlaysLeft);
        }

        [Test]
        public void TheTargetOfADemand_SeesWhatWasPlayedOnThem_AsAPaymentBesideRaiseShields()
        {
            var session = BountyAgainstRaiseShields();
            Play(session, Bounty, "Charge a player 5<sprite=\"CutGem\" name=\"cut-gem\" tint=1>");
            session.Confirm();
            session.PlaybackFinished();

            // P1 has something to pay with, so the payment is asked beside Raise Shields.
            var screen = session.Screen;
            Assert.AreEqual(DecisionPanel.Payment, screen.Panel);
            StringAssert.StartsWith("Pay Player 1 5", screen.PanelText);
            Assert.IsFalse(screen.CanEndTurn);
        }

        [Test]
        public void AcceptAction_LetsTheActionTakeEffect()
        {
            // A Spy Satellite demands no payment, so its target is asked in a Shields Window.
            var game = GameWhere(new[] { SpySatellite }, new[] { Orion, RaiseShields });
            GameAssert.Accepted(game, new EndTurn(P0));
            GameAssert.Accepted(game, new PlacePlanet(P1, InHand(game, P1, Orion).InstanceId, StarSystemId.Orion));
            GameAssert.Accepted(game, new EndTurn(P1));
            var orion = game.ViewFor(P0).Tables[P1].Single().Cards.Single();
            GameAssert.Accepted(game, new PlaySpySatellite(P0, InHand(game, P0, SpySatellite).InstanceId, orion.InstanceId));
            var session = HotSeatSession.Start(game, openHands: true);
            Assert.IsTrue(session.Screen.CanAcceptAction);

            session.AcceptAction();

            var screen = session.Screen;
            Assert.IsNull(screen.Rejection);
            Assert.IsNotEmpty(screen.EventsToPlay.OfType<ActionAccepted>());
            Assert.IsFalse(screen.CanAcceptAction);
        }

        [Test]
        public void AcceptAction_IsIgnoredWithoutAnActionToAnswer()
        {
            var session = SessionWhereP0Holds(Bounty);

            session.AcceptAction();

            Assert.IsFalse(session.Screen.CanAcceptAction);
            Assert.IsNull(session.Screen.Rejection);
            Assert.IsEmpty(session.Screen.EventsToPlay);
        }
    }
}
