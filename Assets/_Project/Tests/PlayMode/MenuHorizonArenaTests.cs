using System.Collections;
using System.Linq;
using NUnit.Framework;
using StarCartel.Presentation;
using StarCartel.Interaction;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace StarCartel.Tests
{
    /// <summary>The Horizon Arena scene, Eclipse title, top buttons and splash hand-off.</summary>
    public class MenuHorizonArenaTests : PlayModeInputFixture
    {
        private bool _reduceMotion;

        public override void Setup()
        {
            base.Setup();
            BrandHandoff.Clear();
            _reduceMotion = GameLaunch.Settings.ReduceMotion;
        }

        public override void TearDown()
        {
            GameLaunch.Settings.ReduceMotion = _reduceMotion;
            BrandHandoff.Clear();
            base.TearDown();
        }

        private static IEnumerator OpenMenu(bool reduceMotion = false)
        {
            GameLaunch.Settings.ReduceMotion = reduceMotion;
            SceneManager.LoadScene(GameLaunch.MainMenuScene);
            yield return null;
            yield return null;
        }

        private static Button Top(string label) => Object.FindObjectsByType<Button>(FindObjectsSortMode.None)
            .First(b => b.LabelText() == label);

        private static bool Apart(RectTransform a, RectTransform b)
        {
            var ca = new Vector3[4];
            var cb = new Vector3[4];
            a.GetWorldCorners(ca);
            b.GetWorldCorners(cb);
            return ca[0].y >= cb[1].y || ca[1].y <= cb[0].y || ca[2].x <= cb[0].x || ca[0].x >= cb[2].x;
        }

        [UnityTest]
        public IEnumerator Scene_UsesThePaintedNebula_WithoutTheRetiredRuntimeCore()
        {
            yield return OpenMenu();
            var art = Object.FindFirstObjectByType<MenuKeyArt>();
            var sprites = art.GetComponentsInChildren<Image>().Where(i => i.sprite != null).Select(i => i.sprite.name).ToArray();
            CollectionAssert.DoesNotContain(sprites, "menu.mid");
            CollectionAssert.DoesNotContain(sprites, "menu.core", "The nebula is part of the replaceable background image.");
            CollectionAssert.Contains(sprites, "menu.bg");
            CollectionAssert.Contains(sprites, "menu.gasgiant");
            Assert.IsNotNull(art.transform.Find("Key art station/Station beacon 0"));
        }

        [UnityTest]
        public IEnumerator SkyTraffic_DogfightsBehindTheMenu_AboveTheHorizon()
        {
            yield return OpenMenu();

            var art = Object.FindFirstObjectByType<MenuKeyArt>();
            var traffic = art.GetComponentInChildren<SkyTraffic>();
            Assert.IsNotNull(traffic, "The game screen's Sky Traffic is reused.");
            var mid = art.transform.Find("Key art moon").GetSiblingIndex();
            var fg = art.transform.Find("Key art horizon").GetSiblingIndex();
            var at = traffic.transform.GetSiblingIndex();
            Assert.Greater(at, mid);
            Assert.Less(at, fg);
            traffic.Seed(1);
            traffic.enabled = false;
            var fight = new SkyDogfight(1, DogfightStyle.Joust, ShipKind.Corvette, new[] { ShipKind.Gunship }, ShipGroup.Pirate,
                direction: 1, cartelLeads: true, baseY: 330f, rightSide: false, centerY: 560f, chaseHit: 3f, new[] { 3f, -3f });
            traffic.Show(fight, 2.1f);
            Assert.AreEqual(2, traffic.Flying);
            Assert.Greater(traffic.Effects, 0, "The fleets trade laser fire.");
            traffic.Clear();
            yield return null;
            traffic.Show(fight, fight.Bursts[0].Time + 0.05f);
            Assert.IsTrue(traffic.GetComponentsInChildren<Image>().Any(i => i.name == "Shockwave"), "The menu reuses the in-place ShipBurst.");

        }

        [UnityTest]
        public IEnumerator ReduceMotion_ShowsNoShips()
        {
            yield return OpenMenu(reduceMotion: true);

            var traffic = Object.FindFirstObjectByType<MenuKeyArt>().GetComponentInChildren<SkyTraffic>();
            traffic.Seed(1);
            var until = Time.realtimeSinceStartup + 8f;
            while (Time.realtimeSinceStartup < until) yield return null;
            Assert.AreEqual(0, traffic.ShipsFlown);
            Assert.AreEqual(0, traffic.Flying);
        }

        [UnityTest]
        public IEnumerator Title_IsTheOutlineGlowWordmark_UnderTheEclipseEmblem()
        {
            yield return OpenMenu();

            var emblem = (RectTransform)GameObject.Find("Emblem").transform;
            Assert.AreEqual("Eclipse", emblem.GetComponent<Image>().sprite.name);
            var title = GameObject.Find("Title").GetComponent<TMP_Text>();
            Assert.AreEqual("STAR CARTEL", title.text);
            Assert.That(title.font.name, Does.Contain("Orbitron"));
            Assert.AreEqual(0f, title.fontSharedMaterial.GetColor("_FaceColor").a, 0.001f, "The wordmark is an outline.");
            Assert.IsTrue(title.fontSharedMaterial.IsKeywordEnabled("GLOW_ON"));
            var emblemCorners = new Vector3[4];
            var titleCorners = new Vector3[4];
            emblem.GetWorldCorners(emblemCorners);
            ((RectTransform)title.transform).GetWorldCorners(titleCorners);
            Assert.GreaterOrEqual(emblemCorners[0].y, titleCorners[1].y - 1f, "The emblem sits above the title.");
            Assert.LessOrEqual(emblem.rect.width, 100f, "The emblem is small.");
        }

        [UnityTest]
        public IEnumerator TopButtons_AreTwoThirdsOfTheirOldSize_AndClearOfTheEmblem()
        {
            yield return OpenMenu();

            var emblem = (RectTransform)GameObject.Find("Emblem").transform;
            foreach (var (label, oldWidth) in new[] { ("CREDITS", 200f), ("HOW TO PLAY", 260f), ("SETTINGS", 220f) })
            {
                var rect = (RectTransform)Top(label).transform;
                Assert.AreEqual(32f, rect.rect.height, 0.5f, label + " is two thirds of the old 48 high.");
                Assert.AreEqual(oldWidth * 2f / 3f, rect.rect.width, 1f, label);
                Assert.IsTrue(Apart(rect, emblem), label + " keeps clear of the emblem.");
            }
        }

        [UnityTest]
        public IEnumerator Portrait_TitleAndTagline_StayClearOfTheGasGiant([Values(720f, 1080f)] float width)
        {
            yield return OpenMenu(reduceMotion: true);
            var menu = Object.FindFirstObjectByType<MainMenuScreen>();
            var canvas = menu.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var rect = (RectTransform)canvas.transform;
            rect.sizeDelta = new Vector2(width, width * 2f);
            Canvas.ForceUpdateCanvases();
            menu.Rebuild();
            yield return null;

            var giant = (RectTransform)Object.FindFirstObjectByType<MenuKeyArt>().transform.Find("Key art gas giant");
            foreach (var name in new[] { "Title", "Tagline" })
                Assert.IsTrue(Apart((RectTransform)GameObject.Find(name).transform, giant),
                    name + " stays clear of the gas giant in portrait.");
        }

        [UnityTest]
        public IEnumerator Menu_FitsAPortraitScreen()
        {
            yield return OpenMenu();
            var canvas = GameObject.Find("Title").GetComponentInParent<Canvas>().rootCanvas;
            canvas.renderMode = RenderMode.WorldSpace;
            var rect = (RectTransform)canvas.transform;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(720f, 1280f);
            rect.localScale = Vector3.one;
            rect.position = Vector3.zero;
            Canvas.ForceUpdateCanvases();
            Object.FindFirstObjectByType<MainMenuScreen>().Rebuild();
            yield return null;

            var title = (RectTransform)GameObject.Find("Title").transform;
            var corners = new Vector3[4];
            title.GetWorldCorners(corners);
            Assert.GreaterOrEqual(corners[0].x, -360f - 0.5f);
            Assert.LessOrEqual(corners[2].x, 360f + 0.5f);
            var tmp = title.GetComponent<TMP_Text>();
            tmp.ForceMeshUpdate();
            Assert.IsFalse(tmp.isTextTruncated, "The whole wordmark fits.");
            var emblem = (RectTransform)GameObject.Find("Emblem").transform;
            foreach (var label in new[] { "CREDITS", "HOW TO PLAY", "SETTINGS" })
            {
                var button = (RectTransform)Top(label).transform;
                var bc = new Vector3[4];
                button.GetWorldCorners(bc);
                Assert.GreaterOrEqual(bc[0].x, -360f, label + " is on screen.");
                Assert.IsTrue(Apart(button, emblem), label + " keeps clear of the emblem in portrait too.");
            }
        }

        [UnityTest]
        public IEnumerator Splash_HandsItsEmblemAndWordmarkOver_RisingIntoTheMenuPlaces()
        {
            GameLaunch.Settings.ReduceMotion = false;
            SceneManager.LoadScene(GameLaunch.SplashScene);
            yield return null;
            yield return null;
            var keyboard = InputSystem.AddDevice<Keyboard>();
            Press(keyboard.qKey);
            yield return null;
            Release(keyboard.qKey);
            var until = Time.realtimeSinceStartup + 8f;
            while (SceneManager.GetActiveScene().name != GameLaunch.MainMenuScene && Time.realtimeSinceStartup < until) yield return null;
            GameObject emblemObject = null;
            while ((emblemObject = GameObject.Find("Emblem")) == null && Time.realtimeSinceStartup < until) yield return null;
            var emblem = (RectTransform)emblemObject.transform;
            var title = (RectTransform)GameObject.Find("Title").transform;
            // The lowest point each reaches while the menu settles is where the rise starts from, however many frames the scene
            // load took before the first one was seen.
            var emblemStart = emblem.anchoredPosition;
            var titleStart = title.anchoredPosition;

            until = Time.realtimeSinceStartup + 2f;
            while (Time.realtimeSinceStartup < until)
            {
                if (emblem == null || title == null)
                {
                    emblem = (RectTransform)GameObject.Find("Emblem").transform;
                    title = (RectTransform)GameObject.Find("Title").transform;
                }
                emblemStart = Vector2.Min(emblemStart, emblem.anchoredPosition);
                titleStart = Vector2.Min(titleStart, title.anchoredPosition);
                yield return null;
            }
            emblem = (RectTransform)GameObject.Find("Emblem").transform;
            title = (RectTransform)GameObject.Find("Title").transform;

            Assert.Greater(emblem.anchoredPosition.y, emblemStart.y + 20f, "The emblem rises into place.");
            Assert.Greater(title.anchoredPosition.y, titleStart.y + 20f, "The wordmark rises with it.");
            Assert.AreEqual(1f, title.localScale.x, 0.001f);
            Assert.IsFalse(BrandHandoff.Pending, "The hand-off plays once.");
        }

        [UnityTest]
        public IEnumerator OpeningTheMenuDirectly_PlacesTheTitleAtOnce()
        {
            yield return OpenMenu();

            var emblem = (RectTransform)GameObject.Find("Emblem").transform;
            var start = emblem.anchoredPosition;
            yield return null;
            yield return null;
            Assert.AreEqual(start, emblem.anchoredPosition);
        }
    }
}
