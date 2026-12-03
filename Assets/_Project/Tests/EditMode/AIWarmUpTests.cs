using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using StarCartel.AI;
using StarCartel.GameCore;

namespace StarCartel.Tests
{
    /// <summary>
    /// The AI warm-up: hidden decisions run when a game starts so the first real decisions do not pay the JIT cost. It
    /// plays a game of its own and never touches the real game's state or random streams.
    /// </summary>
    public class AIWarmUpTests
    {
        /// <summary>The commands an AI Player of <paramref name="difficulty"/> plays in a seeded 3-player game, for <paramref name="decisions"/> decisions.</summary>
        private static List<string> Play(Difficulty difficulty, ulong seed, int decisions)
        {
            var game = Game.Create(3, seed);
            var policies = Enumerable.Range(0, 3).Select(seat => Difficulties.PolicyFor(difficulty, new Pcg32(seed, 100UL + (ulong)seat))).ToArray();
            var played = new List<string>();
            for (var i = 0; i < decisions && game.Outcome == null; i++)
            {
                var moves = game.LegalMoves();
                var decision = policies[moves.Player.Value.Index].Decide(game.ViewFor(moves.Player.Value), moves);
                played.Add(decision.Command.ToString());
                game.Execute(decision.Command);
            }
            return played;
        }

        [Test]
        public void Run_MakesDecisionsForEveryDifficultyAskedFor()
        {
            Assert.Greater(AIWarmUp.Run(new[] { Difficulty.Easy }), 0);
            Assert.Greater(AIWarmUp.Run(new[] { Difficulty.Normal }), 0);
            Assert.Greater(AIWarmUp.Run(new[] { Difficulty.Hard }), 0);
        }

        [Test]
        public void Run_WithNoAIPlayer_DecidesNothing()
        {
            Assert.AreEqual(0, AIWarmUp.Run(new Difficulty[0]));
        }

        [Test]
        public void Run_WarmsEachDifficultyOnceEvenWhenSeveralSeatsShareIt()
        {
            var once = AIWarmUp.Run(new[] { Difficulty.Normal });

            Assert.AreEqual(once, AIWarmUp.Run(new[] { Difficulty.Normal, Difficulty.Normal, Difficulty.Normal }));
        }

        [TestCase(Difficulty.Easy)]
        [TestCase(Difficulty.Normal)]
        [TestCase(Difficulty.Hard)]
        public void Run_LeavesALaterGameOfTheSameSeedUnchanged(Difficulty difficulty)
        {
            var before = Play(difficulty, 11UL, 30);

            AIWarmUp.Run(new[] { Difficulty.Easy, Difficulty.Normal, Difficulty.Hard });
            var after = Play(difficulty, 11UL, 30);

            Assert.IsNotEmpty(before);
            CollectionAssert.AreEqual(before, after, "The warm-up must not change what a real game decides or shuffles.");
        }
    }
}
