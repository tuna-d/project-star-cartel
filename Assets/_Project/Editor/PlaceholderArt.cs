using System;
using System.IO;
using StarCartel.Presentation;
using UnityEditor;
using UnityEngine;

namespace StarCartel.EditorTools
{
    /// <summary>
    /// The placeholder images of the game screen (see docs/art-list.md): plain white shapes with a transparent background,
    /// written when missing. Every file written is recorded with its content hash in <see cref="ManifestPath"/>, so
    /// "Regenerate Placeholders" can tell a placeholder (hash still matches: rewritten in place, keeping its GUID and import
    /// settings) from final art dropped in at the same path (never touched). The scene builder wires them into the screen.
    /// </summary>
    public static class PlaceholderArt
    {
        public const string Folder = "Assets/_Project/Art/Placeholders";

        public const string ManifestPath = "Assets/_Project/Editor/placeholder-manifest.txt";

        public const string OrbitRing = Folder + "/orbit-ring.png";
        public const string PlanetDot = Folder + "/planet-dot.png";
        public const string NodeStar = Folder + "/node-star.png";
        public const string AddOnMark = Folder + "/addon-mark.png";
        public const string PlayerOrb = Folder + "/player-orb.png";
        public const string SpaceBackground = Folder + "/space-background.png";
        public const string Stars = Folder + "/stars.png";
        public const string PlanetRim = Folder + "/planet-rim.png";
        public const string Portal = Folder + "/portal.png";
        public const string Moon = Folder + "/moon.png";
        public const string WarpRing = Folder + "/warp-ring.png";
        public const string VaultCrystal = Folder + "/vault-crystal.png";
        public const string MoveLogSignal = Folder + "/move-log-signal.png";
        public const string PaymentSpark = Folder + "/payment-spark.png";

        private static PlaceholderManifest manifest;
        private static bool regenerate;

        [MenuItem("Star Cartel/Regenerate Placeholders", priority = 22)]
        public static void RegenerateAll()
        {
            Run(true);
            Debug.Log("Placeholders regenerated; images replaced with final art were left untouched (see docs/art-list.md).");
        }

        /// <summary>Writes the placeholders that are missing and imports them as sprites.</summary>
        public static void EnsureAll() => Run(false);

        private static void Run(bool overwritePlaceholders)
        {
            regenerate = overwritePlaceholders;
            manifest = PlaceholderManifest.Parse(File.Exists(ManifestPath) ? File.ReadAllText(ManifestPath) : "");
            try { Generate(); }
            finally
            {
                File.WriteAllText(ManifestPath, manifest.Serialize());
                AssetDatabase.ImportAsset(ManifestPath);
                manifest = null;
            }
        }

        /// <summary>A missing file is always written; an existing one only when regenerating and it is still our placeholder.</summary>
        private static bool ShouldWrite(string path) =>
            !File.Exists(path) || (regenerate && manifest.ShouldRegenerate(path, File.ReadAllBytes(path)));

        private static void Generate()
        {
            Ensure(OrbitRing, 256, (x, y) => White(Ring(x, y, 0.93f, 0.05f)));
            Ensure(PlanetDot, 64, (x, y) => White(Disc(x, y, 0.9f)));
            Ensure(NodeStar, 128, (x, y) => White(Star(x, y)));
            // A Space Station: a small disc with a ring around it.
            Ensure(AddOnMark, 128, (x, y) => White(Mathf.Max(Disc(x, y, 0.38f), Ring(x, y, 0.85f, 0.14f))));
            Ensure(PlayerOrb, 256, OrbBody);
            // The space backdrop starts as the generated image the table used before Planet Horizon; the stars tile.
            Copy(SpaceBackground, Surfaces.Table.texture, TextureWrapMode.Clamp);
            Copy(Stars, Surfaces.Stars, TextureWrapMode.Repeat);
            Ensure(PlanetRim, 256, RimBody);
            Ensure(Portal, 256, (x, y) => GlowRing(x, y, new Color(0.48f, 0.42f, 1f)));
            Ensure(Moon, 256, MoonBody);
            Ensure(WarpRing, 256, (x, y) => GlowRing(x, y, new Color(0.18f, 0.9f, 0.77f)));
            Ensure(VaultCrystal, 128, CrystalBody);
            Import(MoveLogSignal, TextureWrapMode.Clamp);
            // A soft glowing dot: the trails and bursts of the payment playback are made of it.
            Ensure(PaymentSpark, 64, (x, y) => White(Mathf.Pow(Mathf.Clamp01(1f - Mathf.Sqrt(x * x + y * y)), 2f)));
        }

        public static Sprite Load(string path) => AssetDatabase.LoadAssetAtPath<Sprite>(path);

        public static Texture2D LoadTexture(string path) => AssetDatabase.LoadAssetAtPath<Texture2D>(path);

        private static void Ensure(string path, int size, Func<float, float, Color> pixel)
        {
            if (ShouldWrite(path))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
                var pixels = new Color[size * size];
                for (var py = 0; py < size; py++)
                for (var px = 0; px < size; px++)
                {
                    // Pixel centres in -1..1, y up.
                    var x = (px + 0.5f) / size * 2f - 1f;
                    var y = (py + 0.5f) / size * 2f - 1f;
                    pixels[py * size + px] = pixel(x, y);
                }
                texture.SetPixels(pixels);
                Write(path, texture);
                UnityEngine.Object.DestroyImmediate(texture);
            }
            Import(path, TextureWrapMode.Clamp);
        }

        /// <summary>Writes a copy of a texture generated at runtime, which stays in use elsewhere.</summary>
        private static void Copy(string path, Texture2D source, TextureWrapMode wrap)
        {
            if (ShouldWrite(path)) Write(path, source);
            Import(path, wrap);
        }

        private static void Write(string path, Texture2D texture)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var bytes = texture.EncodeToPNG();
            File.WriteAllBytes(path, bytes);
            manifest.Record(path, bytes);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        }

        private static void Import(string path, TextureWrapMode wrap)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer.textureType == TextureImporterType.Sprite && !importer.mipmapEnabled && importer.wrapMode == wrap) return;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.wrapMode = wrap;
            importer.SaveAndReimport();
        }

        private static Color White(float coverage) => new Color(1f, 1f, 1f, Mathf.Clamp01(coverage));

        /// <summary>A lit sphere: light grey, brighter toward the upper left, so it can be tinted per seat.</summary>
        private static Color OrbBody(float x, float y)
        {
            var shade = Mathf.Clamp01(0.7f + 0.3f * (1f - Vector2.Distance(new Vector2(x, y), new Vector2(-0.35f, 0.4f)) / 1.4f));
            return new Color(shade, shade, shade, Mathf.Clamp01(Disc(x, y, 0.96f)));
        }

        /// <summary>The planet curving along the bottom: dark below its horizon, which glows teal.</summary>
        private static Color RimBody(float x, float y)
        {
            var inside = 0.55f - x * x * 0.4f - y;
            var colour = Color.Lerp(new Color(0.025f, 0.055f, 0.12f), new Color(0.12f, 0.55f, 0.62f), Mathf.Exp(-Mathf.Abs(inside) * 38f));
            colour.a = Mathf.Clamp01(Edge(inside));
            return colour;
        }

        /// <summary>A coloured ring with a soft glow around it, for the portal and the warp ring.</summary>
        private static Color GlowRing(float x, float y, Color colour)
        {
            var offset = Mathf.Abs(Mathf.Sqrt(x * x + y * y) - 0.82f);
            colour.a = Mathf.Max(Mathf.Clamp01(1f - offset / 0.055f), Mathf.Clamp01(1f - offset / 0.18f) * 0.35f);
            return colour;
        }

        /// <summary>A dim grey-blue moon with soft craters.</summary>
        private static Color MoonBody(float x, float y)
        {
            var colour = Color.Lerp(new Color(0.12f, 0.16f, 0.24f), new Color(0.38f, 0.43f, 0.52f),
                Mathf.PerlinNoise((x + 1f) * 6f, (y + 1f) * 6f));
            colour.a = Mathf.Clamp01(Disc(x, y, 0.88f));
            return colour;
        }

        /// <summary>A dark glass bubble whose rim brightens toward white, leaving the middle clear for the Vault value.</summary>
        private static Color CrystalBody(float x, float y)
        {
            var radius = Mathf.Sqrt(x * x + y * y);
            var colour = Color.Lerp(new Color(0.08f, 0.13f, 0.20f), Color.white, Mathf.Clamp01((radius - 0.8f) * 10f) * 0.85f);
            colour.a = Mathf.Clamp01(Disc(x, y, 1f));
            return colour;
        }

        /// <summary>Anti-aliased edge: 1 inside <paramref name="distance"/> below the edge, 0 beyond it, over about a pixel.</summary>
        private static float Edge(float distance) => distance * 128f + 0.5f;

        private static float Disc(float x, float y, float radius) => Edge(radius - Mathf.Sqrt(x * x + y * y));

        private static float Ring(float x, float y, float outer, float thickness) =>
            Mathf.Min(Edge(outer - Mathf.Sqrt(x * x + y * y)), Edge(Mathf.Sqrt(x * x + y * y) - (outer - thickness)));

        /// <summary>A five-pointed star: inside when it is within the radius that alternates between the points and the notches.</summary>
        private static float Star(float x, float y)
        {
            var angle = Mathf.Atan2(x, y);
            var sector = Mathf.PI / 5f;
            var t = Mathf.Abs(Mathf.Repeat(angle + sector, 2f * sector) - sector) / sector;
            const float outer = 0.95f;
            const float inner = 0.4f;
            var radius = Mathf.Lerp(outer, inner, t);
            return Edge(radius - Mathf.Sqrt(x * x + y * y));
        }
    }
}
