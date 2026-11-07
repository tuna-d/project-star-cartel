using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    /// <summary>
    /// The house rule that a received Planet can be placed on an Unassigned Rogue Planet (ADR-0004): when a Planet
    /// changes hands, its Planet Group has room and the receiver has an Unassigned Rogue Planet, the receiver is asked,
    /// once for each such Planet, whether one Rogue Planet joins it. Answering uses no play.
    /// </summary>
    public class ReceivedPlanetTests
    {
        // Draco, Lyra and Phoenix need two Planets to be complete, Orion four.

        // --- arranging ---

        private static Card PlayUnassigned(Game game, PlayerId player, int skip = 0)
        {
            var rogue = InHand(game, player, Rogue, skip);
            GameAssert.Accepted(game, new PlacePlanet(player, rogue.InstanceId, null));
            return rogue;
        }

        private static Card Place(Game game, PlayerId player, CardDefinition planet)
        {
            var card = InHand(game, player, planet);
            GameAssert.Accepted(game, new PlacePlanet(player, card.InstanceId, planet.Systems[0]));
            return card;
        }

        private static Card[] Unassigned(Game game, PlayerId owner) => game.ViewFor(owner).UnassignedRoguePlanets[owner].ToArray();

        private static RoguePlanetDecision Asked(Game game, PlayerId player, Card planet, StarSystemId system)
        {
            var decision = game.PendingDecision as RoguePlanetDecision;
            Assert.IsNotNull(decision, $"Expected a Rogue Planet decision, but {game.PendingDecision?.ToString() ?? "none"} is pending.");
            Assert.AreEqual(player, decision.Player);
            Assert.AreEqual(planet, decision.Planet);
            Assert.AreEqual(system, decision.System);
            return decision;
        }

        private static GameResult Answer(Game game, PlayerId player, bool onUnassignedRoguePlanet) =>
            GameAssert.Accepted(game, new PlaceReceivedPlanet(player, onUnassignedRoguePlanet));

        /// <summary>
        /// A two-player game at P0's second turn: P0 laid two Unassigned Rogue Planets and holds a Spy Satellite; P1
        /// placed an Orion Planet.
        /// </summary>
        private static Game SpySatelliteWithTwoRoguePlanets(out Card first, out Card second, out Card orion)
        {
            var game = GameWhere(new[] { Rogue, Rogue, SpySatellite }, new[] { Orion });
            first = PlayUnassigned(game, P0);
            second = PlayUnassigned(game, P0);
            GameAssert.Accepted(game, new EndTurn(P0));
            orion = Place(game, P1, Orion);
            GameAssert.Accepted(game, new EndTurn(P1));
            return game;
        }

        private static GameResult StealOrion(Game game, Card orion) =>
            GameAssert.AcceptedUnshielded(game, new PlaySpySatellite(P0, InHand(game, P0, SpySatellite).InstanceId, orion.InstanceId));

        /// <summary>
        /// A two-player game in which P1 has just been made to pay P0's Bounty: P0 laid <paramref name="rogues"/>
        /// Unassigned Rogue Planets, P1 placed an Orion and a Draco Planet and holds nothing else to pay with.
        /// </summary>
        private static Game BountyOnOrionAndDraco(int rogues, out Card orion, out Card draco)
        {
            var game = GameWhere(Enumerable.Repeat(Rogue, rogues).Append(Bounty).ToArray(), new[] { Orion, Draco });
            for (var i = 0; i < rogues; i++) PlayUnassigned(game, P0);
            GameAssert.Accepted(game, new EndTurn(P0));
            orion = Place(game, P1, Orion);
            draco = Place(game, P1, Draco);
            GameAssert.Accepted(game, new EndTurn(P1));
            GameAssert.AcceptedUnshielded(game, new PlayAction(P0, InHand(game, P0, Bounty).InstanceId, P1));
            Assert.IsInstanceOf<PaymentDecision>(game.PendingDecision);
            return game;
        }

        // --- Spy Satellite ---

        [Test]
        public void AStolenPlanet_WithRoomInItsGroup_AsksTheThief()
        {
            var game = SpySatelliteWithTwoRoguePlanets(out _, out _, out var orion);

            var events = StealOrion(game, orion).Events;

            Asked(game, P0, orion, StarSystemId.Orion);
            var required = events.OfType<RoguePlanetDecisionRequired>().Single();
            Assert.AreEqual(P0, required.Player);
            Assert.AreEqual(orion, required.Planet);
            Assert.AreEqual(StarSystemId.Orion, required.System);
            // The Planet has already joined its Star System; only the Rogue Planet waits on the answer.
            CollectionAssert.AreEqual(new[] { orion }, game.ViewFor(P0).Tables[P0].Single().Cards);
            var moves = game.LegalMoves();
            Assert.AreEqual(P0, moves.Player);
            CollectionAssert.AreEquivalent(new[] { true, false },
                moves.Commands.Cast<PlaceReceivedPlanet>().Select(c => c.OnUnassignedRoguePlanet));
            Assert.IsTrue(moves.Commands.All(c => c.Player == P0));
        }

        [Test]
        public void PlacingTheStolenPlanetOnARoguePlanet_AssignsOne_AndUsesNoPlay()
        {
            var game = SpySatelliteWithTwoRoguePlanets(out var first, out var second, out var orion);
            StealOrion(game, orion);

            var events = Answer(game, P0, true).Events;

            var group = game.ViewFor(P0).Tables[P0].Single();
            CollectionAssert.AreEqual(new[] { orion, first }, group.Cards);
            Assert.IsTrue(group.IsWildcard(first));
            CollectionAssert.AreEqual(new[] { second }, Unassigned(game, P0));
            var assigned = events.OfType<RoguePlanetAssigned>().Single();
            Assert.AreEqual(P0, assigned.Player);
            Assert.AreEqual(StarSystemId.Orion, assigned.System);
            Assert.AreEqual(first, assigned.Card);
            Assert.IsNull(game.PendingDecision);
            Assert.AreEqual(1, game.ViewFor(P0).PlaysThisTurn);
        }

        [Test]
        public void PlacingTheStolenPlanetAsUsual_LeavesTheRoguePlanetsUnassigned()
        {
            var game = SpySatelliteWithTwoRoguePlanets(out var first, out var second, out var orion);
            StealOrion(game, orion);

            var events = Answer(game, P0, false).Events;

            CollectionAssert.IsEmpty(events);
            CollectionAssert.AreEqual(new[] { orion }, game.ViewFor(P0).Tables[P0].Single().Cards);
            CollectionAssert.AreEqual(new[] { first, second }, Unassigned(game, P0));
            Assert.IsNull(game.PendingDecision);
            Assert.AreEqual(1, game.ViewFor(P0).PlaysThisTurn);
        }

        [Test]
        public void NoQuestion_WhenTheReceivedPlanetsGroupHasNoRoom()
        {
            // P0's Lyra Planet and the stolen one complete Lyra.
            var game = GameWhere(new[] { Lyra, Rogue, SpySatellite }, new[] { Lyra });
            Place(game, P0, Lyra);
            PlayUnassigned(game, P0);
            GameAssert.Accepted(game, new EndTurn(P0));
            var lyra = Place(game, P1, Lyra);
            GameAssert.Accepted(game, new EndTurn(P1));

            var events = GameAssert.AcceptedUnshielded(game,
                new PlaySpySatellite(P0, InHand(game, P0, SpySatellite).InstanceId, lyra.InstanceId)).Events;

            Assert.IsNull(game.PendingDecision);
            CollectionAssert.IsEmpty(events.OfType<RoguePlanetDecisionRequired>());
            Assert.IsTrue(game.ViewFor(P0).Tables[P0].Single().IsComplete);
        }

        [Test]
        public void NoQuestion_WithoutAnUnassignedRoguePlanet()
        {
            var game = GameWhere(new[] { SpySatellite }, new[] { Orion });
            GameAssert.Accepted(game, new EndTurn(P0));
            var orion = Place(game, P1, Orion);
            GameAssert.Accepted(game, new EndTurn(P1));

            StealOrion(game, orion);

            Assert.IsNull(game.PendingDecision);
        }

        [Test]
        public void OnlyTheReceiver_MayAnswer_AndOnlyWhileAsked()
        {
            var game = SpySatelliteWithTwoRoguePlanets(out _, out _, out var orion);
            GameAssert.RejectedWithoutChange(game, new PlaceReceivedPlanet(P0, true));
            StealOrion(game, orion);

            GameAssert.RejectedWithoutChange(game, new PlaceReceivedPlanet(P1, true));
            GameAssert.RejectedWithoutChange(game, new EndTurn(P0));
        }

        // --- payment ---

        [Test]
        public void APaymentOfTwoPlanets_AsksForEach_InTurn()
        {
            var game = BountyOnOrionAndDraco(2, out var orion, out var draco);

            var events = GameAssert.Accepted(game, new PayDebt(P1, new[] { orion.InstanceId, draco.InstanceId })).Events;

            Assert.AreEqual(1, events.OfType<RoguePlanetDecisionRequired>().Count());
            Asked(game, P0, orion, StarSystemId.Orion);
            var first = Unassigned(game, P0)[0];

            events = Answer(game, P0, true).Events;

            Assert.AreEqual(first, events.OfType<RoguePlanetAssigned>().Single().Card);
            Asked(game, P0, draco, StarSystemId.Draco);

            Answer(game, P0, false);

            Assert.IsNull(game.PendingDecision);
            Assert.AreEqual(1, Unassigned(game, P0).Length);
            Assert.AreEqual(1, game.ViewFor(P0).PlaysThisTurn);
        }

        [Test]
        public void APaymentOfTwoPlanets_AsksNothingMore_OnceNoUnassignedRoguePlanetIsLeft()
        {
            var game = BountyOnOrionAndDraco(1, out var orion, out var draco);
            GameAssert.Accepted(game, new PayDebt(P1, new[] { orion.InstanceId, draco.InstanceId }));
            Asked(game, P0, orion, StarSystemId.Orion);

            var events = Answer(game, P0, true).Events;

            CollectionAssert.IsEmpty(events.OfType<RoguePlanetDecisionRequired>());
            Assert.IsNull(game.PendingDecision);
            CollectionAssert.IsEmpty(Unassigned(game, P0));
        }

        [Test]
        public void ACopy_KeepsTheQuestionsStillToBeAsked()
        {
            var game = BountyOnOrionAndDraco(2, out var orion, out var draco);
            GameAssert.Accepted(game, new PayDebt(P1, new[] { orion.InstanceId, draco.InstanceId }));

            var copy = game.Copy(new Pcg32(1));

            Asked(copy, P0, orion, StarSystemId.Orion);
            Answer(copy, P0, false);
            Asked(copy, P0, draco, StarSystemId.Draco);
            CollectionAssert.AreEqual(new[] { draco }, game.ViewFor(P1).ReceivedPlanets.Select(d => d.Planet));
        }

        [Test]
        public void ThePaymentOfOneTarget_IsAskedAbout_BeforeTheNextTargetOfTheAction()
        {
            var game = GameWhere(new[] { Rogue, GalacticGala }, new[] { Orion }, new[] { Money1 });
            PlayUnassigned(game, P0);
            GameAssert.Accepted(game, new EndTurn(P0));
            var orion = Place(game, P1, Orion);
            GameAssert.Accepted(game, new EndTurn(P1));
            GameAssert.Accepted(game, new PlayToVault(P2, InHand(game, P2, Money1).InstanceId));
            GameAssert.Accepted(game, new EndTurn(P2));
            GameAssert.AcceptedUnshielded(game, new PlayAction(P0, InHand(game, P0, GalacticGala).InstanceId));
            GameAssert.Accepted(game, new PayDebt(P1, new[] { orion.InstanceId }));
            Asked(game, P0, orion, StarSystemId.Orion);

            var events = Answer(game, P0, true).Events;

            var shield = (ShieldDecision)game.PendingDecision;
            Assert.AreEqual(P2, shield.Player);
            Assert.AreEqual(P2, events.OfType<ShieldDecisionRequired>().Single().Player);
        }

        // --- Planet Swap ---

        [Test]
        public void PlanetSwapsVictim_IsAskedOnTheOtherPlayersTurn_ThenThatTurnGoesOn()
        {
            var game = GameWhere(new[] { Orion, PlanetSwap }, new[] { Rogue, Draco });
            var orion = Place(game, P0, Orion);
            GameAssert.Accepted(game, new EndTurn(P0));
            var rogue = PlayUnassigned(game, P1);
            var draco = Place(game, P1, Draco);
            GameAssert.Accepted(game, new EndTurn(P1));

            GameAssert.AcceptedUnshielded(game,
                new PlayPlanetSwap(P0, InHand(game, P0, PlanetSwap).InstanceId, orion.InstanceId, draco.InstanceId));

            Asked(game, P1, orion, StarSystemId.Orion);
            Assert.AreEqual(P0, game.ActivePlayer);
            Assert.AreEqual(P1, game.LegalMoves().Player);

            Answer(game, P1, true);

            CollectionAssert.AreEqual(new[] { orion, rogue }, game.ViewFor(P1).Tables[P1].Single().Cards);
            Assert.IsNull(game.PendingDecision);
            Assert.AreEqual(P0, game.LegalMoves().Player);
            Assert.AreEqual(1, game.ViewFor(P0).PlaysThisTurn);
        }

        // --- Determinization ---

        [Test]
        public void APossibleGame_KeepsTheQuestion()
        {
            var game = FullDeckGameWhere(new[] { Rogue, Rogue, SpySatellite }, new[] { Orion });
            PlayUnassigned(game, P0);
            PlayUnassigned(game, P0);
            GameAssert.Accepted(game, new EndTurn(P0));
            var orion = Place(game, P1, Orion);
            GameAssert.Accepted(game, new EndTurn(P1));
            StealOrion(game, orion);

            foreach (var viewer in new[] { P0, P1 })
            {
                var possible = Game.Determinize(game.ViewFor(viewer), new Pcg32(1));
                Asked(possible, P0, orion, StarSystemId.Orion);
                Answer(possible, P0, true);
                Assert.AreEqual(2, possible.ViewFor(P0).Tables[P0].Single().Cards.Count);
            }
        }
    }
}
