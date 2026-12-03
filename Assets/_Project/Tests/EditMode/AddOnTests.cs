using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    public class AddOnTests
    {
        // Tax tables used here (docs/rules.md): Lyra 1 / 2, Draco 3 / 8. Both have size 2.

        // --- arranging ---

        private static void Place(Game game, PlayerId player, CardDefinition planet, StarSystemId system) =>
            GameAssert.Accepted(game, new PlacePlanet(player, InHand(game, player, planet).InstanceId, system));

        private static PlaceAddOn AddOn(Game game, CardDefinition addOn, StarSystemId system) =>
            new PlaceAddOn(P0, InHand(game, P0, addOn).InstanceId, system);

        /// <summary>P0's only Planet Group of the Star System.</summary>
        private static PlanetGroup Group(Game game, StarSystemId system) =>
            game.ViewFor(P0).Tables[P0].Single(g => g.System == system);

        /// <summary>Ends P0's turn and P1's, so P0's next turn starts.</summary>
        private static void PassRound(Game game)
        {
            GameAssert.Accepted(game, new EndTurn(P0));
            GameAssert.Accepted(game, new EndTurn(P1));
        }

        /// <summary>P0 completes Lyra and places a Space Station on it, using all three plays of their first turn.</summary>
        private static void CompleteLyraWithAStation(Game game)
        {
            Place(game, P0, Lyra, StarSystemId.Lyra);
            Place(game, P0, Lyra, StarSystemId.Lyra);
            GameAssert.Accepted(game, AddOn(game, SpaceStation, StarSystemId.Lyra));
        }

        [Test]
        public void EachAddOn_StatesTheTaxItAdds()
        {
            Assert.AreEqual(3, CoreInfo.AddOnTaxOf(SpaceStation));
            Assert.AreEqual(4, CoreInfo.AddOnTaxOf(OrbitalColony));
        }

        // --- Space Station ---

        [Test]
        public void SpaceStation_OnACompleteSystem_AddsThreeToItsTax_AndUsesAPlay()
        {
            var game = GameWhereP0Holds(Lyra, Lyra, SpaceStation);
            Place(game, P0, Lyra, StarSystemId.Lyra);
            Place(game, P0, Lyra, StarSystemId.Lyra);
            var station = InHand(game, P0, SpaceStation);

            var events = GameAssert.Accepted(game, new PlaceAddOn(P0, station.InstanceId, StarSystemId.Lyra)).Events;

            var placed = (AddOnPlaced)events.Single();
            Assert.AreEqual(P0, placed.Player);
            Assert.AreSame(station, placed.Card);
            Assert.AreEqual(StarSystemId.Lyra, placed.System);
            Assert.AreSame(station, Group(game, StarSystemId.Lyra).SpaceStation);
            Assert.IsNull(Group(game, StarSystemId.Lyra).OrbitalColony);
            Assert.AreEqual(2 + CoreInfo.SpaceStationTax, game.ViewFor(P1).Tax(P0, StarSystemId.Lyra));
            var view = game.ViewFor(P0);
            Assert.AreEqual(3, view.PlaysThisTurn);
            CollectionAssert.DoesNotContain(view.Hand, station);
            CollectionAssert.IsEmpty(view.Vaults[P0]);
        }

        [Test]
        public void SpaceStation_WithoutACompleteSystem_OfThatStarSystem_IsRejected()
        {
            var game = GameWhereP0Holds(Lyra, Draco, SpaceStation);
            Place(game, P0, Lyra, StarSystemId.Lyra);
            Place(game, P0, Draco, StarSystemId.Draco);

            GameAssert.RejectedWithoutChange(game, AddOn(game, SpaceStation, StarSystemId.Lyra));
            GameAssert.RejectedWithoutChange(game, AddOn(game, SpaceStation, StarSystemId.Draco));
            GameAssert.RejectedWithoutChange(game, AddOn(game, SpaceStation, StarSystemId.Cygnus));
        }

        [Test]
        public void SpaceStation_OnPhoenix_IsRejected_EvenWhenComplete()
        {
            var game = GameWhereP0Holds(Phoenix, PhoenixOrion, SpaceStation);
            Place(game, P0, Phoenix, StarSystemId.Phoenix);
            Place(game, P0, PhoenixOrion, StarSystemId.Phoenix);
            Assert.IsTrue(Group(game, StarSystemId.Phoenix).IsComplete);

            GameAssert.RejectedWithoutChange(game, AddOn(game, SpaceStation, StarSystemId.Phoenix));
        }

        [Test]
        public void SpaceStation_OnOrion_IsRejected_EvenWhenComplete()
        {
            var game = GameWhereP0Holds(Orion, Orion, Orion, Rogue, SpaceStation);
            Place(game, P0, Orion, StarSystemId.Orion);
            Place(game, P0, Orion, StarSystemId.Orion);
            Place(game, P0, Orion, StarSystemId.Orion);
            PassRound(game);
            Place(game, P0, Rogue, StarSystemId.Orion);
            Assert.IsTrue(Group(game, StarSystemId.Orion).IsComplete);

            GameAssert.RejectedWithoutChange(game, AddOn(game, SpaceStation, StarSystemId.Orion));
        }

        [Test]
        public void ASecondSpaceStation_OnTheSameCompleteSystem_IsRejected()
        {
            var game = GameWhereP0Holds(Lyra, Lyra, SpaceStation, SpaceStation);
            CompleteLyraWithAStation(game);
            PassRound(game);

            GameAssert.RejectedWithoutChange(game, AddOn(game, SpaceStation, StarSystemId.Lyra));
        }

        [Test]
        public void ASecondCompleteSystem_OfTheSameStarSystem_TakesASpaceStationOfItsOwn()
        {
            var game = GameWhereP0Holds(Lyra, Lyra, Lyra, Lyra, SpaceStation, SpaceStation);
            CompleteLyraWithAStation(game);
            PassRound(game);
            Place(game, P0, Lyra, StarSystemId.Lyra);
            Place(game, P0, Lyra, StarSystemId.Lyra);

            GameAssert.Accepted(game, AddOn(game, SpaceStation, StarSystemId.Lyra));

            var groups = game.ViewFor(P0).Tables[P0];
            Assert.AreEqual(2, groups.Count);
            Assert.IsTrue(groups.All(g => g.SpaceStation != null));
            // Tax counts one Complete System, with the add-ons of one group.
            Assert.AreEqual(2 + CoreInfo.SpaceStationTax, game.ViewFor(P1).Tax(P0, StarSystemId.Lyra));
        }

        // --- Orbital Colony ---

        [Test]
        public void OrbitalColony_OnACompleteSystemWithASpaceStation_AddsAFurtherFourToItsTax()
        {
            var game = GameWhereP0Holds(Lyra, Lyra, SpaceStation, OrbitalColony);
            CompleteLyraWithAStation(game);
            PassRound(game);
            var colony = InHand(game, P0, OrbitalColony);

            var events = GameAssert.Accepted(game, new PlaceAddOn(P0, colony.InstanceId, StarSystemId.Lyra)).Events;

            var placed = (AddOnPlaced)events.Single();
            Assert.AreEqual(P0, placed.Player);
            Assert.AreSame(colony, placed.Card);
            Assert.AreEqual(StarSystemId.Lyra, placed.System);
            Assert.AreSame(colony, Group(game, StarSystemId.Lyra).OrbitalColony);
            Assert.AreEqual(2 + CoreInfo.SpaceStationTax + CoreInfo.OrbitalColonyTax, game.ViewFor(P1).Tax(P0, StarSystemId.Lyra));
            Assert.AreEqual(1, game.ViewFor(P0).PlaysThisTurn);
        }

        [Test]
        public void OrbitalColony_WithoutASpaceStation_OrWithoutACompleteSystem_IsRejected()
        {
            var game = GameWhereP0Holds(Lyra, Lyra, Draco, OrbitalColony);
            Place(game, P0, Lyra, StarSystemId.Lyra);
            Place(game, P0, Lyra, StarSystemId.Lyra);
            Place(game, P0, Draco, StarSystemId.Draco);
            PassRound(game);

            GameAssert.RejectedWithoutChange(game, AddOn(game, OrbitalColony, StarSystemId.Lyra));
            GameAssert.RejectedWithoutChange(game, AddOn(game, OrbitalColony, StarSystemId.Draco));
            GameAssert.RejectedWithoutChange(game, AddOn(game, OrbitalColony, StarSystemId.Cygnus));
        }

        [Test]
        public void ASecondOrbitalColony_OnTheSameCompleteSystem_IsRejected()
        {
            var game = GameWhereP0Holds(Lyra, Lyra, SpaceStation, OrbitalColony, OrbitalColony);
            CompleteLyraWithAStation(game);
            PassRound(game);
            GameAssert.Accepted(game, AddOn(game, OrbitalColony, StarSystemId.Lyra));

            GameAssert.RejectedWithoutChange(game, AddOn(game, OrbitalColony, StarSystemId.Lyra));
        }

        // --- invalid plays ---

        [Test]
        public void PlaceAddOn_WithACardThatIsNotAnAddOn_NotInHand_OrOffTurn_IsRejected()
        {
            var game = GameWhereP0Holds(Lyra, Lyra, Bounty, SpaceStation);
            Place(game, P0, Lyra, StarSystemId.Lyra);
            Place(game, P0, Lyra, StarSystemId.Lyra);
            var station = InHand(game, P0, SpaceStation).InstanceId;

            GameAssert.RejectedWithoutChange(game, AddOn(game, Bounty, StarSystemId.Lyra));
            GameAssert.RejectedWithoutChange(game, new PlaceAddOn(P0, 999, StarSystemId.Lyra));
            GameAssert.RejectedWithoutChange(game, new PlaceAddOn(P1, station, StarSystemId.Lyra));
        }

        [Test]
        public void PlaceAddOn_WithoutAPlayLeft_IsRejected()
        {
            var game = GameWhereP0Holds(Lyra, Lyra, Money1, SpaceStation);
            Place(game, P0, Lyra, StarSystemId.Lyra);
            Place(game, P0, Lyra, StarSystemId.Lyra);
            GameAssert.Accepted(game, new PlayToVault(P0, InHand(game, P0, Money1).InstanceId));

            GameAssert.RejectedWithoutChange(game, AddOn(game, SpaceStation, StarSystemId.Lyra));
        }

        [Test]
        public void AnAddOn_IsNotPlayedThroughPlayAction_ButCanGoIntoTheVaultAsCash()
        {
            var game = GameWhereP0Holds(Lyra, Lyra, SpaceStation, OrbitalColony);
            Place(game, P0, Lyra, StarSystemId.Lyra);
            Place(game, P0, Lyra, StarSystemId.Lyra);

            GameAssert.RejectedWithoutChange(game, new PlayAction(P0, InHand(game, P0, SpaceStation).InstanceId));
            GameAssert.RejectedWithoutChange(game, new PlayAction(P0, InHand(game, P0, OrbitalColony).InstanceId));
            GameAssert.Accepted(game, new PlayToVault(P0, InHand(game, P0, OrbitalColony).InstanceId));
            Assert.AreEqual(4, game.ViewFor(P0).VaultValue(P0));
        }

        // --- Tax Levies ---

        [Test]
        public void ATaxLevy_ChargesTheTaxIncludingTheAddOns()
        {
            var game = GameWhereP0Holds(Draco, Draco, SpaceStation, Regional);
            Place(game, P0, Draco, StarSystemId.Draco);
            Place(game, P0, Draco, StarSystemId.Draco);
            GameAssert.Accepted(game, AddOn(game, SpaceStation, StarSystemId.Draco));
            PassRound(game);

            var events = GameAssert.Accepted(game,
                new PlayTaxLevy(P0, InHand(game, P0, Regional).InstanceId, StarSystemId.Draco)).Events;

            Assert.AreEqual(8 + CoreInfo.SpaceStationTax, ((TaxLevied)events[0]).Amount);
        }

        // --- payment ---

        /// <summary>
        /// A two-player game in which P0 completes Draco with a Space Station (and, on their second turn, an Orbital
        /// Colony when <paramref name="withColony"/>), then P1 plays Galactic Gala, so P0 must pay 2.
        /// </summary>
        private static Game GalaAgainstDracoWithAddOns(bool withColony)
        {
            var game = GameWhere(new[] { Draco, Draco, SpaceStation, OrbitalColony }, new[] { GalacticGala });
            Place(game, P0, Draco, StarSystemId.Draco);
            Place(game, P0, Draco, StarSystemId.Draco);
            GameAssert.Accepted(game, AddOn(game, SpaceStation, StarSystemId.Draco));
            if (withColony)
            {
                PassRound(game);
                GameAssert.Accepted(game, AddOn(game, OrbitalColony, StarSystemId.Draco));
            }
            GameAssert.Accepted(game, new EndTurn(P0));
            GameAssert.AcceptedUnshielded(game, new PlayAction(P1, InHand(game, P1, GalacticGala).InstanceId));
            return game;
        }

        private static PayDebt Pay(params Card[] cards) => new PayDebt(P0, cards.Select(c => c.InstanceId).ToArray());

        [Test]
        public void AnAddOnOnTheTable_CanBeChosenAsPayment_AndGoesToTheCreditorsVault()
        {
            var game = GalaAgainstDracoWithAddOns(withColony: true);
            var colony = Group(game, StarSystemId.Draco).OrbitalColony;

            var events = GameAssert.Accepted(game, Pay(colony)).Events;

            CollectionAssert.AreEqual(new[] { colony }, ((PaymentMade)events.Single()).Cards);
            var view = game.ViewFor(P0);
            CollectionAssert.AreEqual(new[] { colony }, view.Vaults[P1]);
            CollectionAssert.IsEmpty(view.Vaults[P0]);
            var draco = Group(game, StarSystemId.Draco);
            Assert.IsNotNull(draco.SpaceStation);
            Assert.IsNull(draco.OrbitalColony);
            Assert.AreEqual(8 + CoreInfo.SpaceStationTax, view.Tax(P0, StarSystemId.Draco));
            Assert.IsNull(game.PendingDecision);
        }

        [Test]
        public void PayingWithTheSpaceStation_MovesItsOrbitalColony_ToTheOwnersVault()
        {
            var game = GalaAgainstDracoWithAddOns(withColony: true);
            var station = Group(game, StarSystemId.Draco).SpaceStation;
            var colony = Group(game, StarSystemId.Draco).OrbitalColony;

            var events = GameAssert.Accepted(game, Pay(station)).Events;

            Assert.AreEqual(2, events.Count);
            CollectionAssert.AreEqual(new[] { station }, ((PaymentMade)events[0]).Cards);
            var moved = (AddOnsMovedToVault)events[1];
            Assert.AreEqual(P0, moved.Player);
            Assert.AreEqual(StarSystemId.Draco, moved.System);
            CollectionAssert.AreEqual(new[] { colony }, moved.Cards);
            var view = game.ViewFor(P0);
            CollectionAssert.AreEqual(new[] { station }, view.Vaults[P1]);
            CollectionAssert.AreEqual(new[] { colony }, view.Vaults[P0]);
            Assert.IsNull(Group(game, StarSystemId.Draco).SpaceStation);
            Assert.IsNull(Group(game, StarSystemId.Draco).OrbitalColony);
            Assert.AreEqual(8, view.Tax(P0, StarSystemId.Draco));
        }

        [Test]
        public void PayingWithTheSpaceStationAndItsOrbitalColony_MovesNeitherToTheOwnersVault()
        {
            var game = GalaAgainstDracoWithAddOns(withColony: true);
            var station = Group(game, StarSystemId.Draco).SpaceStation;
            var colony = Group(game, StarSystemId.Draco).OrbitalColony;

            var events = GameAssert.Accepted(game, Pay(station, colony)).Events;

            CollectionAssert.AreEqual(new[] { station, colony }, ((PaymentMade)events.Single()).Cards);
            var view = game.ViewFor(P0);
            CollectionAssert.AreEquivalent(new[] { station, colony }, view.Vaults[P1]);
            CollectionAssert.IsEmpty(view.Vaults[P0]);
        }

        [Test]
        public void WhenPaymentBreaksACompleteSystem_ItsAddOnsMoveToTheOwnersVault_AsCash()
        {
            var game = GalaAgainstDracoWithAddOns(withColony: true);
            var group = Group(game, StarSystemId.Draco);
            var draco = group.Cards[0];

            var events = GameAssert.Accepted(game, Pay(draco)).Events;

            Assert.AreEqual(2, events.Count);
            CollectionAssert.AreEqual(new[] { draco }, ((PaymentMade)events[0]).Cards);
            var moved = (AddOnsMovedToVault)events[1];
            Assert.AreEqual(P0, moved.Player);
            Assert.AreEqual(StarSystemId.Draco, moved.System);
            CollectionAssert.AreEqual(new[] { group.SpaceStation, group.OrbitalColony }, moved.Cards);
            var view = game.ViewFor(P0);
            CollectionAssert.AreEqual(new[] { group.SpaceStation, group.OrbitalColony }, view.Vaults[P0]);
            Assert.AreEqual(CoreInfo.SpaceStationTax + CoreInfo.OrbitalColonyTax, view.VaultValue(P0));
            var remaining = Group(game, StarSystemId.Draco);
            Assert.IsFalse(remaining.IsComplete);
            Assert.IsNull(remaining.SpaceStation);
            Assert.IsNull(remaining.OrbitalColony);
            Assert.AreEqual(3, view.Tax(P0, StarSystemId.Draco));
            Assert.IsNull(game.PendingDecision);
        }

        [Test]
        public void WhenOneOfTwoCompleteSystemsBreaks_OnlyTheAddOnsItHeldMoveToTheVault()
        {
            var game = GameWhere(new[] { Lyra, Lyra, Lyra, Lyra, SpaceStation, SpaceStation }, new[] { GalacticGala });
            CompleteLyraWithAStation(game);
            PassRound(game);
            Place(game, P0, Lyra, StarSystemId.Lyra);
            Place(game, P0, Lyra, StarSystemId.Lyra);
            GameAssert.Accepted(game, AddOn(game, SpaceStation, StarSystemId.Lyra));
            GameAssert.Accepted(game, new EndTurn(P0));
            GameAssert.AcceptedUnshielded(game, new PlayAction(P1, InHand(game, P1, GalacticGala).InstanceId));
            var groups = game.ViewFor(P0).Tables[P0];

            var events = GameAssert.Accepted(game, Pay(groups[0].Cards[0], groups[1].Cards[0])).Events;

            var moved = (AddOnsMovedToVault)events[1];
            Assert.AreEqual(1, moved.Cards.Count);
            var view = game.ViewFor(P0);
            CollectionAssert.AreEqual(moved.Cards, view.Vaults[P0]);
            var lyra = Group(game, StarSystemId.Lyra);
            Assert.IsTrue(lyra.IsComplete);
            Assert.IsNotNull(lyra.SpaceStation);
            CollectionAssert.AreEquivalent(new[] { groups[0].SpaceStation, groups[1].SpaceStation },
                new[] { lyra.SpaceStation, moved.Cards[0] });
            Assert.AreEqual(2 + CoreInfo.SpaceStationTax, view.Tax(P0, StarSystemId.Lyra));
        }

        // --- moving a wildcard ---

        [Test]
        public void MovingAWildcardOutOfACompleteSystem_MovesItsAddOnsToTheVault()
        {
            var game = GameWhereP0Holds(Lyra, CygnusLyra, SpaceStation);
            Place(game, P0, Lyra, StarSystemId.Lyra);
            Place(game, P0, CygnusLyra, StarSystemId.Lyra);
            GameAssert.Accepted(game, AddOn(game, SpaceStation, StarSystemId.Lyra));
            var station = Group(game, StarSystemId.Lyra).SpaceStation;
            var dual = Group(game, StarSystemId.Lyra).Cards.Single(c => c.Definition == CygnusLyra);
            GameAssert.Accepted(game, new EndTurn(P0));
            GameAssert.Accepted(game, new EndTurn(P1));

            var events = GameAssert.Accepted(game, new MovePlanet(P0, dual.InstanceId, StarSystemId.Cygnus)).Events;

            Assert.AreEqual(2, events.Count);
            Assert.IsInstanceOf<PlanetMoved>(events[0]);
            var moved = (AddOnsMovedToVault)events[1];
            Assert.AreEqual(P0, moved.Player);
            Assert.AreEqual(StarSystemId.Lyra, moved.System);
            CollectionAssert.AreEqual(new[] { station }, moved.Cards);
            CollectionAssert.AreEqual(new[] { station }, game.ViewFor(P0).Vaults[P0]);
            Assert.IsNull(Group(game, StarSystemId.Lyra).SpaceStation);
            Assert.AreEqual(1, game.ViewFor(P0).Tax(P0, StarSystemId.Lyra));
        }

        [Test]
        public void APlanetGroupsAddOns_AreItsSpaceStationThenItsOrbitalColony()
        {
            var station = new Card(1, SpaceStation);
            var colony = new Card(2, OrbitalColony);
            var planets = new[] { new Card(3, Lyra), new Card(4, Lyra) };

            CollectionAssert.IsEmpty(new PlanetGroup(StarSystemId.Lyra, planets).AddOns);
            CollectionAssert.AreEqual(new[] { station }, new PlanetGroup(StarSystemId.Lyra, planets, station).AddOns);
            CollectionAssert.AreEqual(new[] { station, colony }, new PlanetGroup(StarSystemId.Lyra, planets, station, colony).AddOns);
        }
    }
}
