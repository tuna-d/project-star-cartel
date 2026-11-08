using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using StarCartel.AI;
using StarCartel.GameCore;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    /// <summary>
    /// The <see cref="HardPolicy"/> in arranged situations, and across seeded games; how it fares against Normal, and how
    /// fast, is measured in <see cref="TournamentTests"/>. Hard builds its possible games with <see cref="Game.Determinize"/>,
    /// which needs a game of the full deck, so the arranged games here are made with <see cref="FullDeckGameWhere"/>.
    /// Most tests search few possible games, which is enough to show how Hard decides and far quicker.
    /// </summary>
    public class HardPolicyTests
    {
        private const int FewSamples = 2;

        private static HardPolicy Hard(ulong seed = 1, int samples = FewSamples) => new HardPolicy(new Pcg32(seed), samples);

        /// <summary>A policy's decision for the player the game waits on, from that player's Player View.</summary>
        private static AIDecision Decide(IPolicy policy, Game game)
        {
            var moves = game.LegalMoves();
            return policy.Decide(game.ViewFor(moves.Player ?? P0), moves);
        }

        /// <summary>A turn of P0's with several good moves: Planets to place, cash, a Bounty and a Warp Jump.</summary>
        private static Game GameWithSeveralGoodMoves() =>
            FullDeckGameWhere(new[] { Money3, Lyra, PhoenixOrion, Bounty, WarpJump }, new CardDefinition[0]);

        [Test]
        public void Decide_ReturnsNullOnceTheGameIsOver()
        {
            Assert.IsNull(Decide(Hard(), GameWhereP0HasWon()));
        }

        [Test]
        public void Decide_RefusesAnotherPlayersView()
        {
            var game = GameWithSeveralGoodMoves();

            Assert.Throws<System.ArgumentException>(() => Hard().Decide(game.ViewFor(P1), game.LegalMoves()));
        }

        [Test]
        public void Create_NeedsAtLeastOnePossibleGame()
        {
            Assert.Throws<System.ArgumentOutOfRangeException>(() => new HardPolicy(new Pcg32(1), 0));
        }

        [Test]
        public void Decide_TakesAWinningMove()
        {
            // Lyra and Phoenix are complete and Draco has one Planet: the second Draco wins.
            var game = FullDeckGameWhere(new[] { Lyra, Lyra, Phoenix, Phoenix, Draco, Bounty, Money5, Draco, Money3 }, new CardDefinition[0]);
            Place(game, P0, Lyra, Lyra, Phoenix);
            GameAssert.Accepted(game, new EndTurn(P0));
            GameAssert.Accepted(game, new EndTurn(P1));
            Place(game, P0, Phoenix, Draco);

            var decision = Decide(Hard(), game);

            GameAssert.Accepted(game, decision.Command);
            CollectionAssert.AreEqual(new[] { P0 }, game.Outcome?.Winners);
        }

        [Test]
        public void Decide_SearchesNormalsBestMoves_AndListsThemBestFirst_ItsCommandFirst()
        {
            var game = GameWithSeveralGoodMoves();
            var normal = Decide(new NormalPolicy(), game).Candidates.Take(HardPolicy.MovesSearched)
                .Select(c => Simulation.Describe(c.Command)).ToList();

            var decision = Decide(Hard(), game);

            Assert.AreEqual(HardPolicy.MovesSearched, decision.Candidates.Count);
            Assert.AreSame(decision.Command, decision.Candidates[0].Command);
            CollectionAssert.AreEquivalent(normal, decision.Candidates.Select(c => Simulation.Describe(c.Command)));
            var scores = decision.Candidates.Select(c => c.Score).ToList();
            CollectionAssert.AreEqual(scores.OrderByDescending(s => s), scores);
        }

        [Test]
        public void Decide_ScoresMovesByTheirPlayOuts_NotByNormalsJudgement()
        {
            var game = GameWithSeveralGoodMoves();
            var normal = Decide(new NormalPolicy(), game).Candidates.ToDictionary(c => Simulation.Describe(c.Command), c => c.Score);

            var hard = Decide(Hard(), game).Candidates;

            Assert.IsTrue(hard.Any(c => System.Math.Abs(c.Score - normal[Simulation.Describe(c.Command)]) > 1e-6));
        }

        [Test]
        public void Decide_IsTheSameForTheSameSeed()
        {
            var game = GameWithSeveralGoodMoves();

            for (var seed = 1UL; seed <= 5; seed++)
                Assert.AreEqual(Describe(Decide(Hard(seed), game)), Describe(Decide(Hard(seed), game)), $"seed {seed}");
        }

        [Test]
        public void Decide_DependsOnlyOnItsPlayerView_NotOnTheCardsItCannotSee()
        {
            // P0 holds the same seven cards in both games, while P1's five cards, and so the draw pile, differ: P0's
            // Player View is the same.
            var mine = new[] { Money3, Lyra, PhoenixOrion, Bounty, WarpJump, Money2, Orion };
            var a = FullDeckGameWhere(mine, new[] { RaiseShields, RaiseShields, SystemInvasion, SpySatellite, Universal });
            var b = FullDeckGameWhere(mine, new[] { Money1, Money1, Money2, Money3, Money5 });
            Assert.AreEqual(Cards(a.ViewFor(P0)), Cards(b.ViewFor(P0)));
            Assert.AreNotEqual(string.Join(",", a.ViewFor(P1).Hand), string.Join(",", b.ViewFor(P1).Hand));

            Assert.AreEqual(Describe(Decide(Hard(), a)), Describe(Decide(Hard(), b)));
        }

        [Test]
        public void SeededGames_HaveHardAnswerEveryKindOfDecisionWithAnAcceptedCommand()
        {
            // Hard sits in the even seats and the Random policy in the odd ones, so Hard faces every kind of decision.
            // Seeds are tried until every kind has come up (a received Planet is the rarest), and at most 150.
            var wanted = new[] { "Turn", nameof(ShieldDecision), nameof(PaymentDecision), nameof(DiscardDecision), nameof(RoguePlanetDecision) };
            var kinds = new HashSet<string>();
            for (var seed = 1UL; seed <= 150 && !wanted.All(kinds.Contains); seed++)
            {
                var outcome = Simulation.Play(seed, game =>
                {
                    var actor = game.PendingDecision?.Player ?? game.ActivePlayer;
                    if (actor.Index % 2 == 0) kinds.Add(game.PendingDecision?.GetType().Name ?? "Turn");
                    return null;
                }, HardInEvenSeats);
                if (outcome.Failure != null) Assert.Fail(outcome.Failure);
            }

            CollectionAssert.IsSubsetOf(wanted, kinds);
        }

        [TestCase(21UL)]
        [TestCase(22UL)]
        public void SeededGames_AreTheSameForTheSameSeed(ulong seed)
        {
            Assert.AreEqual(Commands(seed), Commands(seed));
        }

        private static IPolicy HardInEvenSeats(int seat, IRandom random) =>
            seat % 2 == 0 ? new HardPolicy(random, FewSamples) : (IPolicy)new RandomPolicy(random);

        /// <summary>Every command of the game for <paramref name="seed"/> with Hard in the even seats.</summary>
        private static List<string> Commands(ulong seed)
        {
            var commands = new List<string>();
            var outcome = Simulation.Play(seed, policyFor: HardInEvenSeats, onCommand: c => commands.Add(Simulation.Describe(c)));
            if (outcome.Failure != null) Assert.Fail(outcome.Failure);
            return commands;
        }

        private static string Describe(AIDecision decision) =>
            string.Join("; ", decision.Candidates.Select(c => $"{c.Score:R} {Simulation.Describe(c.Command)}"))
            + " -> " + Simulation.Describe(decision.Command);

        /// <summary>Every card a Player View shows, with its id, and how many cards it hides where.</summary>
        private static string Cards(PlayerView view) =>
            string.Join(",", view.ShownCards.Select(c => $"{c.InstanceId}:{c.Definition.Id}").OrderBy(s => s))
            + $" | hands {string.Join(",", view.OpponentHandSizes.Values)} | draw pile {view.DrawPileSize}";

        private static void Place(Game game, PlayerId player, params CardDefinition[] planets)
        {
            foreach (var planet in planets)
                GameAssert.Accepted(game, new PlacePlanet(player, InHand(game, player, planet).InstanceId, planet.Systems[0]));
        }
    }
}
