using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    /// <summary>
    /// The viewer's Table as the <see cref="HotSeatSession"/>'s Screen Model states it for the Orbit Rail: one node per
    /// Planet Group, one for all Unassigned Rogue Planets, in a stable order.
    /// </summary>
    public class OrbitRailSessionTests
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

        private static IReadOnlyList<RailNode> RailOf(Game game) =>
            HotSeatSession.Start(game, openHands: true).Screen.Rail;

        [Test]
        public void AnEmptyTable_HasNoNodes()
        {
            Assert.IsEmpty(RailOf(GameWhereP0Holds()));
        }

        [Test]
        public void ANode_StatesItsStarSystem_PlanetsHeldOfHowMany_AndWhetherItIsComplete()
        {
            var game = GameWhereP0Holds(Draco, Orion, Orion);
            Play(game, Draco, StarSystemId.Draco);
            Play(game, Orion, StarSystemId.Orion);
            Play(game, Orion, StarSystemId.Orion);

            var nodes = RailOf(game);

            CollectionAssert.AreEqual(new StarSystemId?[] { StarSystemId.Draco, StarSystemId.Orion }, nodes.Select(n => n.System));
            CollectionAssert.AreEqual(new[] { 1, 2 }, nodes.Select(n => n.Planets));
            CollectionAssert.AreEqual(new[] { 2, 4 }, nodes.Select(n => n.Size));
            CollectionAssert.AreEqual(new[] { false, false }, nodes.Select(n => n.IsComplete));
            CollectionAssert.AreEqual(game.ViewFor(P0).Tables[P0][1].Cards, nodes[1].Cards);
        }

        [Test]
        public void ANodesTax_IncludesItsAddOns_AndItsLadderListsTheTaxForEachNumberOfPlanets()
        {
            var game = GameWhereP0Holds(Lyra, Lyra, SpaceStation);
            Play(game, Lyra, StarSystemId.Lyra);
            Play(game, Lyra, StarSystemId.Lyra);
            GameAssert.Accepted(game, new PlaceAddOn(P0, InHand(game, P0, SpaceStation).InstanceId, StarSystemId.Lyra));

            var node = RailOf(game).Single();

            Assert.IsTrue(node.IsComplete);
            Assert.IsTrue(node.HasAddOns);
            Assert.AreEqual(1, node.AddOns.Count);
            Assert.AreEqual(2 + CoreInfo.SpaceStationTax, node.Tax);
            CollectionAssert.AreEqual(new[] { 1, 2 }, node.TaxLadder);
            Assert.AreEqual(CoreInfo.SpaceStationTax, node.AddOnTax);
            Assert.AreEqual(1, node.LadderStep, "The Tax now is that of the last step.");
        }

        [Test]
        public void ANodeWithoutAddOns_IsNotMarked_AndTheLadderStepIsThatOfItsPlanets()
        {
            var game = GameWhereP0Holds(Orion, Orion);
            Play(game, Orion, StarSystemId.Orion);
            Play(game, Orion, StarSystemId.Orion);

            var node = RailOf(game).Single();

            Assert.IsFalse(node.HasAddOns);
            Assert.AreEqual(0, node.AddOnTax);
            Assert.AreEqual(2, node.Tax);
            CollectionAssert.AreEqual(new[] { 1, 2, 3, 4 }, node.TaxLadder);
            Assert.AreEqual(1, node.LadderStep);
        }

        [Test]
        public void TwoPlanetGroupsOfOneStarSystem_AreTwoNodes_Numbered()
        {
            var game = GameWhereP0Holds(Lyra, Lyra, Lyra);
            Play(game, Lyra, StarSystemId.Lyra);
            Play(game, Lyra, StarSystemId.Lyra);
            Play(game, Lyra, StarSystemId.Lyra);

            var nodes = RailOf(game);

            Assert.AreEqual(2, nodes.Count);
            CollectionAssert.AreEqual(new StarSystemId?[] { StarSystemId.Lyra, StarSystemId.Lyra }, nodes.Select(n => n.System));
            CollectionAssert.AreEqual(new[] { 2, 1 }, nodes.Select(n => n.Planets));
            CollectionAssert.AreEqual(new int?[] { 1, 2 }, nodes.Select(n => n.Number));
            CollectionAssert.AreEqual(new[] { 0, 1 }, nodes.Select(n => n.ZoneIndex));
        }

        [Test]
        public void SeveralUnassignedRoguePlanets_AreOneNode_WithTheirCount_AndNoTax()
        {
            var game = GameWhereP0Holds(Rogue, Rogue, Draco);
            Play(game, Rogue);
            Play(game, Rogue);
            Play(game, Draco, StarSystemId.Draco);

            var nodes = RailOf(game);

            Assert.AreEqual(2, nodes.Count);
            var unassigned = nodes[1];
            Assert.IsTrue(unassigned.IsUnassigned);
            Assert.IsNull(unassigned.System);
            Assert.AreEqual(2, unassigned.Planets);
            Assert.AreEqual(2, unassigned.Cards.Count);
            Assert.AreEqual(0, unassigned.Tax);
            Assert.IsEmpty(unassigned.TaxLadder);
            Assert.IsFalse(unassigned.IsComplete);
            Assert.IsFalse(nodes[0].IsUnassigned);
        }

        [Test]
        public void TheNodes_KeepTheirPlace_AsGroupsGrow_AndNewOnesJoinAtTheEnd()
        {
            var game = GameWhereP0Holds(Lyra, Draco, Money1, Money1, Money1, Money1, Money1, Lyra, Orion);
            Play(game, Lyra, StarSystemId.Lyra);
            Play(game, Draco, StarSystemId.Draco);
            var before = RailOf(game).Select(n => n.System).ToArray();
            EndBothTurns(game);
            Play(game, Lyra, StarSystemId.Lyra);
            Play(game, Orion, StarSystemId.Orion);

            var after = RailOf(game);

            CollectionAssert.AreEqual(new StarSystemId?[] { StarSystemId.Lyra, StarSystemId.Draco }, before);
            CollectionAssert.AreEqual(new StarSystemId?[] { StarSystemId.Lyra, StarSystemId.Draco, StarSystemId.Orion }, after.Select(n => n.System));
            Assert.AreEqual(2, after[0].Planets, "The first node grew in place.");
            Assert.IsTrue(after[0].IsComplete);
        }
    }
}
