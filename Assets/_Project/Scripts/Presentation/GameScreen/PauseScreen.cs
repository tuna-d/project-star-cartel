using System;
using System.Collections.Generic;
using StarCartel.GameCore;
using StarCartel.Interaction;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace StarCartel.Presentation
{
    /// <summary>
    /// Draws the <see cref="PauseMenu"/> over the Game scene: the menu (Resume, Settings, How to Play, Main Menu, Quit), the
    /// <see cref="SettingsPanel"/>, <see cref="HowToPlayPanel"/> or the question confirming Main Menu or Quit, over a dimmed backdrop that keeps clicks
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

        [Header("Cards")]
        [SerializeField] private CardView cardPrefab;
        [SerializeField] private CardVisualLibrary library;

        [Header("Areas")]
        [Tooltip("Covers the whole screen, over everything else.")]
        [SerializeField] private RectTransform area;

        [Header("Input")]
        [SerializeField] private InputAction previousPage = new InputAction("Previous page", InputActionType.Button, "<Keyboard>/leftArrow");
        [SerializeField] private InputAction nextPage = new InputAction("Next page", InputActionType.Button, "<Keyboard>/rightArrow");

        private PauseMenu _menu;
        private SettingsPanel _settings;
        private HowToPlayPanel _howToPlay;
        private Vector2Int _drawnForScreenSize;

        /// <summary>The menu opened or closed.</summary>
        public event Action<bool> PausedChanged;

        /// <summary>Leaving the game for the main menu or quitting was confirmed.</summary>
        public event Action<PauseExit> Exited;

        public bool IsPaused => _menu.IsPaused;

        private void Awake()
        {
            _menu = new PauseMenu(GameLaunch.Capabilities);
            var style = new UiStyle(headingFont, bodyFont, boldFont, roundedSprite);
            _settings = new SettingsPanel(style, GameLaunch.Settings, GameLaunch.Capabilities, () => Do(_menu.Back));
            _howToPlay = new HowToPlayPanel(style, cardPrefab, library, Back);
        }

        private void OnEnable()
        {
            previousPage.Enable();
            nextPage.Enable();
        }

        private void OnDisable()
        {
            previousPage.Disable();
            nextPage.Disable();
        }

        /// <summary>Esc or the Android back button: opens the menu, closes it, or steps back to it.</summary>
        public void Back() => Do(_menu.Back);

        /// <summary>The pause button: opens the menu.</summary>
        public void Open() => Do(_menu.Open);

        /// <summary>P: opens the menu, or resumes from any of its pages.</summary>
        public void Toggle() => Do(() =>
        {
            if (IsPaused) _menu.Resume();
            else _menu.Open();
        });

        /// <summary>Opens a card's explanation directly over the game; Back resumes it.</summary>
        public void OpenHowToPlay(CardDefinition card)
        {
            if (_menu.Page != PausePage.Closed) return;
            _howToPlay.Model.GoTo(card);
            Do(_menu.OpenHowToPlayFromCard);
        }

        private void Update()
        {
            if (_menu.Page == PausePage.HowToPlay)
            {
                if (previousPage.WasPressedThisFrame()) _howToPlay.Previous();
                if (nextPage.WasPressedThisFrame()) _howToPlay.Next();
            }
            if (IsPaused && new Vector2Int(Screen.width, Screen.height) != _drawnForScreenSize) Draw();
        }

        private void OpenHowToPlay()
        {
            if (_menu.Page != PausePage.Menu) return;
            _howToPlay.Model.Restart();
            Do(_menu.OpenHowToPlay);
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
                    var buttons = new List<(string, ButtonStyle, Action)>
                    {
                        ("RESUME", ButtonStyle.Primary, () => Do(_menu.Resume)),
                        ("SETTINGS", ButtonStyle.Plain, () => Do(_menu.OpenSettings)),
                        ("HOW TO PLAY", ButtonStyle.Plain, OpenHowToPlay),
                        ("MAIN MENU", ButtonStyle.Plain, () => Do(_menu.ChooseMainMenu)),
                    };
                    if (_menu.OffersQuit) buttons.Add(("QUIT", ButtonStyle.Plain, () => Do(_menu.ChooseQuit)));
                    Panel("PAUSED", null, buttons.ToArray());
                    break;
                case PausePage.Settings:
                    _settings.Build(area);
                    break;
                case PausePage.HowToPlay:
                    _howToPlay.Build(area);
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

        private static (Color colour, Color label) ColoursOf(ButtonStyle style)
        {
            switch (style)
            {
                case ButtonStyle.Primary: return (CardPalette.Accent, CardPalette.Background);
                case ButtonStyle.Danger: return (CardPalette.Attack, CardPalette.Text);
                default: return (CardPalette.SurfaceRaised, CardPalette.Text);
            }
        }

        /// <summary>A centred panel with a title, an optional line under it and a column of buttons.</summary>
        private void Panel(string title, string line, params (string label, ButtonStyle style, Action clicked)[] buttons)
        {
            Ui.Backdrop(area);
            var lineHeight = line != null ? 40f : 0f;
            var height = Padding + 64f + lineHeight + Gap + buttons.Length * (ButtonHeight + Gap) - Gap + Padding;
            var rect = Ui.Centred("Pause", area, CardPalette.Surface, roundedSprite, PanelWidth, height);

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
                var (colour, labelColour) = ColoursOf(style);
                var button = Ui.Button(label, rect, headingFont, 24f, label, colour, labelColour, roundedSprite, () => clicked());
                Ui.Place((RectTransform)button.transform, Padding, top, PanelWidth - 2f * Padding, ButtonHeight);
                top += ButtonHeight + Gap;
            }
        }
    }
}
