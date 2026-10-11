using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using StarCartel.GameCore;
using StarCartel.Presentation;
using UnityEditor;
using UnityEngine;

namespace StarCartel.EditorTools
{
    /// <summary>
    /// Generates one <see cref="CardVisual"/> per Card Definition id from the deck factory, plus the
    /// <see cref="CardVisualLibrary"/> that lists them and the card icons they use: Star Cartel → Cards → Generate Card
    /// Visuals. Safe to re-run: existing assets keep their edited texts, colours and icon; only empty texts and missing
    /// icons are filled from the defaults, and a visual made for an older card layout gets the current colours.
    /// </summary>
    public static class CardVisualGenerator
    {
        public const string VisualsFolder = "Assets/_Project/Data/CardVisuals";
        public const string LibraryPath = VisualsFolder + "/CardVisualLibrary.asset";
        public const string IconFolder = "Assets/_Project/Art/Icons/Cards";

        /// <summary>The width and height of the icon sprites, in pixels.</summary>
        public const int IconSize = 256;

        private const string WebPlatform = "WebGL";
        private const int WebCrunchQuality = 60;

        [MenuItem("Star Cartel/Cards/Generate Card Visuals", priority = 0)]
        public static void GenerateAll()
        {
            var library = Generate(VisualsFolder, LibraryPath, IconFolder);
            Debug.Log($"[Star Cartel] Card visuals ready: {library.Visuals.Count} in {VisualsFolder}");
        }

        public static CardVisualLibrary Generate(string folder, string libraryPath, string iconFolder)
        {
            EnsureFolder(folder);
            var icons = GenerateIcons(iconFolder);
            var smallInvasion = GenerateIcon(CardIcon.SystemInvasion, $"{iconFolder}/SystemInvasionSmall.png", CardIconPainter.SmallIconSize);

            var visuals = new List<CardVisual>();
            var ids = new HashSet<string>();
            foreach (var definition in CardVisualDefaults.DistinctDefinitions())
            {
                ids.Add(definition.Id);
                var defaults = CardVisualDefaults.For(definition);
                var path = $"{folder}/{definition.Id}.asset";
                var icon = icons[CardFace.IconOf(definition)];
                var smallIcon = CardFace.IconOf(definition) == CardIcon.SystemInvasion ? smallInvasion : null;
                var visual = AssetDatabase.LoadAssetAtPath<CardVisual>(path);

                if (visual == null)
                {
                    visual = ScriptableObject.CreateInstance<CardVisual>();
                    visual.Initialise(definition.Id);
                    visual.Edit(defaults.DisplayName, defaults.RuleText, defaults.FullRuleText);
                    visual.EditLook(defaults.Colours, icon, smallIcon);
                    AssetDatabase.CreateAsset(visual, path);
                }
                else
                {
                    visual.Initialise(definition.Id);
                    visual.Edit(
                        CardVisualDefaults.OrDefault(visual.DisplayName, defaults.DisplayName),
                        CardVisualDefaults.OrDefault(visual.RuleText, defaults.RuleText),
                        CardVisualDefaults.OrDefault(visual.FullRuleText, defaults.FullRuleText));
                    var colours = visual.HasCurrentLayout ? visual.Colours : defaults.Colours;
                    visual.EditLook(colours, visual.Icon != null ? visual.Icon : icon, visual.SmallIcon != null ? visual.SmallIcon : smallIcon);
                    EditorUtility.SetDirty(visual);
                }
                LinkIllustrations(visual, definition);
                visuals.Add(visual);
            }

            var library = AssetDatabase.LoadAssetAtPath<CardVisualLibrary>(libraryPath);
            if (library == null)
            {
                library = ScriptableObject.CreateInstance<CardVisualLibrary>();
                AssetDatabase.CreateAsset(library, libraryPath);
            }
            library.SetVisuals(visuals);
            EditorUtility.SetDirty(library);

            WarnAboutStaleVisuals(folder, ids);
            AssetDatabase.SaveAssets();
            return library;
        }

        /// <summary>
        /// Links the illustration files that exist (see <see cref="CardArtFiles"/>) to <paramref name="visual"/>. A card whose
        /// files have not arrived keeps no illustration and shows its icon. A Dual Planet with a dedicated file shows it as one
        /// illustration (the card then wants no second one).
        /// </summary>
        private static void LinkIllustrations(CardVisual visual, CardDefinition definition)
        {
            var files = CardArtFiles.For(definition);
            var sprites = files.Select(LoadIllustration).ToArray();
            // A Dual Planet's own illustration replaces the blend of its two Star Systems' images; without it the blend stays.
            var dual = CardArtFiles.DualFile(definition);
            var dualSprite = dual != null ? LoadIllustration(dual) : null;
            if (dualSprite != null) sprites = new[] { dualSprite };
            var first = sprites.Length > 0 ? sprites[0] : null;
            var second = sprites.Length > 1 ? sprites[1] : null;
            if (visual.Illustration == first && visual.SecondIllustration == second) return;
            visual.EditArt(first, second);
            EditorUtility.SetDirty(visual);
        }

        /// <summary>The sprite at <paramref name="path"/>, imported the way the prompt book asks, or null when the file is not there.</summary>
        private static Sprite LoadIllustration(string path)
        {
            if (!File.Exists(path)) return null;
            if (AssetImporter.GetAtPath(path) is TextureImporter importer && ImportSettingsChanged(importer))
                importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        /// <summary>
        /// The one-time import settings of an illustration: a sprite without mipmaps, compressed (BC7 / ASTC) at 1024 px, which
        /// is above what the enlarged card shows, and crunched for the web build so the 22 images stay a few MB in the download.
        /// Returns whether anything had to change.
        /// </summary>
        private static bool ImportSettingsChanged(TextureImporter importer)
        {
            var web = importer.GetPlatformTextureSettings(WebPlatform);
            var upToDate = importer.textureType == TextureImporterType.Sprite && importer.spriteImportMode == SpriteImportMode.Single
                && !importer.mipmapEnabled && importer.textureCompression == TextureImporterCompression.CompressedHQ
                && importer.maxTextureSize == 1024 && web.overridden && web.crunchedCompression && web.compressionQuality == WebCrunchQuality;
            if (upToDate) return false;

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.sRGBTexture = true;
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Bilinear;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.maxTextureSize = 1024;
            web.overridden = true;
            web.maxTextureSize = 1024;
            web.format = TextureImporterFormat.Automatic;
            web.textureCompression = TextureImporterCompression.Compressed;
            web.crunchedCompression = true;
            web.compressionQuality = WebCrunchQuality;
            importer.SetPlatformTextureSettings(web);
            return true;
        }

        /// <summary>Paints every card icon and saves it as a sprite in <paramref name="iconFolder"/>, named after the icon.</summary>
        private static Dictionary<CardIcon, Sprite> GenerateIcons(string iconFolder)
        {
            EnsureFolder(iconFolder);
            var sprites = new Dictionary<CardIcon, Sprite> { { CardIcon.None, null } };
            foreach (CardIcon icon in Enum.GetValues(typeof(CardIcon)))
            {
                if (icon == CardIcon.None) continue;
                sprites[icon] = GenerateIcon(icon, $"{iconFolder}/{icon}.png", IconSize);
            }
            return sprites;
        }

        private static Sprite GenerateIcon(CardIcon icon, string path, int size)
        {
            // Only a changed icon is written and imported again, so regenerating leaves the files alone.
            var png = IconPng(icon, size);
            if (!File.Exists(path) || !File.ReadAllBytes(path).AsSpan().SequenceEqual(png))
            {
                File.WriteAllBytes(path, png);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            }

            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer.textureType != TextureImporterType.Sprite || importer.spriteImportMode != SpriteImportMode.Single || importer.mipmapEnabled)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static byte[] IconPng(CardIcon icon, int size)
        {
            var alpha = CardIconPainter.Paint(icon, size);
            var pixels = new Color32[alpha.Length];
            for (var i = 0; i < alpha.Length; i++) pixels[i] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha[i] * 255f));

            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.SetPixels32(pixels);
            texture.Apply();
            var png = texture.EncodeToPNG();
            UnityEngine.Object.DestroyImmediate(texture);
            return png;
        }

        private static void WarnAboutStaleVisuals(string folder, HashSet<string> ids)
        {
            foreach (var guid in AssetDatabase.FindAssets("t:" + nameof(CardVisual), new[] { folder }))
            {
                var visual = AssetDatabase.LoadAssetAtPath<CardVisual>(AssetDatabase.GUIDToAssetPath(guid));
                if (visual != null && !ids.Contains(visual.CardId))
                    Debug.LogWarning($"[Star Cartel] No Card Definition has the id of this visual; delete it if it is unused: {AssetDatabase.GetAssetPath(visual)}", visual);
            }
        }

        private static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder)) return;
            var parent = Path.GetDirectoryName(folder).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
        }
    }
}
