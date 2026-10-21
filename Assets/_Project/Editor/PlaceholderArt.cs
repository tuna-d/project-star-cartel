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
        public const string PlanetRing = Folder + "/planet-ring.png";
        public const string NodeStar = Folder + "/node-star.png";
        public const string AddOnMark = Folder + "/addon-mark.png";
        public const string CommPod = Folder + "/comm-pod.png";
        public const string SpaceBackground = Folder + "/space-background.png";
        public const string Stars = Folder + "/stars.png";
        public const string PlanetRim = Folder + "/planet-rim.png";
        public const string CardBackEmblem = Folder + "/card-back-emblem.png";
        public const string WarpRing = Folder + "/warp-ring.png";
        public const string VaultCrystal = Folder + "/vault-crystal.png";
        public const string PaymentSpark = Folder + "/payment-spark.png";
        public const string RingedPlanet = Folder + "/ringed-planet.png";
        public const string AmbientMoon = Folder + "/ambient-moon.png";
        public const string Asteroid = Folder + "/asteroid.png";
        public const string Satellite = Folder + "/satellite.png";

        [MenuItem("Star Cartel/Regenerate Placeholders", priority = 22)]
        public static void RegenerateAll()
        {
            var run = Run(PlaceholderMode.Regenerate);
            Debug.Log(run.Summary());
        }

        /// <summary>Writes the placeholders that are missing and imports them as sprites.</summary>
        public static void EnsureAll() => Run(PlaceholderMode.FillMissing);

        private static PlaceholderRun Run(PlaceholderMode mode)
        {
            var manifest = PlaceholderManifest.Parse(File.Exists(ManifestPath) ? File.ReadAllText(ManifestPath) : "");
            var run = new PlaceholderRun(mode, manifest);
            try { Generate(run); }
            finally
            {
                File.WriteAllText(ManifestPath, manifest.Serialize());
                AssetDatabase.ImportAsset(ManifestPath);
            }
            return run;
        }

        private static void Generate(PlaceholderRun run)
        {
            Ensure(run, OrbitRing, 256, (x, y) => White(Ring(x, y, 0.93f, 0.05f)));
            Ensure(run, PlanetDot, 64, (x, y) => White(Disc(x, y, 0.9f)));
            // A Planet the Star System still needs: a ring with a transparent middle.
            Ensure(run, PlanetRing, 64, (x, y) => White(Ring(x, y, 0.9f, 0.3f)));
            Ensure(run, NodeStar, 128, (x, y) => White(Star(x, y)));
            // A Space Station: a small disc with a ring around it.
            Ensure(run, AddOnMark, 128, (x, y) => White(Mathf.Max(Disc(x, y, 0.38f), Ring(x, y, 0.85f, 0.14f))));
            Ensure(run, CommPod, 256, CommPodBody);
            EnsureWide(run, SpaceBackground, SpaceWidth, SpaceHeight, Nebulae, TextureWrapMode.Clamp);
            EnsureWide(run, Stars, StarTile, StarTile, StarTileBody, TextureWrapMode.Repeat);
            EnsureWide(run, PlanetRim, RimWidth, RimHeight, RimBody, TextureWrapMode.Clamp);
            Ensure(run, CardBackEmblem, 256, EmblemBody);
            Ensure(run, WarpRing, 512, WarpBody);
            Ensure(run, VaultCrystal, 512, CrystalBody);
            // A soft glowing dot: the trails and bursts of the payment playback are made of it.
            Ensure(run, PaymentSpark, 64, (x, y) => White(Mathf.Pow(Mathf.Clamp01(1f - Mathf.Sqrt(x * x + y * y)), 2f)));
            Ensure(run, RingedPlanet, 256, RingedPlanetBody);
            Ensure(run, AmbientMoon, 128, AmbientMoonBody);
            Ensure(run, Asteroid, 128, AsteroidBody);
            Ensure(run, Satellite, 128, SatelliteBody);
        }

        private static Color RingedPlanetBody(float x, float y)
        {
            var ring = Mathf.Clamp01(Ring(x, (y + x * 0.2f) * 3f, 0.95f, 0.04f));
            var disc = Mathf.Clamp01(Disc(x, y, 0.54f));
            var shade = Mathf.Clamp01(0.55f - x * 0.4f + y * 0.35f);
            return new Color(shade, shade, shade, Mathf.Max(disc, ring * 0.9f));
        }

        private static Color AmbientMoonBody(float x, float y)
        {
            var radius = Mathf.Sqrt(x * x + y * y);
            var light = Mathf.Clamp01(0.55f - x * 0.3f + y * 0.4f);
            var craters = 0.8f + 0.2f * Mathf.PerlinNoise(x * 8f + 13f, y * 8f + 7f);
            return new Color(light * craters, light * craters, light * craters, Mathf.Clamp01(Edge(0.9f - radius)));
        }

        private static Color AsteroidBody(float x, float y)
        {
            var radius = Mathf.Sqrt(x * x + y * y);
            var angle = Mathf.Atan2(y, x);
            var edge = 0.75f + 0.1f * Mathf.Sin(angle * 5f) + 0.06f * Mathf.Cos(angle * 7f);
            var shade = Mathf.Clamp01(0.55f - x * 0.25f + y * 0.3f) *
                (0.7f + 0.3f * Mathf.PerlinNoise(x * 5f + 4f, y * 5f + 10f));
            return new Color(shade, shade, shade, Mathf.Clamp01(Edge(edge - radius)));
        }

        private static Color SatelliteBody(float x, float y)
        {
            var body = Mathf.Abs(x) < 0.16f && Mathf.Abs(y) < 0.35f;
            var panels = Mathf.Abs(x) > 0.24f && Mathf.Abs(x) < 0.88f && Mathf.Abs(y) < 0.48f;
            var boom = Mathf.Abs(x) < 0.8f && Mathf.Abs(y) < 0.045f;
            var antenna = Mathf.Abs(x) < 0.025f && y > 0.3f && y < 0.8f;
            var shade = panels ? 0.45f + 0.2f * Mathf.Abs(Mathf.Sin(x * 26f)) : 0.9f;
            return new Color(shade, shade, shade, body || panels || boom || antenna ? 1f : 0f);
        }

        public static Sprite Load(string path) => AssetDatabase.LoadAssetAtPath<Sprite>(path);

        public static Texture2D LoadTexture(string path) => AssetDatabase.LoadAssetAtPath<Texture2D>(path);

        private static void Ensure(PlaceholderRun run, string path, int size, Func<float, float, Color> pixel)
        {
            var written = Write(run, path, () =>
            {
                var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
                try
                {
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
                    return texture.EncodeToPNG();
                }
                finally { UnityEngine.Object.DestroyImmediate(texture); }
            });
            if (written && (path == CommPod || path == VaultCrystal || path == WarpRing)) ResizeGeneratedControlSprite(path, size);
            Import(path, TextureWrapMode.Clamp);
        }

        /// <summary>Older placeholders are single-entry sprite sheets. Resize their slice without changing the scene's sprite ID.</summary>
        private static void ResizeGeneratedControlSprite(string path, int size)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer == null || importer.spriteImportMode != SpriteImportMode.Multiple) return;
            using var serialized = new SerializedObject(importer);
            var sprites = serialized.FindProperty("m_SpriteSheet.m_Sprites");
            if (sprites.arraySize != 1) return;
            var rect = sprites.GetArrayElementAtIndex(0).FindPropertyRelative("m_Rect");
            var fullImage = new Rect(0f, 0f, size, size);
            if (rect.rectValue == fullImage) return;
            rect.rectValue = fullImage;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            importer.SaveAndReimport();
        }

        /// <summary>Writes a placeholder of any size; the function gets u and v in 0..1 (v up) at each pixel centre.</summary>
        private static void EnsureWide(PlaceholderRun run, string path, int width, int height, Func<float, float, Color> pixel, TextureWrapMode wrap)
        {
            Write(run, path, () =>
            {
                var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
                try
                {
                    var pixels = new Color[width * height];
                    for (var py = 0; py < height; py++)
                    for (var px = 0; px < width; px++)
                        pixels[py * width + px] = pixel((px + 0.5f) / width, (py + 0.5f) / height);
                    texture.SetPixels(pixels);
                    return texture.EncodeToPNG();
                }
                finally { UnityEngine.Object.DestroyImmediate(texture); }
            });
            Import(path, wrap);
        }

        private static bool Write(PlaceholderRun run, string path, Func<byte[]> encode)
        {
            if (!run.WriteIfDue(path, encode)) return false;
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            return true;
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

        private static readonly Vector3 CommPodLight = new Vector3(-0.45f, 0.55f, 0.8f).normalized;
        private static readonly Vector3 CommPodHighlight = new Vector3(-0.3f, 0.4f, 1f).normalized;
        private static readonly Vector2 CommPodBrightSpot = new Vector2(-0.35f, 0.4f);
        private const float CommPodHighlightSharpness = 24f;
        private const float CommPodBrightSpotReach = 1.4f;
        // The sphere keeps this much of its shade in the dark, and the lit side adds CommPodDiffuseGain on top.
        private const float CommPodAmbient = 0.2f;
        private const float CommPodDiffuseGain = 0.9f;
        private const float CommPodHighlightGain = 0.5f;
        // The silhouette fades out between these radii, just inside the disc edge.
        private const float CommPodEdgeFadeStart = 0.93f;
        private const float CommPodEdgeFadeEnd = 0.97f;
        private const float CommPodDiscRadius = 0.96f;

        /// <summary>A neutral sphere with continuous normal lighting and a soft silhouette, baked into the replaceable PNG.</summary>
        private static Color CommPodBody(float x, float y)
        {
            var radius = Mathf.Sqrt(x * x + y * y);
            var normal = new Vector3(x, y, Mathf.Sqrt(Mathf.Max(0f, 1f - radius * radius)));
            var diffuse = Mathf.Clamp01(Vector3.Dot(normal, CommPodLight));
            var highlight = Mathf.Pow(Mathf.Clamp01(Vector3.Dot(normal, CommPodHighlight)), CommPodHighlightSharpness);
            var baseShade = Mathf.Clamp01(0.7f + 0.3f * (1f - Vector2.Distance(new Vector2(x, y), CommPodBrightSpot) / CommPodBrightSpotReach));
            var shade = Mathf.Clamp01(baseShade * (CommPodAmbient + CommPodDiffuseGain * diffuse) + CommPodHighlightGain * highlight);
            var softEdge = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(CommPodEdgeFadeStart, CommPodEdgeFadeEnd, radius));
            return new Color(shade, shade, shade, Mathf.Clamp01(Disc(x, y, CommPodDiscRadius)) * softEdge);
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
            // The halo reaches the top of the image, so it fades to nothing there: a cut edge shows as a box in the sky.
            var halo = Mathf.Exp(-Mathf.Max(0f, above) * 22f) * 0.55f * lit * Mathf.SmoothStep(0f, 1f, (1f - v) / 0.15f);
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
            var lane = Mathf.Lerp(0.12f, 1f, Mathf.SmoothStep(0f, 1f, Mathf.Abs(u - 0.5f) * 3.4f));
            colour += Cloud(x, v, 0.08f * aspect, 0.78f, 0.85f, new Color(0.10f, 0.26f, 0.72f), cloud, 0.8f);
            colour += Cloud(x, v, 0.0f * aspect, 0.25f, 0.6f, new Color(0.06f, 0.18f, 0.55f), wisp, 0.5f);
            colour += Cloud(x, v, 0.94f * aspect, 0.66f, 0.85f, new Color(0.40f, 0.14f, 0.70f), cloud, 0.85f);
            colour += Cloud(x, v, 1.0f * aspect, 0.95f, 0.6f, new Color(0.48f, 0.18f, 0.68f), wisp, 0.55f);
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
            for (var i = 0; i < 110; i++)
            {
                var cx = random.Next(StarTile);
                var cy = random.Next(StarTile);
                var roll = (float)random.NextDouble();
                var strength = i < 84 ? 0.18f + 0.3f * roll : 0.55f + 0.45f * roll;
                var radius = i < 84 ? 0.7f : 1.1f + 1.4f * roll;
                var tint = tints[random.Next(tints.Length)];
                var reach = Mathf.CeilToInt(radius * 3f + (i >= 104 ? 9 : 0));
                for (var dy = -reach; dy <= reach; dy++)
                for (var dx = -reach; dx <= reach; dx++)
                {
                    var r = Mathf.Sqrt(dx * dx + dy * dy);
                    var a = strength * Mathf.Exp(-r * r / (radius * radius));
                    if (i >= 84) a += 0.18f * strength * Mathf.Exp(-r / (radius * 2.2f));
                    if (i >= 104) a += 0.7f * strength * (Mathf.Exp(-Mathf.Abs(dx) * 1.2f - Mathf.Abs(dy) * 0.12f) + Mathf.Exp(-Mathf.Abs(dy) * 1.2f - Mathf.Abs(dx) * 0.12f)) * Mathf.Clamp01(1f - r / 10f);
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

        /// <summary>The card-back emblem: a planet with a tilted ring that passes in front of it below and behind it above.</summary>
        private static Color EmblemBody(float x, float y)
        {
            const float tilt = -0.35f;
            var cos = Mathf.Cos(tilt);
            var sin = Mathf.Sin(tilt);
            var u = x * cos - y * sin;
            var v = x * sin + y * cos;
            // The ring is an ellipse around the planet in the tilted frame; the distance is measured in its own units.
            var ellipse = Mathf.Sqrt(u * u / (0.92f * 0.92f) + v * v / (0.3f * 0.3f));
            var ring = Mathf.Clamp01(1f - Mathf.Abs(ellipse - 1f) * 9f);
            var planet = Mathf.Clamp01(Disc(x, y, 0.42f));
            var inFront = v < 0f;
            var alpha = inFront ? Mathf.Max(planet, ring) : Mathf.Max(planet, ring * (1f - planet));
            return White(alpha);
        }

        /// <summary>The warp's thin inner ring, two partial outer arcs, twin arrows and a bright spark.</summary>
        private static Color WarpBody(float x, float y)
        {
            var radius = Mathf.Sqrt(x * x + y * y);
            var angle = Mathf.Repeat(Mathf.Atan2(y, x), Mathf.PI * 2f);
            var inner = Mathf.Exp(-Mathf.Abs(radius - 0.73f) * 190f);
            var arc = (angle > 0.03f && angle < 1.44f) || (angle > 3.17f && angle < 4.58f);
            var outer = arc ? Mathf.Exp(-Mathf.Abs(radius - 0.88f) * 190f) : 0f;
            var glow = Mathf.Exp(-Mathf.Abs(radius - 0.73f) * 30f) * 0.22f;
            var point = new Vector2(x, y);
            var arrow = 0f;
            for (var i = 0; i < 2; i++)
            {
                var left = -0.13f + i * 0.16f;
                var tip = new Vector2(left + 0.08f, 0.38f);
                var distance = Mathf.Min(SegmentDistance(point, new Vector2(left, 0.47f), tip),
                    SegmentDistance(point, tip, new Vector2(left, 0.29f)));
                arrow = Mathf.Max(arrow, Mathf.Clamp01(Edge(0.012f - distance)));
            }
            var sparkDistance = Vector2.Distance(point, new Vector2(0.69f, 0.54f));
            var spark = Mathf.Exp(-sparkDistance * 62f);
            var colour = Color.Lerp(new Color(0.184f, 0.902f, 0.769f), new Color(0.82f, 1f, 0.94f), spark);
            colour.a = Mathf.Max(Mathf.Max(inner, outer), Mathf.Max(glow, Mathf.Max(arrow, spark)));
            return colour;
        }

        private static float SegmentDistance(Vector2 point, Vector2 from, Vector2 to)
        {
            var line = to - from;
            return Vector2.Distance(point, from + line * Mathf.Clamp01(Vector2.Dot(point - from, line) / line.sqrMagnitude));
        }

        /// <summary>The mockup's teal cut crystal inside a thin glowing glass bubble; the value overlays its middle.</summary>
        private static Color CrystalBody(float x, float y)
        {
            var radius = Mathf.Sqrt(x * x + y * y);
            var teal = new Color(0.184f, 0.902f, 0.769f);
            var rim = Mathf.Exp(-Mathf.Abs(radius - 0.82f) * 160f);
            var glow = Mathf.Exp(-Mathf.Abs(radius - 0.82f) * 20f);
            var colour = Color.Lerp(new Color(0.035f, 0.065f, 0.14f), new Color(0.08f, 0.13f, 0.25f), (y + 1f) * 0.5f);
            colour = Color.Lerp(colour, teal, rim * 0.9f);
            colour.a = Mathf.Max(Mathf.Clamp01(Disc(x, y, 0.82f)) * 0.96f, glow * 0.4f);

            // Four triangular facets meet at the shoulder of the side-view cut gem.
            const float shoulder = 0.14f;
            var halfWidth = y >= shoulder ? (0.55f - y) * 0.55f / 0.41f : (y + 0.55f) * 0.55f / 0.69f;
            var gem = Mathf.Clamp01(Edge(Mathf.Min(halfWidth - Mathf.Abs(x), Mathf.Min(0.55f - y, y + 0.55f))));
            if (gem > 0f)
            {
                var facet = y >= shoulder
                    ? (x < 0f ? new Color(0.72f, 1f, 0.91f) : teal)
                    : (x < 0f ? new Color(0.08f, 0.65f, 0.53f) : new Color(0.02f, 0.32f, 0.29f));
                var ridge = Mathf.Max(Mathf.Exp(-Mathf.Abs(x) * 190f), Mathf.Exp(-Mathf.Abs(y - shoulder) * 190f));
                facet = Color.Lerp(facet, new Color(0.7f, 1f, 0.92f), ridge * 0.55f);
                colour = Color.Lerp(colour, facet, gem);
                colour.a = Mathf.Max(colour.a, gem);
            }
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
