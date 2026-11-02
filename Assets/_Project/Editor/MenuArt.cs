using UnityEditor;
using UnityEngine;

namespace StarCartel.EditorTools
{
    /// <summary>Assigns the painted Horizon Arena layers to the main menu.</summary>
    public static class MenuArt
    {
        public const string Folder = "Assets/_Project/Art/Menu";
        private static readonly string[] Fields = { "background", "station", "gasGiant", "moon", "horizon", "foreground" };
        private static readonly string[] Files = { "menu.bg", "menu.station", "menu.gasgiant", "menu.moon", "menu.horizon", "menu.fg" };

        public static void Assign(SerializedProperty keyArt)
        {
            for (var i = 0; i < Files.Length; i++)
            {
                var path = Folder + "/" + Files[i] + ".png";
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                if (sprite == null) throw new System.IO.FileNotFoundException("Missing painted menu layer", path);
                keyArt.FindPropertyRelative(Fields[i]).objectReferenceValue = sprite;
            }
        }

        public static void RebuildScene()
        {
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
    }
}
