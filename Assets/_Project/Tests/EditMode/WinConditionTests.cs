using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    public class WinConditionTests
    {
        // Lyra, Draco and Phoenix each need two Planets to be complete. P0 can be given up to nine cards by the start of
        // their second turn (see TestGames.GameWhereP0Holds).

        private static GameResult Place(Game game, CardDefinition definition, StarSystemId system) =>
            GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, definition).InstanceId, system));

        private static void PassToP0sSecondTurn(Game game)
        {
            GameAssert.Accepted(game, new EndTurn(P0));
            GameAssert.Accepted(game, new EndTurn(P1));
        }

        /// <summary>P0 has completed Lyra and Draco and placed one Phoenix Planet, with the second still in hand and one play left.</summary>
        private static Game GameOnePlayFromP0sWin()
        {
            var game = GameWhereP0Holds(Lyra, Lyra, Draco, Draco, Phoenix, Phoenix);
            Place(game, Lyra, StarSystemId.Lyra);
            Place(game, Lyra, StarSystemId.Lyra);
            Place(game, Draco, StarSystemId.Draco);
            PassToP0sSecondTurn(game);
            Place(game, Draco, StarSystemId.Draco);
            Place(game, Phoenix, StarSystemId.Phoenix);
            return game;
        }

        [Test]
        public void ThreeCompleteSystems_OfDistinctStarSystems_WinImmediately()
        {
            var game = GameOnePlayFromP0sWin();
            Assert.IsNull(game.Outcome);

            var result = Place(game, Phoenix, StarSystemId.Phoenix);

            var ended = (GameEnded)result.Events.Last();
            CollectionAssert.AreEqual(new[] { P0 }, ended.Outcome.Winners);
            Assert.AreEqual(GameEnding.ThreeCompleteSystems, ended.Outcome.Ending);
            Assert.AreEqual(1, result.Events.OfType<GameEnded>().Count());
            CollectionAssert.AreEqual(new[] { P0 }, game.Outcome.Winners);
            CollectionAssert.AreEqual(new[] { P0 }, game.ViewFor(P1).Outcome.Winners);
        }

        [Test]
        public void TwoCompleteSystems_OfTheSameStarSystem_CountAsOne()
        {
            var game = GameWhereP0Holds(Lyra, Lyra, Lyra, Lyra, Draco, Draco);
            Place(game, Lyra, StarSystemId.Lyra);
            Place(game, Lyra, StarSystemId.Lyra);
            Place(game, Lyra, StarSystemId.Lyra);
            PassToP0sSecondTurn(game);
            Place(game, Lyra, StarSystemId.Lyra);
            Place(game, Draco, StarSystemId.Draco);

            var result = Place(game, Draco, StarSystemId.Draco);

            Assert.AreEqual(3, game.ViewFor(P0).Tables[P0].Count(g => g.IsComplete));
            CollectionAssert.IsEmpty(result.Events.OfType<GameEnded>());
            Assert.IsNull(game.Outcome);
            GameAssert.Accepted(game, new EndTurn(P0));
        }

        /// <summary>
        /// P0 completes Draco and Phoenix and places one Lyra over two turns, then parks a Rogue Planet in Orion on their
        /// third, with two plays left.
        /// </summary>
        private static (Game game, Card rogue) GameOneMoveFromP0sWin()
        {
            var game = GameWhereP0Holds(Lyra, Draco, Draco, Phoenix, Phoenix, Rogue);
            Place(game, Lyra, StarSystemId.Lyra);
            Place(game, Draco, StarSystemId.Draco);
            Place(game, Draco, StarSystemId.Draco);
            PassToP0sSecondTurn(game);
            Place(game, Phoenix, StarSystemId.Phoenix);
            Place(game, Phoenix, StarSystemId.Phoenix);
            GameAssert.Accepted(game, new EndTurn(P0));
            // P1 holds nine cards by now: two go to their Vault so they end the turn without discarding.
            for (var i = 0; i < 2; i++)
                GameAssert.Accepted(game, new PlayToVault(P1, game.ViewFor(P1).Hand[0].InstanceId));
            GameAssert.Accepted(game, new EndTurn(P1));
            var rogue = game.ViewFor(P0).Hand.First(c => c.Definition == Rogue);
            Place(game, Rogue, StarSystemId.Orion);
            return (game, rogue);
        }

        [Test]
        public void MovingAWildcardPlanet_ThatCompletesTheThirdSystem_WinsWithoutEndingTheTurn()
        {
            var (game, rogue) = GameOneMoveFromP0sWin();
            Assert.IsNull(game.Outcome);

            var result = GameAssert.Accepted(game, new MovePlanet(P0, rogue.InstanceId, StarSystemId.Lyra));

            Assert.IsInstanceOf<PlanetMoved>(result.Events.First());
            CollectionAssert.AreEqual(new[] { P0 }, ((GameEnded)result.Events.Last()).Outcome.Winners);
            CollectionAssert.AreEqual(new[] { P0 }, game.Outcome.Winners);
        }

        [Test]
        public void AfterAWin_EveryCommandIsRejected()
        {
            var (game, rogue) = GameOneMoveFromP0sWin();
            GameAssert.Accepted(game, new MovePlanet(P0, rogue.InstanceId, StarSystemId.Lyra));
            var money = game.ViewFor(P0).Hand[0]; // filler Money: every Planet has been placed

            // Moving the Rogue Planet back and ending the turn would both be accepted in a game still running.
            GameAssert.RejectedWithoutChange(game, new MovePlanet(P0, rogue.InstanceId, StarSystemId.Orion));
            GameAssert.RejectedWithoutChange(game, new EndTurn(P0));
            GameAssert.RejectedWithoutChange(game, new EndTurn(P1));
            GameAssert.RejectedWithoutChange(game, new PlayToVault(P0, money.InstanceId));
            GameAssert.RejectedWithoutChange(game, new PlacePlanet(P0, money.InstanceId, StarSystemId.Lyra));
            GameAssert.RejectedWithoutChange(game, new DiscardCards(P0, new[] { money.InstanceId }));
            GameAssert.RejectedWithoutChange(game, new PlayToVault(P1, game.ViewFor(P1).Hand[0].InstanceId));
            CollectionAssert.AreEqual(new[] { P0 }, game.Outcome.Winners);
        }

        [Test]
        public void CountedCompleteSystems_AreOnePerStarSystem_AndLeaveOutIncompleteGroups()
        {
            // Two Complete Lyras count once, and the Draco Planet on its own is no Complete System.
            var game = GameWhereP0Holds(Lyra, Lyra, Lyra, Lyra, Draco, Phoenix, Phoenix);
            for (var i = 0; i < 3; i++) Place(game, Lyra, StarSystemId.Lyra);
            PassToP0sSecondTurn(game);
            Place(game, Lyra, StarSystemId.Lyra);
            Place(game, Draco, StarSystemId.Draco);
            Place(game, Phoenix, StarSystemId.Phoenix);

            var view = game.ViewFor(P1);
            Assert.AreEqual(2, view.Tables[P0].Count(g => g.System == StarSystemId.Lyra && g.IsComplete));
            var counted = view.CountedCompleteSystems(P0);
            CollectionAssert.AreEqual(new[] { StarSystemId.Lyra }, counted.Select(g => g.System));
            Assert.IsNull(game.Outcome);
        }
    }
}
