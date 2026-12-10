using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    /// <summary>
    /// How a Human Player answers an action against them through the <see cref="HotSeatSession"/>: asked whether or not they
    /// hold Raise Shields, the payment offered beside Raise Shields, and the Shields Window counted down by
    /// <see cref="HotSeatSession.TimePassed"/>.
    /// </summary>
    public class ShieldsWindowSessionTests
    {
        private static readonly CardDefinition[] Nothing = new CardDefinition[0];
        private const SeatKind Human = SeatKind.HumanPlayer;
        private const SeatKind AI = SeatKind.AIPlayer;

        /// <summary>
        /// A game on P0's second turn: P0 holds <paramref name="p0Cards"/>, P1 holds <paramref name="p1Cards"/> after
        /// putting <paramref name="p1Vault"/> in their Vault and placing an Orion Planet.
        /// </summary>
        private static Game GameOnP0sSecondTurn(CardDefinition[] p0Cards, CardDefinition[] p1Cards, params CardDefinition[] p1Vault)
        {
            var game = GameWhere(p0Cards, new[] { Orion }.Concat(p1Vault).Concat(p1Cards).ToArray());
            GameAssert.Accepted(game, new EndTurn(P0));
            GameAssert.Accepted(game, new PlacePlanet(P1, InHand(game, P1, Orion).InstanceId, StarSystemId.Orion));
            foreach (var money in p1Vault) GameAssert.Accepted(game, new PlayToVault(P1, InHand(game, P1, money).InstanceId));
            GameAssert.Accepted(game, new EndTurn(P1));
            return game;
        }

        private static int OrionOfP1(Game game) => game.ViewFor(P0).Tables[P1].Single().Cards.Single().InstanceId;

        private static int IdOf(HotSeatSession session, CardDefinition definition) =>
            session.Screen.View.Hand.First(c => c.Definition == definition).InstanceId;

        /// <summary>P0 plays the Bounty in their hand on P1 through the session, and its events play.</summary>
        private static void PlayBounty(HotSeatSession session)
        {
            session.SelectCard(IdOf(session, Bounty));
            session.ChoosePlay(0);
            session.Confirm();
        }

        /// <summary>An open-hands session in which P0 has just played Spy Satellite on P1's Orion Planet; P1 holds <paramref name="p1Cards"/>.</summary>
        private static HotSeatSession SpyOnP1(CardDefinition[] p0Cards, CardDefinition[] p1Cards, int turnTimerSeconds = 0)
        {
            var game = GameOnP0sSecondTurn(new[] { SpySatellite }.Concat(p0Cards).ToArray(), p1Cards);
            GameAssert.Accepted(game, new PlaySpySatellite(P0, InHand(game, P0, SpySatellite).InstanceId, OrionOfP1(game)));
            return HotSeatSession.Start(game, openHands: true, turnTimerSeconds: turnTimerSeconds);
        }

        // --- without Raise Shields ---

        [Test]
        public void WithoutRaiseShields_ADemandOpensThePayment_BesideRaiseShieldsNotEnabled()
        {
            var game = GameOnP0sSecondTurn(new[] { Bounty }, Nothing, Money5);
            var session = HotSeatSession.Start(game, openHands: true);

            PlayBounty(session);

            var events = session.Screen.EventsToPlay;
            Assert.IsNotEmpty(events.OfType<ActionPlayed>());
            Assert.IsEmpty(events.OfType<ActionAccepted>());
            session.PlaybackFinished();

            var screen = session.Screen;
            Assert.AreEqual(P1, screen.Viewer);
            Assert.IsInstanceOf<ShieldDecision>(screen.View.PendingDecision);
            Assert.AreEqual(DecisionPanel.Payment, screen.Panel);
            Assert.IsNotNull(screen.ShieldPrompt);
            Assert.IsFalse(screen.CanRaiseShields);
            Assert.IsFalse(screen.CanAcceptAction);
            Assert.IsNull(screen.ShieldsWindowTimeLeft);
            // The wording is the same as for a player who holds a Raise Shields, so it gives nothing of the hand away.
            StringAssert.Contains("pay Player 1 5<sprite=\"CutGem\" name=\"cut-gem\" tint=1>, or raise shields", screen.Prompt);
            Assert.AreEqual("The Bounty takes effect unless you raise shields.", screen.ShieldPrompt.Status);

            session.RaiseShields();
            Assert.IsEmpty(session.Screen.EventsToPlay);
        }

        [Test]
        public void WithNothingToPayWith_NoShieldsWindowOpens_AndTheGameGoesOn()
        {
            var session = HotSeatSession.Start(GameWhere(new[] { Bounty }, Nothing), openHands: true);

            PlayBounty(session);

            // Nothing to Pay: everyone can see P1 has nothing payable, so nobody is asked and the payment goes through as nothing.
            var paid = session.Screen.EventsToPlay.OfType<PaymentMade>().Single();
            Assert.AreEqual(P1, paid.Payer);
            Assert.IsEmpty(paid.Cards);
            Assert.IsEmpty(session.Screen.EventsToPlay.OfType<ShieldDecisionRequired>());
            session.PlaybackFinished();
            Assert.IsNull(session.Screen.ShieldsWindowTimeLeft, "No Shields Window opened.");
            Assert.AreEqual(P0, session.Screen.Viewer);
            Assert.AreEqual(DecisionPanel.None, session.Screen.Panel);
            Assert.IsTrue(session.Screen.CanEndTurn);
        }

        [Test]
        public void WithoutRaiseShields_AnActionTakingPlanetsOpensTheShieldsWindow_WithRaisingNotAllowed()
        {
            var session = SpyOnP1(Nothing, Nothing);

            session.PlaybackFinished();

            var screen = session.Screen;
            Assert.AreEqual(P1, screen.Viewer);
            Assert.AreEqual(DecisionPanel.Shields, screen.Panel);
            Assert.IsFalse(screen.CanRaiseShields);
            Assert.IsTrue(screen.CanAcceptAction);
            Assert.IsNull(screen.ShieldsWindowTimeLeft, "With the Turn Timer off the window has no time limit.");
            Assert.IsNotNull(screen.ShieldPrompt);

            session.RaiseShields();
            Assert.IsEmpty(session.Screen.EventsToPlay);
        }

        [Test]
        public void WithoutRaiseShields_TheShieldsWindowLastsAsLong_AndLetsTheActionThroughAtTheEnd()
        {
            var session = SpyOnP1(Nothing, Nothing, turnTimerSeconds: 60);
            session.PlaybackFinished();

            session.TimePassed(29.9f);
            Assert.AreEqual(DecisionPanel.Shields, session.Screen.Panel);
            Assert.IsEmpty(session.Screen.EventsToPlay);

            session.TimePassed(0.2f);

            Assert.IsNotEmpty(session.Screen.EventsToPlay.OfType<ActionAccepted>());
            Assert.IsNotEmpty(session.Screen.EventsToPlay.OfType<PlanetStolen>());
            Assert.IsNull(session.Screen.ShieldsWindowTimeLeft);
        }

        // --- the window itself: its time, and who, what and which Planet ---

        [Test]
        public void WithTheTurnTimerOff_TheShieldsWindowNeverTimesOut_AndShowsNoTimeLeft()
        {
            var session = SpyOnP1(Nothing, new[] { RaiseShields });
            Assert.IsNull(session.Screen.ShieldsWindowTimeLeft);
            Assert.IsNull(session.Screen.ShieldsWindowTimeLimit);

            for (var minute = 0; minute < 120; minute++) session.TimePassed(60f);

            var screen = session.Screen;
            Assert.AreEqual(DecisionPanel.Shields, screen.Panel);
            Assert.IsTrue(screen.CanAcceptAction);
            Assert.IsEmpty(screen.EventsToPlay);
            Assert.IsNull(screen.ShieldsWindowTimeLeft, "No time-left value without a Turn Timer.");
            Assert.IsNull(screen.ShieldsWindowTimeLimit);
            Assert.IsInstanceOf<ShieldDecision>(screen.View.PendingDecision);

            session.RaiseShields();
            Assert.IsNotEmpty(session.Screen.EventsToPlay.OfType<ShieldsRaised>(), "It still waits for the player's own answer.");
        }

        [TestCase(60, 30f)]
        [TestCase(90, 45f)]
        [TestCase(120, 60f)]
        public void WithTheTurnTimerOn_TheShieldsWindowLastsHalfTheTurnTimer(int turnTimer, float seconds)
        {
            var session = SpyOnP1(Nothing, new[] { RaiseShields }, turnTimer);

            Assert.AreEqual(seconds, session.Screen.ShieldsWindowTimeLimit.Value, 1e-4);
            Assert.AreEqual(seconds, session.Screen.ShieldsWindowTimeLeft.Value, 1e-4);

            session.TimePassed(seconds - 0.1f);
            Assert.AreEqual(DecisionPanel.Shields, session.Screen.Panel);
            Assert.IsEmpty(session.Screen.EventsToPlay);
            Assert.AreEqual(0.1f, session.Screen.ShieldsWindowTimeLeft.Value, 1e-3);

            session.TimePassed(0.2f);

            Assert.IsNotEmpty(session.Screen.EventsToPlay.OfType<ActionAccepted>());
            Assert.IsNull(session.Screen.ShieldsWindowTimeLeft);
        }

        [Test]
        public void TheShieldsWindowsTime_DoesNotCountWhileTheGameIsPaused()
        {
            var session = SpyOnP1(Nothing, new[] { RaiseShields }, 60);
            session.TimePassed(10f);

            session.SetPaused(true);
            session.TimePassed(500f);
            Assert.AreEqual(DecisionPanel.Shields, session.Screen.Panel);
            Assert.AreEqual(20f, session.Screen.ShieldsWindowTimeLeft.Value, 1e-3);

            session.SetPaused(false);
            session.TimePassed(5f);
            Assert.AreEqual(15f, session.Screen.ShieldsWindowTimeLeft.Value, 1e-3);
        }

        [Test]
        public void TheShieldsWindowsTime_DoesNotCountWhileTheEventsLeadingToItPlay()
        {
            var game = GameOnP0sSecondTurn(new[] { SpySatellite }, new[] { RaiseShields });
            var session = HotSeatSession.Start(game, openHands: true, turnTimerSeconds: 60);
            session.SelectCard(IdOf(session, SpySatellite));
            session.ChoosePlay(0);
            session.Confirm();
            Assert.IsNotEmpty(session.Screen.EventsToPlay);

            session.TimePassed(100f);
            session.PlaybackFinished();

            Assert.AreEqual(DecisionPanel.Shields, session.Screen.Panel);
            Assert.AreEqual(30f, session.Screen.ShieldsWindowTimeLeft.Value, 1e-3);
        }

        [Test]
        public void TheShieldsWindow_NamesTheSourcePlayerTheActionAndTheTargetedPlanet()
        {
            var session = SpyOnP1(Nothing, new[] { RaiseShields });

            var prompt = session.Screen.ShieldPrompt;
            Assert.AreEqual("Incoming · Player 1", prompt.Source);
            Assert.AreEqual("Spy Satellite", prompt.Action);
            Assert.AreEqual("your Orion Planet", prompt.Target);
        }

        [Test]
        public void TheShieldsWindow_ForAPlayerWithoutRaiseShields_SaysTheSameAndOnlyDisablesTheButton()
        {
            var with = SpyOnP1(Nothing, new[] { RaiseShields }).Screen;
            var without = SpyOnP1(Nothing, Nothing).Screen;

            Assert.AreEqual(with.ShieldPrompt.Source, without.ShieldPrompt.Source);
            Assert.AreEqual(with.ShieldPrompt.Action, without.ShieldPrompt.Action);
            Assert.AreEqual(with.ShieldPrompt.Target, without.ShieldPrompt.Target);
            Assert.AreEqual(with.ShieldsWindowTimeLeft, without.ShieldsWindowTimeLeft);
            Assert.IsTrue(with.CanRaiseShields);
            Assert.IsFalse(without.CanRaiseShields);
            Assert.IsNull(with.RaiseShieldsDisabledReason);
            Assert.AreEqual("Not in hand", without.RaiseShieldsDisabledReason);
        }

        [Test]
        public void TheShieldsWindow_OfAPlayerRestoringTheirAction_NamesWhoRaisedShieldsAndAgainstWhat()
        {
            var game = GameOnP0sSecondTurn(new[] { Bounty }, new[] { RaiseShields }, Money5);
            var session = HotSeatSession.Start(game, openHands: true);
            PlayBounty(session);
            session.PlaybackFinished();
            session.RaiseShields();
            session.PlaybackFinished();

            var prompt = session.Screen.ShieldPrompt;
            Assert.AreEqual("Shields raised · Player 2", prompt.Source);
            Assert.AreEqual("Bounty", prompt.Action);
            Assert.AreEqual("Player 2", prompt.Target);
            Assert.AreEqual("Player 2 raised shields against your Bounty. Raise yours to restore it, or let it go.", prompt.Status);
        }

        [Test]
        public void TheShieldsWindow_OfTheTarget_ShowsAShortStatusLine_WithTheNameInFront()
        {
            var session = SpyOnP1(Nothing, new[] { RaiseShields });

            Assert.AreEqual("Player 2: raise shields or let it through.", session.Screen.Prompt);
        }

        [Test]
        public void TheShieldsWindow_OfAShieldChain_ShowsAShortStatusLine_MatchingTheLetItGoButton()
        {
            var game = GameOnP0sSecondTurn(new[] { Bounty }, new[] { RaiseShields }, Money5);
            var session = HotSeatSession.Start(game, openHands: true);
            PlayBounty(session);
            session.PlaybackFinished();
            session.RaiseShields();
            session.PlaybackFinished();

            Assert.AreEqual("Player 1: raise shields or let it go.", session.Screen.Prompt);
        }

        [Test]
        public void WithoutRaiseShields_LetItThroughLetsTheActionThroughAtOnce()
        {
            var session = SpyOnP1(Nothing, Nothing);
            session.PlaybackFinished();

            session.AcceptAction();

            Assert.IsNotEmpty(session.Screen.EventsToPlay.OfType<PlanetStolen>());
        }

        [Test]
        public void ThePlayerOfACancelledAction_WithoutRaiseShields_IsAskedToRestoreIt_AndDecliningKeepsItCancelled()
        {
            var game = GameOnP0sSecondTurn(new[] { Bounty }, new[] { RaiseShields }, Money5);
            var session = HotSeatSession.Start(game, openHands: true);
            PlayBounty(session);
            session.PlaybackFinished();

            session.RaiseShields();
            session.PlaybackFinished();

            var screen = session.Screen;
            Assert.AreEqual(P0, screen.Viewer);
            Assert.AreEqual(DecisionPanel.Shields, screen.Panel);
            Assert.IsFalse(screen.CanRaiseShields);
            Assert.IsTrue(screen.CanAcceptAction);
            Assert.IsNull(screen.ShieldsWindowTimeLeft);

            session.AcceptAction();
            Assert.IsNotEmpty(session.Screen.EventsToPlay.OfType<ActionCancelled>());
            session.PlaybackFinished();
            Assert.AreEqual(P0, session.Screen.Viewer);
            Assert.AreEqual(DecisionPanel.None, session.Screen.Panel);
            Assert.IsTrue(session.Screen.CanEndTurn || session.Screen.EndTurnBlocked, "The turn goes on.");
        }

        // --- a demand, with Raise Shields ---

        [Test]
        public void WithRaiseShields_ADemandOpensThePayment_BesideRaiseShields()
        {
            var game = GameOnP0sSecondTurn(new[] { Bounty }, new[] { RaiseShields }, Money2, Money5);
            var session = HotSeatSession.Start(game, openHands: true);

            PlayBounty(session);
            session.PlaybackFinished();

            var screen = session.Screen;
            Assert.AreEqual(P1, screen.Viewer);
            Assert.IsInstanceOf<ShieldDecision>(screen.View.PendingDecision);
            Assert.AreEqual(DecisionPanel.Payment, screen.Panel);
            Assert.AreEqual("Pay Player 1 5<sprite=\"CutGem\" name=\"cut-gem\" tint=1> (0<sprite=\"CutGem\" name=\"cut-gem\" tint=1> chosen)", screen.PanelText);
            Assert.IsTrue(screen.CanRaiseShields);
            Assert.IsFalse(screen.CanAcceptAction);
            Assert.IsFalse(screen.CanConfirm);
            Assert.IsNull(screen.ShieldsWindowTimeLeft);
            CollectionAssert.AreEquivalent(screen.View.Vaults[P1].Concat(screen.View.Tables[P1].Single().Cards).Select(c => c.InstanceId),
                screen.SelectableCards);
            StringAssert.Contains("pay Player 1 5<sprite=\"CutGem\" name=\"cut-gem\" tint=1>, or raise shields", screen.Prompt);
        }

        [Test]
        public void Paying_LetsTheDemandThrough_AndPaysAtOnce()
        {
            var game = GameOnP0sSecondTurn(new[] { Bounty }, new[] { RaiseShields }, Money5);
            var session = HotSeatSession.Start(game, openHands: true);
            PlayBounty(session);
            session.PlaybackFinished();
            var five = session.Screen.View.Vaults[P1].Single(c => c.Definition == Money5).InstanceId;

            session.ClickCard(five);
            Assert.IsTrue(session.Screen.CanConfirm);
            session.Confirm();

            var screen = session.Screen;
            Assert.IsNull(screen.Rejection);
            Assert.IsNotEmpty(screen.EventsToPlay.OfType<ActionAccepted>());
            CollectionAssert.AreEqual(new[] { five }, screen.EventsToPlay.OfType<PaymentMade>().Single().Cards.Select(c => c.InstanceId));
            session.PlaybackFinished();
            Assert.AreEqual(P0, session.Screen.Viewer);
            Assert.IsTrue(session.Screen.CanEndTurn || session.Screen.EndTurnBlocked, "The turn goes on.");
        }

        [Test]
        public void RaisingShieldsFromThePayment_CancelsTheDemand()
        {
            var game = GameOnP0sSecondTurn(new[] { Bounty }, new[] { RaiseShields }, Money5);
            var session = HotSeatSession.Start(game, openHands: true);
            PlayBounty(session);
            session.PlaybackFinished();
            session.ClickCard(session.Screen.View.Vaults[P1].Single().InstanceId);

            session.RaiseShields();

            Assert.IsNotEmpty(session.Screen.EventsToPlay.OfType<ShieldsRaised>());
            Assert.IsEmpty(session.Screen.ChosenCards);
            session.PlaybackFinished();
            // Player 0 holds no Raise Shields, but is asked whether to restore the Bounty all the same.
            Assert.AreEqual(P0, session.Screen.Viewer);
            Assert.AreEqual(DecisionPanel.Shields, session.Screen.Panel);
            Assert.IsFalse(session.Screen.CanRaiseShields);
            session.AcceptAction();
            session.PlaybackFinished();
            Assert.AreEqual(DecisionPanel.None, session.Screen.Panel);
        }

        [Test]
        public void ARestoredDemand_OffersThePaymentAndRaiseShieldsAgain()
        {
            var game = GameOnP0sSecondTurn(new[] { Bounty, RaiseShields }, new[] { RaiseShields, RaiseShields }, Money5);
            var session = HotSeatSession.Start(game, openHands: true);
            PlayBounty(session);
            session.PlaybackFinished();
            session.RaiseShields();
            session.PlaybackFinished();
            Assert.AreEqual(P0, session.Screen.Viewer);

            session.RaiseShields();
            session.PlaybackFinished();

            var screen = session.Screen;
            Assert.AreEqual(P1, screen.Viewer);
            Assert.AreEqual(DecisionPanel.Payment, screen.Panel);
            Assert.IsTrue(screen.CanRaiseShields);
            Assert.AreEqual(2, screen.ShieldPrompt.Chain.Count);
        }

        // --- the Shields Window ---

        [Test]
        public void WithRaiseShields_AnActionTakingPlanetsOpensTheShieldsWindow()
        {
            var session = SpyOnP1(Nothing, new[] { RaiseShields });

            var screen = session.Screen;
            Assert.AreEqual(P1, screen.Viewer);
            Assert.AreEqual(DecisionPanel.Shields, screen.Panel);
            Assert.AreEqual("Player 1 played Spy Satellite on you: they take your Orion Planet", screen.PanelText);
            Assert.AreEqual("Player 1 played Spy Satellite on you, so they take your Orion Planet unless you raise shields.",
                screen.ShieldPrompt.Status);
            Assert.IsTrue(screen.CanRaiseShields);
            Assert.IsTrue(screen.CanAcceptAction);
            Assert.IsNull(screen.ShieldsWindowTimeLeft);
        }

        [Test]
        public void TheShieldsWindow_CountsDownWithTimePassed_AndLetsTheActionThroughAtTheEnd()
        {
            var session = SpyOnP1(Nothing, new[] { RaiseShields }, 60);

            session.TimePassed(2f);
            Assert.AreEqual(28f, session.Screen.ShieldsWindowTimeLeft.Value, 1e-4);
            Assert.IsEmpty(session.Screen.EventsToPlay);

            session.TimePassed(27.9f);
            Assert.AreEqual(DecisionPanel.Shields, session.Screen.Panel);

            session.TimePassed(0.2f);

            var screen = session.Screen;
            Assert.IsNull(screen.Rejection);
            Assert.IsNotEmpty(screen.EventsToPlay.OfType<ActionAccepted>());
            Assert.IsNotEmpty(screen.EventsToPlay.OfType<PlanetStolen>());
            Assert.IsNull(screen.ShieldsWindowTimeLeft);
        }

        [Test]
        public void Continue_LetsTheActionThroughAtOnce()
        {
            var session = SpyOnP1(Nothing, new[] { RaiseShields });

            session.AcceptAction();

            Assert.IsNotEmpty(session.Screen.EventsToPlay.OfType<PlanetStolen>());
            Assert.IsNull(session.Screen.ShieldsWindowTimeLeft);
        }

        [Test]
        public void RaiseShields_ClosesTheShieldsWindow_AndCancelsTheAction()
        {
            var session = SpyOnP1(Nothing, new[] { RaiseShields });

            session.RaiseShields();

            Assert.IsNotEmpty(session.Screen.EventsToPlay.OfType<ShieldsRaised>());
            session.PlaybackFinished();
            // Player 0 holds no Raise Shields but is asked whether to restore the action, in a fresh window.
            Assert.AreEqual(P0, session.Screen.Viewer);
            Assert.AreEqual(DecisionPanel.Shields, session.Screen.Panel);
            Assert.IsFalse(session.Screen.CanRaiseShields);
            session.AcceptAction();
            session.PlaybackFinished();
            Assert.IsNull(session.Screen.ShieldsWindowTimeLeft);
            session.TimePassed(10f);
            Assert.IsEmpty(session.Screen.EventsToPlay);
        }

        [Test]
        public void ARestoredAction_OpensAFreshShieldsWindow()
        {
            var session = SpyOnP1(new[] { RaiseShields }, new[] { RaiseShields, RaiseShields }, 60);
            session.TimePassed(7f);
            session.RaiseShields();
            session.PlaybackFinished();

            // Its player holds Raise Shields too: the same window, to restore it.
            Assert.AreEqual(P0, session.Screen.Viewer);
            Assert.AreEqual(DecisionPanel.Shields, session.Screen.Panel);
            Assert.AreEqual(30f, session.Screen.ShieldsWindowTimeLeft);
            session.RaiseShields();
            session.PlaybackFinished();

            var screen = session.Screen;
            Assert.AreEqual(P1, screen.Viewer);
            Assert.AreEqual(DecisionPanel.Shields, screen.Panel);
            Assert.IsTrue(screen.CanRaiseShields);
            Assert.AreEqual(30f, screen.ShieldsWindowTimeLeft);
            Assert.AreEqual(2, screen.ShieldPrompt.Chain.Count);
            Assert.AreEqual("Player 1 restored Spy Satellite, so they take your Orion Planet unless you raise shields.",
                screen.ShieldPrompt.Status);
        }

        [Test]
        public void TimePassed_IsIgnoredWhileEventsPlay_AndOutsideAShieldsWindow()
        {
            var game = GameOnP0sSecondTurn(new[] { SpySatellite }, new[] { RaiseShields });
            var session = HotSeatSession.Start(game, openHands: true);
            var before = session.Screen;
            session.TimePassed(10f);
            Assert.AreSame(before, session.Screen);

            session.SelectCard(IdOf(session, SpySatellite));
            session.ChoosePlay(0);
            session.Confirm();
            Assert.IsNotEmpty(session.Screen.EventsToPlay);

            session.TimePassed(10f);
            Assert.IsEmpty(session.Screen.EventsToPlay.OfType<ActionAccepted>());
            session.PlaybackFinished();
            Assert.AreEqual(DecisionPanel.Shields, session.Screen.Panel);
            Assert.IsNull(session.Screen.ShieldsWindowTimeLeft);
        }

        [Test]
        public void InHotSeat_TheShieldsWindowOpensOnlyOnceTheHandoffScreenIsConfirmed()
        {
            var game = GameOnP0sSecondTurn(new[] { SpySatellite }, new[] { RaiseShields });
            GameAssert.Accepted(game, new PlaySpySatellite(P0, InHand(game, P0, SpySatellite).InstanceId, OrionOfP1(game)));
            var session = HotSeatSession.Start(game, turnTimerSeconds: 60);

            Assert.IsTrue(session.Screen.ShowsHandoffScreen);
            Assert.IsNull(session.Screen.ShieldsWindowTimeLeft);
            session.TimePassed(10f);
            Assert.IsTrue(session.Screen.ShowsHandoffScreen);

            session.ConfirmHandoff();
            session.PlaybackFinished();
            Assert.AreEqual(DecisionPanel.Shields, session.Screen.Panel);
            Assert.AreEqual(30f, session.Screen.ShieldsWindowTimeLeft, "The ten seconds of the Handoff Screen did not count.");
        }

        [Test]
        public void InHotSeat_APlayerWithoutRaiseShields_SeesTheHandoffScreenBeforeTheShieldsWindow()
        {
            var game = GameOnP0sSecondTurn(new[] { SpySatellite }, Nothing);
            GameAssert.Accepted(game, new PlaySpySatellite(P0, InHand(game, P0, SpySatellite).InstanceId, OrionOfP1(game)));
            var session = HotSeatSession.Start(game, turnTimerSeconds: 90);

            Assert.IsTrue(session.Screen.ShowsHandoffScreen);
            session.TimePassed(10f);
            Assert.IsTrue(session.Screen.ShowsHandoffScreen);

            session.ConfirmHandoff();
            session.PlaybackFinished();
            Assert.AreEqual(DecisionPanel.Shields, session.Screen.Panel);
            Assert.IsFalse(session.Screen.CanRaiseShields);
            Assert.AreEqual(45f, session.Screen.ShieldsWindowTimeLeft);
        }

        // --- AI Players ---

        [Test]
        public void AnAIPlayerWithoutRaiseShields_StillAnswersOnItsOwnStep()
        {
            var game = GameOnP0sSecondTurn(new[] { Bounty }, Nothing, Money5);
            var session = HotSeatSession.Start(game, seats: new[] { Human, AI });

            PlayBounty(session);
            session.PlaybackFinished();

            Assert.AreEqual(P1, session.Screen.WaitingOnAI);
            Assert.IsInstanceOf<ShieldDecision>(game.PendingDecision);
            Assert.IsTrue(session.Screen.AIStepDue);
            Assert.IsNull(session.Screen.ShieldsWindowTimeLeft);
            session.TimePassed(10f);
            Assert.IsInstanceOf<ShieldDecision>(game.PendingDecision);

            session.StepAI();
            Assert.IsNotEmpty(session.Screen.EventsToPlay.OfType<ActionAccepted>());
        }

        [Test]
        public void AnAIPlayerWithRaiseShieldsAndNothingToPay_IsNeverAsked_AndKeepsTheirRaiseShields()
        {
            var game = GameWhere(new[] { Bounty }, new[] { RaiseShields });
            GameAssert.Accepted(game, new EndTurn(P0));
            GameAssert.Accepted(game, new EndTurn(P1));
            var session = HotSeatSession.Start(game, seats: new[] { Human, AI });

            PlayBounty(session);
            var played = session.Screen.EventsToPlay;
            session.PlaybackFinished();

            Assert.IsEmpty(played.OfType<ShieldDecisionRequired>());
            Assert.IsEmpty(played.OfType<ShieldsRaised>());
            Assert.IsEmpty(played.OfType<PaymentMade>().Single().Cards);
            Assert.IsNull(session.Screen.WaitingOnAI);
            Assert.IsNull(game.PendingDecision);
            Assert.IsNotNull(InHand(game, P1, RaiseShields), "The AI Player's Raise Shields stays in their hand.");
        }

        [Test]
        public void AnAIPlayersSpySatellite_OnAHumanWithRaiseShields_OpensTheShieldsWindow()
        {
            var game = GameWhere(new[] { Orion, RaiseShields }, new[] { SpySatellite });
            GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, Orion).InstanceId, StarSystemId.Orion));
            GameAssert.Accepted(game, new EndTurn(P0));
            var orion = game.ViewFor(P1).Tables[P0].Single().Cards.Single().InstanceId;
            GameAssert.Accepted(game, new PlaySpySatellite(P1, InHand(game, P1, SpySatellite).InstanceId, orion));

            var session = HotSeatSession.Start(game, seats: new[] { Human, AI }, turnTimerSeconds: 120);

            Assert.AreEqual(P0, session.Screen.Viewer);
            Assert.AreEqual(DecisionPanel.Shields, session.Screen.Panel);
            Assert.AreEqual(60f, session.Screen.ShieldsWindowTimeLeft);
        }
    }
}
