using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore;

namespace StarCartel.EditorTools
{
    /// <summary>The approved brilliant-cut Cut Gem (<see cref="CardDetailSprites.Gem"/>) as a TMP sprite that any project font can tint.</summary>
    public static class CutGemSetup
    {
        public const string AssetPath = "Assets/_Project/Resources/Sprite Assets/CutGem.asset";

        public static void Create()
        {
            CardDetailSprites.CutGemSprite();
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(CardDetailSprites.GemPath);
            var existing = AssetDatabase.LoadAssetAtPath<TMP_SpriteAsset>(AssetPath);
            if (existing != null && existing.spriteSheet == texture) return;
            if (existing != null) AssetDatabase.DeleteAsset(AssetPath);
            if (!AssetDatabase.IsValidFolder("Assets/_Project/Resources/Sprite Assets"))
                AssetDatabase.CreateFolder("Assets/_Project/Resources", "Sprite Assets");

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
            var glyph = new TMP_SpriteGlyph(0, new GlyphMetrics(24, 24, 0, 21, 26), new GlyphRect(0, 0, texture.width, texture.height), 1, 0);
            asset.spriteGlyphTable.Add(glyph);
            asset.spriteCharacterTable.Add(new TMP_SpriteCharacter(0xE000, asset, glyph) { name = "cut-gem", scale = 1 });
            asset.UpdateLookupTables();
            AssetDatabase.CreateAsset(asset, AssetPath);
            AssetDatabase.AddObjectToAsset(asset.material, asset);
            AssetDatabase.SaveAssets();
        }
    }
}
