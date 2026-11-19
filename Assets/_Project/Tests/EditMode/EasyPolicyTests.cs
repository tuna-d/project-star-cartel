using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using StarCartel.AI;
using StarCartel.GameCore;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    /// <summary>
    /// The <see cref="EasyPolicy"/> in arranged situations, and across seeded games; how it fares against Normal is
    /// measured in <see cref="TournamentTests"/>.
    /// </summary>
    public class EasyPolicyTests
    {
        private static EasyPolicy Easy(ulong seed = 1) => new EasyPolicy(new Pcg32(seed));

        /// <summary>A policy's decision for the player the game waits on, from that player's Player View.</summary>
        private static AIDecision Decide(IPolicy policy, Game game)
        {
            var moves = game.LegalMoves();
            return policy.Decide(game.ViewFor(moves.Player ?? P0), moves);
        }

        [Test]
        public void Decide_ReturnsNullOnceTheGameIsOver()
        {
            Assert.IsNull(Decide(Easy(), GameWhereP0HasWon()));
        }

        [Test]
        public void Decide_RefusesAnotherPlayersView()
        {
            var game = GameWhereP0Holds(Money3);

            Assert.Throws<System.ArgumentException>(() => Easy().Decide(game.ViewFor(P1), game.LegalMoves()));
        }

        [Test]
        public void Decide_NeverMissesAWinningMove()
        {
            // Lyra and Phoenix are complete and Draco has one Planet: the second Draco wins.
            var game = GameWhereP0Holds(Lyra, Lyra, Phoenix, Phoenix, Draco, Bounty, Money5, Draco, Money3);
            Place(game, P0, Lyra, Lyra, Phoenix);
            GameAssert.Accepted(game, new EndTurn(P0));
            GameAssert.Accepted(game, new EndTurn(P1));
            Place(game, P0, Phoenix, Draco);

            for (var seed = 1UL; seed <= 20; seed++)
            {
                var place = Decide(Easy(seed), game).Command as PlacePlanet;
                Assert.AreEqual(StarSystemId.Draco, place?.System, $"seed {seed}");
            }
        }

        [Test]
        public void Decide_RaisesShieldsAtTheFirstChance_EvenAgainstASmallGalacticGalaItCouldPay()
        {
            // Normal keeps its Raise Shields here (see NormalPolicyTests); Easy spends it.
            var game = GameWhere(new[] { GalacticGala }, new[] { Money5, Money3, RaiseShields });
            GameAssert.Accepted(game, new EndTurn(P0));
            IntoVault(game, P1, Money5, Money3);
            GameAssert.Accepted(game, new EndTurn(P1));
            GameAssert.Accepted(game, new PlayAction(P0, InHand(game, P0, GalacticGala).InstanceId));

            for (var seed = 1UL; seed <= 10; seed++)
                Assert.IsInstanceOf<PlayRaiseShields>(Decide(Easy(seed), game).Command, $"seed {seed}");
        }

        [Test]
        public void Decide_DoesNotSingleOutThePlayerClosestToWinning()
        {
            // P1 holds a Complete System and P2 only two Planets; both have a Money5 in their Vault and four cards in
            // hand, so P0's Bounty gains the same from either. Normal goes after P1, the one closest to winning; Easy
            // weighs both alike and picks either.
            var game = GameWhere(new[] { Bounty }, new[] { Lyra, Lyra, Money5 }, new[] { Draco, Phoenix, Money5 });
            GameAssert.Accepted(game, new EndTurn(P0));
            Place(game, P1, Lyra, Lyra);
            IntoVault(game, P1, Money5);
            GameAssert.Accepted(game, new EndTurn(P1));
            Place(game, P2, Draco, Phoenix);
            IntoVault(game, P2, Money5);
            GameAssert.Accepted(game, new EndTurn(P2));

            var normal = (PlayAction)Decide(new NormalPolicy(), game).Command;
            Assert.AreEqual(P1, normal.Target);

            var bounties = Decide(Easy(), game).Candidates.Where(c => c.Command is PlayAction).ToList();
            Assert.AreEqual(2, bounties.Count);
            Assert.AreEqual(bounties[0].Score, bounties[1].Score, 1e-9);

            var targets = Enumerable.Range(1, 30).Select(seed => Decide(Easy((ulong)seed), game).Command)
                .OfType<PlayAction>().Select(play => play.Target).ToList();
            CollectionAssert.Contains(targets, P2);
        }

        [Test]
        public void Decide_PicksOneOfNormalsBestFewMoves_NotAlwaysTheBest()
        {
            var game = GameWhereP0Holds(Money3, Lyra, PhoenixOrion, Bounty, WarpJump);
            var best = Decide(new NormalPolicy(), game).Candidates.Take(EasyPolicy.ChoiceCount)
                .Select(c => Simulation.Describe(c.Command)).ToList();

            var chosen = Enumerable.Range(1, 200).Select(seed => Simulation.Describe(Decide(Easy((ulong)seed), game).Command)).ToList();

            CollectionAssert.IsSubsetOf(chosen.Distinct(), best);
            Assert.Greater(chosen.Distinct().Count(), 1);
            // The best move is played most often, about five times in twelve.
            Assert.AreEqual(best[0], chosen.GroupBy(c => c).OrderByDescending(g => g.Count()).First().Key);
        }

        [Test]
        public void Decide_ListsTheMovesItChoseAmong_ItsCommandFirst()
        {
            var game = GameWhereP0Holds(Money3, Lyra, PhoenixOrion, Bounty, WarpJump);

            var decision = Decide(Easy(), game);

            Assert.AreEqual(EasyPolicy.ChoiceCount, decision.Candidates.Count);
            Assert.AreSame(decision.Command, decision.Candidates[0].Command);
        }

        [Test]
        public void Decide_IsTheSameForTheSameSeed()
        {
            var game = GameWhereP0Holds(Money3, Lyra, PhoenixOrion, Bounty, WarpJump);

            for (var seed = 1UL; seed <= 10; seed++)
                Assert.AreEqual(Simulation.Describe(Decide(Easy(seed), game).Command), Simulation.Describe(Decide(Easy(seed), game).Command));
        }

        [Test]
        public void SeededGames_HaveEasyAnswerEveryKindOfDecisionWithAnAcceptedCommand()
        {
            // Easy sits in the even seats and the Random policy in the odd ones, so Easy faces every kind of decision.
            var kinds = new HashSet<string>();
            for (var seed = 1UL; seed <= 60; seed++)
            {
                var outcome = Simulation.Play(seed, game =>
                {
                    var actor = game.PendingDecision?.Player ?? game.ActivePlayer;
                    if (actor.Index % 2 == 0) kinds.Add(game.PendingDecision?.GetType().Name ?? "Turn");
                    return null;
                }, EasyInEvenSeats);
                if (outcome.Failure != null) Assert.Fail(outcome.Failure);
            }

            CollectionAssert.IsSubsetOf(
                new[] { "Turn", nameof(ShieldDecision), nameof(PaymentDecision), nameof(DiscardDecision), nameof(RoguePlanetDecision) }, kinds);
        }

        [TestCase(21UL)]
        [TestCase(22UL)]
        [TestCase(23UL)]
        public void SeededGames_AreTheSameForTheSameSeed(ulong seed)
        {
            Assert.AreEqual(Commands(seed), Commands(seed));
        }

        [TestCase(31UL)]
        [TestCase(32UL)]
        [TestCase(33UL)]
        [TestCase(34UL)]
        public void SeededGamesOfEasyAgainstNormal_EndWithAResult(ulong seed)
        {
            var outcome = Simulation.Play(seed, policyFor: (seat, random) => seat % 2 == 0 ? new EasyPolicy(random) : (IPolicy)new NormalPolicy());

            if (outcome.Failure != null) Assert.Fail(outcome.Failure);
        }

        private static IPolicy EasyInEvenSeats(int seat, IRandom random) =>
            seat % 2 == 0 ? new EasyPolicy(random) : (IPolicy)new RandomPolicy(random);

        /// <summary>Every command of the game for <paramref name="seed"/> with Easy in the even seats.</summary>
        private static List<string> Commands(ulong seed)
        {
            var commands = new List<string>();
            var outcome = Simulation.Play(seed, policyFor: EasyInEvenSeats, onCommand: c => commands.Add(Simulation.Describe(c)));
            if (outcome.Failure != null) Assert.Fail(outcome.Failure);
            return commands;
        }

        private static void Place(Game game, PlayerId player, params CardDefinition[] planets)
        {
            foreach (var planet in planets)
                GameAssert.Accepted(game, new PlacePlanet(player, InHand(game, player, planet).InstanceId, planet.Systems[0]));
        }

        private static void IntoVault(Game game, PlayerId player, params CardDefinition[] cards)
        {
            foreach (var card in cards)
                GameAssert.Accepted(game, new PlayToVault(player, InHand(game, player, card).InstanceId));
        }
    }
}
