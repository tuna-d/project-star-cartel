using System.IO;
using UnityEditor;
using UnityEngine;

namespace StarCartel.EditorTools
{
    /// <summary>Six replaceable Horizon Arena sprites. Placeholder hashes protect later painted replacements.</summary>
    public static class MenuArt
    {
        public const string Folder = "Assets/_Project/Art/Menu";
        public const string BackgroundPath = Folder + "/menu.bg.png";
        public const string ForegroundPath = Folder + "/menu.fg.png";
        private static readonly string[] Fields = { "background", "station", "gasGiant", "moon", "horizon", "foreground" };
        private static readonly string[] Files = { "menu.bg", "menu.station", "menu.gasgiant", "menu.moon", "menu.horizon", "menu.fg" };
        private static readonly Vector2Int[] Sizes = { new Vector2Int(2880, 1620), new Vector2Int(512, 256),
            new Vector2Int(1280, 800), new Vector2Int(512, 512), new Vector2Int(4096, 1024), new Vector2Int(2880, 1620) };

        public static void Assign(SerializedProperty keyArt)
        {
            EnsureAll();
            for (var i = 0; i < Files.Length; i++)
                keyArt.FindPropertyRelative(Fields[i]).objectReferenceValue = AssetDatabase.LoadAssetAtPath<Sprite>(Folder + "/" + Files[i] + ".png");
        }

        public static void RebuildScene()
        {
            EnsureAll();
            var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(MainMenuSceneBuilder.ScenePath);
            foreach (var root in scene.GetRootGameObjects())
            {
                var menu = root.GetComponentInChildren<StarCartel.Presentation.MainMenuScreen>();
                if (menu == null) continue;
                var serialized = new SerializedObject(menu);
                Assign(serialized.FindProperty("keyArt"));
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
            UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
        }

        public static void EnsureAll()
        {
            var manifest = PlaceholderManifest.Parse(File.ReadAllText(PlaceholderArt.ManifestPath));
            var run = new PlaceholderRun(PlaceholderMode.FillMissing, manifest);
            for (var i = 0; i < Files.Length; i++)
            {
                var layer = i;
                var path = Folder + "/" + Files[i] + ".png";
                if (!run.WriteIfDue(path, () => Encode(layer))) continue;
                AssetDatabase.ImportAsset(path);
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePivot = new Vector2(0.5f, 0.5f);
                importer.spriteBorder = Vector4.zero;
                importer.maxTextureSize = 4096;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.alphaIsTransparency = layer != 0;
                importer.mipmapEnabled = false;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.SaveAndReimport();
            }
            File.WriteAllText(PlaceholderArt.ManifestPath, manifest.Serialize());
        }

        private static byte[] Encode(int layer)
        {
            var size = Sizes[layer];
            var texture = new Texture2D(size.x, size.y, TextureFormat.RGBA32, false);
            var pixels = new Color32[size.x * size.y];
            for (var y = 0; y < size.y; y++)
                for (var x = 0; x < size.x; x++)
                    pixels[y * size.x + x] = Pixel(layer, (x + 0.5f) / size.x, (y + 0.5f) / size.y);
            texture.SetPixels32(pixels);
            texture.Apply();
            var bytes = texture.EncodeToPNG();
            Object.DestroyImmediate(texture);
            return bytes;
        }

        private static float Disc(float x, float y, float radius, float feather = 0.01f) => Mathf.Clamp01((radius - Mathf.Sqrt(x * x + y * y)) / feather);
        private static Color Pixel(int layer, float u, float v)
        {
            var x = u * 2 - 1;
            var y = v * 2 - 1;
            if (layer == 0)
            {
                var teal = Mathf.Exp(-((x + 0.72f) * (x + 0.72f) * 4 + (y - 0.45f) * (y - 0.45f) * 3));
                var pink = Mathf.Exp(-((x - 0.72f) * (x - 0.72f) * 5 + (y - 0.5f) * (y - 0.5f) * 4));
                var noise = 0.6f + 0.4f * Mathf.PerlinNoise(u * 9, v * 7);
                var colour = new Color(0.025f + pink * 0.3f * noise, 0.035f + teal * 0.28f * noise, 0.075f + (teal + pink) * 0.18f * noise);
                var sx = Mathf.Floor(u * 900); var sy = Mathf.Floor(v * 500);
                if (Mathf.Sin(sx * 127.1f + sy * 311.7f) > 0.99994f) colour += new Color(0.35f, 0.4f, 0.5f);
                colour.a = 1;
                return colour;
            }
            if (layer == 1)
            {
                var ring = Mathf.Abs(Mathf.Sqrt(x*x + y*y*9) - 0.82f) < 0.025f;
                var spine = Mathf.Abs(x) < 0.045f && Mathf.Abs(y) < 0.85f;
                var arm = Mathf.Abs(x) < 0.52f && Mathf.Abs(y) < 0.085f;
                return new Color(0.42f, 0.49f, 0.64f, ring || spine || arm || x*x+y*y < 0.035f ? 1 : 0);
            }
            if (layer == 2)
            {
                var d = Disc(x, y * 0.625f, 0.47f);
                var r = Mathf.Sqrt(x*x + Mathf.Pow((y - x * 0.5f) * 3.5f, 2));
                var ring = Mathf.Clamp01((0.035f - Mathf.Abs(r - 0.87f)) / 0.009f);
                var light = Mathf.Clamp01(0.65f - x * 0.5f + y * 0.25f);
                var band = 0.75f + 0.25f * Mathf.Sin(y * 42);
                var planet = new Color(0.4f * light * band, 0.27f * light * band, 0.7f * light * band, d);
                if (ring > 0 && (d < 0.5f || y < x * 0.5f)) return new Color(0.73f, 0.62f, 0.9f, ring * 0.8f);
                return planet;
            }
            if (layer == 3)
            {
                var light = Mathf.Clamp01(0.65f - x * 0.35f + y * 0.35f);
                var craters = 0.72f + 0.28f * Mathf.PerlinNoise(u * 13, v * 13);
                return new Color(light * craters * 0.8f, light * craters * 0.86f, light * craters, Disc(x, y, 0.9f));
            }
            if (layer == 4)
            {
                var limb = 0.45f - x*x * 0.2f;
                var above = v - limb;
                if (above > 0.25f) return Color.clear;
                if (above > 0)
                {
                    var glow = Mathf.Exp(-above * 28);
                    var curtain = Mathf.Exp(-Mathf.Pow((above - 0.055f) * 25, 2)) * (0.35f + 0.2f * Mathf.Sin(u * 180));
                    return new Color(0.22f, 0.75f, 0.88f, Mathf.Clamp01(glow * 0.8f + curtain * 0.25f));
                }
                var rim = Mathf.Exp(above * 45);
                var city = Mathf.Abs(x) > 0.32f && Mathf.PerlinNoise(u * 240, v * 100) > 0.75f;
                return city ? new Color(0.85f, 0.55f, 0.22f) : new Color(0.02f + rim*0.1f, 0.04f+rim*0.24f, 0.11f+rim*0.5f);
            }
            // Soft silhouettes frame the corners without filling the central menu.
            var alpha = Mathf.Max(Rock(u, v, 0.07f, 0.07f, 0.12f, 0.14f), Rock(u, v, 0.94f, 0.13f, 0.1f, 0.12f));
            alpha = Mathf.Max(alpha, Rock(u, v, 0.94f, 0.86f, 0.03f, 0.04f));
            alpha = Mathf.Max(alpha, Rock(u, v, 0.06f, 0.87f, 0.02f, 0.025f));
            return new Color(0.09f, 0.12f, 0.16f, alpha);
        }

        private static float Rock(float u, float v, float cx, float cy, float rx, float ry)
        {
            var x = (u-cx)/rx; var y = (v-cy)/ry;
            var edge = 0.85f + 0.08f * Mathf.Sin(Mathf.Atan2(y,x)*5);
            return Disc(x,y,edge,0.1f);
        }
    }
}
