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

        /// <summary>How long a Normal or Easy decision may take on a PC.</summary>
        private const double DecisionBudgetMs = 5;

        /// <summary>How long a Hard decision may take on a PC.</summary>
        private const double HardDecisionBudgetMs = 1000;

        /// <summary>
        /// Hard's tournament against Normal is shorter than the others, as every Hard decision plays out many possible
        /// games. Over 1000 games Hard won 61% of them; over these, the first of them, 65%.
        /// </summary>
        private const int HardGameCount = 200;

        /// <summary>Hard's games in the regular run: enough to time its decisions, too few to measure its strength.</summary>
        private const int HardSampleGameCount = 2;

        /// <summary>Hard's tournament takes about a quarter of an hour, far beyond the test runner's usual time limit.</summary>
        private const int HardTournamentTimeoutMs = 60 * 60 * 1000;

        private static readonly Tournament.Contender RandomContender = new Tournament.Contender("Random", r => new RandomPolicy(r));
        private static readonly Tournament.Contender NormalContender = new Tournament.Contender("Normal", r => new NormalPolicy());
        private static readonly Tournament.Contender EasyContender = new Tournament.Contender("Easy", r => new EasyPolicy(r));
        private static readonly Tournament.Contender HardContender = new Tournament.Contender("Hard", r => new HardPolicy(r));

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
        public void NormalVsRandom_SampleOfTwoPlayerGames_NormalWinsMostAndDecidesInTime()
        {
            var report = Tournament.Play(NormalContender, RandomContender, 2, SampleGameCount);

            EveryGameEndsWithAResult(report);
            Assert.GreaterOrEqual(report.First.Wins, SampleGameCount * 8 / 10);
            DecidesInTime(report.First);
        }

        [Explicit("Long tournament: run the Tournament category on purpose.")]
        [Category(Tournament.Category)]
        [Test]
        public void NormalVsRandom_TwoPlayers_NormalWinsAtLeastNineGamesInTen()
        {
            var report = Tournament.Play(NormalContender, RandomContender, 2, LongGameCount);

            EveryGameEndsWithAResult(report);
            Assert.GreaterOrEqual(report.First.Wins, LongGameCount * 9 / 10);
            DecidesInTime(report.First);
        }

        /// <summary>
        /// Normal in one seat against the Random policy in all the others wins clearly more than its 1/n share of the
        /// games: at least <paramref name="minimumShare"/>, set from measurement (98%, 94% and 88% of 1000 games for 3,
        /// 4 and 5 players).
        /// </summary>
        [Explicit("Long tournament: run the Tournament category on purpose.")]
        [Category(Tournament.Category)]
        [TestCase(3, 0.9)]
        [TestCase(4, 0.85)]
        [TestCase(5, 0.8)]
        public void NormalVsRandom_ManyPlayers_NormalWinsClearlyMoreThanItsShare(int playerCount, double minimumShare)
        {
            var report = Tournament.Play(NormalContender, RandomContender, playerCount, LongGameCount);

            EveryGameEndsWithAResult(report);
            Assert.GreaterOrEqual(report.First.Wins, LongGameCount * minimumShare);
            DecidesInTime(report.First);
        }

        [Test]
        public void NormalVsEasy_SampleOfTwoPlayerGames_NormalWinsMore_AndEasyDecidesInTime()
        {
            var report = Tournament.Play(NormalContender, EasyContender, 2, SampleGameCount);

            EveryGameEndsWithAResult(report);
            Assert.Greater(report.First.Wins, report.Second.Wins);
            DecidesInTime(report.Second);
        }

        [Explicit("Long tournament: run the Tournament category on purpose.")]
        [Category(Tournament.Category)]
        [Test]
        public void NormalVsEasy_TwoPlayers_NormalWinsAtLeast65Percent()
        {
            var report = Tournament.Play(NormalContender, EasyContender, 2, LongGameCount);

            EveryGameEndsWithAResult(report);
            Assert.GreaterOrEqual(report.First.Wins, LongGameCount * 0.65);
            DecidesInTime(report.First);
            DecidesInTime(report.Second);
        }

        [Test]
        public void HardVsNormal_SampleOfTwoPlayerGames_EveryGameEndsWithAResult_AndHardDecidesInTime()
        {
            var report = Tournament.Play(HardContender, NormalContender, 2, HardSampleGameCount);

            EveryGameEndsWithAResult(report);
            DecidesInTime(report.First, HardDecisionBudgetMs);
        }

        [Explicit("Long tournament: run the Tournament category on purpose.")]
        [Category(Tournament.Category)]
        [Timeout(HardTournamentTimeoutMs)]
        [Test]
        public void HardVsNormal_TwoPlayers_HardWinsAtLeast55Percent_AndDecidesInTime()
        {
            var report = Tournament.Play(HardContender, NormalContender, 2, HardGameCount);

            EveryGameEndsWithAResult(report);
            // 55 %, not 60 %: #470 made Normal stronger (Planets discarded last, Planet before Warp Jump), which narrows Hard's lead.
            Assert.GreaterOrEqual(report.First.Wins, HardGameCount * 0.55);
            DecidesInTime(report.First, HardDecisionBudgetMs);
            DecidesInTime(report.Second);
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

        /// <summary>
        /// A policy decides within <paramref name="budgetMs"/>, <see cref="DecisionBudgetMs"/> unless told otherwise: 99%
        /// of its decisions do, which leaves out the rare pauses of the runtime itself (the slowest decision is reported).
        /// </summary>
        private static void DecidesInTime(Tournament.Standing standing, double budgetMs = DecisionBudgetMs)
        {
            Assert.Less(standing.DecisionMsAtPercentile(99), budgetMs, standing.ToString());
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
