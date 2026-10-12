using UnityEditor;
using UnityEngine;

namespace StarCartel.EditorTools
{
    /// <summary>
    /// The import settings the art is held to, so the web build and mobile stay small (spec #226): a card illustration is a sprite
    /// of at most 1024 px on every platform, crunched for WebGL; a menu layer keeps its source size on the desktop and is capped at
    /// 2048 px on WebGL and Android. Applied by the importer to every PNG under those folders (a new image, or a reimport after
    /// <see cref="GetVersion"/> changes), and checked by a test so a stray setting cannot slip back in.
    /// </summary>
    public sealed class ArtImportSettings : AssetPostprocessor
    {
        public const string IllustrationsFolder = "Assets/_Project/Art/Cards/Illustrations/";
        public const string MenuFolder = "Assets/_Project/Art/Menu/";

        public const string WebPlatform = "WebGL";
        public const string AndroidPlatform = "Android";

        /// <summary>A card illustration is at most this many pixels on a side: above what the enlarged card shows.</summary>
        public const int IllustrationMaxSize = 1024;

        /// <summary>A menu layer is capped at this many pixels on WebGL and Android.</summary>
        public const int MenuMobileWebMaxSize = 2048;

        /// <summary>The quality of the crunched illustrations on WebGL.</summary>
        public const int WebCrunchQuality = 60;

        /// <summary>Raise it when a rule changes: every image under the folders is imported again.</summary>
        public override uint GetVersion() => 2;

        private void OnPreprocessTexture()
        {
            if (assetImporter is TextureImporter importer) Apply(assetPath, importer);
        }

        public static bool IsIllustration(string path) => path.StartsWith(IllustrationsFolder, System.StringComparison.Ordinal) && path.EndsWith(".png", System.StringComparison.Ordinal);

        public static bool IsMenuLayer(string path) => path.StartsWith(MenuFolder, System.StringComparison.Ordinal) && path.EndsWith(".png", System.StringComparison.Ordinal);

        /// <summary>Whether the image at <paramref name="path"/> is held to a rule and <paramref name="importer"/> keeps it.</summary>
        public static bool IsCompliant(string path, TextureImporter importer)
        {
            if (IsIllustration(path))
            {
                var web = importer.GetPlatformTextureSettings(WebPlatform);
                return importer.textureType == TextureImporterType.Sprite && importer.spriteImportMode == SpriteImportMode.Single
                    && !importer.mipmapEnabled && importer.textureCompression == TextureImporterCompression.CompressedHQ
                    && importer.maxTextureSize <= IllustrationMaxSize
                    && web.overridden && web.maxTextureSize <= IllustrationMaxSize && web.crunchedCompression && web.compressionQuality == WebCrunchQuality;
            }
            if (IsMenuLayer(path))
            {
                var web = importer.GetPlatformTextureSettings(WebPlatform);
                var android = importer.GetPlatformTextureSettings(AndroidPlatform);
                return web.overridden && web.maxTextureSize <= MenuMobileWebMaxSize
                    && android.overridden && android.maxTextureSize <= MenuMobileWebMaxSize;
            }
            return true;
        }

        /// <summary>Sets <paramref name="importer"/> to the rule of the folder <paramref name="path"/> is in; returns whether anything had to change.</summary>
        public static bool Apply(string path, TextureImporter importer)
        {
            if (IsCompliant(path, importer)) return false;

            if (IsIllustration(path))
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.sRGBTexture = true;
                importer.mipmapEnabled = false;
                importer.filterMode = FilterMode.Bilinear;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                importer.maxTextureSize = IllustrationMaxSize;
                var web = importer.GetPlatformTextureSettings(WebPlatform);
                web.overridden = true;
                web.maxTextureSize = IllustrationMaxSize;
                web.format = TextureImporterFormat.Automatic;
                web.textureCompression = TextureImporterCompression.Compressed;
                web.crunchedCompression = true;
                web.compressionQuality = WebCrunchQuality;
                importer.SetPlatformTextureSettings(web);
            }
            else if (IsMenuLayer(path))
            {
                foreach (var platform in new[] { WebPlatform, AndroidPlatform })
                {
                    var settings = importer.GetPlatformTextureSettings(platform);
                    settings.overridden = true;
                    settings.maxTextureSize = Mathf.Min(settings.maxTextureSize, MenuMobileWebMaxSize);
                    importer.SetPlatformTextureSettings(settings);
                }
            }
            return true;
        }
    }
}
