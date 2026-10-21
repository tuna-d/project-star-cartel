using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    /// <summary>Where the viewer's Orbit Rail nodes sit on the orbit map: on the inner orbit while it has room, then on the outer orbit.</summary>
    public class OrbitPlacementTests
    {
        [TestCase(0, 3, false)]
        [TestCase(1, 2, false)]
        [TestCase(2, 1, false)]
        [TestCase(3, 0, true)]
        public void SystemPlaces_FillTheFirstThreePlanetGroups_ThenOfferOneNewGroup(int groupCount, int emptyPlaces, bool newPlace)
        {
            var game = GameWhereP0Holds(Draco, Lyra, Orion);
            if (groupCount > 0) Play(game, Draco, StarSystemId.Draco);
            if (groupCount > 1) Play(game, Lyra, StarSystemId.Lyra);
            if (groupCount > 2) Play(game, Orion, StarSystemId.Orion);

            var screen = ScreenOf(game);

            Assert.AreEqual(emptyPlaces, screen.EmptySystemPlaces);
            Assert.AreEqual(newPlace, screen.ShowsNewSystemPlace);
        }

        [Test]
        public void UnassignedRoguePlanets_DoNotUseAnEmptySystemPlace()
        {
            var game = GameWhereP0Holds(Rogue, Draco);
            Play(game, Rogue);
            Assert.AreEqual(3, ScreenOf(game).EmptySystemPlaces, "An Unassigned Rogue Planet is not a Planet Group.");
            Play(game, Draco, StarSystemId.Draco);
            Assert.AreEqual(2, ScreenOf(game).EmptySystemPlaces);
            Assert.IsFalse(ScreenOf(game).ShowsNewSystemPlace);
        }

        private static void Play(Game game, CardDefinition definition, StarSystemId? system = null)
        {
            var card = InHand(game, P0, definition);
            GameAssert.Accepted(game, new PlacePlanet(P0, card.InstanceId, system));
        }

        private static ScreenModel ScreenOf(Game game) => HotSeatSession.Start(game, openHands: true).Screen;

        [Test]
        public void TheInnerOrbit_HoldsSixNodesInLandscape_AndFourInPortrait()
        {
            Assert.AreEqual(6, RailOrbits.InnerCapacity(ScreenLayout.Landscape));
            Assert.AreEqual(4, RailOrbits.InnerCapacity(ScreenLayout.Portrait));
        }

        [Test]
        public void SixNodesInLandscape_AllSitOnTheInnerOrbit_InSlotsInOrder()
        {
            var slots = RailOrbits.Place(6, ScreenLayout.Landscape);

            CollectionAssert.AreEqual(Enumerable.Repeat(Orbit.Inner, 6), slots.Select(s => s.Orbit));
            CollectionAssert.AreEqual(new[] { 0, 1, 2, 3, 4, 5 }, slots.Select(s => s.Index));
        }

        [Test]
        public void TheSeventhNodeInLandscape_MovesToTheOuterOrbit_AndTheRestFollowIt()
        {
            var slots = RailOrbits.Place(9, ScreenLayout.Landscape);

            CollectionAssert.AreEqual(Enumerable.Repeat(Orbit.Inner, 6), slots.Take(6).Select(s => s.Orbit));
            CollectionAssert.AreEqual(Enumerable.Repeat(Orbit.Outer, 3), slots.Skip(6).Select(s => s.Orbit));
            CollectionAssert.AreEqual(new[] { 0, 1, 2 }, slots.Skip(6).Select(s => s.Index), "Outer slots count from the first outer node.");
            Assert.AreEqual(3, slots[8].OuterCount);
        }

        [Test]
        public void TheFifthNodeInPortrait_MovesToTheOuterOrbit()
        {
            var four = RailOrbits.Place(4, ScreenLayout.Portrait);
            var five = RailOrbits.Place(5, ScreenLayout.Portrait);

            CollectionAssert.AreEqual(Enumerable.Repeat(Orbit.Inner, 4), four.Select(s => s.Orbit));
            Assert.AreEqual(Orbit.Outer, five[4].Orbit);
            Assert.AreEqual(Orbit.Inner, five[3].Orbit);
        }

        [Test]
        public void NoNodes_HaveNoSlots()
        {
            Assert.IsEmpty(RailOrbits.Place(0, ScreenLayout.Landscape));
        }

        [Test]
        public void ThePlanetGroups_KeepTheirSlots_AsTheyGrowAndComplete_AndNewOnesTakeTheNextSlot()
        {
            var game = GameWhereP0Holds(Lyra, Draco, Money1, Money1, Money1, Money1, Money1, Lyra, Orion);
            Play(game, Lyra, StarSystemId.Lyra);
            Play(game, Draco, StarSystemId.Draco);
            var before = ScreenOf(game).RailSlots(ScreenLayout.Landscape);
            GameAssert.Accepted(game, new EndTurn(P0));
            GameAssert.Accepted(game, new EndTurn(P1));
            Play(game, Lyra, StarSystemId.Lyra);
            Play(game, Orion, StarSystemId.Orion);

            var screen = ScreenOf(game);
            var after = screen.RailSlots(ScreenLayout.Landscape);

            CollectionAssert.AreEqual(new StarSystemId?[] { StarSystemId.Lyra, StarSystemId.Draco, StarSystemId.Orion }, screen.Rail.Select(n => n.System));
            Assert.IsTrue(screen.Rail[0].IsComplete, "Lyra completed.");
            CollectionAssert.AreEqual(new[] { 0, 1 }, before.Select(s => s.Index));
            CollectionAssert.AreEqual(new[] { 0, 1, 2 }, after.Select(s => s.Index));
        }

        [Test]
        public void TheUnassignedRoguePlanetNode_IsLast_AfterEveryPlanetGroup()
        {
            var game = GameWhereP0Holds(Rogue, Draco, Lyra);
            Play(game, Rogue);
            Play(game, Draco, StarSystemId.Draco);
            Play(game, Lyra, StarSystemId.Lyra);

            var screen = ScreenOf(game);
            var slots = screen.RailSlots(ScreenLayout.Portrait);

            Assert.AreEqual(3, slots.Count);
            Assert.IsTrue(screen.Rail.Last().IsUnassigned);
            Assert.IsFalse(screen.Rail.Take(2).Any(n => n.IsUnassigned));
            Assert.AreEqual(2, slots.Last().Index);
        }
    }
}
