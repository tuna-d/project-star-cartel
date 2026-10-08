using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using StarCartel.AI;
using StarCartel.GameCore;
using StarCartel.Interaction;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    /// <summary>
    /// The developer tools for watching AI Players in the <see cref="HotSeatSession"/>: the Spectator View of a game with
    /// no Human Player, the AI reasoning each decision exposes, and scenarios started with AI seats.
    /// </summary>
    public class SpectatorSessionTests
    {
        private const SeatKind Human = SeatKind.HumanPlayer;
        private const SeatKind AI = SeatKind.AIPlayer;

        /// <summary>Guards against a stuck session; far more intents than any real game takes.</summary>
        private const int IntentCap = 50000;

        private static HotSeatSession AIPlayersOnly(int playerCount, ulong seed) =>
            HotSeatSession.Start(playerCount, seed, seats: Enumerable.Repeat(AI, playerCount).ToArray());

        [Test]
        public void WithNoHumanPlayer_TheScreenShowsTheSpectatorView_EveryHandOpen_AndNeverTheHandoffScreen()
        {
            var session = AIPlayersOnly(3, 4UL);
            var screens = 0;

            while (session.Screen.WinnerScreen == null)
            {
                Assert.Less(++screens, IntentCap, "The game should finish.");
                var screen = session.Screen;
                var view = screen.View;
                Assert.IsFalse(screen.ShowsHandoffScreen);
                Assert.IsTrue(screen.IsSpectatorView);
                Assert.IsNotNull(view);
                Assert.AreEqual(view.ActivePlayer, screen.Viewer, "The Spectator View follows the player whose turn it is.");
                Assert.AreEqual(3, screen.Hands.Count);
                CollectionAssert.AreEqual(view.Hand, screen.Hands[screen.Viewer]);
                foreach (var opponent in view.OpponentHandSizes)
                    Assert.AreEqual(opponent.Value, screen.Hands[opponent.Key].Count, $"{opponent.Key}'s hand should be open.");
                foreach (var drawn in screen.EventsToPlay.OfType<CardsDrawn>())
                    Assert.IsNotNull(drawn.Cards, "Every card drawn is shown.");
                foreach (var dealt in screen.EventsToPlay.OfType<CardsDealt>())
                    Assert.IsNotNull(dealt.Cards, "Every card dealt is shown.");

                if (screen.AIStepDue) session.StepAI();
                else session.PlaybackFinished();
                Assert.IsNull(session.Screen.Rejection);
            }

            Assert.IsTrue(session.Screen.IsSpectatorView);
            Assert.IsFalse(session.Screen.ShowsHandoffScreen);
        }

        [Test]
        public void WithAHumanPlayer_ThereIsNoSpectatorView_AndOtherHandsStayHidden()
        {
            var session = HotSeatSession.Start(2, 7UL, seats: new[] { Human, AI });

            Assert.IsFalse(session.Screen.IsSpectatorView);
            Assert.IsNull(session.Screen.Hands);
        }

        [Test]
        public void WithOpenHandsAndHumanPlayers_ThereIsNoSpectatorView()
        {
            var session = HotSeatSession.Start(2, 7UL, openHands: true);

            Assert.IsFalse(session.Screen.IsSpectatorView);
            Assert.IsNull(session.Screen.Hands);
        }

        [Test]
        public void EachAIDecision_IsExposedWithWhoDecided_TheChosenMove_AndItsCandidatesScored()
        {
            var session = AIPlayersOnly(2, 7UL);
            var decisions = new List<AIReasoning>();
            session.AIDecided += decisions.Add;
            session.PlaybackFinished();

            for (var step = 0; step < 20 && session.Screen.WinnerScreen == null; step++)
            {
                var player = session.Screen.WaitingOnAI;
                var before = decisions.Count;
                session.StepAI();

                Assert.AreEqual(before + 1, decisions.Count, "Each AI step makes one decision.");
                var reasoning = decisions[decisions.Count - 1];
                Assert.AreEqual(player, reasoning.Player);
                Assert.AreEqual(Difficulty.Normal, reasoning.Difficulty);
                Assert.IsNotEmpty(reasoning.Candidates);
                Assert.LessOrEqual(reasoning.Candidates.Count, NormalPolicy.CandidateCount);
                Assert.AreSame(reasoning.Chosen, reasoning.Candidates[0].Command, "The chosen move is listed first.");
                var scores = reasoning.Candidates.Select(c => c.Score).ToList();
                CollectionAssert.AreEqual(scores.OrderByDescending(s => s).ToList(), scores, "Normal lists its moves best first.");
                session.PlaybackFinished();
            }
        }

        [Test]
        public void EachAIDecision_ReportsThePolicyAndHowLongItTook()
        {
            var session = AIPlayersOnly(2, 7UL);
            var timings = new List<AIDecisionTiming>();
            session.AIDecisionTimed += timings.Add;
            session.PlaybackFinished();

            session.StepAI();

            Assert.AreEqual(1, timings.Count);
            Assert.AreEqual("NormalPolicy", timings[0].Policy);
            Assert.GreaterOrEqual(timings[0].Milliseconds, 0.0);
            StringAssert.StartsWith("[AI timing] policy=NormalPolicy ms=", timings[0].ToString());
        }

        [Test]
        public void NoDecisionIsExposed_WhenTheAIStepIsIgnored()
        {
            var session = AIPlayersOnly(2, 7UL);
            var decisions = new List<AIReasoning>();
            session.AIDecided += decisions.Add;

            // The deal is still playing, so no step is due.
            session.StepAI();

            Assert.IsEmpty(decisions);
        }

        [Test]
        public void TheReasoning_ReadsAsWhoDecided_TheChosenMove_AndTheBestFewCandidatesWithScores()
        {
            var session = HotSeatSession.Start(Scenarios.Find(Scenarios.OneMoveFromWinning), new[] { "Vex", "Ada" },
                seats: new[] { AI, Human });
            AIReasoning reasoning = null;
            session.AIDecided += r => reasoning = r;

            session.StepAI();

            var lines = reasoning.Describe().Split('\n');
            Assert.AreEqual("Vex (Normal) decided: place a Draco Planet in Draco", lines[0]);
            Assert.AreEqual(reasoning.Candidates.Count + 1, lines.Length, "One line per candidate under the decision.");
            StringAssert.StartsWith("  1. place a Draco Planet in Draco: ", lines[1]);
            StringAssert.EndsWith($": {reasoning.Candidates[0].Score:0.##} (chosen)", lines[1]);
            for (var i = 1; i < reasoning.Candidates.Count; i++)
                StringAssert.EndsWith($": {reasoning.Candidates[i].Score:0.##}", lines[i + 1]);
        }

        [Test]
        public void TheReasoning_ListsCandidatesBestFirst_MarkingTheChosenOne_EvenWhenEasyChoosesAnother()
        {
            var session = AIPlayersOnlyAt(Difficulty.Easy, 2, 3UL);
            var decisions = new List<AIReasoning>();
            session.AIDecided += decisions.Add;

            for (var step = 0; step < 400 && session.Screen.WinnerScreen == null; step++)
            {
                if (session.Screen.AIStepDue) session.StepAI();
                else session.PlaybackFinished();
            }

            var notBest = decisions.FirstOrDefault(d => d.Candidates.Any(c => c.Score > d.Candidates[0].Score));
            Assert.IsNotNull(notBest, "Easy should sometimes choose a move other than its best.");
            var lines = notBest.Describe().Split('\n').Skip(1).ToList();
            var scores = notBest.Candidates.Select(c => c.Score).OrderByDescending(s => s).ToList();
            for (var i = 0; i < lines.Count; i++) StringAssert.StartsWith($"  {i + 1}. ", lines[i]);
            for (var i = 0; i < lines.Count; i++) StringAssert.Contains($": {scores[i]:0.##}", lines[i]);
            Assert.AreEqual(1, lines.Count(l => l.EndsWith(" (chosen)")));
            Assert.IsFalse(lines[0].EndsWith(" (chosen)"), "The best move is listed first, though Easy chose another.");
        }

        private static HotSeatSession AIPlayersOnlyAt(Difficulty difficulty, int playerCount, ulong seed) =>
            HotSeatSession.Start(playerCount, seed, seats: Enumerable.Repeat(AI, playerCount).ToArray(),
                difficulties: Enumerable.Repeat(difficulty, playerCount).ToArray());

        [Test]
        public void AScenario_StartedWithAnAIPlayerToMove_LeavesItToTheAIPlayer_WhoReachesWhatItPromises()
        {
            // "One move from winning": placing the second Draco Planet wins; an AI Player in that seat takes the win.
            var session = new GameSetup(Scenarios.Find(Scenarios.OneMoveFromWinning), seats: new[] { AI, Human }).Start(7UL);

            var screen = session.Screen;
            Assert.AreEqual(P0, screen.WaitingOnAI);
            Assert.IsTrue(screen.AIStepDue);
            Assert.AreEqual(P1, screen.Viewer, "The Human Player watches the AI Player's turn.");
            Assert.AreEqual(2, screen.View.Tables[P0].Count(g => g.IsComplete));
            Assert.AreEqual(1, screen.View.Tables[P0].Single(g => g.System == StarSystemId.Draco).Cards.Count);

            session.StepAI();
            session.PlaybackFinished();

            CollectionAssert.AreEqual(new[] { P0 }, session.Screen.WinnerScreen.Winners);
            Assert.AreEqual(3, session.Screen.WinnerScreen.CompleteSystems[P0].Count);
        }

        [Test]
        public void AScenario_StartedWithAIPlayersOnly_OpensOnItsSituationInTheSpectatorView()
        {
            var setup = new GameSetup(Scenarios.Find(Scenarios.ShieldChainReady), aiPlayersOnly: true);
            var session = setup.Start(7UL);

            var screen = session.Screen;
            Assert.IsTrue(screen.IsSpectatorView);
            Assert.AreEqual(P0, screen.Viewer);
            Assert.AreEqual(P0, screen.WaitingOnAI);
            Assert.AreEqual(3, screen.View.Tax(P0, StarSystemId.Draco));
            Assert.AreEqual(8, screen.View.VaultValue(P1));
            Assert.AreEqual(6, screen.View.VaultValue(P2));
            Assert.AreEqual(2, screen.Hands[P1].Count(c => c.Definition.ActionType == ActionType.RaiseShields),
                "Player 2's two Raise Shields are open to see.");
        }
    }
}
