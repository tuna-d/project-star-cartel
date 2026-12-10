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
            Assert.AreEqual(Crystals.ToTmp("Your Vault 5 Cr → 0 Cr"), summary.BeforeAfter);
            Assert.AreEqual(Crystals.ToTmp("Vex charged you 5 Cr (Bounty) · Vault empty, you paid 3 Cr and 2 Cr."), summary.Text);
            Assert.AreEqual(P1, summary.Actor);
            CollectionAssert.AreEquivalent(new[] { Money3, Money2 }, summary.Cards.Select(c => c.Definition));
            session.PlaybackFinished();
            StringAssert.Contains("paid Vex", session.Screen.MoveLog[summary.LogIndex]);
            CollectionAssert.IsEmpty(session.Screen.SummariesToPlay, "Played summaries are not offered again.");
        }

        [TestCase(false)]
        [TestCase(true)]
        public void PayingWithABankedActionCard_UsesItsCashValueInTheSummaryAndRecap(bool keepCash)
        {
            var game = GameWhere(new[] { OrbitalColony, Money2, Lyra }, new[] { Bounty });
            GameAssert.Accepted(game, new PlayToVault(P0, InHand(game, P0, OrbitalColony).InstanceId));
            if (keepCash)
                GameAssert.Accepted(game, new PlayToVault(P0, InHand(game, P0, Money2).InstanceId));
            var lyra = InHand(game, P0, Lyra).InstanceId;
            GameAssert.Accepted(game, new PlacePlanet(P0, lyra, StarSystemId.Lyra));
            GameAssert.Accepted(game, new EndTurn(P0));
            var session = HotSeatSession.Start(game, Names, seats: new[] { SeatKind.HumanPlayer, SeatKind.AIPlayer });
            UntilAdaIsAskedToPay(session);

            session.ClickCard(session.Screen.Vault.Single(c => c.Definition == OrbitalColony).InstanceId);
            session.ClickCard(lyra);
            session.Confirm();

            var payment = Crystals.ToTmp("you paid 4 Cr and gave Lyra");
            var summaryNote = keepCash ? "" : "Vault empty, ";
            Assert.AreEqual(Crystals.ToTmp("Vex charged you 5 Cr (Bounty) · ") + summaryNote + payment + ".",
                session.Screen.SummariesToPlay.Single().Text);
            for (var i = 0; i < 30; i++)
            {
                if (session.Screen.EventsToPlay.Count > 0) session.PlaybackFinished();
                else if (session.Screen.WaitingOnAI != null) session.StepAI();
                else break;
            }
            var recapNote = keepCash ? "" : ", emptying your Vault";
            Assert.AreEqual("Vex · Bounty → you · " + payment + recapNote,
                session.Screen.TurnRecap.Lines.Single(line => line.Contains("Bounty")));
        }

        [TestCase(ActionType.SpySatellite, "Your Andromeda 2/3 → 1/3 · Vex's 0/3 → 1/3")]
        [TestCase(ActionType.PlanetSwap, "Your Andromeda 2/3 → 1/3 · Your Draco 0/2 → 1/2")]
        [TestCase(ActionType.SystemInvasion, "Your Systems 1 → 0")]
        public void APlanetActionAgainstTheViewer_ShowsWhatChanged(ActionType action, string expected)
        {
            var actionCard = action == ActionType.SpySatellite ? SpySatellite
                : action == ActionType.PlanetSwap ? PlanetSwap : SystemInvasion;
            var planet = action == ActionType.SystemInvasion ? Draco : Andromeda;
            var system = action == ActionType.SystemInvasion ? StarSystemId.Draco : StarSystemId.Andromeda;
            var game = GameWhere(new[] { planet, planet }, new[] { actionCard, Draco });
            var first = InHand(game, P0, planet).InstanceId;
            GameAssert.Accepted(game, new PlacePlanet(P0, first, system));
            GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, planet).InstanceId, system));
            GameAssert.Accepted(game, new EndTurn(P0));

            var actionId = InHand(game, P1, actionCard).InstanceId;
            var given = InHand(game, P1, Draco).InstanceId;
            if (action == ActionType.PlanetSwap)
                GameAssert.Accepted(game, new PlacePlanet(P1, given, StarSystemId.Draco));
            Command play = action switch
            {
                ActionType.SpySatellite => new PlaySpySatellite(P1, actionId, first),
                ActionType.PlanetSwap => new PlayPlanetSwap(P1, actionId, given, first),
                _ => new PlaySystemInvasion(P1, actionId, first)
            };
            GameAssert.Accepted(game, play);
            var session = HotSeatSession.Start(game, Names, seats: new[] { SeatKind.HumanPlayer, SeatKind.AIPlayer });

            session.AcceptAction();

            Assert.AreEqual(expected, session.Screen.SummariesToPlay.Single().BeforeAfter);
        }

        /// <summary>Ada (P0) holds two Andromeda planets on her table; Vex (P1, an AI Player) holds the <paramref name="actionCard"/> and a Draco, on Vex's turn.</summary>
        private static HotSeatSession AdaWithPlanetsAgainstVexWithAnAction(CardDefinition actionCard)
        {
            var game = GameWhere(new[] { Andromeda, Andromeda }, new[] { actionCard, Draco });
            GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, Andromeda).InstanceId, StarSystemId.Andromeda));
            GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, Andromeda).InstanceId, StarSystemId.Andromeda));
            GameAssert.Accepted(game, new EndTurn(P0));
            GameAssert.Accepted(game, new PlacePlanet(P1, InHand(game, P1, Draco).InstanceId, StarSystemId.Draco));
            return HotSeatSession.Start(game, Names, seats: new[] { SeatKind.HumanPlayer, SeatKind.AIPlayer });
        }

        /// <summary>Lets Vex decide, finishing the playback of what it plays, until Ada is asked to let an action through.</summary>
        private static void UntilAdaIsAskedToLetItThrough(HotSeatSession session)
        {
            for (var i = 0; i < 20 && !session.Screen.CanAcceptAction; i++)
            {
                if (session.Screen.EventsToPlay.Count > 0) session.PlaybackFinished();
                else session.StepAI();
            }
            Assert.IsTrue(session.Screen.CanAcceptAction, "Vex was expected to play the action against Ada.");
            if (session.Screen.EventsToPlay.Count > 0) session.PlaybackFinished();
        }

        [Test]
        public void ASteal_LetThroughAfterTheAIPlayedIt_HasItsSummary()
        {
            var session = AdaWithPlanetsAgainstVexWithAnAction(SpySatellite);
            UntilAdaIsAskedToLetItThrough(session);

            session.AcceptAction();

            var summary = session.Screen.SummariesToPlay.Single();
            Assert.AreEqual(P1, summary.Actor);
            StringAssert.Contains("stole your", summary.Text);
        }

        [Test]
        public void ASteal_AgainstAViewerWhoSitsSecond_LetThroughAfterTheAIPlayedIt_HasItsSummary()
        {
            var game = GameWhere(new[] { SpySatellite, Draco }, new[] { Andromeda, Andromeda });
            GameAssert.Accepted(game, new EndTurn(P0));
            GameAssert.Accepted(game, new PlacePlanet(P1, InHand(game, P1, Andromeda).InstanceId, StarSystemId.Andromeda));
            GameAssert.Accepted(game, new PlacePlanet(P1, InHand(game, P1, Andromeda).InstanceId, StarSystemId.Andromeda));
            GameAssert.Accepted(game, new EndTurn(P1));
            var session = HotSeatSession.Start(game, new[] { "Vex", "Ada" }, seats: new[] { SeatKind.AIPlayer, SeatKind.HumanPlayer });
            UntilAdaIsAskedToLetItThrough(session);

            session.AcceptAction();

            var summary = session.Screen.SummariesToPlay.Single();
            Assert.AreEqual(P0, summary.Actor);
            StringAssert.Contains("stole your", summary.Text);
        }

        /// <summary>A hot-seat game of two Human Players: Ada (P0) holds two Andromeda Planets, Vex (P1) played the action card against the first on their turn, and Ada is at the screen to answer it.</summary>
        private static HotSeatSession HotSeatWhereVexPlayedAnActionAgainstAda(ActionType action)
        {
            var actionCard = action == ActionType.SpySatellite ? SpySatellite : PlanetSwap;
            var game = GameWhere(new[] { Andromeda, Andromeda }, new[] { actionCard, Draco });
            var first = InHand(game, P0, Andromeda).InstanceId;
            GameAssert.Accepted(game, new PlacePlanet(P0, first, StarSystemId.Andromeda));
            GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, Andromeda).InstanceId, StarSystemId.Andromeda));
            GameAssert.Accepted(game, new EndTurn(P0));
            var given = InHand(game, P1, Draco).InstanceId;
            GameAssert.Accepted(game, new PlacePlanet(P1, given, StarSystemId.Draco));
            var actionId = InHand(game, P1, actionCard).InstanceId;
            GameAssert.Accepted(game, action == ActionType.SpySatellite
                ? new PlaySpySatellite(P1, actionId, first)
                : (Command)new PlayPlanetSwap(P1, actionId, given, first));
            var session = HotSeatSession.Start(game, Names, seats: new[] { SeatKind.HumanPlayer, SeatKind.HumanPlayer });
            session.ConfirmHandoff();
            session.PlaybackFinished();
            Assert.IsTrue(session.Screen.CanAcceptAction, "Ada is asked whether to let the action through.");
            return session;
        }

        [TestCase(ActionType.SpySatellite, "stole your", "Your Andromeda 2/3 → 1/3 · Vex's 0/3 → 1/3")]
        [TestCase(ActionType.PlanetSwap, "swapped your", "Your Andromeda 2/3 → 1/3 · Your Draco 0/2 → 1/2")]
        public void InHotSeat_AnActionLetThrough_IsSummarisedOnTheVictimsScreenBeforeThePassing(ActionType action, string text, string beforeAfter)
        {
            var session = HotSeatWhereVexPlayedAnActionAgainstAda(action);

            session.AcceptAction();

            Assert.IsFalse(session.Screen.ShowsHandoffScreen, "Ada watches the action resolve before the screen is passed on.");
            Assert.AreEqual(P0, session.Screen.Viewer);
            var summary = session.Screen.SummariesToPlay.Single();
            Assert.AreEqual(P1, summary.Actor);
            StringAssert.Contains(text, summary.Text);
            Assert.AreEqual(beforeAfter, summary.BeforeAfter);

            session.PlaybackFinished();
            session.CloseActionSummary();

            Assert.IsTrue(session.Screen.ShowsHandoffScreen, "Once its summary is closed, the screen is passed on to Vex.");
            Assert.AreEqual(P1, session.Screen.Viewer);
        }

        /// <summary>
        /// The hot-seat bug of QA N-04: the session kept the screen only while the events played, and the screen offered the
        /// summary and reported the playback done in one go, so the Handoff Screen replaced it (and cleared the card) before
        /// anyone could read it. The screen now stays Ada's until she closes the summary.
        /// </summary>
        [TestCase(ActionType.SpySatellite)]
        [TestCase(ActionType.PlanetSwap)]
        public void InHotSeat_TheVictimKeepsTheScreenUntilTheSummaryIsClosed(ActionType action)
        {
            var session = HotSeatWhereVexPlayedAnActionAgainstAda(action);

            session.AcceptAction();
            Assert.IsTrue(session.Screen.HoldsForActionSummary, "The summary holds the screen from the moment it is offered.");

            session.PlaybackFinished();

            Assert.IsFalse(session.Screen.ShowsHandoffScreen, "The summary has not been closed yet.");
            Assert.AreEqual(P0, session.Screen.Viewer);
            Assert.IsTrue(session.Screen.HoldsForActionSummary);
            Assert.IsTrue(session.Screen.InputLocked, "Ada looks at the summary; nothing is hers to play, and Vex's decision is not hers.");
            Assert.AreEqual(DecisionPanel.None, session.Screen.Panel);
            CollectionAssert.IsEmpty(session.Screen.PlayOptions);
            session.ConfirmHandoff();
            session.EndTurn();
            session.TimePassed(60f);
            Assert.AreEqual(P0, session.Screen.Viewer, "Nothing but closing the summary passes the screen on.");

            session.CloseActionSummary();

            Assert.IsTrue(session.Screen.ShowsHandoffScreen);
            Assert.AreEqual(P1, session.Screen.Viewer);
            Assert.IsFalse(session.Screen.HoldsForActionSummary);
            session.ConfirmHandoff();
            Assert.IsFalse(session.Screen.ShowsHandoffScreen, "Vex takes the screen as usual.");
            session.PlaybackFinished();
            Assert.IsTrue(session.Screen.MoveLog.Any(line => line.Contains("Andromeda")), "Vex sees what happened.");
        }

        [Test]
        public void InHotSeat_CloseActionSummary_IsIgnoredWhileNoSummaryHoldsTheScreen()
        {
            var session = HotSeatWhereVexPlayedAnActionAgainstAda(ActionType.SpySatellite);

            session.CloseActionSummary();

            Assert.AreEqual(P0, session.Screen.Viewer);
            Assert.IsTrue(session.Screen.CanAcceptAction, "Ada is still asked.");
            Assert.IsFalse(session.Screen.HoldsForActionSummary);
        }

        [Test]
        public void InHotSeat_WithActionSummaryOff_TheScreenPassesOnAtOnce()
        {
            var session = HotSeatWhereVexPlayedAnActionAgainstAda(ActionType.SpySatellite);
            session.ActionSummaryOn = false;

            session.AcceptAction();
            session.PlaybackFinished();

            Assert.IsFalse(session.Screen.HoldsForActionSummary);
            Assert.IsTrue(session.Screen.ShowsHandoffScreen);
        }

        [Test]
        public void AgainstAnAIPlayer_TheSummaryDoesNotHoldTheScreen()
        {
            var session = AdaWithPlanetsAgainstVexWithAnAction(SpySatellite);
            UntilAdaIsAskedToLetItThrough(session);

            session.AcceptAction();
            session.PlaybackFinished();

            Assert.IsFalse(session.Screen.HoldsForActionSummary);
            Assert.IsFalse(session.Screen.InputLocked && session.Screen.WaitingOnAI == null);
        }

        [Test]
        public void AnActionSummary_ClosesWhenAPaymentOrAChoiceOpens()
        {
            var steal = AdaWithPlanetsAgainstVexWithAnAction(SpySatellite);
            UntilAdaIsAskedToLetItThrough(steal);
            Assert.AreEqual(DecisionPanel.Shields, steal.Screen.Panel);
            Assert.IsTrue(steal.Screen.ClosesActionSummary, "A choice (the Shields Window) is open.");
            steal.AcceptAction();
            Assert.IsNotEmpty(steal.Screen.SummariesToPlay);
            Assert.IsFalse(steal.Screen.ClosesActionSummary, "The summary of the steal itself is what shows.");

            var bounty = AdaWithMoneyAgainstVexWithABounty();
            UntilAdaIsAskedToPay(bounty);
            Assert.AreEqual(DecisionPanel.Payment, bounty.Screen.Panel);
            Assert.IsTrue(bounty.Screen.ClosesActionSummary, "A payment is open.");
            foreach (var vaultCard in bounty.Screen.Vault.ToArray()) bounty.ClickCard(vaultCard.InstanceId);
            bounty.Confirm();
            Assert.IsFalse(bounty.Screen.ClosesActionSummary, "Once paid, the summary of the payment shows.");
        }

        /// <summary>Plays out Vex's Bounty and pays it with the whole Vault.</summary>
        private static void AdaPaysTheBounty(HotSeatSession session)
        {
            UntilAdaIsAskedToPay(session);
            foreach (var vaultCard in session.Screen.Vault.ToArray()) session.ClickCard(vaultCard.InstanceId);
            session.Confirm();
        }

        [TestCase(false)]
        [TestCase(true)]
        public void WithActionSummaryOff_APaymentTheViewerMade_OnlyAppearsInTheMoveLog(bool tipsOn)
        {
            var session = AdaWithMoneyAgainstVexWithABounty();
            session.Tips = new TipBook { On = tipsOn };

            UntilAdaIsAskedToPay(session);
            session.ActionSummaryOn = false;
            foreach (var vaultCard in session.Screen.Vault.ToArray()) session.ClickCard(vaultCard.InstanceId);
            session.Confirm();

            CollectionAssert.IsEmpty(session.Screen.SummariesToPlay);
            session.PlaybackFinished();
            Assert.IsTrue(session.Screen.MoveLog.Any(line => line.Contains("paid Vex")));
        }

        [Test]
        public void WithTipsOff_APaymentTheViewerMade_HasItsSummary()
        {
            var session = AdaWithMoneyAgainstVexWithABounty();
            session.Tips = new TipBook { On = false };

            AdaPaysTheBounty(session);

            Assert.AreEqual(1, session.Screen.SummariesToPlay.Count);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void InATutorialGame_TheSummaryFollowsItsOwnSetting(bool actionSummaryOn)
        {
            var session = AdaWithMoneyAgainstVexWithABounty();
            session.IsTutorialGame = true;
            session.Tips = new TipBook { On = false };
            session.ActionSummaryOn = actionSummaryOn;

            AdaPaysTheBounty(session);

            Assert.AreEqual(actionSummaryOn ? 1 : 0, session.Screen.SummariesToPlay.Count);
        }
    }
}
