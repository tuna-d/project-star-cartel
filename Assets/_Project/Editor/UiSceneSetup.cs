using System.IO;
using System.Linq;
using StarCartel.Presentation;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace StarCartel.EditorTools
{
    /// <summary>What the scene builders share: the UI scene every scene starts from, and the scenes in the build.</summary>
    public static class UiSceneSetup
    {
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

        /// <summary>Puts the Splash, MainMenu and Game scenes that exist in the build, Splash first so the game opens on it.</summary>
        public static void UpdateBuildScenes()
        {
            EditorBuildSettings.scenes = new[] { SplashSceneBuilder.ScenePath, MainMenuSceneBuilder.ScenePath, GameSceneBuilder.ScenePath }
                .Where(File.Exists)
                .Select(path => new EditorBuildSettingsScene(path, true))
                .ToArray();
        }
    }
}
