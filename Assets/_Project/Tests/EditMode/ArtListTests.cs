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

        [Test]
        public void ThrusterKey_NeedsNoWarpRingArt()
        {
            StringAssert.DoesNotContain("warp-ring.png", File.ReadAllText(ArtList));
            StringAssert.DoesNotContain("9.2 Warp ring", File.ReadAllText(GameScreenArtBook));
            Assert.IsFalse(File.Exists(PlaceholderArt.Folder + "/warp-ring.png"));
        }

        private const string GameScreenArtBook = "docs/art/game-screen-art-book.md";
        private const string VisualPromptBook = "docs/art/visual-prompt-book.md";

        [Test]
        public void VaultDoor_ReplacesTheVaultCrystalInTheArtBookAndTheArtList()
        {
            var book = File.ReadAllText(GameScreenArtBook);
            var list = File.ReadAllText(ArtList);

            StringAssert.Contains("`vault-door.png`", book, "The art book prompts the vault door.");
            StringAssert.Contains("`vault-door.png`", list, "The art list names the vault door.");
            StringAssert.DoesNotContain("`vault-crystal.png`", book, "The Vault crystal prompt is gone.");
        }

        [TestCase("menu.bg.png")]
        [TestCase("menu.station.png")]
        [TestCase("menu.gasgiant.png")]
        [TestCase("menu.moon.png")]
        [TestCase("menu.horizon.png")]
        [TestCase("menu.fg.png")]
        public void MainMenuLayer_HasItsOwnPromptAndArtListRow(string file)
        {
            StringAssert.Contains($"`{file}`", File.ReadAllText(VisualPromptBook), $"{file} has a prompt in the visual prompt book.");
            StringAssert.Contains($"| `{file}`", File.ReadAllText(ArtList), $"{file} has a row in the art list.");
        }

        [TestCase("menu.bg", 2880, 1620)]
        [TestCase("menu.station", 512, 256)]
        [TestCase("menu.gasgiant", 1280, 800)]
        [TestCase("menu.moon", 512, 512)]
        [TestCase("menu.horizon", 4096, 1024)]
        [TestCase("menu.fg", 2880, 1620)]
        public void ArenaLayer_IsOneFullSizeSprite_ProtectedFromPlaceholderGeneration(string name, int width, int height)
        {
            var path = MenuArt.Folder + "/" + name + ".png";
            var sprites = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().ToArray();
            Assert.AreEqual(1, sprites.Length);
            Assert.AreEqual(new Rect(0, 0, width, height), sprites[0].rect);
            var manifestText = File.ReadAllText(PlaceholderArt.ManifestPath);
            StringAssert.DoesNotContain(path, manifestText, "Painted menu layers are not placeholders.");
            var manifest = PlaceholderManifest.Parse(manifestText);
            Assert.IsFalse(manifest.ShouldRegenerate(path, File.ReadAllBytes(path)), "The painted layer is protected from placeholder generation.");
            Assert.IsFalse(File.Exists(MenuArt.Folder + "/menu.mid.png"));
        }

        [Test]
        public void RetiredMainMenuMidLayer_IsNoLongerPrompted()
        {
            StringAssert.DoesNotContain("`menu.mid.png`", File.ReadAllText(VisualPromptBook),
                "The Horizon Arena has no single mid layer any more.");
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
            Assert.GreaterOrEqual(rim.width, 4096);
            Assert.GreaterOrEqual(rim.height, 1024);
        }

        [TestCase("space-background")]
        [TestCase("planet-rim")]
        [TestCase("ringed-planet")]
        [TestCase("ambient-moon")]
        [TestCase("satellite")]
        [TestCase("asteroid")]
        public void BackgroundSprites_ShowEveryVisiblePixelOfTheirPicture(string name)
        {
            var path = $"Assets/_Project/Art/Placeholders/{name}.png";
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            var texture = new Texture2D(2, 2);
            Assert.IsTrue(texture.LoadImage(File.ReadAllBytes(path)));
            var pixels = texture.GetPixels32();
            int left = texture.width, right = -1, bottom = texture.height, top = -1;
            for (var y = 0; y < texture.height; y++)
                for (var x = 0; x < texture.width; x++)
                {
                    if (pixels[y * texture.width + x].a <= 8) continue;
                    left = Mathf.Min(left, x); right = Mathf.Max(right, x);
                    bottom = Mathf.Min(bottom, y); top = Mathf.Max(top, y);
                }
            // The importer may shrink a large picture (the sprite then reports its rect in the shrunk size), so compare in source pixels.
            var scale = (float)texture.width / sprite.texture.width;
            var rect = new Rect(sprite.rect.x * scale, sprite.rect.y * scale, sprite.rect.width * scale, sprite.rect.height * scale);
            Assert.LessOrEqual(rect.xMin, left, $"{name}: the sprite cuts off the left of the picture.");
            Assert.GreaterOrEqual(rect.xMax, right + 1, $"{name}: the sprite cuts off the right of the picture.");
            Assert.LessOrEqual(rect.yMin, bottom, $"{name}: the sprite cuts off the bottom of the picture.");
            Assert.GreaterOrEqual(rect.yMax, top + 1, $"{name}: the sprite cuts off the top of the picture.");
            Object.DestroyImmediate(texture);
        }
    }
}
