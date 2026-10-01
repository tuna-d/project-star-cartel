using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using StarCartel.AI;
using StarCartel.GameCore;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    /// <summary>The <see cref="RandomPolicy"/> turns <see cref="Game.LegalMoves"/> into commands; which moves are legal is tested in <see cref="LegalMovesTests"/>.</summary>
    public class RandomPolicyTests
    {
        private static RandomPolicy Policy(ulong seed = 1) => new RandomPolicy(new Pcg32(seed));

        /// <summary>The policy's decision for the player the game waits on, from that player's Player View.</summary>
        private static AIDecision Decide(IAIPlayer policy, Game game)
        {
            var moves = game.LegalMoves();
            return policy.Decide(game.ViewFor(moves.Player ?? P0), moves);
        }

        [Test]
        public void Decide_ReturnsNullOnceTheGameIsOver()
        {
            var game = GameWhereP0HasWon();

            Assert.IsNull(Decide(Policy(), game));
        }

        [Test]
        public void Decide_RefusesAnotherPlayersView()
        {
            var game = GameWhereP0Holds(Money3);

            Assert.Throws<ArgumentException>(() => Policy().Decide(game.ViewFor(P1), game.LegalMoves()));
        }

        [TestCase(1UL)]
        [TestCase(2UL)]
        [TestCase(3UL)]
        public void Decide_OnATurnPicksOneOfTheLegalCommands(ulong seed)
        {
            var game = GameWhereP0Holds(Money3, Lyra, PhoenixOrion, Bounty, WarpJump);
            var moves = game.LegalMoves();

            var decision = Policy(seed).Decide(game.ViewFor(P0), moves);

            CollectionAssert.Contains(moves.Commands, decision.Command);
        }

        [Test]
        public void Decide_ListsItsCommandAsTheOnlyCandidate()
        {
            var game = GameWhereP0Holds(Money3, Lyra, Bounty);

            var decision = Decide(Policy(), game);

            Assert.AreSame(decision.Command, decision.Candidates.Single().Command);
        }

        [TestCase(1UL)]
        [TestCase(2UL)]
        [TestCase(3UL)]
        public void Decide_AnswersAPaymentWithCardsTheGameAccepts(ulong seed)
        {
            var game = GameWhere(new[] { Bounty }, new[] { Money1, Money2, Money3, Lyra, Rogue });
            GameAssert.Accepted(game, new EndTurn(P0));
            foreach (var money in new[] { Money1, Money2, Money3 })
                GameAssert.Accepted(game, new PlayToVault(P1, InHand(game, P1, money).InstanceId));
            GameAssert.Accepted(game, new EndTurn(P1));
            GameAssert.Accepted(game, new PlayAction(P0, InHand(game, P0, Bounty).InstanceId, P1));
            GameAssert.AcceptedDecline(game);

            var pay = (PayDebt)Decide(Policy(seed), game).Command;

            GameAssert.Accepted(game, pay);
            Assert.IsNull(game.PendingDecision);
        }

        [Test]
        public void Decide_AnswersADiscardWithCardsTheGameAccepts()
        {
            var game = GameWhereP0Holds(WarpJump);
            GameAssert.Accepted(game, new PlayAction(P0, InHand(game, P0, WarpJump).InstanceId));
            GameAssert.Accepted(game, new EndTurn(P0));
            Assert.IsInstanceOf<DiscardDecision>(game.PendingDecision);

            GameAssert.Accepted(game, Decide(Policy(), game).Command);

            Assert.AreEqual(P1, game.ActivePlayer);
        }

        [Test]
        public void Decide_PlacesReceivedWildcardPlanetsWhereTheGameAccepts()
        {
            var game = GameWhereP0MustPlaceAStolenRoguePlanet(out var rogue);
            Assert.IsInstanceOf<PlacementDecision>(game.PendingDecision);

            GameAssert.Accepted(game, Decide(Policy(), game).Command);

            Assert.AreSame(rogue, game.ViewFor(P0).Tables[P0].Single().Cards.Single());
        }

        [TestCase(11UL)]
        [TestCase(12UL)]
        public void Decide_IsTheSameForTheSameSeed(ulong seed)
        {
            Assert.AreEqual(Decisions(seed), Decisions(seed));
        }

        /// <summary>The first 200 commands of a three-player game played by Random policies seeded with <paramref name="seed"/>.</summary>
        private static List<string> Decisions(ulong seed)
        {
            var game = Game.Create(3, seed);
            var policies = Enumerable.Range(0, 3).Select(i => new RandomPolicy(new Pcg32(seed, (ulong)i))).ToArray();
            var commands = new List<string>();
            while (game.Outcome == null && commands.Count < 200)
            {
                var moves = game.LegalMoves();
                var command = policies[moves.Player.Value.Index].Decide(game.ViewFor(moves.Player.Value), moves).Command;
                GameAssert.Accepted(game, command);
                commands.Add(Simulation.Describe(command));
            }
            return commands;
        }
    }
}
