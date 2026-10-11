using System.Linq;
using NUnit.Framework;
using StarCartel.EditorTools;
using StarCartel.Interaction;
using StarCartel.Presentation;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace StarCartel.Tests
{
    /// <summary>
    /// <see cref="FontAssetSetup"/>: the TMP font assets must not pick up kerning at runtime. TMP 2.0 gave the
    /// Rajdhani assets Orbitron-ExtraBold's kerning by glyph index (e.g. "e" + "f" pulled 0.3 em together),
    /// so letters overlapped.
    /// </summary>
    public class FontAssetSetupTests
    {
        [TestCaseSource(typeof(FontAssetSetup), nameof(FontAssetSetup.SourceFonts))]
        public void CrystalAmountsRenderTheCutGemOnTheBaselineInTheTextColour(string fontName)
        {
            Assert.IsNotNull(Resources.Load<TMP_SpriteAsset>("Sprite Assets/CutGem"));
            var root = new GameObject("Glyph test", typeof(RectTransform), typeof(Canvas));
            try
            {
                var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetSetup.AssetPath(fontName));
                var colour = new Color32(47, 230, 196, 255);
                var text = Ui.Text("Amount", root.transform, font, 36, colour, TextAlignmentOptions.Left, Crystals.Format(5));
                text.rectTransform.sizeDelta = new Vector2(400, 100);
                foreach (var size in new[] { 16f, 36f, 64f })
                {
                    text.fontSize = size;
                    text.ForceMeshUpdate(true, true);
                    // TMP overwrites spriteCount with its unincremented m_spriteCount during GenerateTextMesh.
                    Assert.AreEqual(1, text.textInfo.characterInfo.Take(text.textInfo.characterCount)
                        .Count(character => character.elementType == TMP_TextElementType.Sprite), fontName);
                    var amount = text.textInfo.characterInfo[0];
                    var gem = text.textInfo.characterInfo[1];
                    Assert.AreEqual(TMP_TextElementType.Sprite, gem.elementType);
                    Assert.AreEqual(amount.baseLine, gem.baseLine, 0.01f);
                    Assert.GreaterOrEqual(gem.origin, amount.xAdvance - 0.01f);
                    Assert.AreEqual(colour, gem.vertex_BL.color);
                    Assert.Greater(gem.topRight.y, gem.bottomLeft.y);
                }
            }
            finally { Object.DestroyImmediate(root); }
        }

        [TestCaseSource(typeof(FontAssetSetup), nameof(FontAssetSetup.SourceFonts))]
        public void GeneratedFontAsset_DoesNotFetchFontFeaturesAndHasNoKerning(string fontName)
        {
            var fontAsset = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetSetup.AssetPath(fontName));

            Assert.IsNotNull(fontAsset, fontName);
            Assert.IsFalse(fontAsset.getFontFeatures, fontName);
            Assert.IsEmpty(fontAsset.fontFeatureTable.glyphPairAdjustmentRecords, fontName);
        }

        [Test]
        public void ApplySettings_TurnsOffFontFeaturesAndDropsKerning()
        {
            var font = AssetDatabase.LoadAssetAtPath<Font>("Assets/_Project/Art/Fonts/Rajdhani-Medium.ttf");
            TMP_FontAsset fontAsset = TMP_FontAsset.CreateFontAsset(
                font, 90, 9, GlyphRenderMode.SDFAA, 256, 256, AtlasPopulationMode.Dynamic);
            fontAsset.fontFeatureTable.glyphPairAdjustmentRecords.Add(new GlyphPairAdjustmentRecord(
                new GlyphAdjustmentRecord(74, new GlyphValueRecord(0, 0, -27.27f, 0)),
                new GlyphAdjustmentRecord(75, new GlyphValueRecord())));

            try
            {
                FontAssetSetup.ApplySettings(fontAsset);

                Assert.IsFalse(fontAsset.getFontFeatures);
                Assert.IsEmpty(fontAsset.fontFeatureTable.glyphPairAdjustmentRecords);
            }
            finally
            {
                Object.DestroyImmediate(fontAsset);
            }
        }
    }
}
