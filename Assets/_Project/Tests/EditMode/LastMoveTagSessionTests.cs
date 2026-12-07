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

        /// <summary>Ada (P0) has two Andromeda Planets on her table; Vex (P1, an AI Player) holds a Planet Swap and a Draco Planet, and plays the swap first.</summary>
        private static HotSeatSession AdaWithPlanetsAgainstVexWhoSwaps()
        {
            var game = GameWhere(new[] { Andromeda, Andromeda }, new[] { PlanetSwap, Draco });
            GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, Andromeda).InstanceId, StarSystemId.Andromeda));
            GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, Andromeda).InstanceId, StarSystemId.Andromeda));
            GameAssert.Accepted(game, new EndTurn(P0));
            var session = HotSeatSession.Start(game, Names, seats: new[] { SeatKind.HumanPlayer, SeatKind.AIPlayer });
            session.Tutorial = new TutorialScript(new[] { new TutorialStep("Anything.", _ => true) }, new System.Func<LegalMoves, Command>[]
            {
                moves => moves.Commands.OfType<PlacePlanet>().First(),
                moves => moves.Commands.OfType<PlayPlanetSwap>().First(),
            });
            return session;
        }

        [Test]
        public void ASwapTag_KeepsItsTarget_UntilVexsNextTurnStarts()
        {
            var session = AdaWithPlanetsAgainstVexWhoSwaps();
            var log = new System.Text.StringBuilder();
            for (var i = 0; i < 40 && !(session.Screen.CanAcceptAction); i++)
            {
                if (session.Screen.EventsToPlay.Count > 0) session.PlaybackFinished();
                else session.StepAI();
                log.AppendLine($"{i}: {VexsTag(session) ?? "-"}");
            }
            Assert.IsTrue(session.Screen.CanAcceptAction, "Vex was expected to play the Planet Swap. " + log);
            if (session.Screen.EventsToPlay.Count > 0) session.PlaybackFinished();
            Assert.AreEqual("PLANET SWAP → YOU", VexsTag(session));

            session.AcceptAction();
            log.AppendLine("accepted: " + (VexsTag(session) ?? "-"));
            session.PlaybackFinished();
            log.AppendLine("answered: " + (VexsTag(session) ?? "-"));

            for (var i = 0; i < 40 && (session.Screen.WaitingOnAI != null || session.Screen.EventsToPlay.Count > 0); i++)
            {
                if (session.Screen.EventsToPlay.Count > 0) session.PlaybackFinished();
                else session.StepAI();
                log.AppendLine($"after {i}: {VexsTag(session) ?? "-"} ({string.Join(",", session.Screen.EventsToPlay.Select(e => e.GetType().Name))})");
            }

            Assert.AreEqual("PLANET SWAP → YOU", VexsTag(session), log.ToString());
        }

        [Test]
        public void InHotSeat_ASwapTag_KeepsItsTarget_ThroughTheAnswerAndTheNextTurnStart()
        {
            var game = GameWhere(new[] { Andromeda, Andromeda }, new[] { PlanetSwap, Draco });
            GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, Andromeda).InstanceId, StarSystemId.Andromeda));
            GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, Andromeda).InstanceId, StarSystemId.Andromeda));
            GameAssert.Accepted(game, new EndTurn(P0));
            GameAssert.Accepted(game, new PlacePlanet(P1, InHand(game, P1, Draco).InstanceId, StarSystemId.Draco));
            var session = HotSeatSession.Start(game, Names, seats: new[] { SeatKind.HumanPlayer, SeatKind.HumanPlayer });
            var log = new System.Text.StringBuilder();
            string AdasViewOfVex() => session.Screen.Opponents.Single(o => o.Player == P1).LastMoveTag ?? "-";

            session.ConfirmHandoff();
            session.PlaybackFinished();
            session.SelectCard(session.Screen.View.Hand.First(c => c.Definition == PlanetSwap).InstanceId);
            session.ChoosePlay(session.Screen.PlayOptions.Select(o => o.Label).ToList().IndexOf("Swap Planets"));
            session.ClickCard(session.Screen.View.Tables[P0].SelectMany(g => g.Cards).First().InstanceId);
            session.ClickCard(session.Screen.HighlightedCards.Single());
            Assert.IsTrue(session.Screen.CanConfirm, "Vex can confirm the swap.");
            session.Confirm();
            Assert.IsTrue(session.Screen.ShowsHandoffScreen, $"The screen goes to Ada, who is asked: viewer {session.Screen.Viewer}, prompt {session.Screen.Prompt}, events {string.Join(",", session.Screen.EventsToPlay.Select(e => e.GetType().Name))}, rejection {session.Screen.Rejection}");
            session.ConfirmHandoff();
            session.PlaybackFinished();
            Assert.IsTrue(session.Screen.CanAcceptAction);
            log.AppendLine("asked: " + AdasViewOfVex());

            session.AcceptAction();
            session.PlaybackFinished();
            log.AppendLine("answered: " + (session.Screen.ShowsHandoffScreen ? "handoff" : AdasViewOfVex()));
            session.ConfirmHandoff();
            session.PlaybackFinished();
            session.EndTurn();
            session.ConfirmHandoff();
            log.AppendLine("Ada's turn, playing: " + AdasViewOfVex());
            session.PlaybackFinished();
            log.AppendLine("Ada's turn, played: " + AdasViewOfVex());

            Assert.AreEqual("PLANET SWAP → YOU", AdasViewOfVex(), log.ToString());
        }

        [Test]
        public void ThePodOfAPlayerWhoHasNotMoved_HasNoTag()
        {
            var session = AdaWithMoneyAgainstVexWithABounty();

            Assert.IsNull(VexsTag(session));
        }
    }
}
