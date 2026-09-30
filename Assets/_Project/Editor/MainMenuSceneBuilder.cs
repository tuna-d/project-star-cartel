using System.IO;
using System.Linq;
using StarCartel.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace StarCartel.EditorTools
{
    /// <summary>
    /// Builds the MainMenu scene: Star Cartel → Build Main Menu Scene. The menu itself is built in code by its
    /// <see cref="MainMenuScreen"/>; re-running overwrites the scene. Also puts MainMenu and Game in the build, MainMenu first.
    /// </summary>
    public static class MainMenuSceneBuilder
    {
        public const string ScenePath = "Assets/_Project/Scenes/MainMenu.unity";

        [MenuItem("Star Cartel/Build Main Menu Scene", priority = 21)]
        public static void Build()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var canvas = CreateUiScene();
            var root = Ui.Stretch(Ui.Rect("Menu", canvas.transform));

            var menu = canvas.AddComponent<MainMenuScreen>();
            var m = new SerializedObject(menu);
            m.FindProperty("headingFont").objectReferenceValue = CardPrefabBuilder.Font("Orbitron-ExtraBold");
            m.FindProperty("bodyFont").objectReferenceValue = CardPrefabBuilder.Font("Rajdhani-Medium");
            m.FindProperty("boldFont").objectReferenceValue = CardPrefabBuilder.Font("Rajdhani-Bold");
            m.FindProperty("roundedSprite").objectReferenceValue = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            m.FindProperty("root").objectReferenceValue = root;
            m.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene, ScenePath);
            UpdateBuildScenes();
            Debug.Log($"[Star Cartel] Main menu scene saved to {ScenePath}; enter Play mode on it to start from the menu.");
        }

        /// <summary>
        /// A camera, an event system for the Input System and a Screen Space Overlay canvas scaled from 1920×1080
        /// (ADR-0002), in the open scene. Returns the canvas.
        /// </summary>
        public static GameObject CreateUiScene()
        {
            var camera = new GameObject("Main Camera", typeof(Camera)).GetComponent<Camera>();
            camera.tag = "MainCamera";
            camera.orthographic = true;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = CardPalette.Background;

            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));

            var canvasObject = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObject.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            return canvasObject;
        }

        /// <summary>Puts the MainMenu and Game scenes that exist in the build, MainMenu first so the game opens on it.</summary>
        public static void UpdateBuildScenes()
        {
            EditorBuildSettings.scenes = new[] { ScenePath, GameSceneBuilder.ScenePath }
                .Where(File.Exists)
                .Select(path => new EditorBuildSettingsScene(path, true))
                .ToArray();
        }
    }
}
