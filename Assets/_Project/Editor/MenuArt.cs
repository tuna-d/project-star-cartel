using UnityEditor;
using UnityEngine;

namespace StarCartel.EditorTools
{
    /// <summary>
    /// The main menu key art: where its three layers (background, mid, foreground) live, how they import, and wiring them
    /// into a screen's <c>MenuKeyArtSprites</c> field. The layers are generated PNGs (see docs/art/visual-prompt-book.md).
    /// </summary>
    public static class MenuArt
    {
        public const string Folder = "Assets/_Project/Art/Menu";
        public const string BackgroundPath = Folder + "/menu.bg.png";
        public const string MidPath = Folder + "/menu.mid.png";
        public const string ForegroundPath = Folder + "/menu.fg.png";

        /// <summary>Points a <c>MenuKeyArtSprites</c> property at the three layers.</summary>
        public static void Assign(SerializedProperty keyArt)
        {
            keyArt.FindPropertyRelative("background").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Sprite>(BackgroundPath);
            keyArt.FindPropertyRelative("mid").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Sprite>(MidPath);
            keyArt.FindPropertyRelative("foreground").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Sprite>(ForegroundPath);
        }
    }
}
