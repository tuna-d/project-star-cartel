using System.Linq;
using NUnit.Framework;
using StarCartel.EditorTools;
using StarCartel.GameCore;
using StarCartel.Presentation;
using UnityEditor;

namespace StarCartel.Tests
{
    /// <summary><see cref="CardVisualGenerator"/>: one visual asset per Card Definition id, generated from the deck factory.</summary>
    public class CardVisualGeneratorTests
    {
        private const string Folder = "Assets/_Project/Tests/EditMode/GeneratedCardVisuals";
        private const string LibraryPath = Folder + "/CardVisualLibrary.asset";

        [SetUp]
        public void CleanFolder() => AssetDatabase.DeleteAsset(Folder);

        [TearDown]
        public void RemoveFolder() => AssetDatabase.DeleteAsset(Folder);

        private static CardVisualLibrary Generate() => CardVisualGenerator.Generate(Folder, LibraryPath);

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
        public void Find_ReturnsNullForAnUnknownId()
        {
            Assert.IsNull(Generate().Find("no.such-card"));
        }
    }
}
