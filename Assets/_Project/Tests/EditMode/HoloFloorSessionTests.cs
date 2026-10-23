using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    /// <summary>
    /// The viewer's Table as the <see cref="HotSeatSession"/>'s Screen Model states it for the Holo Floor: one column per
    /// Planet Group in the order started, then one for all Unassigned Rogue Planets, in one row in landscape and two in
    /// portrait; and the floor itself as the Drop Zone that starts a new Planet Group.
    /// </summary>
    public class HoloFloorSessionTests
    {
        private static void Play(Game game, CardDefinition definition, StarSystemId? system = null)
        {
            var card = InHand(game, P0, definition);
            GameAssert.Accepted(game, new PlacePlanet(P0, card.InstanceId, system));
        }

        private static void EndBothTurns(Game game)
        {
            GameAssert.Accepted(game, new EndTurn(P0));
            GameAssert.Accepted(game, new EndTurn(P1));
        }

        private static ScreenModel ScreenOf(Game game) => HotSeatSession.Start(game, openHands: true).Screen;

        private static IReadOnlyList<FloorColumn> FloorOf(Game game) => ScreenOf(game).Floor;

        [Test]
        public void AnEmptyTable_HasNoColumns_AndNoRows()
        {
            var screen = ScreenOf(GameWhereP0Holds());

            Assert.IsEmpty(screen.Floor);
            Assert.IsEmpty(screen.FloorRows(ScreenLayout.Landscape));
            Assert.IsEmpty(screen.FloorRows(ScreenLayout.Portrait));
        }

        [Test]
        public void AColumn_StatesItsStarSystem_PlanetsHeldOfHowMany_AndWhetherItIsComplete()
        {
            var game = GameWhereP0Holds(Draco, Orion, Orion);
            Play(game, Draco, StarSystemId.Draco);
            Play(game, Orion, StarSystemId.Orion);
            Play(game, Orion, StarSystemId.Orion);

            var columns = FloorOf(game);

            CollectionAssert.AreEqual(new StarSystemId?[] { StarSystemId.Draco, StarSystemId.Orion }, columns.Select(n => n.System));
            CollectionAssert.AreEqual(new[] { 1, 2 }, columns.Select(n => n.Planets));
            CollectionAssert.AreEqual(new[] { 2, 4 }, columns.Select(n => n.Size));
            CollectionAssert.AreEqual(new[] { false, false }, columns.Select(n => n.IsComplete));
            CollectionAssert.AreEqual(game.ViewFor(P0).Tables[P0][1].Cards, columns[1].Cards);
        }

        [Test]
        public void AColumn_CountsThePlanetsItStillMisses()
        {
            var game = GameWhereP0Holds(Draco, Orion, Orion, Lyra, Lyra);
            Play(game, Draco, StarSystemId.Draco);
            Play(game, Orion, StarSystemId.Orion);
            Play(game, Orion, StarSystemId.Orion);
            EndBothTurns(game);
            Play(game, Lyra, StarSystemId.Lyra);
            Play(game, Lyra, StarSystemId.Lyra);

            var columns = FloorOf(game);

            CollectionAssert.AreEqual(new[] { 1, 2, 0 }, columns.Select(c => c.Missing), "Draco 1 of 2, Orion 2 of 4, Lyra complete.");
        }

        [Test]
        public void AColumnsCards_AreItsPlanets_ThenItsAddOns()
        {
            var game = GameWhereP0Holds(Lyra, Lyra, SpaceStation);
            Play(game, Lyra, StarSystemId.Lyra);
            Play(game, Lyra, StarSystemId.Lyra);
            GameAssert.Accepted(game, new PlaceAddOn(P0, InHand(game, P0, SpaceStation).InstanceId, StarSystemId.Lyra));

            var column = FloorOf(game).Single();

            CollectionAssert.AreEqual(new[] { "planet.lyra", "planet.lyra", "action.space-station" }, column.Stack.Select(c => c.Definition.Id));
        }

        [Test]
        public void AColumnsTax_IncludesItsAddOns_AndItsLadderListsTheTaxForEachNumberOfPlanets()
        {
            var game = GameWhereP0Holds(Lyra, Lyra, SpaceStation);
            Play(game, Lyra, StarSystemId.Lyra);
            Play(game, Lyra, StarSystemId.Lyra);
            GameAssert.Accepted(game, new PlaceAddOn(P0, InHand(game, P0, SpaceStation).InstanceId, StarSystemId.Lyra));

            var column = FloorOf(game).Single();

            Assert.IsTrue(column.IsComplete);
            Assert.IsTrue(column.HasAddOns);
            Assert.AreEqual(1, column.AddOns.Count);
            Assert.AreEqual(2 + CoreInfo.SpaceStationTax, column.Tax);
            CollectionAssert.AreEqual(new[] { 1, 2 }, column.TaxLadder);
            Assert.AreEqual(CoreInfo.SpaceStationTax, column.AddOnTax);
            Assert.AreEqual(1, column.LadderStep, "The Tax now is that of the last step.");
        }

        [Test]
        public void AColumnWithoutAddOns_IsNotMarked_AndTheLadderStepIsThatOfItsPlanets()
        {
            var game = GameWhereP0Holds(Orion, Orion);
            Play(game, Orion, StarSystemId.Orion);
            Play(game, Orion, StarSystemId.Orion);

            var column = FloorOf(game).Single();

            Assert.IsFalse(column.HasAddOns);
            Assert.AreEqual(0, column.AddOnTax);
            Assert.AreEqual(2, column.Tax);
            CollectionAssert.AreEqual(new[] { 1, 2, 3, 4 }, column.TaxLadder);
            Assert.AreEqual(1, column.LadderStep);
        }

        [Test]
        public void TwoPlanetGroupsOfOneStarSystem_AreTwoColumns_Numbered()
        {
            var game = GameWhereP0Holds(Lyra, Lyra, Lyra);
            Play(game, Lyra, StarSystemId.Lyra);
            Play(game, Lyra, StarSystemId.Lyra);
            Play(game, Lyra, StarSystemId.Lyra);

            var columns = FloorOf(game);

            Assert.AreEqual(2, columns.Count);
            CollectionAssert.AreEqual(new StarSystemId?[] { StarSystemId.Lyra, StarSystemId.Lyra }, columns.Select(n => n.System));
            CollectionAssert.AreEqual(new[] { 2, 1 }, columns.Select(n => n.Planets));
            CollectionAssert.AreEqual(new int?[] { 1, 2 }, columns.Select(n => n.Number));
            CollectionAssert.AreEqual(new[] { 0, 1 }, columns.Select(n => n.ZoneIndex));
        }

        [Test]
        public void SeveralUnassignedRoguePlanets_AreOneColumn_Last_WithTheirCount_AndNoTax()
        {
            var game = GameWhereP0Holds(Rogue, Rogue, Draco, Lyra);
            Play(game, Rogue);
            Play(game, Rogue);
            Play(game, Draco, StarSystemId.Draco);
            EndBothTurns(game);
            Play(game, Lyra, StarSystemId.Lyra);

            var columns = FloorOf(game);

            Assert.AreEqual(3, columns.Count);
            var unassigned = columns.Last();
            Assert.IsTrue(unassigned.IsUnassigned);
            Assert.IsNull(unassigned.System);
            Assert.AreEqual(2, unassigned.Planets);
            Assert.AreEqual(2, unassigned.Stack.Count);
            Assert.AreEqual(0, unassigned.Missing);
            Assert.AreEqual(0, unassigned.Tax);
            Assert.IsEmpty(unassigned.TaxLadder);
            Assert.IsFalse(unassigned.IsComplete);
            Assert.IsFalse(columns.Take(2).Any(n => n.IsUnassigned), "Planet Groups started after the Rogue Planets still come first.");
        }

        [Test]
        public void TheColumns_KeepTheirOrder_AsGroupsGrowAndComplete_AndNewOnesJoinAtTheEnd()
        {
            var game = GameWhereP0Holds(Lyra, Draco, Money1, Money1, Money1, Money1, Money1, Lyra, Orion);
            Play(game, Lyra, StarSystemId.Lyra);
            Play(game, Draco, StarSystemId.Draco);
            var before = FloorOf(game).Select(n => n.System).ToArray();
            EndBothTurns(game);
            Play(game, Lyra, StarSystemId.Lyra);
            Play(game, Orion, StarSystemId.Orion);

            var after = FloorOf(game);

            CollectionAssert.AreEqual(new StarSystemId?[] { StarSystemId.Lyra, StarSystemId.Draco }, before);
            CollectionAssert.AreEqual(new StarSystemId?[] { StarSystemId.Lyra, StarSystemId.Draco, StarSystemId.Orion }, after.Select(n => n.System));
            Assert.AreEqual(2, after[0].Planets, "The first column grew in place.");
            Assert.IsTrue(after[0].IsComplete);
        }

        private static Game GameWithFourColumns()
        {
            var game = GameWhereP0Holds(Rogue, Draco, Lyra, Orion);
            Play(game, Rogue);
            Play(game, Draco, StarSystemId.Draco);
            Play(game, Lyra, StarSystemId.Lyra);
            EndBothTurns(game);
            Play(game, Orion, StarSystemId.Orion);
            return game;
        }

        [Test]
        public void InLandscape_EveryColumnLiesInOneRow_InOrder()
        {
            var screen = ScreenOf(GameWithFourColumns());

            var rows = screen.FloorRows(ScreenLayout.Landscape);

            Assert.AreEqual(1, rows.Count);
            CollectionAssert.AreEqual(screen.Floor, rows[0]);
        }

        [Test]
        public void InPortrait_TheColumnsFillTwoRows_InOrder()
        {
            var screen = ScreenOf(GameWithFourColumns());

            var rows = screen.FloorRows(ScreenLayout.Portrait);

            Assert.AreEqual(2, rows.Count);
            CollectionAssert.AreEqual(new StarSystemId?[] { StarSystemId.Draco, StarSystemId.Lyra }, rows[0].Select(c => c.System));
            CollectionAssert.AreEqual(new StarSystemId?[] { StarSystemId.Orion, null }, rows[1].Select(c => c.System));
        }

        [TestCase(1, new[] { 1 })]
        [TestCase(2, new[] { 1, 1 })]
        [TestCase(3, new[] { 2, 1 })]
        [TestCase(5, new[] { 3, 2 })]
        public void InPortrait_TheFirstRowTakesTheLargerHalf(int groups, int[] perRow)
        {
            var systems = new[] { Draco, Lyra, Orion, Phoenix, Andromeda };
            var game = GameWhereP0Holds(systems.Take(groups).ToArray());
            for (var g = 0; g < groups; g++)
            {
                if (g == 3) EndBothTurns(game);
                Play(game, systems[g], systems[g].Systems[0]);
            }

            var rows = ScreenOf(game).FloorRows(ScreenLayout.Portrait);

            CollectionAssert.AreEqual(perRow, rows.Select(r => r.Count));
        }

        // The floor as a Drop Zone.

        private static HotSeatSession Open(Game game) => HotSeatSession.Start(game, openHands: true);

        private static int IdOf(HotSeatSession session, CardDefinition definition) =>
            session.Screen.View.Hand.First(c => c.Definition == definition).InstanceId;

        private static DropZone[] ZonesOf(HotSeatSession session, int cardId) =>
            session.Screen.DropZones.TryGetValue(cardId, out var offers) ? offers.Select(o => o.Zone).ToArray() : new DropZone[0];

        [Test]
        public void TheFloor_AcceptsAPlanetThatCanStartAGroup_AndDroppingItThereStartsOne()
        {
            var session = Open(GameWhereP0Holds(Draco));
            var draco = IdOf(session, Draco);

            CollectionAssert.Contains(ZonesOf(session, draco), DropZone.Table);
            session.DropCard(draco, DropZone.Table);

            var column = session.Screen.Floor.Single();
            Assert.AreEqual(StarSystemId.Draco, column.System);
            Assert.AreEqual(1, column.Planets);
        }

        [Test]
        public void TheFloor_DoesNotAcceptACardThatCannotStartAGroup()
        {
            var session = Open(GameWhereP0Holds(SpaceStation, Money3));

            CollectionAssert.DoesNotContain(ZonesOf(session, IdOf(session, SpaceStation)), DropZone.Table);
            CollectionAssert.DoesNotContain(ZonesOf(session, IdOf(session, Money3)), DropZone.Table);
        }

        [Test]
        public void TheFloor_AcceptsARoguePlanetWithNowhereToJoin_AsUnassigned()
        {
            var session = Open(GameWhereP0Holds(Rogue));
            var rogue = IdOf(session, Rogue);

            CollectionAssert.Contains(ZonesOf(session, rogue), DropZone.Table);
            session.DropCard(rogue, DropZone.Table);

            Assert.IsTrue(session.Screen.Floor.Single().IsUnassigned);
        }

        [Test]
        public void APlanetThatFitsAGroup_IsOfferedThatColumn_AndDroppingThereJoinsIt()
        {
            var game = GameWhereP0Holds(Orion, Orion);
            Play(game, Orion, StarSystemId.Orion);
            var session = Open(game);
            var orion = IdOf(session, Orion);

            CollectionAssert.AreEqual(new[] { DropZone.OfPlanetGroup(StarSystemId.Orion, 0) },
                ZonesOf(session, orion).Where(z => z.Kind != DropZoneKind.Vault));
            session.DropCard(orion, DropZone.OfPlanetGroup(StarSystemId.Orion, 0));

            Assert.AreEqual(2, session.Screen.Floor.Single().Planets);
        }
    }
}
