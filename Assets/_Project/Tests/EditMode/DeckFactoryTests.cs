using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;

namespace StarCartel.Tests
{
    public class DeckFactoryTests
    {
        private static IReadOnlyList<CardDefinition> Deck => DeckFactory.CreateDeck();

        private static int Count(CardKind kind) => Deck.Count(c => c.Kind == kind);

        [Test]
        public void Deck_HasTotalCardCount()
        {
            Assert.AreEqual(106, CoreInfo.TotalCardCount);
            Assert.AreEqual(CoreInfo.TotalCardCount, Deck.Count);
        }

        [Test]
        public void Deck_CountsPerKind_MatchRules()
        {
            Assert.AreEqual(20, Count(CardKind.Money));
            Assert.AreEqual(28, Count(CardKind.Planet));
            Assert.AreEqual(9, Count(CardKind.DualPlanet));
            Assert.AreEqual(2, Count(CardKind.RoguePlanet));
            Assert.AreEqual(10, Count(CardKind.RegionalTaxLevy));
            Assert.AreEqual(3, Count(CardKind.UniversalTaxLevy));
            Assert.AreEqual(34, Count(CardKind.Action));
        }

        [Test]
        public void Money_DistributionAndTotal()
        {
            var money = Deck.Where(c => c.Kind == CardKind.Money).ToList();
            var expected = new Dictionary<int, int> { { 1, 6 }, { 2, 5 }, { 3, 3 }, { 4, 3 }, { 5, 2 }, { 10, 1 } };
            foreach (var pair in expected)
            {
                var matching = money.Where(c => c.CashValue == pair.Key).ToList();
                Assert.AreEqual(pair.Value, matching.Count, $"money {pair.Key}");
                Assert.IsTrue(matching.All(c => c.Id == $"money.{pair.Key}"));
            }
            Assert.AreEqual(57, money.Sum(c => c.CashValue));
        }

        [Test]
        public void Planets_PerSystem_EqualSystemSize_AndCashValue()
        {
            foreach (var system in StarSystems.All)
            {
                var planets = Deck.Where(c => c.Kind == CardKind.Planet && c.Systems[0] == system.Id).ToList();
                Assert.AreEqual(system.Size, planets.Count, system.Name);
                Assert.IsTrue(planets.All(c => c.Id == $"planet.{system.Name.ToLowerInvariant()}"));
                Assert.IsTrue(planets.All(c => c.CashValue == system.PlanetCashValue), system.Name);
            }
        }

        [TestCase(StarSystemId.Orion, 4, 2, new[] { 1, 2, 3, 4 })]
        [TestCase(StarSystemId.Andromeda, 3, 4, new[] { 2, 4, 7 })]
        [TestCase(StarSystemId.Cassiopeia, 3, 3, new[] { 2, 3, 6 })]
        [TestCase(StarSystemId.Centaurus, 3, 3, new[] { 2, 4, 6 })]
        [TestCase(StarSystemId.Pegasus, 3, 2, new[] { 1, 3, 5 })]
        [TestCase(StarSystemId.Aquila, 3, 2, new[] { 1, 2, 4 })]
        [TestCase(StarSystemId.Cygnus, 3, 1, new[] { 1, 2, 3 })]
        [TestCase(StarSystemId.Draco, 2, 4, new[] { 3, 8 })]
        [TestCase(StarSystemId.Lyra, 2, 1, new[] { 1, 2 })]
        [TestCase(StarSystemId.Phoenix, 2, 2, new[] { 1, 2 })]
        public void StarSystem_MatchesRulesTable(StarSystemId id, int size, int cash, int[] tax)
        {
            var system = StarSystems.Get(id);
            Assert.AreEqual(size, system.Size);
            Assert.AreEqual(cash, system.PlanetCashValue);
            CollectionAssert.AreEqual(tax, system.TaxTable);
            Assert.AreEqual(tax[tax.Length - 1], system.GetTax(size));
            Assert.AreEqual(tax[0], system.GetTax(1));
            Assert.AreEqual(0, system.GetTax(0));
        }

        [Test]
        public void StarSystems_AreModelledOnce_AndAddOnsDisallowedOnOrionAndPhoenix()
        {
            Assert.AreEqual(10, StarSystems.All.Count);
            Assert.AreEqual(10, StarSystems.All.Select(s => s.Id).Distinct().Count());
            foreach (var system in StarSystems.All)
            {
                var expected = system.Id != StarSystemId.Orion && system.Id != StarSystemId.Phoenix;
                Assert.AreEqual(expected, system.AllowsAddOns, system.Name);
                Assert.AreEqual(system.Size, system.TaxTable.Count, system.Name);
            }
            Assert.AreEqual(28, StarSystems.All.Sum(s => s.Size));
        }

        [Test]
        public void DualPlanets_HaveOriginalPairingsAndCashValues()
        {
            var expected = new Dictionary<string, (int count, int cash)>
            {
                { "dual.draco-andromeda", (1, 4) },
                { "dual.andromeda-orion", (1, 4) },
                { "dual.cygnus-orion", (1, 4) },
                { "dual.phoenix-orion", (1, 2) },
                { "dual.cygnus-lyra", (1, 1) },
                { "dual.aquila-pegasus", (2, 2) },
                { "dual.cassiopeia-centaurus", (2, 3) },
            };
            var duals = Deck.Where(c => c.Kind == CardKind.DualPlanet).ToList();
            Assert.AreEqual(expected.Count, duals.Select(c => c.Id).Distinct().Count());
            foreach (var pair in expected)
            {
                var matching = duals.Where(c => c.Id == pair.Key).ToList();
                Assert.AreEqual(pair.Value.count, matching.Count, pair.Key);
                Assert.IsTrue(matching.All(c => c.CashValue == pair.Value.cash), pair.Key);
                Assert.AreEqual(2, matching[0].Systems.Count, pair.Key);
                Assert.AreNotEqual(matching[0].Systems[0], matching[0].Systems[1]);
            }
        }

        [Test]
        public void RoguePlanets_AreWorthNothing_AndBelongToNoSystem()
        {
            var rogues = Deck.Where(c => c.Kind == CardKind.RoguePlanet).ToList();
            Assert.AreEqual(2, rogues.Count);
            Assert.IsTrue(rogues.All(c => c.Id == "rogue.planet" && c.CashValue == 0 && c.Systems.Count == 0));
        }

        [Test]
        public void RegionalTaxLevies_AreFivePairsOfTwo_WorthOne()
        {
            var expected = new[]
            {
                "tax.regional.draco-andromeda", "tax.regional.cassiopeia-centaurus",
                "tax.regional.aquila-pegasus", "tax.regional.cygnus-lyra", "tax.regional.orion-phoenix",
            };
            var levies = Deck.Where(c => c.Kind == CardKind.RegionalTaxLevy).ToList();
            foreach (var id in expected)
            {
                var matching = levies.Where(c => c.Id == id).ToList();
                Assert.AreEqual(2, matching.Count, id);
                Assert.AreEqual(2, matching[0].Systems.Count, id);
            }
            Assert.IsTrue(levies.All(c => c.CashValue == 1));
        }

        [Test]
        public void UniversalTaxLevies_AreThree_WorthThree()
        {
            var levies = Deck.Where(c => c.Kind == CardKind.UniversalTaxLevy).ToList();
            Assert.AreEqual(3, levies.Count);
            Assert.IsTrue(levies.All(c => c.Id == "tax.universal" && c.CashValue == 3 && c.Systems.Count == 0));
        }

        [TestCase("action.system-invasion", ActionType.SystemInvasion, 2, 5)]
        [TestCase("action.spy-satellite", ActionType.SpySatellite, 3, 3)]
        [TestCase("action.planet-swap", ActionType.PlanetSwap, 3, 3)]
        [TestCase("action.bounty", ActionType.Bounty, 3, 3)]
        [TestCase("action.galactic-gala", ActionType.GalacticGala, 3, 2)]
        [TestCase("action.double-tax", ActionType.DoubleTax, 2, 1)]
        [TestCase("action.space-station", ActionType.SpaceStation, 3, 3)]
        [TestCase("action.orbital-colony", ActionType.OrbitalColony, 2, 4)]
        [TestCase("action.raise-shields", ActionType.RaiseShields, 3, 4)]
        [TestCase("action.warp-jump", ActionType.WarpJump, 10, 1)]
        public void ActionCards_MatchRulesTable(string id, ActionType type, int count, int cash)
        {
            var matching = Deck.Where(c => c.Id == id).ToList();
            Assert.AreEqual(count, matching.Count);
            Assert.IsTrue(matching.All(c => c.Kind == CardKind.Action && c.ActionType == type && c.CashValue == cash));
        }

        [Test]
        public void EveryCard_HasId_AndOnlyActionCardsHaveActionType()
        {
            Assert.IsTrue(Deck.All(c => !string.IsNullOrEmpty(c.Id)));
            Assert.IsTrue(Deck.Where(c => c.Kind != CardKind.Action).All(c => c.ActionType == null));
        }

        [Test]
        public void CreateDeck_ReturnsIdenticalDeckEachCall()
        {
            CollectionAssert.AreEqual(Deck.Select(c => c.Id), DeckFactory.CreateDeck().Select(c => c.Id));
        }
    }
}
