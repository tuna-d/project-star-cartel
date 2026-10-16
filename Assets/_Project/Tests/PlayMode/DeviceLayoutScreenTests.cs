using System.Collections;
using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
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
    /// The game screen picks the layout for the device and keeps every control inside the safe area. The device is
    /// simulated: the canvas is drawn to a texture of the device's window size, and the layout is told the platform,
    /// the screen's size in dp and the safe area.
    /// </summary>
    public class DeviceLayoutScreenTests : PlayModeInputFixture
    {
        private DeviceLayout _layout;
        private ScreenRenderer _renderer;

        [TearDown]
        public void Cleanup()
        {
            GameLaunch.Setup = null;
            if (_layout != null) _layout.StopSimulating();
        }

        private IEnumerator Open(int players = 3)
        {
            GameLaunch.Setup = new GameSetup(players, seed: 7UL);
            SceneManager.LoadScene(GameLaunch.GameScene);
            yield return null;
            yield return null;
            var playback = Object.FindFirstObjectByType<EventPlayer>();
            for (var waited = 0f; playback.IsPlaying && waited < 30f; waited += Time.unscaledDeltaTime) yield return null;
            Assert.IsFalse(playback.IsPlaying);
            yield return null;
            _layout = Object.FindFirstObjectByType<DeviceLayout>();
            _renderer = Object.FindFirstObjectByType<ScreenRenderer>();
        }

        /// <summary>
        /// Simulates the device and gives the canvas the shape of its window: the canvas is made a world-space canvas of the
        /// size the canvas scaler would give a window of this size, as the test runs without a screen of that shape.
        /// </summary>
        private IEnumerator SimulateDevice(DevicePlatform platform, float shorterSideDp, int width, int height, Rect safeArea)
        {
            var canvas = _layout.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            _layout.Simulate(platform, shorterSideDp, new Vector2Int(width, height), safeArea);
            var scaler = _layout.GetComponent<CanvasScaler>();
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
            yield return null;
        }
        private static Rect LocalBounds(RectTransform rect, RectTransform within)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            var local = corners.Select(c => (Vector2)within.InverseTransformPoint(c)).ToArray();
            return Rect.MinMaxRect(local.Min(c => c.x), local.Min(c => c.y), local.Max(c => c.x), local.Max(c => c.y));
        }

        private void AssertEveryControlInsideTheSafeArea()
        {
            var safe = _layout.SafeArea;
            var bounds = safe.rect;
            bool Inside(RectTransform rect) =>
                LocalBounds(rect, safe) is var r && r.xMin >= bounds.xMin - 1f && r.xMax <= bounds.xMax + 1f
                && r.yMin >= bounds.yMin - 1f && r.yMax <= bounds.yMax + 1f;

            foreach (var area in _layout.Areas.All)
            {
                Assert.Greater(area.rect.width, 0f, $"{area.name} has a width.");
                Assert.Greater(area.rect.height, 0f, $"{area.name} has a height.");
                Assert.IsTrue(Inside(area), $"{area.name} lies inside the safe area: {LocalBounds(area, safe)} within {bounds}.");
            }
            // Every button of the canvas, the overlays above the safe container (Handoff Screen, pause menu) included.
            foreach (var button in _layout.GetComponentsInChildren<Button>().Where(b => b.isActiveAndEnabled))
                Assert.IsTrue(Inside((RectTransform)button.transform), $"Button {button.name} lies inside the safe area: {LocalBounds((RectTransform)button.transform, safe)} within {bounds}.");
        }

        /// <summary>The dim or opaque backdrop of an overlay covers the whole screen, the notch included.</summary>
        private void AssertCoversTheWholeScreen(string backdropName)
        {
            var canvas = (RectTransform)_layout.transform;
            var backdrop = _layout.GetComponentsInChildren<Image>().Where(i => i.isActiveAndEnabled && i.name == backdropName).Select(i => i.rectTransform).ToArray();
            Assert.IsNotEmpty(backdrop, $"{backdropName} is shown.");
            var covered = LocalBounds(backdrop.Last(), canvas);
            Assert.LessOrEqual(covered.xMin, canvas.rect.xMin + 1f, backdropName);
            Assert.LessOrEqual(covered.yMin, canvas.rect.yMin + 1f, backdropName);
            Assert.GreaterOrEqual(covered.xMax, canvas.rect.xMax - 1f, backdropName);
            Assert.GreaterOrEqual(covered.yMax, canvas.rect.yMax - 1f, backdropName);
        }

        private void AssertTheGameIsShown(int opponents)
        {
            Assert.IsNotEmpty(_renderer.HandOf(new PlayerId(0)).GetComponentsInChildren<CardView>(), "The hand is shown.");
            for (var i = 1; i <= opponents; i++)
                Assert.AreNotEqual("Opponents", _renderer.TableOf(new PlayerId(i)).name, $"Opponent {i} has a panel.");
        }

        [UnityTest]
        public IEnumerator OnAComputer_TheGameStartsLandscape_AcrossTheWholeScreen()
        {
            yield return Open();

            Assert.AreEqual(ScreenLayout.Landscape, _layout.Layout);
            Assert.AreEqual(OrientationLock.None, _layout.Lock);
            Assert.AreEqual(new Rect(0f, 0f, 1f, 1f), _layout.SafeAreaFraction);
            Assert.AreEqual(DeviceLayout.LandscapeReference, _layout.GetComponent<CanvasScaler>().referenceResolution);
            Assert.IsFalse(_renderer.OneOrbAtATime, "Orbs open independently on a computer.");
            AssertTheGameIsShown(2);
        }

        [UnityTest]
        public IEnumerator OnAPhone_TheGameIsPortrait_LockedToPortrait_WithEveryControlInsideTheNotchSafeArea()
        {
            yield return Open();
            var notch = new Rect(0f, 60f, 1080f, 2340f - 60f - 100f);

            yield return SimulateDevice(DevicePlatform.Mobile, 360f, 1080, 2340, notch);

            Assert.AreEqual(ScreenLayout.Portrait, _layout.Layout);
            Assert.AreEqual(OrientationLock.Portrait, _layout.Lock);
            Assert.AreEqual(60f / 2340f, _layout.SafeAreaFraction.yMin, 0.0001f);
            Assert.AreEqual(1f - 100f / 2340f, _layout.SafeAreaFraction.yMax, 0.0001f);
            Assert.AreEqual(DeviceLayout.PortraitReference, _layout.GetComponent<CanvasScaler>().referenceResolution);
            Assert.IsTrue(_renderer.OneOrbAtATime, "Opening an orb closes the others on a phone.");
            AssertTheGameIsShown(2);
            AssertEveryControlInsideTheSafeArea();
        }

        [UnityTest]
        public IEnumerator AnOpenedPlayerOrb_KeepsItsDrawerInsideTheSafeArea_InBothLayouts()
        {
            yield return Open(5);
            var wide = new Rect(0f, 0f, 2560f, 1600f - 48f);
            yield return SimulateDevice(DevicePlatform.Mobile, 800f, 2560, 1600, wide);
            _renderer.ToggleOrb(new PlayerId(1));
            _renderer.ToggleOrb(new PlayerId(4));
            AssertEveryControlInsideTheSafeArea();
            AssertInsideTheSafeArea(_renderer.OrbDrawerOf(new PlayerId(1)));
            AssertInsideTheSafeArea(_renderer.OrbDrawerOf(new PlayerId(4)));

            yield return SimulateDevice(DevicePlatform.Web, 400f, 600, 1200, new Rect(0f, 0f, 600f, 1200f));
            var open = Enumerable.Range(1, 4).Select(i => new PlayerId(i)).Where(_renderer.IsOrbOpen).ToArray();
            Assert.LessOrEqual(open.Length, 1, "Portrait shows one drawer at a time, also after a switch from landscape.");
            _renderer.ToggleOrb(new PlayerId(4));
            AssertInsideTheSafeArea(_renderer.OrbDrawerOf(new PlayerId(4)));
            AssertEveryControlInsideTheSafeArea();
        }

        private void AssertInsideTheSafeArea(RectTransform rect)
        {
            Assert.IsNotNull(rect);
            var bounds = _layout.SafeArea.rect;
            var r = LocalBounds(rect, _layout.SafeArea);
            Assert.GreaterOrEqual(r.xMin, bounds.xMin - 1f, rect.name);
            Assert.LessOrEqual(r.xMax, bounds.xMax + 1f, rect.name);
            Assert.GreaterOrEqual(r.yMin, bounds.yMin - 1f, rect.name);
            Assert.LessOrEqual(r.yMax, bounds.yMax + 1f, rect.name);
        }

        [UnityTest]
        public IEnumerator OnAPhone_WithRoundedCornersAtTheSides_EveryControlStaysInsideTheSafeArea()
        {
            yield return Open(5);
            var rounded = new Rect(48f, 60f, 1080f - 96f, 2340f - 60f - 100f);

            yield return SimulateDevice(DevicePlatform.Mobile, 411f, 1080, 2340, rounded);

            Assert.AreEqual(ScreenLayout.Portrait, _layout.Layout);
            AssertTheGameIsShown(4);
            AssertEveryControlInsideTheSafeArea();
        }

        [UnityTest]
        public IEnumerator OnATablet_TheGameIsLandscape_LockedToLandscape_InsideTheSafeArea()
        {
            yield return Open();
            var safe = new Rect(0f, 0f, 2560f, 1600f - 48f);

            yield return SimulateDevice(DevicePlatform.Mobile, 800f, 2560, 1600, safe);

            Assert.AreEqual(ScreenLayout.Landscape, _layout.Layout);
            Assert.AreEqual(OrientationLock.Landscape, _layout.Lock);
            AssertTheGameIsShown(2);
            AssertEveryControlInsideTheSafeArea();
        }

        [UnityTest]
        public IEnumerator OnAPhone_TurningTheDeviceDoesNotReflowTheScreen()
        {
            yield return Open();
            var upright = new Rect(0f, 0f, 1080f, 2340f);
            yield return SimulateDevice(DevicePlatform.Mobile, 360f, 1080, 2340, upright);
            var version = _layout.Version;

            // The device reports a landscape window while a rotation is in flight; the locked layout holds.
            _layout.Simulate(DevicePlatform.Mobile, 360f, new Vector2Int(2340, 1080), new Rect(0f, 0f, 2340f, 1080f));
            yield return null;

            Assert.AreEqual(ScreenLayout.Portrait, _layout.Layout);
            Assert.AreEqual(OrientationLock.Portrait, _layout.Lock);
            Assert.AreEqual(version, _layout.Version, "Nothing about the screen changed.");
        }

        [UnityTest]
        public IEnumerator ResizingAWebWindow_SwitchesTheLayoutLive_AndTheGameKeepsWorking()
        {
            yield return Open();
            var wide = new Rect(0f, 0f, 1920f, 1080f);
            yield return SimulateDevice(DevicePlatform.Web, 400f, 1920, 1080, wide);
            Assert.AreEqual(ScreenLayout.Landscape, _layout.Layout);
            AssertTheGameIsShown(2);
            AssertEveryControlInsideTheSafeArea();

            yield return SimulateDevice(DevicePlatform.Web, 400f, 600, 1200, new Rect(0f, 0f, 600f, 1200f));
            Assert.AreEqual(ScreenLayout.Portrait, _layout.Layout);
            Assert.AreEqual(OrientationLock.None, _layout.Lock);
            AssertTheGameIsShown(2);
            AssertEveryControlInsideTheSafeArea();

            yield return SimulateDevice(DevicePlatform.Web, 400f, 1920, 1080, wide);
            Assert.AreEqual(ScreenLayout.Landscape, _layout.Layout);
            AssertTheGameIsShown(2);
            AssertEveryControlInsideTheSafeArea();
        }

        [UnityTest]
        public IEnumerator InPortrait_EveryPlayerCountFits_AndAWholeTableOfPlanetGroupsStaysInsideTheTableArea()
        {
            for (var players = 2; players <= 5; players++)
            {
                yield return Open(players);
                yield return SimulateDevice(DevicePlatform.Mobile, 360f, 1080, 2340, new Rect(0f, 0f, 1080f, 2340f));
                AssertTheGameIsShown(players - 1);
                AssertEveryControlInsideTheSafeArea();
            }

            yield return Open(2);
            yield return SimulateDevice(DevicePlatform.Mobile, 360f, 1080, 2340, new Rect(0f, 0f, 1080f, 2340f));
            var game = Scenarios.Find(Scenarios.PlanetsToPlace).CreateGame();
            _renderer.Render(HotSeatSession.Start(game, openHands: true).Screen, false);
            yield return null;
            var table = _renderer.TableOf(new PlayerId(0));
            var bounds = LocalBounds(table, _layout.SafeArea);
            Assert.AreEqual(2, _renderer.RailNodes.Count);
            foreach (var node in _renderer.RailNodes)
            {
                var nodeBounds = LocalBounds(node, _layout.SafeArea);
                Assert.GreaterOrEqual(nodeBounds.xMin, bounds.xMin - 1f, node.name);
                Assert.LessOrEqual(nodeBounds.xMax, bounds.xMax + 1f, node.name);
            }
        }

        private static void Redraw() => typeof(GameScreen).GetMethod("Redraw", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            .Invoke(Object.FindFirstObjectByType<GameScreen>(), null);

        /// <summary>A two-player game in which the viewer has placed five Planets of five Star Systems over two turns.</summary>
        private static Scenario FivePlanetGroups()
        {
            var definitions = DeckFactory.CreateDeck();
            var deck = Enumerable.Repeat(definitions.First(d => d.Id == "money.1"), 40).ToArray();
            var ids = new[] { "planet.lyra", "planet.draco", "planet.orion", "planet.phoenix", "planet.cygnus" };
            var seats = new[] { 0, 2, 4, 6, 8 };
            for (var i = 0; i < ids.Length; i++) deck[seats[i]] = definitions.First(d => d.Id == ids[i]);
            var viewer = new PlayerId(0);
            var systems = new[] { StarSystemId.Lyra, StarSystemId.Draco, StarSystemId.Orion, StarSystemId.Phoenix, StarSystemId.Cygnus };
            System.Func<Game, Command> Place(int i) => g => new PlacePlanet(viewer,
                g.ViewFor(viewer).Hand.First(c => c.Definition.Id == ids[i]).InstanceId, systems[i]);
            return new Scenario("Five Planet Groups", "Five Planet Groups on the Orbit Rail.", 2, deck, new System.Func<Game, Command>[]
            {
                Place(0), Place(1), Place(2), g => new EndTurn(viewer), g => new EndTurn(new PlayerId(1)), Place(3), Place(4),
            });
        }

        [UnityTest]
        public IEnumerator InPortrait_TheOrbitRailScrollsSideways_OnceItsNodesDoNotFit_WithTheWheelAndWithADrag()
        {
            GameLaunch.Setup = new GameSetup(FivePlanetGroups(), openHands: true, seats: new[] { SeatKind.HumanPlayer, SeatKind.HumanPlayer });
            SceneManager.LoadScene(GameLaunch.GameScene);
            yield return null;
            yield return null;
            _layout = Object.FindFirstObjectByType<DeviceLayout>();
            _renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            yield return SimulateDevice(DevicePlatform.Mobile, 360f, 1080, 2340, new Rect(0f, 0f, 1080f, 2340f));
            Redraw();
            yield return null;

            Assert.AreEqual(5, _renderer.RailNodes.Count);
            var scroll = _renderer.RailScroll;
            Assert.IsTrue(scroll.horizontal, "The nodes do not fit, so the rail scrolls.");
            Assert.IsFalse(scroll.vertical);
            Assert.Greater(scroll.content.rect.width, scroll.viewport.rect.width);
            scroll.horizontalNormalizedPosition = 0.5f;
            var start = scroll.content.anchoredPosition.x;

            var events = new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current) { scrollDelta = new Vector2(0f, -1f) };
            UnityEngine.EventSystems.ExecuteEvents.Execute(scroll.gameObject, events, UnityEngine.EventSystems.ExecuteEvents.scrollHandler);
            yield return null;
            var wheeled = scroll.content.anchoredPosition.x;
            Assert.AreNotEqual(start, wheeled, "The mouse wheel scrolls the rail sideways.");

            var drag = new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current)
                { button = UnityEngine.EventSystems.PointerEventData.InputButton.Left, position = new Vector2(500f, 500f), pressPosition = new Vector2(500f, 500f) };
            UnityEngine.EventSystems.ExecuteEvents.Execute(scroll.gameObject, drag, UnityEngine.EventSystems.ExecuteEvents.initializePotentialDrag);
            UnityEngine.EventSystems.ExecuteEvents.Execute(scroll.gameObject, drag, UnityEngine.EventSystems.ExecuteEvents.beginDragHandler);
            drag.position = new Vector2(380f, 500f);
            drag.delta = new Vector2(-120f, 0f);
            UnityEngine.EventSystems.ExecuteEvents.Execute(scroll.gameObject, drag, UnityEngine.EventSystems.ExecuteEvents.dragHandler);
            UnityEngine.EventSystems.ExecuteEvents.Execute(scroll.gameObject, drag, UnityEngine.EventSystems.ExecuteEvents.endDragHandler);
            Assert.AreNotEqual(wheeled, scroll.content.anchoredPosition.x, "A finger drag scrolls the rail.");

            var scrolled = scroll.content.anchoredPosition.x;
            Redraw();
            yield return null;
            Assert.AreEqual(scrolled, _renderer.RailScroll.content.anchoredPosition.x, 0.01f, "A redraw keeps the scroll.");
        }

        private RectTransform FreePart() => _renderer.GetComponentsInChildren<RectTransform>(true).Single(r => r.name == "Free part");

        [UnityTest]
        public IEnumerator InPortrait_WhenTheRailIsScrolledSoTheFreePartIsPartlyHidden_PickingUpACardScrollsItFullyIntoView()
        {
            GameLaunch.Setup = new GameSetup(FivePlanetGroups(), openHands: true, seats: new[] { SeatKind.HumanPlayer, SeatKind.HumanPlayer });
            SceneManager.LoadScene(GameLaunch.GameScene);
            yield return null;
            yield return null;
            _layout = Object.FindFirstObjectByType<DeviceLayout>();
            _renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            yield return SimulateDevice(DevicePlatform.Mobile, 360f, 1080, 2340, new Rect(0f, 0f, 1080f, 2340f));
            Redraw();
            yield return null;

            var scroll = _renderer.RailScroll;
            scroll.horizontalNormalizedPosition = 1f;
            var end = scroll.content.anchoredPosition;
            // Scrolled back a little, so only a sliver of the free cell shows at the right edge.
            scroll.content.anchoredPosition = end + new Vector2(110f, 0f);
            yield return null;
            yield return null;
            var free = FreePart();
            Assert.Less(free.rect.width, DropLights.MinHitSize, "Only part of the free cell shows.");

            _renderer.RevealRailFree();

            free = FreePart();
            Assert.GreaterOrEqual(free.rect.width, DropLights.MinHitSize, "The free part is at least a fingertip wide.");
            Assert.GreaterOrEqual(free.rect.height, DropLights.MinHitSize, "The free part is at least a fingertip tall.");
        }

        [UnityTest]
        public IEnumerator InLandscape_AFewNodesFitTheRail_WhichDoesNotScroll()
        {
            GameLaunch.Setup = new GameSetup(FivePlanetGroups(), openHands: true, seats: new[] { SeatKind.HumanPlayer, SeatKind.HumanPlayer });
            SceneManager.LoadScene(GameLaunch.GameScene);
            yield return null;
            yield return null;
            _layout = Object.FindFirstObjectByType<DeviceLayout>();
            _renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            yield return SimulateDevice(DevicePlatform.Desktop, 400f, 1920, 1080, new Rect(0f, 0f, 1920f, 1080f));

            Assert.AreEqual(5, _renderer.RailNodes.Count);
            Assert.IsFalse(_renderer.RailScroll.horizontal, "Five nodes fit the landscape rail.");
        }

        [UnityTest]
        public IEnumerator InPortrait_TheGameOverScreenKeepsItsButtonsInsideTheSafeArea()
        {
            yield return Open(2);
            yield return SimulateDevice(DevicePlatform.Mobile, 360f, 1080, 2340, new Rect(0f, 0f, 1080f, 2340f));
            var won = Scenarios.Find(Scenarios.OneMoveFromWinning).CreateGame();
            var player = new PlayerId(0);
            var draco = won.ViewFor(player).Hand.Single(c => c.Definition.Id == "planet.draco");
            Assert.IsTrue(won.Execute(new PlacePlanet(player, draco.InstanceId, StarSystemId.Draco)).Accepted);

            _renderer.Render(HotSeatSession.Start(won, openHands: true).Screen, false);
            yield return null;

            Assert.IsNotEmpty(_renderer.GetComponentsInChildren<Button>().Where(b => b.name == "PlayAgain"));
            AssertEveryControlInsideTheSafeArea();
        }

        [UnityTest]
        public IEnumerator OnAPhoneWithACutoutAtOneSide_TheHandoffScreenKeepsItsButtonInsideTheSafeArea_AndHidesTheWholeScreen()
        {
            yield return Open(2);
            yield return SimulateDevice(DevicePlatform.Mobile, 411f, 1080, 2340, new Rect(0f, 60f, 1080f - 240f, 2340f - 60f - 100f));

            _renderer.Render(HotSeatSession.Start(Scenarios.Find(Scenarios.PlanetsToPlace).CreateGame()).Screen, false);
            yield return null;

            Assert.IsNotEmpty(_layout.GetComponentsInChildren<Button>().Where(b => b.name == "Confirm"), "The Handoff Screen is shown.");
            AssertEveryControlInsideTheSafeArea();
            AssertCoversTheWholeScreen("Handoff cover");
        }

        [UnityTest]
        public IEnumerator OnAPhoneWithACutoutAtOneSide_ThePauseMenuKeepsItsButtonsInsideTheSafeArea_AndDimsTheWholeScreen()
        {
            yield return Open(2);
            yield return SimulateDevice(DevicePlatform.Mobile, 411f, 1080, 2340, new Rect(0f, 60f, 1080f - 240f, 2340f - 60f - 100f));

            var pause = Object.FindFirstObjectByType<PauseScreen>();
            pause.Open();
            yield return null;

            Assert.IsTrue(pause.IsPaused);
            Assert.IsNotEmpty(_layout.GetComponentsInChildren<Button>().Where(b => b.name != "Pause" && b.isActiveAndEnabled), "The pause menu has buttons.");
            AssertEveryControlInsideTheSafeArea();
            AssertCoversTheWholeScreen("Backdrop");
            pause.Back();
        }
    }
}
