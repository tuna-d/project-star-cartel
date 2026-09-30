using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    /// <summary>
    /// Random bots play whole seeded games through <see cref="Game"/>; see <see cref="Simulation"/> for the invariants.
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
            var game = GameWhere(new[] { SpySatellite }, new[] { Rogue });
            GameAssert.Accepted(game, new EndTurn(P0));
            GameAssert.Accepted(game, new PlacePlanet(P1, InHand(game, P1, Rogue).InstanceId, StarSystemId.Draco));
            GameAssert.Accepted(game, new EndTurn(P1));
            var rogue = game.ViewFor(P0).Tables[P1].Single().Cards.Single();
            GameAssert.AcceptedUnshielded(game, new PlaySpySatellite(P0, InHand(game, P0, SpySatellite).InstanceId, rogue.InstanceId));
            Assert.IsInstanceOf<PlacementDecision>(game.PendingDecision);

            var locations = game.CardLocations().ToList();

            Assert.AreEqual(DefaultDeckSize, locations.Count);
            Assert.AreEqual(1, locations.Count(l => l.Card == rogue));
        }

        [Test]
        public void ThousandsOfSeededGames_KeepEveryInvariant()
        {
            var failures = new List<string>();
            var won = 0;
            var turns = 0L;
            for (var seed = 1UL; seed <= GameCount; seed++)
            {
                var outcome = Simulation.Play(seed);
                turns += outcome.Turns;
                if (outcome.Failure != null) failures.Add(outcome.Failure);
                else if (outcome.Winner != null) won++;
            }

            TestContext.WriteLine($"{GameCount} games: {won} won, {GameCount - won - failures.Count} unfinished, {failures.Count} failed; {turns / GameCount} turns on average.");
            Assert.IsEmpty(failures, string.Join("\n", failures.Take(20)));
            // Guards the test itself: bots that never finish a game would leave the win condition and late-game rules untested.
            Assert.Greater(won, GameCount / 2, "Most games should end with a winner.");
        }

        [TestCase(1UL)]
        [TestCase(2UL)]
        [TestCase(3UL)]
        [TestCase(4UL)]
        public void SeededGame_KeepsEveryInvariant(ulong seed)
        {
            var outcome = Simulation.Play(seed);

            if (outcome.Failure != null) Assert.Fail(outcome.Failure);
        }
    }
}
