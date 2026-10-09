using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore;

namespace StarCartel.EditorTools
{
    /// <summary>The approved 24x24 Cut Gem, as a white TMP sprite that any project font can tint.</summary>
    public static class CutGemSetup
    {
        public const string AssetPath = "Assets/_Project/Resources/Sprite Assets/CutGem.asset";
        private const int TextureSize = 192;

        public static void Create()
        {
            if (AssetDatabase.LoadAssetAtPath<TMP_SpriteAsset>(AssetPath) != null) return;
            if (!AssetDatabase.IsValidFolder("Assets/_Project/Resources/Sprite Assets"))
                AssetDatabase.CreateFolder("Assets/_Project/Resources", "Sprite Assets");

            var texture = new Texture2D(TextureSize, TextureSize, TextureFormat.RGBA32, false)
            { name = "Cut Gem Atlas", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color[TextureSize * TextureSize];
            for (var y = 0; y < TextureSize; y++)
            for (var x = 0; x < TextureSize; x++)
            {
                var point = new Vector2((x + 0.5f) * 24f / TextureSize, 24f - (y + 0.5f) * 24f / TextureSize);
                var distance = Mathf.Min(
                    Segment(point, 7, 3, 17, 3), Segment(point, 17, 3, 22, 9),
                    Segment(point, 22, 9, 12, 21), Segment(point, 12, 21, 2, 9),
                    Segment(point, 2, 9, 7, 3), Segment(point, 2, 9, 22, 9),
                    Segment(point, 7, 3, 12, 9), Segment(point, 12, 9, 17, 3),
                    Segment(point, 12, 9, 12, 21));
                pixels[y * TextureSize + x] = new Color(1, 1, 1, Mathf.Clamp01((1f - distance) * TextureSize / 24f + 0.5f));
            }
            texture.SetPixels(pixels);
            texture.Apply();

            var asset = ScriptableObject.CreateInstance<TMP_SpriteAsset>();
            // Set the format before any lookup: TMP otherwise tries to upgrade an old spriteInfoList.
            var serialized = new SerializedObject(asset);
            serialized.FindProperty("m_Version").stringValue = "1.1.0";
            serialized.ApplyModifiedPropertiesWithoutUndo();
            asset.name = "CutGem";
            asset.spriteSheet = texture;
            // With pointSize zero TMP scales to each font's ascender rather than a fixed font face.
            asset.faceInfo = new FaceInfo { scale = 1 };
            asset.material = new Material(Shader.Find("TextMeshPro/Sprite")) { name = "Cut Gem Material" };
            asset.material.mainTexture = texture;
            var glyph = new TMP_SpriteGlyph(0, new GlyphMetrics(24, 24, 0, 21, 26), new GlyphRect(0, 0, TextureSize, TextureSize), 1, 0);
            asset.spriteGlyphTable.Add(glyph);
            asset.spriteCharacterTable.Add(new TMP_SpriteCharacter(0xE000, asset, glyph) { name = "cut-gem", scale = 1 });
            asset.UpdateLookupTables();
            AssetDatabase.CreateAsset(asset, AssetPath);
            AssetDatabase.AddObjectToAsset(texture, asset);
            AssetDatabase.AddObjectToAsset(asset.material, asset);
            AssetDatabase.SaveAssets();
        }

        // Distance to a round-ended segment: radius 1 is the specified 2-unit stroke and round join.
        private static float Segment(Vector2 point, float x1, float y1, float x2, float y2)
        {
            var start = new Vector2(x1, y1);
            var delta = new Vector2(x2 - x1, y2 - y1);
            return Vector2.Distance(point, start + delta * Mathf.Clamp01(Vector2.Dot(point - start, delta) / delta.sqrMagnitude));
        }
    }
}
