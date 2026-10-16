using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace StarCartel.EditorTools
{
    /// <summary>
    /// The placeholder images of the game screen (see docs/art-list.md): plain white shapes with a transparent background,
    /// written once and never over an existing file, so a final image dropped in at the same path stays. The scene
    /// builder wires them into the screen.
    /// </summary>
    public static class PlaceholderArt
    {
        public const string Folder = "Assets/_Project/Art/Placeholders";

        public const string OrbitRing = Folder + "/orbit-ring.png";
        public const string PlanetDot = Folder + "/planet-dot.png";
        public const string NodeStar = Folder + "/node-star.png";
        public const string AddOnMark = Folder + "/addon-mark.png";

        /// <summary>Writes the placeholders that are missing and imports them as sprites.</summary>
        public static void EnsureAll()
        {
            Ensure(OrbitRing, 256, (x, y) => Ring(x, y, 0.93f, 0.05f));
            Ensure(PlanetDot, 64, (x, y) => Disc(x, y, 0.9f));
            Ensure(NodeStar, 128, Star);
            // A Space Station: a small disc with a ring around it.
            Ensure(AddOnMark, 128, (x, y) => Mathf.Max(Disc(x, y, 0.38f), Ring(x, y, 0.85f, 0.14f)));
        }

        public static Sprite Load(string path) => AssetDatabase.LoadAssetAtPath<Sprite>(path);

        private static void Ensure(string path, int size, Func<float, float, float> coverage)
        {
            if (!File.Exists(path))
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
                    pixels[py * size + px] = new Color(1f, 1f, 1f, Mathf.Clamp01(coverage(x, y)));
                }
                texture.SetPixels(pixels);
                File.WriteAllBytes(path, texture.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(texture);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            }

            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer.textureType == TextureImporterType.Sprite && !importer.mipmapEnabled) return;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.SaveAndReimport();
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
