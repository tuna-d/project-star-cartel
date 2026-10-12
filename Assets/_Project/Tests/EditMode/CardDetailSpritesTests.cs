using NUnit.Framework;
using StarCartel.EditorTools;
using StarCartel.Presentation;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace StarCartel.Tests
{
    /// <summary>The Cut Gem, Cash Value pill and Crystal chip sprites (spec #226).</summary>
    public class CardDetailSpritesTests
    {
        private static Color32 At(Color32[] pixels, int size, float x, float y) =>
            pixels[Mathf.Clamp((int)(y * size), 0, size - 1) * size + Mathf.Clamp((int)(x * size), 0, size - 1)];

        [Test]
        public void CutGem_IsABrilliantCut_LitOnTopAndDarkerInTheLeftPavilion_WithClearCorners()
        {
            const int size = 96;
            var pixels = CardDetailSprites.Paint(size, size, CardDetailSprites.Gem, 2);

            Assert.AreEqual(0, At(pixels, size, 0.02f, 0.98f).a, "outside the gem is clear");
            Assert.AreEqual(0, At(pixels, size, 0.97f, 0.02f).a);
            Assert.AreEqual(255, At(pixels, size, 0.5f, 0.55f).a, "the centre is solid");
            Assert.AreEqual(255, At(pixels, size, 0.5f, 0.03f + 0.1f).a, "the tip of the pavilion is inside");
            var crown = At(pixels, size, 0.30f, 1f - 5f / 24f).r; // left crown facet
            var left = At(pixels, size, 0.18f, 1f - 10f / 24f).r; // left pavilion
            var right = At(pixels, size, 0.8f, 1f - 10f / 24f).r; // right pavilion
            Assert.Greater(crown, right, "light top facets over a darker pavilion");
            Assert.Greater(right, left, "the left pavilion is the darkest facet");
        }

        [Test]
        public void CutGemSpriteAsset_UsesTheBrilliantCutTexture_AndIsRegistered()
        {
            CutGemSetup.Create();
            var asset = Resources.Load<TMP_SpriteAsset>("Sprite Assets/CutGem");
            Assert.IsNotNull(asset);
            Assert.AreEqual(AssetDatabase.LoadAssetAtPath<Texture2D>(CardDetailSprites.GemPath), asset.spriteSheet);
            Assert.AreEqual(0, asset.GetSpriteIndexFromName("cut-gem"));
            var importer = (TextureImporter)AssetImporter.GetAtPath(CardDetailSprites.GemPath);
            Assert.IsTrue(importer.mipmapEnabled, "the gem is shown at text size, where mipmaps keep it clean");
        }

        [Test]
        public void PillCapsule_FillsTheMiddle_AndItsRingIsHollow()
        {
            var fill = CardDetailSprites.PillFill(0.5f, 0.5f);
            var ring = CardDetailSprites.PillRing(0.5f, 0.5f);
            Assert.AreEqual(1f, fill.y);
            Assert.AreEqual(0f, ring.y, "hollow in the middle");
            Assert.AreEqual(1f, CardDetailSprites.PillRing(0.5f, 0.01f).y, "solid at the border");
            Assert.AreEqual(0f, CardDetailSprites.PillFill(0.005f, 0.02f).y, "round at the corners");
        }

        [Test]
        public void ChipRing_HasTwelveLightNotches_StartingAtTwentyTwoAndAHalfDegrees()
        {
            // Just inside the ring at the top: the value colour; at 26 degrees clockwise from the top: a light notch.
            float Notch(float degrees)
            {
                var radians = degrees * Mathf.Deg2Rad;
                var r = 0.88f;
                return CardDetailSprites.ChipNotches(0.5f + 0.5f * r * Mathf.Sin(radians), 0.5f + 0.5f * r * Mathf.Cos(radians)).y;
            }
            Assert.AreEqual(0f, Notch(10f));
            Assert.AreEqual(1f, Notch(26f));
            Assert.AreEqual(1f, Notch(26f + 30f * 5));
            Assert.AreEqual(0f, CardDetailSprites.ChipNotches(0.5f, 0.5f).y, "nothing inside the ring");
            Assert.AreEqual(1f, CardDetailSprites.ChipRing(0.5f, 0.5f + 0.5f * 0.88f).y);
        }

        [Test]
        public void ChipDisc_IsLitFromTheUpperLeft()
        {
            Assert.Greater(CardDetailSprites.ChipDisc(0.4f, 0.65f).x, CardDetailSprites.ChipDisc(0.8f, 0.2f).x);
        }

        private static float AlphaOf(string path)
        {
            var texture = new Texture2D(2, 2);
            try
            {
                Assert.IsTrue(texture.LoadImage(System.IO.File.ReadAllBytes(path)));
                return texture.GetPixel(2, 2).a;
            }
            finally { Object.DestroyImmediate(texture); }
        }

        [Test]
        public void Ensure_PaintsAgain_WhenTheFileWasMadeByAnOtherGeneratorVersion_AndKeepsAFileOfTheCurrentOne()
        {
            const string folder = "Assets/__EnsureVersionTest";
            const string path = folder + "/Dot.png";
            AssetDatabase.CreateFolder("Assets", "__EnsureVersionTest");
            try
            {
                Assert.IsNotNull(CardDetailSprites.Ensure(path, 8, 8, (x, y) => new Vector2(1f, 1f), samples: 1));
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                Assert.AreEqual(CardDetailSprites.Marker, importer.userData, "a painted sprite carries the generator's version");
                Assert.AreEqual(1f, AlphaOf(path), 0.01f);

                // The same version keeps the file, whatever the painting code says now.
                CardDetailSprites.Ensure(path, 8, 8, (x, y) => Vector2.zero, samples: 1);
                Assert.AreEqual(1f, AlphaOf(path), 0.01f);

                // A file of an other version is painted again.
                importer.userData = "generator:0";
                importer.SaveAndReimport();
                CardDetailSprites.Ensure(path, 8, 8, (x, y) => Vector2.zero, samples: 1);
                Assert.AreEqual(0f, AlphaOf(path), 0.01f);
                Assert.AreEqual(CardDetailSprites.Marker, ((TextureImporter)AssetImporter.GetAtPath(path)).userData);
            }
            finally { AssetDatabase.DeleteAsset(folder); }
        }

        [Test]
        public void Sheen_RunsFromTheTopLeftIntoTheFace()
        {
            Assert.AreEqual(0.4f, CardDetailSprites.Sheen(0f, 1f).y, 0.05f);
            Assert.AreEqual(0f, CardDetailSprites.Sheen(1f, 0f).y, 0.001f);
        }
    }
}
