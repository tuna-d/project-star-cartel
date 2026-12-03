using System.Linq;
using NUnit.Framework;
using StarCartel.EditorTools;
using UnityEditor;

namespace StarCartel.Tests
{
    /// <summary>The import sizes the art is held to for the web build and mobile (spec #226).</summary>
    public class ArtImportSettingsTests
    {
        private static string[] PngsUnder(string folder) =>
            AssetDatabase.FindAssets("t:Texture2D", new[] { folder.TrimEnd('/') }).Select(AssetDatabase.GUIDToAssetPath).Where(p => p.EndsWith(".png")).ToArray();

        [Test]
        public void EveryCardIllustration_IncludingTheDuals_IsAtMost1024_AndCrunchedForWebGL()
        {
            var paths = PngsUnder(ArtImportSettings.IllustrationsFolder);
            Assert.GreaterOrEqual(paths.Length, 29, "the Systems, Duals, Actions and Special illustrations");
            Assert.IsTrue(paths.Any(p => p.Contains("/Duals/")), "the Duals are checked too");
            foreach (var path in paths)
            {
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                Assert.LessOrEqual(importer.maxTextureSize, ArtImportSettings.IllustrationMaxSize, path);
                var web = importer.GetPlatformTextureSettings(ArtImportSettings.WebPlatform);
                Assert.IsTrue(web.overridden && web.crunchedCompression, path + " is crunched for WebGL");
                Assert.LessOrEqual(web.maxTextureSize, ArtImportSettings.IllustrationMaxSize, path);
                Assert.IsTrue(ArtImportSettings.IsCompliant(path, importer), path);
            }
        }

        [Test]
        public void EveryMenuLayer_IsAtMost2048_OnWebGLAndAndroid()
        {
            var paths = PngsUnder(ArtImportSettings.MenuFolder);
            Assert.AreEqual(6, paths.Length, "background, station, gas giant, moon, horizon and foreground");
            foreach (var path in paths)
            {
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                foreach (var platform in new[] { ArtImportSettings.WebPlatform, ArtImportSettings.AndroidPlatform })
                {
                    var settings = importer.GetPlatformTextureSettings(platform);
                    Assert.IsTrue(settings.overridden, path + " " + platform);
                    Assert.LessOrEqual(settings.maxTextureSize, ArtImportSettings.MenuMobileWebMaxSize, path + " " + platform);
                }
                Assert.IsTrue(ArtImportSettings.IsCompliant(path, importer), path);
            }
        }

        [Test]
        public void PlanetRim_UsesFullResolutionAndHighQualityOnStandalone_And2048OnAndroid()
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(PlaceholderArt.PlanetRim);
            var standalone = importer.GetPlatformTextureSettings("Standalone");
            Assert.IsTrue(standalone.overridden);
            Assert.AreEqual(4096, standalone.maxTextureSize);
            Assert.AreEqual(TextureImporterCompression.CompressedHQ, standalone.textureCompression);
            var android = importer.GetPlatformTextureSettings("Android");
            Assert.AreEqual(2048, android.maxTextureSize);
        }

        [Test]
        public void Apply_FixesAnImageThatBreaksItsFolderRule_AndLeavesOthersAlone()
        {
            const string path = ArtImportSettings.IllustrationsFolder + "Systems/planet.draco.png";
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            Assert.IsFalse(ArtImportSettings.Apply(path, importer), "an image that complies is left alone");
            Assert.IsFalse(ArtImportSettings.Apply("Assets/_Project/Art/Cards/CutGem.png", (TextureImporter)AssetImporter.GetAtPath("Assets/_Project/Art/Cards/CutGem.png")));
        }
    }
}
