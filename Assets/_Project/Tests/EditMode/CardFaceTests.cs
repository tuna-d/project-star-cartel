using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Presentation;
using UnityEngine;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    /// <summary><see cref="CardFace"/>: how each card family is laid out and coloured, from its default colours.</summary>
    public class CardFaceTests
    {
        private static string Hex(Color colour) => "#" + ColorUtility.ToHtmlStringRGB(colour);

        private static CardFace Face(CardDefinition definition, CardPlacement placement = default) =>
            CardFace.For(definition, CardVisualDefaults.For(definition).Colours, placement);

        private static string[] Hexes(System.Collections.Generic.IEnumerable<Color> colours) => colours.Select(Hex).ToArray();

        private static readonly CardDefinition[] Attacks = { SpySatellite, PlanetSwap, Bounty, GalacticGala, DoubleTax };
        private static readonly CardDefinition[] Utilities = { WarpJump, SpaceStation, OrbitalColony };

        [Test]
        public void Planet_ShowsItsStarSystemAsATopBand_AndItsTaxTable()
        {
            var face = Face(Andromeda);

            Assert.AreEqual(CardLayout.Planet, face.Layout);
            CollectionAssert.AreEqual(new[] { "#2FBD76" }, Hexes(face.TopBand));
            CollectionAssert.IsEmpty(face.Ribbon);
            CollectionAssert.AreEqual(new[] { StarSystemId.Andromeda }, face.TaxTables);
            Assert.AreEqual(CardIcon.None, face.Icon);
        }

        [Test]
        public void EveryPlanetCard_ShowsTheTaxTablesOfItsStarSystems()
        {
            foreach (var definition in CardVisualDefaults.DistinctDefinitions().Where(d => d.Kind == CardKind.Planet || d.Kind == CardKind.DualPlanet))
                CollectionAssert.AreEqual(definition.Systems, Face(definition).TaxTables, definition.Id);
        }

        [Test]
        public void DualPlanet_ShowsBothStarSystemsAsATopBand_AndBothTaxTables()
        {
            var face = Face(PhoenixOrion);

            Assert.AreEqual(CardLayout.Planet, face.Layout);
            CollectionAssert.AreEqual(new[] { "#6FA39A", "#B9C6DE" }, Hexes(face.TopBand));
            CollectionAssert.IsEmpty(face.Ribbon);
            CollectionAssert.AreEqual(new[] { StarSystemId.Phoenix, StarSystemId.Orion }, face.TaxTables);
        }

        [Test]
        public void RegionalTaxLevy_ShowsItsStarSystemsAsARibbonAtTheBottom_WithTheLevyIcon()
        {
            var face = Face(Regional);

            Assert.AreEqual(CardLayout.TaxLevy, face.Layout);
            CollectionAssert.IsEmpty(face.TopBand);
            CollectionAssert.AreEqual(new[] { "#3A4BB0", "#2FBD76" }, Hexes(face.Ribbon));
            Assert.AreEqual(CardIcon.TaxLevy, face.Icon);
            CollectionAssert.IsEmpty(face.TaxTables);
        }

        [Test]
        public void UniversalTaxLevy_ShowsEveryStarSystemAsARibbon_WithTheLevyIcon()
        {
            var face = Face(Universal);

            Assert.AreEqual(CardLayout.TaxLevy, face.Layout);
            CollectionAssert.IsEmpty(face.TopBand);
            CollectionAssert.AreEqual(Hexes(StarSystems.All.Select(s => CardPalette.SystemColour(s.Id))), Hexes(face.Ribbon));
            Assert.AreEqual(CardIcon.TaxLevy, face.Icon);
        }

        [Test]
        public void DualPlanetAndTaxLevyForTheSameSystems_DifferInLayoutHeaderAndIcon()
        {
            var dual = CardFace.For(PhoenixOrion, CardVisualDefaults.For(PhoenixOrion).Colours);
            var levy = CardFace.For(new CardDefinition("tax.regional.phoenix-orion", CardKind.RegionalTaxLevy, 1,
                new[] { StarSystemId.Phoenix, StarSystemId.Orion }), CardVisualDefaults.For(Regional).Colours);

            Assert.AreNotEqual(dual.Layout, levy.Layout);
            Assert.AreNotEqual(dual.TopBand.Count, levy.TopBand.Count);
            Assert.AreNotEqual(dual.Ribbon.Count, levy.Ribbon.Count);
            Assert.AreNotEqual(dual.Icon, levy.Icon);
        }

        [Test]
        public void EveryActionCard_HasItsOwnIcon()
        {
            var actions = CardVisualDefaults.DistinctDefinitions().Where(d => d.Kind == CardKind.Action).ToList();
            var icons = actions.Select(d => Face(d).Icon).ToList();

            CollectionAssert.DoesNotContain(icons, CardIcon.None);
            CollectionAssert.DoesNotContain(icons, CardIcon.TaxLevy);
            CollectionAssert.AllItemsAreUnique(icons);
            Assert.AreEqual(10, icons.Count);
        }

        [Test]
        public void AttackActions_AreDarkWithARedTopBand_AndARedIcon()
        {
            foreach (var definition in Attacks)
            {
                var face = Face(definition);
                Assert.AreEqual(CardLayout.Action, face.Layout, definition.Id);
                Assert.AreEqual(Hex(CardPalette.Background), Hex(face.FaceColour), definition.Id);
                CollectionAssert.AreEqual(new[] { Hex(CardPalette.Attack) }, Hexes(face.TopBand), definition.Id);
                Assert.AreEqual(Hex(CardPalette.Attack), Hex(face.IconColour), definition.Id);
            }
        }

        [Test]
        public void UtilityActions_AreDarkWithAGreyTopBand_AndAGreyIcon()
        {
            foreach (var definition in Utilities)
            {
                var face = Face(definition);
                Assert.AreEqual(CardLayout.Action, face.Layout, definition.Id);
                CollectionAssert.AreEqual(new[] { Hex(CardPalette.Utility) }, Hexes(face.TopBand), definition.Id);
                Assert.AreEqual(Hex(CardPalette.Utility), Hex(face.IconColour), definition.Id);
            }
        }

        [Test]
        public void SystemInvasion_IsAFullRedCard_WithALargeEmblemAndAnInnerFrame()
        {
            var face = Face(SystemInvasion);

            Assert.AreEqual(CardLayout.FullColourAction, face.Layout);
            Assert.AreEqual(Hex(CardPalette.Attack), Hex(face.FaceColour));
            Assert.IsTrue(face.LargeIcon);
            Assert.IsTrue(face.InnerFrame);
            CollectionAssert.IsEmpty(face.TopBand);
            Assert.AreEqual(Hex(CardPalette.Background), Hex(face.TextColour));
        }

        [Test]
        public void RaiseShields_IsAFullTealCard_WithALargeEmblemAndAnInnerFrame()
        {
            var face = Face(RaiseShields);

            Assert.AreEqual(CardLayout.FullColourAction, face.Layout);
            Assert.AreEqual(Hex(CardPalette.Shield), Hex(face.FaceColour));
            Assert.IsTrue(face.LargeIcon);
            Assert.IsTrue(face.InnerFrame);
        }

        [Test]
        public void OnlyTheFullColourCards_HaveALargeEmblemOrAnInnerFrame()
        {
            foreach (var definition in CardVisualDefaults.DistinctDefinitions())
            {
                var face = Face(definition);
                var full = definition.ActionType == ActionType.SystemInvasion || definition.ActionType == ActionType.RaiseShields;
                Assert.AreEqual(full, face.LargeIcon, definition.Id);
                Assert.AreEqual(full, face.InnerFrame, definition.Id);
            }
        }

        [Test]
        public void Crystals_ShowATopBandInTheirValueColour()
        {
            var face = Face(Money5);

            Assert.AreEqual(CardLayout.Crystal, face.Layout);
            CollectionAssert.AreEqual(new[] { "#E257C8" }, Hexes(face.TopBand));
        }

        [Test]
        public void WildcardRoguePlanet_ShowsEveryStarSystemAsATopBand()
        {
            var face = Face(Rogue);

            Assert.AreEqual(CardLayout.RoguePlanet, face.Layout);
            CollectionAssert.AreEqual(Hexes(StarSystems.All.Select(s => CardPalette.SystemColour(s.Id))), Hexes(face.TopBand));
            Assert.AreEqual("Rogue Planet", face.Label);
        }

        [Test]
        public void UnassignedRoguePlanet_LooksDifferentFromAWildcardOne()
        {
            var wildcard = Face(Rogue);
            var unassigned = Face(Rogue, CardPlacement.Unassigned);

            Assert.AreEqual("Unassigned", unassigned.Label);
            Assert.AreNotEqual(Hex(wildcard.FrameColour), Hex(unassigned.FrameColour));
            Assert.IsTrue(unassigned.TopBand.All(c => c.a < 1f), "its bands are faded");
        }

        [Test]
        public void CapturedRoguePlanet_ShowsOnlyItsStarSystem_AndSaysItWasCaptured()
        {
            var wildcard = Face(Rogue);
            var captured = Face(Rogue, CardPlacement.CapturedIn(StarSystemId.Cygnus));

            CollectionAssert.AreEqual(new[] { "#63C9F2" }, Hexes(captured.TopBand));
            Assert.AreEqual("#63C9F2", Hex(captured.FrameColour));
            Assert.AreEqual("Captured", captured.Label);
            Assert.AreNotEqual(wildcard.Label, captured.Label);
        }

        [Test]
        public void APlacementOnlyChangesARoguePlanet()
        {
            var planet = Face(Orion);
            var unassigned = Face(Orion, CardPlacement.Unassigned);

            Assert.AreEqual(planet.Label, unassigned.Label);
            Assert.AreEqual(Hex(planet.FrameColour), Hex(unassigned.FrameColour));
        }

        [Test]
        public void EditedColours_AreTheOnesShown()
        {
            var colours = new CardColours(CardPalette.Hex("#123456"), new[] { CardPalette.Hex("#654321") }, new Color[0]);

            var face = CardFace.For(Bounty, colours);

            Assert.AreEqual("#123456", Hex(face.FrameColour));
            Assert.AreEqual("#123456", Hex(face.IconColour));
            CollectionAssert.AreEqual(new[] { "#654321" }, Hexes(face.TopBand));
        }

        [Test]
        public void TaxTable_LabelsEachRowByItsPlanetCount()
        {
            var rows = CardVisualDefaults.TaxTable(StarSystems.Get(StarSystemId.Lyra));

            CollectionAssert.AreEqual(new[] { 1, 2 }, rows.Select(r => r.Count));
        }
    }
}
