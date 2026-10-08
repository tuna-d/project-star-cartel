using UnityEditor;

namespace StarCartel.EditorTools
{
    /// <summary>
    /// Builds the hot-seat game for the web: Star Cartel → Build Web, into <see cref="OutputFolder"/>. The shared build
    /// flow is in <see cref="PlayerBuild"/>. The web template is left as it is in the project settings.
    /// <para>
    /// From the command line, with the Editor closed:
    /// <c>Unity.exe -batchmode -quit -projectPath . -buildTarget WebGL -executeMethod StarCartel.EditorTools.WebBuild.BuildFromCommandLine</c>
    /// (add <c>-development</c> for a development build).
    /// </para>
    /// </summary>
    public static class WebBuild
    {
        private const string OutputFolder = "Builds/Web";

        private static readonly PlayerBuild Player = new PlayerBuild("Web", BuildTarget.WebGL, BuildTargetGroup.WebGL,
            OutputFolder, locationPathName: OutputFolder, revealPath: OutputFolder + "/index.html", ApplyPlayerSettings);

        [MenuItem("Star Cartel/Build Web", priority = 42)]
        public static void BuildRelease() => Player.BuildFromMenu(development: false);

        [MenuItem("Star Cartel/Build Web (Development)", priority = 43)]
        public static void BuildDevelopment() => Player.BuildFromMenu(development: true);

        public static void BuildFromCommandLine() => Player.BuildFromCommandLine();

        /// <inheritdoc cref="PlayerBuild.Build"/>
        public static bool Build(bool development) => Player.Build(development);

        /// <summary>
        /// Gzip with the loader's decompression fallback, since itch.io's response headers can't be set to serve
        /// compressed files.
        /// </summary>
        private static void ApplyPlayerSettings()
        {
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = true;
        }
    }
}
