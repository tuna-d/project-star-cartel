using System;
using StarCartel.Interaction;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StarCartel.Presentation
{
    /// <summary>
    /// The Settings screen, which the main menu and the pause menu both open: AI speed, Auto end turn, and where the platform allows it
    /// the display mode and resolution. Each change is saved at once, and a display change applied to the window. Built
    /// in code over a dimmed backdrop that keeps clicks from what lies behind; the screen that opens it builds it again
    /// when the window is resized.
    /// </summary>
    public sealed class SettingsPanel
    {
        private const float PanelWidth = 760f;
        private const float RowHeight = 56f;
        private const float RowGap = 20f;
        private const float LabelWidth = 250f;
        private const float Gap = 12f;
        private const float Padding = 40f;
        private const float ArrowWidth = 64f;

        private readonly UiStyle _style;
        private readonly Settings _settings;
        private readonly PlatformCapabilities _platform;
        private readonly Action _back;
        private RectTransform _parent;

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
            Ui.Clear(parent);
            Ui.Backdrop(parent);

            var settings = _settings;
            var rows = 2 + (_platform.CanChangeDisplayMode ? 1 : 0) + (_platform.CanChooseResolution ? 1 : 0);
            var height = Padding + 60f + rows * (RowHeight + RowGap) + RowGap + 64f + Padding;
            var area = Ui.Centred("Settings", parent, CardPalette.Surface, _style.RoundedSprite, PanelWidth, height);

            var title = Ui.Text("Title", area, _style.HeadingFont, 40f, CardPalette.Accent, TextAlignmentOptions.Left, "SETTINGS");
            Ui.Place(title.rectTransform, Padding, Padding - 8f, PanelWidth - 2f * Padding, 56f);

            var top = Padding + 60f + RowGap;
            Choices(area, ref top, "AI SPEED", new[] { (AISpeed.Slow, "SLOW"), (AISpeed.Normal, "NORMAL"), (AISpeed.Fast, "FAST") },
                settings.AISpeed, speed => settings.AISpeed = speed);
            Choices(area, ref top, "AUTO END TURN", new[] { (true, "ON"), (false, "OFF") }, settings.AutoEndTurn,
                on => settings.AutoEndTurn = on);
            if (_platform.CanChangeDisplayMode)
                Choices(area, ref top, "DISPLAY", new[] { (DisplayMode.Fullscreen, "FULLSCREEN"), (DisplayMode.Windowed, "WINDOWED") },
                    settings.DisplayMode, mode => settings.DisplayMode = mode, applyDisplay: true);
            if (_platform.CanChooseResolution) Resolution(area, ref top, settings);

            var back = Ui.Button("Back", area, _style.HeadingFont, 24f, "BACK", CardPalette.Accent, CardPalette.Background,
                _style.RoundedSprite, () => _back());
            Ui.Place((RectTransform)back.transform, Padding, height - Padding - 64f, PanelWidth - 2f * Padding, 64f);
        }

        /// <summary>A row of buttons, one per choice, the chosen one in the accent colour.</summary>
        private void Choices<T>(RectTransform area, ref float top, string label, (T value, string label)[] choices, T chosen, Action<T> choose,
            bool applyDisplay = false)
        {
            Label(area, label, top);
            var width = (PanelWidth - 2f * Padding - LabelWidth - Gap * (choices.Length - 1)) / choices.Length;
            for (var i = 0; i < choices.Length; i++)
            {
                var (value, text) = choices[i];
                var on = Equals(value, chosen);
                var button = Ui.Button(text, area, _style.BoldFont, 22f, text, on ? CardPalette.Accent : CardPalette.SurfaceRaised,
                    on ? CardPalette.Background : CardPalette.Text, _style.RoundedSprite, () => Change(() => choose(value), applyDisplay));
                Ui.Place((RectTransform)button.transform, Padding + LabelWidth + i * (width + Gap), top, width, RowHeight);
            }
            top += RowHeight + RowGap;
        }

        /// <summary>The resolution showing, between buttons stepping to the previous and next one the screen supports.</summary>
        private void Resolution(RectTransform area, ref float top, Settings settings)
        {
            Label(area, "RESOLUTION", top);
            var left = Padding + LabelWidth;
            var width = PanelWidth - Padding - left;
            var choices = DisplaySettings.Choices;
            var current = DisplaySettings.Current;
            var stepper = choices.Count > 1;

            var previous = Ui.Button("Previous", area, _style.HeadingFont, 24f, "<", CardPalette.SurfaceRaised, CardPalette.Text,
                _style.RoundedSprite, () => Change(() => settings.StepResolution(choices, current, -1), true), stepper);
            Ui.Place((RectTransform)previous.transform, left, top, ArrowWidth, RowHeight);
            var shown = Ui.Text("Resolution", area, _style.BoldFont, 26f, CardPalette.Text, TextAlignmentOptions.Center,
                (settings.Resolution ?? current).ToString());
            Ui.Place(shown.rectTransform, left + ArrowWidth + Gap, top, width - 2f * (ArrowWidth + Gap), RowHeight);
            var next = Ui.Button("Next", area, _style.HeadingFont, 24f, ">", CardPalette.SurfaceRaised, CardPalette.Text,
                _style.RoundedSprite, () => Change(() => settings.StepResolution(choices, current, 1), true), stepper);
            Ui.Place((RectTransform)next.transform, left + width - ArrowWidth, top, ArrowWidth, RowHeight);
            top += RowHeight + RowGap;
        }

        private void Label(RectTransform area, string text, float top)
        {
            var label = Ui.Text(text, area, _style.BoldFont, 22f, CardPalette.TextMuted, TextAlignmentOptions.Left, text);
            label.characterSpacing = 6f;
            Ui.Place(label.rectTransform, Padding, top, LabelWidth - Gap, RowHeight);
        }

        /// <summary>Makes a change, saves the settings, applies the display ones when asked and shows the change.</summary>
        private void Change(Action change, bool applyDisplay)
        {
            change();
            GameLaunch.SaveSettings();
            if (applyDisplay) DisplaySettings.Apply(_settings, _platform);
            Build(_parent);
        }
    }
}
