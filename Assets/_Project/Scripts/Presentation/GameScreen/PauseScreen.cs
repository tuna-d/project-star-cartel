using System;
using StarCartel.Interaction;
using TMPro;
using UnityEngine;

namespace StarCartel.Presentation
{
    /// <summary>
    /// Draws the <see cref="PauseMenu"/> over the Game scene: the menu (Resume, Settings, Main Menu, Quit), the
    /// <see cref="SettingsPanel"/> or the question confirming Main Menu or Quit, over a dimmed backdrop that keeps clicks
    /// from the game. Holds no rules: the <see cref="GameScreen"/> stops the game while it is <see cref="IsPaused"/> and
    /// leaves when a choice is confirmed. Built in code in the area laid out by Star Cartel → Build Game Scene, again when
    /// the window is resized.
    /// </summary>
    public sealed class PauseScreen : MonoBehaviour
    {
        private const float PanelWidth = 520f;
        private const float ButtonHeight = 64f;
        private const float Gap = 16f;
        private const float Padding = 40f;

        [Header("Style")]
        [SerializeField] private TMP_FontAsset headingFont;
        [SerializeField] private TMP_FontAsset bodyFont;
        [SerializeField] private TMP_FontAsset boldFont;
        [SerializeField] private Sprite roundedSprite;

        [Header("Areas")]
        [Tooltip("Covers the whole screen, over everything else.")]
        [SerializeField] private RectTransform area;

        private readonly PauseMenu _menu = new PauseMenu();
        private SettingsPanel _settings;
        private Vector2Int _drawnForScreenSize;

        /// <summary>The menu opened or closed.</summary>
        public event Action<bool> PausedChanged;

        /// <summary>A setting changed on the Settings screen and was saved.</summary>
        public event Action SettingsChanged;

        /// <summary>Leaving the game for the main menu or quitting was confirmed.</summary>
        public event Action<PauseExit> Exited;

        public bool IsPaused => _menu.IsPaused;

        private void Awake()
        {
            _settings = new SettingsPanel(new UiStyle(headingFont, bodyFont, boldFont, roundedSprite),
                () => Do(_menu.Back), () => SettingsChanged?.Invoke());
        }

        /// <summary>Esc or the Android back button: opens the menu, closes it, or steps back to it.</summary>
        public void Back() => Do(_menu.Back);

        /// <summary>The pause button: opens the menu.</summary>
        public void Open() => Do(_menu.Open);

        private void Update()
        {
            if (IsPaused && new Vector2Int(Screen.width, Screen.height) != _drawnForScreenSize) Draw();
        }

        private void Do(Action change)
        {
            var wasPaused = IsPaused;
            change();
            Draw();
            if (wasPaused != IsPaused) PausedChanged?.Invoke(IsPaused);
        }

        private void Confirm()
        {
            var exit = PauseExit.None;
            Do(() => exit = _menu.Confirm());
            if (exit != PauseExit.None) Exited?.Invoke(exit);
        }

        private void Draw()
        {
            _drawnForScreenSize = new Vector2Int(Screen.width, Screen.height);
            Canvas.ForceUpdateCanvases();
            Ui.Clear(area);
            switch (_menu.Page)
            {
                case PausePage.Menu:
                    Panel("PAUSED", null,
                        ("RESUME", ButtonStyle.Primary, () => Do(_menu.Resume)),
                        ("SETTINGS", ButtonStyle.Plain, () => Do(_menu.OpenSettings)),
                        ("MAIN MENU", ButtonStyle.Plain, () => Do(_menu.ChooseMainMenu)),
                        ("QUIT", ButtonStyle.Plain, () => Do(_menu.ChooseQuit)));
                    break;
                case PausePage.Settings:
                    _settings.Build(area);
                    break;
                case PausePage.ConfirmMainMenu:
                    Panel("MAIN MENU?", "The game in progress will be lost.",
                        ("STAY", ButtonStyle.Primary, () => Do(_menu.CancelConfirmation)),
                        ("LEAVE GAME", ButtonStyle.Danger, Confirm));
                    break;
                case PausePage.ConfirmQuit:
                    Panel("QUIT?", "The game in progress will be lost.",
                        ("STAY", ButtonStyle.Primary, () => Do(_menu.CancelConfirmation)),
                        ("QUIT GAME", ButtonStyle.Danger, Confirm));
                    break;
            }
        }

        /// <summary>How a button of the pause menu looks: the choice that keeps playing in the accent colour, leaving the game in red.</summary>
        private enum ButtonStyle
        {
            Primary,
            Plain,
            Danger,
        }

        /// <summary>A centred panel with a title, an optional line under it and a column of buttons.</summary>
        private void Panel(string title, string line, params (string label, ButtonStyle style, Action clicked)[] buttons)
        {
            var backdrop = Ui.Panel("Backdrop", area, CardPalette.WithAlpha(CardPalette.Background, 0.85f));
            backdrop.raycastTarget = true;
            Ui.Stretch(backdrop.rectTransform);

            var lineHeight = line != null ? 40f : 0f;
            var height = Padding + 64f + lineHeight + Gap + buttons.Length * (ButtonHeight + Gap) - Gap + Padding;
            var panel = Ui.Panel("Pause", area, CardPalette.Surface, roundedSprite);
            panel.raycastTarget = true;
            Ui.Place(panel.rectTransform, (area.rect.width - PanelWidth) / 2f, (area.rect.height - height) / 2f, PanelWidth, height);
            var rect = panel.rectTransform;

            var heading = Ui.Text("Title", rect, headingFont, 40f, CardPalette.Accent, TextAlignmentOptions.Center, title);
            Ui.Place(heading.rectTransform, Padding, Padding - 4f, PanelWidth - 2f * Padding, 56f);
            var top = Padding + 64f;
            if (line != null)
            {
                var text = Ui.Text("Line", rect, bodyFont, 24f, CardPalette.TextMuted, TextAlignmentOptions.Center, line);
                Ui.Place(text.rectTransform, Padding, top, PanelWidth - 2f * Padding, lineHeight);
                top += lineHeight;
            }
            top += Gap;

            foreach (var (label, style, clicked) in buttons)
            {
                var colour = style == ButtonStyle.Primary ? CardPalette.Accent : style == ButtonStyle.Danger ? CardPalette.Attack : CardPalette.SurfaceRaised;
                var labelColour = style == ButtonStyle.Primary ? CardPalette.Background : CardPalette.Text;
                var button = Ui.Button(label, rect, headingFont, 24f, label, colour, labelColour, roundedSprite, () => clicked());
                Ui.Place((RectTransform)button.transform, Padding, top, PanelWidth - 2f * Padding, ButtonHeight);
                top += ButtonHeight + Gap;
            }
        }
    }
}
