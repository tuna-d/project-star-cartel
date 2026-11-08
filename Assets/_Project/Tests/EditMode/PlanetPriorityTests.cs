using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using StarCartel.AI;
using StarCartel.GameCore;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    /// <summary>
    /// What an AI Player gives up first over the Hand limit, and what it plays first: cards with no use now go before
    /// money, the smallest money before the rest, and Planets only when nothing else is left; a Planet that can be
    /// placed is placed before any Warp Jump. Every Difficulty is checked, Hard included. Hard searches possible games
    /// built by <see cref="Game.Determinize"/>, which needs a game of the full deck.
    /// </summary>
    public class PlanetPriorityTests
    {
        private static IPolicy PolicyFor(Difficulty difficulty, ulong seed = 1) =>
            difficulty == Difficulty.Hard ? new HardPolicy(new Pcg32(seed), 2) : Difficulties.PolicyFor(difficulty, new Pcg32(seed));

        private static Command Decide(IPolicy policy, Game game)
        {
            var moves = game.LegalMoves();
            return policy.Decide(game.ViewFor(moves.Player.Value), moves).Command;
        }

        /// <summary>Plays P0 into the discard at the end of their second turn: nothing is played, the turn is forced to end.</summary>
        private static void ToP0sDiscard(Game game)
        {
            GameAssert.Accepted(game, new EndTurn(P0));
            GameAssert.Accepted(game, new EndTurn(P1));
            GameAssert.Accepted(game, new EndTurn(P0, forced: true));
            Assert.IsInstanceOf<DiscardDecision>(game.PendingDecision);
        }

        private static List<CardDefinition> Discarded(Game game, DiscardCards discard)
        {
            var hand = game.ViewFor(P0).Hand;
            return discard.CardIds.Select(id => hand.Single(c => c.InstanceId == id).Definition).ToList();
        }

        private static Game DiscardWith(Difficulty difficulty, params CardDefinition[] nineCards)
        {
            // Hard needs the real deck; the others read the cards as they are.
            var game = difficulty == Difficulty.Hard ? FullDeckGameWhere(nineCards, new CardDefinition[0]) : GameWhereP0Holds(nineCards);
            ToP0sDiscard(game);
            return game;
        }

        [TestCase(Difficulty.Easy)]
        [TestCase(Difficulty.Normal)]
        [TestCase(Difficulty.Hard)]
        public void APlayer_DiscardsNoPlanet_WhileAnyOtherCardIsLeft(Difficulty difficulty)
        {
            // Three Planets and six Money: a Planet counts for less in hand than Money worth 2, but Money goes first.
            var game = DiscardWith(difficulty, Lyra, Draco, Andromeda, Money2, Money2, Money2, Money3, Money3, Money5);

            for (var seed = 1UL; seed <= 10; seed++)
            {
                var discard = (DiscardCards)Decide(PolicyFor(difficulty, seed), game);

                Assert.IsFalse(Discarded(game, discard).Any(c => c.IsPlanet), $"seed {seed}");
            }
        }

        [TestCase(Difficulty.Easy)]
        [TestCase(Difficulty.Normal)]
        [TestCase(Difficulty.Hard)]
        public void APlayer_DiscardsNoPlanet_BeforeRaiseShields(Difficulty difficulty)
        {
            // Over the limit with Planets and kept cards only: it gives up the kept ones before any Planet.
            var game = DiscardWith(difficulty, Lyra, Draco, Andromeda, RaiseShields, RaiseShields, SystemInvasion, RaiseShields, Money5, Money5);

            var discard = (DiscardCards)Decide(PolicyFor(difficulty), game);

            Assert.IsFalse(Discarded(game, discard).Any(c => c.IsPlanet));
        }

        [TestCase(Difficulty.Easy)]
        [TestCase(Difficulty.Normal)]
        public void APlayer_DiscardsAnActionItCannotPlay_BeforeMoney(Difficulty difficulty)
        {
            // Nobody has a Planet on the table to steal, so Spy Satellite is of no use now; Money worth 1 is worth less in hand.
            var game = DiscardWith(difficulty, SpySatellite, Money1, Money2, Money2, Money3, Money3, Money5, Money5, Lyra);

            for (var seed = 1UL; seed <= 10; seed++)
            {
                var discard = (DiscardCards)Decide(PolicyFor(difficulty, seed), game);

                CollectionAssert.Contains(Discarded(game, discard), SpySatellite, $"seed {seed}");
            }
        }

        [Test]
        public void Normal_DoesNotDiscardAnActionItCanPlay_BeforeMoney()
        {
            // P1 has a Draco on the table, so Spy Satellite can steal it.
            var game = GameWhere(
                new[] { SpySatellite, Money2, Money2, Money3, Money3, Money5, Money5, Money5, Money5 },
                new[] { Draco, Money1, Money1, Money1, Money1 });
            GameAssert.Accepted(game, new EndTurn(P0));
            GameAssert.Accepted(game, new PlacePlanet(P1, InHand(game, P1, Draco).InstanceId, StarSystemId.Draco));
            GameAssert.Accepted(game, new EndTurn(P1));
            GameAssert.Accepted(game, new EndTurn(P0, forced: true));
            Assert.IsInstanceOf<DiscardDecision>(game.PendingDecision);

            var discard = (DiscardCards)Decide(new NormalPolicy(), game);

            CollectionAssert.DoesNotContain(Discarded(game, discard), SpySatellite);
        }

        [TestCase(Difficulty.Easy)]
        [TestCase(Difficulty.Normal)]
        [TestCase(Difficulty.Hard)]
        public void APlayer_DoesNotPlayWarpJump_WhileAPlanetCanBePlaced(Difficulty difficulty)
        {
            var game = difficulty == Difficulty.Hard
                ? FullDeckGameWhere(new[] { WarpJump, Lyra, Money5, Money5, Money3, Money3, Money2 }, new CardDefinition[0])
                : GameWhereP0Holds(WarpJump, Lyra, Money5, Money5, Money3, Money3, Money2);
            var warpJump = InHand(game, P0, WarpJump);

            for (var seed = 1UL; seed <= 10; seed++)
            {
                var command = Decide(PolicyFor(difficulty, seed), game);

                Assert.IsFalse(command is PlayAction play && play.CardId == warpJump.InstanceId, $"seed {seed}: {Simulation.Describe(command)}");
            }
        }

        [TestCase(Difficulty.Normal)]
        [TestCase(Difficulty.Hard)]
        public void APlayer_PlacesAPlanetBeforeWarpJump_InTheSameTurn(Difficulty difficulty)
        {
            var cards = new[] { WarpJump, Lyra, Money5, Money5, Money3, Money3, Money2 };
            var game = difficulty == Difficulty.Hard ? FullDeckGameWhere(cards, new CardDefinition[0]) : GameWhereP0Holds(cards);
            var policy = PolicyFor(difficulty);
            var played = new List<Command>();
            while (game.Outcome == null && (game.PendingDecision?.Player ?? game.ActivePlayer) == P0)
            {
                var command = Decide(policy, game);
                GameAssert.Accepted(game, command);
                played.Add(command);
            }

            var place = played.FindIndex(c => c is PlacePlanet);
            var warp = played.FindIndex(c => c is PlayAction);
            Assert.GreaterOrEqual(place, 0, string.Join(", ", played.Select(Simulation.Describe)));
            Assert.IsTrue(warp < 0 || place < warp, string.Join(", ", played.Select(Simulation.Describe)));
        }

        [Test]
        public void Normal_PlaysWarpJump_WhenNoPlanetCanBePlaced()
        {
            // With no Planet in hand to place, Warp Jump is still played.
            var game = GameWhereP0Holds(WarpJump, Money1, Money1, Money1, Money1, Money1, Money1);
            var warpJump = InHand(game, P0, WarpJump);

            var command = Decide(new NormalPolicy(), game);

            Assert.IsTrue(command is PlayAction play && play.CardId == warpJump.InstanceId, Simulation.Describe(command));
        }
    }
}
