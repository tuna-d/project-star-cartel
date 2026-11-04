using System.Collections;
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
    public class SkyTrafficScreenTests : PlayModeInputFixture
    {
        [TearDown] public void Cleanup() => GameLaunch.Setup = null;

        private static IEnumerator OpenGame()
        {
            GameLaunch.Setup = new GameSetup(2, seed: 7UL, openHands: true,
                seats: new[] { SeatKind.HumanPlayer, SeatKind.HumanPlayer });
            SceneManager.LoadScene(GameLaunch.GameScene);
            yield return null;
            yield return null;
            var playback = Object.FindFirstObjectByType<EventPlayer>();
            for (var elapsed = 0f; playback.IsPlaying && elapsed < 30f; elapsed += Time.unscaledDeltaTime) yield return null;
            Assert.IsFalse(playback.IsPlaying);
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
        }

        private static SkyPass FighterFlight() => new SkyPass(1,
            new[] { new PlannedShip(ShipKind.Fighter, 0f, 0f), new PlannedShip(ShipKind.Fighter, 0.03f, 0.05f) },
            direction: -1, SkyLane.Upper, height: 0.5f, speed: 0.12f);

        [UnityTest]
        public IEnumerator EveryNozzle_HasAWhiteCoreInsideAFactionHalo_BehindTheMirroredHull()
        {
            yield return OpenGame();
            Object.FindFirstObjectByType<ScreenRenderer>().ReduceMotion = false;
            var traffic = Object.FindFirstObjectByType<SkyTraffic>();
            traffic.Seed(1);
            traffic.enabled = false;
            var counts = new[] { 1, 2, 1, 1, 1, 1, 1, 1, 2, 3 };
            foreach (ShipKind kind in System.Enum.GetValues(typeof(ShipKind)))
            {
                traffic.Clear();
                traffic.Show(new SkyPass(1, new[] { new PlannedShip(kind, 0f, 0f) },
                    -1, SkyLane.Upper, 0.5f, 0.12f), 4f);
                var body = traffic.Bodies.Single();
                var halos = body.GetComponentsInChildren<Image>().Where(i => i.name.StartsWith("Engine halo ")).ToArray();
                var cores = body.GetComponentsInChildren<Image>().Where(i => i.name.StartsWith("Engine core ")).ToArray();
                Assert.AreEqual(counts[(int)kind], halos.Length, kind + " nozzle count, measured from its sprite.");
                Assert.AreEqual(halos.Length, cores.Length, kind + " has one core per halo.");
                Assert.AreEqual(-1f, body.localScale.x, "The hull and all its flames mirror together.");
                var hull = body.Find("Ship");
                for (var i = 0; i < halos.Length; i++)
                {
                    var halo = halos[i];
                    var core = cores[i];
                    Assert.Less(halo.transform.GetSiblingIndex(), hull.GetSiblingIndex());
                    Assert.Less(core.transform.GetSiblingIndex(), hull.GetSiblingIndex());
                    Assert.AreEqual(Color.white.r, core.color.r);
                    Assert.AreEqual(Color.white.g, core.color.g);
                    Assert.AreEqual(Color.white.b, core.color.b);
                    Assert.Less(core.rectTransform.rect.height, halo.rectTransform.rect.height);
                    Assert.Less(core.rectTransform.rect.width, halo.rectTransform.rect.width);
                    Assert.AreEqual(halo.rectTransform.anchoredPosition, core.rectTransform.anchoredPosition);
                    Assert.Less(halo.rectTransform.anchoredPosition.x, 0f, "Flames attach to the aft nozzles.");
                    Assert.IsFalse(halo.raycastTarget);
                    Assert.IsFalse(core.raycastTarget);
                    if (ShipSpecs.GroupOf(kind) == ShipGroup.Cartel) Assert.Greater(halo.color.g, halo.color.r);
                    else if (ShipSpecs.GroupOf(kind) == ShipGroup.Pirate) Assert.Greater(halo.color.r, halo.color.g);
                    else Assert.Greater(halo.color.b, halo.color.r);
                }
                if (kind == ShipKind.Carrier)
                {
                    Assert.Greater(halos[1].rectTransform.rect.width, halos[0].rectTransform.rect.width);
                    Assert.Greater(halos[1].color.a, halos[0].color.a, "The centre engine burns brighter.");
                }
            }
        }

        [UnityTest]
        public IEnumerator Ships_AreDrawnBehindEveryPartOfTheGameScreen_AtFullStrength_AndSilent([Values(false, true)] bool portrait)
        {
            yield return OpenGame();
            var layout = Object.FindFirstObjectByType<DeviceLayout>();
            var width = portrait ? 720 : 1920;
            var height = portrait ? 1280 : 1080;
            layout.Simulate(portrait ? DevicePlatform.Mobile : DevicePlatform.Desktop, portrait ? 360f : 800f,
                new Vector2Int(width, height), new Rect(0f, 0f, width, height));
            yield return null;
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            renderer.ReduceMotion = false;
            var traffic = Object.FindFirstObjectByType<SkyTraffic>();
            Assert.IsNotNull(traffic, "The backdrop carries the sky's ships.");
            traffic.Seed(1);
            traffic.Show(FighterFlight(), elapsed: 4f);
            Assert.AreEqual(2, traffic.Flying);

            // Behind everything: the whole sky lies in the first child of the canvas, under the safe area with all controls.
            var canvas = layout.transform;
            var skyRoot = traffic.transform;
            while (skyRoot.parent != canvas) skyRoot = skyRoot.parent;
            foreach (Transform other in canvas)
                if (other != skyRoot) Assert.Less(skyRoot.GetSiblingIndex(), other.GetSiblingIndex(), other.name);
            // The sky has a Canvas of its own so it stays off the main one; it sorts under the screen's own content (order 0).
            Assert.IsTrue(traffic.GetComponentsInParent<Canvas>().All(c => c.isRootCanvas || c.sortingOrder < c.rootCanvas.sortingOrder),
                "No nested canvas lifts the sky above the screen.");
            Assert.AreEqual(0, traffic.GetComponentsInChildren<AudioSource>(true).Length, "Sky Traffic is silent.");

            foreach (var body in traffic.Bodies)
            {
                foreach (var image in body.GetComponentsInChildren<Image>())
                    Assert.IsFalse(image.raycastTarget, "Ships never catch a click.");
                var ship = body.Find("Ship").GetComponent<Image>();
                Assert.IsNotNull(ship.sprite);
                Assert.AreEqual(1f, ship.color.a, "Full strength, not faded.");
                Assert.AreEqual(-1f, body.localScale.x, "A ship flying left is mirrored.");
                Assert.IsNotNull(body.Find("Engine halo 0").GetComponent<Image>().sprite);
                Assert.IsNotNull(body.Find("Engine core 0").GetComponent<Image>().sprite);
            }

            // In the lane: inside the canvas, the upper sky.
            var canvasRect = (RectTransform)canvas;
            var lane = SkyLanes.For(SkyLane.Upper, portrait);
            foreach (var body in traffic.Bodies)
            {
                var local = (Vector2)canvasRect.InverseTransformPoint(body.position) - canvasRect.rect.min;
                var yFromTop = 1f - local.y / canvasRect.rect.height;
                Assert.That(yFromTop, Is.InRange(lane.YMin - 0.02f, lane.YMax + 0.02f), "The ship flies in the upper sky.");
            }
        }

        [UnityTest]
        public IEnumerator ReduceMotion_ShowsNoShips_AndMotionBringsThemBack()
        {
            yield return OpenGame();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var traffic = Object.FindFirstObjectByType<SkyTraffic>();
            traffic.Seed(3);
            var before = Time.timeScale;
            try
            {
                renderer.ReduceMotion = true;
                traffic.Show(FighterFlight(), elapsed: 4f);
                Time.timeScale = 50f;
                for (var i = 0; i < 120; i++)
                {
                    yield return null;
                    Assert.AreEqual(0, traffic.Flying, "No ship appears or stays while Reduce Motion is on.");
                }
                Assert.AreEqual(2, traffic.ShipsFlown, "Only the one shown by hand ever took off.");

                renderer.ReduceMotion = false;
                for (var waited = 0f; traffic.Flying == 0 && waited < 20f; waited += Time.unscaledDeltaTime) yield return null;
                Assert.Greater(traffic.Flying, 0, "With motion on the sky fills with traffic by itself.");
            }
            finally { Time.timeScale = before; }
        }

        private static SkyDogfight Joust() => new SkyDogfight(1, DogfightStyle.Joust, ShipKind.Corvette, new[] { ShipKind.Gunship }, ShipGroup.Pirate,
            direction: 1, cartelLeads: true, baseY: 330f, rightSide: false, centerY: 560f, chaseHit: 3f, new[] { 3f, -3f });

        [UnityTest]
        public IEnumerator ADogfight_ShowsShipsBoltsAndBursts_BehindTheScreen_AndSilent()
        {
            yield return OpenGame();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            renderer.ReduceMotion = false;
            var traffic = Object.FindFirstObjectByType<SkyTraffic>();
            traffic.Seed(1);
            traffic.Show(Joust(), elapsed: 2.1f);
            Assert.AreEqual(2, traffic.Flying);
            Assert.Greater(traffic.Effects, 0, "Bolts are in the air.");
            traffic.Clear();
            Assert.AreEqual(0, traffic.Effects);
            traffic.Show(Joust(), elapsed: 2.6f);
            Assert.Greater(traffic.Effects, 20, "The burst sprays sparks.");
            Assert.AreEqual(0, traffic.GetComponentsInChildren<AudioSource>(true).Length, "Sky Traffic is silent.");
            foreach (var image in traffic.GetComponentsInChildren<Image>(true))
                Assert.IsFalse(image.raycastTarget, "Nothing in the sky catches a click.");
            var canvas = Object.FindFirstObjectByType<DeviceLayout>().transform;
            var skyRoot = traffic.transform;
            while (skyRoot.parent != canvas) skyRoot = skyRoot.parent;
            foreach (Transform other in canvas)
                if (other != skyRoot) Assert.Less(skyRoot.GetSiblingIndex(), other.GetSiblingIndex(), other.name);
        }

        [UnityTest]
        public IEnumerator ABurst_HasAnExpandingHollowShockwave_AtTheImpactPoint()
        {
            yield return OpenGame();
            Object.FindFirstObjectByType<ScreenRenderer>().ReduceMotion = false;
            var traffic = Object.FindFirstObjectByType<SkyTraffic>();
            traffic.Seed(1);
            traffic.enabled = false;
            var fight = Joust();
            var hit = fight.Bursts[0].Time;
            traffic.Show(fight, hit + 0.05f);
            var ring = traffic.GetComponentsInChildren<Image>().SingleOrDefault(i => i.name == "Shockwave");
            Assert.IsNotNull(ring, "The burst includes a hollow shockwave.");
            var position = ring.rectTransform.anchoredPosition;
            var width = ring.rectTransform.rect.width;
            var flash = traffic.GetComponentsInChildren<Image>().Single(i => i.name == "Burst flash");
            Assert.AreEqual(new Color(1f, 1f, 1f, 1f), new Color(flash.color.r, flash.color.g, flash.color.b, 1f));
            var spark = traffic.GetComponentsInChildren<Image>().First(i => i.name == "Burst spark");
            var sparkPosition = spark.rectTransform.anchoredPosition;
            var sparkAlpha = spark.color.a;
            traffic.Clear();
            yield return null;
            traffic.Show(fight, hit + 0.35f);
            ring = traffic.GetComponentsInChildren<Image>().Single(i => i.name == "Shockwave");
            Assert.Greater(ring.rectTransform.rect.width, width);
            Assert.AreEqual(position, ring.rectTransform.anchoredPosition);
            Assert.IsFalse(ring.raycastTarget);
            spark = traffic.GetComponentsInChildren<Image>().First(i => i.name == "Burst spark");
            Assert.Greater(spark.rectTransform.anchoredPosition.magnitude, sparkPosition.magnitude, "Sparks scatter without gravity.");
            Assert.Less(spark.color.a, sparkAlpha);
            traffic.Clear();
            yield return null;
            traffic.Show(fight, hit + 0.81f);
            Assert.AreEqual(0, traffic.Effects, "The burst is over after 0.8 seconds.");
        }

        [UnityTest]
        public IEnumerator AStandaloneBurst_ReduceMotionOnlyFlashesAndFades_ThenCleansUp()
        {
            var parent = new GameObject("Standalone burst host", typeof(RectTransform));
            try
            {
                var burst = ShipBurst.Play((RectTransform)parent.transform, null, new Vector2(100f, 200f), reduceMotion: true);
                burst.enabled = false;
                var images = burst.GetComponentsInChildren<Image>();
                Assert.AreEqual(1, images.Length, "No ring or scattering sparks with Reduce Motion.");
                Assert.AreEqual(Color.white, images[0].color);
                var position = burst.transform.localPosition;
                burst.Advance(0.08f);
                Assert.That(images[0].color.a, Is.InRange(0.1f, 0.9f));
                Assert.AreEqual(position, burst.transform.localPosition);
                Assert.IsFalse(images[0].raycastTarget);
                burst.Advance(0.73f);
                yield return null;
                Assert.IsTrue(burst == null, "The reusable effect cleans itself up within 0.8 seconds.");
            }
            finally { Object.Destroy(parent); }
        }

        [UnityTest]
        public IEnumerator ReduceMotion_RemovesADogfightWithItsBoltsAndBursts()
        {
            yield return OpenGame();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var traffic = Object.FindFirstObjectByType<SkyTraffic>();
            traffic.Seed(2);
            renderer.ReduceMotion = false;
            traffic.Show(Joust(), elapsed: 2.1f);
            Assert.Greater(traffic.Effects, 0);
            renderer.ReduceMotion = true;
            yield return null;
            yield return null;
            Assert.AreEqual(0, traffic.Flying);
            Assert.AreEqual(0, traffic.Effects);
        }
    }
}
