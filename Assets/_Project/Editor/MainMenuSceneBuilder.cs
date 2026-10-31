using System;
using StarCartel.Interaction;
using StarCartel.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace StarCartel.EditorTools
{
    /// <summary>
    /// Builds the MainMenu scene: Star Cartel → Build Main Menu Scene. The menu itself is built in code by its
    /// <see cref="MainMenuScreen"/>, which also draws the cards of How to Play with the card prefab and visuals built by
    /// Star Cartel → Cards; re-running overwrites the scene. Also puts MainMenu and Game in the build, MainMenu first.
    /// </summary>
    public static class MainMenuSceneBuilder
    {
        public const string ScenePath = "Assets/_Project/Scenes/MainMenu.unity";

        [MenuItem("Star Cartel/Build Main Menu Scene", priority = 21)]
        public static void Build()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            FontAssetSetup.CreateAll();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var canvas = UiSceneSetup.CreateUiScene();
            var root = Ui.Stretch(Ui.Rect("Menu", canvas.transform));

            var menu = canvas.AddComponent<MainMenuScreen>();
            var m = new SerializedObject(menu);
            m.FindProperty("headingFont").objectReferenceValue = CardPrefabBuilder.Font("Orbitron-ExtraBold");
            m.FindProperty("bodyFont").objectReferenceValue = CardPrefabBuilder.Font("Rajdhani-Medium");
            m.FindProperty("boldFont").objectReferenceValue = CardPrefabBuilder.Font("Rajdhani-Bold");
            m.FindProperty("roundedSprite").objectReferenceValue = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            m.FindProperty("titleFont").objectReferenceValue = CardPrefabBuilder.Font("Audiowide-Regular");
            m.FindProperty("subtitleFont").objectReferenceValue = CardPrefabBuilder.Font("TitilliumWeb-Regular");
            MenuArt.Assign(m.FindProperty("keyArt"));
            m.FindProperty("emblem").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Sprite>(BrandAssets.EclipsePath);
            m.FindProperty("wordmarkShader").objectReferenceValue = Shader.Find("TextMeshPro/Distance Field");
            PlaceholderArt.EnsureAll();
            m.FindProperty("glowSprite").objectReferenceValue = PlaceholderArt.Load(PlaceholderArt.PaymentSpark);
            var ships = m.FindProperty("shipSprites");
            var shipKinds = (ShipKind[])Enum.GetValues(typeof(ShipKind));
            if (shipKinds.Length != ShipSpecs.Count) throw new InvalidOperationException("ShipSpecs has to have one row per ShipKind.");
            ships.arraySize = shipKinds.Length;
            for (var i = 0; i < shipKinds.Length; i++)
            {
                var ship = PlaceholderArt.Load($"{PlaceholderArt.Folder}/{ShipSpecs.ImageName(shipKinds[i])}.png");
                if (ship == null || ship.name != ShipSpecs.ImageName(shipKinds[i]))
                    throw new InvalidOperationException($"The sprite for {shipKinds[i]} is missing or misnamed.");
                ships.GetArrayElementAtIndex(i).objectReferenceValue = ship;
            }
            m.FindProperty("cardPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<CardView>(CardPrefabBuilder.CardPath);
            m.FindProperty("library").objectReferenceValue = AssetDatabase.LoadAssetAtPath<CardVisualLibrary>(CardVisualGenerator.LibraryPath);
            m.FindProperty("root").objectReferenceValue = root;
            m.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene, ScenePath);
            UiSceneSetup.UpdateBuildScenes();
            Debug.Log($"[Star Cartel] Main menu scene saved to {ScenePath}; enter Play mode on it to start from the menu.");
        }
    }
}
