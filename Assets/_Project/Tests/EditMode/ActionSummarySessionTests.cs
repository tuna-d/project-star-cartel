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

        [TestCase(false, "Vault empty, ")]
        [TestCase(true, "")]
        public void PayingWithABankedActionCard_UsesItsCashValueInTheSummaryAndRecap(bool keepCash, string vaultNote)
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

            var payment = Crystals.ToTmp(vaultNote + "you paid 4 Cr and gave Lyra");
            Assert.AreEqual(Crystals.ToTmp("Vex charged you 5 Cr (Bounty) · ") + payment + ".",
                session.Screen.SummariesToPlay.Single().Text);
            for (var i = 0; i < 30; i++)
            {
                if (session.Screen.EventsToPlay.Count > 0) session.PlaybackFinished();
                else if (session.Screen.WaitingOnAI != null) session.StepAI();
                else break;
            }
            Assert.AreEqual("Vex · Bounty → you · " + payment,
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
