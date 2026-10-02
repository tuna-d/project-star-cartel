using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    /// <summary>Spy Satellite and Planet Swap, the actions that move single Planets between players.</summary>
    public class SpySatelliteAndPlanetSwapTests
    {
        private static readonly CardDefinition[] Nothing = new CardDefinition[0];

        // --- arranging ---

        /// <summary>Places a Planet from the player's hand: a Planet or Dual Planet in its first Star System, a Rogue Planet in Draco.</summary>
        private static void Place(Game game, PlayerId player, CardDefinition planet)
        {
            var system = planet.Kind == CardKind.RoguePlanet ? StarSystemId.Draco : planet.Systems[0];
            GameAssert.Accepted(game, new PlacePlanet(player, InHand(game, player, planet).InstanceId, system));
        }

        /// <summary>
        /// A two-player game at P0's second turn: P0 placed <paramref name="p0Planets"/> and P1 placed
        /// <paramref name="p1Planets"/> (up to three each) on their first turns, and P0 holds a Spy Satellite and a Planet Swap.
        /// </summary>
        private static Game Ready(CardDefinition[] p0Planets, params CardDefinition[] p1Planets)
        {
            var game = GameWhere(p0Planets.Concat(new[] { SpySatellite, PlanetSwap }).ToArray(), p1Planets);
            foreach (var planet in p0Planets) Place(game, P0, planet);
            GameAssert.Accepted(game, new EndTurn(P0));
            foreach (var planet in p1Planets) Place(game, P1, planet);
            GameAssert.Accepted(game, new EndTurn(P1));
            return game;
        }

        /// <summary>Plays a Money card from the player's hand into their Vault, so their hand stays within seven at the end of the turn.</summary>
        private static void BankFiller(Game game, PlayerId player)
        {
            var filler = game.ViewFor(player).Hand.First(c => c.Definition.Kind == CardKind.Money);
            GameAssert.Accepted(game, new PlayToVault(player, filler.InstanceId));
        }

        private static Card OnTable(Game game, PlayerId player, CardDefinition definition, int skip = 0) =>
            TableCards(game, player).Where(c => c.Definition == definition).Skip(skip).First();

        private static IEnumerable<Card> TableCards(Game game, PlayerId player) =>
            game.ViewFor(player).Tables[player].SelectMany(g => g.Cards);

        private static PlaySpySatellite Spy(Game game, Card planet) =>
            new PlaySpySatellite(P0, InHand(game, P0, SpySatellite).InstanceId, planet.InstanceId);

        private static PlayPlanetSwap Swap(Game game, Card given, Card taken) =>
            new PlayPlanetSwap(P0, InHand(game, P0, PlanetSwap).InstanceId, given.InstanceId, taken.InstanceId);

        private static PlaceReceivedPlanets PlaceReceived(PlayerId player, Card planet, StarSystemId system) =>
            new PlaceReceivedPlanets(player, new Dictionary<int, StarSystemId> { [planet.InstanceId] = system });

        // --- Spy Satellite ---

        [Test]
        public void SpySatellite_TakesAPlanetFromAnOpponentsSystemThatIsNotComplete()
        {
            var game = Ready(Nothing, Draco, Phoenix);
            var spy = InHand(game, P0, SpySatellite);
            var draco = OnTable(game, P1, Draco);

            var events = GameAssert.AcceptedUnshielded(game, new PlaySpySatellite(P0, spy.InstanceId, draco.InstanceId)).Events;

            Assert.AreEqual(4, events.Count);
            Assert.AreSame(spy, ((ActionPlayed)events[0]).Card);
            Assert.AreSame(draco, ((ShieldDecisionRequired)events[1]).Action.Planet);
            Assert.IsInstanceOf<ActionAccepted>(events[2]);
            var stolen = (PlanetStolen)events[3];
            Assert.AreEqual(P0, stolen.Player);
            Assert.AreEqual(P1, stolen.Victim);
            Assert.AreSame(draco, stolen.Card);
            Assert.AreEqual(StarSystemId.Draco, stolen.System);

            CollectionAssert.AreEqual(new[] { draco }, TableCards(game, P0));
            CollectionAssert.AreEqual(new[] { Phoenix }, TableCards(game, P1).Select(c => c.Definition));
            var view = game.ViewFor(P0);
            CollectionAssert.DoesNotContain(view.Hand, spy);
            Assert.AreEqual(1, view.DiscardPileSize);
            Assert.AreEqual(1, view.PlaysThisTurn);
            Assert.IsNull(game.PendingDecision);
        }

        [Test]
        public void SpySatellite_OnAPlanetInACompleteSystem_IsRejected()
        {
            var game = Ready(Nothing, Lyra, Lyra);

            GameAssert.RejectedWithoutChange(game, Spy(game, OnTable(game, P1, Lyra)));
            GameAssert.RejectedWithoutChange(game, Spy(game, OnTable(game, P1, Lyra, 1)));
        }

        [Test]
        public void SpySatellite_TakesAPlanetBeyondACompleteSystem_AndLeavesTheCompleteSystem()
        {
            // P1's three Phoenix Planets form a Complete System and a second Planet Group of one.
            var game = Ready(Nothing, Phoenix, Phoenix, Phoenix);
            var groups = game.ViewFor(P1).Tables[P1];
            var extra = groups[1].Cards.Single();

            GameAssert.RejectedWithoutChange(game, Spy(game, groups[0].Cards[0]));
            GameAssert.AcceptedUnshielded(game, Spy(game, extra));

            Assert.IsTrue(game.ViewFor(P1).Tables[P1].Single().IsComplete);
            CollectionAssert.AreEqual(new[] { extra }, TableCards(game, P0));
        }

        [Test]
        public void SpySatellite_WithoutAnOpponentsPlanetAsItsTarget_IsRejected()
        {
            var game = Ready(new[] { Draco }, Draco);
            var spy = InHand(game, P0, SpySatellite);

            GameAssert.RejectedWithoutChange(game, Spy(game, OnTable(game, P0, Draco)));
            GameAssert.RejectedWithoutChange(game, Spy(game, InHand(game, P0, PlanetSwap)));
            GameAssert.RejectedWithoutChange(game, new PlaySpySatellite(P0, spy.InstanceId, -1));
            GameAssert.RejectedWithoutChange(game, new PlayAction(P0, spy.InstanceId, P1));
            GameAssert.RejectedWithoutChange(game, new PlaySpySatellite(P0, InHand(game, P0, PlanetSwap).InstanceId,
                OnTable(game, P1, Draco).InstanceId));
        }

        [Test]
        public void SpySatellite_AsTheFourthPlay_IsRejected()
        {
            var game = Ready(Nothing, Draco);
            for (var i = 0; i < CoreInfo.MaxPlaysPerTurn; i++) BankFiller(game, P0);

            GameAssert.RejectedWithoutChange(game, Spy(game, OnTable(game, P1, Draco)));
        }

        [Test]
        public void SpySatellite_OnADualPlanet_WaitsForTheThiefToChooseItsStarSystem_ThenTheTurnGoesOn()
        {
            var game = Ready(Nothing, PhoenixOrion);
            var dual = OnTable(game, P1, PhoenixOrion);

            var events = GameAssert.AcceptedUnshielded(game, Spy(game, dual)).Events;

            Assert.AreSame(dual, events.OfType<PlanetStolen>().Single().Card);
            var required = (PlacementRequired)events.Last();
            Assert.AreEqual(P0, required.Player);
            CollectionAssert.AreEqual(new[] { dual }, required.Cards);
            Assert.AreEqual(P0, ((PlacementDecision)game.PendingDecision).Player);
            CollectionAssert.IsEmpty(TableCards(game, P0));
            CollectionAssert.IsEmpty(TableCards(game, P1));
            GameAssert.RejectedWithoutChange(game, new EndTurn(P0));
            GameAssert.RejectedWithoutChange(game, PlaceReceived(P0, dual, StarSystemId.Draco));

            var placed = GameAssert.Accepted(game, PlaceReceived(P0, dual, StarSystemId.Orion)).Events;

            Assert.AreEqual(StarSystemId.Orion, ((PlanetPlaced)placed.Single()).System);
            Assert.IsNull(game.PendingDecision);
            Assert.AreEqual(StarSystemId.Orion, game.ViewFor(P0).Tables[P0].Single().System);
            GameAssert.Accepted(game, new PlayToVault(P0, InHand(game, P0, PlanetSwap).InstanceId));
        }

        [Test]
        public void SpySatellite_OnARoguePlanet_LetsTheThiefPlaceItInAnyStarSystem()
        {
            var game = Ready(Nothing, Rogue);
            var rogue = OnTable(game, P1, Rogue);
            GameAssert.AcceptedUnshielded(game, Spy(game, rogue));

            GameAssert.Accepted(game, PlaceReceived(P0, rogue, StarSystemId.Cassiopeia));

            Assert.AreEqual(StarSystemId.Cassiopeia, game.ViewFor(P0).Tables[P0].Single().System);
        }

        [Test]
        public void SpySatellite_TakingThePlanetThatCompletesAThirdSystem_WinsImmediately()
        {
            // P0 completes Lyra and Draco over two turns and holds one Phoenix Planet; P1 holds the other.
            var game = GameWhere(new[] { Lyra, Lyra, Draco, Draco, Phoenix, SpySatellite }, new[] { Phoenix });
            Place(game, P0, Lyra);
            Place(game, P0, Lyra);
            Place(game, P0, Draco);
            GameAssert.Accepted(game, new EndTurn(P0));
            Place(game, P1, Phoenix);
            GameAssert.Accepted(game, new EndTurn(P1));
            Place(game, P0, Draco);
            Place(game, P0, Phoenix);

            var events = GameAssert.AcceptedUnshielded(game, Spy(game, OnTable(game, P1, Phoenix))).Events;

            CollectionAssert.AreEqual(new[] { P0 }, ((GameEnded)events.Last()).Outcome.Winners);
            CollectionAssert.AreEqual(new[] { P0 }, game.Outcome.Winners);
        }

        // --- Planet Swap ---

        [Test]
        public void PlanetSwap_TradesOneOfThePlayersPlanetsForAnOpponentsPlanet()
        {
            var game = Ready(new[] { Draco }, Phoenix);
            var swap = InHand(game, P0, PlanetSwap);
            var draco = OnTable(game, P0, Draco);
            var phoenix = OnTable(game, P1, Phoenix);

            var events = GameAssert.AcceptedUnshielded(game,
                new PlayPlanetSwap(P0, swap.InstanceId, draco.InstanceId, phoenix.InstanceId)).Events;

            Assert.AreEqual(4, events.Count);
            Assert.AreSame(swap, ((ActionPlayed)events[0]).Card);
            Assert.IsInstanceOf<ShieldDecisionRequired>(events[1]);
            Assert.IsInstanceOf<ActionAccepted>(events[2]);
            var swapped = (PlanetsSwapped)events[3];
            Assert.AreEqual(P0, swapped.Player);
            Assert.AreEqual(P1, swapped.Opponent);
            Assert.AreSame(draco, swapped.Given);
            Assert.AreEqual(StarSystemId.Draco, swapped.GivenFrom);
            Assert.AreSame(phoenix, swapped.Taken);
            Assert.AreEqual(StarSystemId.Phoenix, swapped.TakenFrom);

            CollectionAssert.AreEqual(new[] { phoenix }, TableCards(game, P0));
            CollectionAssert.AreEqual(new[] { draco }, TableCards(game, P1));
            var view = game.ViewFor(P0);
            CollectionAssert.DoesNotContain(view.Hand, swap);
            Assert.AreEqual(1, view.DiscardPileSize);
            Assert.AreEqual(1, view.PlaysThisTurn);
            Assert.IsNull(game.PendingDecision);
        }

        [Test]
        public void PlanetSwap_WithEitherPlanetInACompleteSystem_IsRejected()
        {
            var game = Ready(new[] { Lyra, Lyra, Draco }, Draco, Draco, Phoenix);

            GameAssert.RejectedWithoutChange(game, Swap(game, OnTable(game, P0, Lyra), OnTable(game, P1, Phoenix)));
            GameAssert.RejectedWithoutChange(game, Swap(game, OnTable(game, P0, Draco), OnTable(game, P1, Draco)));
        }

        [Test]
        public void PlanetSwap_WithoutOneOfThePlayersPlanetsAndOneOfAnOpponents_IsRejected()
        {
            var game = Ready(new[] { Draco }, Phoenix, Draco);
            var swap = InHand(game, P0, PlanetSwap);
            var ownDraco = OnTable(game, P0, Draco);
            var theirDraco = OnTable(game, P1, Draco);
            var theirPhoenix = OnTable(game, P1, Phoenix);

            GameAssert.RejectedWithoutChange(game, Swap(game, theirPhoenix, ownDraco));
            GameAssert.RejectedWithoutChange(game, Swap(game, theirPhoenix, theirDraco));
            GameAssert.RejectedWithoutChange(game, Swap(game, ownDraco, ownDraco));
            GameAssert.RejectedWithoutChange(game, Swap(game, ownDraco, InHand(game, P0, SpySatellite)));
            GameAssert.RejectedWithoutChange(game, new PlayAction(P0, swap.InstanceId, P1));
            GameAssert.RejectedWithoutChange(game, new PlayPlanetSwap(P0, InHand(game, P0, SpySatellite).InstanceId,
                ownDraco.InstanceId, theirPhoenix.InstanceId));
        }

        [Test]
        public void PlanetSwap_GivingADualPlanet_WaitsForTheOpponentToChooseItsStarSystem_ThenTheTurnGoesOn()
        {
            var game = Ready(new[] { PhoenixOrion }, Draco);
            var dual = OnTable(game, P0, PhoenixOrion);
            var draco = OnTable(game, P1, Draco);

            var events = GameAssert.AcceptedUnshielded(game, Swap(game, dual, draco)).Events;

            var required = (PlacementRequired)events.Last();
            Assert.AreEqual(P1, required.Player);
            CollectionAssert.AreEqual(new[] { dual }, required.Cards);
            Assert.AreEqual(P1, game.PendingDecision.Player);
            CollectionAssert.AreEqual(new[] { draco }, TableCards(game, P0));
            CollectionAssert.IsEmpty(TableCards(game, P1));
            GameAssert.RejectedWithoutChange(game, new EndTurn(P0));
            GameAssert.RejectedWithoutChange(game, PlaceReceived(P0, dual, StarSystemId.Orion));

            GameAssert.Accepted(game, PlaceReceived(P1, dual, StarSystemId.Orion));

            Assert.IsNull(game.PendingDecision);
            Assert.AreEqual(StarSystemId.Orion, game.ViewFor(P1).Tables[P1].Single().System);
            Assert.AreEqual(P0, game.ActivePlayer);
            GameAssert.Accepted(game, new PlayToVault(P0, InHand(game, P0, SpySatellite).InstanceId));
        }

        [Test]
        public void PlacingReceivedWildcardPlanets_UsesNoPlay_OnTheirOwnOrAnotherPlayersTurn()
        {
            var game = Ready(new[] { PhoenixOrion }, Rogue);
            var dual = OnTable(game, P0, PhoenixOrion);
            var rogue = OnTable(game, P1, Rogue);
            GameAssert.AcceptedUnshielded(game, Swap(game, dual, rogue));
            Assert.AreEqual(1, game.ViewFor(P0).PlaysThisTurn);

            GameAssert.Accepted(game, PlaceReceived(P0, rogue, StarSystemId.Cygnus));
            GameAssert.Accepted(game, PlaceReceived(P1, dual, StarSystemId.Orion));

            Assert.AreEqual(1, game.ViewFor(P0).PlaysThisTurn);
        }

        [Test]
        public void PlanetSwap_OfTwoWildcardPlanets_AsksThePlayerFirst_ThenTheOpponent()
        {
            var game = Ready(new[] { PhoenixOrion }, Rogue);
            var dual = OnTable(game, P0, PhoenixOrion);
            var rogue = OnTable(game, P1, Rogue);

            var events = GameAssert.AcceptedUnshielded(game, Swap(game, dual, rogue)).Events;

            var required = (PlacementRequired)events.Last();
            Assert.AreEqual(P0, required.Player);
            CollectionAssert.AreEqual(new[] { rogue }, required.Cards);
            GameAssert.RejectedWithoutChange(game, PlaceReceived(P1, dual, StarSystemId.Orion));

            events = GameAssert.Accepted(game, PlaceReceived(P0, rogue, StarSystemId.Cygnus)).Events;

            Assert.AreSame(rogue, ((PlanetPlaced)events[0]).Card);
            required = (PlacementRequired)events.Last();
            Assert.AreEqual(P1, required.Player);
            CollectionAssert.AreEqual(new[] { dual }, required.Cards);

            GameAssert.Accepted(game, PlaceReceived(P1, dual, StarSystemId.Orion));

            Assert.IsNull(game.PendingDecision);
            Assert.AreEqual(StarSystemId.Cygnus, game.ViewFor(P0).Tables[P0].Single().System);
            Assert.AreEqual(StarSystemId.Orion, game.ViewFor(P1).Tables[P1].Single().System);
        }

        [Test]
        public void PlanetSwap_GivingTheOpponentTheirThirdSystem_MakesThemWinImmediately()
        {
            // P1 completes Lyra and Draco and holds a Phoenix and an Orion Planet; P0 trades them a second Phoenix
            // Planet for the Orion one.
            var game = GameWhere(new[] { Phoenix, PlanetSwap }, new[] { Lyra, Lyra, Draco, Draco, Phoenix, Orion });
            Place(game, P0, Phoenix);
            GameAssert.Accepted(game, new EndTurn(P0));
            Place(game, P1, Lyra);
            Place(game, P1, Lyra);
            Place(game, P1, Draco);
            GameAssert.Accepted(game, new EndTurn(P1));
            BankFiller(game, P0);
            GameAssert.Accepted(game, new EndTurn(P0));
            Place(game, P1, Draco);
            Place(game, P1, Phoenix);
            Place(game, P1, Orion);
            GameAssert.Accepted(game, new EndTurn(P1));

            var events = GameAssert.AcceptedUnshielded(game, Swap(game, OnTable(game, P0, Phoenix), OnTable(game, P1, Orion))).Events;

            CollectionAssert.AreEqual(new[] { P1 }, ((GameEnded)events.Last()).Outcome.Winners);
            CollectionAssert.AreEqual(new[] { P1 }, game.Outcome.Winners);
        }

        [Test]
        public void PlanetSwap_ThatWinsTheGame_LeavesNoPlacementOpen_AndTheGivenWildcardKeepsItsStarSystem()
        {
            // P0 completes Lyra and Draco, holds one Phoenix Planet and a Rogue Planet in Orion, and trades the Rogue
            // Planet for P1's Phoenix Planet.
            var game = GameWhere(new[] { Lyra, Lyra, Draco, Draco, Phoenix, Rogue, PlanetSwap }, new[] { Phoenix });
            Place(game, P0, Lyra);
            Place(game, P0, Lyra);
            Place(game, P0, Phoenix);
            GameAssert.Accepted(game, new EndTurn(P0));
            Place(game, P1, Phoenix);
            GameAssert.Accepted(game, new EndTurn(P1));
            Place(game, P0, Draco);
            Place(game, P0, Draco);
            var rogue = InHand(game, P0, Rogue);
            GameAssert.Accepted(game, new PlacePlanet(P0, rogue.InstanceId, StarSystemId.Orion));
            GameAssert.Accepted(game, new EndTurn(P0));
            BankFiller(game, P1);
            GameAssert.Accepted(game, new EndTurn(P1));

            var events = GameAssert.AcceptedUnshielded(game, Swap(game, rogue, OnTable(game, P1, Phoenix))).Events;

            CollectionAssert.AreEqual(new[] { P0 }, ((GameEnded)events.Last()).Outcome.Winners);
            CollectionAssert.IsEmpty(events.OfType<PlacementRequired>());
            Assert.IsNull(game.PendingDecision);
            var group = game.ViewFor(P1).Tables[P1].Single();
            Assert.AreEqual(StarSystemId.Orion, group.System);
            CollectionAssert.AreEqual(new[] { rogue }, group.Cards);
        }
    }
}
