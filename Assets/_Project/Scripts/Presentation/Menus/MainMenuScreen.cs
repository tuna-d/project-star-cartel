using System.Collections.Generic;
using System.Linq;
using PrimeTween;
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
        private const float TopGap = 12f;
        private const float EmblemSize = 64f;
        private const float EmblemTop = 44f;
        private const float WordmarkTop = 110f;
        private const float WordmarkHeight = 112f;
        private const float WordmarkFontSize = 80f * Tokens.Type.InterfaceScale;
        private const string CreditsPage = "Credits page";
        private const string SettingsPage = "Settings page";
        private const string HowToPlayPage = "How to Play page";
        private const string TutorialOfferPage = "Tutorial offer page";

        [Header("Style")]
        [SerializeField] private TMP_FontAsset headingFont;
        [SerializeField] private TMP_FontAsset bodyFont;
        [SerializeField] private TMP_FontAsset boldFont;
        [SerializeField] private Sprite roundedSprite;

        [SerializeField] private TMP_FontAsset titleFont;
        [SerializeField] private TMP_FontAsset subtitleFont;

        [Tooltip("The layered key art behind the menu, back to front; the menu is a plain background while a layer is empty.")]
        [SerializeField] private MenuKeyArtSprites keyArt;

        [Header("Brand")]
        [Tooltip("The Eclipse emblem above the title, the splash's own sprite.")]
        [SerializeField] private Sprite emblem;
        [SerializeField] private Shader wordmarkShader;

        [Header("Sky")]
        [Tooltip("One picture per ShipKind, in the order of the enum, for the Sky Traffic behind the menu.")]
        [SerializeField] private Sprite[] shipSprites;
        [Tooltip("A soft round light for the ships' engines.")]
        [SerializeField] private Sprite glowSprite;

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

        private const float SeatKindWidth = 82f;
        private const float DifficultyWidth = 112f;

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
        private readonly List<PlayerAvatar> _crewDials = new List<PlayerAvatar>();
        private readonly List<GameObject> _crewEmptySeats = new List<GameObject>();
        private readonly List<CommandDeckGraphic> _crewSegments = new List<CommandDeckGraphic>();
        private readonly List<TMP_Text> _crewSegmentLabels = new List<TMP_Text>();
        private readonly List<Tween> _crewMotions = new List<Tween>();
        private Button _fewerPlayers, _morePlayers;
        private TMP_Text _playerCountLabel;
        private bool _crewShown;
        private readonly List<HoloButton> _turnTimerButtons = new List<HoloButton>();
        private readonly List<GameObject> _nameRows = new List<GameObject>();
        private readonly List<TMP_Text> _seatKindLabels = new List<TMP_Text>();
        private readonly List<HoloButton> _difficultyButtons = new List<HoloButton>();
        private readonly List<RectTransform> _nameAreas = new List<RectTransform>();
        private readonly List<TMP_InputField> _nameFields = new List<TMP_InputField>();
        private readonly List<PlayerAvatar> _avatars = new List<PlayerAvatar>();
        private RectTransform _crewPanel;
        private float _crewTop;
        private RectTransform _developerPanel;
        private RectTransform _clock;
        private RectTransform _launch;
        private TMP_Text _launchLabel, _launchChevrons;
        private TMP_InputField _seedField;
        private TMP_Text _scenarioText;
        private Vector2Int _builtForScreenSize;
        private int _builtForTextSize = -1;
        private PlatformCapabilities _platform;
        private UiStyle _style;
        private SettingsPanel _settings;
        private bool _settingsOpen;
        private HowToPlayPanel _howToPlay;
        private bool _howToPlayOpen;
        private CreditsPanel _credits;
        private bool _creditsOpen;
        private TutorialOfferPanel _tutorialOffer;
        private bool _tutorialOfferOpen;
        private Material _wordmarkMaterial;
        private BrandHandoff.Left? _handoff;
        private Tween _rise;
        private Tween _onlineShake;
        private Tween _onlineDrop;
        private RectTransform _onlineLock;
        private TMP_Text _onlineNote;
        private float _onlineUntil;

        private void Start()
        {
            AudioService.PlayMusic(MusicTrack.MenuTheme);
            _handoff = BrandHandoff.Take();
            if (GameLaunch.Setup is GameSetup last && !last.IsTutorialGame)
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
            _tutorialOffer = new TutorialOfferPanel(style, StartTutorialGame, () => ShowTutorialOffer(false));
            // The first launch offers the Tutorial Game once; offered or not, the offer is remembered.
            if (GameLaunch.Settings.OffersTutorial)
            {
                GameLaunch.Settings.MarkTutorialOffered();
                GameLaunch.SaveSettings();
                _tutorialOfferOpen = true;
            }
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
            if (_onlineNote != null && _onlineNote.gameObject.activeSelf && Time.unscaledTime >= _onlineUntil)
                _onlineNote.gameObject.SetActive(false);
            if (GameLaunch.Settings.ReduceMotion && _onlineLock != null && _onlineShake.isAlive)
            {
                _onlineShake.Stop();
                _onlineLock.anchoredPosition = new Vector2(20f, -12f);
            }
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
            if (_tutorialOfferOpen && back.WasPressedThisFrame()) ShowTutorialOffer(false);
            else if (_creditsOpen && back.WasPressedThisFrame()) ShowCredits(false);
            else if (_settingsOpen && back.WasPressedThisFrame()) ShowSettings(false);
            else if (new Vector2Int(Screen.width, Screen.height) != _builtForScreenSize || Tokens.Type.ScaleVersion != _builtForTextSize) Build();
        }

        private void OnDestroy()
        {
            _onlineShake.Stop();
            _onlineDrop.Stop();
            _rise.Stop();
            StopCrewMotions();
            if (_wordmarkMaterial != null) Destroy(_wordmarkMaterial);
        }

        /// <summary>Builds the menu again for the canvas size it has now.</summary>
        internal void Rebuild() => Build();

        /// <summary>Opens the first-launch offer of the Tutorial Game over the menu, or closes it back to the menu.</summary>
        private void ShowTutorialOffer(bool open)
        {
            _tutorialOfferOpen = open;
            Transition(TutorialOfferPage, open);
        }

        /// <summary>Starts the Tutorial Game for the name the menu has for the first Human Player.</summary>
        private void StartTutorialGame()
        {
            GameLaunch.Settings.MarkTutorialOffered();
            GameLaunch.FadeToGame(GameSetup.ForTutorialGame(_names[0]));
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
            _builtForTextSize = Tokens.Type.ScaleVersion;
            Canvas.ForceUpdateCanvases();
            Ui.Clear(root, keep);
            StopCrewMotions();
            _crewShown = false;
            _developerPanel = null;
            _crewDials.Clear();
            _crewEmptySeats.Clear();
            _crewSegments.Clear();
            _crewSegmentLabels.Clear();
            _turnTimerButtons.Clear();
            _nameRows.Clear();
            _seatKindLabels.Clear();
            _difficultyButtons.Clear();
            _nameAreas.Clear();
            _nameFields.Clear();
            _avatars.Clear();
            _onlineShake.Stop();
            _onlineDrop.Stop();
            _rise.Stop();
            if (keyArt != null && keyArt.Complete) BuildScene();
            else Ui.Stretch(Ui.Panel("Background", root, Tokens.Colors.Background).rectTransform);
            var width = root.rect.width;
            BuildTitle(width);

            var version = _style.Body("Version", root, "v" + ReleaseVersion.Current, Tokens.Type.Label, TextAlignmentOptions.BottomRight, Tokens.Colors.TextMuted);
            version.rectTransform.anchorMin = Vector2.right;
            version.rectTransform.anchorMax = Vector2.right;
            version.rectTransform.pivot = Vector2.right;
            version.rectTransform.anchoredPosition = new Vector2(-32f, 32f);
            version.rectTransform.sizeDelta = new Vector2(200f, 32f);
            FitMenuLabel(version, Tokens.Type.Label, width - 64f, 64f);

            const float panelTop = 290f;
            const float panelHeight = 760f;
            var playersWidth = Mathf.Min(720f, width - 2f * Gap);
            // Wide enough for the longest toggle label beside the seed field, but never so wide that it crowds the players off the screen.
            var developerWidth = Mathf.Clamp(width - playersWidth - 5f * Gap, 820f, 960f);
            var portrait = LayoutRule.ForShape(width, root.rect.height) == ScreenLayout.Portrait;
            if (DeveloperTools.Available && portrait)
            {
                // A portrait screen has no room side by side: the developer settings stand under the players.
                var stacked = Mathf.Min(developerWidth, width - 2f * Gap);
                BuildPlayers(DeckPanel("Players", (width - playersWidth) / 2f, panelTop, playersWidth, panelHeight));
                BuildDeveloperSettings(Panel("Developer settings", (width - stacked) / 2f, panelTop + panelHeight + Gap, stacked, panelHeight));
            }
            else if (DeveloperTools.Available)
            {
                var left = (width - playersWidth - Gap * 3f - developerWidth) / 2f;
                BuildPlayers(DeckPanel("Players", left, panelTop, playersWidth, panelHeight));
                BuildDeveloperSettings(Panel("Developer settings", left + playersWidth + Gap * 3f, panelTop, developerWidth, panelHeight));
            }
            else
            {
                BuildPlayers(DeckPanel("Players", (width - playersWidth) / 2f, panelTop, playersWidth, panelHeight));
            }
            ShowPlayerCount();

            // Read left to right: CREDITS, HOW TO PLAY, SETTINGS, QUIT; two thirds of their old size, in a row above the emblem.
            const float quitWidth = 160f * 2f / 3f;
            const float settingsWidth = 220f * 2f / 3f;
            const float howToPlayWidth = 260f * 2f / 3f;
            const float creditsWidth = 200f * 2f / 3f;
            const float topY = 8f;
            const float topHeight = 48f * 2f / 3f;
            const float topFont = 16f * Tokens.Type.InterfaceScale;
            var right = width - 32f;
            if (_platform.CanQuit)
            {
                var quit = _style.SecondaryButton(root, "QUIT", Application.Quit, size: topFont);
                Ui.Place((RectTransform)quit.transform, right - quitWidth, topY, quitWidth, topHeight);
                right -= quitWidth + TopGap;
            }
            var settingsLeft = right - settingsWidth;
            var settings = _style.SecondaryButton(root, "SETTINGS", () => ShowSettings(true), size: topFont);
            Ui.Place((RectTransform)settings.transform, settingsLeft, topY, settingsWidth, topHeight);
            var howToPlay = _style.SecondaryButton(root, "HOW TO PLAY", () => ShowHowToPlay(true), size: topFont);
            Ui.Place((RectTransform)howToPlay.transform, settingsLeft - TopGap - howToPlayWidth, topY, howToPlayWidth, topHeight);

            var credits = _style.SecondaryButton(root, "CREDITS", () => ShowCredits(true), size: topFont);
            var creditsLeft = settingsLeft - TopGap * 2f - howToPlayWidth - creditsWidth;
            Ui.Place((RectTransform)credits.transform, creditsLeft, topY, creditsWidth, topHeight);

            // TUTORIAL GAME continues the row to the left where it fits; a narrow screen puts it on a row of its own below.
            const float tutorialWidth = 300f * 2f / 3f;
            var tutorial = _style.SecondaryButton(root, "TUTORIAL GAME", () => StartTutorialGame(), size: topFont);
            tutorial.name = "Tutorial Game";
            var fitsInRow = creditsLeft - TopGap - tutorialWidth >= 32f;
            Ui.Place((RectTransform)tutorial.transform, fitsInRow ? creditsLeft - TopGap - tutorialWidth : width - 32f - tutorialWidth,
                fitsInRow ? topY : topY + topHeight + TopGap, tutorialWidth, topHeight);
            if (_creditsOpen) _credits.Build(Ui.Stretch(Ui.Rect(CreditsPage, root)));
            if (_tutorialOfferOpen) _tutorialOffer.Build(Ui.Stretch(Ui.Rect(TutorialOfferPage, root)));

            if (_settingsOpen) _settings.Build(Ui.Stretch(Ui.Rect(SettingsPage, root)));
            if (_howToPlayOpen) _howToPlay.Build(Ui.Stretch(Ui.Rect(HowToPlayPage, root)));
        }

        /// <summary>The Horizon Arena, with Sky Traffic dogfights above the horizon and behind the glass setup panel.</summary>
        private void BuildScene()
        {
            var art = MenuKeyArt.Build(root, keyArt);
            if (shipSprites == null || shipSprites.Length != ShipSpecs.Count) return;
            var sky = Ui.Stretch(Ui.Rect("Sky traffic", art.transform));
            sky.SetSiblingIndex(art.transform.Find("Key art horizon").GetSiblingIndex());
            var traffic = sky.gameObject.AddComponent<SkyTraffic>();
            traffic.Build(shipSprites, glowSprite, () => GameLaunch.Settings.ReduceMotion);
        }

        /// <summary>
        /// The small Eclipse emblem above the outline-glow wordmark, as on the splash. After the splash they start where it left
        /// them and rise together into these places.
        /// </summary>
        private void BuildTitle(float width)
        {
            var mark = Ui.Panel("Emblem", root, Color.white, emblem);
            mark.type = Image.Type.Simple;
            mark.preserveAspect = true;
            var markRect = PlaceCentred(mark.rectTransform, (width - EmblemSize) / 2f, EmblemTop, EmblemSize, EmblemSize);
            mark.enabled = emblem != null;

            var title = Ui.Text("Title", root, headingFont, WordmarkFontSize, Color.white, TextAlignmentOptions.Center, BrandHandoff.WordmarkText,
                scaled: false);
            if (_wordmarkMaterial == null) _wordmarkMaterial = BrandHandoff.StyleWordmark(title, headingFont, wordmarkShader);
            else
            {
                title.characterSpacing = BrandHandoff.WordmarkSpacing;
                title.extraPadding = true;
                title.fontSharedMaterial = _wordmarkMaterial;
                title.UpdateMeshPadding();
            }
            var preferred = title.GetPreferredValues(BrandHandoff.WordmarkText, Mathf.Infinity, Mathf.Infinity).x;
            title.fontSize = WordmarkFontSize * Mathf.Min(1f, (width - 48f) / Mathf.Max(1f, preferred));
            var titleRect = PlaceCentred(title.rectTransform, 0f, WordmarkTop, width, WordmarkHeight);

            var tagline = Ui.Text("Tagline", root, subtitleFont, Tokens.Type.Lead, Tokens.Colors.TextMuted, TextAlignmentOptions.Center,
                "Collect three Complete Systems to rule the galaxy.");
            // Only 130 % wraps: at 100 % and 115 % the line always fits once ScaledText settles, but ScaledText shrinks the
            // label differently during the build than after it, so a "wrap when it does not fit" rule measured here wraps
            // those sizes too (tried in the spec #551 review). Revisit if the menu ever decides wrapping after layout settles.
            if (GameLaunch.Settings.TextSize == TextSize.Percent130)
            {
                tagline.textWrappingMode = TextWrappingModes.Normal;
                // Titillium Web has a tall line box. Let TMP tighten the leading inside the 60 px band before shrinking.
                tagline.lineSpacingAdjustment = tagline.font.faceInfo.capLine - tagline.font.faceInfo.lineHeight;
            }
            Ui.Place(tagline.rectTransform, 0f, WordmarkTop + WordmarkHeight + 4f, width, 36f);
            FitMenuLabel(tagline, Tokens.Type.Lead, width - 2f * Gap, 60f);

            // The hand-off is kept until the rise ends, so a rebuild while it plays (the window settling its size) starts it again
            // rather than dropping the title straight into place.
            if (_handoff is BrandHandoff.Left left && !GameLaunch.Settings.ReduceMotion)
                Rise(markRect, left.EmblemCentre, left.EmblemSize / EmblemSize, titleRect, left.WordmarkCentre, left.WordmarkFontSize / title.fontSize);
            else _handoff = null;
        }

        /// <summary>The smallest a menu label autosizes to, as a share of its type size: below it the text is too small to read.</summary>
        private const float MenuLabelMinShare = 0.6f;

        /// <summary>
        /// Makes room for a menu label's text at its token size: the box grows (wider up to <paramref name="maxWidth"/>, then taller up
        /// to <paramref name="maxHeight"/>) as the text, the language or the Text Size setting need. Only when even the largest box
        /// is too small does the text shrink, and then not below <see cref="MenuLabelMinShare"/> of its size, so it is never cut off.
        /// </summary>
        private static void FitMenuLabel(TMP_Text label, float size, float maxWidth, float maxHeight)
        {
            var rect = label.rectTransform;
            var width = Mathf.Min(maxWidth, Mathf.Max(rect.sizeDelta.x, label.GetPreferredValues(label.text, Mathf.Infinity, Mathf.Infinity).x));
            var height = Mathf.Min(maxHeight, Mathf.Max(rect.sizeDelta.y, label.GetPreferredValues(label.text, width, Mathf.Infinity).y));
            rect.sizeDelta = new Vector2(width, height);
            label.enableAutoSizing = true;
            label.fontSizeMax = Tokens.Type.Scaled(size);
            label.fontSizeMin = Tokens.Type.Scaled(size) * MenuLabelMinShare;
        }

        /// <summary>Places <paramref name="rect"/> like <see cref="Ui.Place"/> does, but pivoting on its centre so it can scale in place.</summary>
        private static RectTransform PlaceCentred(RectTransform rect, float x, float y, float width, float height)
        {
            Ui.Place(rect, x, y, width, height);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(x + width / 2f, -(y + height / 2f));
            return rect;
        }

        /// <summary>Starts the emblem and the wordmark where the splash left them (shares of the screen) and eases them into place together.</summary>
        private void Rise(RectTransform markRect, Vector2 markFrom, float markScale, RectTransform titleRect, Vector2 titleFrom, float titleScale)
        {
            var size = root.rect.size;
            var markHome = markRect.anchoredPosition;
            var titleHome = titleRect.anchoredPosition;
            var markStart = new Vector2(markFrom.x * size.x, (markFrom.y - 1f) * size.y);
            var titleStart = new Vector2(titleFrom.x * size.x, (titleFrom.y - 1f) * size.y);
            void Apply(float k)
            {
                if (markRect == null || titleRect == null) return;
                markRect.anchoredPosition = Vector2.LerpUnclamped(markStart, markHome, k);
                markRect.localScale = Vector3.one * Mathf.LerpUnclamped(markScale, 1f, k);
                titleRect.anchoredPosition = Vector2.LerpUnclamped(titleStart, titleHome, k);
                titleRect.localScale = Vector3.one * Mathf.LerpUnclamped(titleScale, 1f, k);
            }
            Apply(0f);
            _rise = Tween.Custom(0f, 1f, BrandHandoff.RiseDuration, Apply, Ease.OutCubic, useUnscaledTime: true).OnComplete(() => _handoff = null);
        }

        private const float TabHeight = 46f;
        private const float TabPadding = 26f;
        private const float SectionGap = Tokens.Space.S;

        private static float PlaceTabLabel(TMP_Text label, float left)
        {
            label.enableAutoSizing = false;
            var width = Mathf.Ceil(label.preferredWidth);
            Ui.Place(label.rectTransform, left, 0f, width, TabHeight);
            // Reserve the full slant so the padding holds throughout the label's height.
            return left + width + TabPadding + CommandDeckGraphic.TabSlant;
        }

        private void BuildOnlineTab(RectTransform panel, float left)
        {
            _onlineShake.Stop();
            _onlineDrop.Stop();
            const float lockSize = 18f;
            const float lockLeft = CommandDeckGraphic.TabSlant + CommandDeckGraphic.TabSeam + TabPadding;
            var lockHome = new Vector2(lockLeft, -(TabHeight - lockSize) / 2f);
            var tab = DeckGraphic("Online tab", panel, CommandDeckGraphic.Shape.OnlineTab, Tokens.Colors.Slate);
            tab.raycastTarget = true;
            var button = tab.gameObject.AddComponent<Button>();
            button.targetGraphic = tab;
            var label = _style.Heading("ONLINE", tab.transform, "ONLINE", Tokens.Type.Interface(20f),
                colour: Tokens.Colors.TextMuted);
            var width = PlaceTabLabel(label, lockLeft + lockSize + Gap);
            Ui.Place(tab.rectTransform, left, 0f, width, TabHeight);
            _onlineLock = LockGlyph.Create(tab.transform, Tokens.Colors.TextMuted, lockSize);
            _onlineLock.name = "Online lock";
            Ui.Place(_onlineLock, lockHome.x, -lockHome.y, lockSize, lockSize);
            var noteLeft = left + 38f;
            _onlineNote = _style.Body("Online note", panel, "Online play is coming soon.", Tokens.Type.Interface(16f),
                TextAlignmentOptions.TopLeft, Tokens.Colors.TextMuted);
            Ui.Place(_onlineNote.rectTransform, noteLeft, 50f, panel.rect.width - noteLeft - Gap, _onlineNote.preferredHeight + 8f);
            _onlineNote.gameObject.SetActive(false);
            button.onClick.AddListener(() =>
            {
                _onlineShake.Stop();
                _onlineDrop.Stop();
                _onlineLock.anchoredPosition = lockHome;
                _onlineNote.gameObject.SetActive(true);
                _onlineUntil = Time.unscaledTime + 2f;
                if (!GameLaunch.Settings.ReduceMotion)
                {
                    _onlineShake = Tween.Custom(0f, 1f, 0.32f, k =>
                    {
                        if (_onlineLock != null)
                            _onlineLock.anchoredPosition = lockHome + Vector2.right * (Mathf.Sin(k * Mathf.PI * 8f) * 4f * (1f - k));
                    }, useUnscaledTime: true).OnComplete(() => _onlineLock.anchoredPosition = lockHome);
                    _onlineDrop = Tween.UIAnchoredPositionY(_onlineNote.rectTransform, -44f, -50f, 0.15f,
                        Ease.OutCubic, useUnscaledTime: true);
                }
                else _onlineNote.rectTransform.anchoredPosition = new Vector2(noteLeft, -50f);
            });
        }

        /// <summary>
        /// The Command deck: a crew size stepper, a crew card per seat with editable name, kind and Difficulty,
        /// slanted Turn Timer keys, and the LAUNCH bar. The controls keep their existing GameSetup bindings.
        /// </summary>
        private void BuildPlayers(RectTransform panel)
        {
            _crewPanel = panel;
            var width = panel.rect.width;
            var tab = DeckGraphic("Mission tab", panel, CommandDeckGraphic.Shape.Tab, Tokens.Colors.Accent);
            var mission = _style.Heading("NEW MISSION", panel, "NEW MISSION", Tokens.Type.Interface(20f), colour: Tokens.Colors.Background);
            mission.characterSpacing = 4f;
            var missionWidth = PlaceTabLabel(mission, TabPadding);
            Ui.Place(tab.rectTransform, 0f, 0f, missionWidth, TabHeight);
            BuildOnlineTab(panel, missionWidth - CommandDeckGraphic.TabSlant);
            var stepperTop = PlaceDeckLabel(panel, "CREW SIZE", 36f, TabHeight + Gap) + SectionGap;
            var portrait = LayoutRule.ForShape(root.rect.width, root.rect.height) == ScreenLayout.Portrait;
            var arrowSize = portrait ? 60f : 52f;
            var stepperLeft = portrait ? (width - 270f) / 2f : 36f;
            const float countWidth = 110f;
            _playerCountLabel = _style.Heading("Player count", panel, _playerCount.ToString(), Tokens.Type.Interface(58f),
                TextAlignmentOptions.Center, Tokens.Colors.Text);
            _playerCountLabel.enableAutoSizing = false;
            var stepperHeight = Mathf.Max(arrowSize, Mathf.Ceil(_playerCountLabel.preferredHeight));
            Ui.Place(_playerCountLabel.rectTransform, stepperLeft + arrowSize + 20f, stepperTop, countWidth, stepperHeight);
            var arrowTop = stepperTop + (stepperHeight - arrowSize) / 2f;
            _fewerPlayers = StepperArrow(panel, "Fewer players", CommandDeckGraphic.Shape.Previous, -1);
            Ui.Place((RectTransform)_fewerPlayers.transform, stepperLeft, arrowTop, arrowSize, arrowSize);
            var segmentTop = stepperTop + stepperHeight;
            const float segmentHeight = 32f;
            for (var count = CoreInfo.MinPlayers; count <= CoreInfo.MaxPlayers; count++)
            {
                var selectedCount = count;
                // Drawn as a shape of the deck, like the stepper arrows and seats, so the shape is also the click target.
                var segment = DeckGraphic("Crew size " + count, panel, CommandDeckGraphic.Shape.Segment, Tokens.Colors.Accent);
                Ui.Place(segment.rectTransform, stepperLeft + 52f + (count - CoreInfo.MinPlayers) * 44f, segmentTop, 40f, segmentHeight);
                segment.raycastTarget = true;
                var button = segment.gameObject.AddComponent<Button>();
                button.targetGraphic = segment;
                button.transition = Selectable.Transition.None;
                button.onClick.AddListener(() => SetPlayerCount(selectedCount));
                _crewSegments.Add(segment);
                var label = _style.Heading("Size", segment.transform, count.ToString(), Tokens.Type.Interface(10f), TextAlignmentOptions.Center);
                Ui.Place(label.rectTransform, 0f, 8f, 40f, segmentHeight - 8f);
                _crewSegmentLabels.Add(label);
            }
            _morePlayers = StepperArrow(panel, "More players", CommandDeckGraphic.Shape.Next, 1);
            Ui.Place((RectTransform)_morePlayers.transform, stepperLeft + arrowSize + 150f, arrowTop, arrowSize, arrowSize);
            var segmentBottom = segmentTop + segmentHeight;
            var seats = Ui.Rect("Crew seats", panel);
            var seatsTop = portrait ? segmentBottom + SectionGap : arrowTop;
            Ui.Place(seats, portrait ? (width - 248f) / 2f : width - 284f, seatsTop, 248f, 62f);
            for (var seat = 0; seat < CoreInfo.MaxPlayers; seat++)
            {
                var index = seat;
                // The seat takes the click through whichever child is shown: the Dial of a seat in play, or the empty seat's dashed ring.
                var chair = Ui.Rect("Crew seat " + (seat + 1), seats);
                Ui.Place(chair, seat * 52f, 0f, 40f, 40f);
                var button = chair.gameObject.AddComponent<Button>();
                button.transition = Selectable.Transition.None;
                button.onClick.AddListener(() => SetPlayerCount(index + 1));
                var dial = PlayerAvatar.Create("Dial", chair, _style.HeadingFont, CrewColour(seat), "", 40f);
                Ui.Stretch(dial.rectTransform);
                dial.raycastTarget = true;
                _crewDials.Add(dial);
                var empty = DeckGraphic("Empty seat", chair, CommandDeckGraphic.Shape.EmptySeat, Tokens.Colors.Slate);
                Ui.Stretch(empty.rectTransform);
                empty.raycastTarget = true;
                // Like the stepper arrows, the seat is a shape of the Command deck: its target graphic is the deck's seat shape.
                button.targetGraphic = empty;
                var plus = _style.Heading("Plus", empty.transform, "+", Tokens.Type.Interface(16f), TextAlignmentOptions.Center, Tokens.Colors.Slate);
                Ui.Stretch(plus.rectTransform);
                _crewEmptySeats.Add(empty.gameObject);
                if (seat != 0) continue;
                var you = _style.Heading("You label", seats, "YOU", Tokens.Type.Interface(9f), TextAlignmentOptions.Center, Tokens.Colors.TextMuted);
                you.characterSpacing = 2f;
                Ui.Place(you.rectTransform, -4f, 46f, 48f, 16f);
            }

            var crewLabelTop = Mathf.Max(segmentBottom, seatsTop + seats.rect.height) + SectionGap;
            _crewTop = PlaceDeckLabel(panel, "CREW", 36f, crewLabelTop) + SectionGap;
            var cardWidth = (width - 72f - 20f) / 2f;
            for (var seat = 0; seat < CoreInfo.MaxPlayers; seat++)
            {
                var index = seat;
                var tint = CrewColour(seat);
                var card = DeckGraphic($"Seat {seat + 1}", panel, CommandDeckGraphic.Shape.Card, tint);
                var row = card.rectTransform;
                var avatar = PlayerAvatar.Create("Avatar", row, _style.HeadingFont, tint, "", 62f);
                Ui.Place(avatar.rectTransform, 14f, 24f, 62f, 62f);
                _avatars.Add(avatar);

                var nameArea = Ui.Rect("Name", row);
                Ui.Place(nameArea, 86f, 14f, cardWidth - 100f, 40f);
                _nameAreas.Add(nameArea);
                var field = InputField(nameArea, "", _names[seat], TMP_InputField.ContentType.Standard);
                field.characterLimit = 16;
                field.pointSize = Tokens.Type.Interface(24f);
                Ui.Stretch(field.textViewport, 10f, 0f, 8f, 0f);
                foreach (var text in new[] { field.textComponent, (TMP_Text)field.placeholder })
                {
                    text.enableAutoSizing = true;
                    text.fontSizeMin = Tokens.Type.Interface(16f);
                    text.fontSizeMax = Tokens.Type.Scaled(Tokens.Type.Interface(24f));
                }
                field.onValueChanged.AddListener(value =>
                {
                    _names[index] = value;
                    ShowNames();
                });
                field.onEndEdit.AddListener(_ => ShowNames(commitEdits: true));
                Ui.Stretch((RectTransform)field.transform);
                _nameFields.Add(field);

                var kind = _style.SecondaryButton(row, "Kind", () =>
                {
                    _seats[index] = _seats[index] == SeatKind.HumanPlayer ? SeatKind.AIPlayer : SeatKind.HumanPlayer;
                    ShowSeats();
                }, size: Tokens.Type.Interface(18f), font: boldFont);
                Ui.Place((RectTransform)kind.transform, 86f, 60f, SeatKindWidth, 32f);
                _seatKindLabels.Add(kind.GetComponentInChildren<TMP_Text>());
                var difficulty = _style.SecondaryButton(row, "Difficulty", () =>
                {
                    var all = (Difficulty[])System.Enum.GetValues(typeof(Difficulty));
                    _difficulties[index] = all[(System.Array.IndexOf(all, _difficulties[index]) + 1) % all.Length];
                    ShowSeats();
                }, size: Tokens.Type.Interface(18f), font: boldFont);
                Ui.Place((RectTransform)difficulty.transform, 86f + SeatKindWidth + 6f, 60f, DifficultyWidth, 32f);
                _difficultyButtons.Add(difficulty);
                _nameRows.Add(row.gameObject);
            }
            ShowSeats();

            _clock = Ui.Rect("Turn Clock", panel);
            Ui.Place(_clock, 36f, 0f, width - 72f, 0f);
            var timerTop = PlaceDeckLabel(_clock, "TURN CLOCK", 0f, 0f) + SectionGap;
            _clock.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, timerTop + ButtonHeight);
            var timerWidth = (_clock.rect.width - (GameSetup.TurnTimers.Count - 1) * 12f) / GameSetup.TurnTimers.Count;
            for (var i = 0; i < GameSetup.TurnTimers.Count; i++)
            {
                var seconds = GameSetup.TurnTimers[i];
                var button = DeckButton(_clock, seconds == 0 ? "OFF" : $"{seconds}s", () =>
                {
                    _turnTimer = seconds;
                    ShowTurnTimer();
                }, CommandDeckGraphic.Shape.Key);
                Ui.Place((RectTransform)button.transform, i * (timerWidth + 12f), timerTop, timerWidth, ButtonHeight);
                _turnTimerButtons.Add(button);
            }
            ShowTurnTimer();
            var launch = DeckButton(panel, "LAUNCH", StartGame, CommandDeckGraphic.Shape.Launch, primary: true);
            _launch = (RectTransform)launch.transform;
            _launchLabel = launch.transform.Find("Label").GetComponent<TMP_Text>();
            _launchChevrons = _style.Heading("Launch chevrons", launch.transform, ">>>", Tokens.Type.Interface(24f), TextAlignmentOptions.Center, Tokens.Colors.Background);
        }

        private static Color CrewColour(int seat) => new[]
        {
            new Color32(113, 216, 227, 255), new Color32(164, 139, 250, 255),
            new Color32(245, 190, 102, 255), new Color32(114, 168, 250, 255), new Color32(116, 221, 166, 255)
        }[seat];

        private void ShowNames(bool commitEdits = false)
        {
            var names = GameSetup.ResolveNames(_seats.Take(_playerCount).ToArray(), _names);
            for (var seat = 0; seat < names.Count; seat++)
            {
                var field = _nameFields[seat];
                if (commitEdits && !string.IsNullOrWhiteSpace(_names[seat]))
                {
                    _names[seat] = names[seat];
                    field.SetTextWithoutNotify(names[seat]);
                }
                ((TMP_Text)field.placeholder).text = names[seat];
                var initial = PlayerAvatar.InitialOf(names[seat]);
                _avatars[seat].Initial = initial;
                _crewDials[seat].Initial = initial;
            }
        }

        private Button StepperArrow(Transform parent, string name, CommandDeckGraphic.Shape shape, int delta)
        {
            var graphic = DeckGraphic(name, parent, shape, Tokens.Colors.Accent);
            graphic.raycastTarget = true;
            var button = graphic.gameObject.AddComponent<Button>();
            button.targetGraphic = graphic;
            var colours = button.colors;
            colours.normalColor = Tokens.Colors.Accent;
            colours.highlightedColor = Tokens.Colors.Accent;
            colours.selectedColor = Tokens.Colors.Accent;
            colours.pressedColor = Color.white;
            colours.disabledColor = new Color32(34, 48, 90, 255);
            button.colors = colours;
            button.onClick.AddListener(() => SetPlayerCount(_playerCount + delta));
            return button;
        }

        private void SetPlayerCount(int count)
        {
            var next = Mathf.Clamp(count, CoreInfo.MinPlayers, CoreInfo.MaxPlayers);
            if (next == _playerCount) return;
            _playerCount = next;
            ShowPlayerCount();
        }

        private void StopCrewMotions()
        {
            foreach (var motion in _crewMotions) motion.Stop();
            _crewMotions.Clear();
        }

        private static CommandDeckGraphic DeckGraphic(string name, Transform parent, CommandDeckGraphic.Shape shape, Color tint)
        {
            var graphic = Ui.Rect(name, parent, typeof(CommandDeckGraphic)).GetComponent<CommandDeckGraphic>();
            graphic.Drawing = shape;
            graphic.color = tint;
            graphic.raycastTarget = false;
            return graphic;
        }

        private HoloButton DeckButton(Transform parent, string label, UnityEngine.Events.UnityAction clicked,
            CommandDeckGraphic.Shape shape, bool primary = false)
        {
            var fill = DeckGraphic(label, parent, shape, Color.white);
            fill.raycastTarget = true;
            var button = fill.gameObject.AddComponent<HoloButton>();
            var text = _style.Heading("Label", fill.transform, label, Tokens.Type.Interface(primary ? 32f : 26f), TextAlignmentOptions.Center);
            Ui.Stretch(text.rectTransform, 12f, 0f, primary ? 80f : 12f, 0f);
            button.Setup(primary ? ButtonKind.Primary : ButtonKind.Secondary, fill, text,
                chosenLabel: primary ? null : (Color?)Tokens.Colors.Accent);
            button.onClick.AddListener(clicked);
            return button;
        }

        private RectTransform DeckPanel(string name, float x, float y, float width, float height)
        {
            var panel = Ui.Rect(name, root);
            Ui.Place(panel, x, y, width, height);
            var frame = DeckGraphic("Command deck frame", panel, CommandDeckGraphic.Shape.Frame, Color.white);
            Ui.Stretch(frame.rectTransform, 0f, 46f, 0f, 0f);
            return panel;
        }

        /// <summary>
        /// The fixed seed, auto-play, open hands, AI Players only and AI reasoning settings, and the scenario launcher with
        /// the hovered scenario's description.
        /// </summary>
        private void BuildDeveloperSettings(RectTransform panel)
        {
            _developerPanel = panel;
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
            var handsToggle = Toggle(panel, "Open hands (no Handoff Screen)", _openHands, on => _openHands = on);
            var reasoningToggle = Toggle(panel, "AI reasoning (Console)", _logAIReasoning, on => _logAIReasoning = on);
            var aiOnlyToggle = Toggle(panel, "AI Players only (Spectator View, every hand open)", _aiPlayersOnly, on => _aiPlayersOnly = on);

            // Auto-play and AI reasoning share a row with the seed and the open hands while their whole labels fit the column
            // right of them (a narrow panel, as in portrait, has no such room); otherwise each takes a row of its own.
            const float rightColumn = 536f;
            var rightRoom = width - rightColumn - 32f;
            var needed = Mathf.Max(LabelRoomNeeded(autoToggle), LabelRoomNeeded(reasoningToggle));
            var rowStep = ButtonHeight + Gap;
            var scenariosTop = 284f;
            if (rightRoom >= needed)
            {
                Ui.Place(autoToggle, rightColumn, 72f, rightRoom, ButtonHeight);
                Ui.Place(handsToggle, 32f, 72f + rowStep, 480f, ButtonHeight);
                Ui.Place(reasoningToggle, rightColumn, 72f + rowStep, rightRoom, ButtonHeight);
                Ui.Place(aiOnlyToggle, 32f, 72f + 2f * rowStep, width - 64f, ButtonHeight);
            }
            else
            {
                Ui.Place(autoToggle, 32f, 72f + rowStep, width - 64f, ButtonHeight);
                Ui.Place(handsToggle, 32f, 72f + 2f * rowStep, width - 64f, ButtonHeight);
                Ui.Place(reasoningToggle, 32f, 72f + 3f * rowStep, width - 64f, ButtonHeight);
                Ui.Place(aiOnlyToggle, 32f, 72f + 4f * rowStep, width - 64f, ButtonHeight);
                scenariosTop += 2f * rowStep;
                panel.sizeDelta += new Vector2(0f, 2f * rowStep);
            }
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

        /// <summary>The width a toggle needs to show its whole label: the box, the space after it and the text.</summary>
        private static float LabelRoomNeeded(RectTransform toggle)
        {
            var label = toggle.Find("Label").GetComponent<TMP_Text>();
            return Tokens.Size.CheckBox + Tokens.Space.L + Mathf.Ceil(label.GetPreferredValues(label.text).x) + 4f;
        }

        /// <summary>Highlights the chosen player count and shows a name field per seat in play.</summary>
        private void ShowPlayerCount()
        {
            StopCrewMotions();
            _playerCountLabel.text = _playerCount.ToString();
            _fewerPlayers.interactable = _playerCount > CoreInfo.MinPlayers;
            _morePlayers.interactable = _playerCount < CoreInfo.MaxPlayers;
            for (var i = 0; i < _crewSegments.Count; i++)
            {
                var tint = i + CoreInfo.MinPlayers <= _playerCount ? Tokens.Colors.Accent : Tokens.Colors.TextMuted;
                _crewSegments[i].color = tint;
                _crewSegmentLabels[i].color = tint;
            }
            for (var i = 0; i < _crewDials.Count; i++)
            {
                var filled = i < _playerCount;
                _crewDials[i].gameObject.SetActive(filled);
                _crewEmptySeats[i].SetActive(!filled);
            }
            ShowNames(commitEdits: true);
            var width = _crewPanel.rect.width;
            var portrait = LayoutRule.ForShape(root.rect.width, root.rect.height) == ScreenLayout.Portrait;
            var cardWidth = (width - 92f) / 2f;
            var cardHeight = _playerCount > 4 ? 72f : _playerCount > 2 ? 98f : 110f;
            for (var seat = 0; seat < _nameRows.Count; seat++)
            {
                var row = (RectTransform)_nameRows[seat].transform;
                var wasVisible = row.gameObject.activeSelf;
                var visible = seat < _playerCount;
                var from = row.anchoredPosition;
                Ui.Place(row, 36f + seat % 2 * (cardWidth + 20f), _crewTop + seat / 2 * (cardHeight + 10f), cardWidth, cardHeight);
                var target = row.anchoredPosition;
                var group = row.GetComponent<CanvasGroup>();
                if (group == null) group = row.gameObject.AddComponent<CanvasGroup>();
                group.interactable = group.blocksRaycasts = visible;
                if (!_crewShown || GameLaunch.Settings.ReduceMotion || (!wasVisible && !visible))
                {
                    row.gameObject.SetActive(visible);
                    group.alpha = 1f;
                }
                else
                {
                    row.gameObject.SetActive(true);
                    var start = visible ? (wasVisible ? from : target + Vector2.right * 40f) : from;
                    var end = visible ? target : from + Vector2.right * 40f;
                    row.anchoredPosition = start;
                    _crewMotions.Add(Tween.UIAnchoredPosition(row, start, end, 0.22f, Ease.OutCubic, useUnscaledTime: true));
                    _crewMotions.Add(Tween.Alpha(group, wasVisible ? group.alpha : 0f, visible ? 1f : 0f, 0.22f,
                        useUnscaledTime: true).OnComplete(() => row.gameObject.SetActive(visible), warnIfTargetDestroyed: false));
                }
                var compact = cardHeight < 90f;
                Ui.Place((RectTransform)row.Find("Avatar"), 14f, compact ? 12f : 24f, compact ? 48f : 62f, compact ? 48f : 62f);
                Ui.Place(_nameAreas[seat], 86f, compact ? 4f : 12f, cardWidth - 100f, compact ? 30f : 40f);
                Ui.Place((RectTransform)row.Find("Kind"), 86f, compact ? 38f : 60f, SeatKindWidth, compact ? 28f : 32f);
                Ui.Place((RectTransform)_difficultyButtons[seat].transform, 86f + SeatKindWidth + 6f, compact ? 38f : 60f,
                    Mathf.Min(DifficultyWidth, cardWidth - 86f - SeatKindWidth - 16f), compact ? 28f : 32f);
            }
            var rows = (_playerCount + 1) / 2;
            _crewShown = true;
            var clockTop = _crewTop + rows * cardHeight + (rows - 1) * 10f + 2f * SectionGap;
            _clock.anchoredPosition = new Vector2(36f, -clockTop);
            const float launchHeight = 92f;
            var nominalHeight = (_playerCount <= 2 ? 700f : 760f) + (portrait ? 72f : 0f);
            var launchTop = Mathf.Max(nominalHeight - 136f, clockTop + _clock.rect.height + SectionGap);
            Ui.Place(_launch, 36f, launchTop, width - 112f, launchHeight);
            PlaceLaunchLabel(width - 112f, launchHeight);

            var height = Mathf.Max(nominalHeight, launchTop + launchHeight + Gap);
            _crewPanel.sizeDelta = new Vector2(width, height);
            if (portrait && _developerPanel != null)
                _developerPanel.anchoredPosition = new Vector2(_developerPanel.anchoredPosition.x,
                    _crewPanel.anchoredPosition.y - height - Gap);
        }

        /// <summary>The air between LAUNCH and its chevrons, and the depth of the bar's arrow tip.</summary>
        private const float LaunchChevronGap = 20f;
        private const float LaunchTip = 46f;

        /// <summary>Centres LAUNCH and its chevrons together on the bar's body, as the mockup does.</summary>
        private void PlaceLaunchLabel(float width, float height)
        {
            var label = _launchLabel.GetPreferredValues(_launchLabel.text).x;
            var chevrons = _launchChevrons.GetPreferredValues(_launchChevrons.text).x;
            var left = (width - LaunchTip - (label + LaunchChevronGap + chevrons)) / 2f;
            Ui.Place(_launchLabel.rectTransform, left, 0f, label, height);
            Ui.Place(_launchChevrons.rectTransform, left + label + LaunchChevronGap, 0f, chevrons, height);
        }

        /// <summary>Highlights the chosen Turn Timer.</summary>
        private void ShowTurnTimer()
        {
            for (var i = 0; i < _turnTimerButtons.Count; i++) Highlight(_turnTimerButtons[i], GameSetup.TurnTimers[i] == _turnTimer);
        }

        private static void Highlight(HoloButton button, bool chosen) => button.Chosen = chosen;

        /// <summary>
        /// Shows each seat's kind, Difficulty and name.
        /// </summary>
        private void ShowSeats()
        {
            for (var seat = 0; seat < _seatKindLabels.Count; seat++)
            {
                var ai = _seats[seat] == SeatKind.AIPlayer;
                _seatKindLabels[seat].text = ai ? "AI" : "HUMAN";
                _difficultyButtons[seat].gameObject.SetActive(ai);
                _difficultyButtons[seat].GetComponentInChildren<TMP_Text>().text = _difficulties[seat].ToString().ToUpperInvariant();
            }
            ShowNames(commitEdits: true);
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

        private float PlaceDeckLabel(RectTransform parent, string text, float x, float y)
        {
            var label = _style.SectionLabel(text, parent, text);
            label.enableAutoSizing = false;
            var height = Mathf.Ceil(label.preferredHeight);
            Ui.Place(label.rectTransform, x, y, parent.rect.width - 2f * x, height);
            return y + height;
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
