using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Presentation;
using StarCartel.Interaction;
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
            yield return Capture(1920, 1080, "menu-human-landscape.png", human: true);
            yield return Capture(1080, 2340, "menu-human-portrait.png", human: true);
            yield return Capture(1920, 1080, "menu-five-human-landscape.png", 5, human: true);
            yield return Capture(1080, 2340, "menu-five-human-portrait.png", 5, human: true);
        }

        [UnityTest]
        public IEnumerator SavesTheReferencePage_InA552By900Window()
        {
            yield return Capture(552, 900, "menu-reference-552x900.png", referencePage: true);
        }

        private static IEnumerator Capture(int width, int height, string fileName, int players = 2, bool human = false,
            bool referencePage = false)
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
            GameObject.Find("Crew seat " + players).GetComponent<Button>().onClick.Invoke();
            yield return new WaitForSecondsRealtime(0.3f);
            if (human)
            {
                GameObject.Find("Seat 2").transform.Find("Kind").GetComponent<Button>().onClick.Invoke();
                Canvas.ForceUpdateCanvases();
            }
            var traffic = Object.FindFirstObjectByType<SkyTraffic>();
            traffic.enabled = false;
            var fight = new SkyDogfight(1, DogfightStyle.Joust, ShipKind.Corvette, new[] { ShipKind.Gunship }, ShipGroup.Pirate,
                direction: 1, cartelLeads: true, baseY: 330f, rightSide: false, centerY: 560f, chaseHit: 3f, new[] { 3f, -3f });
            traffic.Show(fight, fight.Bursts[0].Time + 0.05f);
            yield return null;
            if (referencePage)
            {
                ButtonLabelled("HOW TO PLAY").onClick.Invoke();
                yield return PlayModeWait.Until(() => ButtonLabelled("Reference") != null, "the How to Play tabs");
                ButtonLabelled("Reference").onClick.Invoke();
                yield return PlayModeWait.Until(() => GameObject.Find("How to Play").GetComponent<Image>()
                    .canvasRenderer.GetInheritedAlpha() == 1f, "How to Play to finish opening");
            }
            else
            {
                GameObject.Find("Online tab").GetComponent<Button>().onClick.Invoke();
            }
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

        private static Button ButtonLabelled(string label) =>
            Object.FindObjectsByType<Button>(FindObjectsSortMode.None).FirstOrDefault(button => button.LabelText() == label);
    }
}
