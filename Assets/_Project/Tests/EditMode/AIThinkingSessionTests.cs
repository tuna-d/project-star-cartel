using NUnit.Framework;
using StarCartel.AI;
using StarCartel.Interaction;

namespace StarCartel.Tests
{
    /// <summary>
    /// The "thinking" state of a <see cref="HotSeatSession"/>: before an AI Player's decision that takes a real search the
    /// Unity layer sends "begin AI thinking", the screen says they are thinking, and the "step AI" intent comes a frame later.
    /// </summary>
    public class AIThinkingSessionTests
    {
        private static readonly string[] Names = { "Ada", "Vex" };

        private static HotSeatSession AIPlayersOnly(Difficulty difficulty)
        {
            var session = HotSeatSession.Start(2, 7UL, Names, seats: new[] { SeatKind.AIPlayer, SeatKind.AIPlayer },
                difficulties: new[] { difficulty, difficulty });
            session.PlaybackFinished();
            return session;
        }

        [Test]
        public void BeforeAnyThinking_TheStatusLineSaysWaiting()
        {
            var session = AIPlayersOnly(Difficulty.Hard);

            Assert.IsFalse(session.Screen.AIThinking);
            Assert.AreEqual("Waiting for Ada...", session.Screen.Prompt);
        }

        [Test]
        public void BeginAIThinking_BeforeASearch_ShowsWhoIsThinking_AndKeepsTheStepDue()
        {
            var session = AIPlayersOnly(Difficulty.Hard);

            var thinking = session.BeginAIThinking();

            Assert.IsTrue(thinking, "The first decision of a game has many options to search.");
            Assert.IsTrue(session.Screen.AIThinking);
            Assert.AreEqual("Ada is thinking…", session.Screen.Prompt);
            Assert.IsTrue(session.Screen.AIStepDue);
        }

        [Test]
        public void StepAI_EndsTheThinking()
        {
            var session = AIPlayersOnly(Difficulty.Hard);
            session.BeginAIThinking();

            session.StepAI();

            Assert.IsFalse(session.Screen.AIThinking);
            StringAssert.DoesNotContain("thinking", session.Screen.Prompt);
        }

        [Test]
        public void ForAnAIPlayerWhoDoesNotSearch_NoThinkingIsShown()
        {
            foreach (var difficulty in new[] { Difficulty.Easy, Difficulty.Normal })
            {
                var session = AIPlayersOnly(difficulty);
                var before = session.Screen;

                Assert.IsFalse(session.BeginAIThinking(), difficulty.ToString());

                Assert.AreSame(before, session.Screen);
            }
        }

        [Test]
        public void WhenNoStepIsDue_BeginAIThinking_IsIgnored()
        {
            var session = HotSeatSession.Start(2, 7UL, Names, seats: new[] { SeatKind.HumanPlayer, SeatKind.AIPlayer },
                difficulties: new[] { Difficulty.Hard, Difficulty.Hard });

            Assert.IsFalse(session.BeginAIThinking(), "The deal is still playing.");
            session.PlaybackFinished();
            Assert.IsFalse(session.BeginAIThinking(), "A Human Player decides.");

            Assert.IsFalse(session.Screen.AIThinking);
        }

        [Test]
        public void DecisionsWithASingleOption_ShowNoThinking_AndTheOthersDo()
        {
            var session = AIPlayersOnly(Difficulty.Hard);
            var searched = 0;
            var instant = 0;

            for (var step = 0; step < 60 && session.Screen.WinnerScreen == null; step++)
            {
                if (session.Screen.AIStepDue)
                {
                    var thinking = session.BeginAIThinking();
                    Assert.AreEqual(thinking, session.Screen.AIThinking);
                    StringAssert.Contains(thinking ? "is thinking" : "Waiting for", session.Screen.Prompt);
                    if (thinking) searched++; else instant++;
                    session.StepAI();
                }
                else session.PlaybackFinished();
            }

            Assert.Greater(searched, 0);
            Assert.Greater(instant, 0, "Some decisions have a single option and need no search.");
        }
    }
}
