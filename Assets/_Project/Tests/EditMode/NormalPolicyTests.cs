using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using StarCartel.AI;
using StarCartel.GameCore;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    /// <summary>
    /// The <see cref="NormalPolicy"/> in arranged situations, and across seeded games; how strong and how fast it is
    /// against the Random policy is measured in <see cref="TournamentTests"/>.
    /// </summary>
    public class NormalPolicyTests
    {
        private static readonly NormalPolicy Normal = new NormalPolicy();

        /// <summary>Normal's decision for the player the game waits on, from that player's Player View.</summary>
        private static AIDecision Decide(Game game)
        {
            var moves = game.LegalMoves();
            return Normal.Decide(game.ViewFor(moves.Player ?? P0), moves);
        }

        [Test]
        public void Decide_ReturnsNullOnceTheGameIsOver()
        {
            Assert.IsNull(Decide(GameWhereP0HasWon()));
        }

        [Test]
        public void Decide_RefusesAnotherPlayersView()
        {
            var game = GameWhereP0Holds(Money3);

            Assert.Throws<System.ArgumentException>(() => Normal.Decide(game.ViewFor(P1), game.LegalMoves()));
        }

        [Test]
        public void Decide_TakesAWinningMove()
        {
            // Lyra and Phoenix are complete and Draco has one Planet: the second Draco wins, ahead of the Bounty.
            var game = GameWhereP0Holds(Lyra, Lyra, Phoenix, Phoenix, Draco, Bounty, Money5, Draco, Money3);
            Place(game, P0, Lyra, Lyra, Phoenix);
            GameAssert.Accepted(game, new EndTurn(P0));
            GameAssert.Accepted(game, new EndTurn(P1));
            Place(game, P0, Phoenix, Draco);

            var decision = Decide(game);

            Assert.IsInstanceOf<PlacePlanet>(decision.Command);
            GameAssert.Accepted(game, decision.Command);
            CollectionAssert.AreEqual(new[] { P0 }, game.Outcome?.Winners);
        }

        [Test]
        public void Decide_DoesNotBreakItsOwnCompleteSystemWithAPlanetSwap_WhenItDoesNotHelp()
        {
            var game = GameWhere(new[] { Lyra, Lyra, PlanetSwap }, new[] { Phoenix });
            Place(game, P0, Lyra, Lyra);
            GameAssert.Accepted(game, new EndTurn(P0));
            Place(game, P1, Phoenix);
            GameAssert.Accepted(game, new EndTurn(P1));
            Assert.IsNotEmpty(game.LegalMoves().PlaysOf(InHand(game, P0, PlanetSwap)).OfType<PlayPlanetSwap>());

            var decision = Decide(game);

            Assert.IsNotInstanceOf<PlayPlanetSwap>(decision.Command);
        }

        [Test]
        public void Decide_SwapsAwayASurplusPlanet_WhenItCompletesAWinningThirdSystem()
        {
            // Lyra holds three Planets (one more than its size) and Phoenix is complete: swapping a Lyra Planet for the
            // opponent's Draco Planet completes Draco beside the one Normal holds, and wins.
            var game = GameWhere(new[] { Lyra, Lyra, Phoenix, Phoenix, Lyra, Draco, PlanetSwap }, new[] { Draco });
            Place(game, P0, Lyra, Lyra, Phoenix);
            GameAssert.Accepted(game, new EndTurn(P0));
            Place(game, P1, Draco);
            GameAssert.Accepted(game, new EndTurn(P1));
            Place(game, P0, Phoenix, Lyra, Draco);
            GameAssert.Accepted(game, new EndTurn(P0));
            foreach (var filler in game.ViewFor(P1).Hand.Where(c => c.Definition.Kind == CardKind.Money).Take(2))
                GameAssert.Accepted(game, new PlayToVault(P1, filler.InstanceId));
            GameAssert.Accepted(game, new EndTurn(P1));

            var decision = Decide(game);

            Assert.IsInstanceOf<PlayPlanetSwap>(decision.Command);
            GameAssert.AcceptedUnshielded(game, decision.Command);
            CollectionAssert.AreEqual(new[] { P0 }, game.Outcome?.Winners);
        }

        [Test]
        public void Decide_MovesAWildcardPlanetToCompleteAStarSystem_WhileItHasAPlayLeft()
        {
            // The Cygnus/Lyra Dual Planet sits in Cygnus beside one Lyra Planet: moving it completes Lyra.
            var game = GameWhereP0Holds(Lyra, CygnusLyra);
            Place(game, P0, Lyra, CygnusLyra);

            var decision = Decide(game);

            var move = (MovePlanet)decision.Command;
            Assert.AreEqual(StarSystemId.Lyra, move.System);
            GameAssert.Accepted(game, move);
            Assert.AreEqual(0, game.ViewFor(P0).PlaysLeft);
        }

        [Test]
        public void Decide_PlacesAPlanetWithItsUnassignedRoguePlanet_WhenTogetherTheyCompleteAStarSystem()
        {
            // A Rogue Planet lies unassigned; the Draco Planet placed with it completes Draco.
            var game = GameWhereP0Holds(Rogue, Draco);
            GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, Rogue).InstanceId, null));

            var decision = Decide(game);

            var place = (PlacePlanet)decision.Command;
            Assert.AreEqual(StarSystemId.Draco, place.System);
            Assert.IsTrue(place.OnUnassignedRoguePlanet);
            GameAssert.Accepted(game, place);
            Assert.IsTrue(game.ViewFor(P0).Tables[P0].Single().IsComplete);
        }

        [Test]
        public void Decide_WithNoPlaysLeft_EndsTheTurnRatherThanMovingAWildcardPlanet()
        {
            var game = GameWhereP0Holds(Lyra, CygnusLyra);
            Place(game, P0, Lyra, CygnusLyra);
            GameAssert.Accepted(game, new PlayToVault(P0, game.ViewFor(P0).Hand[0].InstanceId));

            var decision = Decide(game);

            Assert.IsInstanceOf<EndTurn>(decision.Command);
            Assert.IsFalse(decision.Candidates.Any(c => c.Command is MovePlanet));
        }

        [Test]
        public void Decide_RaisesShieldsAgainstASystemInvasionOfItsCompleteSystem()
        {
            var game = GameWhere(new[] { SystemInvasion }, new[] { Lyra, Lyra, RaiseShields });
            GameAssert.Accepted(game, new EndTurn(P0));
            Place(game, P1, Lyra, Lyra);
            GameAssert.Accepted(game, new EndTurn(P1));
            var lyra = game.ViewFor(P0).Tables[P1].Single().Cards[0];
            GameAssert.Accepted(game, new PlaySystemInvasion(P0, InHand(game, P0, SystemInvasion).InstanceId, lyra.InstanceId));

            var decision = Decide(game);

            Assert.IsInstanceOf<PlayRaiseShields>(decision.Command);
        }

        [Test]
        public void Decide_DoesNotSpendRaiseShieldsOnASmallGalacticGala_WhenItHasCash()
        {
            var game = GameWhere(new[] { GalacticGala }, new[] { Money5, Money3, RaiseShields });
            GameAssert.Accepted(game, new EndTurn(P0));
            IntoVault(game, P1, Money5, Money3);
            GameAssert.Accepted(game, new EndTurn(P1));
            GameAssert.Accepted(game, new PlayAction(P0, InHand(game, P0, GalacticGala).InstanceId));

            var decision = Decide(game);

            Assert.IsInstanceOf<DeclineShields>(decision.Command);
        }

        [Test]
        public void Decide_PaysWithItsLeastValuableCards()
        {
            // A Bounty of 5 from a Vault of 1, 2 and 3 and a Complete System of Lyra: the 2 and the 3 pay it exactly.
            var game = GameWhere(new[] { Bounty }, new[] { Money1, Money2, Money3, Lyra, Lyra });
            GameAssert.Accepted(game, new EndTurn(P0));
            IntoVault(game, P1, Money1, Money2, Money3);
            GameAssert.Accepted(game, new EndTurn(P1));
            // P0 plays two cards into their Vault so they need not discard.
            foreach (var card in game.ViewFor(P0).Hand.Where(c => c.Definition != Bounty).Take(2).ToList())
                GameAssert.Accepted(game, new PlayToVault(P0, card.InstanceId));
            GameAssert.Accepted(game, new EndTurn(P0));
            Place(game, P1, Lyra, Lyra);
            GameAssert.Accepted(game, new EndTurn(P1));
            GameAssert.AcceptedUnshielded(game, new PlayAction(P0, InHand(game, P0, Bounty).InstanceId, P1));

            var pay = (PayDebt)Decide(game).Command;

            var vault = game.ViewFor(P1).Vaults[P1];
            CollectionAssert.AreEquivalent(new[] { Money2, Money3 },
                pay.CardIds.Select(id => vault.Single(c => c.InstanceId == id).Definition));
        }

        [Test]
        public void Decide_MovesAReceivedDualPlanetWhereItCompletesAStarSystem()
        {
            // P0 holds one Lyra; the stolen Cygnus/Lyra Dual Planet joins Cygnus, where P1 had it, and completes Lyra if moved.
            var game = GameWhere(new[] { SpySatellite, Lyra }, new[] { CygnusLyra });
            Place(game, P0, Lyra);
            GameAssert.Accepted(game, new EndTurn(P0));
            GameAssert.Accepted(game, new PlacePlanet(P1, InHand(game, P1, CygnusLyra).InstanceId, StarSystemId.Cygnus));
            GameAssert.Accepted(game, new EndTurn(P1));
            var dual = game.ViewFor(P0).Tables[P1].Single().Cards.Single();
            GameAssert.AcceptedUnshielded(game, new PlaySpySatellite(P0, InHand(game, P0, SpySatellite).InstanceId, dual.InstanceId));
            Assert.IsNull(game.PendingDecision);

            var move = (MovePlanet)Decide(game).Command;

            Assert.AreEqual(dual.InstanceId, move.CardId);
            Assert.AreEqual(StarSystemId.Lyra, move.System);
        }

        [Test]
        public void Decide_PlaysATaxLevyOnTheStarSystemThatChargesTheMost()
        {
            // Draco with one Planet charges 3, Andromeda with two charges 4.
            var game = GameWhere(new[] { Draco, Andromeda, Andromeda, Regional }, new[] { Money5, Money5, Money3 });
            Place(game, P0, Draco, Andromeda, Andromeda);
            GameAssert.Accepted(game, new EndTurn(P0));
            IntoVault(game, P1, Money5, Money5, Money3);
            GameAssert.Accepted(game, new EndTurn(P1));

            var levy = (PlayTaxLevy)Decide(game).Command;

            Assert.AreEqual(StarSystemId.Andromeda, levy.System);
        }

        [Test]
        public void Decide_DiscardsItsLeastValuableCard()
        {
            // After the Warp Jump P0 holds eight cards; the two drawn are Money worth 1, the least useful of them.
            var game = GameWhereP0Holds(WarpJump, RaiseShields, SystemInvasion, Bounty, Money5, Lyra, Andromeda);
            GameAssert.Accepted(game, new PlayAction(P0, InHand(game, P0, WarpJump).InstanceId));
            GameAssert.Accepted(game, new EndTurn(P0, forced: true));
            Assert.IsInstanceOf<DiscardDecision>(game.PendingDecision);
            var hand = game.ViewFor(P0).Hand;

            var discard = (DiscardCards)Decide(game).Command;

            var discarded = hand.Single(c => c.InstanceId == discard.CardIds.Single()).Definition;
            Assert.AreEqual(CardKind.Money, discarded.Kind);
            Assert.AreEqual(1, discarded.CashValue);
        }

        [Test]
        public void Decide_DependsOnlyOnThePlayerView()
        {
            // The games differ only in P1's hidden hand, so P0 sees the same in both.
            var shielded = GameWhere(new[] { Bounty, Lyra, Money3 }, new[] { RaiseShields, RaiseShields });
            var unshielded = GameWhere(new[] { Bounty, Lyra, Money3 }, new[] { Money1, Money2 });

            CollectionAssert.AreEqual(Described(Decide(shielded)), Described(Decide(unshielded)));
        }

        [Test]
        public void Decide_ListsItsBestCandidatesWithScores_BestFirst_TheFirstBeingItsCommand()
        {
            var game = GameWhereP0Holds(Money3, Lyra, PhoenixOrion, Bounty, WarpJump);

            var decision = Decide(game);

            Assert.Greater(decision.Candidates.Count, 1);
            Assert.AreSame(decision.Command, decision.Candidates[0].Command);
            var scores = decision.Candidates.Select(c => c.Score).ToList();
            CollectionAssert.AreEqual(scores.OrderByDescending(s => s), scores);
        }

        [Test]
        public void SeededGames_HaveNormalAnswerEveryKindOfDecisionWithAnAcceptedCommand()
        {
            // Normal sits in the even seats and the Random policy in the odd ones, so Normal faces every kind of decision.
            var kinds = new HashSet<string>();
            for (var seed = 1UL; seed <= 60; seed++)
            {
                var outcome = Simulation.Play(seed, game =>
                {
                    var actor = game.PendingDecision?.Player ?? game.ActivePlayer;
                    if (actor.Index % 2 == 0) kinds.Add(game.PendingDecision?.GetType().Name ?? "Turn");
                    return null;
                }, NormalInEvenSeats);
                if (outcome.Failure != null) Assert.Fail(outcome.Failure);
            }

            CollectionAssert.IsSubsetOf(
                new[] { "Turn", nameof(ShieldDecision), nameof(PaymentDecision), nameof(DiscardDecision) }, kinds);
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
        public void SeededGamesOfNormalOnly_EndWithAResult(ulong seed)
        {
            var outcome = Simulation.Play(seed, policyFor: (seat, random) => new NormalPolicy());

            if (outcome.Failure != null) Assert.Fail(outcome.Failure);
        }

        private static IPolicy NormalInEvenSeats(int seat, IRandom random) =>
            seat % 2 == 0 ? new NormalPolicy() : (IPolicy)new RandomPolicy(random);

        /// <summary>Every command of the game for <paramref name="seed"/> with Normal in the even seats.</summary>
        private static List<string> Commands(ulong seed)
        {
            var commands = new List<string>();
            var outcome = Simulation.Play(seed, policyFor: NormalInEvenSeats, onCommand: c => commands.Add(Simulation.Describe(c)));
            if (outcome.Failure != null) Assert.Fail(outcome.Failure);
            return commands;
        }

        private static List<string> Described(AIDecision decision) =>
            decision.Candidates.Select(c => $"{c.Score:0.######} {Simulation.Describe(c.Command)}").ToList();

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
