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
        private enum Page { Online, Reference, NewMission, Settings }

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
            yield return Capture(552, 900, "menu-reference-552x900.png", page: Page.Reference);
        }

        [UnityTest]
        public IEnumerator SavesNewMissionAndSettingsPolish()
        {
            var settings = GameLaunch.Settings;
            var previousSize = settings.TextSize;
            var previousMotion = settings.ReduceMotion;
            var previousMusic = settings.MusicVolume;
            var previousSound = settings.SoundVolume;
            try
            {
                settings.TextSize = TextSize.Percent130;
                GameLaunch.ApplyTextSettings();
                yield return Capture(1920, 1080, "menu-new-mission-130-landscape.png", 5, page: Page.NewMission);
                yield return Capture(1080, 2340, "menu-new-mission-130-portrait.png", 5, page: Page.NewMission);
                settings.MusicVolume = settings.SoundVolume = 47;
                yield return Capture(1920, 1080, "menu-settings-47-landscape.png", page: Page.Settings);
            }
            finally
            {
                settings.TextSize = previousSize;
                settings.ReduceMotion = previousMotion;
                settings.MusicVolume = previousMusic;
                settings.SoundVolume = previousSound;
                GameLaunch.ApplyTextSettings();
            }
        }

        private static IEnumerator Capture(int width, int height, string fileName, int players = 2, bool human = false,
            Page page = Page.Online)
        {
            GameLaunch.Setup = null;
            GameLaunch.Settings.ReduceMotion = false;
            yield return SceneManager.LoadSceneAsync(GameLaunch.MainMenuScene);
            yield return PlayModeWait.Until(() => GameObject.Find("Seat 1") != null, "the main menu to draw");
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
            GameObject.Find("Crew seat " + players).GetComponent<Button>().onClick.Invoke();
            yield return PlayModeWait.Until(() =>
            {
                var lastSeat = GameObject.Find("Seat " + players);
                return lastSeat != null && lastSeat.GetComponent<CanvasGroup>().alpha >= 1f;
            }, "the selected crew to finish sliding in");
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
            if (page == Page.Reference)
            {
                ButtonLabelled("HOW TO PLAY").onClick.Invoke();
                yield return PlayModeWait.Until(() => ButtonLabelled("Reference") != null, "the How to Play tabs");
                ButtonLabelled("Reference").onClick.Invoke();
                yield return PlayModeWait.Until(() => GameObject.Find("How to Play").GetComponent<Image>()
                    .canvasRenderer.GetInheritedAlpha() == 1f, "How to Play to finish opening");
            }
            else if (page == Page.Online)
            {
                GameObject.Find("Online tab").GetComponent<Button>().onClick.Invoke();
            }
            else if (page == Page.Settings)
            {
                ButtonLabelled("SETTINGS").onClick.Invoke();
                yield return PlayModeWait.Until(() => GameObject.Find("Settings").GetComponent<Image>()
                    .canvasRenderer.GetInheritedAlpha() == 1f, "Settings to finish opening");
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
