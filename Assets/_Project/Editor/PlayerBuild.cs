using System;
using System.IO;
using StarCartel.Interaction;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace StarCartel.EditorTools
{
    /// <summary>
    /// The build flow every platform's build command shares. It rebuilds the MainMenu and Game scenes from their builders
    /// first, so the build always matches the code and the Game scene's developer settings are at their defaults, puts
    /// the scenes the builders registered in the build (MainMenu first), applies the platform's player settings,
    /// applies the app icons and builds. A release build leaves the developer tools out (see <see cref="Presentation.DeveloperTools"/>); a
    /// development build keeps them.
    /// </summary>
    public sealed class PlayerBuild
    {
        private readonly string platformName;
        private readonly BuildTarget target;
        private readonly BuildTargetGroup targetGroup;
        private readonly string outputFolder;
        private readonly string locationPathName;
        private readonly string revealPath;
        private readonly Action applyPlayerSettings;
        private readonly Action<string> cleanOutput;

        /// <param name="platformName">The platform's name in the log, e.g. "Windows".</param>
        /// <param name="outputFolder">The folder the build goes in, created if missing.</param>
        /// <param name="locationPathName">What Unity builds to: the executable, or the folder itself for the web.</param>
        /// <param name="revealPath">The file shown in the file browser after a build from the menu.</param>
        /// <param name="applyPlayerSettings">Sets the platform's player settings; the shared release version is set here.</param>
        public PlayerBuild(string platformName, BuildTarget target, BuildTargetGroup targetGroup, string outputFolder,
                           string locationPathName, string revealPath, Action applyPlayerSettings, Action<string> cleanOutput = null)
        {
            this.platformName = platformName;
            this.target = target;
            this.targetGroup = targetGroup;
            this.outputFolder = outputFolder;
            this.locationPathName = locationPathName;
            this.revealPath = revealPath;
            this.applyPlayerSettings = applyPlayerSettings;
            this.cleanOutput = cleanOutput;
        }

        /// <summary>Builds with the Editor closed and exits with 0 on success; <c>-development</c> on the command line makes a development build.</summary>
        public void BuildFromCommandLine()
        {
            var development = Array.IndexOf(Environment.GetCommandLineArgs(), "-development") >= 0;
            EditorApplication.Exit(Build(development) ? 0 : 1);
        }

        public void BuildFromMenu(bool development)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (Build(development)) EditorUtility.RevealInFinder(revealPath);
        }

        /// <summary>Rebuilds the scenes, applies the player settings and builds; false with the errors logged if it fails.</summary>
        public bool Build(bool development)
        {
            GameSceneBuilder.Build();
            MainMenuSceneBuilder.Build();
            SplashSceneBuilder.Build();
            ProjectSetup.HideUnitySplash();
            BrandAssets.ApplyAppIcons(); // so the icons are in the player settings whatever the project setup last ran
            PlayerSettings.bundleVersion = ReleaseVersion.Current;
            applyPlayerSettings();
            AssetDatabase.SaveAssets();

            Directory.CreateDirectory(outputFolder);
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = EditorBuildSettingsScene.GetActiveSceneList(EditorBuildSettings.scenes),
                locationPathName = locationPathName,
                target = target,
                targetGroup = targetGroup,
                options = development ? BuildOptions.Development : BuildOptions.None,
            });

            var summary = report.summary;
            if (summary.result != BuildResult.Succeeded)
            {
                Debug.LogError($"[Star Cartel] {platformName} build {summary.result} with {summary.totalErrors} error(s).");
                return false;
            }
            cleanOutput?.Invoke(outputFolder);
            Debug.Log($"[Star Cartel] {(development ? "Development" : "Release")} {platformName} build {ReleaseVersion.Current} " +
                      $"saved to {locationPathName} ({summary.totalSize / (1024 * 1024)} MB).");
            return true;
        }
    }
}
