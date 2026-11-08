using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using StarCartel.Interaction;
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
        public void InterfaceType_IsTenPercentLarger_AcrossTheDesignSystem()
        {
            var heading = _style.Heading("Heading", _canvas, "Title");
            var body = _style.Body("Body", _canvas, "Body");
            var caption = Ui.Text("Caption", _canvas, null, Tokens.Type.Caption, Color.white, TextAlignmentOptions.Left, "Caption");
            var button = _style.PrimaryButton(_canvas, "PLAY", null);
            Assert.AreEqual(44f, heading.fontSize, 0.001f);
            Assert.AreEqual(26.4f, body.fontSize, 0.001f);
            Assert.AreEqual(19.8f, caption.fontSize, 0.001f);
            Assert.AreEqual(26.4f, button.GetComponentInChildren<TMP_Text>().fontSize, 0.001f);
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

        [Test]
        public void ToggleAndSlider_HaveDistinctHoverPressedAndDisabledLooks()
        {
            var toggle = _style.Toggle(_canvas, "Option", true, null);
            var slider = _style.Slider(_canvas, 0f, 1f, 0.5f, null);

            foreach (var (name, colours) in new[] { ("toggle", toggle.colors), ("slider", slider.colors) })
            {
                var looks = new[] { colours.normalColor, colours.highlightedColor, colours.pressedColor, colours.disabledColor };
                Assert.AreEqual(4, looks.Distinct().Count(), $"The {name}'s normal, hover, pressed and disabled tints differ.");
                Assert.AreEqual(Tokens.Colors.Hovered(colours.normalColor), colours.highlightedColor, $"The {name}'s hover is the Tokens one.");
                Assert.AreEqual(Tokens.Colors.Pressed(colours.normalColor), colours.pressedColor, $"The {name}'s pressed look is the Tokens one.");
                Assert.AreEqual(Tokens.Colors.Disabled(colours.normalColor), colours.disabledColor, $"The {name}'s disabled look is the Tokens one.");
            }
            Assert.AreEqual(Color.white, ((Image)toggle.targetGraphic).color, "The tints are shown in full, not multiplied into the box colour again.");
            Assert.AreEqual(Color.white, ((Image)slider.targetGraphic).color, "The tints are shown in full, not multiplied into the handle colour again.");

            var label = toggle.GetComponentInChildren<TMP_Text>();
            var check = (Image)toggle.graphic;
            var fill = slider.fillRect.GetComponent<Image>();
            var labelBefore = label.color;
            var checkBefore = check.color;
            var fillBefore = fill.color;

            toggle.interactable = false;
            slider.interactable = false;

            Assert.AreNotEqual(labelBefore, label.color, "A disabled toggle's label fades.");
            Assert.AreNotEqual(checkBefore, check.color, "A disabled toggle's check mark fades.");
            Assert.AreNotEqual(fillBefore, fill.color, "A disabled slider's fill fades.");
            toggle.interactable = true;
            slider.interactable = true;
            Assert.AreEqual(labelBefore, label.color);
            Assert.AreEqual(fillBefore, fill.color);
        }

        [Test]
        public void ReduceMotionInSettings_IsADesignSystemToggle_ThatChangesTheSetting()
        {
            var settings = new Settings();
            new SettingsPanel(_style, settings, PlatformCapabilities.Windows, () => { }).Build(_canvas);

            var toggles = _canvas.GetComponentsInChildren<Toggle>();
            Assert.AreEqual(1, toggles.Length, "Reduce Motion is the screen's one toggle.");
            Assert.IsInstanceOf<HoloToggle>(toggles[0]);
            Assert.IsFalse(toggles[0].isOn);
            var frame = toggles[0].transform.Find("Frame").GetComponent<Image>();
            Assert.IsNotNull(frame, "The unchecked Reduce Motion box has a visible frame.");
            Assert.GreaterOrEqual(frame.color.a, 0.5f);
            Assert.Greater(frame.color.grayscale, 0.3f);
            Assert.AreNotSame(frame, toggles[0].targetGraphic, "The Toggle's dark tint must not darken its frame.");


            toggles[0].isOn = true;

            Assert.IsTrue(settings.ReduceMotion);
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

        [UnityTest]
        public IEnumerator LargerMenuType_FitsLandscapeAndPortrait()
        {
            _typeOverflows.Clear();
            foreach (var size in new[] { new Vector2(1920f, 1080f), new Vector2(720f, 1280f) })
            {
                SceneManager.LoadScene(GameLaunch.MainMenuScene);
                yield return null;
                yield return null;
                var menu = Object.FindFirstObjectByType<MainMenuScreen>();
                var canvas = menu.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.WorldSpace;
                ((RectTransform)canvas.transform).sizeDelta = size;
                Canvas.ForceUpdateCanvases();
                menu.Rebuild();
                yield return null;
                AssertTextFits(menu.transform);
                foreach (var label in new[] { "SETTINGS", "HOW TO PLAY", "CREDITS" })
                {
                    Click(label);
                    yield return null;
                    yield return new WaitForSecondsRealtime(0.3f);
                    AssertTextFits(menu.transform);
                    if (label == "HOW TO PLAY")
                    {
                        // Every page keeps its full-size content reachable through the scroll viewport.
                        var scroll = menu.GetComponentsInChildren<ScrollRect>().Single();
                        Assert.IsFalse(scroll.horizontal);
                        var points = scroll.content.GetComponentsInChildren<TMP_Text>().Single(t => t.name == "Points");
                        Assert.IsFalse(points.enableAutoSizing);
                        Assert.AreEqual(30.8f, points.fontSize, 0.001f);
                        scroll.verticalNormalizedPosition = 0f;
                        yield return null;
                        var corners = new Vector3[4];
                        points.rectTransform.GetWorldCorners(corners);
                        var lastPoint = scroll.viewport.InverseTransformPoint(corners[0]);
                        Assert.GreaterOrEqual(lastPoint.y, scroll.viewport.rect.yMin - 1f,
                            "The last rule can be scrolled into view.");
                        // Every page uses different card samples, headings and rule text.
                        for (var page = 1; page < 22; page++)
                        {
                            Object.FindObjectsByType<Button>(FindObjectsSortMode.None)
                                .Single(b => b.isActiveAndEnabled && b.name == "Next").onClick.Invoke();
                            yield return null;
                            AssertTextFits(menu.transform);
                        }
                    }
                    if (label == "SETTINGS") Click("BACK");
                    else Object.FindObjectsByType<Button>(FindObjectsSortMode.None)
                        .Last(b => b.isActiveAndEnabled && b.name == "Close").onClick.Invoke();
                    yield return new WaitForSecondsRealtime(0.3f);
                }
            }
            Assert.IsEmpty(string.Join("\n", _typeOverflows.Distinct()));
        }

        private readonly List<string> _typeOverflows = new List<string>();

        private void AssertTextFits(Transform root)
        {
            Canvas.ForceUpdateCanvases();
            foreach (var text in root.GetComponentsInChildren<TMP_Text>())
            {
                if (!text.isActiveAndEnabled) continue;
                // Input fields intentionally scroll their editable text within their viewport.
                if (text.GetComponentInParent<TMP_InputField>() != null) continue;
                text.ForceMeshUpdate();
                if (text.isTextOverflowing)
                    _typeOverflows.Add($"{text.transform.parent.name}/{text.name}: {text.text} (font {text.fontSize}, rect {text.rectTransform.rect.size}, preferred {text.GetPreferredValues()})");
            }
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
                .First(b => b.isActiveAndEnabled && b.LabelText() == label).onClick.Invoke();

        private static void AssertEveryButtonIsHolo(string screen)
        {
            var buttons = Object.FindObjectsByType<Button>(FindObjectsSortMode.None).Where(b => b.isActiveAndEnabled).ToArray();
            Assert.IsNotEmpty(buttons, $"The {screen} has buttons.");
            // The Command deck's crew stepper and seats are drawn as shapes of the deck itself, not as labelled buttons.
            foreach (var button in buttons.Where(b => !(b.targetGraphic is CommandDeckGraphic)))
                Assert.IsInstanceOf<HoloButton>(button, $"{button.name} on the {screen}.");
        }
    }
}
