using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Presentation;
using UnityEngine;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    /// <summary><see cref="CardVisualDefaults"/> and <see cref="CardPalette"/>: what a card looks like before anyone edits it.</summary>
    public class CardVisualDefaultsTests
    {
        private static string Hex(Color colour) => "#" + ColorUtility.ToHtmlStringRGB(colour);

        [Test]
        public void DistinctDefinitions_HoldEachCardDefinitionIdOnce()
        {
            var ids = CardVisualDefaults.DistinctDefinitions().Select(d => d.Id).ToList();

            CollectionAssert.AreEquivalent(DeckFactory.CreateDeck().Select(d => d.Id).Distinct(), ids);
            Assert.AreEqual(40, ids.Count);
        }

        [Test]
        public void EveryCardKind_HasANameAShortAndAFullRuleText()
        {
            foreach (var definition in CardVisualDefaults.DistinctDefinitions())
            {
                var content = CardVisualDefaults.For(definition);
                Assert.IsNotEmpty(content.DisplayName, definition.Id);
                Assert.IsNotEmpty(content.RuleText, definition.Id);
                Assert.IsNotEmpty(content.FullRuleText, definition.Id);
                Assert.IsNotEmpty(content.CategoryLabel, definition.Id);
            }
        }

        [Test]
        public void EveryActionCard_IsNamedAsInTheGlossary()
        {
            var names = CardVisualDefaults.DistinctDefinitions()
                .Where(d => d.Kind == CardKind.Action)
                .Select(d => CardVisualDefaults.For(d).DisplayName);

            CollectionAssert.AreEquivalent(new[]
            {
                "System Invasion", "Spy Satellite", "Planet Swap", "Bounty", "Galactic Gala",
                "Double Tax", "Space Station", "Orbital Colony", "Raise Shields", "Warp Jump",
            }, names);
        }

        [Test]
        public void ActionRuleTexts_QuoteTheAmountsAndSystemsFromGameCore()
        {
            StringAssert.Contains(CardVisualDefaults.Crystals(CoreInfo.BountyAmount), CardVisualDefaults.For(Bounty).RuleText);
            StringAssert.Contains($"Every other player pays you {CardVisualDefaults.Crystals(CoreInfo.GalacticGalaAmount)}", CardVisualDefaults.For(GalacticGala).RuleText);
            StringAssert.Contains(CardVisualDefaults.Crystals(CoreInfo.SpaceStationTax), CardVisualDefaults.For(SpaceStation).RuleText);
            StringAssert.Contains("not Orion or Phoenix", CardVisualDefaults.For(SpaceStation).RuleText);
            StringAssert.Contains(CardVisualDefaults.Crystals(CoreInfo.OrbitalColonyTax), CardVisualDefaults.For(OrbitalColony).RuleText);
            StringAssert.Contains($"Draw {CoreInfo.CardsDrawnByWarpJump} cards", CardVisualDefaults.For(WarpJump).RuleText);
        }

        [Test]
        public void Planet_IsNamedAfterItsStarSystemOnly_AndThemedInItsColour()
        {
            var content = CardVisualDefaults.For(Orion);

            Assert.AreEqual("Orion", content.DisplayName);
            Assert.AreEqual("#B9C6DE", Hex(content.ThemeColour));
        }

        [Test]
        public void DualPlanet_NamesBothStarSystems_AndKeepsBothColoursAsItsTopBand()
        {
            var content = CardVisualDefaults.For(PhoenixOrion);

            Assert.AreEqual("Phoenix / Orion", content.DisplayName);
            CollectionAssert.AreEqual(new[] { "#6FA39A", "#B9C6DE" }, content.Colours.TopBand.Select(Hex));
            CollectionAssert.IsEmpty(content.Colours.Ribbon);
        }

        [Test]
        public void RoguePlanet_KeepsEveryStarSystemAsItsTopBand_AndUniversalTaxLevyAsItsRibbon()
        {
            var every = StarSystems.All.Select(s => Hex(CardPalette.SystemColour(s.Id)));

            CollectionAssert.AreEqual(every, CardVisualDefaults.For(Rogue).Colours.TopBand.Select(Hex));
            CollectionAssert.AreEqual(every, CardVisualDefaults.For(Universal).Colours.Ribbon.Select(Hex));
            CollectionAssert.IsEmpty(CardVisualDefaults.For(Universal).Colours.TopBand);
        }

        [Test]
        public void RegionalTaxLevy_KeepsItsTwoStarSystemsAsItsRibbon_AndNamesThemInItsRuleText()
        {
            var content = CardVisualDefaults.For(Regional);

            CollectionAssert.AreEqual(new[] { "#3A4BB0", "#2FBD76" }, content.Colours.Ribbon.Select(Hex));
            CollectionAssert.IsEmpty(content.Colours.TopBand);
            StringAssert.Contains("Draco", content.RuleText);
            StringAssert.Contains("Andromeda", content.RuleText);
        }

        [Test]
        public void ActionCards_AreThemedInTheirFamilyColour()
        {
            foreach (var attack in new[] { SystemInvasion, SpySatellite, PlanetSwap, Bounty, GalacticGala, DoubleTax })
                Assert.AreEqual(Hex(CardPalette.Attack), Hex(CardVisualDefaults.For(attack).ThemeColour), attack.Id);
            foreach (var utility in new[] { WarpJump, SpaceStation, OrbitalColony })
                Assert.AreEqual(Hex(CardPalette.Utility), Hex(CardVisualDefaults.For(utility).ThemeColour), utility.Id);
            Assert.AreEqual(Hex(CardPalette.Shield), Hex(CardVisualDefaults.For(RaiseShields).ThemeColour));
        }

        [Test]
        public void ActionCards_HaveATopBandInTheirFamilyColour_ExceptTheFullColourOnes()
        {
            CollectionAssert.AreEqual(new[] { Hex(CardPalette.Attack) }, CardVisualDefaults.For(Bounty).Colours.TopBand.Select(Hex));
            CollectionAssert.AreEqual(new[] { Hex(CardPalette.Utility) }, CardVisualDefaults.For(WarpJump).Colours.TopBand.Select(Hex));
            CollectionAssert.IsEmpty(CardVisualDefaults.For(SystemInvasion).Colours.TopBand);
            CollectionAssert.IsEmpty(CardVisualDefaults.For(RaiseShields).Colours.TopBand);
        }

        [Test]
        public void Money_KeepsItsValueColourAsItsTopBand()
        {
            CollectionAssert.AreEqual(new[] { "#E257C8" }, CardVisualDefaults.For(Money5).Colours.TopBand.Select(Hex));
        }

        [Test]
        public void Money_IsThemedInItsValueColour()
        {
            Assert.AreEqual("#E257C8", Hex(CardVisualDefaults.For(Money5).ThemeColour));
        }

        [TestCase(1, "#9FE8FF")]
        [TestCase(2, "#2FE6C4")]
        [TestCase(3, "#5FD36A")]
        [TestCase(4, "#8C7BFF")]
        [TestCase(5, "#E257C8")]
        [TestCase(10, "#F2C14E")]
        public void ValueColour_MatchesTheRules(int value, string hex)
        {
            Assert.AreEqual(hex, Hex(CardPalette.ValueColour(value)));
        }

        [TestCase(StarSystemId.Orion, "#B9C6DE")]
        [TestCase(StarSystemId.Andromeda, "#2FBD76")]
        [TestCase(StarSystemId.Cassiopeia, "#E2445C")]
        [TestCase(StarSystemId.Centaurus, "#EEC24D")]
        [TestCase(StarSystemId.Pegasus, "#EF8A4C")]
        [TestCase(StarSystemId.Aquila, "#CF5CAD")]
        [TestCase(StarSystemId.Cygnus, "#63C9F2")]
        [TestCase(StarSystemId.Draco, "#3A4BB0")]
        [TestCase(StarSystemId.Lyra, "#A3713F")]
        [TestCase(StarSystemId.Phoenix, "#6FA39A")]
        public void SystemColour_MatchesTheRules(StarSystemId system, string hex)
        {
            Assert.AreEqual(hex, Hex(CardPalette.SystemColour(system)));
        }

        [Test]
        public void Crystals_AreWrittenNumberFirst()
        {
            Assert.AreEqual("5 Cr", CardVisualDefaults.Crystals(5));
        }

        [Test]
        public void TaxTable_ListsTheTaxForEachPlanetCount_AndMarksTheCompleteSystem()
        {
            var rows = CardVisualDefaults.TaxTable(StarSystems.Get(StarSystemId.Andromeda));

            CollectionAssert.AreEqual(new[] { 1, 2, 3 }, rows.Select(r => r.Count));
            CollectionAssert.AreEqual(new[] { "1 Planet", "2 Planets", "3 Planets" }, rows.Select(r => r.Planets));
            CollectionAssert.AreEqual(new[] { "2 Cr", "4 Cr", "7 Cr" }, rows.Select(r => r.Tax));
            CollectionAssert.AreEqual(new[] { false, false, true }, rows.Select(r => r.Complete));
        }

        [Test]
        public void TaxTables_OfAPlanetAreItsSystems_AndARoguePlanetHasNone()
        {
            CollectionAssert.AreEqual(new[] { StarSystemId.Orion }, CardVisualDefaults.TaxTableSystems(Orion));
            CollectionAssert.AreEqual(new[] { StarSystemId.Phoenix, StarSystemId.Orion }, CardVisualDefaults.TaxTableSystems(PhoenixOrion));
            CollectionAssert.IsEmpty(CardVisualDefaults.TaxTableSystems(Rogue));
            CollectionAssert.IsEmpty(CardVisualDefaults.TaxTableSystems(Bounty));
        }
    }
}
