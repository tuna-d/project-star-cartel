using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;

namespace StarCartel.Tests
{
    public class WinConditionTests
    {
        private static readonly PlayerId P0 = new PlayerId(0);
        private static readonly PlayerId P1 = new PlayerId(1);

        // Lyra, Draco and Phoenix each need two Planets to be complete.
        private static readonly CardDefinition Lyra = new CardDefinition("planet.lyra", CardKind.Planet, 1, new[] { StarSystemId.Lyra });
        private static readonly CardDefinition Draco = new CardDefinition("planet.draco", CardKind.Planet, 4, new[] { StarSystemId.Draco });
        private static readonly CardDefinition Phoenix = new CardDefinition("planet.phoenix", CardKind.Planet, 2, new[] { StarSystemId.Phoenix });
        private static readonly CardDefinition Rogue = new CardDefinition("rogue.planet", CardKind.RoguePlanet, 0);

        // With two players, P0 is dealt deck positions 0, 2, 4, 6, 8, draws 10 and 11 on the first turn and 14 and 15 on
        // the second, so P0 has been given all nine of these by the start of their second turn.
        private static readonly int[] P0Positions = { 0, 2, 4, 6, 8, 10, 11, 14, 15 };

        /// <summary>A two-player game in which P0 is given <paramref name="cards"/> (plus filler Money) over their first two turns.</summary>
        private static Game GameWhereP0Holds(params CardDefinition[] cards)
        {
            var deck = Enumerable.Range(0, 40).Select(i => new CardDefinition($"t{i}", CardKind.Money, 1)).ToList();
            for (var i = 0; i < cards.Length; i++) deck[P0Positions[i]] = cards[i];
            return Game.Create(2, deck, new Pcg32(1));
        }

        private static GameResult Place(Game game, CardDefinition definition, StarSystemId system)
        {
            var card = game.ViewFor(P0).Hand.First(c => c.Definition == definition);
            return GameAssert.Accepted(game, new PlacePlanet(P0, card.InstanceId, system));
        }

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
            Assert.IsNull(game.Winner);

            var result = Place(game, Phoenix, StarSystemId.Phoenix);

            var won = (GameWon)result.Events.Last();
            Assert.AreEqual(P0, won.Winner);
            Assert.AreEqual(1, result.Events.OfType<GameWon>().Count());
            Assert.AreEqual(P0, game.Winner);
            Assert.AreEqual(P0, game.ViewFor(P1).Winner);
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
            CollectionAssert.IsEmpty(result.Events.OfType<GameWon>());
            Assert.IsNull(game.Winner);
            GameAssert.Accepted(game, new EndTurn(P0));
        }

        /// <summary>P0 completes Draco and Phoenix, holds one Lyra and parks a Rogue Planet in Orion, all plays used.</summary>
        private static (Game game, Card rogue) GameOneMoveFromP0sWin()
        {
            var game = GameWhereP0Holds(Lyra, Draco, Draco, Phoenix, Phoenix, Rogue);
            Place(game, Lyra, StarSystemId.Lyra);
            Place(game, Draco, StarSystemId.Draco);
            Place(game, Draco, StarSystemId.Draco);
            PassToP0sSecondTurn(game);
            Place(game, Phoenix, StarSystemId.Phoenix);
            Place(game, Phoenix, StarSystemId.Phoenix);
            var rogue = game.ViewFor(P0).Hand.First(c => c.Definition == Rogue);
            Place(game, Rogue, StarSystemId.Orion);
            return (game, rogue);
        }

        [Test]
        public void MovingAWildcardPlanet_ThatCompletesTheThirdSystem_WinsWithoutAPlayOrTurnEnd()
        {
            var (game, rogue) = GameOneMoveFromP0sWin();
            Assert.IsNull(game.Winner);

            var result = GameAssert.Accepted(game, new MovePlanet(P0, rogue.InstanceId, StarSystemId.Lyra));

            Assert.IsInstanceOf<PlanetMoved>(result.Events.First());
            Assert.AreEqual(P0, ((GameWon)result.Events.Last()).Winner);
            Assert.AreEqual(P0, game.Winner);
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
            Assert.AreEqual(P0, game.Winner);
        }
    }
}
