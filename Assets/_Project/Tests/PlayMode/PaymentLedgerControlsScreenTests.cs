using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using StarCartel.Interaction;
using StarCartel.Presentation;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace StarCartel.Tests
{
    /// <summary>
    /// The Payment Sheet never lies over the Pause button or the LOG pill, in any window shape: the Tutorial Game's payment step
    /// (step 7) in a wide window, in a phone's portrait layout and in a 552 × 900 desktop window using the portrait layout. Its
    /// footer controls: Raise Shields is dimmed with the reason when it is not in hand, and Auto-Pick and Pay settle the debt.
    /// </summary>
    public class PaymentLedgerControlsScreenTests : PlayModeInputFixture
    {
        private bool _reduceMotionBefore;
        private bool _tipsBefore;

        [SetUp]
        public void RememberSettings()
        {
            _reduceMotionBefore = GameLaunch.Settings.ReduceMotion;
            _tipsBefore = GameLaunch.Settings.Tips.On;
        }

        [TearDown]
        public void ForgetSetup()
        {
            GameLaunch.Setup = null;
            GameLaunch.Settings.ReduceMotion = _reduceMotionBefore;
            GameLaunch.Settings.Tips.On = _tipsBefore;
        }

        public enum WindowShape { Wide, TallDesktop, Phone }

        private static (DevicePlatform platform, float dp, int width, int height) Window(WindowShape shape) => shape switch
        {
            WindowShape.Wide => (DevicePlatform.Desktop, 800f, 1920, 1080),
            WindowShape.TallDesktop => (DevicePlatform.Desktop, 552f, 552, 900),
            _ => (DevicePlatform.Mobile, 360f, 720, 1280),
        };

        [UnityTest]
        public IEnumerator AtTheTutorialPaymentStep_TheSheetLeavesThePauseButtonAndTheLogPillFree_AndBothTakeAClick(
            [Values(WindowShape.Wide, WindowShape.TallDesktop, WindowShape.Phone)] WindowShape shape)
        {
            GameLaunch.Settings.ReduceMotion = true;
            GameLaunch.Setup = GameSetup.ForTutorialGame("Ada");
            yield return PlayModeWait.OpenGameScene();
            var mouse = InputSystem.AddDevice<Mouse>();
            var module = Object.FindFirstObjectByType<InputSystemUIInputModule>();
            module.enabled = false;
            module.enabled = true;
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var layout = Object.FindFirstObjectByType<DeviceLayout>();

            var (platform, dp, width, height) = Window(shape);
            yield return UseWindow(layout, platform, dp, width, height);
            // The test draws the screen itself from here on.
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            renderer.OneCommPodAtATime = layout.Layout == ScreenLayout.Portrait;
            var session = TutorialWalkthrough.PlayToTheEnd(6);
            renderer.Render(session.Screen, false);
            yield return PlayModeWait.Until(() => renderer.Sheet != null, "the Payment Sheet to be drawn");
            Canvas.ForceUpdateCanvases();

            Assert.IsNotNull(renderer.Sheet, "The payment step shows the Payment Sheet.");
            var canvas = (RectTransform)layout.GetComponent<Canvas>().transform;
            var sheet = GameAreas.LocalRect(canvas, renderer.Sheet.Root);
            var pause = FindIn<Button>(renderer, "Pause");
            var log = FindIn<Button>(renderer, "Move Log pill");
            Assert.IsTrue(pause.gameObject.activeInHierarchy, $"The Pause button is shown: {shape}.");
            Assert.IsTrue(log.gameObject.activeInHierarchy, $"The LOG pill is shown: {shape}.");
            Assert.IsFalse(sheet.Overlaps(GameAreas.LocalRect(canvas, (RectTransform)pause.transform)),
                $"The Sheet {sheet} does not cover the Pause button: {shape}.");
            Assert.IsFalse(sheet.Overlaps(GameAreas.LocalRect(canvas, (RectTransform)log.transform)),
                $"The Sheet {sheet} does not lie under the LOG pill: {shape}.");
            if (layout.Layout == ScreenLayout.Portrait)
            {
                // While the viewer pays the row of Pause and the LOG pill moves up to the top and the sheet starts right under it.
                var rowFoot = Mathf.Min(GameAreas.LocalRect(canvas, (RectTransform)pause.transform).yMin, GameAreas.LocalRect(canvas, (RectTransform)log.transform).yMin);
                Assert.LessOrEqual(sheet.yMax, rowFoot + 0.5f, "In the portrait layout the sheet starts under the row of the Pause button and the LOG pill.");
            }

            Assert.AreSame(pause.gameObject, TopHit(Centre((RectTransform)pause.transform)), $"A click on Pause reaches it: {shape}.");
            Assert.AreSame(log.gameObject, TopHit(Centre((RectTransform)log.transform)), $"A click on the LOG pill reaches it: {shape}.");
            var moveLog = Object.FindFirstObjectByType<MoveLogView>();
            Assert.IsFalse(moveLog.IsOpen);
            yield return Click(mouse, Centre((RectTransform)log.transform), () => moveLog.IsOpen, "the Move Log to open");
            Assert.IsTrue(moveLog.IsOpen, $"Clicking the LOG pill opens the Move Log: {shape}.");
        }

        [UnityTest]
        public IEnumerator WithoutRaiseShieldsInHand_TheSheetDisablesTheButtonAndShowsWhy(
            [Values(WindowShape.Wide, WindowShape.TallDesktop, WindowShape.Phone)] WindowShape shape)
        {
            GameLaunch.Settings.ReduceMotion = true;
            var payment = Scenarios.Find(Scenarios.PaymentDue);
            var scenario = new Scenario(payment.Name, payment.Description, payment.PlayerCount, payment.Deck,
                payment.Script.Take(payment.Script.Count - 1).ToArray());
            GameLaunch.Setup = new GameSetup(scenario);
            yield return PlayModeWait.OpenGameScene();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var layout = Object.FindFirstObjectByType<DeviceLayout>();
            var (platform, dp, width, height) = Window(shape);
            yield return UseWindow(layout, platform, dp, width, height);
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var session = HotSeatSession.Start(scenario, openHands: true);
            session.ClickCard(session.Screen.View.Tables[session.Screen.Viewer].SelectMany(g => g.Cards)
                .First(c => c.Definition.Id == "planet.draco").InstanceId);
            renderer.Render(session.Screen, false);
            yield return PlayModeWait.Until(() => renderer.Sheet != null, "the Payment Sheet to be drawn");
            Canvas.ForceUpdateCanvases();

            var sheet = renderer.Sheet.Root;
            var shields = sheet.GetComponentsInChildren<Button>().Single(b => b.name == "RAISE SHIELDS");
            Assert.IsFalse(shields.IsInteractable());
            var reason = sheet.GetComponentsInChildren<TMP_Text>().SingleOrDefault(t => t.text == "Not in hand");
            Assert.IsNotNull(reason, "The Sheet explains why Raise Shields is disabled.");
            Assert.AreSame(reason, renderer.Sheet.RaiseShieldsReason);
            var buttonBounds = GameAreas.LocalRect(sheet, (RectTransform)shields.transform);
            var reasonBounds = GameAreas.LocalRect(sheet, reason.rectTransform);
            if (layout.Layout == ScreenLayout.Portrait)
                Assert.LessOrEqual(reasonBounds.yMax, buttonBounds.yMin + 0.5f, "The reason sits under Raise Shields.");
            else
                Assert.GreaterOrEqual(reasonBounds.yMin, buttonBounds.yMax - 0.5f, "The reason sits over Raise Shields.");
            var footer = GameAreas.LocalRect(sheet, renderer.Sheet.Footer);
            Assert.LessOrEqual(reasonBounds.yMax, footer.yMax + 0.5f, "The reason is inside the footer.");
            Assert.GreaterOrEqual(reasonBounds.yMin, footer.yMin - 0.5f, "The reason is inside the footer.");
        }

        [UnityTest]
        public IEnumerator AutoPickOnTheSheet_PicksCards_AndPaySettlesTheDebt(
            [Values(WindowShape.Wide, WindowShape.TallDesktop, WindowShape.Phone)] WindowShape shape)
        {
            GameLaunch.Settings.ReduceMotion = true;
            GameLaunch.Settings.Tips.On = false;
            var payment = Scenarios.Find(Scenarios.PaymentDue);
            var demand = new Scenario(payment.Name, payment.Description, payment.PlayerCount, payment.Deck,
                payment.Script.Take(payment.Script.Count - 1).ToArray());
            GameLaunch.Setup = new GameSetup(demand, openHands: true, seats: new[] { SeatKind.HumanPlayer, SeatKind.HumanPlayer });
            yield return PlayModeWait.OpenGameScene();
            var mouse = InputSystem.AddDevice<Mouse>();
            var module = Object.FindFirstObjectByType<InputSystemUIInputModule>();
            module.enabled = false;
            module.enabled = true;
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var (platform, dp, width, height) = Window(shape);
            yield return UseWindow(Object.FindFirstObjectByType<DeviceLayout>(), platform, dp, width, height);
            yield return PlayModeWait.Until(() => renderer.Sheet != null, "the Payment Sheet to be ready");

            var sheet = renderer.Sheet.Root;
            var buttons = sheet.GetComponentsInChildren<Button>().ToDictionary(b => b.name);
            var autoPick = (RectTransform)buttons["AUTO-PICK"].transform;
            var bounds = GameAreas.LocalRect(sheet, autoPick);
            Assert.GreaterOrEqual(bounds.xMin, GameAreas.LocalRect(sheet, (RectTransform)buttons["UNDO"].transform).xMax);
            Assert.LessOrEqual(bounds.xMax, GameAreas.LocalRect(sheet, (RectTransform)buttons["RAISE SHIELDS"].transform).xMin);
            Assert.IsFalse(buttons["PAY"].IsInteractable(), "The viewer has not picked any cards yet.");
            Assert.AreSame(autoPick.gameObject, TopHit(Centre(autoPick)));

            yield return Click(mouse, Centre(autoPick), () => renderer.Sheet != null && renderer.Sheet.Model.PickedTotal == 7,
                "the Vault card and Draco to be picked");
            Assert.IsNotNull(renderer.Sheet, "Auto-Pick leaves the payment open.");
            var pay = renderer.Sheet.Root.GetComponentsInChildren<Button>().Single(b => b.name == "PAY");
            Assert.IsTrue(pay.IsInteractable());

            yield return Click(mouse, Centre((RectTransform)pay.transform),
                () => renderer.Sheet == null && renderer.Ledger?.Ledger.Rows.Single().State == PayerState.Paid, "the picked cards to be paid");
            Assert.AreEqual(7, renderer.Ledger.Ledger.Rows.Single().Total, "After Pay the sheet is closed and the Ledger shows the payment.");
        }

        private static T FindIn<T>(ScreenRenderer renderer, string name) where T : Component =>
            renderer.transform.GetComponentsInChildren<T>(true).First(c => c.name == name);

        /// <summary>Makes the canvas a world-space canvas of the size the canvas scaler gives a window this big, seen by a camera, so the pointer can reach it.</summary>
        private static IEnumerator UseWindow(DeviceLayout layout, DevicePlatform platform, float dp, int width, int height)
        {
            var canvas = layout.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var versionBefore = layout.Version;
            var drawsBefore = Object.FindFirstObjectByType<ScreenRenderer>().DrawCount;
            layout.Simulate(platform, dp, new Vector2Int(width, height), new Rect(0f, 0f, width, height));
            var scaler = layout.GetComponent<CanvasScaler>();
            var reference = scaler.referenceResolution;
            var scale = Mathf.Exp(Mathf.Lerp(Mathf.Log(width / reference.x), Mathf.Log(height / reference.y), scaler.matchWidthOrHeight));
            var rect = (RectTransform)canvas.transform;
            rect.sizeDelta = new Vector2(width, height) / scale;
            var fit = Mathf.Min(1f, Mathf.Min(Screen.width / (float)width, Screen.height / (float)height));
            rect.localScale = new Vector3(fit, fit, 1f) * scale;
            rect.position = new Vector3(Screen.width / 2f, Screen.height / 2f, 0f);
            var camera = new GameObject("Window camera", typeof(Camera)).GetComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = Screen.height / 2f;
            camera.transform.position = new Vector3(Screen.width / 2f, Screen.height / 2f, -100f);
            canvas.worldCamera = camera;
            yield return PlayModeWait.ForRedrawAfterSimulating(versionBefore, drawsBefore);
            Canvas.ForceUpdateCanvases();
        }

        private static Vector2 Centre(RectTransform area) =>
            RectTransformUtility.WorldToScreenPoint(Object.FindFirstObjectByType<Canvas>().worldCamera, area.TransformPoint(area.rect.center));

        private static GameObject TopHit(Vector2 point)
        {
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = point }, hits);
            return hits.Count > 0 ? hits[0].gameObject : null;
        }

        private IEnumerator Click(Mouse mouse, Vector2 at, System.Func<bool> done, string what)
        {
            Set(mouse.position, at);
            yield return PlayModeWait.Until(() => mouse.position.ReadValue() == at, "the pointer to move");
            Press(mouse.leftButton);
            yield return PlayModeWait.Until(() => mouse.leftButton.isPressed, "the button to go down");
            Release(mouse.leftButton);
            yield return PlayModeWait.Until(done, what);
        }
    }
}
