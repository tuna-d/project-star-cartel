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

        /// <summary>The final-art sizes of the big images (docs/art-list.md); the placeholders are generated at them.</summary>
        public const int SpaceWidth = 2048, SpaceHeight = 1152, RimWidth = 2048, RimHeight = 512, StarTile = 512;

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
            EnsureWide(SpaceBackground, SpaceWidth, SpaceHeight, Nebulae, TextureWrapMode.Clamp);
            EnsureWide(Stars, StarTile, StarTile, StarTileBody, TextureWrapMode.Repeat);
            EnsureWide(PlanetRim, RimWidth, RimHeight, RimBody, TextureWrapMode.Clamp);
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

        /// <summary>Writes a placeholder of any size; the function gets u and v in 0..1 (v up) at each pixel centre.</summary>
        private static void EnsureWide(string path, int width, int height, Func<float, float, Color> pixel, TextureWrapMode wrap)
        {
            if (ShouldWrite(path))
            {
                var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
                var pixels = new Color[width * height];
                for (var py = 0; py < height; py++)
                for (var px = 0; px < width; px++)
                    pixels[py * width + px] = pixel((px + 0.5f) / width, (py + 0.5f) / height);
                texture.SetPixels(pixels);
                Write(path, texture);
                UnityEngine.Object.DestroyImmediate(texture);
            }
            Import(path, wrap);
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

        /// <summary>
        /// The planet curving along the bottom, lit from above: a bright atmosphere band along its horizon, a halo above it,
        /// and a body that deepens from sky blue to navy with soft cloud bands. u runs 0..1 left to right, v 0..1 bottom to top.
        /// </summary>
        private static Color RimBody(float u, float v)
        {
            var d = 2f * u - 1f;
            var horizon = 0.82f - 0.42f * d * d;
            var above = v - horizon;
            var depth = Mathf.Clamp01(-above / 0.7f);
            var cloud = Fbm(u * 6f, v * 14f, 4, 11f);
            var body = Color.Lerp(new Color(0.42f, 0.68f, 0.95f), new Color(0.03f, 0.13f, 0.40f), Mathf.Pow(depth, 0.6f));
            body = Color.Lerp(body, body * (0.7f + 0.6f * cloud), 0.5f);
            // The lit limb: brightest at the middle of the curve, then a wide soft glow above it.
            var lit = 0.55f + 0.45f * (1f - d * d);
            var band = Mathf.Exp(-Mathf.Abs(above) * 70f) * lit;
            var halo = Mathf.Exp(-Mathf.Max(0f, above) * 22f) * 0.55f * lit;
            var limb = new Color(0.82f, 0.95f, 1f);
            var colour = above <= 0f ? body : new Color(0.25f, 0.55f, 1f);
            colour = Color.Lerp(colour, limb, Mathf.Clamp01(band * 1.2f));
            var alpha = above <= 0f ? Mathf.Clamp01(Edge(-above * 3.5f)) : halo;
            alpha = Mathf.Max(alpha, Mathf.Clamp01(band));
            colour.a = Mathf.Clamp01(alpha);
            return colour;
        }

        /// <summary>Deep space with layered nebulae: blue at the upper left, purple at the right, a dark lane through the middle.</summary>
        private static Color Nebulae(float u, float v)
        {
            const float aspect = 16f / 9f;
            var x = u * aspect;
            var dark = new Color(0.012f, 0.02f, 0.06f);
            var colour = dark;
            var cloud = Fbm(x * 2.2f, v * 2.2f, 6, 3f);
            var wisp = Fbm(x * 5f + 9f, v * 5f, 5, 7f);
            var lane = Mathf.Lerp(0.3f, 1f, Mathf.SmoothStep(0f, 1f, Mathf.Abs(u - 0.5f) * 2.4f));
            colour += Cloud(x, v, 0.12f * aspect, 0.72f, 0.95f, new Color(0.12f, 0.34f, 1f), cloud, 1.5f);
            colour += Cloud(x, v, 0.02f * aspect, 0.2f, 0.7f, new Color(0.06f, 0.24f, 0.8f), wisp, 1.1f);
            colour += Cloud(x, v, 0.92f * aspect, 0.62f, 0.95f, new Color(0.55f, 0.16f, 1f), cloud, 1.7f);
            colour += Cloud(x, v, 1.0f * aspect, 0.95f, 0.7f, new Color(0.7f, 0.22f, 0.95f), wisp, 1.2f);
            colour += Cloud(x, v, 0.5f * aspect, 1.0f, 0.6f, new Color(0.1f, 0.25f, 0.7f), wisp, 0.7f);
            var blend = Color.Lerp(dark, colour, lane);
            blend.a = 1f;
            return blend;
        }

        private static Color Cloud(float x, float v, float cx, float cy, float radius, Color tint, float noise, float strength)
        {
            var d = Mathf.Sqrt((x - cx) * (x - cx) + (v - cy) * (v - cy)) / radius;
            var falloff = Mathf.Pow(1f - Mathf.SmoothStep(0f, 1f, d), 1.4f);
            return tint * (falloff * Mathf.Clamp01(noise * 1.5f - 0.1f) * strength);
        }

        /// <summary>Fractal noise in 0..1: layers of Perlin noise, each twice as fine and half as strong.</summary>
        private static float Fbm(float x, float y, int octaves, float seed)
        {
            var sum = 0f;
            var amplitude = 0.5f;
            var total = 0f;
            for (var i = 0; i < octaves; i++)
            {
                sum += amplitude * Mathf.PerlinNoise(x + seed * 13.7f, y + seed * 7.3f);
                total += amplitude;
                x *= 2f; y *= 2f; amplitude *= 0.5f;
                seed += 1.7f;
            }
            return sum / total;
        }

        /// <summary>
        /// A tile of stars (transparent background, wraps at its edges): many faint pinpoints, some brighter ones with a
        /// soft glow and a few with cross spikes, in white and pale blue, teal and violet tints.
        /// </summary>
        private static Color StarTileBody(float u, float v)
        {
            if (starTile == null) starTile = BuildStarTile();
            return starTile[Mathf.Min((int)(v * StarTile), StarTile - 1) * StarTile + Mathf.Min((int)(u * StarTile), StarTile - 1)];
        }

        private static Color[] starTile;

        private static Color[] BuildStarTile()
        {
            var pixels = new Color[StarTile * StarTile];
            var random = new System.Random(2626);
            var tints = new[] { Color.white, new Color(0.93f, 0.95f, 1f), new Color(0.62f, 0.72f, 1f), new Color(0.18f, 0.9f, 0.77f), new Color(0.78f, 0.6f, 1f) };
            for (var i = 0; i < 300; i++)
            {
                var cx = random.Next(StarTile);
                var cy = random.Next(StarTile);
                var roll = (float)random.NextDouble();
                var strength = i < 230 ? 0.3f + 0.4f * roll : 0.7f + 0.3f * roll;
                var radius = i < 230 ? 0.7f : 1.1f + 1.4f * roll;
                var tint = tints[random.Next(tints.Length)];
                var reach = Mathf.CeilToInt(radius * 3f + (i >= 288 ? 9 : 0));
                for (var dy = -reach; dy <= reach; dy++)
                for (var dx = -reach; dx <= reach; dx++)
                {
                    var r = Mathf.Sqrt(dx * dx + dy * dy);
                    var a = strength * Mathf.Exp(-r * r / (radius * radius));
                    if (i >= 230) a += 0.18f * strength * Mathf.Exp(-r / (radius * 2.2f));
                    if (i >= 288) a += 0.7f * strength * (Mathf.Exp(-Mathf.Abs(dx) * 1.2f - Mathf.Abs(dy) * 0.12f) + Mathf.Exp(-Mathf.Abs(dy) * 1.2f - Mathf.Abs(dx) * 0.12f)) * Mathf.Clamp01(1f - r / 10f);
                    if (a < 0.01f) continue;
                    var x = ((cx + dx) % StarTile + StarTile) % StarTile;
                    var y = ((cy + dy) % StarTile + StarTile) % StarTile;
                    var existing = pixels[y * StarTile + x];
                    var alpha = Mathf.Clamp01(existing.a + a * (1f - existing.a));
                    var mix = Color.Lerp(existing, tint, a / Mathf.Max(alpha, 0.001f));
                    pixels[y * StarTile + x] = new Color(mix.r, mix.g, mix.b, alpha);
                }
            }
            return pixels;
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
