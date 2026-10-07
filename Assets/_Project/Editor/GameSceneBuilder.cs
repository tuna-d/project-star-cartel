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
    /// Builds the Game scene (uGUI, 1920×1080 reference, ADR-0002): Star Cartel → Build Game Scene. Re-running overwrites
    /// the scene, so change the layout here rather than in the scene; the developer settings on its GameScreen return to their defaults.
    /// </summary>
    public static class GameSceneBuilder
    {
        public const string ScenePath = "Assets/_Project/Scenes/Game.unity";

        private const float Margin = 24f;
        private const float VaultWidth = 180f;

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

            Ui.Stretch(Ui.Panel("Background", canvas, CardPalette.Background).rectTransform);

            var opponents = TopStretch(Ui.Rect("Opponents", canvas), Margin, 16f, Margin, 210f);

            var middle = TopStretch(Ui.Panel("Middle", canvas, CardPalette.Surface, rounded).rectTransform, Margin, 238f, Margin, 96f);
            // The status bar keeps the turn controls; the piles have their own row below it.
            var pause = PauseButton(middle, rounded);
            // The turn title and the plays pips share the top row; the title shrinks for a long name and the pips follow
            // it. The prompt has the row below to itself.
            var turn = Ui.Text("Turn", middle, heading, 28f, CardPalette.Accent, TextAlignmentOptions.Left);
            turn.fontStyle = FontStyles.UpperCase;
            turn.enableAutoSizing = true;
            turn.fontSizeMin = 16f;
            turn.fontSizeMax = 28f;
            turn.overflowMode = TextOverflowModes.Ellipsis;
            Ui.Place(turn.rectTransform, 88f, 12f, 602f, 40f);
            var plays = Ui.Rect("Plays", turn.rectTransform);
            plays.anchorMin = plays.anchorMax = new Vector2(1f, 0.5f);
            plays.pivot = new Vector2(0f, 0.5f);
            plays.anchoredPosition = new Vector2(12f, 0f);
            plays.sizeDelta = new Vector2(66f, 18f);
            var prompt = Ui.Text("Prompt", middle, body, 22f, CardPalette.Text, TextAlignmentOptions.Left);
            prompt.enableAutoSizing = true;
            prompt.fontSizeMin = 16f;
            prompt.fontSizeMax = 22f;
            prompt.overflowMode = TextOverflowModes.Ellipsis;
            TopStretch(prompt.rectTransform, 88f, 54f, 300f, 30f);
            var rejection = Ui.Text("Rejection", middle, bold, 18f, CardPalette.Action, TextAlignmentOptions.Right);
            TopStretch(rejection.rectTransform, 1000f, 56f, 300f, 30f);
            var endTurn = EndTurnButton(middle, heading, rounded);

            // The piles have a left column so the discard fan can extend below the Move Log without covering the Table.
            var piles = Ui.Rect("Piles", canvas);
            piles.anchorMin = piles.anchorMax = piles.pivot = new Vector2(0f, 1f);
            piles.anchoredPosition = new Vector2(Margin, -346f);
            piles.sizeDelta = new Vector2(400f, 312f);
            var drawLabel = Ui.Text("Draw count", piles, body, 20f, CardPalette.TextMuted, TextAlignmentOptions.Center);
            Ui.Place(drawLabel.rectTransform, 0f, 0f, 110f, 28f);
            var drawPile = Ui.Place(Ui.Rect("Draw pile", piles), 23f, 32f, 64f, 90f);
            var discardLabel = Ui.Text("Discard label", piles, body, 20f, CardPalette.TextMuted, TextAlignmentOptions.Center, "DISCARD");
            Ui.Place(discardLabel.rectTransform, 110f, 0f, 280f, 28f);
            var discardPile = Ui.Place(Ui.Rect("Discard pile", piles), 110f, 32f, 280f, 280f);
            var moveLog = BuildMoveLog(canvas, body, bold, rounded);

            // The Vault is one narrow stack down the right edge, beside the Table and the hand, which get the rest of the width.
            var table = TopStretch(Ui.Rect("Table", canvas), 440f, 486f, Margin + VaultWidth + 16f, 264f);
            var vault = Ui.Rect("Vault", canvas);
            vault.anchorMin = new Vector2(1f, 0f);
            vault.anchorMax = vault.pivot = new Vector2(1f, 1f);
            vault.offsetMin = new Vector2(-Margin - VaultWidth, 12f);
            vault.offsetMax = new Vector2(-Margin, -346f);

            var hand = Ui.Rect("Hand", canvas);
            hand.anchorMin = new Vector2(0f, 0f);
            hand.anchorMax = new Vector2(1f, 0f);
            hand.pivot = new Vector2(0.5f, 0f);
            // Tall enough for a full-size card under the hand's label (36 + 280), which ends just above the Table.
            hand.offsetMin = new Vector2(Margin, 6f);
            hand.offsetMax = new Vector2(-Margin - VaultWidth - 16f, 6f + 316f);

            // Over everything else: the play menu and bars, the cards flying while events play, the zoomed card, then
            // the Handoff Screen, and over all of them the pause menu. None of them catches clicks itself.
            var overlay = Ui.Stretch(Ui.Rect("Overlay", canvas));
            var flights = Ui.Stretch(Ui.Rect("Flights", canvas));
            var zoom = Ui.Stretch(Ui.Rect("Zoom", canvas)).gameObject.AddComponent<CardZoom>();
            var handoff = Ui.Stretch(Ui.Rect("Handoff", canvas));
            var pauseArea = Ui.Stretch(Ui.Rect("Pause", canvas));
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
            r.FindProperty("opponentsArea").objectReferenceValue = opponents;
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

            var screen = new GameObject("GameScreen", typeof(GameScreen)).GetComponent<GameScreen>();
            var s = new SerializedObject(screen);
            s.FindProperty("screenRenderer").objectReferenceValue = renderer;
            s.FindProperty("eventPlayer").objectReferenceValue = player;
            s.FindProperty("endTurnButton").objectReferenceValue = endTurn;
            s.FindProperty("pauseButton").objectReferenceValue = pause;
            s.FindProperty("pauseScreen").objectReferenceValue = pauseScreen;
            s.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene, ScenePath);
            UiSceneSetup.UpdateBuildScenes();
            Debug.Log($"[Star Cartel] Game scene saved to {ScenePath}; enter Play mode to play.");
        }

        /// <summary>
        /// The scrollable Move Log beside the piles, with a header naming the speed-up key while events play.
        /// </summary>
        private static MoveLogView BuildMoveLog(Transform canvas, TMP_FontAsset body, TMP_FontAsset bold, Sprite rounded)
        {
            const float padding = 16f;
            var area = Ui.Rect("Move log", canvas);
            // From the screen's middle to just left of the Vault, beside the piles' left column.
            area.anchorMin = new Vector2(0.5f, 1f);
            area.anchorMax = area.pivot = new Vector2(1f, 1f);
            area.offsetMin = new Vector2(-10f, -346f - 128f);
            area.offsetMax = new Vector2(-Margin - VaultWidth - 16f - 24f, -346f);

            var background = Ui.Panel("Background", area, CardPalette.Surface, rounded);
            background.raycastTarget = true;
            Ui.Stretch(background.rectTransform);

            var title = Ui.Text("Title", area, bold, 16f, CardPalette.TextMuted, TextAlignmentOptions.Left, "MOVE LOG");
            title.characterSpacing = 6f;
            TopStretch(title.rectTransform, padding, 8f, padding, 22f);
            var hint = Ui.Text("Hint", area, bold, 16f, CardPalette.Accent, TextAlignmentOptions.Right, "");
            hint.characterSpacing = 4f;
            TopStretch(hint.rectTransform, padding, 8f, padding, 22f);

            var viewportImage = Ui.Panel("Entries", area, Color.clear);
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
            m.ApplyModifiedPropertiesWithoutUndo();
            return view;
        }

        private static Button EndTurnButton(RectTransform parent, TMP_FontAsset font, Sprite rounded)
        {
            var image = Ui.Panel("EndTurn", parent, CardPalette.Accent, rounded);
            image.raycastTarget = true;
            var rect = image.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1f, 0.5f);
            rect.anchoredPosition = new Vector2(-24f, 0f);
            rect.sizeDelta = new Vector2(240f, 64f);
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;

            var label = Ui.Text("Label", rect, font, 24f, CardPalette.Background, TextAlignmentOptions.Center, "END TURN");
            Ui.Stretch(label.rectTransform);
            return button;
        }

        /// <summary>A square button with the pause sign, two bars, at the left of the middle panel.</summary>
        private static Button PauseButton(RectTransform parent, Sprite rounded)
        {
            var image = Ui.Panel("Pause", parent, CardPalette.SurfaceRaised, rounded);
            image.raycastTarget = true;
            Ui.Place(image.rectTransform, 24f, 24f, 48f, 48f);
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            foreach (var x in new[] { 15f, 27f })
                Ui.Place(Ui.Panel("Bar", image.transform, CardPalette.Text).rectTransform, x, 14f, 6f, 20f);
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
