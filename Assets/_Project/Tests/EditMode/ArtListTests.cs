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

        [TestCase("ship-fighter.png", 256, 128)]
        [TestCase("ship-raider.png", 256, 128)]
        [TestCase("ship-cruiser.png", 512, 256)]
        [TestCase("ship-interceptor.png", 256, 128)]
        [TestCase("ship-bomber.png", 256, 128)]
        [TestCase("ship-corvette.png", 512, 256)]
        [TestCase("ship-drone.png", 128, 64)]
        [TestCase("ship-gunship.png", 512, 256)]
        [TestCase("ship-scout.png", 128, 64)]
        [TestCase("ship-carrier.png", 1024, 512)]
        public void SkyTrafficShip_IsOneFullSizeSpriteWithCenteredPivot(string file, int width, int height)
        {
            var path = $"{PlaceholderArt.Folder}/{file}";
            var sprites = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().ToArray();
            Assert.AreEqual(1, sprites.Length, path);
            Assert.AreEqual(new Rect(0, 0, width, height), sprites[0].rect, path);
            Assert.AreEqual(new Vector2(width / 2f, height / 2f), sprites[0].pivot, path);
        }

        [TestCase(PlaceholderArt.VaultCrystal, "1ddf2a7b82961b241bbd21e7065d75e2", -8965570570286941838L, false)]
        [TestCase(PlaceholderArt.WarpRing, "95b35eb62721ae342a38ee801cf976c8", -2679541335646880407L, true)]
        public void ResizedControlArt_ShowsTheFullImage_AndKeepsItsSpriteIdentity(
            string path, string expectedGuid, long expectedId, bool expectedSceneDependency)
        {
            var sprite = PlaceholderArt.Load(path);
            Assert.IsNotNull(sprite);
            Assert.IsTrue(AssetDatabase.TryGetGUIDAndLocalFileIdentifier(sprite, out string guid, out long localId));
            Assert.AreEqual(expectedGuid, guid, "Replacing the art keeps the existing texture GUID.");
            Assert.AreEqual(expectedId, localId, "The sprite keeps its existing local identifier.");
            Assert.AreEqual(expectedSceneDependency,
                AssetDatabase.GetDependencies("Assets/_Project/Scenes/Game.unity").Contains(path),
                "The Warp Ring remains in the scene; the Vault crystal is replaced by the procedural door.");
            Assert.AreEqual(new Rect(0f, 0f, sprite.texture.width, sprite.texture.height), sprite.rect,
                "The visible sprite includes the whole regenerated control instead of its former lower-left slice.");
        }

        [Test]
        public void EveryPlaceholderImage_IsNamedInTheArtList()
        {
            var list = File.ReadAllText(ArtList);
            var files = Directory.GetFiles(PlaceholderArt.Folder, "*.png");

            Assert.GreaterOrEqual(files.Length, 4, "The game screen placeholders exist.");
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

        [Test]
        public void FloorNebula_Is2048x1024_WithTransparentEdges_AndSoftColourInTheMiddle()
        {
            var texture = new Texture2D(2, 2);
            Assert.IsTrue(texture.LoadImage(File.ReadAllBytes(PlaceholderArt.FloorNebula)));
            Assert.AreEqual(2048, texture.width);
            Assert.AreEqual(1024, texture.height);
            foreach (var (u, v) in new[] { (0.5f, 0f), (0.5f, 1f), (0f, 0.5f), (1f, 0.5f), (0f, 0f), (1f, 1f), (1f, 0f), (0f, 1f) })
                Assert.Less(texture.GetPixelBilinear(u, v).a, 0.02f, $"The nebula has faded out at ({u}, {v}).");
            Assert.Greater(texture.GetPixelBilinear(0.25f, 0.5f).a, 0.3f, "The violet cloud lies on the left.");
            Assert.Greater(texture.GetPixelBilinear(0.75f, 0.5f).a, 0.3f, "The teal cloud lies on the right.");
            Object.DestroyImmediate(texture);
        }
    }
}
