using System.Collections.Generic;
using System.Linq;
using StarCartel.AI;
using StarCartel.GameCore;
using StarCartel.Interaction;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace StarCartel.Presentation
{
    /// <summary>
    /// The MainMenu scene: the players choose how many seats the game has, whether each is a Human Player or an AI Player
    /// (and an AI Player's Difficulty) and its name, and the Turn Timer, and start the game; the developer
    /// settings fix the seed, open the hands, turn auto-play on, make every seat an AI Player, log the AI Players'
    /// reasoning, or launch one of the named <see cref="Scenarios"/>. It turns the choices
    /// into a <see cref="GameSetup"/>, which checks them, and opens the Game scene with it. Built in code on start, in
    /// the canvas laid out by Star Cartel → Build Main Menu Scene; it opens with the last game's choices. Settings opens
    /// the same <see cref="SettingsPanel"/> as the pause menu, over the menu; Esc closes it. How to Play opens the
    /// <see cref="HowToPlayPanel"/> over the menu at its first page; the arrow keys turn its pages and Esc closes it.
    /// <para>
    /// A release build has no developer settings (see <see cref="DeveloperTools"/>): the players panel stands alone and
    /// every game is shuffled anew with the Handoff Screen on.
    /// </para>
    /// </summary>
    public sealed class MainMenuScreen : MonoBehaviour
    {
        private const float ButtonHeight = 56f;
        private const float Gap = Tokens.Space.M;
        private const float FieldHeight = 52f;
        private const float WordmarkHeight = 100f;
        private const string CreditsPage = "Credits page";
        private const string SettingsPage = "Settings page";
        private const string HowToPlayPage = "How to Play page";

        [Header("Style")]
        [SerializeField] private TMP_FontAsset headingFont;
        [SerializeField] private TMP_FontAsset bodyFont;
        [SerializeField] private TMP_FontAsset boldFont;
        [SerializeField] private Sprite roundedSprite;

        [Tooltip("The Star Cartel wordmark shown as the menu's title; the title is plain text while it is empty.")]
        [SerializeField] private Sprite wordmark;

        [Tooltip("The layered key art behind the menu, back to front; the menu is a plain background while a layer is empty.")]
        [SerializeField] private MenuKeyArtSprites keyArt;

        [Header("Cards")]
        [Tooltip("The game's card, drawn on the How to Play pages.")]
        [SerializeField] private CardView cardPrefab;
        [SerializeField] private CardVisualLibrary library;

        [Header("Areas")]
        [Tooltip("Where the menu is built, stretched over the canvas.")]
        [SerializeField] private RectTransform root;

        [Header("Input")]
        [Tooltip("Closes Credits, Settings or How to Play. The Android back button is Escape.")]
        [SerializeField] private InputAction back = new InputAction("Back", InputActionType.Button, "<Keyboard>/escape");
        [Tooltip("Turns How to Play to its previous page.")]
        [SerializeField] private InputAction previousPage = new InputAction("Previous page", InputActionType.Button, "<Keyboard>/leftArrow");
        [Tooltip("Turns How to Play to its next page.")]
        [SerializeField] private InputAction nextPage = new InputAction("Next page", InputActionType.Button, "<Keyboard>/rightArrow");

        private const float SeatKindWidth = 120f;
        private const float DifficultyWidth = 130f;

        private int _playerCount = CoreInfo.MinPlayers;
        private int _turnTimer;
        private bool _fixedSeed;
        private string _seed = "1";
        private bool _openHands;
        private bool _autoPlay;
        private bool _aiPlayersOnly;
        private bool _logAIReasoning;

        private readonly string[] _names = new string[CoreInfo.MaxPlayers];
        private readonly SeatKind[] _seats = Enumerable.Range(0, CoreInfo.MaxPlayers).Select(GameSetup.DefaultSeat).ToArray();
        private readonly Difficulty[] _difficulties = Enumerable.Repeat(Difficulties.Default, CoreInfo.MaxPlayers).ToArray();
        private readonly List<HoloButton> _countButtons = new List<HoloButton>();
        private readonly List<HoloButton> _turnTimerButtons = new List<HoloButton>();
        private readonly List<GameObject> _nameRows = new List<GameObject>();
        private readonly List<TMP_Text> _seatKindLabels = new List<TMP_Text>();
        private readonly List<HoloButton> _difficultyButtons = new List<HoloButton>();
        private readonly List<RectTransform> _nameAreas = new List<RectTransform>();
        private readonly List<TMP_Text> _namePlaceholders = new List<TMP_Text>();
        private TMP_InputField _seedField;
        private TMP_Text _scenarioText;
        private Vector2Int _builtForScreenSize;
        private PlatformCapabilities _platform;
        private UiStyle _style;
        private SettingsPanel _settings;
        private bool _settingsOpen;
        private HowToPlayPanel _howToPlay;
        private bool _howToPlayOpen;
        private CreditsPanel _credits;
        private bool _creditsOpen;

        private void Start()
        {
            AudioService.PlayMusic(MusicTrack.MenuTheme);
            if (GameLaunch.Setup is GameSetup last)
            {
                _playerCount = last.PlayerCount;
                _turnTimer = last.TurnTimer;
                for (var i = 0; i < last.PlayerNames.Count; i++) _names[i] = last.PlayerNames[i];
                for (var i = 0; i < last.Seats.Count; i++) _seats[i] = last.Seats[i];
                for (var i = 0; i < last.Difficulties.Count; i++) _difficulties[i] = last.Difficulties[i];
                _fixedSeed = last.Seed != null;
                if (last.Seed != null) _seed = last.Seed.ToString();
                _openHands = last.OpenHands;
                _autoPlay = last.AutoPlay;
                _aiPlayersOnly = last.AIPlayersOnly;
                _logAIReasoning = last.LogAIReasoning;
            }
            else
            {
                var prefilled = GameLaunch.Settings.PrefilledNames(_seats);
                for (var i = 0; i < prefilled.Count; i++) _names[i] = prefilled[i];
            }
            _style = new UiStyle(headingFont, bodyFont, boldFont, roundedSprite);
            var style = _style;
            _platform = GameLaunch.Capabilities;
            _settings = new SettingsPanel(style, GameLaunch.Settings, _platform, () => ShowSettings(false));
            _howToPlay = new HowToPlayPanel(style, cardPrefab, library, () => ShowHowToPlay(false));
            _credits = new CreditsPanel(style, Resources.Load<CreditsData>("Credits"), () => ShowCredits(false));
            Build();
        }

        private void OnEnable()
        {
            back.Enable();
            previousPage.Enable();
            nextPage.Enable();
        }

        private void OnDisable()
        {
            back.Disable();
            previousPage.Disable();
            nextPage.Disable();
        }

        /// <summary>
        /// Closes Credits, How to Play or Settings on the back action (Escape) (the Android back button too), turns How to Play's
        /// pages on the arrow keys, and builds the menu again when the window is resized, since the layout depends on the
        /// canvas size.
        /// </summary>
        private void Update()
        {
            if (_howToPlayOpen)
            {
                if (back.WasPressedThisFrame())
                {
                    ShowHowToPlay(false);
                    return;
                }
                if (previousPage.WasPressedThisFrame()) _howToPlay.Previous();
                if (nextPage.WasPressedThisFrame()) _howToPlay.Next();
            }
            if (_creditsOpen && back.WasPressedThisFrame()) ShowCredits(false);
            else if (_settingsOpen && back.WasPressedThisFrame()) ShowSettings(false);
            else if (new Vector2Int(Screen.width, Screen.height) != _builtForScreenSize) Build();
        }

        private void ShowCredits(bool open)
        {
            _creditsOpen = open;
            Transition(CreditsPage, open);
        }

        private void ShowSettings(bool open)
        {
            _settingsOpen = open;
            Transition(SettingsPage, open);
        }

        /// <summary>Opens How to Play over the menu at its first page, or closes it back to the menu.</summary>
        private void ShowHowToPlay(bool open)
        {
            _howToPlayOpen = open;
            if (open) _howToPlay.Model.Restart();
            Transition(HowToPlayPage, open);
        }

        /// <summary>Builds the menu again with the page <paramref name="name"/> opened (fading in) or closed (fading out).</summary>
        private void Transition(string name, bool open)
        {
            var closing = open ? null : root.Find(name) as RectTransform;
            if (closing != null) PanelMotion.Close(closing);
            Build(closing);
            if (closing != null) closing.SetAsLastSibling();
            else if (root.Find(name) is RectTransform opened) PanelMotion.Open(opened);
        }

        private void Build(Transform keep = null)
        {
            _builtForScreenSize = new Vector2Int(Screen.width, Screen.height);
            Canvas.ForceUpdateCanvases();
            Ui.Clear(root, keep);
            _countButtons.Clear();
            _turnTimerButtons.Clear();
            _nameRows.Clear();
            _seatKindLabels.Clear();
            _difficultyButtons.Clear();
            _nameAreas.Clear();
            _namePlaceholders.Clear();
            if (keyArt != null && keyArt.Complete) MenuKeyArt.Build(root, keyArt);
            else Ui.Stretch(Ui.Panel("Background", root, Tokens.Colors.Background).rectTransform);
            var width = root.rect.width;

            if (wordmark != null)
            {
                var logo = Ui.Panel("Title", root, Color.white);
                logo.sprite = wordmark;
                logo.preserveAspect = true;
                var logoWidth = WordmarkHeight * wordmark.rect.width / wordmark.rect.height;
                Ui.Place(logo.rectTransform, (width - logoWidth) / 2f, 75f, logoWidth, WordmarkHeight);
            }
            else
            {
                var title = Ui.Text("Title", root, headingFont, Tokens.Type.Display, Tokens.Colors.Accent, TextAlignmentOptions.Center, "STAR CARTEL");
                Ui.Place(title.rectTransform, 0f, 70f, width, 110f);
            }
            var tagline = Ui.Text("Tagline", root, bodyFont, Tokens.Type.Lead, Tokens.Colors.TextMuted, TextAlignmentOptions.Center,
                "Collect three Complete Systems to rule the galaxy.");
            Ui.Place(tagline.rectTransform, 0f, 180f, width, 36f);

            var version = _style.Body("Version", root, "v" + ReleaseVersion.Current, Tokens.Type.Label, TextAlignmentOptions.BottomRight, Tokens.Colors.TextMuted);
            version.rectTransform.anchorMin = Vector2.right;
            version.rectTransform.anchorMax = Vector2.right;
            version.rectTransform.pivot = Vector2.right;
            version.rectTransform.anchoredPosition = new Vector2(-32f, 32f);
            version.rectTransform.sizeDelta = new Vector2(200f, 32f);

            const float panelTop = 260f;
            const float panelHeight = 760f;
            const float playersWidth = 640f;
            const float developerWidth = 820f;
            if (DeveloperTools.Available)
            {
                var left = (width - playersWidth - Gap * 3f - developerWidth) / 2f;
                BuildPlayers(Panel("Players", left, panelTop, playersWidth, panelHeight));
                BuildDeveloperSettings(Panel("Developer settings", left + playersWidth + Gap * 3f, panelTop, developerWidth, panelHeight));
            }
            else
            {
                BuildPlayers(Panel("Players", (width - playersWidth) / 2f, panelTop, playersWidth, panelHeight));
            }
            ShowPlayerCount();

            // Read left to right: CREDITS, HOW TO PLAY, SETTINGS, QUIT.
            const float quitWidth = 160f;
            const float settingsWidth = 220f;
            const float howToPlayWidth = 260f;
            var right = width - 32f;
            if (_platform.CanQuit)
            {
                var quit = _style.SecondaryButton(root, "QUIT", Application.Quit);
                Ui.Place((RectTransform)quit.transform, right - quitWidth, 32f, quitWidth, 48f);
                right -= quitWidth + Gap;
            }
            var settingsLeft = right - settingsWidth;
            var settings = _style.SecondaryButton(root, "SETTINGS", () => ShowSettings(true));
            Ui.Place((RectTransform)settings.transform, settingsLeft, 32f, settingsWidth, 48f);
            var howToPlay = _style.SecondaryButton(root, "HOW TO PLAY", () => ShowHowToPlay(true));
            Ui.Place((RectTransform)howToPlay.transform, settingsLeft - Gap - howToPlayWidth, 32f, howToPlayWidth, 48f);

            var credits = _style.SecondaryButton(root, "CREDITS", () => ShowCredits(true));
            Ui.Place((RectTransform)credits.transform, settingsLeft - Gap * 2f - howToPlayWidth - 200f, 32f, 200f, 48f);
            if (_creditsOpen) _credits.Build(Ui.Stretch(Ui.Rect(CreditsPage, root)));

            if (_settingsOpen) _settings.Build(Ui.Stretch(Ui.Rect(SettingsPage, root)));
            if (_howToPlayOpen) _howToPlay.Build(Ui.Stretch(Ui.Rect(HowToPlayPage, root)));
        }

        /// <summary>
        /// The player count buttons, a row per seat (only the seats in play shown) with a button switching it between
        /// Human Player and AI Player, for an AI Player a button switching its Difficulty, and its name field, the Turn
        /// Timer buttons, and Start game.
        /// </summary>
        private void BuildPlayers(RectTransform panel)
        {
            var width = panel.rect.width;
            Label(panel, "PLAYERS", 32f, 32f);

            const float countWidth = 120f;
            for (var count = CoreInfo.MinPlayers; count <= CoreInfo.MaxPlayers; count++)
            {
                var chosen = count;
                var button = _style.SecondaryButton(panel, count.ToString(), () =>
                {
                    _playerCount = chosen;
                    ShowPlayerCount();
                });
                Ui.Place((RectTransform)button.transform, 32f + (count - CoreInfo.MinPlayers) * (countWidth + Gap), 72f, countWidth, ButtonHeight);
                _countButtons.Add(button);
            }

            Label(panel, "SEATS", 32f, 156f);
            for (var seat = 0; seat < CoreInfo.MaxPlayers; seat++)
            {
                var index = seat;
                var row = Ui.Rect($"Seat {seat + 1}", panel);
                Ui.Place(row, 32f, 196f + seat * (FieldHeight + Gap), width - 64f, FieldHeight);

                var kind = _style.SecondaryButton(row, "Kind", () =>
                {
                    _seats[index] = _seats[index] == SeatKind.HumanPlayer ? SeatKind.AIPlayer : SeatKind.HumanPlayer;
                    ShowSeats();
                }, font: boldFont);
                Ui.Place((RectTransform)kind.transform, 0f, 0f, SeatKindWidth, FieldHeight);
                _seatKindLabels.Add(kind.GetComponentInChildren<TMP_Text>());

                var difficulty = _style.SecondaryButton(row, "Difficulty", () =>
                {
                    var all = (Difficulty[])System.Enum.GetValues(typeof(Difficulty));
                    _difficulties[index] = all[(System.Array.IndexOf(all, _difficulties[index]) + 1) % all.Length];
                    ShowSeats();
                }, font: boldFont);
                Ui.Place((RectTransform)difficulty.transform, SeatKindWidth + Gap, 0f, DifficultyWidth, FieldHeight);
                _difficultyButtons.Add(difficulty);

                var nameArea = Ui.Rect("Name", row);
                _nameAreas.Add(nameArea);
                var field = InputField(nameArea, "", _names[seat], TMP_InputField.ContentType.Standard);
                field.characterLimit = 16;
                field.onValueChanged.AddListener(value => _names[index] = value);
                Ui.Stretch((RectTransform)field.transform);
                _namePlaceholders.Add((TMP_Text)field.placeholder);
                _nameRows.Add(row.gameObject);
            }
            ShowSeats();

            const float timerTop = 528f;
            Label(panel, "TURN TIMER", 32f, timerTop);
            var timerWidth = (width - 64f - (GameSetup.TurnTimers.Count - 1) * Gap) / GameSetup.TurnTimers.Count;
            for (var i = 0; i < GameSetup.TurnTimers.Count; i++)
            {
                var seconds = GameSetup.TurnTimers[i];
                var button = _style.SecondaryButton(panel, seconds == 0 ? "OFF" : $"{seconds}s", () =>
                {
                    _turnTimer = seconds;
                    ShowTurnTimer();
                });
                Ui.Place((RectTransform)button.transform, 32f + i * (timerWidth + Gap), timerTop + 40f, timerWidth, ButtonHeight);
                _turnTimerButtons.Add(button);
            }
            ShowTurnTimer();

            var start = _style.PrimaryButton(panel, "START GAME", StartGame);
            Ui.Place((RectTransform)start.transform, 32f, panel.rect.height - 32f - 72f, width - 64f, 72f);
        }

        /// <summary>
        /// The fixed seed, auto-play, open hands, AI Players only and AI reasoning settings, and the scenario launcher with
        /// the hovered scenario's description.
        /// </summary>
        private void BuildDeveloperSettings(RectTransform panel)
        {
            var width = panel.rect.width;
            Label(panel, "DEVELOPER SETTINGS", 32f, 32f);

            var seedToggle = Toggle(panel, "Fixed seed", _fixedSeed, on =>
            {
                _fixedSeed = on;
                _seedField.interactable = on;
            });
            Ui.Place(seedToggle, 32f, 72f, 220f, ButtonHeight);
            var seedRow = Ui.Rect("Seed", panel);
            Ui.Place(seedRow, 264f, 74f, 240f, FieldHeight);
            // Digits only, and too few of them to overflow a ulong, so any seed entered parses.
            _seedField = InputField(seedRow, "Seed", _seed, TMP_InputField.ContentType.Custom);
            _seedField.characterValidation = TMP_InputField.CharacterValidation.Digit;
            _seedField.characterLimit = 19;
            _seedField.interactable = _fixedSeed;
            _seedField.onValueChanged.AddListener(value => _seed = value);
            Ui.Stretch((RectTransform)_seedField.transform);

            var autoToggle = Toggle(panel, "Auto-play (A in game)", _autoPlay, on => _autoPlay = on);
            Ui.Place(autoToggle, 536f, 72f, width - 536f - 32f, ButtonHeight);

            var handsToggle = Toggle(panel, "Open hands (no Handoff Screen)", _openHands, on => _openHands = on);
            Ui.Place(handsToggle, 32f, 72f + ButtonHeight + Gap, 480f, ButtonHeight);

            var reasoningToggle = Toggle(panel, "AI reasoning (Console)", _logAIReasoning, on => _logAIReasoning = on);
            Ui.Place(reasoningToggle, 536f, 72f + ButtonHeight + Gap, width - 536f - 32f, ButtonHeight);

            var aiOnlyToggle = Toggle(panel, "AI Players only (Spectator View, every hand open)", _aiPlayersOnly, on => _aiPlayersOnly = on);
            Ui.Place(aiOnlyToggle, 32f, 72f + 2f * (ButtonHeight + Gap), width - 64f, ButtonHeight);

            const float scenariosTop = 284f;
            Label(panel, "SCENARIOS", 32f, scenariosTop);
            var scenarios = Scenarios.All;
            const int columns = 2;
            var buttonWidth = (width - 64f - Gap) / columns;
            for (var i = 0; i < scenarios.Count; i++)
            {
                var scenario = scenarios[i];
                var button = _style.SecondaryButton(panel, scenario.Name, () => StartScenario(scenario), font: boldFont);
                Ui.Place((RectTransform)button.transform, 32f + i % columns * (buttonWidth + Gap), scenariosTop + 40f + i / columns * (48f + 8f), buttonWidth, 48f);
                OnHover(button.gameObject, () => _scenarioText.text = Crystals.ToTmp(scenario.Description));
            }

            var rows = (scenarios.Count + columns - 1) / columns;
            var descriptionTop = scenariosTop + 40f + rows * (48f + 8f) + Gap;
            _scenarioText = Ui.Text("Description", panel, bodyFont, Tokens.Type.Label, Tokens.Colors.TextMuted, TextAlignmentOptions.TopLeft,
                "Hover over a scenario to read what it sets up; click it to start it with the seats on the left.");
            _scenarioText.textWrappingMode = TextWrappingModes.Normal;
            _scenarioText.overflowMode = TextOverflowModes.Truncate;
            Ui.Place(_scenarioText.rectTransform, 32f, descriptionTop, width - 64f, panel.rect.height - descriptionTop - 24f);
        }

        /// <summary>Highlights the chosen player count and shows a name field per seat in play.</summary>
        private void ShowPlayerCount()
        {
            for (var i = 0; i < _countButtons.Count; i++) Highlight(_countButtons[i], i + CoreInfo.MinPlayers == _playerCount);
            for (var seat = 0; seat < _nameRows.Count; seat++) _nameRows[seat].SetActive(seat < _playerCount);
        }

        /// <summary>Highlights the chosen Turn Timer.</summary>
        private void ShowTurnTimer()
        {
            for (var i = 0; i < _turnTimerButtons.Count; i++) Highlight(_turnTimerButtons[i], GameSetup.TurnTimers[i] == _turnTimer);
        }

        private static void Highlight(HoloButton button, bool chosen) => button.Chosen = chosen;

        /// <summary>
        /// Shows each seat's kind on its button, an AI Player's Difficulty on the button beside it (the name field taking
        /// its place for a Human Player), and the default name its kind gives it in its empty name field.
        /// </summary>
        private void ShowSeats()
        {
            var defaults = GameSetup.DefaultNames(_seats);
            for (var seat = 0; seat < _seatKindLabels.Count; seat++)
            {
                var ai = _seats[seat] == SeatKind.AIPlayer;
                _seatKindLabels[seat].text = ai ? "AI" : "HUMAN";
                _difficultyButtons[seat].gameObject.SetActive(ai);
                _difficultyButtons[seat].GetComponentInChildren<TMP_Text>().text = _difficulties[seat].ToString().ToUpperInvariant();
                Ui.Stretch(_nameAreas[seat], SeatKindWidth + Gap + (ai ? DifficultyWidth + Gap : 0f), 0f, 0f, 0f);
                _namePlaceholders[seat].text = defaults[seat];
            }
        }

        private void StartGame()
        {
            // The menu opens with the last game's choices, so the developer settings are left out here as well as hidden.
            if (!DeveloperTools.Available)
            {
                GameLaunch.FadeToGame(new GameSetup(_playerCount, _names, seats: _seats, difficulties: _difficulties, turnTimer: _turnTimer));
                return;
            }

            ulong? seed = null;
            if (_fixedSeed)
            {
                // Only an empty seed field fails to parse.
                if (!ulong.TryParse(_seed, out var parsed))
                {
                    _seedField.Select();
                    return;
                }
                seed = parsed;
            }
            GameLaunch.FadeToGame(new GameSetup(_playerCount, _names, seed, _openHands, _autoPlay, _seats, _difficulties, _aiPlayersOnly, _logAIReasoning,
                _turnTimer));
        }

        private void StartScenario(Scenario scenario) =>
            GameLaunch.FadeToGame(new GameSetup(scenario, _names, _openHands, _autoPlay, _seats, _difficulties, _aiPlayersOnly, _logAIReasoning,
                _turnTimer));

        private RectTransform Panel(string name, float x, float y, float width, float height)
        {
            var panel = _style.Panel(name, root);
            Ui.Place(panel.rectTransform, x, y, width, height);
            return panel.rectTransform;
        }

        private void Label(RectTransform parent, string text, float x, float y)
        {
            var label = _style.SectionLabel(text, parent, text);
            Ui.Place(label.rectTransform, x, y, parent.rect.width - 2f * x, 30f);
        }

        /// <summary>A checkbox with a label; <paramref name="changed"/> runs when it is switched.</summary>
        private RectTransform Toggle(RectTransform parent, string label, bool on, System.Action<bool> changed) =>
            (RectTransform)_style.Toggle(parent, label, on, value => changed(value), ButtonHeight).transform;

        /// <summary>A text field over <paramref name="parent"/> showing <paramref name="placeholder"/> while empty.</summary>
        /// <remarks>
        /// The field is put together while its object is inactive: a TMP_InputField sets itself up for typing (its caret
        /// and its text component's callbacks) when it is enabled, and without its text component then it can neither
        /// be clicked into nor typed into.
        /// </remarks>
        private TMP_InputField InputField(RectTransform parent, string placeholder, string value, TMP_InputField.ContentType contentType)
        {
            var background = _style.Panel("Field", parent, raised: true);
            background.gameObject.SetActive(false);
            background.raycastTarget = true;
            background.color = Color.white; // the field's tints are the colours in full, not multiplied into SurfaceRaised again
            var area = Ui.Stretch(Ui.Rect("Text Area", background.transform, typeof(RectMask2D)), Tokens.Space.L, 6f, Tokens.Space.L, 6f);

            var hint = Ui.Text("Placeholder", area, bodyFont, Tokens.Type.Body, Tokens.Colors.TextMuted, TextAlignmentOptions.Left, placeholder);
            hint.fontStyle = FontStyles.Italic;
            Ui.Stretch(hint.rectTransform);
            var text = Ui.Text("Text", area, bodyFont, Tokens.Type.Body, Tokens.Colors.Text, TextAlignmentOptions.Left);
            Ui.Stretch(text.rectTransform);

            var field = background.gameObject.AddComponent<TMP_InputField>();
            field.targetGraphic = background;
            field.transition = Selectable.Transition.ColorTint;
            field.colors = Tokens.Tint(Tokens.Colors.SurfaceRaised);
            field.textViewport = area;
            field.textComponent = text;
            field.placeholder = hint;
            field.fontAsset = bodyFont;
            field.pointSize = Tokens.Type.Body;
            field.caretColor = Tokens.Colors.Accent;
            field.customCaretColor = true;
            field.selectionColor = Tokens.Colors.Selection;
            field.contentType = contentType;
            field.lineType = TMP_InputField.LineType.SingleLine;
            field.text = value ?? "";
            background.gameObject.SetActive(true);
            return field;
        }

        private static void OnHover(GameObject target, System.Action entered)
        {
            var trigger = target.AddComponent<EventTrigger>();
            var entry = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            entry.callback.AddListener(_ => entered());
            trigger.triggers.Add(entry);
        }
    }
}
