using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using StarCartel.Interaction;
using StarCartel.Presentation;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace StarCartel.Tests
{
    /// <summary>
    /// A developer tool, not a test: starts the game in the staged <see cref="Scenarios.ScreenShowcase"/> position and saves
    /// the game screen as images, so a visual change can be shown next to the approved mockups. It is <see cref="ExplicitAttribute"/>,
    /// so no normal run touches it. Run it on purpose (needs graphics, so no <c>-nographics</c>):
    /// <c>Unity.exe -batchmode -projectPath . -runTests -testPlatform PlayMode -testFilter StarCartel.Tests.ScreenshotTool -testResults Logs/TestResults-Screenshots.xml</c>
    /// or from the Test Runner (PlayMode, "ScreenshotTool", Run Selected). The images land in <c>Logs/screenshot-landscape.png</c>
    /// (1920x1080) and <c>Logs/screenshot-portrait.png</c> (1080x2340).
    /// </summary>
    [Explicit("Developer tool: saves screenshots of the staged game screen under Logs; run it on purpose.")]
    public class ScreenshotTool : PlayModeInputFixture
    {
        private bool _reduceMotionBefore;

        [TearDown]
        public void Cleanup()
        {
            GameLaunch.Setup = null;
            GameLaunch.Settings.ReduceMotion = _reduceMotionBefore;
        }

        [UnityTest]
        public IEnumerator SavesTheStagedGameScreen_InLandscapeAndPortrait()
        {
            // Reduce Motion keeps the entrance animations and the star twinkle out of the picture, so two runs match.
            _reduceMotionBefore = GameLaunch.Settings.ReduceMotion;
            GameLaunch.Settings.ReduceMotion = true;
            GameLaunch.Setup = new GameSetup(Scenarios.Find(Scenarios.ScreenShowcase));
            SceneManager.LoadScene(GameLaunch.GameScene);
            yield return null;
            yield return null;
            var layout = Object.FindFirstObjectByType<DeviceLayout>();

            yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-landscape.png");
            yield return Capture(layout, DevicePlatform.Mobile, 360f, 1080, 2340, "screenshot-portrait.png");
        }

        /// <summary>
        /// Saves the Payment Ledger of a Regional Tax Levy as <c>Logs/screenshot-payment-landscape.png</c> and
        /// <c>Logs/screenshot-payment-portrait.png</c>: Player 2 has paid, Player 3 pays with one card chosen.
        /// </summary>
        [UnityTest]
        public IEnumerator SavesAPayment_InLandscapeAndPortrait()
        {
            _reduceMotionBefore = GameLaunch.Settings.ReduceMotion;
            GameLaunch.Settings.ReduceMotion = true;
            GameLaunch.Setup = new GameSetup(Scenarios.Find(Scenarios.TaxesToLevy));
            SceneManager.LoadScene(GameLaunch.GameScene);
            yield return null;
            yield return null;
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var layout = Object.FindFirstObjectByType<DeviceLayout>();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();

            var session = HotSeatSession.Start(Scenarios.Find(Scenarios.TaxesToLevy).CreateGame(), openHands: true);
            var levy = session.Screen.Hand.First(c => c.Definition.Id == "tax.regional.draco-andromeda");
            session.DropCard(levy.InstanceId, DropZone.DiscardPile);
            if (session.Screen.SelectableSystems.Count > 0) session.SelectSystem(GameCore.StarSystemId.Draco);
            session.Confirm();
            session.PlaybackFinished();
            session.ClickCard(session.Screen.Vault.First(c => c.Definition.Id == "money.5").InstanceId);
            session.Confirm();
            session.PlaybackFinished();
            session.ClickCard(session.Screen.Vault.First(c => c.Definition.Id == "money.2").InstanceId);
            void Redraw() => renderer.Render(session.Screen, false);

            yield return Capture(layout, DevicePlatform.Desktop, 800f, 1920, 1080, "screenshot-payment-landscape.png", Redraw);
            yield return Capture(layout, DevicePlatform.Mobile, 360f, 1080, 2340, "screenshot-payment-portrait.png", Redraw);
        }

        private static IEnumerator Capture(DeviceLayout layout, DevicePlatform platform, float shorterSideDp, int width, int height, string fileName,
            System.Action redraw = null)
        {
            // The canvas becomes a world-space canvas of the size the canvas scaler would give a window of this size.
            var canvas = layout.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            layout.Simulate(platform, shorterSideDp, new Vector2Int(width, height), new Rect(0f, 0f, width, height));
            var scaler = layout.GetComponent<CanvasScaler>();
            var reference = scaler.referenceResolution;
            var scale = Mathf.Exp(Mathf.Lerp(Mathf.Log(width / reference.x), Mathf.Log(height / reference.y), scaler.matchWidthOrHeight));
            var rect = (RectTransform)canvas.transform;
            rect.sizeDelta = new Vector2(width, height) / scale;
            rect.localScale = Vector3.one;
            rect.position = Vector3.zero;
            yield return null;
            yield return null;
            Canvas.ForceUpdateCanvases();
            var playback = Object.FindFirstObjectByType<EventPlayer>();
            for (var waited = 0f; playback.IsPlaying && waited < 30f; waited += Time.unscaledDeltaTime) yield return null;
            // Let the layout and the rail settle.
            for (var i = 0; i < 90; i++) yield return null;
            if (redraw != null)
            {
                redraw();
                for (var i = 0; i < 10; i++) yield return null;
            }
            Canvas.ForceUpdateCanvases();

            var texture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var cameraObject = new GameObject("Screenshot camera", typeof(Camera));
            var camera = cameraObject.GetComponent<Camera>();
            var image = new Texture2D(width, height, TextureFormat.RGB24, false);
            var previous = RenderTexture.active;
            var path = Path.Combine(Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs")), fileName);
            try
            {
                camera.orthographic = true;
                camera.orthographicSize = rect.sizeDelta.y / 2f;
                camera.transform.position = new Vector3(0f, 0f, -10f);
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = Tokens.Colors.Background;
                camera.targetTexture = texture;
                camera.Render();

                RenderTexture.active = texture;
                image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                image.Apply();

                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllBytes(path, image.EncodeToPNG());
                Debug.Log($"[Star Cartel] Saved screenshot {path}");
            }
            finally
            {
                RenderTexture.active = previous;
                camera.targetTexture = null;
                Object.Destroy(cameraObject);
                texture.Release();
                Object.Destroy(texture);
                Object.Destroy(image);
            }
            Assert.IsTrue(File.Exists(path));
        }
    }
}
