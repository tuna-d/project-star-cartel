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
        private const float Gap = Tokens.Space.L;
        private const float Padding = Tokens.Space.Xxxl;

        [Header("Style")]
        [SerializeField] private TMP_FontAsset headingFont;
        [SerializeField] private TMP_FontAsset bodyFont;
        [SerializeField] private TMP_FontAsset boldFont;
        [SerializeField] private Sprite roundedSprite;

        [Header("Cards")]
        [SerializeField] private CardView cardPrefab;
        [SerializeField] private CardVisualLibrary library;

        [Header("Areas")]
        [Tooltip("Covers the safe area, over everything else; the backdrops of its pages reach over the whole screen.")]
        [SerializeField] private RectTransform area;

        [Header("Input")]
        [SerializeField] private InputAction previousPage = new InputAction("Previous page", InputActionType.Button, "<Keyboard>/leftArrow");
        [SerializeField] private InputAction nextPage = new InputAction("Next page", InputActionType.Button, "<Keyboard>/rightArrow");

        private const string PageName = "Pause page";

        private PauseMenu _menu;
        private bool _warnsBeforeLeaving = true;
        private RectTransform _page;
        private SettingsPanel _settings;
        private HowToPlayPanel _howToPlay;
        private Vector2Int _drawnForScreenSize;
        private int _drawnForLayout = -1;
        private int _drawnForTextSize = -1;
        private DeviceLayout _layout;
        private UiStyle _style;

        /// <summary>The menu opened or closed.</summary>
        public event Action<bool> PausedChanged;

        /// <summary>Leaving the game for the main menu or quitting was confirmed.</summary>
        public event Action<PauseExit> Exited;

        public bool IsPaused => _menu.IsPaused;

        private void Awake()
        {
            _menu = new PauseMenu(GameLaunch.Capabilities) { WarnsBeforeLeaving = _warnsBeforeLeaving };
            _layout = GetComponent<DeviceLayout>();
            _style = new UiStyle(headingFont, bodyFont, boldFont, roundedSprite, inGameModals: true);
            var style = _style;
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

        /// <summary>The tab of How to Play that is open (or was last open).</summary>
        public HowToPlayTab HowToPlayTab => _howToPlay.Model.Tab;

        /// <summary>Opens How to Play on its Reference tab directly over the game; Back resumes it.</summary>
        public void OpenHowToPlayReference()
        {
            if (_menu.Page != PausePage.Closed) return;
            _howToPlay.Model.GoTo(HowToPlayTab.Reference);
            Do(_menu.OpenHowToPlayFromCard);
        }

        private void Update()
        {
            if (_menu.Page == PausePage.HowToPlay)
            {
                if (previousPage.WasPressedThisFrame()) _howToPlay.Previous();
                if (nextPage.WasPressedThisFrame()) _howToPlay.Next();
            }
            if (IsPaused && (new Vector2Int(Screen.width, Screen.height) != _drawnForScreenSize || (_layout != null && _layout.Version != _drawnForLayout)
                || Tokens.Type.ScaleVersion != _drawnForTextSize)) Draw();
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
            var before = _menu.Page;
            change();
            Draw(before);
            if (wasPaused != IsPaused) PausedChanged?.Invoke(IsPaused);
        }

        /// <summary>Whether Main Menu asks before leaving the game: not in a Tutorial Game.</summary>
        public bool WarnsBeforeLeaving
        {
            get => _warnsBeforeLeaving;
            set
            {
                _warnsBeforeLeaving = value;
                if (_menu != null) _menu.WarnsBeforeLeaving = value;
            }
        }

        private void ChooseMainMenu()
        {
            var exit = PauseExit.None;
            Do(() => exit = _menu.ChooseMainMenu());
            if (exit != PauseExit.None) Exited?.Invoke(exit);
        }

        private void Confirm()
        {
            var exit = PauseExit.None;
            Do(() => exit = _menu.Confirm());
            if (exit != PauseExit.None) Exited?.Invoke(exit);
        }

        /// <summary>
        /// Draws the page the menu is on, over everything else. When <paramref name="from"/> is another page, the change is
        /// shown: a menu opening fades in, one closing fades out, one page replacing another grows into place.
        /// </summary>
        private void Draw(PausePage? from = null)
        {
            _drawnForScreenSize = new Vector2Int(Screen.width, Screen.height);
            _drawnForLayout = _layout != null ? _layout.Version : -1;
            _drawnForTextSize = Tokens.Type.ScaleVersion;
            Canvas.ForceUpdateCanvases();
            var changed = from.HasValue && from.Value != _menu.Page;
            var closing = changed && _menu.Page == PausePage.Closed && _page != null ? PanelMotion.Close(_page) : null;
            Ui.Clear(area, closing);
            _page = null;
            if (_menu.Page == PausePage.Closed)
            {
                if (closing != null) closing.SetAsLastSibling();
                return;
            }
            _page = Ui.Stretch(Ui.Rect(PageName, area));
            DrawPage();
            if (changed) PanelMotion.Open(_page, fade: from.Value == PausePage.Closed);
        }

        private void DrawPage()
        {
            switch (_menu.Page)
            {
                case PausePage.Menu:
                    var buttons = new List<(string, ButtonStyle, Action)>
                    {
                        ("RESUME", ButtonStyle.Primary, () => Do(_menu.Resume)),
                        ("SETTINGS", ButtonStyle.Plain, () => Do(_menu.OpenSettings)),
                        ("HOW TO PLAY", ButtonStyle.Plain, OpenHowToPlay),
                        ("MAIN MENU", ButtonStyle.Plain, ChooseMainMenu),
                    };
                    if (_menu.OffersQuit) buttons.Add(("QUIT", ButtonStyle.Plain, () => Do(_menu.ChooseQuit)));
                    Panel("PAUSED", null, buttons.ToArray());
                    break;
                case PausePage.Settings:
                    _settings.Build(_page);
                    break;
                case PausePage.HowToPlay:
                    _howToPlay.Build(_page);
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
            Ui.Backdrop(_page);
            var lineHeight = line != null ? 40f : 0f;
            var height = Padding + 64f + lineHeight + Gap + buttons.Length * (ButtonHeight + Gap) - Gap + Padding;
            var rect = _style.CentredPanel("Pause", _page, PanelWidth, height);

            var heading = _style.Heading("Title", rect, title, alignment: TextAlignmentOptions.Center);
            Ui.Place(heading.rectTransform, Padding, Padding - 4f, PanelWidth - 2f * Padding, 56f);
            var top = Padding + 64f;
            if (line != null)
            {
                var text = _style.Body("Line", rect, line, alignment: TextAlignmentOptions.Center, colour: Tokens.Colors.TextMuted);
                Ui.Place(text.rectTransform, Padding, top, PanelWidth - 2f * Padding, lineHeight);
                top += lineHeight;
            }
            top += Gap;

            foreach (var (label, style, clicked) in buttons)
            {
                var button = style == ButtonStyle.Primary ? _style.PrimaryButton(rect, label, () => clicked())
                    : style == ButtonStyle.Danger ? _style.DangerButton(rect, label, () => clicked())
                    : _style.SecondaryButton(rect, label, () => clicked());
                Ui.Place((RectTransform)button.transform, Padding, top, PanelWidth - 2f * Padding, ButtonHeight);
                top += ButtonHeight + Gap;
            }
        }
    }
}
