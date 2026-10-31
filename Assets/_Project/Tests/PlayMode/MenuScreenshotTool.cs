using System.Collections;
using System.IO;
using System.Linq;
using TMPro;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Presentation;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace StarCartel.Tests
{
    /// <summary>Captures the settled main menu with a few ships in the sky, for comparison with the polish mockup.</summary>
    [Explicit("Developer tool: saves landscape and portrait main menu screenshots under Logs; needs graphics.")]
    public class MenuScreenshotTool : PlayModeInputFixture
    {
        [UnityTest]
        public IEnumerator SavesTheMenu_InLandscapeAndPortrait()
        {
            yield return Capture(1920, 1080, "menu-landscape.png");
            yield return Capture(1080, 2340, "menu-portrait.png");
            yield return Capture(1920, 1080, "menu-five-landscape.png", 5);
            yield return Capture(1080, 2340, "menu-five-portrait.png", 5);
        }

        private static IEnumerator Capture(int width, int height, string fileName, int players = 2)
        {
            GameLaunch.Setup = null;
            GameLaunch.Settings.ReduceMotion = false;
            SceneManager.LoadScene(GameLaunch.MainMenuScene);
            yield return null;
            yield return null;
            var canvas = Object.FindFirstObjectByType<MainMenuScreen>().GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var rect = (RectTransform)canvas.transform;
            var scaler = canvas.GetComponent<CanvasScaler>();
            var reference = scaler.referenceResolution;
            var scale = Mathf.Exp(Mathf.Lerp(Mathf.Log(width / reference.x), Mathf.Log(height / reference.y), scaler.matchWidthOrHeight));
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(width, height) / scale;
            rect.localScale = Vector3.one;
            rect.position = Vector3.zero;
            Canvas.ForceUpdateCanvases();
            Object.FindFirstObjectByType<MainMenuScreen>().Rebuild();
            yield return null;
            Object.FindObjectsByType<Button>(FindObjectsSortMode.None)
                .First(button => button.GetComponentInChildren<TMP_Text>()?.text == players.ToString()).onClick.Invoke();
            yield return null;
            var traffic = Object.FindFirstObjectByType<SkyTraffic>();
            traffic.enabled = false;
            traffic.Show(new SkyPass(1, new[] { new PlannedShip(ShipKind.Cruiser, 0f, 0f) }, 1, SkyLane.Upper, 0.3f, 0.05f), 5f);
            traffic.Show(new SkyPass(2, new[] { new PlannedShip(ShipKind.Fighter, 0f, 0f), new PlannedShip(ShipKind.Fighter, 0.03f, 0.05f) },
                -1, SkyLane.Upper, 0.55f, 0.07f), 6f);
            yield return null;
            Canvas.ForceUpdateCanvases();

            var target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var cameraObject = new GameObject("Menu screenshot camera", typeof(Camera));
            var camera = cameraObject.GetComponent<Camera>();
            var image = new Texture2D(width, height, TextureFormat.RGB24, false);
            var previous = RenderTexture.active;
            var path = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs", fileName));
            try
            {
                camera.orthographic = true;
                camera.orthographicSize = rect.rect.height / 2f;
                camera.transform.position = new Vector3(0f, 0f, -10f);
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = Tokens.Colors.Background;
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                image.Apply();
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllBytes(path, image.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = previous;
                camera.targetTexture = null;
                Object.Destroy(cameraObject);
                target.Release();
                Object.Destroy(target);
                Object.Destroy(image);
            }
            Assert.IsTrue(File.Exists(path));
        }
    }
}
