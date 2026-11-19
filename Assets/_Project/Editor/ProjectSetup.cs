using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarCartel.EditorTools
{
    /// <summary>
    /// Faz 0 proje ayarlarini tek tikla uygular: Unity menusu -> Star Cartel -> Proje Ayarlarini Uygula.
    /// Tekrar calistirmak guvenlidir (idempotent).
    /// </summary>
    public static class ProjectSetup
    {
        // DIKKAT: Android paket adi Play Store'a ilk yuklemeden sonra DEGISTIRILEMEZ.
        // Oyunun final adi belli olunca, magazaya yuklemeden once guncelle.
        private const string AndroidPackageName = "com.tunad.starcartel";
        private const string CompanyName = "Tunahan Demirel";
        private const string ProductName = "Star Cartel";

        private const string OldScenePath = "Assets/Scenes/SampleScene.unity";
        private const string GameScenePath = "Assets/_Project/Scenes/Game.unity";

        /// <summary>Turns off Unity's own splash screen on every platform: the game opens on its own Splash scene instead.</summary>
        public static void HideUnitySplash() => PlayerSettings.SplashScreen.show = false;

        /// <summary>Lists the Windows player's graphics APIs explicitly, Direct3D11 first and Direct3D12 second, so a fresh checkout gets the same list.</summary>
        public static void ApplyWindowsGraphicsApis()
        {
            const BuildTarget target = BuildTarget.StandaloneWindows64;
            PlayerSettings.SetUseDefaultGraphicsAPIs(target, false);
            PlayerSettings.SetGraphicsAPIs(target, new[] { GraphicsDeviceType.Direct3D11, GraphicsDeviceType.Direct3D12 });
        }

        [MenuItem("Star Cartel/Proje Ayarlarini Uygula")]
        public static void Apply()
        {
            // Genel
            PlayerSettings.companyName = CompanyName;
            PlayerSettings.productName = ProductName;
            // The menus are drawn for a landscape screen. The game screen locks a phone to portrait and a tablet to landscape at run time
            // (DeviceLayout), so nothing here may auto-rotate: it would fight the lock.
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = false;
            PlayerSettings.allowedAutorotateToLandscapeRight = false;

            // Windows (Standalone): gelistirmede hizli build icin Mono
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Standalone, AndroidPackageName);
            ApplyWindowsGraphicsApis();

            // Android: Google Play icin IL2CPP + ARM64 zorunlu
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, AndroidPackageName);
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;

            // Versiyon kontrolu dostu editor ayarlari
            EditorSettings.serializationMode = SerializationMode.ForceText;
            VersionControlSettings.mode = "Visible Meta Files";

            // SampleScene -> _Project/Scenes/Game.unity (GUID korunur)
            if (File.Exists(OldScenePath) && !File.Exists(GameScenePath))
            {
                string error = AssetDatabase.MoveAsset(OldScenePath, GameScenePath);
                if (!string.IsNullOrEmpty(error)) Debug.LogWarning("[Star Cartel] Sahne tasinamadi: " + error);
            }
            if (AssetDatabase.IsValidFolder("Assets/Scenes") &&
                AssetDatabase.FindAssets(string.Empty, new[] { "Assets/Scenes" }).Length == 0)
            {
                AssetDatabase.DeleteAsset("Assets/Scenes");
            }

            UiSceneSetup.UpdateBuildScenes();
            BrandAssets.ApplyAppIcons();
            HideUnitySplash();

            AssetDatabase.SaveAssets();
            Debug.Log("[Star Cartel] Proje ayarlari uygulandi: " + ProductName + " / " + AndroidPackageName +
                      " / Android IL2CPP+ARM64 / Windows Mono / Portrait / MainMenu ve Game sahneleri build listesinde.");
        }
    }
}
