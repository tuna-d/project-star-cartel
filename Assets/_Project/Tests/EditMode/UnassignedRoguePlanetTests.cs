using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    /// <summary>
    /// The house rule that a Rogue Planet can lie unassigned (ADR-0004): outside every Star System, alone or with others,
    /// never complete and demanding no Tax, until a Planet placed on one assigns that one to its Star System.
    /// </summary>
    public class UnassignedRoguePlanetTests
    {
        // Draco, Lyra and Phoenix need two Planets to be complete, Orion four.

        // --- arranging ---

        /// <summary>Plays a Rogue Planet from the player's hand onto their table, unassigned.</summary>
        private static Card PlayUnassigned(Game game, PlayerId player, int skip = 0)
        {
            var rogue = InHand(game, player, Rogue, skip);
            GameAssert.Accepted(game, new PlacePlanet(player, rogue.InstanceId, null));
            return rogue;
        }

        private static Card Place(Game game, PlayerId player, CardDefinition planet, StarSystemId? system = null)
        {
            var card = InHand(game, player, planet);
            GameAssert.Accepted(game, new PlacePlanet(player, card.InstanceId, system ?? planet.Systems[0]));
            return card;
        }

        private static IReadOnlyList<Card> Unassigned(Game game, PlayerId owner, PlayerId? viewer = null) =>
            game.ViewFor(viewer ?? owner).UnassignedRoguePlanets[owner];

        private static IEnumerable<MovePlanet> MovesOf(Game game, Card planet) =>
            game.LegalMoves().Commands.OfType<MovePlanet>().Where(m => m.CardId == planet.InstanceId);

        /// <summary>
        /// A two-player game at P0's second turn in which P1 holds an Orion Planet and a Rogue Planet together in Orion,
        /// and P0 holds <paramref name="p0Cards"/>.
        /// </summary>
        private static Game RoguePlanetWithAnOrionPlanet(CardDefinition[] p0Cards, out Card rogue, out Card orion)
        {
            var game = GameWhere(p0Cards, new[] { Orion, Rogue });
            GameAssert.Accepted(game, new EndTurn(P0));
            orion = Place(game, P1, Orion);
            rogue = Place(game, P1, Rogue, StarSystemId.Orion);
            GameAssert.Accepted(game, new EndTurn(P1));
            return game;
        }

        // --- playing a Rogue Planet ---

        [Test]
        public void PlayingARoguePlanet_OffersUnassigned_AndEveryStarSystemWhereAPlanetHasRoomForIt()
        {
            // P0 completed Lyra and placed a Draco Planet on their first turn.
            var game = GameWhereP0Holds(Lyra, Lyra, Draco, Rogue);
            Place(game, P0, Lyra);
            Place(game, P0, Lyra);
            Place(game, P0, Draco);
            EndTurnDiscardingFiller(game, P0);
            EndTurnDiscardingFiller(game, P1);
            var rogue = InHand(game, P0, Rogue);

            var systems = game.LegalMoves().PlaysOf(rogue).Cast<PlacePlanet>().Select(p => p.System);

            CollectionAssert.AreEquivalent(new StarSystemId?[] { null, StarSystemId.Draco }, systems);
        }

        [Test]
        public void ARoguePlanet_CannotJoinAStarSystemWithoutAPlanet_OrOnlyComplete()
        {
            var game = GameWhereP0Holds(Lyra, Lyra, Rogue);
            Place(game, P0, Lyra);
            Place(game, P0, Lyra);
            var rogue = InHand(game, P0, Rogue);

            GameAssert.RejectedWithoutChange(game, new PlacePlanet(P0, rogue.InstanceId, StarSystemId.Draco));
            GameAssert.RejectedWithoutChange(game, new PlacePlanet(P0, rogue.InstanceId, StarSystemId.Lyra));
        }

        [Test]
        public void ARoguePlanetPlayedUnassigned_LiesOutsideEveryStarSystem_ForEveryone_AndUsesAPlay()
        {
            var game = GameWhereP0Holds(Rogue);
            var rogue = InHand(game, P0, Rogue);

            var events = GameAssert.Accepted(game, new PlacePlanet(P0, rogue.InstanceId, null)).Events;

            var placed = (PlanetPlaced)events.Single();
            Assert.AreEqual(rogue, placed.Card);
            Assert.IsNull(placed.System);
            foreach (var viewer in new[] { P0, P1 })
            {
                CollectionAssert.AreEqual(new[] { rogue }, Unassigned(game, P0, viewer));
                CollectionAssert.IsEmpty(game.ViewFor(viewer).Tables[P0]);
            }
            Assert.AreEqual(1, game.ViewFor(P0).PlaysThisTurn);
        }

        [Test]
        public void OnlyARoguePlanet_CanBePlayedUnassigned()
        {
            var game = GameWhereP0Holds(Lyra, CygnusLyra);

            GameAssert.RejectedWithoutChange(game, new PlacePlanet(P0, InHand(game, P0, Lyra).InstanceId, null));
            GameAssert.RejectedWithoutChange(game, new PlacePlanet(P0, InHand(game, P0, CygnusLyra).InstanceId, null));
        }

        [Test]
        public void UnassignedRoguePlanets_LieTogether_NeverCompleteAStarSystem_AndDemandNoTax()
        {
            var game = GameWhereP0Holds(Rogue, Rogue, Universal);
            var first = PlayUnassigned(game, P0);
            var second = PlayUnassigned(game, P0);

            var view = game.ViewFor(P0);
            CollectionAssert.AreEqual(new[] { first, second }, view.UnassignedRoguePlanets[P0]);
            CollectionAssert.IsEmpty(view.CountedCompleteSystems(P0));
            foreach (var system in StarSystems.All) Assert.AreEqual(0, view.Tax(P0, system.Id));
            CollectionAssert.IsEmpty(game.LegalMoves().PlaysOf(InHand(game, P0, Universal)).OfType<PlayTaxLevy>());
        }

        // --- placing a Planet on one ---

        [Test]
        public void PlacingAPlanetOnAnUnassignedRoguePlanet_AssignsThatOne_TheOtherStaysUnassigned()
        {
            var game = GameWhereP0Holds(Rogue, Rogue, Draco);
            var first = PlayUnassigned(game, P0);
            var second = PlayUnassigned(game, P0);
            var draco = InHand(game, P0, Draco);

            var events = GameAssert.Accepted(game, new PlacePlanet(P0, draco.InstanceId, StarSystemId.Draco, true)).Events;

            var group = game.ViewFor(P0).Tables[P0].Single();
            Assert.AreEqual(StarSystemId.Draco, group.System);
            CollectionAssert.AreEqual(new[] { draco, first }, group.Cards);
            Assert.IsTrue(group.IsComplete);
            Assert.IsTrue(group.IsWildcard(first));
            CollectionAssert.AreEqual(new[] { second }, Unassigned(game, P0));
            var assigned = events.OfType<RoguePlanetAssigned>().Single();
            Assert.AreEqual(P0, assigned.Player);
            Assert.AreEqual(StarSystemId.Draco, assigned.System);
            Assert.AreEqual(first, assigned.Card);
            Assert.AreEqual(3, game.ViewFor(P0).PlaysThisTurn);
        }

        [Test]
        public void APlanetJoiningAPlanetGroup_BringsOneUnassignedRoguePlanetIntoThatGroup_EvenWithRoomForMore()
        {
            var game = GameWhereP0Holds(Orion, Rogue, Rogue, Orion);
            var firstOrion = Place(game, P0, Orion);
            var first = PlayUnassigned(game, P0);
            var second = PlayUnassigned(game, P0);
            EndTurnDiscardingFiller(game, P0);
            EndTurnDiscardingFiller(game, P1);
            var secondOrion = InHand(game, P0, Orion);

            var events = GameAssert.Accepted(game, new PlacePlanet(P0, secondOrion.InstanceId, StarSystemId.Orion, true)).Events;

            var group = game.ViewFor(P0).Tables[P0].Single();
            CollectionAssert.AreEqual(new[] { firstOrion, secondOrion, first }, group.Cards);
            Assert.IsFalse(group.IsComplete);
            CollectionAssert.AreEqual(new[] { second }, Unassigned(game, P0));
            Assert.AreEqual(first, events.OfType<RoguePlanetAssigned>().Single().Card);
            Assert.AreEqual(1, game.ViewFor(P0).PlaysThisTurn);
        }

        [Test]
        public void PlacingAPlanetWithoutThem_LeavesUnassignedRoguePlanetsUnassigned()
        {
            var game = GameWhereP0Holds(Rogue, Orion);
            var rogue = PlayUnassigned(game, P0);

            Place(game, P0, Orion);

            CollectionAssert.AreEqual(new[] { rogue }, Unassigned(game, P0));
            Assert.AreEqual(1, game.ViewFor(P0).Tables[P0].Single().Cards.Count);
        }

        [Test]
        public void PlacingAPlanetOnOne_IsOfferedOnlyWhenItsPlanetGroupHasRoom_AndRejectedOtherwise()
        {
            var game = GameWhereP0Holds(Lyra, Lyra, Orion, Rogue);
            Place(game, P0, Lyra);
            var lyra = InHand(game, P0, Lyra);
            var orion = InHand(game, P0, Orion);

            // No Unassigned Rogue Planets yet.
            CollectionAssert.IsEmpty(game.LegalMoves().PlaysOf(orion).Cast<PlacePlanet>().Where(p => p.OnUnassignedRoguePlanet));
            GameAssert.RejectedWithoutChange(game, new PlacePlanet(P0, orion.InstanceId, StarSystemId.Orion, true));

            PlayUnassigned(game, P0);

            Assert.AreEqual(1, game.LegalMoves().PlaysOf(orion).Cast<PlacePlanet>().Count(p => p.OnUnassignedRoguePlanet));
            // The second Lyra Planet completes Lyra: no room is left for a Rogue Planet.
            CollectionAssert.IsEmpty(game.LegalMoves().PlaysOf(lyra).Cast<PlacePlanet>().Where(p => p.OnUnassignedRoguePlanet));
            GameAssert.RejectedWithoutChange(game, new PlacePlanet(P0, lyra.InstanceId, StarSystemId.Lyra, true));
        }

        // --- moving ---

        [Test]
        public void MovingARoguePlanetToAndFromUnassigned_UsesAPlay()
        {
            var game = GameWhereP0Holds(Draco, Rogue);
            var draco = Place(game, P0, Draco);
            var rogue = Place(game, P0, Rogue, StarSystemId.Draco);

            CollectionAssert.Contains(MovesOf(game, rogue).Select(m => m.System), null);
            var events = GameAssert.Accepted(game, new MovePlanet(P0, rogue.InstanceId, null)).Events;

            var moved = (PlanetMoved)events.Single();
            Assert.AreEqual(StarSystemId.Draco, moved.From);
            Assert.IsNull(moved.To);
            CollectionAssert.AreEqual(new[] { rogue }, Unassigned(game, P0));
            CollectionAssert.AreEqual(new[] { draco }, game.ViewFor(P0).Tables[P0].Single().Cards);
            Assert.AreEqual(3, game.ViewFor(P0).PlaysThisTurn);

            // With no plays left, it can no longer move.
            CollectionAssert.IsEmpty(MovesOf(game, rogue));
            GameAssert.RejectedWithoutChange(game, new MovePlanet(P0, rogue.InstanceId, StarSystemId.Draco));

            EndTurnDiscardingFiller(game, P0);
            EndTurnDiscardingFiller(game, P1);
            CollectionAssert.AreEquivalent(new StarSystemId?[] { StarSystemId.Draco }, MovesOf(game, rogue).Select(m => m.System));
            moved = (PlanetMoved)GameAssert.Accepted(game, new MovePlanet(P0, rogue.InstanceId, StarSystemId.Draco)).Events.Single();
            Assert.IsNull(moved.From);
            Assert.AreEqual(StarSystemId.Draco, moved.To);
            CollectionAssert.AreEqual(new[] { draco, rogue }, game.ViewFor(P0).Tables[P0].Single().Cards);
            CollectionAssert.IsEmpty(Unassigned(game, P0));
            Assert.AreEqual(1, game.ViewFor(P0).PlaysThisTurn);
        }

        [Test]
        public void AnUnassignedRoguePlanet_CannotMoveToAStarSystemWithoutAPlanet_NorStayWhereItIs()
        {
            var game = GameWhereP0Holds(Rogue);
            var rogue = PlayUnassigned(game, P0);

            CollectionAssert.IsEmpty(MovesOf(game, rogue));
            GameAssert.RejectedWithoutChange(game, new MovePlanet(P0, rogue.InstanceId, StarSystemId.Draco));
            GameAssert.RejectedWithoutChange(game, new MovePlanet(P0, rogue.InstanceId, null));
        }

        [Test]
        public void ADualPlanet_CannotBeMovedUnassigned()
        {
            var game = GameWhereP0Holds(PhoenixOrion);
            var dual = Place(game, P0, PhoenixOrion);

            CollectionAssert.DoesNotContain(MovesOf(game, dual).Select(m => m.System), null);
            GameAssert.RejectedWithoutChange(game, new MovePlanet(P0, dual.InstanceId, null));
        }

        // --- left alone ---

        [Test]
        public void AWildcardRoguePlanet_BecomesUnassigned_WhenSpySatelliteTakesTheOtherPlanetOfItsGroup()
        {
            var game = RoguePlanetWithAnOrionPlanet(new[] { SpySatellite }, out var rogue, out var orion);

            var events = GameAssert.AcceptedUnshielded(game,
                new PlaySpySatellite(P0, InHand(game, P0, SpySatellite).InstanceId, orion.InstanceId)).Events;

            CollectionAssert.IsEmpty(game.ViewFor(P0).Tables[P1]);
            CollectionAssert.AreEqual(new[] { rogue }, Unassigned(game, P1, P0));
            var unassigned = events.OfType<RoguePlanetsUnassigned>().Single();
            Assert.AreEqual(P1, unassigned.Player);
            Assert.AreEqual(StarSystemId.Orion, unassigned.From);
            CollectionAssert.AreEqual(new[] { rogue }, unassigned.Cards);
        }

        [Test]
        public void AWildcardRoguePlanet_BecomesUnassigned_WhenTheDualPlanetBesideItMovesAway()
        {
            var game = GameWhereP0Holds(PhoenixOrion, Rogue);
            var dual = Place(game, P0, PhoenixOrion, StarSystemId.Phoenix);
            var rogue = Place(game, P0, Rogue, StarSystemId.Phoenix);

            var events = GameAssert.Accepted(game, new MovePlanet(P0, dual.InstanceId, StarSystemId.Orion)).Events;

            CollectionAssert.AreEqual(new[] { rogue }, Unassigned(game, P0));
            Assert.AreEqual(StarSystemId.Orion, game.ViewFor(P0).Tables[P0].Single().System);
            Assert.AreEqual(1, events.OfType<RoguePlanetsUnassigned>().Count());
        }

        [Test]
        public void WhenAStarSystemRegroups_OnlyTheRoguePlanetWhoseGroupLostItsPlanetBecomesUnassigned()
        {
            // Two Phoenix Planets, each completed by a Rogue Planet; paying with the first Phoenix Planet leaves its Rogue
            // Planet alone, so it becomes unassigned, while the second group stays as it was.
            var game = GameWhere(new[] { Bounty }, new[] { Phoenix, Rogue, Phoenix, Rogue, Money5 });
            EndTurnDiscardingFiller(game, P0);
            var firstPhoenix = Place(game, P1, Phoenix);
            var firstRogue = Place(game, P1, Rogue, StarSystemId.Phoenix);
            var secondPhoenix = Place(game, P1, Phoenix);
            EndTurnDiscardingFiller(game, P1);
            EndTurnDiscardingFiller(game, P0);
            var secondRogue = Place(game, P1, Rogue, StarSystemId.Phoenix);
            GameAssert.Accepted(game, new PlayToVault(P1, InHand(game, P1, Money5).InstanceId));
            EndTurnDiscardingFiller(game, P1);
            GameAssert.AcceptedUnshielded(game, new PlayAction(P0, InHand(game, P0, Bounty).InstanceId, P1));
            var vault = game.ViewFor(P1).Vaults[P1].Select(c => c.InstanceId);

            var events = GameAssert.Accepted(game, new PayDebt(P1, vault.Append(firstPhoenix.InstanceId).ToArray())).Events;

            var group = game.ViewFor(P1).Tables[P1].Single();
            CollectionAssert.AreEqual(new[] { secondPhoenix, secondRogue }, group.Cards);
            CollectionAssert.AreEqual(new[] { firstRogue }, Unassigned(game, P1));
            CollectionAssert.AreEqual(new[] { firstRogue }, events.OfType<RoguePlanetsUnassigned>().Single().Cards);
        }

        // --- never taken ---

        [Test]
        public void AnUnassignedRoguePlanet_IsNeverTaken_ByPaymentSpySatelliteOrSystemInvasion()
        {
            var game = GameWhere(new[] { SpySatellite, SystemInvasion, Bounty }, new[] { Rogue });
            GameAssert.Accepted(game, new EndTurn(P0));
            var rogue = PlayUnassigned(game, P1);
            GameAssert.Accepted(game, new EndTurn(P1));

            Assert.IsEmpty(game.LegalMoves().PlaysOf(InHand(game, P0, SpySatellite)).OfType<PlaySpySatellite>());
            Assert.IsEmpty(game.LegalMoves().PlaysOf(InHand(game, P0, SystemInvasion)).OfType<PlaySystemInvasion>());
            GameAssert.RejectedWithoutChange(game, new PlaySpySatellite(P0, InHand(game, P0, SpySatellite).InstanceId, rogue.InstanceId));
            GameAssert.RejectedWithoutChange(game, new PlaySystemInvasion(P0, InHand(game, P0, SystemInvasion).InstanceId, rogue.InstanceId));

            var paid = (PaymentMade)GameAssert.AcceptedUnshielded(game, new PlayAction(P0, InHand(game, P0, Bounty).InstanceId, P1)).Events.Last();
            CollectionAssert.IsEmpty(paid.Cards.Where(c => c == rogue));
            CollectionAssert.AreEqual(new[] { rogue }, Unassigned(game, P1));
        }

        // --- Player View, Determinization and copies ---

        [Test]
        public void UnassignedRoguePlanets_AreKeptInAPossibleGame_AndInACopy()
        {
            var game = FullDeckGameWhere(new[] { Rogue, Draco }, new CardDefinition[0]);
            var rogue = PlayUnassigned(game, P0);
            Place(game, P0, Draco);

            foreach (var possible in new[] { Game.Determinize(game.ViewFor(P0), new Pcg32(1)), Game.Determinize(game.ViewFor(P1), new Pcg32(1)), game.Copy(new Pcg32(1)) })
            {
                CollectionAssert.AreEqual(new[] { rogue }, Unassigned(possible, P0));
                CollectionAssert.AreEquivalent(new StarSystemId?[] { StarSystemId.Draco }, MovesOf(possible, rogue).Select(m => m.System));
            }
        }

        /// <summary>Ends the player's turn, discarding filler Money if their hand holds more than seven cards.</summary>
        private static void EndTurnDiscardingFiller(Game game, PlayerId player)
        {
            GameAssert.Accepted(game, new EndTurn(player, forced: true));
            if (!(game.PendingDecision is DiscardDecision decision)) return;
            var filler = game.ViewFor(player).Hand.Where(c => c.Definition.Kind == CardKind.Money).Take(decision.Count);
            GameAssert.Accepted(game, new DiscardCards(player, filler.Select(c => c.InstanceId).ToArray()));
        }
    }
}
