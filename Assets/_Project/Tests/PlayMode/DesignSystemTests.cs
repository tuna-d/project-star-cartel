using System.Collections;
using System.Linq;
using NUnit.Framework;
using StarCartel.Presentation;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace StarCartel.Tests
{
    /// <summary>The Holo Arcade design system's components: button states, the press-down, and that the menu screens are built from them.</summary>
    public class DesignSystemTests : PlayModeInputFixture
    {
        private GameObject _root;
        private RectTransform _canvas;
        private GameObject _eventSystem;
        private UiStyle _style;

        [SetUp]
        public void BuildCanvas()
        {
            _root = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            _root.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas = (RectTransform)_root.transform;
            if (EventSystem.current == null) _eventSystem = new GameObject("EventSystem", typeof(EventSystem));
            _style = new UiStyle(null, null, null, null);
        }

        [TearDown]
        public void DestroyCanvas()
        {
            Object.Destroy(_root);
            if (_eventSystem != null) Object.Destroy(_eventSystem);
        }

        [Test]
        public void EveryButtonKind_HasDistinctNormalHoverPressedAndDisabledLooks()
        {
            foreach (var kind in new[] { ButtonKind.Primary, ButtonKind.Secondary, ButtonKind.Danger, ButtonKind.Icon })
            {
                var button = ButtonOfKind(kind);
                var normal = button.LookFor(ButtonState.Normal);
                var hover = button.LookFor(ButtonState.Hovered);
                var pressed = button.LookFor(ButtonState.Pressed);
                var disabled = button.LookFor(ButtonState.Disabled);

                var fills = new[] { normal.Fill, hover.Fill, pressed.Fill, disabled.Fill };
                Assert.AreEqual(4, fills.Distinct().Count(), $"{kind}: normal, hover, pressed and disabled fills differ.");
                Assert.AreNotEqual(normal.Label, disabled.Label, $"{kind}: a disabled label looks different.");
                Assert.Greater(hover.Glow, normal.Glow, $"{kind}: hover glows.");
                Assert.IsTrue(pressed.Sunk && !normal.Sunk && !hover.Sunk && !disabled.Sunk, $"{kind}: only pressed is sunk.");
            }
        }

        [Test]
        public void ChosenButton_WearsThePrimaryLook()
        {
            var button = _style.SecondaryButton(_canvas, "OPTION", null);
            var plain = button.LookFor(ButtonState.Normal).Fill;
            button.Chosen = true;
            Assert.AreEqual(Tokens.Colors.Accent, button.LookFor(ButtonState.Normal).Fill);
            Assert.AreNotEqual(plain, button.LookFor(ButtonState.Normal).Fill);
        }

        [UnityTest]
        public IEnumerator Button_SinksWhenPressedAndSpringsBackWhenReleased()
        {
            var button = _style.PrimaryButton(_canvas, "GO", null);
            var rect = Ui.Place((RectTransform)button.transform, 100f, 100f, 200f, 60f);
            var rest = rect.anchoredPosition.y;
            var pointer = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };

            ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
            ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerDownHandler);
            yield return new WaitForSecondsRealtime(Tokens.Motion.PressDuration * 4f);
            Assert.AreEqual(rest - Tokens.Motion.PressDepth, rect.anchoredPosition.y, 0.01f, "The button sinks by the press depth.");

            ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerUpHandler);
            yield return new WaitForSecondsRealtime(Tokens.Motion.ReleaseDuration * 3f);
            Assert.AreEqual(rest, rect.anchoredPosition.y, 0.01f, "The button springs back.");
        }

        [Test]
        public void DisabledButton_DoesNotClick()
        {
            var clicks = 0;
            var button = _style.SecondaryButton(_canvas, "NO", () => clicks++, interactable: false);
            Assert.IsFalse(button.IsInteractable());
            button.OnPointerClick(new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left });
            Assert.AreEqual(0, clicks);
        }

        [Test]
        public void ToggleAndSlider_ReportTheirChanges()
        {
            var toggled = false;
            var toggle = _style.Toggle(_canvas, "Option", false, on => toggled = on);
            toggle.isOn = true;
            Assert.IsTrue(toggled);

            var level = -1f;
            var slider = _style.Slider(_canvas, 0f, 1f, 0.25f, value => level = value);
            Assert.AreEqual(0.25f, slider.value, 0.001f);
            slider.value = 0.75f;
            Assert.AreEqual(0.75f, level, 0.001f);
        }

        [UnityTest]
        public IEnumerator MenuScreens_AreBuiltFromTheDesignSystemsButtons()
        {
            SceneManager.LoadScene(GameLaunch.MainMenuScene);
            yield return null;
            yield return null;
            AssertEveryButtonIsHolo("main menu");

            Click("SETTINGS");
            yield return null;
            AssertEveryButtonIsHolo("Settings");
            Click("BACK");
            yield return null;

            Click("HOW TO PLAY");
            yield return null;
            AssertEveryButtonIsHolo("How to Play");
        }

        private HoloButton ButtonOfKind(ButtonKind kind)
        {
            switch (kind)
            {
                case ButtonKind.Primary: return _style.PrimaryButton(_canvas, "A", null);
                case ButtonKind.Danger: return _style.DangerButton(_canvas, "A", null);
                case ButtonKind.Icon: return _style.IconButton(_canvas, "X", null);
                default: return _style.SecondaryButton(_canvas, "A", null);
            }
        }

        private static void Click(string label) =>
            Object.FindObjectsByType<Button>(FindObjectsSortMode.None)
                .First(b => b.isActiveAndEnabled && b.GetComponentInChildren<TMP_Text>()?.text == label).onClick.Invoke();

        private static void AssertEveryButtonIsHolo(string screen)
        {
            var buttons = Object.FindObjectsByType<Button>(FindObjectsSortMode.None).Where(b => b.isActiveAndEnabled).ToArray();
            Assert.IsNotEmpty(buttons, $"The {screen} has buttons.");
            foreach (var button in buttons) Assert.IsInstanceOf<HoloButton>(button, $"{button.name} on the {screen}.");
        }
    }
}
