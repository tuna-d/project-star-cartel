using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace StarCartel.EditorTools
{
    /// <summary>
    /// Orbitron + Rajdhani icin TextMeshPro font asset'lerini olusturur (oyun dili Ingilizce).
    /// Proje acilinca asset'ler yoksa bir kez otomatik calisir; menuden de calistirilabilir:
    /// Star Cartel -> Font Asset'lerini Olustur. Var olan asset'leri yeniden uretmez, sadece ayarlarini duzeltir.
    /// </summary>
    [InitializeOnLoad]
    public static class FontAssetSetup
    {
        private const string FontsFolder = "Assets/_Project/Art/Fonts";

        // Onceden atlasa islenecek karakterler: ASCII + oyunda kullanilan birkac sembol.
        // Asset'ler Dynamic oldugu icin listede olmayan bir karakter gerekirse otomatik eklenir.
        private const string BakedCharacters =
            " !\"#$%&'()*+,-./0123456789:;<=>?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[\\]^_`abcdefghijklmnopqrstuvwxyz{|}~" +
            "×→←—–·•…";

        public static readonly string[] SourceFonts =
        {
            "Rajdhani-Medium",
            "Rajdhani-Bold",
            "Orbitron-ExtraBold",
            "Orbitron-Black",
            "Audiowide-Regular",
            "TitilliumWeb-Regular",
        };

        static FontAssetSetup()
        {
            EditorApplication.delayCall += () =>
            {
                if (!AllAssetsExist()) CreateAll();
            };
        }

        [MenuItem("Star Cartel/Font Asset'lerini Olustur")]
        public static void CreateAll()
        {
            CutGemSetup.Create();
            var created = new Dictionary<string, TMP_FontAsset>();

            foreach (string name in SourceFonts)
            {
                TMP_FontAsset asset = LoadOrCreate(name);
                if (asset == null) continue;
                ApplySettings(asset);
                EditorUtility.SetDirty(asset);
                created[name] = asset;
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[Star Cartel] TMP font asset'leri hazir: " + string.Join(", ", created.Keys));
        }

        private static bool AllAssetsExist()
        {
            if (!File.Exists(CutGemSetup.AssetPath)) return false;
            foreach (string name in SourceFonts)
            {
                if (!File.Exists(AssetPath(name))) return false;
            }
            return true;
        }

        public static string AssetPath(string fontName) => $"{FontsFolder}/{fontName} SDF.asset";

        /// <summary>
        /// Turns off runtime font features and drops any kerning already stored. When TMP 2.0 fetches kerning for
        /// glyphs it adds at runtime, it can read it from another font face the shared FontEngine has loaded: the
        /// Rajdhani assets (Rajdhani has no kerning) ended up holding Orbitron-ExtraBold's kerning by glyph index,
        /// which pulled "e" + "f" and "e" + "g" 0.3 em together until the letters overlapped.
        /// </summary>
        public static void ApplySettings(TMP_FontAsset fontAsset)
        {
            fontAsset.getFontFeatures = false;
            fontAsset.fontFeatureTable.glyphPairAdjustmentRecords.Clear();
            fontAsset.ReadFontAssetDefinition();
        }

        private static TMP_FontAsset LoadOrCreate(string fontName)
        {
            string assetPath = AssetPath(fontName);
            var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(assetPath);
            if (existing != null) return existing;

            var font = AssetDatabase.LoadAssetAtPath<Font>($"{FontsFolder}/{fontName}.ttf");
            if (font == null)
            {
                Debug.LogWarning($"[Star Cartel] Font bulunamadi: {FontsFolder}/{fontName}.ttf");
                return null;
            }

            TMP_FontAsset fontAsset = TMP_FontAsset.CreateFontAsset(
                font, 90, 9, GlyphRenderMode.SDFAA, 2048, 2048, AtlasPopulationMode.Dynamic, true);
            if (fontAsset == null)
            {
                Debug.LogError($"[Star Cartel] Font asset olusturulamadi: {fontName}");
                return null;
            }
            fontAsset.name = $"{fontName} SDF";
            ApplySettings(fontAsset);

            // Karakterleri kaydetmeden once isle; olusan tum atlas dokulari asagida alt nesne olarak eklenir.
            fontAsset.TryAddCharacters(BakedCharacters, out string missing);
            if (!string.IsNullOrEmpty(missing))
            {
                Debug.Log($"[Star Cartel] {fontName} icinde olmayan karakterler (atlas disi): {missing}");
            }

            AssetDatabase.CreateAsset(fontAsset, assetPath);
            for (int i = 0; i < fontAsset.atlasTextures.Length; i++)
            {
                Texture2D atlas = fontAsset.atlasTextures[i];
                if (atlas == null) continue;
                atlas.name = i == 0 ? $"{fontName} Atlas" : $"{fontName} Atlas {i}";
                AssetDatabase.AddObjectToAsset(atlas, fontAsset);
            }
            fontAsset.material.name = $"{fontName} Material";
            AssetDatabase.AddObjectToAsset(fontAsset.material, fontAsset);

            EditorUtility.SetDirty(fontAsset);
            return fontAsset;
        }
    }
}
