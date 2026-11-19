using System;
using StarCartel.Interaction;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StarCartel.Presentation
{
    /// <summary>
    /// The Settings screen, which the main menu and the pause menu both open: AI speed, Auto end turn, the Music and
    /// Sound volume sliders, Reduce Motion, Text Size, Tips and Reset Tips, Action Summary, and where the platform allows it
    /// the display mode and resolution. Each change is saved at once, and a display change applied to the window. Built
    /// in code over a dimmed backdrop that keeps clicks from what lies behind; the screen that opens it builds it again
    /// when the window is resized.
    /// </summary>
    public sealed class SettingsPanel
    {
        private const float MaxPanelWidth = 760f;
        private const float RowHeight = Tokens.Size.Row;
        private const float RowGap = 16f;
        private const float WideLabelWidth = 250f;
        private const float NarrowLabelWidth = 264f;
        private const float WideGap = Tokens.Space.M;
        private const float WidePadding = Tokens.Space.Xxxl;
        private const float ArrowWidth = 64f;
        private const float ValueWidth = 90f;
        private const float TitleHeight = 56f;
        private const float TitleBlock = 60f;

        private readonly UiStyle _style;
        private readonly Settings _settings;
        private readonly PlatformCapabilities _platform;
        private readonly Action _back;
        private RectTransform _parent;
        private float _panelWidth = MaxPanelWidth;

        private bool Narrow => _panelWidth < MaxPanelWidth;
        private float LabelWidth => Narrow ? NarrowLabelWidth : WideLabelWidth;
        private float Gap => Narrow ? Tokens.Space.S : WideGap;
        private float Padding => Narrow ? Tokens.Space.Xl : WidePadding;
        private bool _tipsReset;

        /// <param name="settings">The player's settings the screen changes; each change is saved through <see cref="GameLaunch"/>.</param>
        /// <param name="back">Runs when the player leaves the Settings screen.</param>
        /// <param name="platform">What the platform lets the player change; the display rows show only for what it allows.</param>
        public SettingsPanel(UiStyle style, Settings settings, PlatformCapabilities platform, Action back)
        {
            _style = style;
            _settings = settings;
            _platform = platform;
            _back = back;
        }

        /// <summary>Builds the Settings screen over <paramref name="parent"/>, clearing it first.</summary>
        public void Build(RectTransform parent)
        {
            _parent = parent;
            // On a narrow screen (a phone held upright) the panel is as wide as the screen allows.
            _panelWidth = Mathf.Min(MaxPanelWidth, parent.rect.width - 2f * Tokens.Space.M);
            Ui.Clear(parent);
            Ui.Backdrop(parent);

            var settings = _settings;
            var rows = 9 + (_platform.CanChangeDisplayMode ? 1 : 0) + (_platform.CanChooseResolution ? 1 : 0);
            var height = Padding + TitleBlock + rows * (RowHeight + RowGap) + RowGap + Tokens.Size.BigButton + Padding;
            var area = _style.CentredPanel("Settings", parent, _panelWidth, height);

            var title = _style.Heading("Title", area, "SETTINGS");
            Ui.Place(title.rectTransform, Padding, Padding - Tokens.Space.S, _panelWidth - 2f * Padding, TitleHeight);

            var top = Padding + TitleBlock + RowGap;
            Choices(area, ref top, "AI SPEED", new[] { (AISpeed.Slow, "SLOW"), (AISpeed.Normal, "NORMAL"), (AISpeed.Fast, "FAST") },
                settings.AISpeed, speed => settings.AISpeed = speed);
            Choices(area, ref top, "AUTO END TURN", new[] { (true, "ON"), (false, "OFF") }, settings.AutoEndTurn,
                on => settings.AutoEndTurn = on);
            Volume(area, ref top, "MUSIC VOLUME", settings.MusicVolume, percent => settings.MusicVolume = percent);
            Volume(area, ref top, "SOUND VOLUME", settings.SoundVolume, percent => settings.SoundVolume = percent);
            ReduceMotion(area, ref top, settings);
            Choices(area, ref top, "TEXT SIZE", new[] { (TextSize.Percent100, "100%"), (TextSize.Percent115, "115%"), (TextSize.Percent130, "130%") },
                settings.TextSize, size => settings.TextSize = size);
            Choices(area, ref top, "TIPS", new[] { (true, "ON"), (false, "OFF") }, settings.Tips.On, on => settings.Tips.On = on);
            ResetTips(area, ref top, settings);
            Choices(area, ref top, "ACTION SUMMARY", new[] { (true, "ON"), (false, "OFF") }, settings.ActionSummaryOn,
                on => settings.ActionSummaryOn = on);
            if (_platform.CanChangeDisplayMode)
                Choices(area, ref top, "DISPLAY", new[] { (DisplayMode.Fullscreen, "FULLSCREEN"), (DisplayMode.Windowed, "WINDOWED") },
                    settings.DisplayMode, mode => settings.DisplayMode = mode, applyDisplay: true);
            if (_platform.CanChooseResolution) Resolution(area, ref top, settings);

            var back = _style.PrimaryButton(area, "BACK", () => _back());
            Ui.Place((RectTransform)back.transform, Padding, height - Padding - Tokens.Size.BigButton, _panelWidth - 2f * Padding, Tokens.Size.BigButton);
        }

        /// <summary>The Reduce Motion checkbox. Switching it saves the setting and applies it at once; the screen is not built again.</summary>
        private void ReduceMotion(RectTransform area, ref float top, Settings settings)
        {
            var toggle = _style.Toggle(area, "REDUCE MOTION", settings.ReduceMotion, on =>
            {
                settings.ReduceMotion = on;
                GameLaunch.SaveSettings();
                GameLaunch.ApplyMotionSettings();
            });
            Ui.Place((RectTransform)toggle.transform, Padding, top, _panelWidth - 2f * Padding, RowHeight);
            top += RowHeight + RowGap;
        }

        /// <summary>The Reset tips row: one button that makes every Tip show again; it reads TIPS RESET once pressed.</summary>
        private void ResetTips(RectTransform area, ref float top, Settings settings)
        {
            Label(area, "RESET TIPS", top);
            var left = Padding + LabelWidth;
            var button = _style.SecondaryButton(area, _tipsReset ? "TIPS RESET" : "RESET", () => Change(() =>
            {
                settings.Tips.Reset();
                _tipsReset = true;
            }, false), size: Narrow ? Tokens.Type.Caption : Tokens.Type.Label, font: _style.BoldFont);
            button.Chosen = _tipsReset;
            Ui.Place((RectTransform)button.transform, left, top, _panelWidth - Padding - left, RowHeight);
            top += RowHeight + RowGap;
        }

        /// <summary>A row of buttons, one per choice, the chosen one in the accent colour.</summary>
        private void Choices<T>(RectTransform area, ref float top, string label, (T value, string label)[] choices, T chosen, Action<T> choose,
            bool applyDisplay = false)
        {
            Label(area, label, top);
            var width = (_panelWidth - 2f * Padding - LabelWidth - Gap * (choices.Length - 1)) / choices.Length;
            for (var i = 0; i < choices.Length; i++)
            {
                var (value, text) = choices[i];
                var on = Equals(value, chosen);
                var button = _style.SecondaryButton(area, text, () => Change(() => choose(value), applyDisplay), size: Narrow ? Tokens.Type.Caption : Tokens.Type.Label,
                    font: _style.BoldFont);
                button.Chosen = on;
                Ui.Place((RectTransform)button.transform, Padding + LabelWidth + i * (width + Gap), top, width, RowHeight);
            }
            top += RowHeight + RowGap;
        }

        /// <summary>
        /// A slider from 0 to 100 percent with its value beside it. Moving it changes the level at once and shows the new
        /// percentage; the screen is not built again, which would drop the slider mid-drag, and the setting is saved
        /// when the pointer is released.
        /// </summary>
        private void Volume(RectTransform area, ref float top, string label, int percent, Action<int> set)
        {
            Label(area, label, top);
            var left = Padding + LabelWidth;
            var shown = Ui.Text("Value", area, _style.BoldFont, Tokens.Type.Body, Tokens.Colors.Text, TextAlignmentOptions.Right, percent + "%");
            Ui.Place(shown.rectTransform, _panelWidth - Padding - ValueWidth, top, ValueWidth, RowHeight);

            var slider = _style.Slider(area, 0f, 100f, percent, value =>
            {
                var whole = Mathf.RoundToInt(value);
                set(whole);
                shown.text = whole + "%";
                if (AudioService.Instance != null) AudioService.Instance.ApplyVolumes();
            });
            slider.wholeNumbers = true;
            slider.gameObject.AddComponent<SaveOnRelease>();
            Ui.Place((RectTransform)slider.transform, left, top, _panelWidth - Padding - ValueWidth - Gap - left, RowHeight);
            top += RowHeight + RowGap;
        }

        /// <summary>Saves the settings when the pointer lets go of the control it is on, or the control goes away after a keyboard change.</summary>
        private sealed class SaveOnRelease : MonoBehaviour, UnityEngine.EventSystems.IPointerUpHandler
        {
            public void OnPointerUp(UnityEngine.EventSystems.PointerEventData eventData) => GameLaunch.SaveSettings();

            private void OnDisable() => GameLaunch.SaveSettings();
        }

        /// <summary>The resolution showing, between buttons stepping to the previous and next one the screen supports.</summary>
        private void Resolution(RectTransform area, ref float top, Settings settings)
        {
            Label(area, "RESOLUTION", top);
            var left = Padding + LabelWidth;
            var width = _panelWidth - Padding - left;
            var current = DisplaySettings.Current;
            var windowed = settings.DisplayMode == DisplayMode.Windowed;
            var choices = windowed ? DisplaySettings.Choices : Array.Empty<DisplayResolution>();
            var stepper = choices.Count > 1 || (choices.Count == 1 && !choices[0].Equals(current));
            void Step(int direction) =>
                Change(() => settings.StepResolution(DisplaySettings.Choices, DisplaySettings.Current, direction), true);

            var previous = _style.IconButton(area, "<", () => Step(-1), stepper);
            Ui.Place((RectTransform)previous.transform, left, top, ArrowWidth, RowHeight);
            var shown = Ui.Text("Resolution", area, _style.BoldFont, Tokens.Type.Body, Tokens.Colors.Text, TextAlignmentOptions.Center,
                (windowed ? current : DisplaySettings.Native).ToString());
            Ui.Place(shown.rectTransform, left + ArrowWidth + Gap, top, width - 2f * (ArrowWidth + Gap), RowHeight);
            var next = _style.IconButton(area, ">", () => Step(1), stepper);
            Ui.Place((RectTransform)next.transform, left + width - ArrowWidth, top, ArrowWidth, RowHeight);
            top += RowHeight + RowGap;
        }

        private void Label(RectTransform area, string text, float top)
        {
            var label = _style.SectionLabel(text, area, text);
            Ui.Place(label.rectTransform, Padding, top, LabelWidth - Gap, RowHeight);
        }

        /// <summary>Makes a change, saves the settings, applies the display ones when asked and shows the change.</summary>
        private void Change(Action change, bool applyDisplay)
        {
            change();
            GameLaunch.SaveSettings();
            GameLaunch.ApplyMotionSettings();
            GameLaunch.ApplyTextSettings();
            if (applyDisplay) DisplaySettings.Apply(_settings, _platform);
            Build(_parent);
        }
    }
}
