using System.Collections;
using System.IO;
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
    /// <summary>Captures the settled splash before its automatic transition, for comparison with the polish mockup.</summary>
    [Explicit("Developer tool: saves landscape and portrait splash screenshots under Logs; needs graphics.")]
    public class SplashScreenshotTool : PlayModeInputFixture
    {
        [UnityTest]
        public IEnumerator SavesTheSplash_InLandscapeAndPortrait()
        {
            yield return Capture(1920, 1080, "splash-landscape.png");
            yield return Capture(1080, 2340, "splash-portrait.png");
        }

        private static IEnumerator Capture(int width, int height, string fileName)
        {
            SceneManager.LoadScene(GameLaunch.SplashScene);
            yield return null;
            yield return null;
            var splash = Object.FindFirstObjectByType<SplashScreen>();
            var canvas = splash.GetComponent<Canvas>();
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
            yield return null;
            // Only its automatic transition stops; the unscaled entrance tween is allowed to settle.
            splash.enabled = false;
            yield return new WaitForSecondsRealtime(1.2f);
            Canvas.ForceUpdateCanvases();

            var target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var cameraObject = new GameObject("Splash screenshot camera", typeof(Camera));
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
