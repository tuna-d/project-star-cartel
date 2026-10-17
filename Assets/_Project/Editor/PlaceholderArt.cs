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
            Ensure(run, NodeStar, 128, (x, y) => White(Star(x, y)));
            // A Space Station: a small disc with a ring around it.
            Ensure(run, AddOnMark, 128, (x, y) => White(Mathf.Max(Disc(x, y, 0.38f), Ring(x, y, 0.85f, 0.14f))));
            Ensure(run, PlayerOrb, 256, OrbBody);
            // The space backdrop starts as the generated image the table used before Planet Horizon; the stars tile.
            Copy(run, SpaceBackground, Surfaces.Table.texture, TextureWrapMode.Clamp);
            Copy(run, Stars, Surfaces.Stars, TextureWrapMode.Repeat);
            Ensure(run, PlanetRim, 256, RimBody);
            Ensure(run, Portal, 512, PortalBody);
            Ensure(run, Moon, 256, MoonBody);
            Ensure(run, WarpRing, 512, WarpBody);
            Ensure(run, VaultCrystal, 512, CrystalBody);
            Import(MoveLogSignal, TextureWrapMode.Clamp);
            // A soft glowing dot: the trails and bursts of the payment playback are made of it.
            Ensure(run, PaymentSpark, 64, (x, y) => White(Mathf.Pow(Mathf.Clamp01(1f - Mathf.Sqrt(x * x + y * y)), 2f)));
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
            if (written && (path == VaultCrystal || path == Portal || path == WarpRing)) ResizeGeneratedControlSprite(path, size);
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

        /// <summary>Writes a copy of a texture generated at runtime, which stays in use elsewhere.</summary>
        private static void Copy(PlaceholderRun run, string path, Texture2D source, TextureWrapMode wrap)
        {
            Write(run, path, source.EncodeToPNG);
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

        /// <summary>A teal and violet conic annulus around a dark portal, with a soft glow beyond its edge.</summary>
        private static Color PortalBody(float x, float y)
        {
            var radius = Mathf.Sqrt(x * x + y * y);
            var angle = Mathf.Repeat(Mathf.Atan2(x, y) / (Mathf.PI * 2f), 1f);
            var teal = new Color(0.184f, 0.902f, 0.769f);
            var violet = new Color(0.54f, 0.29f, 1f);
            var violetAmount = Mathf.Clamp01(1f - Mathf.Abs(angle - 0.40f) / 0.22f);
            var colour = Color.Lerp(teal, violet, violetAmount);
            var strength = Mathf.Max(Mathf.Clamp01(Mathf.Sin(angle * Mathf.PI * 3.6f)) * 0.85f + 0.15f, violetAmount * 0.95f);
            var band = Mathf.Clamp01(Mathf.Min(Edge(radius - 0.53f), Edge(0.82f - radius)));
            var glow = Mathf.Exp(-Mathf.Abs(radius - 0.72f) * 18f) * 0.3f;
            colour.a = Mathf.Max(band, glow) * strength;
            if (radius < 0.53f)
            {
                var centre = Color.Lerp(new Color(0.003f, 0.008f, 0.02f), new Color(0.025f, 0.07f, 0.16f), radius / 0.53f);
                centre.a = 0.96f;
                colour = Color.Lerp(colour, centre, Mathf.Clamp01(Edge(0.53f - radius)));
            }
            return colour;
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

        /// <summary>A dim grey-blue moon with soft craters.</summary>
        private static Color MoonBody(float x, float y)
        {
            var colour = Color.Lerp(new Color(0.12f, 0.16f, 0.24f), new Color(0.38f, 0.43f, 0.52f),
                Mathf.PerlinNoise((x + 1f) * 6f, (y + 1f) * 6f));
            colour.a = Mathf.Clamp01(Disc(x, y, 0.88f));
            return colour;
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
