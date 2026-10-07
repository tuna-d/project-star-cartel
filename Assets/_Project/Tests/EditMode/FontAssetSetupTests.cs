using NUnit.Framework;
using StarCartel.EditorTools;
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
