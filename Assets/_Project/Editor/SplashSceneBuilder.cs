using StarCartel.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace StarCartel.EditorTools
{
    /// <summary>
    /// Builds the Splash scene, the first the game opens: Star Cartel → Build Splash Scene. The splash itself is built in code
    /// by its <see cref="SplashScreen"/> from the emblem and wordmark of Art/Brand; re-running overwrites the scene. Also puts
    /// Splash, MainMenu and Game in the build, in that order.
    /// </summary>
    public static class SplashSceneBuilder
    {
        public const string ScenePath = "Assets/_Project/Scenes/Splash.unity";

        [MenuItem("Star Cartel/Build Splash Scene", priority = 20)]
        public static void Build()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var canvas = UiSceneSetup.CreateUiScene();
            var root = Ui.Stretch(Ui.Rect("Splash", canvas.transform));

            var splash = canvas.AddComponent<SplashScreen>();
            var s = new SerializedObject(splash);
            s.FindProperty("emblem").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Sprite>(BrandAssets.EmblemPath);
            s.FindProperty("wordmark").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Sprite>(BrandAssets.WordmarkPath);
            MenuArt.Assign(s.FindProperty("keyArt"));
            s.FindProperty("root").objectReferenceValue = root;
            s.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene, ScenePath);
            UiSceneSetup.UpdateBuildScenes();
            Debug.Log($"[Star Cartel] Splash scene saved to {ScenePath}; the player opens on it, then the main menu.");
        }
    }
}
