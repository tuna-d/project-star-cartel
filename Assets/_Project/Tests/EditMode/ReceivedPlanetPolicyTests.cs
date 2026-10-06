using System.Linq;
using NUnit.Framework;
using StarCartel.AI;
using StarCartel.GameCore;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    /// <summary>
    /// How AI Players answer a <see cref="RoguePlanetDecision"/> (ADR-0004): they place a received Planet on an Unassigned
    /// Rogue Planet whenever that makes a Complete System, and otherwise unless the Rogue Planet would do better in
    /// another Planet Group of theirs; Easy decides at random.
    /// </summary>
    public class ReceivedPlanetPolicyTests
    {
        // Draco needs two Planets to be complete, Orion four.

        /// <summary>
        /// A two-player game in which P0 has just stolen P1's <paramref name="stolen"/> Planet with a Spy Satellite and is
        /// asked about it: on their first turn P0 placed <paramref name="p0Planets"/> and laid <paramref name="rogues"/>
        /// Unassigned Rogue Planets.
        /// </summary>
        private static Game Asked(CardDefinition stolen, int rogues, params CardDefinition[] p0Planets)
        {
            var game = GameWhere(p0Planets.Concat(Enumerable.Repeat(Rogue, rogues)).Append(SpySatellite).ToArray(), new[] { stolen });
            foreach (var planet in p0Planets)
                GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, planet).InstanceId, planet.Systems[0]));
            for (var i = 0; i < rogues; i++)
                GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, Rogue).InstanceId, null));
            GameAssert.Accepted(game, new EndTurn(P0));
            var target = InHand(game, P1, stolen);
            GameAssert.Accepted(game, new PlacePlanet(P1, target.InstanceId, stolen.Systems[0]));
            GameAssert.Accepted(game, new EndTurn(P1));
            GameAssert.AcceptedUnshielded(game, new PlaySpySatellite(P0, InHand(game, P0, SpySatellite).InstanceId, target.InstanceId));
            Assert.IsInstanceOf<RoguePlanetDecision>(game.PendingDecision);
            return game;
        }

        private static bool Answer(IPolicy policy, Game game)
        {
            var moves = game.LegalMoves();
            var command = policy.Decide(game.ViewFor(moves.Player.Value), moves).Command;
            GameAssert.Accepted(game, command);
            return ((PlaceReceivedPlanet)command).OnUnassignedRoguePlanet;
        }

        private static IPolicy[] NormalAndHard() => new IPolicy[] { new NormalPolicy(), new HardPolicy(new Pcg32(1), 2) };

        [Test]
        public void NormalAndHard_PlaceOnARoguePlanet_WhenThatMakesACompleteSystem()
        {
            // The stolen Draco Planet and a Rogue Planet complete Draco, though an Orion Planet waits too.
            foreach (var policy in NormalAndHard())
                Assert.IsTrue(Answer(policy, Asked(Draco, 1, Orion)), policy.GetType().Name);
        }

        [Test]
        public void NormalAndHard_PlaceOnARoguePlanet_WhenNoOtherPlanetGroupWouldDoBetter()
        {
            foreach (var policy in NormalAndHard())
                Assert.IsTrue(Answer(policy, Asked(Orion, 1)), policy.GetType().Name);
        }

        [Test]
        public void NormalAndHard_KeepTheRoguePlanet_ForAPlanetGroupNearerCompletion()
        {
            // Orion would still miss two Planets; the Rogue Planet alone would complete Draco.
            foreach (var policy in NormalAndHard())
                Assert.IsFalse(Answer(policy, Asked(Orion, 1, Draco)), policy.GetType().Name);
        }

        [Test]
        public void NormalAndHard_PlaceOnARoguePlanet_WhenAnotherIsLeftForTheBetterGroup()
        {
            foreach (var policy in NormalAndHard())
                Assert.IsTrue(Answer(policy, Asked(Orion, 2, Draco)), policy.GetType().Name);
        }

        [Test]
        public void Easy_DecidesAtRandom()
        {
            var answers = Enumerable.Range(1, 20).Select(seed => Answer(new EasyPolicy(new Pcg32((ulong)seed)), Asked(Draco, 1))).ToList();

            CollectionAssert.Contains(answers, true);
            CollectionAssert.Contains(answers, false);
        }
    }
}
