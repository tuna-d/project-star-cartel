using StarCartel.Interaction;
using StarCartel.Presentation;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace StarCartel.EditorTools
{
    /// <summary>
    /// Builds the Game scene (uGUI, landscape from a 1920×1080 reference and portrait from 720×1280 at run time, ADR-0002): Star Cartel → Build Game Scene. Re-running overwrites
    /// the scene, so change the layout here rather than in the scene; the developer settings on its GameScreen return to their defaults.
    /// </summary>
    public static class GameSceneBuilder
    {
        public const string ScenePath = "Assets/_Project/Scenes/Game.unity";

        [MenuItem("Star Cartel/Build Game Scene", priority = 20)]
        public static void Build()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            CardVisualGenerator.Generate(CardVisualGenerator.VisualsFolder, CardVisualGenerator.LibraryPath, CardVisualGenerator.IconFolder);
            CardPrefabBuilder.BuildAll();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            // Loaded only now: the new scene unloads the assets nothing open holds, so a library kept from before it
            // would be saved as a missing reference and every card would show without its icon.
            var library = AssetDatabase.LoadAssetAtPath<CardVisualLibrary>(CardVisualGenerator.LibraryPath);

            var canvasObject = UiSceneSetup.CreateUiScene();
            var canvas = canvasObject.transform;

            var rounded = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            var heading = CardPrefabBuilder.Font("Orbitron-ExtraBold");
            var body = CardPrefabBuilder.Font("Rajdhani-Medium");
            var bold = CardPrefabBuilder.Font("Rajdhani-Bold");

            var style = new UiStyle(heading, body, bold, rounded);
            var space = Ui.Panel("Background", canvas, Tokens.Colors.Background);
            PlaceholderArt.EnsureAll();
            var horizon = new SerializedObject(space.gameObject.AddComponent<PlanetHorizon>());
            horizon.FindProperty("spaceSprite").objectReferenceValue = PlaceholderArt.Load(PlaceholderArt.SpaceBackground);
            horizon.FindProperty("starsTexture").objectReferenceValue = PlaceholderArt.LoadTexture(PlaceholderArt.Stars);
            horizon.FindProperty("rimSprite").objectReferenceValue = PlaceholderArt.Load(PlaceholderArt.PlanetRim);
            horizon.ApplyModifiedPropertiesWithoutUndo();
            Ui.Stretch(space.rectTransform);
            // Everything a player touches lies in the safe area, which the device layout sizes to the notch-free part of the screen.
            var safe = Ui.Stretch(Ui.Rect("Safe", canvas));

            // The builder creates the areas and GameAreas places them (the single source of the layout numbers); the rects
            // here only hold their content.
            var opponents = Ui.Rect("Opponents", safe);

            var middle = Ui.Rect("HUD", safe);
            // The status bar keeps the turn controls; the piles have their own row below it.
            var pause = PauseButton(style, middle);
            // The turn title and the plays pips share the top row; the title shrinks for a long name and the pips follow
            // it. The prompt has the row below to itself.
            var turn = style.Heading("Turn", middle, "", Tokens.Type.Lead);
            turn.fontStyle = FontStyles.UpperCase;
            turn.enableAutoSizing = true;
            turn.fontSizeMin = Tokens.Type.Caption;
            turn.fontSizeMax = Tokens.Type.Lead;
            turn.overflowMode = TextOverflowModes.Ellipsis;
            var plays = Ui.Rect("Plays", turn.rectTransform);
            plays.anchorMin = plays.anchorMax = new Vector2(1f, 0.5f);
            plays.pivot = new Vector2(0f, 0.5f);
            plays.anchoredPosition = new Vector2(12f, 0f);
            plays.sizeDelta = new Vector2(66f, 18f);
            var prompt = style.Body("Prompt", middle, "", Tokens.Type.Label);
            prompt.enableAutoSizing = true;
            prompt.fontSizeMin = Tokens.Type.Caption;
            prompt.fontSizeMax = Tokens.Type.Label;
            prompt.overflowMode = TextOverflowModes.Ellipsis;
            var rejection = Ui.Text("Rejection", middle, bold, Tokens.Type.Caption, CardPalette.Action, TextAlignmentOptions.Right);
            var progress = Ui.Rect("Complete Systems", middle);
            Ui.Place(progress, 72f, 96f, 156f, 34f);
            for (var i = 0; i < 3; i++)
            {
                // The HUD stars share the Orbit Rail's Complete System star.
                var star = Art("Star", progress, PlaceholderArt.NodeStar);
                Ui.Place(star.rectTransform, i * 44f, 0f, 40f, 34f);
            }
            var endTurn = EndTurnButton(style, safe);

            // The layout places the portal and discard moon on either side of the Orbit Rail or above the rim.
            var piles = Ui.Rect("Piles", safe);
            var drawLabel = style.Body("Draw count", piles, "", Tokens.Type.Label, TextAlignmentOptions.Center, Tokens.Colors.TextMuted);
            var drawPile = Ui.Rect("Draw pile", piles);
            var discardLabel = style.Body("Discard label", piles, "DISCARD", Tokens.Type.Label, TextAlignmentOptions.Center, Tokens.Colors.TextMuted);
            var discardPile = Ui.Rect("Discard pile", piles);
            var moveLog = BuildMoveLog(style, safe, body, bold);

            var table = Ui.Rect("Table", safe);
            var vault = Ui.Rect("Vault", safe);
            var hand = Ui.Rect("Hand", safe);
            moveLog.transform.SetAsLastSibling();

            // Over everything else: the play menu and bars, the cards flying while events play, the zoomed card, then
            // the Handoff Screen, and over all of them the pause menu. None of them catches clicks itself.
            // The Comm Pods open into drawers here, over the screen's middle and under the overlay.
            var commPodDrawers = Ui.Stretch(Ui.Rect("CommPod drawers", safe));
            var overlay = Ui.Stretch(Ui.Rect("Overlay", safe));
            var flights = Ui.Stretch(Ui.Rect("Flights", canvas));
            var zoom = Ui.Stretch(Ui.Rect("Zoom", canvas)).gameObject.AddComponent<CardZoom>();
            // The Handoff Screen and the pause menu lie in a safe area of their own, above the zoom; their backdrops reach over the notch.
            var overlaySafe = Ui.Stretch(Ui.Rect("Overlay safe", canvas));
            var handoff = Ui.Stretch(Ui.Rect("Handoff", overlaySafe));
            var pauseArea = Ui.Stretch(Ui.Rect("Pause", overlaySafe));
            var z = new SerializedObject(zoom);
            z.FindProperty("zoomedCardPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<CardView>(CardPrefabBuilder.ZoomedCardPath);
            z.FindProperty("library").objectReferenceValue = library;
            z.FindProperty("headingFont").objectReferenceValue = heading;
            z.FindProperty("roundedSprite").objectReferenceValue = rounded;
            z.ApplyModifiedPropertiesWithoutUndo();

            var renderer = canvasObject.AddComponent<ScreenRenderer>();
            var r = new SerializedObject(renderer);
            r.FindProperty("cardPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<CardView>(CardPrefabBuilder.CardPath);
            r.FindProperty("library").objectReferenceValue = library;
            r.FindProperty("headingFont").objectReferenceValue = heading;
            r.FindProperty("bodyFont").objectReferenceValue = body;
            r.FindProperty("boldFont").objectReferenceValue = bold;
            r.FindProperty("roundedSprite").objectReferenceValue = rounded;
            r.FindProperty("orbitRingSprite").objectReferenceValue = PlaceholderArt.Load(PlaceholderArt.OrbitRing);
            r.FindProperty("planetDotSprite").objectReferenceValue = PlaceholderArt.Load(PlaceholderArt.PlanetDot);
            r.FindProperty("planetRingSprite").objectReferenceValue = PlaceholderArt.Load(PlaceholderArt.PlanetRing);
            r.FindProperty("nodeStarSprite").objectReferenceValue = PlaceholderArt.Load(PlaceholderArt.NodeStar);
            r.FindProperty("addOnMarkSprite").objectReferenceValue = PlaceholderArt.Load(PlaceholderArt.AddOnMark);
            r.FindProperty("commPodSprite").objectReferenceValue = PlaceholderArt.Load(PlaceholderArt.CommPod);
            r.FindProperty("portalSprite").objectReferenceValue = PlaceholderArt.Load(PlaceholderArt.Portal);
            r.FindProperty("moonSprite").objectReferenceValue = PlaceholderArt.Load(PlaceholderArt.Moon);
            r.FindProperty("vaultBubbleSprite").objectReferenceValue = PlaceholderArt.Load(PlaceholderArt.VaultCrystal);
            r.FindProperty("paymentSparkSprite").objectReferenceValue = PlaceholderArt.Load(PlaceholderArt.PaymentSpark);
            r.FindProperty("commPodsArea").objectReferenceValue = opponents;
            r.FindProperty("commPodDrawersArea").objectReferenceValue = commPodDrawers;
            r.FindProperty("tableArea").objectReferenceValue = table;
            r.FindProperty("vaultArea").objectReferenceValue = vault;
            r.FindProperty("handArea").objectReferenceValue = hand;
            r.FindProperty("turnText").objectReferenceValue = turn;
            r.FindProperty("playsArea").objectReferenceValue = plays;
            r.FindProperty("drawPileArea").objectReferenceValue = drawPile;
            r.FindProperty("discardPileArea").objectReferenceValue = discardPile;
            r.FindProperty("drawPileText").objectReferenceValue = drawLabel;
            r.FindProperty("moveLogView").objectReferenceValue = moveLog;
            r.FindProperty("promptText").objectReferenceValue = prompt;
            r.FindProperty("rejectionText").objectReferenceValue = rejection;
            r.FindProperty("endTurnButton").objectReferenceValue = endTurn;
            r.FindProperty("overlayArea").objectReferenceValue = overlay;
            r.FindProperty("zoom").objectReferenceValue = zoom;
            r.FindProperty("handoffArea").objectReferenceValue = handoff;
            r.ApplyModifiedPropertiesWithoutUndo();

            var player = canvasObject.AddComponent<EventPlayer>();
            var p = new SerializedObject(player);
            p.FindProperty("screenRenderer").objectReferenceValue = renderer;
            p.FindProperty("moveLog").objectReferenceValue = moveLog;
            p.FindProperty("flightLayer").objectReferenceValue = flights;
            p.ApplyModifiedPropertiesWithoutUndo();

            var pauseScreen = canvasObject.AddComponent<PauseScreen>();
            var ps = new SerializedObject(pauseScreen);
            ps.FindProperty("headingFont").objectReferenceValue = heading;
            ps.FindProperty("bodyFont").objectReferenceValue = body;
            ps.FindProperty("boldFont").objectReferenceValue = bold;
            ps.FindProperty("roundedSprite").objectReferenceValue = rounded;
            ps.FindProperty("cardPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<CardView>(CardPrefabBuilder.CardPath);
            ps.FindProperty("library").objectReferenceValue = library;
            ps.FindProperty("area").objectReferenceValue = pauseArea;
            ps.ApplyModifiedPropertiesWithoutUndo();

            var gameAreas = canvasObject.AddComponent<GameAreas>();
            var a = new SerializedObject(gameAreas);
            a.FindProperty("opponents").objectReferenceValue = opponents;
            a.FindProperty("middle").objectReferenceValue = middle;
            a.FindProperty("pause").objectReferenceValue = pause.transform;
            a.FindProperty("turn").objectReferenceValue = turn.rectTransform;
            a.FindProperty("prompt").objectReferenceValue = prompt.rectTransform;
            a.FindProperty("rejection").objectReferenceValue = rejection.rectTransform;
            a.FindProperty("endTurn").objectReferenceValue = endTurn.transform;
            a.FindProperty("piles").objectReferenceValue = piles;
            a.FindProperty("drawLabel").objectReferenceValue = drawLabel.rectTransform;
            a.FindProperty("drawPile").objectReferenceValue = drawPile;
            a.FindProperty("discardLabel").objectReferenceValue = discardLabel.rectTransform;
            a.FindProperty("discardPile").objectReferenceValue = discardPile;
            a.FindProperty("moveLog").objectReferenceValue = moveLog.transform;
            a.FindProperty("table").objectReferenceValue = table;
            a.FindProperty("vault").objectReferenceValue = vault;
            a.FindProperty("hand").objectReferenceValue = hand;
            a.ApplyModifiedPropertiesWithoutUndo();

            // The scene is saved in the landscape layout; the device layout puts the areas where the device wants them when the game starts.
            var deviceLayout = canvasObject.AddComponent<DeviceLayout>();
            var d = new SerializedObject(deviceLayout);
            d.FindProperty("safeArea").objectReferenceValue = safe;
            d.FindProperty("overlaySafeArea").objectReferenceValue = overlaySafe;
            d.FindProperty("scaler").objectReferenceValue = canvasObject.GetComponent<CanvasScaler>();
            d.FindProperty("areas").objectReferenceValue = gameAreas;
            d.ApplyModifiedPropertiesWithoutUndo();
            gameAreas.Apply(ScreenLayout.Landscape);

            var screen = new GameObject("GameScreen", typeof(GameScreen)).GetComponent<GameScreen>();
            var s = new SerializedObject(screen);
            s.FindProperty("screenRenderer").objectReferenceValue = renderer;
            s.FindProperty("eventPlayer").objectReferenceValue = player;
            s.FindProperty("endTurnButton").objectReferenceValue = endTurn;
            s.FindProperty("pauseButton").objectReferenceValue = pause;
            s.FindProperty("pauseScreen").objectReferenceValue = pauseScreen;
            s.FindProperty("deviceLayout").objectReferenceValue = deviceLayout;
            s.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene, ScenePath);
            UiSceneSetup.UpdateBuildScenes();
            Debug.Log($"[Star Cartel] Game scene saved to {ScenePath}; enter Play mode to play.");
        }

        /// <summary>
        /// The scrollable Move Log beside the piles, with a header naming the speed-up key while events play.
        /// </summary>
        private static MoveLogView BuildMoveLog(UiStyle style, Transform canvas, TMP_FontAsset body, TMP_FontAsset bold)
        {
            const float padding = Tokens.Space.L;
            var area = Ui.Rect("Move log", canvas);

            var bubble = Ui.Button("Move Log pill", area, bold, Tokens.Type.Caption, "LOG",
                Tokens.Colors.SurfaceRaised, Tokens.Colors.Accent, style.RoundedSprite, null);
            Ui.Stretch((RectTransform)bubble.transform);
            Ui.Place(bubble.GetComponentInChildren<TMP_Text>().rectTransform, 34f, 0f, 44f, 42f);
            for (var i = 0; i < 3; i++)
            {
                var dot = Ui.Panel("List dot", bubble.transform, Tokens.Colors.Accent, style.RoundedSprite);
                Ui.Place(dot.rectTransform, 12f, 12f + i * 7f, 3f, 3f);
                var line = Ui.Panel("List line", bubble.transform, Tokens.Colors.Accent, style.RoundedSprite);
                Ui.Place(line.rectTransform, 19f, 12f + i * 7f, 10f, 3f);
            }
            var background = style.Panel("Drawer", area, catchesClicks: true);
            var drawer = background.rectTransform;
            drawer.gameObject.AddComponent<CanvasGroup>();
            Ui.Place(drawer, 72f, 0f, 540f, 300f);
            var newest = Ui.Text("Newest move", bubble.transform, body, Tokens.Type.Caption, Tokens.Colors.Text,
                TextAlignmentOptions.Left, "No moves yet");
            Ui.Stretch(newest.rectTransform, 86f, 0f, 40f, 0f);
            var unread = Ui.Text("Unread", bubble.transform, bold, Tokens.Type.Caption, Tokens.Colors.Accent,
                TextAlignmentOptions.Center, "");
            unread.rectTransform.anchorMin = unread.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            unread.rectTransform.pivot = new Vector2(1f, 0.5f);
            unread.rectTransform.anchoredPosition = new Vector2(-8f, 0f);
            unread.rectTransform.sizeDelta = new Vector2(28f, 32f);
            var title = style.SectionLabel("Title", drawer, "MOVE LOG");
            TopStretch(title.rectTransform, padding, 8f, padding, 22f);
            var hint = Ui.Text("Hint", drawer, bold, Tokens.Type.Caption, Tokens.Colors.Accent, TextAlignmentOptions.Right, "");
            hint.characterSpacing = 4f;
            TopStretch(hint.rectTransform, padding, 8f, padding, 22f);

            var viewportImage = Ui.Panel("Entries", drawer, Color.clear);
            viewportImage.raycastTarget = true;
            var viewport = Ui.Stretch(viewportImage.rectTransform, padding, 34f, padding, 4f);
            viewport.gameObject.AddComponent<RectMask2D>();
            var content = Ui.Rect("Content", viewport);
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = content.pivot = new Vector2(1f, 1f);
            content.sizeDelta = new Vector2(0f, 90f);
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 30f;

            var view = area.gameObject.AddComponent<MoveLogView>();
            var m = new SerializedObject(view);
            m.FindProperty("scroll").objectReferenceValue = scroll;
            m.FindProperty("hint").objectReferenceValue = hint;
            m.FindProperty("newestFont").objectReferenceValue = bold;
            m.FindProperty("olderFont").objectReferenceValue = body;
            m.FindProperty("bubble").objectReferenceValue = bubble;
            m.FindProperty("drawer").objectReferenceValue = drawer;
            m.FindProperty("newestEntry").objectReferenceValue = newest;
            m.FindProperty("unread").objectReferenceValue = unread;
            m.ApplyModifiedPropertiesWithoutUndo();
            drawer.gameObject.SetActive(false);
            unread.gameObject.SetActive(false);
            return view;
        }

        private static Button EndTurnButton(UiStyle style, RectTransform parent)
        {
            var button = Ui.Button("EndTurn", parent, style.HeadingFont, Tokens.Type.Caption, "END TURN",
                Color.white, Tokens.Colors.Text, null, null);
            ((Image)button.targetGraphic).type = Image.Type.Simple;
            var ring = Art("Warp ring", button.transform, PlaceholderArt.WarpRing);
            Ui.Stretch(ring.rectTransform);
            ring.transform.SetAsFirstSibling();
            ((Image)button.targetGraphic).color = Color.clear;
            button.targetGraphic = ring;
            button.name = "EndTurn";
            return button;
        }

        /// <summary>An untinted placeholder image from Art/Placeholders (see docs/art-list.md).</summary>
        private static Image Art(string name, Transform parent, string path)
        {
            var image = Ui.Panel(name, parent, Color.white, PlaceholderArt.Load(path));
            image.type = Image.Type.Simple;
            return image;
        }

        /// <summary>A square pause control beside the turn line.</summary>
        private static Button PauseButton(UiStyle style, RectTransform parent)
        {
            var button = style.IconButton(parent, "II", null);
            button.name = "Pause";
            return button;
        }

        private static RectTransform TopStretch(RectTransform rect, float left, float top, float right, float height)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.offsetMin = new Vector2(left, -top - height);
            rect.offsetMax = new Vector2(-right, -top);
            return rect;
        }
    }
}
