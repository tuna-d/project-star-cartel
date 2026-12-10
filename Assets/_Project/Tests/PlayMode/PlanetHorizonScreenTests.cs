using System.Collections;
using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;
using StarCartel.Presentation;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace StarCartel.Tests
{
    public class PlanetHorizonScreenTests : PlayModeInputFixture
    {
        [TearDown] public void Cleanup() => GameLaunch.Setup = null;

        private static Rect Bounds(RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            return Rect.MinMaxRect(corners.Min(c => c.x), corners.Min(c => c.y), corners.Max(c => c.x), corners.Max(c => c.y));
        }

        [UnityTest]
        public IEnumerator ThePassingSatellite_KeepsClearOfTheBannerPodsMapAndControls(
            [Values(false, true)] bool portrait, [Values(false, true)] bool longName, [Values(0f, 24f)] float safeInset)
        {
            var names = Enumerable.Range(0, 5).Select(GameSetup.DefaultName).ToArray();
            if (longName) names[0] = new string('W', 16);
            GameLaunch.Setup = new GameSetup(5, names, seed: 7UL, openHands: true,
                seats: Enumerable.Repeat(SeatKind.HumanPlayer, 5).ToArray());
            SceneManager.LoadScene(GameLaunch.GameScene);
            yield return null;
            yield return null;
            var playback = Object.FindFirstObjectByType<EventPlayer>();
            for (var waited = 0f; playback.IsPlaying && waited < 30f; waited += Time.unscaledDeltaTime) yield return null;
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var layout = Object.FindFirstObjectByType<DeviceLayout>();
            var canvas = layout.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var width = portrait ? 720 : 1920;
            var height = portrait ? 1280 : 1080;
            layout.Simulate(portrait ? DevicePlatform.Mobile : DevicePlatform.Desktop, portrait ? 360f : 800f,
                new Vector2Int(width, height), new Rect(safeInset, safeInset, width - safeInset * 2f, height - safeInset * 2f));
            var canvasRect = (RectTransform)canvas.transform;
            canvasRect.sizeDelta = new Vector2(width, height);
            canvasRect.localScale = Vector3.one;
            canvasRect.position = Vector3.zero;
            yield return null;
            Canvas.ForceUpdateCanvases();
            renderer.Render(HotSeatSession.Start(5, 7UL, playerNames: names, openHands: true).Screen, false);
            yield return null;
            var vault = renderer.VaultOf(new PlayerId(0));
            // Landscape grows the crystal by half; portrait gives it a smaller crystal so the viewer's own Holo Floor band can have the room (#608).
            Assert.AreEqual(portrait ? 144f : 210f, vault.rect.width, 0.1f, portrait ? "The portrait crystal is sized for the Holo Floor band." : "The landscape crystal grows by half.");
            Assert.AreEqual(portrait ? 98f : 156f, vault.rect.height, 0.1f);
            var value = vault.GetComponentsInChildren<TMP_Text>().Single(t => t.name == "Vault total");
            Assert.GreaterOrEqual(value.fontSize, 32f);
            Assert.IsNotNull(value.GetComponent<Shadow>(), "A dark shadow keeps the value readable over the facets.");
            renderer.ReduceMotion = false;
            var satellite = Object.FindFirstObjectByType<PlanetHorizon>().transform.Find("Ambient sky/Satellite") as RectTransform;
            var protectedAreas = renderer.TurnText.parent.GetComponentsInChildren<TMP_Text>()
                .Where(t => t.isActiveAndEnabled && !string.IsNullOrEmpty(t.text)).Select(t => t.rectTransform)
                .Concat(Enumerable.Range(1, 4).Select(i => renderer.CommPodOf(new PlayerId(i))))
                .Concat(new[] { renderer.HoloFloor, renderer.HandOf(new PlayerId(0)), renderer.DrawPile, renderer.PlayedPile, renderer.VaultOf(new PlayerId(0)) })
                .Concat(renderer.GetComponentsInChildren<Button>().Where(b => b.isActiveAndEnabled).Select(b => (RectTransform)b.transform)).ToArray();
            if (portrait)
            {
                // The viewer's own Holo Floor band takes the strip the satellite crossed in portrait, so there it is not shown.
                Assert.IsFalse(satellite.gameObject.activeInHierarchy, "The passing satellite is hidden in portrait.");
                yield break;
            }
            var before = Time.timeScale;
            try
            {
                // Advance the real scene's public animation through a whole pass without waiting minutes in real time.
                Time.timeScale = 50f;
                var leftmost = float.PositiveInfinity;
                var rightmost = float.NegativeInfinity;
                for (var elapsed = 0f; elapsed < 140f; elapsed += Time.deltaTime)
                {
                    var passing = Bounds(satellite);
                    var canvasBounds = Bounds(canvasRect);
                    Assert.GreaterOrEqual(passing.xMin, canvasBounds.xMin - 0.01f);
                    Assert.LessOrEqual(passing.xMax, canvasBounds.xMax + 0.01f);
                    Assert.GreaterOrEqual(passing.yMin, canvasBounds.yMin - 0.01f);
                    Assert.LessOrEqual(passing.yMax, canvasBounds.yMax + 0.01f);
                    leftmost = Mathf.Min(leftmost, passing.center.x);
                    rightmost = Mathf.Max(rightmost, passing.center.x);
                    foreach (var area in protectedAreas)
                    {
                        var clear = Bounds(area);
                        // Not over and not next to: a gap wide enough that the satellite never reads as part of a control.
                        const float gap = 16f;
                        clear.xMin -= gap;
                        clear.xMax += gap;
                        clear.yMin -= gap;
                        clear.yMax += gap;
                        if (passing.Overlaps(clear))
                            Assert.Fail($"The passing satellite clears {area.name}, including its sprite size and drift. " +
                                $"Satellite: {passing}. Protected: " +
                                string.Join("; ", protectedAreas.Select(r => $"{r.name}: {Bounds(r)}")));
                    }
                    yield return null;
                }
                Assert.Greater(rightmost - leftmost, 1f, "The clearance check follows a moving satellite.");
                var satelliteSprite = satellite.GetComponent<Image>().sprite;
                Assert.AreEqual(satelliteSprite.rect.width / satelliteSprite.rect.height, Bounds(satellite).width / Bounds(satellite).height, 0.001f, "The satellite keeps its picture's shape.");
                Assert.AreEqual(62f, Bounds(satellite).width, 0.01f, "The normal sprite size is retained when it fits.");
                renderer.ReduceMotion = true;
                yield return null;
                var frozen = satellite.anchoredPosition;
                var frozenSize = satellite.sizeDelta;
                var frozenScale = satellite.localScale;
                yield return null;
                Assert.AreEqual(frozen, satellite.anchoredPosition);
                Assert.AreEqual(frozenSize, satellite.sizeDelta);
                Assert.AreEqual(frozenScale, satellite.localScale);
            }
            finally { Time.timeScale = before; }
        }

        [UnityTest]
        public IEnumerator HorizonPlanet_IsCentredBleedsPastBothEdgesAndKeepsItsShape([Values(false, true)] bool portrait,
            [Values(0f, 24f)] float safeInset)
        {
            GameLaunch.Setup = new GameSetup(2, seed: 7UL, openHands: true,
                seats: new[] { SeatKind.HumanPlayer, SeatKind.HumanPlayer });
            SceneManager.LoadScene(GameLaunch.GameScene);
            yield return null;
            yield return null;
            var playback = Object.FindFirstObjectByType<EventPlayer>();
            for (var elapsed = 0f; playback.IsPlaying && elapsed < 30f; elapsed += Time.unscaledDeltaTime) yield return null;
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var layout = Object.FindFirstObjectByType<DeviceLayout>();
            var width = portrait ? 720 : 1920;
            var height = portrait ? 1280 : 1080;
            layout.Simulate(portrait ? DevicePlatform.Mobile : DevicePlatform.Desktop, portrait ? 360f : 800f,
                new Vector2Int(width, height), new Rect(safeInset, safeInset, width - safeInset * 2f, height - safeInset * 2f));
            yield return null;
            Canvas.ForceUpdateCanvases();
            var horizon = Object.FindFirstObjectByType<PlanetHorizon>();
            var rim = (RectTransform)horizon.transform.Find("Planet rim");
            var backdrop = Bounds((RectTransform)horizon.transform);
            var planet = Bounds(rim);
            Assert.AreEqual(backdrop.center.x, planet.center.x, 0.5f, "The planet is centred, so its curve is symmetric.");
            Assert.LessOrEqual(planet.xMin, backdrop.xMin + 0.01f, "The planet bleeds past the left edge.");
            Assert.GreaterOrEqual(planet.xMax, backdrop.xMax - 0.01f, "The planet bleeds past the right edge.");
            Assert.AreEqual(backdrop.yMin, planet.yMin, 0.5f, "The planet rests on the bottom edge.");
            var sprite = rim.GetComponent<Image>().sprite;
            Assert.AreEqual(sprite.rect.width / sprite.rect.height, planet.width / planet.height, 0.01f,
                "The planet keeps its picture's shape: it is scaled evenly, never squeezed or slanted.");
        }

        [UnityTest]
        public IEnumerator HoloFloor_HasNoCloudImage()
        {
            GameLaunch.Setup = new GameSetup(2, seed: 7UL, openHands: true,
                seats: new[] { SeatKind.HumanPlayer, SeatKind.HumanPlayer });
            SceneManager.LoadScene(GameLaunch.GameScene);
            yield return null;
            yield return null;
            var playback = Object.FindFirstObjectByType<EventPlayer>();
            for (var elapsed = 0f; playback.IsPlaying && elapsed < 30f; elapsed += Time.unscaledDeltaTime) yield return null;
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            Assert.IsFalse(renderer.GetComponentsInChildren<Image>(true).Any(i => i.sprite != null && i.sprite.name.StartsWith("floor-nebula")),
                "No cloud picture lies behind the Holo Floor.");
        }

        [UnityTest]
        public IEnumerator AmbientSky_IsVisibleInBothLayouts_AndStopsUnderReduceMotion([Values(false, true)] bool portrait)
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
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var layout = Object.FindFirstObjectByType<DeviceLayout>();
            var width = portrait ? 720 : 1920;
            var height = portrait ? 1280 : 1080;
            layout.Simulate(portrait ? DevicePlatform.Mobile : DevicePlatform.Desktop, portrait ? 360f : 800f,
                new Vector2Int(width, height), new Rect(0f, 0f, width, height));
            yield return null;
            var sky = Object.FindFirstObjectByType<PlanetHorizon>().transform.Find("Ambient sky");
            Assert.IsNotNull(sky, "The distant planet, moon, asteroids, comets and satellite fill the sky.");
            var pictures = sky.GetComponentsInChildren<Image>();
            // Portrait has no open sky for the passing satellite (the viewer's own Holo Floor band takes its strip), so it is hidden there.
            var satelliteParts = new[] { "Satellite", "Satellite light" };
            foreach (var name in new[] { "Ringed planet", "Ambient moon", "Asteroid 1", "Comet 1", "Comet 2", "Horizon glow" }
                .Concat(portrait ? new string[0] : satelliteParts))
                Assert.IsTrue(pictures.Any(image => image.name == name && image.isActiveAndEnabled && image.sprite != null), name);
            if (portrait)
                Assert.IsFalse(pictures.Any(image => satelliteParts.Contains(image.name)), "The passing satellite is hidden in portrait.");
            Assert.IsTrue(pictures.All(image => !image.raycastTarget), "The sky leaves every control reachable.");

            var parts = sky.GetComponentsInChildren<RectTransform>();
            renderer.ReduceMotion = false;
            var before = parts.Select(part => part.position).ToArray();
            yield return new WaitForSecondsRealtime(0.3f);
            Assert.IsTrue(parts.Where((part, i) => Vector3.Distance(before[i], part.position) > 0.05f).Any(),
                "Ambient objects drift while motion is enabled.");

            renderer.ReduceMotion = true;
            yield return null;
            var positions = parts.Select(part => part.position).ToArray();
            var rotations = parts.Select(part => part.localRotation).ToArray();
            var scales = parts.Select(part => part.localScale).ToArray();
            var colours = pictures.Select(picture => picture.color).ToArray();
            yield return new WaitForSecondsRealtime(0.3f);
            for (var i = 0; i < parts.Length; i++)
            {
                Assert.AreEqual(positions[i], parts[i].position, parts[i].name);
                Assert.AreEqual(rotations[i], parts[i].localRotation, parts[i].name);
                Assert.AreEqual(scales[i], parts[i].localScale, parts[i].name);
            }
            CollectionAssert.AreEqual(colours, pictures.Select(picture => picture.color).ToArray(),
                "The satellite light and all glows also stop changing.");
        }

        [UnityTest]
        public IEnumerator DeckPlayedPileAndThrusterKey_ReplaceThePilesAndEndTurn()
        {
            GameLaunch.Setup = new GameSetup(2, new[] { "Ada", "Grace" }, seed: 7UL, openHands: true, seats: new[] { SeatKind.HumanPlayer, SeatKind.HumanPlayer });
            SceneManager.LoadScene(GameLaunch.GameScene);
            yield return null;
            yield return null;
            var playback = Object.FindFirstObjectByType<EventPlayer>();
            for (var elapsed = 0f; playback.IsPlaying && elapsed < 30f; elapsed += Time.unscaledDeltaTime) yield return null;
            Assert.IsFalse(playback.IsPlaying);
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            Assert.IsNotNull(renderer.DrawPile.Find("Deck card"), "The draw pile is a deck.");
            Assert.IsNotNull(renderer.PlayedPile.Find("Empty played pile"), "The empty Played Pile is a dashed outline.");
            var warp = renderer.GetComponentsInChildren<Button>().Single(b => b.name == "EndTurn");
            Assert.IsNotNull(warp.transform.Find("Thruster"));
            Assert.IsTrue(renderer.GetComponentsInChildren<TMP_Text>().Any(t => t.text == "DECK"));
            Assert.IsFalse(renderer.HandOf(new PlayerId(0)).GetComponentsInChildren<Image>().Any(i => i.name == "Background"));
            warp.onClick.Invoke();
            yield return null;
            Assert.That(renderer.TurnText.GetComponent<TMP_Text>().text, Does.Contain("GRACE"));
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var won = Scenarios.Find(Scenarios.OneMoveFromWinning).CreateGame();
            renderer.Render(HotSeatSession.Start(won, openHands: true).Screen, false);
            yield return null;
            Assert.AreEqual("SYSTEMS 2 / 3", renderer.SystemsCount.text);
            var player = new PlayerId(0);
            var draco = won.ViewFor(player).Hand.Single(c => c.Definition.Id == "planet.draco");
            Assert.IsTrue(won.Execute(new PlacePlanet(player, draco.InstanceId, StarSystemId.Draco)).Accepted);
            renderer.Render(HotSeatSession.Start(won, openHands: true).Screen, false);
            yield return null;
            Assert.AreEqual("SYSTEMS 3 / 3", renderer.SystemsCount.text);

        }
    }
}
