using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace StarCartel.EditorTools
{
    /// <summary>
    /// The brand art: where the wordmark, emblem and app icon PNGs live, how they import, and Star Cartel â†’ Apply App Icons,
    /// which puts the app icon on the Windows executable and the Android launcher (adaptive, round and legacy). The PNGs are
    /// rendered from the SVG files in Art/Brand/Svg by tools/render-brand.ps1; the web page uses the same icon through its
    /// template (Assets/WebGLTemplates/StarCartel/TemplateData/favicon.png).
    /// </summary>
    public static class BrandAssets
    {
        public const string Folder = "Assets/_Project/Art/Brand";
        public const string WordmarkPath = Folder + "/Wordmark.png";
        public const string EmblemPath = Folder + "/Emblem.png";
        public const string EclipsePath = Folder + "/Eclipse.png";
        public const string AppIconPath = Folder + "/Icons/AppIcon.png";
        public const string AdaptiveBackgroundPath = Folder + "/Icons/AppIconBackground.png";
        public const string AdaptiveForegroundPath = Folder + "/Icons/AppIconForeground.png";

        /// <summary>The wordmark and emblems import as UI sprites, the icons as plain uncompressed textures; set once, so later tweaks in the Inspector stay.</summary>
        public sealed class Importer : AssetPostprocessor
        {
            private void OnPreprocessTexture()
            {
                if (!assetPath.StartsWith(Folder + "/") || !assetImporter.importSettingsMissing) return;
                var importer = (TextureImporter)assetImporter;
                var isSprite = assetPath == WordmarkPath || assetPath == EmblemPath || assetPath == EclipsePath;
                importer.textureType = isSprite ? TextureImporterType.Sprite : TextureImporterType.Default;
                importer.spriteImportMode = isSprite ? SpriteImportMode.Single : SpriteImportMode.None;
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.filterMode = FilterMode.Bilinear;
                importer.maxTextureSize = 2048;
            }
        }

        [MenuItem("Star Cartel/Apply App Icons", priority = 12)]
        public static void ApplyAppIcons()
        {
            var icon = Load(AppIconPath);
            var background = Load(AdaptiveBackgroundPath);
            var foreground = Load(AdaptiveForegroundPath);
            if (icon == null || background == null || foreground == null)
            {
                Debug.LogError($"[Star Cartel] The app icon PNGs are missing from {Folder}/Icons; run tools/render-brand.ps1.");
                return;
            }

            // The default icon, which every platform without its own falls back to, and the Windows executable's.
            PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icon }, IconKind.Application);
            var windowsSizes = PlayerSettings.GetIconSizesForTargetGroup(BuildTargetGroup.Standalone, IconKind.Application);
            PlayerSettings.SetIcons(NamedBuildTarget.Standalone, windowsSizes.Select(_ => icon).ToArray(), IconKind.Application);

            // Android: each size of each kind takes the one texture (adaptive: the background and foreground layers).
            foreach (var kind in PlayerSettings.GetSupportedIconKindsForPlatform(BuildTargetGroup.Android))
            {
                var icons = PlayerSettings.GetPlatformIcons(NamedBuildTarget.Android, kind);
                foreach (var slot in icons)
                {
                    slot.SetTextures(slot.maxLayerCount >= 2 ? new[] { background, foreground } : new[] { icon });
                }
                PlayerSettings.SetPlatformIcons(NamedBuildTarget.Android, kind, icons);
            }

            AssetDatabase.SaveAssets();
            Debug.Log("[Star Cartel] App icons applied: default, Windows and Android (adaptive, round, legacy). The web page uses its template's favicon.");
        }

        private static Texture2D Load(string path) => AssetDatabase.LoadAssetAtPath<Texture2D>(path);

        /// <summary>For the batch-mode check: how many Android icon slots hold a texture.</summary>
        public static string Describe()
        {
            var parts = PlayerSettings.GetSupportedIconKindsForPlatform(BuildTargetGroup.Android).Select(kind =>
            {
                var icons = PlayerSettings.GetPlatformIcons(NamedBuildTarget.Android, kind);
                return $"{kind}: {icons.Count(i => i.GetTextures().Any(t => t != null))}/{icons.Length}";
            });
            return "Android " + string.Join(", ", parts) + "; standalone " + PlayerSettings.GetIcons(NamedBuildTarget.Standalone, IconKind.Application).Count(t => t != null);
        }
    }
}
