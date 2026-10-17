using System.IO;
using System.Linq;
using NUnit.Framework;
using StarCartel.EditorTools;
using UnityEditor;
using UnityEngine;

namespace StarCartel.Tests
{
    /// <summary>The placeholder images of the game screen all appear in the art list (docs/art-list.md), with their purpose, size and format.</summary>
    public class ArtListTests
    {
        private const string ArtList = "docs/art-list.md";

        [Test]
        public void EveryPlaceholderImage_IsNamedInTheArtList()
        {
            var list = File.ReadAllText(ArtList);
            var files = Directory.GetFiles(PlaceholderArt.Folder, "*.png");

            Assert.GreaterOrEqual(files.Length, 4, "The Orbit Rail placeholders exist.");
            foreach (var file in files)
                StringAssert.Contains($"`{Path.GetFileName(file)}`", list, $"{file} is missing from {ArtList}.");
        }

        [Test]
        public void EveryPlaceholderImage_IsASprite_ThatMatchesItsListedSize()
        {
            var list = File.ReadAllLines(ArtList);
            foreach (var file in Directory.GetFiles(PlaceholderArt.Folder, "*.png"))
            {
                var path = file.Replace('\\', '/');
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                Assert.IsNotNull(sprite, $"{path} is imported as a sprite.");
                var row = list.Single(l => l.StartsWith($"| `{Path.GetFileName(file)}`"));
                StringAssert.Contains($"{sprite.texture.width}x{sprite.texture.height}", row, $"{path} has the size the art list gives.");
            }
        }

        [Test]
        public void SpaceBackgroundAndPlanetRim_AreAtLeastTheirFinalArtSizes()
        {
            var space = AssetDatabase.LoadAssetAtPath<Sprite>(PlaceholderArt.SpaceBackground).texture;
            var rim = AssetDatabase.LoadAssetAtPath<Sprite>(PlaceholderArt.PlanetRim).texture;
            Assert.GreaterOrEqual(space.width, 2048);
            Assert.GreaterOrEqual(space.height, 1152);
            Assert.GreaterOrEqual(rim.width, 2048);
            Assert.GreaterOrEqual(rim.height, 512);
        }
    }
}
