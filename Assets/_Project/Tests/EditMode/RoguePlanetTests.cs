using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using StarCartel.AI;
using StarCartel.GameCore;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    /// <summary>
    /// The house rule that a Rogue Planet is never taken on its own (ADR-0004): only System Invasion takes it, with its
    /// Complete System, and one taken that way stops being a wildcard and stays in that Star System for good.
    /// </summary>
    public class RoguePlanetTests
    {
        // Lyra and Draco each need two Planets to be complete.

        // --- arranging ---

        /// <summary>
        /// A two-player game made by <paramref name="gameWhere"/> at P0's second turn: P0 placed <paramref name="p0Planets"/>
        /// in their first Star Systems, P1 laid a Rogue Planet unassigned, alone, and P0 holds a Spy Satellite and a
        /// Planet Swap.
        /// </summary>
        private static Game RoguePlanetAlone(Func<CardDefinition[][], Game> gameWhere, CardDefinition[] p0Planets, out Card rogue)
        {
            var game = gameWhere(new[] { p0Planets.Concat(new[] { SpySatellite, PlanetSwap }).ToArray(), new[] { Rogue } });
            foreach (var planet in p0Planets)
                GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, planet).InstanceId, planet.Systems[0]));
            GameAssert.Accepted(game, new EndTurn(P0));
            rogue = InHand(game, P1, Rogue);
            GameAssert.Accepted(game, new PlacePlanet(P1, rogue.InstanceId, null));
            GameAssert.Accepted(game, new EndTurn(P1));
            return game;
        }

        /// <summary>
        /// A two-player game made by <paramref name="gameWhere"/> in which P1 completed Lyra with a Lyra Planet and a
        /// Rogue Planet, and P0, on their second turn, has just taken it with a System Invasion. P1 also holds a Bounty.
        /// </summary>
        private static Game RoguePlanetInvaded(Func<CardDefinition[][], Game> gameWhere, out Card rogue, out Card lyra)
        {
            var game = gameWhere(new[] { new[] { SystemInvasion }, new[] { Lyra, Rogue, Bounty } });
            GameAssert.Accepted(game, new EndTurn(P0));
            lyra = InHand(game, P1, Lyra);
            rogue = InHand(game, P1, Rogue);
            GameAssert.Accepted(game, new PlacePlanet(P1, lyra.InstanceId, StarSystemId.Lyra));
            GameAssert.Accepted(game, new PlacePlanet(P1, rogue.InstanceId, StarSystemId.Lyra));
            GameAssert.Accepted(game, new EndTurn(P1));
            GameAssert.AcceptedUnshielded(game, new PlaySystemInvasion(P0, InHand(game, P0, SystemInvasion).InstanceId, lyra.InstanceId));
            return game;
        }

        /// <summary>Ends the player's turn, discarding filler Money if their hand holds more than seven cards.</summary>
        private static void EndTurn(Game game, PlayerId player)
        {
            GameAssert.Accepted(game, new EndTurn(player, forced: true));
            if (!(game.PendingDecision is DiscardDecision decision)) return;
            var filler = game.ViewFor(player).Hand.Where(c => c.Definition.Kind == CardKind.Money).Take(decision.Count);
            GameAssert.Accepted(game, new DiscardCards(player, filler.Select(c => c.InstanceId).ToArray()));
        }

        private static PlanetGroup GroupHolding(PlayerView view, PlayerId owner, Card planet) =>
            view.Tables[owner].Single(g => g.Cards.Contains(planet));

        private static IEnumerable<MovePlanet> MovesOf(Game game, Card planet) =>
            game.LegalMoves().Commands.OfType<MovePlanet>().Where(m => m.CardId == planet.InstanceId);

        // --- Spy Satellite and Planet Swap ---

        [Test]
        public void SpySatellite_NeverOffersARoguePlanet_AndRejectsOneAsItsTarget()
        {
            var game = RoguePlanetAlone(GameWhere, new CardDefinition[0], out var rogue);
            var spy = InHand(game, P0, SpySatellite);

            CollectionAssert.IsEmpty(game.LegalMoves().PlaysOf(spy).OfType<PlaySpySatellite>());
            GameAssert.RejectedWithoutChange(game, new PlaySpySatellite(P0, spy.InstanceId, rogue.InstanceId));
        }

        [Test]
        public void PlanetSwap_NeverOffersToTakeARoguePlanet_AndRejectsOneTaken()
        {
            var game = RoguePlanetAlone(GameWhere, new[] { Draco }, out var theirRogue);
            var swap = InHand(game, P0, PlanetSwap);
            var draco = game.ViewFor(P0).Tables[P0].Single().Cards.Single();

            CollectionAssert.IsEmpty(game.LegalMoves().PlaysOf(swap).OfType<PlayPlanetSwap>());
            GameAssert.RejectedWithoutChange(game, new PlayPlanetSwap(P0, swap.InstanceId, draco.InstanceId, theirRogue.InstanceId));
        }

        [Test]
        public void PlanetSwap_NeverOffersToGiveARoguePlanet_AndRejectsOneGiven([Values] bool unassigned)
        {
            // P1, on their turn, has a Rogue Planet beside a Draco Planet in Draco, or unassigned, and a Draco Planet of
            // P0's to take.
            var game = GameWhere(new[] { Draco }, new[] { Draco, Rogue, PlanetSwap });
            GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, Draco).InstanceId, StarSystemId.Draco));
            GameAssert.Accepted(game, new EndTurn(P0));
            GameAssert.Accepted(game, new PlacePlanet(P1, InHand(game, P1, Draco).InstanceId, StarSystemId.Draco));
            var ownRogue = InHand(game, P1, Rogue);
            GameAssert.Accepted(game, new PlacePlanet(P1, ownRogue.InstanceId, unassigned ? (StarSystemId?)null : StarSystemId.Draco));
            var swap = InHand(game, P1, PlanetSwap);
            var theirDraco = game.ViewFor(P1).Tables[P0].Single().Cards.Single();

            CollectionAssert.IsEmpty(game.LegalMoves().PlaysOf(swap).OfType<PlayPlanetSwap>().Where(p => p.GivenPlanetId == ownRogue.InstanceId));
            GameAssert.RejectedWithoutChange(game, new PlayPlanetSwap(P1, swap.InstanceId, ownRogue.InstanceId, theirDraco.InstanceId));
        }

        // --- payment ---

        /// <summary>The v0.3 report: Vex, holding only a Rogue Planet, paid nothing. That is the rule.</summary>
        [Test]
        public void APayerWhoseOnlyPlanetIsARoguePlanet_PaysNothing_AndKeepsIt()
        {
            var game = GameWhere(new[] { Bounty }, new[] { Rogue });
            GameAssert.Accepted(game, new EndTurn(P0));
            var rogue = InHand(game, P1, Rogue);
            GameAssert.Accepted(game, new PlacePlanet(P1, rogue.InstanceId, null));
            GameAssert.Accepted(game, new EndTurn(P1));

            var events = GameAssert.AcceptedUnshielded(game, new PlayAction(P0, InHand(game, P0, Bounty).InstanceId, P1)).Events;

            CollectionAssert.IsEmpty(events.OfType<PaymentRequired>());
            var paid = (PaymentMade)events.Last();
            Assert.AreEqual(P1, paid.Payer);
            CollectionAssert.IsEmpty(paid.Cards);
            Assert.IsNull(game.PendingDecision);
            CollectionAssert.AreEqual(new[] { rogue }, game.ViewFor(P1).UnassignedRoguePlanets[P1]);
        }

        // --- System Invasion ---

        [Test]
        public void ARoguePlanet_IsAWildcardOnTheTable_UntilSystemInvasionTakesIt()
        {
            var game = GameWhere(new[] { SystemInvasion }, new[] { Lyra, Rogue });
            GameAssert.Accepted(game, new EndTurn(P0));
            var rogue = InHand(game, P1, Rogue);
            GameAssert.Accepted(game, new PlacePlanet(P1, InHand(game, P1, Lyra).InstanceId, StarSystemId.Lyra));
            GameAssert.Accepted(game, new PlacePlanet(P1, rogue.InstanceId, StarSystemId.Lyra));

            Assert.IsTrue(GroupHolding(game.ViewFor(P0), P1, rogue).IsWildcard(rogue));
        }

        [Test]
        public void SystemInvasion_TakesTheRoguePlanetsOfTheCompleteSystem_WhichAreNoLongerWildcards()
        {
            var game = RoguePlanetInvaded(GameWhere, out var rogue, out var lyra);

            foreach (var viewer in new[] { P0, P1 })
            {
                var group = GroupHolding(game.ViewFor(viewer), P0, rogue);
                Assert.AreEqual(StarSystemId.Lyra, group.System);
                CollectionAssert.AreEquivalent(new[] { lyra, rogue }, group.Cards);
                Assert.IsFalse(group.IsWildcard(rogue));
                Assert.IsFalse(group.IsWildcard(lyra));
            }
            CollectionAssert.IsEmpty(game.ViewFor(P0).Tables[P1]);
        }

        [Test]
        public void ACapturedRoguePlanet_CannotBeMovedBetweenStarSystems()
        {
            var game = RoguePlanetInvaded(GameWhere, out var rogue, out _);

            CollectionAssert.IsEmpty(MovesOf(game, rogue));
            GameAssert.RejectedWithoutChange(game, new MovePlanet(P0, rogue.InstanceId, StarSystemId.Draco));
        }

        [Test]
        public void ACapturedRoguePlanet_StaysInItsStarSystem_WhenItsPlanetGroupLosesItsOtherPlanets()
        {
            var game = RoguePlanetInvaded(GameWhere, out var rogue, out var lyra);
            EndTurn(game, P0);
            // P1's Bounty takes the Lyra Planet, the only card P0 can pay with.
            GameAssert.AcceptedUnshielded(game, new PlayAction(P1, InHand(game, P1, Bounty).InstanceId, P0));
            CollectionAssert.AreEqual(new[] { lyra }, game.LegalMoves().Payment.Cards);
            GameAssert.Accepted(game, new PayDebt(P0, new[] { lyra.InstanceId }));
            EndTurn(game, P1);

            var group = game.ViewFor(P0).Tables[P0].Single();
            Assert.AreEqual(StarSystemId.Lyra, group.System);
            CollectionAssert.AreEqual(new[] { rogue }, group.Cards);
            Assert.IsFalse(group.IsWildcard(rogue));
            CollectionAssert.IsEmpty(game.ViewFor(P0).UnassignedRoguePlanets[P0]);
            CollectionAssert.IsEmpty(MovesOf(game, rogue));
            GameAssert.RejectedWithoutChange(game, new MovePlanet(P0, rogue.InstanceId, StarSystemId.Draco));
        }

        [Test]
        public void ACapturedRoguePlanet_StaysCapturedInAPossibleGame_AndInACopy()
        {
            var game = RoguePlanetInvaded(FullDeckGameWhere, out var rogue, out _);

            foreach (var possible in new[] { Game.Determinize(game.ViewFor(P0), new Pcg32(1)), Game.Determinize(game.ViewFor(P1), new Pcg32(1)), game.Copy(new Pcg32(1)) })
            {
                Assert.IsFalse(GroupHolding(possible.ViewFor(P0), P0, rogue).IsWildcard(rogue));
                CollectionAssert.IsEmpty(MovesOf(possible, rogue));
            }
        }

        // --- AI Players ---

        private static IEnumerable<IPolicy> EveryPolicy() => new IPolicy[]
        {
            new RandomPolicy(new Pcg32(1)),
            new EasyPolicy(new Pcg32(1)),
            new NormalPolicy(),
            new HardPolicy(new Pcg32(1), 2),
        };

        [Test]
        public void AIPlayers_NeverTryToTakeARoguePlanetOnItsOwn()
        {
            foreach (var policy in EveryPolicy())
            {
                var game = RoguePlanetAlone(FullDeckGameWhere, new[] { Draco }, out var rogue);
                var moves = game.LegalMoves();

                var decision = policy.Decide(game.ViewFor(P0), moves);

                var considered = decision.Candidates.Select(c => c.Command).Append(decision.Command);
                Assert.IsFalse(considered.Any(c => c is PlaySpySatellite spy && spy.PlanetId == rogue.InstanceId
                    || c is PlayPlanetSwap swap && swap.TakenPlanetId == rogue.InstanceId), policy.GetType().Name);
                GameAssert.Accepted(game, decision.Command);
            }
        }
    }
}
