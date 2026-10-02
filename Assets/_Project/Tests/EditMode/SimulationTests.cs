using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    /// <summary>
    /// Random policies play whole seeded games through <see cref="Game"/>; see <see cref="Simulation"/> for the invariants.
    /// A failure names its seed: add it as a <see cref="SeededGame_KeepsEveryInvariant"/> test case to replay it.
    /// </summary>
    public class SimulationTests
    {
        private const int GameCount = 2000;

        [Test]
        public void CardLocations_OfANewGamePutEveryCardInExactlyOnePlace()
        {
            var game = Game.Create(4, 7UL);

            var locations = game.CardLocations().ToList();

            Assert.AreEqual(CoreInfo.TotalCardCount, locations.Count);
            CollectionAssert.AreEquivalent(Enumerable.Range(0, CoreInfo.TotalCardCount), locations.Select(l => l.Card.InstanceId));
        }

        [Test]
        public void CardLocations_IncludeWildcardPlanetsWaitingForAStarSystem()
        {
            var game = GameWhereP0MustPlaceAStolenRoguePlanet(out var rogue);
            Assert.IsInstanceOf<PlacementDecision>(game.PendingDecision);

            var locations = game.CardLocations().ToList();

            Assert.AreEqual(DefaultDeckSize, locations.Count);
            Assert.AreEqual(1, locations.Count(l => l.Card == rogue));
        }

        [Test]
        public void ThousandsOfSeededGames_KeepEveryInvariant_AndEndWithAResult()
        {
            var failures = new List<string>();
            var exhausted = 0;
            var ties = 0;
            var turns = 0L;
            for (var seed = 1UL; seed <= GameCount; seed++)
            {
                var outcome = Simulation.Play(seed);
                turns += outcome.Turns;
                if (outcome.Failure != null) failures.Add(outcome.Failure);
                else if (outcome.Result.Ending == GameEnding.DeckExhaustion) exhausted++;
                if (outcome.Result?.IsTie == true) ties++;
            }

            TestContext.WriteLine($"{GameCount} games: {GameCount - exhausted - failures.Count} won with three Complete Systems, " +
                $"{exhausted} ended by Deck Exhaustion ({ties} Ties), {failures.Count} failed; {turns / GameCount} turns on average.");
            Assert.IsEmpty(failures, string.Join("\n", failures.Take(20)));
        }

        [Test]
        public void SeededGames_HaveTheRandomPolicyAnswerEveryKindOfDecision()
        {
            var kinds = new HashSet<string>();
            for (var seed = 1UL; seed <= 200; seed++)
            {
                var outcome = Simulation.Play(seed, game =>
                {
                    kinds.Add(game.PendingDecision?.GetType().Name ?? "Turn");
                    return null;
                });
                if (outcome.Failure != null) Assert.Fail(outcome.Failure);
            }

            CollectionAssert.IsSubsetOf(
                new[] { "Turn", nameof(ShieldDecision), nameof(PaymentDecision), nameof(DiscardDecision), nameof(PlacementDecision) }, kinds);
        }

        [TestCase(1UL)]
        [TestCase(2UL)]
        [TestCase(3UL)]
        [TestCase(4UL)]
        public void SeededGame_KeepsEveryInvariant(ulong seed)
        {
            var outcome = Simulation.Play(seed);

            if (outcome.Failure != null) Assert.Fail(outcome.Failure);
            Assert.IsNotNull(outcome.Result);
            CollectionAssert.IsNotEmpty(outcome.Result.Winners);
        }
    }
}
