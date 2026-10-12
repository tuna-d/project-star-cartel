using System;
using System.IO;
using UnityEngine;
using UnityEditor;

namespace StarCartel.EditorTools
{
    /// <summary>
    /// The small white sprites the card details are drawn with (spec #226): the Cut Gem (brilliant cut, faceted in grey so any
    /// tint keeps its shading), the Cash Value pill's capsule and ring, and a Crystal chip's ring, notches, disc and rim. Painted
    /// once by code with supersampling, kept in the project as PNGs, and tinted at runtime: one tiny draw each, cheap on WebGL.
    /// </summary>
    public static class CardDetailSprites
    {
        public const string GemPath = "Assets/_Project/Art/Cards/CutGem.png";
        public const string FolderPath = "Assets/_Project/Art/Cards/Chip";
        public const string SheenPath = FolderPath + "/ChipSheen.png";
        public const string PillFillPath = FolderPath + "/PillFill.png";
        public const string PillRingPath = FolderPath + "/PillRing.png";
        public const string ChipRingPath = FolderPath + "/ChipRing.png";
        public const string ChipNotchesPath = FolderPath + "/ChipNotches.png";
        public const string ChipDiscPath = FolderPath + "/ChipDisc.png";
        public const string ChipRimPath = FolderPath + "/ChipRim.png";
        public const string GlowPath = FolderPath + "/ChipGlow.png";

        public const int GemSize = 256;
        public const int ChipSize = 256;

        /// <summary>The capsule sprite's size and its slice border: the radius is the height / 2, so it stretches to any width.</summary>
        public const int PillWidth = 96;
        public const int PillHeight = 48;
        public const float PillRingThickness = 2.7f;

        /// <summary>The chip's ring spans from this fraction of its radius to <see cref="Edge"/> (100 of 132 in the approved mockup).</summary>
        public const float RingInner = 100f / 132f;
        public const float Edge = 0.985f;
        public const float NotchDegrees = 30f;
        public const float NotchStartDegrees = 22.5f;

        /// <summary>A shader returns grey (the tint multiplier) in x and coverage in y for a point in the sprite, 0..1 from the bottom-left.</summary>
        public delegate Vector2 Shader(float x, float y);

        public static Color32[] Paint(int width, int height, Shader shader, int samples = 4)
        {
            var pixels = new Color32[width * height];
            for (var py = 0; py < height; py++)
                for (var px = 0; px < width; px++)
                {
                    float grey = 0f, cover = 0f;
                    for (var sy = 0; sy < samples; sy++)
                        for (var sx = 0; sx < samples; sx++)
                        {
                            var shade = shader((px + (sx + 0.5f) / samples) / width, (py + (sy + 0.5f) / samples) / height);
                            grey += shade.x * shade.y;
                            cover += shade.y;
                        }
                    // Fully transparent texels keep white so bilinear edges never darken.
                    var g = cover > 0f ? grey / cover : 1f;
                    var a = cover / (samples * samples);
                    pixels[py * width + px] = new Color32(ToByte(g), ToByte(g), ToByte(g), ToByte(a));
                }
            return pixels;
        }

        private static byte ToByte(float value) => (byte)Mathf.RoundToInt(Mathf.Clamp01(value) * 255f);

        // ---- The Cut Gem: the approved brilliant cut, on a 24 x 24 grid, y down ----

        private static readonly Vector2[] GemBody = { new Vector2(5, 2), new Vector2(19, 2), new Vector2(24, 8), new Vector2(12, 22), new Vector2(0, 8) };
        private static readonly Vector2[] GemTopLeft = { new Vector2(5, 2), new Vector2(9, 8), new Vector2(12, 2) };
        private static readonly Vector2[] GemTopRight = { new Vector2(12, 2), new Vector2(15, 8), new Vector2(19, 2) };
        private static readonly Vector2[] GemPavilionLeft = { new Vector2(0, 8), new Vector2(9, 8), new Vector2(12, 22) };
        private static readonly Vector2[] GemPavilionRight = { new Vector2(15, 8), new Vector2(24, 8), new Vector2(12, 22) };

        /// <summary>
        /// The brilliant cut in grey: light table and crown facets on top, a darker left pavilion, light facet lines. A white
        /// tint shows it as painted; a colour tint keeps the same shading in that colour.
        /// </summary>
        public static Vector2 Gem(float x, float y)
        {
            var p = new Vector2(x * 24f, (1f - y) * 24f);
            if (!Inside(GemBody, p)) return Vector2.zero;
            var grey = Mathf.Lerp(1f, 0.86f, Mathf.Clamp01((p.y - 2f) / 20f));
            if (Inside(GemTopLeft, p)) grey = 1f;
            else if (Inside(GemTopRight, p)) grey = Mathf.Lerp(grey, 1f, 0.7f);
            else if (Inside(GemPavilionLeft, p)) grey *= 0.68f;
            else if (Inside(GemPavilionRight, p)) grey *= 0.94f;
            if (DistanceToSegment(p, new Vector2(0, 8), new Vector2(24, 8)) < 0.35f) grey = Mathf.Lerp(grey, 1f, 0.55f);
            if (DistanceToSegment(p, new Vector2(9, 8), new Vector2(12, 22)) < 0.3f
                || DistanceToSegment(p, new Vector2(12, 22), new Vector2(15, 8)) < 0.3f) grey = Mathf.Lerp(grey, 1f, 0.4f);
            return new Vector2(grey, 1f);
        }

        private static bool Inside(Vector2[] polygon, Vector2 p)
        {
            var sign = 0f;
            for (var i = 0; i < polygon.Length; i++)
            {
                var a = polygon[i];
                var b = polygon[(i + 1) % polygon.Length];
                var cross = (b.x - a.x) * (p.y - a.y) - (b.y - a.y) * (p.x - a.x);
                if (cross == 0f) continue;
                if (sign == 0f) sign = Mathf.Sign(cross);
                else if (Mathf.Sign(cross) != sign) return false;
            }
            return true;
        }

        private static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            var delta = b - a;
            return Vector2.Distance(p, a + delta * Mathf.Clamp01(Vector2.Dot(p - a, delta) / delta.sqrMagnitude));
        }

        // ---- The Cash Value pill: a capsule, solid or as a thin ring ----

        private static float CapsuleDistance(float x, float y)
        {
            var px = x * PillWidth;
            var py = y * PillHeight;
            var radius = PillHeight / 2f;
            var cx = Mathf.Clamp(px, radius, PillWidth - radius);
            return Mathf.Sqrt((px - cx) * (px - cx) + (py - radius) * (py - radius)) - radius;
        }

        public static Vector2 PillFill(float x, float y) => new Vector2(1f, CapsuleDistance(x, y) <= 0f ? 1f : 0f);

        public static Vector2 PillRing(float x, float y)
        {
            var d = CapsuleDistance(x, y);
            return new Vector2(1f, d <= 0f && d >= -PillRingThickness ? 1f : 0f);
        }

        // ---- The Crystal chip ----

        private static float Radius(float x, float y) => Mathf.Sqrt((2f * x - 1f) * (2f * x - 1f) + (2f * y - 1f) * (2f * y - 1f));

        /// <summary>The angle in degrees clockwise from the top, 0..360.</summary>
        private static float Angle(float x, float y)
        {
            var degrees = Mathf.Atan2(2f * x - 1f, 2f * y - 1f) * Mathf.Rad2Deg;
            return degrees < 0f ? degrees + 360f : degrees;
        }

        public static Vector2 ChipRing(float x, float y)
        {
            var r = Radius(x, y);
            return new Vector2(1f, r >= RingInner && r <= Edge ? 1f : 0f);
        }

        /// <summary>The light segments of the ring: 7.5 degrees of every 30, twelve of them, the first starting 22.5 degrees from the top.</summary>
        public static Vector2 ChipNotches(float x, float y)
        {
            var r = Radius(x, y);
            var inRing = r >= RingInner && r <= Edge;
            return new Vector2(1f, inRing && Angle(x, y) % NotchDegrees >= NotchStartDegrees ? 1f : 0f);
        }

        /// <summary>The inner disc: a radial gradient lit from the upper left, in grey so one tint (the darkened value colour) colours it.</summary>
        public static Vector2 ChipDisc(float x, float y)
        {
            if (Radius(x, y) > Edge) return Vector2.zero;
            var focus = new Vector2(-0.2f, 0.3f);
            var t = Vector2.Distance(new Vector2(2f * x - 1f, 2f * y - 1f), focus) / (0.885f * 2f);
            return new Vector2(Mathf.Lerp(1f, 0.3f, Mathf.Clamp01(t)), 1f);
        }

        /// <summary>The disc's thin light rim (2 of 100 pixels).</summary>
        public static Vector2 ChipRim(float x, float y)
        {
            var r = Radius(x, y);
            return new Vector2(1f, r <= Edge && r >= Edge - 0.04f ? 1f : 0f);
        }

        // ---- A money card's face: a diagonal sheen from the value colour's corner ----

        public const int SheenWidth = 96;
        public const int SheenHeight = 136;

        /// <summary>Opacity 0.4 at the top left running down to 0 at 75% along a 160 degree gradient line: tinted, it mixes the value colour 60% toward the face.</summary>
        public static Vector2 Sheen(float x, float y)
        {
            var angle = 160f * Mathf.Deg2Rad;
            var direction = new Vector2(Mathf.Sin(angle), -Mathf.Cos(angle));
            var length = Mathf.Abs(SheenWidth * direction.x) + Mathf.Abs(SheenHeight * direction.y);
            var px = (x - 0.5f) * SheenWidth;
            var py = (0.5f - y) * SheenHeight; // y down
            var t = 0.5f + (px * direction.x + py * direction.y) / length;
            return new Vector2(1f, 0.4f * Mathf.Clamp01(1f - t / 0.75f));
        }

        // ---- Assets ----

        /// <summary>
        /// The version of the painting code above. Raise it when a shader or a size changes: <see cref="Ensure"/> keeps a PNG only
        /// when its importer carries this version, so a changed generator paints the sprites again instead of keeping the old ones.
        /// </summary>
        public const int GeneratorVersion = 1;

        /// <summary>What <see cref="Ensure"/> writes into a sprite importer's user data.</summary>
        public static string Marker => "generator:" + GeneratorVersion;

        /// <summary>Whether the PNG at <paramref name="path"/> was painted by the current <see cref="GeneratorVersion"/>.</summary>
        private static bool IsCurrent(string path) => AssetImporter.GetAtPath(path) is TextureImporter importer && importer.userData == Marker;

        public static Sprite Ensure(string path, int width, int height, Shader shader, bool mipmaps = false, int samples = 4, Vector4 border = default)
        {
            if (!File.Exists(path) || !IsCurrent(path))
            {
                var folder = Path.GetDirectoryName(path).Replace('\\', '/');
                if (!AssetDatabase.IsValidFolder(folder))
                    AssetDatabase.CreateFolder(Path.GetDirectoryName(folder).Replace('\\', '/'), Path.GetFileName(folder));
                var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
                texture.SetPixels32(Paint(width, height, shader, samples));
                texture.Apply();
                File.WriteAllBytes(path, texture.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(texture);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = 100f;
                importer.spriteBorder = border;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = mipmaps;
                importer.filterMode = mipmaps ? FilterMode.Trilinear : FilterMode.Bilinear;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.userData = Marker;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        public static Sprite CutGemSprite() => Ensure(GemPath, GemSize, GemSize, Gem, mipmaps: true);
        public static Sprite SheenSprite() => Ensure(SheenPath, SheenWidth, SheenHeight, Sheen, samples: 1);
        public static Sprite PillFillSprite() => Ensure(PillFillPath, PillWidth, PillHeight, PillFill, border: new Vector4(24, 24, 24, 24));
        public static Sprite PillRingSprite() => Ensure(PillRingPath, PillWidth, PillHeight, PillRing, border: new Vector4(24, 24, 24, 24));
        public static Sprite ChipRingSprite() => Ensure(ChipRingPath, ChipSize, ChipSize, ChipRing);
        public static Sprite ChipNotchesSprite() => Ensure(ChipNotchesPath, ChipSize, ChipSize, ChipNotches);
        public static Sprite ChipDiscSprite() => Ensure(ChipDiscPath, ChipSize, ChipSize, ChipDisc);
        public static Sprite ChipRimSprite() => Ensure(ChipRimPath, ChipSize, ChipSize, ChipRim);

        /// <summary>The faint radial glow behind a chip.</summary>
        public static Sprite GlowSprite() => Ensure(GlowPath, ChipSize, ChipSize, (x, y) => new Vector2(1f, Mathf.Pow(Mathf.Clamp01(1f - Radius(x, y)), 2f)), samples: 1);
    }
}
