using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using StarCartel.AI;
using StarCartel.GameCore;

namespace StarCartel.Tests
{
    /// <summary>
    /// Policies play seeded games against each other through <see cref="Game"/>; see <see cref="Tournament"/>. The long
    /// tournaments are in the <see cref="Tournament.Category"/> category and run only when it is chosen; a small sample
    /// of seeds runs with the rest.
    /// </summary>
    public class TournamentTests
    {
        private const int SampleGameCount = 20;
        private const int LongGameCount = 1000;

        private static readonly Tournament.Contender RandomContender = new Tournament.Contender("Random", r => new RandomPolicy(r));

        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        public void RandomVsRandom_SampleOfSeeds_EveryGameEndsWithAResult(int playerCount)
        {
            EveryGameEndsWithAResult(Tournament.Play(RandomContender, RandomContender, playerCount, SampleGameCount));
        }

        [Explicit("Long tournament: run the Tournament category on purpose.")]
        [Category(Tournament.Category)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        public void RandomVsRandom_EveryGameEndsWithAResult(int playerCount)
        {
            EveryGameEndsWithAResult(Tournament.Play(RandomContender, RandomContender, playerCount, LongGameCount));
        }

        [Test]
        public void Play_RotatesTheFirstPolicyThroughEverySeat()
        {
            var firstSeats = new List<int>();
            var secondSeats = new HashSet<int>();
            var first = new Tournament.Contender("First", r => new SeatRecorder(new RandomPolicy(r), firstSeats));
            var second = new Tournament.Contender("Second", r => new SeatRecorder(new RandomPolicy(r), secondSeats));

            Tournament.Play(first, second, 3, 3);

            CollectionAssert.AreEquivalent(new[] { 0, 1, 2 }, firstSeats.Distinct());
            CollectionAssert.AreEquivalent(new[] { 0, 1, 2 }, secondSeats);
        }

        [Test]
        public void Play_IsTheSameForTheSameSeeds()
        {
            var once = Tournament.Play(RandomContender, RandomContender, 3, 10, firstSeed: 50);
            var again = Tournament.Play(RandomContender, RandomContender, 3, 10, firstSeed: 50);

            Assert.AreEqual(Results(once), Results(again));
        }

        [Test]
        public void Play_TimesEveryDecisionOfEachPolicy()
        {
            var report = Tournament.Play(RandomContender, RandomContender, 2, 5);

            foreach (var standing in new[] { report.First, report.Second })
            {
                Assert.Greater(standing.Decisions, 0);
                Assert.GreaterOrEqual(standing.MaxDecisionMs, standing.AverageDecisionMs);
                Assert.GreaterOrEqual(standing.AverageDecisionMs, 0);
            }
        }

        private static void EveryGameEndsWithAResult(Tournament.Report report)
        {
            TestContext.WriteLine(report);
            Assert.IsEmpty(report.Failures, string.Join("\n", report.Failures.Take(20)));
            Assert.AreEqual(report.Games, report.First.Wins + report.Second.Wins + report.TiedGames);
        }

        private static string Results(Tournament.Report report) =>
            $"{report.First.Wins}/{report.First.Ties} {report.Second.Wins}/{report.Second.Ties} {report.TiedGames}";

        /// <summary>Plays as <see cref="_policy"/>, noting the seat of every decision it makes.</summary>
        private sealed class SeatRecorder : IPolicy
        {
            private readonly IPolicy _policy;
            private readonly ICollection<int> _seats;

            public SeatRecorder(IPolicy policy, ICollection<int> seats)
            {
                _policy = policy;
                _seats = seats;
            }

            public AIDecision Decide(PlayerView view, LegalMoves moves)
            {
                _seats.Add(view.Viewer.Index);
                return _policy.Decide(view, moves);
            }
        }
    }
}
