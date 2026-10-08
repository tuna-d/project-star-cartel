using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace StarCartel.EditorTools
{
    /// <summary>
    /// Builds the hot-seat game for the web: Star Cartel → Build Web. It rebuilds the MainMenu and Game scenes from
    /// their builders first, so the build always matches the code and the Game scene's developer settings are at their
    /// defaults, puts both in the build (MainMenu first) and builds to <see cref="OutputPath"/>. A release build leaves the
    /// developer tools out (see <see cref="Presentation.DeveloperTools"/>); a development build keeps them.
    /// <para>
    /// From the command line, with the Editor closed:
    /// <c>Unity.exe -batchmode -quit -projectPath . -buildTarget WebGL -executeMethod StarCartel.EditorTools.WebBuild.BuildFromCommandLine</c>
    /// (add <c>-development</c> for a development build).
    /// </para>
    /// </summary>
    public static class WebBuild
    {
        private const string OutputPath = "Builds/Web";

        [MenuItem("Star Cartel/Build Web", priority = 42)]
        public static void BuildRelease() => BuildFromMenu(development: false);

        [MenuItem("Star Cartel/Build Web (Development)", priority = 43)]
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

        /// <summary>Rebuilds the scenes, applies the web player settings and builds; false with the errors logged if it fails.</summary>
        public static bool Build(bool development)
        {
            GameSceneBuilder.Build();
            MainMenuSceneBuilder.Build();
            ApplyPlayerSettings();

            Directory.CreateDirectory(OutputPath);
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { MainMenuSceneBuilder.ScenePath, GameSceneBuilder.ScenePath },
                locationPathName = OutputPath,
                target = BuildTarget.WebGL,
                targetGroup = BuildTargetGroup.WebGL,
                options = development ? BuildOptions.Development : BuildOptions.None,
            });

            var summary = report.summary;
            if (summary.result != BuildResult.Succeeded)
            {
                Debug.LogError($"[Star Cartel] Web build {summary.result} with {summary.totalErrors} error(s).");
                return false;
            }
            Debug.Log($"[Star Cartel] {(development ? "Development" : "Release")} Web build {ReleaseVersion.Current} saved to {OutputPath} " +
                      $"({summary.totalSize / (1024 * 1024)} MB).");
            return true;
        }

        /// <summary>Uses Unity's default web template and Gzip with a loader decompression fallback.</summary>
        private static void ApplyPlayerSettings()
        {
            PlayerSettings.bundleVersion = ReleaseVersion.Current;
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = true;
            PlayerSettings.WebGL.template = "APPLICATION:Default";
            AssetDatabase.SaveAssets();
        }
    }
}
