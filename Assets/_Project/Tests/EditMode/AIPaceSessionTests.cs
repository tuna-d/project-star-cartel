using NUnit.Framework;
using StarCartel.AI;
using StarCartel.GameCore;
using StarCartel.Interaction;

namespace StarCartel.Tests
{
    /// <summary>
    /// The pace of an AI Player's turn in a <see cref="HotSeatSession"/>: the speed-up hint shows during AI turns only, and
    /// a decision with a single sensible option is not waited on, nor is any step while the speed-up key is held.
    /// </summary>
    public class AIPaceSessionTests
    {
        private static readonly string[] Names = { "Ada", "Vex" };

        private static HotSeatSession AIPlayersOnly(Difficulty difficulty)
        {
            var session = HotSeatSession.Start(2, 7UL, Names, seats: new[] { SeatKind.AIPlayer, SeatKind.AIPlayer },
                difficulties: new[] { difficulty, difficulty });
            session.PlaybackFinished();
            return session;
        }

        private static HotSeatSession HumanThenAI()
        {
            var session = HotSeatSession.Start(2, 7UL, Names, seats: new[] { SeatKind.HumanPlayer, SeatKind.AIPlayer },
                difficulties: new[] { Difficulty.Easy, Difficulty.Easy });
            session.PlaybackFinished();
            return session;
        }

        [Test]
        public void TheSpeedUpHint_IsHiddenOnAHumanPlayersTurn()
        {
            var session = HumanThenAI();

            Assert.IsNull(session.Screen.WaitingOnAI);
            Assert.IsFalse(session.Screen.ShowsSpeedUpHint);
        }

        [Test]
        public void TheSpeedUpHint_ShowsWhileAnAIPlayerIsOnTheMove()
        {
            var session = HumanThenAI();
            session.EndTurn();

            Assert.IsTrue(session.Screen.ShowsSpeedUpHint, "the human's events still play, and the AI Player is next");
            session.PlaybackFinished();
            Assert.IsTrue(session.Screen.AIStepDue);
            Assert.IsTrue(session.Screen.ShowsSpeedUpHint);
        }

        [Test]
        public void TheSpeedUpHint_GoesWhenTheAIPlayerHandsTheTurnBackToAHuman()
        {
            var session = HumanThenAI();
            session.EndTurn();
            session.PlaybackFinished();

            for (var step = 0; step < 80 && session.Screen.WaitingOnAI != null; step++)
            {
                if (session.Screen.AIStepDue) session.StepAI();
                else session.PlaybackFinished();
            }

            Assert.IsNull(session.Screen.WaitingOnAI);
            Assert.IsFalse(session.Screen.ShowsSpeedUpHint);
        }

        [Test]
        public void TheSpeedUpHint_IsHiddenOnTheWinnerScreen()
        {
            var session = AIPlayersOnly(Difficulty.Easy);
            for (var step = 0; step < 4000 && session.Screen.WinnerScreen == null; step++)
            {
                if (session.Screen.AIStepDue) session.StepAI();
                else session.PlaybackFinished();
            }

            Assert.IsNotNull(session.Screen.WinnerScreen, "the game ends");
            Assert.IsFalse(session.Screen.ShowsSpeedUpHint);
        }

        [Test]
        public void SomeAIDecisionsAreInstant_AndOthersAreNot()
        {
            var session = AIPlayersOnly(Difficulty.Easy);
            var instant = 0;
            var paced = 0;

            for (var step = 0; step < 4000 && session.Screen.WinnerScreen == null; step++)
            {
                if (session.Screen.AIStepDue)
                {
                    if (session.Screen.AIStepInstant) instant++; else paced++;
                    session.StepAI();
                }
                else
                {
                    Assert.IsFalse(session.Screen.AIStepInstant, "nothing is due while events play");
                    session.PlaybackFinished();
                }
            }

            Assert.Greater(instant, 0, "a forced decision, such as ending a turn with nothing to play, is instant");
            Assert.Greater(paced, 0, "a decision among several moves keeps the step delay");
        }

        [Test]
        public void ADecisionThatNeedsASearch_IsNeverInstant()
        {
            var session = AIPlayersOnly(Difficulty.Hard);
            var searched = 0;

            for (var step = 0; step < 4000 && session.Screen.WinnerScreen == null; step++)
            {
                if (session.Screen.AIStepDue)
                {
                    var before = session.Screen.AIStepInstant;
                    if (session.BeginAIThinking())
                    {
                        searched++;
                        Assert.IsFalse(before, "several moves to search");
                        Assert.IsFalse(session.Screen.AIStepInstant);
                    }
                    session.StepAI();
                }
                else session.PlaybackFinished();
            }

            Assert.Greater(searched, 0);
        }

        [Test]
        public void ADecisionWaitingOnAHumanPlayer_IsNotInstant()
        {
            var session = HumanThenAI();

            Assert.IsFalse(session.Screen.AIStepInstant);
        }

        // --- holding the speed-up key ---

        /// <summary>A session whose next AI step is due and takes a real choice, so it keeps the pause (see <see cref="SomeAIDecisionsAreInstant_AndOthersAreNot"/>).</summary>
        private static HotSeatSession WithAPacedStepDue()
        {
            var session = AIPlayersOnly(Difficulty.Easy);
            for (var step = 0; step < 4000 && session.Screen.WinnerScreen == null; step++)
            {
                if (session.Screen.AIStepDue)
                {
                    if (!session.Screen.AIStepInstant) return session;
                    session.StepAI();
                }
                else session.PlaybackFinished();
            }
            Assert.Fail("no paced AI step came up");
            return session;
        }

        [Test]
        public void HoldingTheSpeedUpKey_RunsADueAIStepAtOnce()
        {
            var session = WithAPacedStepDue();
            Assert.IsFalse(session.Screen.AIStepInstant, "the pause applies before the key is held");

            session.SetSpeedUpHeld(true);

            Assert.IsTrue(session.Screen.AIStepDue);
            Assert.IsTrue(session.Screen.AIStepInstant);
        }

        [Test]
        public void LettingGoOfTheSpeedUpKey_BringsTheAIPauseBackAtOnce()
        {
            var session = WithAPacedStepDue();
            session.SetSpeedUpHeld(true);

            session.SetSpeedUpHeld(false);

            Assert.IsTrue(session.Screen.AIStepDue);
            Assert.IsFalse(session.Screen.AIStepInstant);
        }

        [Test]
        public void HoldingTheSpeedUpKey_KeepsEveryAIStepOfATurnInstant_AndTheEventsFast()
        {
            var session = AIPlayersOnly(Difficulty.Easy);
            session.SetSpeedUpHeld(true);
            var steps = 0;

            for (var step = 0; step < 4000 && session.Screen.WinnerScreen == null; step++)
            {
                if (session.Screen.AIStepDue)
                {
                    Assert.IsTrue(session.Screen.AIStepInstant, "step " + step);
                    session.StepAI();
                    steps++;
                    if (session.Screen.EventsToPlay.Count > 0)
                    {
                        // The move that wins the game plays at normal speed, whatever the key does.
                        var winning = session.Screen.View.Outcome?.Ending == GameEnding.ThreeCompleteSystems;
                        Assert.AreEqual(winning ? PlaybackSpeed.Normal : PlaybackSpeed.Fast, session.Screen.Playback, "step " + step);
                    }
                }
                else session.PlaybackFinished();
            }

            Assert.Greater(steps, 10);
        }

        [Test]
        public void HoldingTheSpeedUpKey_WaitsForNoOneWhenNoStepIsDue()
        {
            var session = HumanThenAI();

            session.SetSpeedUpHeld(true);

            Assert.IsFalse(session.Screen.AIStepDue);
            Assert.IsFalse(session.Screen.AIStepInstant);
        }
    }
}
