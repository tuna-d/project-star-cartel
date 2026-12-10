using System.Collections;
using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;
using StarCartel.Presentation;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace StarCartel.Tests
{
    /// <summary>The Tutorial Game as a player meets it: the main menu entry, the first-launch offer, the coach note and the end panel.</summary>
    public class TutorialGameScreenTests : PlayModeInputFixture
    {
        private GameSetup _lastSetup;
        private string _playerName;
        private bool _tutorialOffered;

        public override void Setup()
        {
            base.Setup();
            _lastSetup = GameLaunch.Setup;
            _playerName = GameLaunch.Settings.PlayerName;
            _tutorialOffered = GameLaunch.Settings.TutorialOffered;
            GameLaunch.Setup = null;
        }

        public override void TearDown()
        {
            GameLaunch.Setup = _lastSetup;
            GameLaunch.Settings.PlayerName = _playerName;
            GameLaunch.Settings.TutorialOffered = _tutorialOffered;
            GameLaunch.SaveSettings();
            var fade = Object.FindFirstObjectByType<ScreenFade>();
            if (fade != null) Object.DestroyImmediate(fade.gameObject);
            base.TearDown();
        }

        private static Button ButtonLabelled(string label) => Object.FindObjectsByType<Button>(FindObjectsSortMode.None)
            .First(b => b.isActiveAndEnabled && b.LabelText() == label);

        private IEnumerator Click(Mouse mouse, RectTransform target)
        {
            Set(mouse.position, RectTransformUtility.WorldToScreenPoint(null, target.TransformPoint(target.rect.center)));
            yield return null;
            Press(mouse.leftButton);
            yield return null;
            Release(mouse.leftButton);
            yield return null;
            yield return null;
        }

        private static IEnumerator OpenMenu()
        {
            var previous = Object.FindFirstObjectByType<MainMenuScreen>();
            SceneManager.LoadScene(GameLaunch.MainMenuScene);
            yield return PlayModeWait.Until(() =>
            {
                var shown = Object.FindFirstObjectByType<MainMenuScreen>();
                return shown != null && shown != previous && GameObject.Find("Mission tab") != null;
            }, "the main menu to be drawn");
        }

        private static void ResetInputModule()
        {
            var module = Object.FindFirstObjectByType<InputSystemUIInputModule>();
            module.enabled = false;
            module.enabled = true;
        }

        private static IEnumerator WaitForGameScene()
        {
            yield return PlayModeWait.Until(() => SceneManager.GetActiveScene().name == GameLaunch.GameScene && !ScreenFade.IsFading,
                "the game scene to open");
        }

        [UnityTest]
        public IEnumerator TheMainMenuEntry_StartsTheTutorialGame()
        {
            GameLaunch.Settings.TutorialOffered = true;
            yield return OpenMenu();
            var mouse = InputSystem.AddDevice<Mouse>();
            ResetInputModule();

            yield return Click(mouse, (RectTransform)ButtonLabelled("TUTORIAL GAME").transform);
            yield return WaitForGameScene();

            Assert.IsNull(GameLaunch.Setup, "The tutorial is separate from the last real match.");
            yield return PlayModeWait.Until(() => Object.FindFirstObjectByType<ScreenRenderer>() is ScreenRenderer r && r.ShowsCoach,
                "the coach note of the first step");
            Assert.IsTrue(GameLaunch.Settings.TutorialOffered, "Starting the Tutorial Game counts as the offer taken.");
        }

        [UnityTest]
        public IEnumerator TheMainMenuEntry_FitsOnScreen([Values(false, true)] bool portrait)
        {
            GameLaunch.Settings.TutorialOffered = true;
            yield return OpenMenu();
            var menu = Object.FindFirstObjectByType<MainMenuScreen>();
            var canvas = menu.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var root = (RectTransform)canvas.transform;
            root.sizeDelta = portrait ? new Vector2(720f, 1280f) : new Vector2(1920f, 1080f);
            root.localScale = Vector3.one;
            Canvas.ForceUpdateCanvases();
            menu.Rebuild();
            yield return null;
            Canvas.ForceUpdateCanvases();

            var button = (RectTransform)ButtonLabelled("TUTORIAL GAME").transform;
            var corners = new Vector3[4];
            button.GetWorldCorners(corners);
            Assert.GreaterOrEqual(corners[0].x, 0f, "The button's left edge is on screen.");
            Assert.LessOrEqual(corners[2].x, root.sizeDelta.x, "The button's right edge is on screen.");
            foreach (var other in new[] { "CREDITS", "HOW TO PLAY", "SETTINGS" })
            {
                var neighbour = new Vector3[4];
                ((RectTransform)ButtonLabelled(other).transform).GetWorldCorners(neighbour);
                var apart = corners[2].x <= neighbour[0].x || neighbour[2].x <= corners[0].x
                    || corners[0].y >= neighbour[1].y || neighbour[0].y >= corners[1].y;
                Assert.IsTrue(apart, $"TUTORIAL GAME does not overlap {other}.");
            }
        }

        [UnityTest]
        public IEnumerator TheFirstLaunch_OffersTheTutorialGame_OnceAndOnlyOnce()
        {
            GameLaunch.Settings.TutorialOffered = false;
            yield return OpenMenu();
            var mouse = InputSystem.AddDevice<Mouse>();
            ResetInputModule();

            yield return PlayModeWait.Until(() => GameObject.Find("Tutorial offer") != null, "the first-launch offer");
            Assert.IsTrue(GameLaunch.Settings.TutorialOffered, "The offer is remembered as soon as it shows.");
            yield return Click(mouse, (RectTransform)ButtonLabelled("NOT NOW").transform);
            yield return PlayModeWait.Until(() => GameObject.Find("Tutorial offer") == null, "the offer to close");

            yield return OpenMenu();
            yield return null;
            Assert.IsNull(GameObject.Find("Tutorial offer"), "The next visit to the menu does not offer it again.");
        }

        [UnityTest]
        public IEnumerator TheFirstLaunchOffer_CanStartTheTutorialGame()
        {
            GameLaunch.Settings.TutorialOffered = false;
            yield return OpenMenu();
            var mouse = InputSystem.AddDevice<Mouse>();
            ResetInputModule();
            yield return PlayModeWait.Until(() => GameObject.Find("Tutorial offer") != null, "the first-launch offer");

            yield return Click(mouse, (RectTransform)ButtonLabelled("PLAY THE TUTORIAL GAME").transform);
            yield return WaitForGameScene();

            yield return PlayModeWait.Until(() => Object.FindFirstObjectByType<ScreenRenderer>() is ScreenRenderer r && r.ShowsCoach,
                "the coach note of the first step");
        }

        [UnityTest]
        public IEnumerator TheTutorialGame_ShowsTheCoachNote_AndNoTip()
        {
            GameLaunch.Setup = GameSetup.ForTutorialGame("Ada");
            yield return PlayModeWait.OpenGameScene();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();

            yield return PlayModeWait.Until(() => renderer.ShowsCoach, "the coach note");

            var glass = renderer.OverlayArea.Find("Coach/Glass").GetComponent<UnityEngine.UI.Image>();
            Assert.AreSame(Surfaces.LedgerGlass, glass.sprite, "The coach uses the shared modal glass.");
            Assert.IsFalse(renderer.ShowsTip);
            Assert.IsFalse(renderer.ShowsTutorialComplete);
        }

        /// <summary>The card each of the twelve steps plays, by definition id; null where the step presses a control (End Turn, payment, shields).</summary>
        private static readonly string[] StepCards =
        {
            "planet.draco", "money.2", null, "tax.regional.draco-andromeda", "money.3", null, null, null, null,
            "dual.andromeda-orion", "action.spy-satellite", "planet.draco",
        };

        private static Rect Bounds(RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            return Rect.MinMaxRect(corners.Min(c => c.x), corners.Min(c => c.y), corners.Max(c => c.x), corners.Max(c => c.y));
        }

        [UnityTest]
        public IEnumerator TheCoach_LeavesPauseAndLogVisible(
            [Values(false, true)] bool tallWindow,
            [Values(TextSize.Percent100, TextSize.Percent115, TextSize.Percent130)] TextSize textSize)
        {
            var previousTextSize = GameLaunch.Settings.TextSize;
            try
            {
                    GameLaunch.Settings.TextSize = textSize;
                    GameLaunch.ApplyTextSettings();
                    GameLaunch.Setup = GameSetup.ForTutorialGame("Ada");
                    yield return PlayModeWait.OpenGameScene();
                    Object.FindFirstObjectByType<GameScreen>().enabled = false;
                    var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
                    renderer.ReduceMotion = true;
                    renderer.HandSways = false;
                    var layout = renderer.GetComponent<DeviceLayout>();
                    var canvas = renderer.GetComponent<Canvas>();
                    var window = tallWindow ? new Vector2Int(551, 900) : new Vector2Int(1920, 1080);
                    canvas.renderMode = RenderMode.WorldSpace;
                    layout.Simulate(DevicePlatform.Desktop, Mathf.Min(window.x, window.y), window, new Rect(0f, 0f, window.x, window.y));
                    var scaler = renderer.GetComponent<CanvasScaler>();
                    var reference = scaler.referenceResolution;
                    var scale = Mathf.Exp(Mathf.Lerp(Mathf.Log(window.x / reference.x), Mathf.Log(window.y / reference.y), scaler.matchWidthOrHeight));
                    var root = (RectTransform)canvas.transform;
                    root.sizeDelta = (Vector2)window / scale;
                    root.localScale = Vector3.one;
                    Canvas.ForceUpdateCanvases();

                    var menu = TutorialWalkthrough.PlayToTheEnd(0);
                    menu.SelectCard(menu.Screen.View.Hand.First(c => c.Definition.Id == "planet.draco").InstanceId);
                    Assert.That(menu.Screen.PlayOptions, Is.Not.Empty);
                    var paying = TutorialWalkthrough.PlayToTheEnd(6);
                    Assert.That(paying.Screen.ViewerPays, Is.True);
                    var pause = (RectTransform)layout.GetComponentsInChildren<Button>().Single(b => b.name == "Pause").transform;
                    var log = (RectTransform)ButtonLabelled("LOG").transform;

                    foreach (var screen in new[] { menu.Screen, paying.Screen })
                    {
                        var previous = renderer.OverlayArea.Find("Coach");
                        renderer.Render(screen, false);
                        yield return PlayModeWait.Until(() => renderer.OverlayArea.Find("Coach") is RectTransform note && note != previous,
                            "the coach for the new step to be drawn");
                        Canvas.ForceUpdateCanvases();
                        var coach = (RectTransform)renderer.OverlayArea.Find("Coach");
                        var area = Bounds(coach);
                        var label = $"step {screen.Coach.Number}, {window.x} × {window.y}, {textSize}";
                        var pauseArea = Bounds(pause);
                        if (layout.Layout == ScreenLayout.Landscape)
                            Assert.That(area.xMin, Is.GreaterThanOrEqualTo(pauseArea.xMax), $"The landscape coach starts to the right of Pause: {label}");
                        Assert.That(area.Overlaps(pauseArea), Is.False, $"The coach leaves Pause visible: {label}");
                        Assert.That(area.Overlaps(Bounds(log)), Is.False, $"The coach leaves the LOG pill visible: {label}");
                        foreach (var counter in renderer.GetComponentsInChildren<RectTransform>().Where(r => r.name == "Hand pip strip" || r.name == ScreenRenderer.HandButtonName))
                            Assert.That(area.Overlaps(Bounds(counter)), Is.False, $"The coach leaves the HAND counter visible: {label}");
                        Assert.That(coach.GetComponentsInChildren<Graphic>(true).All(g => !g.raycastTarget), Is.True,
                            $"The coach passes clicks through: {label}");
                    }
                }
                finally
                {
                    GameLaunch.Settings.TextSize = previousTextSize;
                    GameLaunch.ApplyTextSettings();
                }
            }

            [UnityTest]
            public IEnumerator TheCoach_NeverCoversAButtonOrMenuEntry_InAnyOfTheTwelveSteps(
                [Values("1920x1080", "1280x720", "720x1280", "552x900")] string window, [Values(TextSize.Percent100, TextSize.Percent130)] TextSize textSize)
            {
                var previousTextSize = GameLaunch.Settings.TextSize;
                GameLaunch.Settings.TextSize = textSize;
                GameLaunch.ApplyTextSettings();
                try
                {
                GameLaunch.Setup = GameSetup.ForTutorialGame("Ada");
                yield return PlayModeWait.OpenGameScene();
                Object.FindFirstObjectByType<GameScreen>().enabled = false;
                var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
                renderer.ReduceMotion = true;
                renderer.HandSways = false;
                var layout = renderer.GetComponent<DeviceLayout>();
                var canvas = renderer.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.WorldSpace;
                var size = window.Split('x');
                var width = int.Parse(size[0]);
                var height = int.Parse(size[1]);
                var portrait = height > width;
                renderer.OneCommPodAtATime = portrait;
                layout.Simulate(window == "720x1280" ? DevicePlatform.Mobile : DevicePlatform.Desktop, window == "720x1280" ? 360f : 800f,
                    new Vector2Int(width, height), new Rect(0f, 0f, width, height));
                var screenRect = (RectTransform)canvas.transform;
                var scaler = renderer.GetComponent<CanvasScaler>();
                var reference = scaler.referenceResolution;
                var scale = Mathf.Exp(Mathf.Lerp(Mathf.Log(width / reference.x), Mathf.Log(height / reference.y), scaler.matchWidthOrHeight));
                screenRect.sizeDelta = new Vector2(width, height) / scale;
                screenRect.localScale = Vector3.one;
                screenRect.position = Vector3.zero;
                yield return null;
                Canvas.ForceUpdateCanvases();

                var covered = new System.Collections.Generic.List<string>();
                for (var step = 1; step <= StepCards.Length; step++)
                {
                    var session = TutorialWalkthrough.PlayToTheEnd(step - 1);
                    var states = new System.Collections.Generic.List<(string, ScreenModel)> { ("open", session.Screen) };
                    if (StepCards[step - 1] is string id)
                    {
                        session.SelectCard(session.Screen.View.Hand.First(c => c.Definition.Id == id).InstanceId);
                        states.Add(("menu", session.Screen));
                        session.ChoosePlay(0);
                        states.Add(("chosen", session.Screen));
                        for (var i = 0; i < 2 && session.Screen.SelectableSystems.Count > 0; i++)
                        {
                            session.SelectSystem(session.Screen.SelectableSystems.First());
                            states.Add(("system", session.Screen));
                        }
                    }
                    foreach (var (name, screen) in states)
                    {
                        var label = $"step {step}, {name}, {(portrait ? "portrait" : "landscape")}";
                        if (name != "open" && screen.Coach == null) continue;
                        Assert.IsNotNull(screen.Coach, label);
                        renderer.Render(screen, false);
                        yield return null;
                        Canvas.ForceUpdateCanvases();
                        var note = renderer.GetComponentsInChildren<RectTransform>().First(r => r.name == "Coach");
                        var area = Bounds(note);
                        var choosing = screen.HighlightedCards.Count > 0 || screen.SelectableSystems.Count > 0 || screen.SelectablePlayers.Count > 0 || screen.Confirmation != null;
                        var pressable = renderer.GetComponentsInChildren<Selectable>().Select(b => b.transform)
                            .Concat(renderer.GetComponentsInChildren<CardView>().Where(c => c.transform.parent.name == "Column Vault").Select(c => c.transform))
                            // The HAND counter.
                            .Concat(renderer.GetComponentsInChildren<RectTransform>().Where(r => r.name == "Hand pip strip" || r.name == ScreenRenderer.HandButtonName))
                            // While a choice is open: the Tables' cards it picks from, and the whole Payment Ledger.
                            .Concat(renderer.GetComponentsInChildren<CardView>().Where(c => choosing && c.transform.parent.name.StartsWith("Column ") && c.transform.parent.name != "Column Vault")
                                .Select(c => c.transform))
                            .Concat(screen.ViewerPays && renderer.Ledger != null ? new Transform[] { renderer.Ledger.Root } : new Transform[0]);
                        foreach (var control in pressable)
                        {
                            // A ghost drawn for a motion takes no click.
                            var blocked = control.GetComponentsInParent<CanvasGroup>().Any(g => !g.blocksRaycasts);
                            // The Comm Pods cannot be used during a choice, so the strip over them covers no control.
                            var underStrip = portrait && control.parent.name == "Opponents" && area.yMin >= screenRect.rect.yMax - GameAreas.PortraitCommPodsBottom - 0.5f;
                            if (!control.gameObject.activeInHierarchy || blocked || underStrip || control.IsChildOf(note)) continue;
                            var other = Bounds((RectTransform)control);
                            if (other.Overlaps(area)) covered.Add($"{control.name} [{control.parent.name}] {other} lies under the coach {area}: {label}");
                        }
                        Assert.IsTrue(note.GetComponentsInChildren<Graphic>(true).All(g => !g.raycastTarget), $"The coach takes no click: {label}");
                        if (portrait && (screen.PlayOptions.Count > 0 || screen.ViewerPays))
                            Assert.GreaterOrEqual(area.yMin, screenRect.rect.yMax - GameAreas.PortraitCommPodsBottom - 0.5f, $"The coach is a strip over the Comm Pods: {label}");
                    }
                }
                Assert.IsEmpty(covered, string.Join(System.Environment.NewLine, covered));
            }
            finally
            {
                GameLaunch.Settings.TextSize = previousTextSize;
                GameLaunch.ApplyTextSettings();
            }
        }

        private IEnumerator OpenTutorialAt(string window)
        {
            GameLaunch.Setup = GameSetup.ForTutorialGame("Ada");
            yield return PlayModeWait.OpenGameScene();
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            renderer.HandSways = false;
            var layout = renderer.GetComponent<DeviceLayout>();
            var canvas = renderer.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var size = window.Split('x');
            var width = int.Parse(size[0]);
            var height = int.Parse(size[1]);
            renderer.OneCommPodAtATime = height > width;
            layout.Simulate(window == "720x1280" ? DevicePlatform.Mobile : DevicePlatform.Desktop, window == "720x1280" ? 360f : 800f,
                new Vector2Int(width, height), new Rect(0f, 0f, width, height));
            var scaler = renderer.GetComponent<CanvasScaler>();
            var reference = scaler.referenceResolution;
            var scale = Mathf.Exp(Mathf.Lerp(Mathf.Log(width / reference.x), Mathf.Log(height / reference.y), scaler.matchWidthOrHeight));
            var screenRect = (RectTransform)canvas.transform;
            screenRect.sizeDelta = new Vector2(width, height) / scale;
            screenRect.localScale = Vector3.one;
            screenRect.position = Vector3.zero;
            yield return null;
            Canvas.ForceUpdateCanvases();
        }

        [UnityTest]
        public IEnumerator InPortrait_DuringAChoice_TheCoachIsAOneLineStripOverTheCommPods_AndStaysTheStripAfter([Values("720x1280", "552x900")] string window)
        {
            yield return OpenTutorialAt(window);
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            renderer.ReduceMotion = true;
            var canvasRect = (RectTransform)renderer.GetComponent<Canvas>().transform;

            var session = TutorialWalkthrough.PlayToTheEnd(10);
            var open = session.Screen;
            session.SelectCard(session.Screen.View.Hand.First(c => c.Definition.Id == "action.spy-satellite").InstanceId);
            session.ChoosePlay(0);
            var choosing = session.Screen;
            Assert.IsEmpty(choosing.PlayOptions, "the play menu is closed: a choice is open");
            renderer.Render(choosing, false);
            yield return null;
            Canvas.ForceUpdateCanvases();

            var strip = (RectTransform)renderer.OverlayArea.Find("Coach");
            var area = Bounds(strip);
            Assert.GreaterOrEqual(area.yMin, canvasRect.rect.yMax - GameAreas.PortraitCommPodsBottom - 0.5f, "The strip stays within the Comm Pods' band");
            Assert.GreaterOrEqual(area.yMax, canvasRect.rect.yMax - GameAreas.PortraitCommPodsBottom, "The strip starts in the Comm Pods' band");
            Assert.LessOrEqual(area.yMax, canvasRect.rect.yMax + 0.5f, "The strip is on the screen");
            var text = string.Concat(strip.GetComponentsInChildren<TMPro.TMP_Text>().Select(t => t.text));
            StringAssert.Contains("STEP 11 OF 12", text);
            StringAssert.Contains("Spy Satellite", text);
            var words = strip.Find("Body").GetComponent<TMPro.TMP_Text>();
            words.ForceMeshUpdate();
            Assert.AreEqual(1, strip.GetComponentsInChildren<TMPro.TMP_Text>().Count(t => !string.IsNullOrEmpty(t.text)), "The heading and the instruction share one line of text.");
            Assert.LessOrEqual(words.textInfo.lineCount, 2, "A strip never takes more than two lines.");
            Assert.GreaterOrEqual(words.fontSize, Tokens.Type.Interface(11f), "The strip's words stay readable.");
            Assert.Less(area.height, 2f * words.fontSize * 2f + 24f, "The strip is a compact band, not a note.");

            session.Cancel();
            renderer.Render(session.Screen, false);
            yield return null;
            Canvas.ForceUpdateCanvases();
            var back = Bounds((RectTransform)renderer.OverlayArea.Find("Coach"));
            Assert.GreaterOrEqual(back.yMin, canvasRect.rect.yMax - GameAreas.PortraitCommPodsBottom - 0.5f, "With the choice closed the coach is still the strip over the Comm Pods");
            Assert.IsNotNull(open.Coach);
        }

        [UnityTest]
        public IEnumerator ARefusedMove_ShakesTheCoachAndFlashesItsInstruction_OnlyTheFlashWithReduceMotion([Values(false, true)] bool reduceMotion)
        {
            yield return OpenTutorialAt("1920x1080");
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            renderer.ReduceMotion = reduceMotion;

            var session = TutorialWalkthrough.PlayToTheEnd(0);
            renderer.Render(session.Screen, false);
            yield return null;
            Assert.IsNull(renderer.OverlayArea.Find("Coach").GetComponent<CoachNudge>(), "No nudge before a refusal");

            session.EndTurn();
            Assert.AreEqual(1, session.Screen.CoachRefusals);
            renderer.Render(session.Screen, false);
            yield return null;
            var nudge = renderer.OverlayArea.Find("Coach").GetComponent<CoachNudge>();
            Assert.IsNotNull(nudge, "A refused move nudges the coach");
            Assert.IsTrue(nudge.Flashing, "The instruction flashes");
            Assert.AreEqual(!reduceMotion, nudge.Shaking, "The coach shakes unless Reduce Motion is on");

            yield return PlayModeWait.Until(() => !nudge.Flashing && !nudge.Shaking, "the nudge to end");
            renderer.Render(session.Screen, false);
            yield return null;
            Assert.IsFalse(renderer.OverlayArea.Find("Coach").GetComponent<CoachNudge>() is { } again && again.Flashing, "A redraw without a new refusal does not flash again");
        }

        [UnityTest]
        public IEnumerator AtThePaymentStep_TheTutorialPaysOnTheSheet_AndARefusedPayShakesTheCoach()
        {
            yield return OpenTutorialAt("1920x1080");
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            renderer.ReduceMotion = false;
            // The test's own session answers the sheet; the scene's game screen is not listening.
            foreach (var name in new[] { nameof(ScreenRenderer.CardClicked), nameof(ScreenRenderer.Confirmed) })
                typeof(ScreenRenderer).GetField(name, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(renderer, null);
            var session = TutorialWalkthrough.PlayToTheEnd(6);
            renderer.CardClicked += session.ClickCard;
            renderer.Confirmed += session.Confirm;
            renderer.Render(session.Screen, false);
            yield return PlayModeWait.Until(() => renderer.Sheet != null, "the Payment Sheet of the payment step");
            Canvas.ForceUpdateCanvases();

            Assert.IsNotNull(session.Screen.Coach, "The coach is on the payment step.");
            Assert.IsTrue(renderer.ShowsCoach, "The coach note shows beside the sheet.");
            Assert.IsNull(renderer.Ledger, "The viewer pays on the Payment Sheet, not in a Ledger row.");
            Assert.AreEqual(0, session.Screen.CoachRefusals);

            // The Planet is needed to complete Draco: paying with it is refused, and the coach shakes.
            SheetTestSupport.CardOf(renderer, "planet.draco").GetComponent<CardPointer>()
                .OnPointerClick(new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current));
            renderer.Render(session.Screen, false);
            yield return null;
            var pay = SheetTestSupport.ButtonOf(renderer, "PAY");
            Assert.IsNotNull(pay, "PAY is on the sheet.");
            Assert.IsTrue(pay.interactable, "The Planet covers the Tax, so PAY can be pressed.");
            pay.onClick.Invoke();
            Assert.AreEqual(1, session.Screen.CoachRefusals, "A refused PAY counts as a refused move.");
            Assert.IsNotNull(session.Screen.Rejection);
            renderer.Render(session.Screen, false);
            yield return null;
            var nudge = renderer.OverlayArea.Find("Coach").GetComponent<CoachNudge>();
            Assert.IsNotNull(nudge, "The refused PAY nudges the coach.");
            Assert.IsTrue(nudge.Flashing, "Its instruction flashes.");
            Assert.IsTrue(nudge.Shaking, "And the coach shakes.");
            Assert.IsNotNull(renderer.Sheet, "The sheet stays open: nothing was paid.");
        }

        /// <summary>
        /// <see cref="OpenTutorialAt"/>, with the whole simulated screen shrunk to lie inside the game window and a camera that maps one
        /// world unit to one screen pixel, so the simulated mouse reaches the world-space canvas.
        /// </summary>
        private IEnumerator OpenTutorialForInputAt(string window)
        {
            yield return OpenTutorialAt(window);
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var canvas = renderer.GetComponent<Canvas>();
            var size = window.Split('x');
            var width = int.Parse(size[0]);
            var height = int.Parse(size[1]);
            var rect = (RectTransform)canvas.transform;
            var fit = Mathf.Min(1f, Mathf.Min(Screen.width / (float)width, Screen.height / (float)height));
            var scale = width / rect.sizeDelta.x;
            rect.localScale = new Vector3(fit * scale, fit * scale, 1f);
            rect.position = new Vector3(Screen.width / 2f, Screen.height / 2f, 0f);
            var camera = new GameObject("Phone screen camera", typeof(Camera)).GetComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = Screen.height / 2f;
            camera.transform.position = new Vector3(Screen.width / 2f, Screen.height / 2f, -100f);
            camera.clearFlags = CameraClearFlags.SolidColor;
            canvas.worldCamera = camera;
            yield return null;
            yield return null;
            Canvas.ForceUpdateCanvases();
        }

        /// <summary>The renderer's input goes to <paramref name="session"/> and every answer is drawn, as the game scene does with its own screen disabled.</summary>
        private static void Wire(ScreenRenderer renderer, HotSeatSession session)
        {
            // The game scene's own screen listens to the renderer too, with its own session: its handlers are removed so only this session answers.
            foreach (var name in new[] { "CardClicked", "CardDropped", "HandCardMoved" })
                typeof(ScreenRenderer).GetField(name, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(renderer, null);
            void Draw() => renderer.Render(session.Screen, false);
            renderer.CardClicked += id => { session.ClickCard(id); Draw(); };
            renderer.CardDropped += (id, zone) => { session.DropCard(id, zone); Draw(); };
            renderer.HandCardMoved += (id, index) => { session.MoveHandCard(id, index); Draw(); };
        }

        private static Vector2 CentreOf(RectTransform area) => RectTransformUtility.WorldToScreenPoint(null, area.TransformPoint(area.rect.center));

        /// <summary>A screen point on <paramref name="card"/> where the card itself is the first thing the pointer hits.</summary>
        private static Vector2 GrabPoint(RectTransform card)
        {
            var hits = new System.Collections.Generic.List<UnityEngine.EventSystems.RaycastResult>();
            var events = UnityEngine.EventSystems.EventSystem.current;
            foreach (var x in new[] { 0.5f, 0.2f, 0.1f, 0.8f })
            foreach (var y in new[] { 0.5f, 0.75f, 0.9f, 0.25f, 0.1f })
            {
                var local = new Vector2(card.rect.xMin + card.rect.width * x, card.rect.yMin + card.rect.height * y);
                var point = RectTransformUtility.WorldToScreenPoint(null, card.TransformPoint(local));
                hits.Clear();
                events.RaycastAll(new UnityEngine.EventSystems.PointerEventData(events) { position = point }, hits);
                if (hits.Count > 0 && hits[0].gameObject.transform.IsChildOf(card)) return point;
            }
            return CentreOf(card);
        }

        private IEnumerator DragTo(Mouse mouse, RectTransform card, Vector2 to)
        {
            var from = GrabPoint(card);
            Set(mouse.position, from);
            yield return null;
            Press(mouse.leftButton);
            yield return null;
            yield return null;
            for (var step = 1; step <= 10; step++)
            {
                Set(mouse.position, Vector2.Lerp(from, to, step / 10f));
                yield return null;
            }
            yield return null;
            Release(mouse.leftButton);
            yield return null;
            yield return null;
        }


        private IEnumerator ClickOn(Mouse mouse, RectTransform target)
        {
            Set(mouse.position, GrabPoint(target));
            yield return null;
            Press(mouse.leftButton);
            yield return null;
            Release(mouse.leftButton);
            yield return null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator AtStepOne_EveryRefusedMove_ShakesTheCoachAndFlashesItsInstruction_OnlyTheFlashWithReduceMotion(
            [Values("1920x1080", "552x900")] string window,
            [Values("END TURN", "a click on a dimmed card", "a drag of a dimmed card to nowhere", "a drop on the wrong zone")] string move,
            [Values(false, true)] bool reduceMotion)
        {
            yield return OpenTutorialForInputAt(window);
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            renderer.ReduceMotion = reduceMotion;
            var mouse = InputSystem.AddDevice<Mouse>();
            ResetInputModule();
            var session = TutorialWalkthrough.PlayToTheEnd(0);
            Wire(renderer, session);
            var endTurn = Object.FindObjectsByType<Button>(FindObjectsSortMode.None).Single(b => b.GetComponent<ThrusterKey>() != null);
            endTurn.onClick.RemoveAllListeners();
            endTurn.onClick.AddListener(() => { session.EndTurn(); renderer.Render(session.Screen, false); });
            renderer.Render(session.Screen, false);
            yield return null;
            Canvas.ForceUpdateCanvases();
            Assert.IsNull(renderer.OverlayArea.Find("Coach").GetComponent<CoachNudge>(), "No nudge before a refusal");
            var before = session.Screen.CoachRefusals;

            switch (move)
            {
                case "END TURN":
                    yield return ClickOn(mouse, (RectTransform)endTurn.transform);
                    break;
                case "a click on a dimmed card":
                    yield return ClickOn(mouse, (RectTransform)HandCard(renderer, "money.3").transform);
                    break;
                case "a drag of a dimmed card to nowhere":
                    yield return DragTo(mouse, (RectTransform)HandCard(renderer, "money.3").transform, CentreOf(renderer.OverlayArea));
                    break;
                default:
                    // The Draco is the step's card but has no Vault play: the Vault is the wrong place for it.
                    yield return DragTo(mouse, (RectTransform)HandCard(renderer, "planet.draco").transform, CentreOf(renderer.DropAreaOf(DropZone.Vault)));
                    break;
            }

            Assert.AreEqual(before + 1, session.Screen.CoachRefusals, $"{move} is counted as a refusal");
            var nudge = renderer.OverlayArea.Find("Coach").GetComponent<CoachNudge>();
            Assert.IsNotNull(nudge, $"{move} nudges the coach");
            Assert.IsNotNull(nudge, $"{move} nudges the coach");
            Assert.IsTrue(nudge.Flashing, "The instruction flashes");
            Assert.AreEqual(!reduceMotion, nudge.Shaking, "The coach shakes unless Reduce Motion is on");
        }

        [UnityTest]
        public IEnumerator InPortrait_AtEveryStep_TheCoachIsTheTopStrip_AndCoversNoneOfTheOwnHoloFloor(
            [Values("720x1280", "552x900")] string window, [Values(TextSize.Percent100, TextSize.Percent130)] TextSize textSize)
        {
            var previousTextSize = GameLaunch.Settings.TextSize;
            GameLaunch.Settings.TextSize = textSize;
            GameLaunch.ApplyTextSettings();
            try
            {
                yield return OpenTutorialAt(window);
                var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
                renderer.ReduceMotion = true;
                var canvasRect = (RectTransform)renderer.GetComponent<Canvas>().transform;
                var wrong = new System.Collections.Generic.List<string>();
                for (var step = 1; step <= 12; step++)
                {
                    var session = TutorialWalkthrough.PlayToTheEnd(step - 1);
                    renderer.Render(session.Screen, false);
                    yield return null;
                    Canvas.ForceUpdateCanvases();
                    var coach = Bounds((RectTransform)renderer.OverlayArea.Find("Coach"));
                    var floor = Bounds(renderer.DropAreaOf(DropZone.Table));
                    var top = canvasRect.rect.yMax;
                    if (coach.yMin < top - GameAreas.PortraitCommPodsBottom - 0.5f) wrong.Add($"step {step}: the coach reaches below the strip ({coach})");
                    if (coach.Overlaps(floor)) wrong.Add($"step {step}: the coach covers the own Holo Floor ({coach} over {floor})");
                    var text = renderer.OverlayArea.Find("Coach").GetComponentsInChildren<TMPro.TMP_Text>().Select(t => t.text).ToArray();
                    if (!string.Concat(text).Contains($"STEP {step} OF 12") || text.Any(t => t.Contains("TUTORIAL GAME"))) wrong.Add($"step {step}: not the strip's one line: {string.Join("|", text)}");
                }
                Assert.IsEmpty(wrong, string.Join(System.Environment.NewLine, wrong));
            }
            finally
            {
                GameLaunch.Settings.TextSize = previousTextSize;
                GameLaunch.ApplyTextSettings();
            }
        }

        [UnityTest]
        public IEnumerator InPortrait_AtStepTwelve_DraggingTheDracoOntoTheDracoGroup_CompletesTheStep(
            [Values("720x1280", "552x900")] string window, [Values(TextSize.Percent100, TextSize.Percent130)] TextSize textSize)
        {
            var previousTextSize = GameLaunch.Settings.TextSize;
            GameLaunch.Settings.TextSize = textSize;
            GameLaunch.ApplyTextSettings();
            try
            {
                yield return OpenTutorialForInputAt(window);
                var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
                renderer.ReduceMotion = true;
                var mouse = InputSystem.AddDevice<Mouse>();
                ResetInputModule();
                var session = TutorialWalkthrough.PlayToTheEnd(11);
                Assert.AreEqual(12, session.Screen.Coach.Number);
                var drops = new System.Collections.Generic.List<string>();
                renderer.CardDropped += (id, zone) => drops.Add(zone?.ToString() ?? "nowhere");
                Wire(renderer, session);
                renderer.Render(session.Screen, false);
                yield return null;
                Canvas.ForceUpdateCanvases();

                var draco = HandCard(renderer, "planet.draco");
                var group = renderer.DropAreaOf(DropZone.OfPlanetGroup(StarSystemId.Draco));
                Assert.IsNotNull(group, "The Draco Planet Group has a Drop Zone");
                var target = CentreOf(group);
                yield return DragTo(mouse, (RectTransform)draco.transform, target);

                session.PlaybackFinished();
                Assert.IsTrue(session.Screen.TutorialComplete,
                    $"Dropping the Draco on the Draco group completes the Tutorial Game; drops reported: [{string.Join(", ", drops)}]; target {target}");
            }
            finally
            {
                GameLaunch.Settings.TextSize = previousTextSize;
                GameLaunch.ApplyTextSettings();
            }
        }

        private IEnumerator ClickAt(Mouse mouse, RectTransform target, float x, float y)
        {
            var corners = new Vector3[4];
            target.GetWorldCorners(corners);
            var world = new Vector3(Mathf.Lerp(corners[0].x, corners[2].x, x), Mathf.Lerp(corners[0].y, corners[2].y, y), corners[0].z);
            Set(mouse.position, RectTransformUtility.WorldToScreenPoint(null, world));
            yield return null;
            Press(mouse.leftButton);
            yield return null;
            Release(mouse.leftButton);
        }

        private static CardView HandCard(ScreenRenderer renderer, string definitionId) =>
            renderer.HandOf(renderer.Viewer).GetComponentsInChildren<CardView>().FirstOrDefault(c => c.Definition.Id == definitionId);

        [UnityTest]
        public IEnumerator InStepTwo_AClickOnAnyPartOfPutInVault_PutsTheMoneyInTheVault([Values(0, 1, 2)] int point)
        {
            var (across, down) = new[] { (0.5f, 0.5f), (0.08f, 0.15f), (0.92f, 0.85f) }[point];
            GameLaunch.Setup = GameSetup.ForTutorialGame("Ada");
            yield return PlayModeWait.OpenGameScene();
            var mouse = InputSystem.AddDevice<Mouse>();
            ResetInputModule();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();

            yield return PlayModeWait.Until(() => HandCard(renderer, "planet.draco") != null && CoachSays("STEP 1 OF"), "step 1");
            yield return Click(mouse, (RectTransform)HandCard(renderer, "planet.draco").transform);
            yield return PlayModeWait.Until(() => CanBePressed(FindButton("Place in")), "the Place menu to be ready to press");
            yield return Click(mouse, (RectTransform)FindButton("Place in").transform);
            yield return PlayModeWait.Until(() => CoachSays("STEP 2 OF"), "step 2");

            yield return Click(mouse, (RectTransform)HandCard(renderer, "money.2").transform);
            yield return PlayModeWait.Until(() => CanBePressed(FindButton("Put in Vault")), "the play menu to be ready to press");
            yield return ClickAt(mouse, (RectTransform)FindButton("Put in Vault").transform, across, down);

            yield return PlayModeWait.Until(() => CoachSays("STEP 3 OF"), $"step 3 after a click at ({across}, {down}) on Put in Vault.");
        }

        /// <summary>Whether <paramref name="button"/> is there and takes clicks: the play menu's controls only do once the card has lifted into place.</summary>
        private static bool CanBePressed(Button button) => button != null && button.IsInteractable()
            && button.GetComponentsInParent<CanvasGroup>().All(g => g.blocksRaycasts);

        private static bool CoachSays(string text) => Object.FindObjectsByType<TMPro.TMP_Text>(FindObjectsSortMode.None)
            .Any(t => t.isActiveAndEnabled && t.text.Contains(text));

        private static Button FindButton(string labelStart) => Object.FindObjectsByType<Button>(FindObjectsSortMode.None)
            .FirstOrDefault(b => b.isActiveAndEnabled && b.LabelText()?.StartsWith(labelStart) == true);

        [UnityTest]
        public IEnumerator ARealGame_ShowsNoCoachNote()
        {
            GameLaunch.Setup = new GameSetup(Scenarios.Find(Scenarios.ScreenShowcase));
            yield return PlayModeWait.OpenGameScene();

            Assert.IsFalse(Object.FindFirstObjectByType<ScreenRenderer>().ShowsCoach);
        }

        [UnityTest]
        public IEnumerator WhenTheFirstSystemIsComplete_TheEndPanelOffersARealMatchOrTheMainMenu()
        {
            GameLaunch.Setup = GameSetup.ForTutorialGame("Ada");
            yield return PlayModeWait.OpenGameScene();
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();

            renderer.Render(TutorialWalkthrough.PlayToTheEnd().Screen, false);
            // The note the scene drew before is destroyed at the end of the frame.
            yield return null;
            Canvas.ForceUpdateCanvases();

            Assert.IsTrue(renderer.ShowsTutorialComplete);
            Assert.IsFalse(renderer.ShowsCoach);
            Assert.IsNotNull(ButtonLabelled("PLAY A REAL MATCH"));
            Assert.IsNotNull(ButtonLabelled("MAIN MENU"));
            Assert.IsNotNull(ButtonLabelled("Every card: How to Play → Reference"));
        }

        [UnityTest]
        public IEnumerator TheReferenceLink_OpensHowToPlayOnItsReferenceTab_AndClosingReturnsToTheEndPanel()
        {
            GameLaunch.Setup = GameSetup.ForTutorialGame("Ada");
            yield return PlayModeWait.OpenGameScene();
            yield return PlayModeWait.ForPlaybackToEnd();
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var pause = Object.FindFirstObjectByType<PauseScreen>();
            // Closing How to Play draws the game's own session again, so that session has to be at the end of the script.
            var finished = TutorialWalkthrough.PlayToTheEnd();
            typeof(GameScreen).GetField("_session", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .SetValue(Object.FindFirstObjectByType<GameScreen>(), finished);
            renderer.Render(finished.Screen, false);
            Canvas.ForceUpdateCanvases();

            ButtonLabelled("Every card: How to Play → Reference").onClick.Invoke();
            yield return null;
            Canvas.ForceUpdateCanvases();

            Assert.IsTrue(pause.IsPaused, "How to Play is open over the game.");
            Assert.AreEqual(HowToPlayTab.Reference, pause.HowToPlayTab);

            pause.Back();
            yield return null;

            Assert.IsFalse(pause.IsPaused);
            Assert.IsTrue(renderer.ShowsTutorialComplete, "Closing How to Play returns to the Tutorial complete panel.");
            Assert.IsNotNull(ButtonLabelled("PLAY A REAL MATCH"));
            Assert.IsNotNull(ButtonLabelled("MAIN MENU"));
        }

        [UnityTest]
        public IEnumerator PlayARealMatch_StartsANormalGameForTheSamePlayer()
        {
            GameLaunch.Setup = GameSetup.ForTutorialGame("Ada");
            yield return PlayModeWait.OpenGameScene();
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            renderer.Render(TutorialWalkthrough.PlayToTheEnd().Screen, false);
            Canvas.ForceUpdateCanvases();

            ButtonLabelled("PLAY A REAL MATCH").onClick.Invoke();
            yield return PlayModeWait.Until(() => SceneManager.GetActiveScene().name == GameLaunch.GameScene && !ScreenFade.IsFading
                && GameLaunch.Setup != null && !GameLaunch.Setup.IsTutorialGame, "the real match to open");

            Assert.IsFalse(GameLaunch.Setup.IsTutorialGame);
            Assert.AreEqual("Ada", GameLaunch.Setup.PlayerNames[0]);
            Assert.AreEqual(SeatKind.AIPlayer, GameLaunch.Setup.Seats[1]);
            yield return PlayModeWait.Until(() => Object.FindFirstObjectByType<ScreenRenderer>() is ScreenRenderer r
                && !r.ShowsCoach && r.HandOf(r.Viewer).GetComponentsInChildren<CardView>().Length > 0, "the real match to be drawn");
        }

        [UnityTest]
        public IEnumerator PlayARealMatch_ReusesTheLastSetupAndTheMenuShowsItOnReturn()
        {
            var remembered = new GameSetup(3, playerNames: new[] { "Ada", "Vex", "Nova" }, turnTimer: 90);
            GameLaunch.Setup = remembered;
            GameLaunch.Settings.TutorialOffered = true;
            yield return OpenMenu();
            ButtonLabelled("TUTORIAL GAME").onClick.Invoke();
            yield return WaitForGameScene();
            yield return PlayModeWait.ForPlaybackToEnd();
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var tutorial = Object.FindFirstObjectByType<ScreenRenderer>();
            tutorial.Render(TutorialWalkthrough.PlayToTheEnd().Screen, false);
            Canvas.ForceUpdateCanvases();

            ButtonLabelled("PLAY A REAL MATCH").onClick.Invoke();
            yield return PlayModeWait.Until(() => !ScreenFade.IsFading
                && Object.FindFirstObjectByType<ScreenRenderer>() is ScreenRenderer match && match != tutorial && !match.ShowsCoach,
                "the remembered match to open");
            Assert.AreSame(remembered, GameLaunch.Setup);
            GameLaunch.ToMainMenu();
            yield return PlayModeWait.Until(() => SceneManager.GetActiveScene().name == GameLaunch.MainMenuScene && !ScreenFade.IsFading,
                "the main menu to reopen");
            Assert.AreEqual("3", GameObject.Find("Player count").GetComponent<TMPro.TMP_Text>().text);
            Assert.AreEqual("Ada", GameObject.Find("Seat 1").GetComponentInChildren<TMPro.TMP_InputField>().text);
        }

        [UnityTest]
        public IEnumerator FromTheEndPanel_MainMenuLeavesForTheMenu()
        {
            GameLaunch.Setup = GameSetup.ForTutorialGame("Ada");
            yield return PlayModeWait.OpenGameScene();
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            renderer.Render(TutorialWalkthrough.PlayToTheEnd().Screen, false);
            Canvas.ForceUpdateCanvases();

            ButtonLabelled("MAIN MENU").onClick.Invoke();
            yield return PlayModeWait.Until(() => SceneManager.GetActiveScene().name == GameLaunch.MainMenuScene && !ScreenFade.IsFading,
                "the main menu to open");
        }
    }

    /// <summary>Plays the Tutorial Game's whole script at session level, as a person following the coach would.</summary>
    internal static class TutorialWalkthrough
    {
        private static int Hand(HotSeatSession session, string definitionId) =>
            session.Screen.View.Hand.First(c => c.Definition.Id == definitionId).InstanceId;

        private static void PlayOut(HotSeatSession session)
        {
            for (var guard = 0; session.Screen.AIStepDue && guard < 40; guard++)
            {
                session.StepAI();
                session.PlaybackFinished();
            }
        }

        private static void Play(HotSeatSession session, string definitionId)
        {
            session.SelectCard(Hand(session, definitionId));
            session.ChoosePlay(0);
            if (session.Screen.Confirmation != null) session.Confirm();
            session.PlaybackFinished();
            PlayOut(session);
        }

        private static void EndTurn(HotSeatSession session)
        {
            session.EndTurn();
            session.PlaybackFinished();
            PlayOut(session);
        }

        /// <summary>A Tutorial Game for "Ada" played up to <paramref name="steps"/> steps (all of them by default), the events of each played.</summary>
        public static HotSeatSession PlayToTheEnd(int steps = int.MaxValue)
        {
            var session = TutorialGame.Start("Ada");
            session.PlaybackFinished();
            var moves = new System.Action[]
            {
                () => Play(session, "planet.draco"),
                () => Play(session, "money.2"),
                () => EndTurn(session),
                () => Play(session, "tax.regional.draco-andromeda"),
                () => Play(session, "money.3"),
                () => EndTurn(session),
                () =>
                {
                    session.ClickCard(session.Screen.View.Vaults[new PlayerId(0)].First(c => c.Definition.Id == "money.2").InstanceId);
                    session.Confirm();
                    session.PlaybackFinished();
                    PlayOut(session);
                },
                () => EndTurn(session),
                () =>
                {
                    session.RaiseShields();
                    session.PlaybackFinished();
                    PlayOut(session);
                },
                () => Play(session, "dual.andromeda-orion"),
                () =>
                {
                    var planet = session.Screen.View.Tables[new PlayerId(1)].SelectMany(g => g.Cards).First(c => c.Definition.Id == "planet.cassiopeia");
                    session.SelectCard(Hand(session, "action.spy-satellite"));
                    session.ChoosePlay(0);
                    // Vex has one Planet to steal, so the play picks it by itself; clicking it again would clear it.
                    if (!session.Screen.TargetedCards.Contains(planet.InstanceId)) session.ClickCard(planet.InstanceId);
                    if (session.Screen.Confirmation != null) session.Confirm();
                    session.PlaybackFinished();
                    PlayOut(session);
                },
                () => Play(session, "planet.draco"),
            };
            for (var i = 0; i < moves.Length && i < steps; i++) moves[i]();
            return session;
        }
    }
}
