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
    /// Builds the CardPreview scene, which lays out every card kind for visual review in Play mode:
    /// Star Cartel → Cards → Build Card Preview Scene. Runs the card visual generator and rebuilds the card prefabs first.
    /// </summary>
    public static class CardPreviewSceneBuilder
    {
        public const string ScenePath = "Assets/_Project/Scenes/CardPreview.unity";

        [MenuItem("Star Cartel/Cards/Build Card Preview Scene", priority = 2)]
        public static void Build()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            CardVisualGenerator.Generate(CardVisualGenerator.VisualsFolder, CardVisualGenerator.LibraryPath, CardVisualGenerator.IconFolder);
            CardPrefabBuilder.BuildAll();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            // Loaded only now: the new scene unloads the assets nothing open holds, so a library kept from before it
            // would be saved as a missing reference and every card would show without its icon.
            var library = AssetDatabase.LoadAssetAtPath<CardVisualLibrary>(CardVisualGenerator.LibraryPath);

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

            var scroll = FullScreen(new GameObject("Scroll", typeof(RectTransform), typeof(Image), typeof(ScrollRect)), canvasObject.transform);
            scroll.GetComponent<Image>().color = CardPalette.Background;
            var viewport = FullScreen(new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D)), scroll);

            var content = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            var contentRect = (RectTransform)content.transform;
            contentRect.SetParent(viewport, false);
            contentRect.anchorMin = new Vector2(0f, 1f);
            contentRect.anchorMax = new Vector2(1f, 1f);
            contentRect.pivot = new Vector2(0.5f, 1f);
            contentRect.sizeDelta = Vector2.zero;
            var layout = content.GetComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(48, 48, 40, 64);
            layout.spacing = 20f;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            content.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var scrollRect = scroll.GetComponent<ScrollRect>();
            scrollRect.viewport = viewport;
            scrollRect.content = contentRect;
            scrollRect.horizontal = false;
            scrollRect.movementType = ScrollRect.MovementType.Clamped;
            scrollRect.scrollSensitivity = 60f;

            var board = canvasObject.AddComponent<CardPreviewBoard>();
            var serialized = new SerializedObject(board);
            serialized.FindProperty("library").objectReferenceValue = library;
            serialized.FindProperty("cardPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<CardView>(CardPrefabBuilder.CardPath);
            serialized.FindProperty("zoomedCardPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<CardView>(CardPrefabBuilder.ZoomedCardPath);
            serialized.FindProperty("content").objectReferenceValue = contentRect;
            serialized.FindProperty("headingFont").objectReferenceValue = CardPrefabBuilder.Font("Orbitron-ExtraBold");
            serialized.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log($"[Star Cartel] Card preview scene saved to {ScenePath}; enter Play mode to see every card.");
        }

        private static RectTransform FullScreen(GameObject go, Transform parent)
        {
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }
    }
}
