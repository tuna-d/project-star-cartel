using System.Linq;
using NUnit.Framework;
using StarCartel.EditorTools;
using StarCartel.GameCore;
using StarCartel.Presentation;
using UnityEditor;
using UnityEngine;

namespace StarCartel.Tests
{
    /// <summary><see cref="CardVisualGenerator"/>: one visual asset per Card Definition id, generated from the deck factory.</summary>
    public class CardVisualGeneratorTests
    {
        private const string Folder = "Assets/_Project/Tests/EditMode/GeneratedCardVisuals";
        private const string LibraryPath = Folder + "/CardVisualLibrary.asset";
        private const string IconFolder = Folder + "/Icons";

        [SetUp]
        public void CleanFolder() => AssetDatabase.DeleteAsset(Folder);

        [TearDown]
        public void RemoveFolder() => AssetDatabase.DeleteAsset(Folder);

        private static CardVisualLibrary Generate() => CardVisualGenerator.Generate(Folder, LibraryPath, IconFolder);

        [Test]
        public void Generate_CreatesOneVisualPerCardDefinitionId()
        {
            var library = Generate();

            var ids = CardVisualDefaults.DistinctDefinitions().Select(d => d.Id).ToList();
            CollectionAssert.AreEquivalent(ids, library.Visuals.Select(v => v.CardId));
            foreach (var id in ids)
                Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<CardVisual>($"{Folder}/{id}.asset"), id);
        }

        [Test]
        public void Generate_FillsEachVisualWithItsDefaults()
        {
            var library = Generate();

            var orion = library.Find("planet.orion");
            var defaults = CardVisualDefaults.For(DeckFactory.CreateDeck().First(d => d.Id == "planet.orion"));
            Assert.AreEqual(defaults.DisplayName, orion.DisplayName);
            Assert.AreEqual(defaults.RuleText, orion.RuleText);
            Assert.AreEqual(defaults.FullRuleText, orion.FullRuleText);
            Assert.AreEqual(defaults.ThemeColour, orion.ThemeColour);
            Assert.IsNull(orion.Icon);
        }

        [Test]
        public void Regenerate_KeepsEditedText()
        {
            var bounty = Generate().Find("action.bounty");
            bounty.Edit("Wanted", "Someone pays you 5 Cr.", "Choose anyone. They pay you 5 Cr.");
            EditorUtility.SetDirty(bounty);
            AssetDatabase.SaveAssets();

            var regenerated = Generate().Find("action.bounty");

            Assert.AreEqual("Wanted", regenerated.DisplayName);
            Assert.AreEqual("Someone pays you 5 Cr.", regenerated.RuleText);
            Assert.AreEqual("Choose anyone. They pay you 5 Cr.", regenerated.FullRuleText);
        }

        [Test]
        public void Regenerate_FillsTextThatWasCleared()
        {
            var bounty = Generate().Find("action.bounty");
            bounty.Edit("", "", "");
            AssetDatabase.SaveAssets();

            var regenerated = Generate().Find("action.bounty");

            Assert.AreEqual("Bounty", regenerated.DisplayName);
            Assert.IsNotEmpty(regenerated.RuleText);
            Assert.IsNotEmpty(regenerated.FullRuleText);
        }

        [Test]
        public void Generate_GivesEachVisualItsDefaultColours()
        {
            var library = Generate();

            foreach (var definition in CardVisualDefaults.DistinctDefinitions())
            {
                var id = definition.Id;
                var defaults = CardVisualDefaults.For(definition).Colours;
                var colours = library.Find(id).Colours;
                Assert.AreEqual(defaults.Theme, colours.Theme, id);
                CollectionAssert.AreEqual(defaults.TopBand, colours.TopBand, id);
                CollectionAssert.AreEqual(defaults.Ribbon, colours.Ribbon, id);
            }
        }

        [Test]
        public void Generate_GivesEveryActionCardItsOwnIcon()
        {
            var library = Generate();

            var icons = CardVisualDefaults.DistinctDefinitions()
                .Where(d => d.Kind == CardKind.Action)
                .Select(d => library.Find(d.Id).Icon)
                .ToList();

            CollectionAssert.AllItemsAreNotNull(icons);
            CollectionAssert.AllItemsAreUnique(icons);
        }

        [Test]
        public void Generate_GivesEveryTaxLevyTheLevyIcon_AndPlanetsNone()
        {
            var library = Generate();

            var levy = library.Find("tax.universal").Icon;
            Assert.IsNotNull(levy);
            foreach (var definition in CardVisualDefaults.DistinctDefinitions())
            {
                var icon = library.Find(definition.Id).Icon;
                if (definition.Kind == CardKind.RegionalTaxLevy) Assert.AreEqual(levy, icon, definition.Id);
                if (definition.IsPlanet) Assert.IsNull(icon, definition.Id);
            }
        }

        [Test]
        public void Generate_GivesEveryCrystalTheSameFacetedIcon()
        {
            var library = Generate();
            var crystal = library.Find("money.1").Icon;
            Assert.IsNotNull(crystal);
            Assert.AreEqual("FacetedCrystal", crystal.name);
            foreach (var definition in CardVisualDefaults.DistinctDefinitions().Where(d => d.Kind == CardKind.Money))
                Assert.AreEqual(crystal, library.Find(definition.Id).Icon, definition.Id);
        }

        [Test]
        public void Generate_SavesTheIconsAsSpritesInTheIconFolder()
        {
            Generate();

            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{IconFolder}/{CardIcon.RaiseShields}.png");
            Assert.IsNotNull(sprite);
            Assert.AreEqual(CardVisualGenerator.IconSize, sprite.texture.width);
        }

        [Test]
        public void Generate_GivesSystemInvasionASimplifiedIconOnlyAtSmallSizes()
        {
            var library = Generate();
            var invasion = library.Find("action.system-invasion");
            Assert.IsNotNull(invasion.SmallIcon);
            Assert.AreEqual(new Rect(0f, 0f, 64f, 64f), invasion.SmallIcon.rect, "Keep the entire icon in one sprite");
            Assert.AreNotEqual(invasion.Icon, invasion.IconForSize(32f));
            Assert.AreEqual(invasion.SmallIcon, invasion.IconForSize(64f));
            Assert.AreEqual(invasion.Icon, invasion.IconForSize(84f));
            foreach (var visual in library.Visuals.Where(v => v != invasion))
                Assert.AreEqual(visual.Icon, visual.IconForSize(32f), visual.CardId);

            Assert.AreEqual(invasion.SmallIcon, Generate().Find(invasion.CardId).SmallIcon);
        }

        [Test]
        public void Regenerate_LeavesUnchangedIconFilesAlone()
        {
            Generate();
            var path = $"{IconFolder}/{CardIcon.Bounty}.png";
            var written = System.IO.File.GetLastWriteTimeUtc(path);

            Generate();

            Assert.AreEqual(written, System.IO.File.GetLastWriteTimeUtc(path));
        }

        [Test]
        public void Regenerate_KeepsEditedColoursAndIcons()
        {
            var bounty = Generate().Find("action.bounty");
            var warpIcon = AssetDatabase.LoadAssetAtPath<Sprite>($"{IconFolder}/{CardIcon.WarpJump}.png");
            var edited = new CardColours(Color.blue, new[] { Color.green }, new[] { Color.yellow });
            bounty.EditLook(edited, warpIcon);
            EditorUtility.SetDirty(bounty);
            AssetDatabase.SaveAssets();

            var regenerated = Generate().Find("action.bounty");

            Assert.AreEqual(Color.blue, regenerated.Colours.Theme);
            CollectionAssert.AreEqual(new[] { Color.green }, regenerated.Colours.TopBand);
            CollectionAssert.AreEqual(new[] { Color.yellow }, regenerated.Colours.Ribbon);
            Assert.AreEqual(warpIcon, regenerated.Icon);
        }

        [Test]
        public void Regenerate_GivesAVisualFromAnOlderCardLayoutTheNewColours()
        {
            var bounty = Generate().Find("action.bounty");
            var serialized = new SerializedObject(bounty);
            serialized.FindProperty("layoutVersion").intValue = 2;
            serialized.FindProperty("themeColour").colorValue = CardPalette.Hex("#F0475A");
            serialized.FindProperty("topBand").ClearArray();
            serialized.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();

            var regenerated = Generate().Find("action.bounty");

            Assert.AreEqual(CardPalette.Hex("#FF3B47"), regenerated.Colours.Theme);
            CollectionAssert.AreEqual(new[] { CardPalette.Hex("#FF3B47") }, regenerated.Colours.TopBand);
        }

        [Test]
        public void Find_ReturnsNullForAnUnknownId()
        {
            Assert.IsNull(Generate().Find("no.such-card"));
        }
    }
}
