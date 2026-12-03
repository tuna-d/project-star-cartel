using System.IO;
using UnityEditor;
using UnityEngine;

namespace StarCartel.EditorTools
{
    /// <summary>
    /// Builds the hot-seat game for Windows: Star Cartel → Build Windows, to <see cref="OutputPath"/>. The shared build
    /// flow is in <see cref="PlayerBuild"/>.
    /// <para>
    /// From the command line, with the Editor closed:
    /// <c>Unity.exe -batchmode -quit -projectPath . -executeMethod StarCartel.EditorTools.WindowsBuild.BuildFromCommandLine</c>
    /// (add <c>-development</c> for a development build).
    /// </para>
    /// </summary>
    public static class WindowsBuild
    {
        private const string OutputFolder = "Builds/Windows";
        private const string OutputPath = OutputFolder + "/StarCartel.exe";

        private static readonly PlayerBuild Player = new PlayerBuild("Windows", BuildTarget.StandaloneWindows64,
            BuildTargetGroup.Standalone, OutputFolder, locationPathName: OutputPath, revealPath: OutputPath,
            ApplyPlayerSettings, RemoveBurstDebugInformation);

        [MenuItem("Star Cartel/Build Windows", priority = 40)]
        public static void BuildRelease() => Player.BuildFromMenu(development: false);

        [MenuItem("Star Cartel/Build Windows (Development)", priority = 41)]
        public static void BuildDevelopment() => Player.BuildFromMenu(development: true);

        public static void BuildFromCommandLine() => Player.BuildFromCommandLine();

        /// <inheritdoc cref="PlayerBuild.Build"/>
        public static bool Build(bool development) => Player.Build(development);

        /// <summary>Deletes the <c>*_BurstDebugInformation_DoNotShip</c> folders Burst leaves in a build's output: they are not meant to be shipped.</summary>
        public static void RemoveBurstDebugInformation(string outputFolder)
        {
            foreach (var folder in Directory.EnumerateDirectories(outputFolder, "*_BurstDebugInformation_DoNotShip"))
                Directory.Delete(folder, recursive: true);
        }

        /// <summary>
        /// Opens full screen at the display's resolution, in a window that can be resized after Alt+Enter, since the layout
        /// is drawn for 16:9 from a 1920×1080 reference in both (ADR-0002).
        /// </summary>
        private static void ApplyPlayerSettings()
        {
            ProjectSetup.ApplyWindowsGraphicsApis();
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.defaultIsNativeResolution = true;
            PlayerSettings.defaultScreenWidth = 1920;
            PlayerSettings.defaultScreenHeight = 1080;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.allowFullscreenSwitch = true;
        }
    }
}
