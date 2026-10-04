using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace StarCartel.EditorTools
{
    /// <summary>
    /// Builds the hot-seat game for Windows: Star Cartel → Build Windows. It rebuilds the MainMenu and Game scenes from
    /// their builders first, so the build always matches the code and the Game scene's developer settings are at their
    /// defaults, puts both in the build (MainMenu first) and builds to <see cref="OutputPath"/>. A release build leaves the
    /// developer tools out (see <see cref="Presentation.DeveloperTools"/>); a development build keeps them.
    /// <para>
    /// From the command line, with the Editor closed:
    /// <c>Unity.exe -batchmode -quit -projectPath . -executeMethod StarCartel.EditorTools.WindowsBuild.BuildFromCommandLine</c>
    /// (add <c>-development</c> for a development build).
    /// </para>
    /// </summary>
    public static class WindowsBuild
    {
        private const string Version = "0.4.1";
        private const string OutputFolder = "Builds/Windows";
        private const string OutputPath = OutputFolder + "/StarCartel.exe";

        [MenuItem("Star Cartel/Build Windows", priority = 40)]
        public static void BuildRelease() => BuildFromMenu(development: false);

        [MenuItem("Star Cartel/Build Windows (Development)", priority = 41)]
        public static void BuildDevelopment() => BuildFromMenu(development: true);

        public static void BuildFromCommandLine()
        {
            var development = Array.IndexOf(Environment.GetCommandLineArgs(), "-development") >= 0;
            EditorApplication.Exit(Build(development) ? 0 : 1);
        }

        private static void BuildFromMenu(bool development)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (Build(development)) EditorUtility.RevealInFinder(OutputPath);
        }

        /// <summary>Rebuilds the scenes, applies the Windows player settings and builds; false with the errors logged if it fails.</summary>
        public static bool Build(bool development)
        {
            GameSceneBuilder.Build();
            MainMenuSceneBuilder.Build();
            ApplyPlayerSettings();

            Directory.CreateDirectory(OutputFolder);
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = EditorBuildSettingsScene.GetActiveSceneList(EditorBuildSettings.scenes),
                locationPathName = OutputPath,
                target = BuildTarget.StandaloneWindows64,
                targetGroup = BuildTargetGroup.Standalone,
                options = development ? BuildOptions.Development : BuildOptions.None,
            });

            var summary = report.summary;
            if (summary.result != BuildResult.Succeeded)
            {
                Debug.LogError($"[Star Cartel] Windows build {summary.result} with {summary.totalErrors} error(s).");
                return false;
            }
            Debug.Log($"[Star Cartel] {(development ? "Development" : "Release")} Windows build {Version} saved to {OutputPath} " +
                      $"({summary.totalSize / (1024 * 1024)} MB).");
            return true;
        }

        /// <summary>
        /// Opens full screen at the display's resolution, in a window that can be resized after Alt+Enter, since the layout
        /// is drawn for 16:9 from a 1920×1080 reference in both (ADR-0002).
        /// </summary>
        private static void ApplyPlayerSettings()
        {
            PlayerSettings.bundleVersion = Version;
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.defaultIsNativeResolution = true;
            PlayerSettings.defaultScreenWidth = 1920;
            PlayerSettings.defaultScreenHeight = 1080;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.allowFullscreenSwitch = true;
            AssetDatabase.SaveAssets();
        }
    }
}
