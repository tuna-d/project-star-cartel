using System;
using System.Collections.Generic;
using System.Linq;

namespace StarCartel.Interaction
{
    /// <summary>
    /// Where <see cref="Settings"/> are kept between runs of the game: the game keeps them in PlayerPrefs, tests in
    /// memory. Values are strings by key; <see cref="Save"/> writes them out.
    /// </summary>
    public interface ISettingsStore
    {
        bool TryGet(string key, out string value);

        void Set(string key, string value);

        void Save();
    }

    /// <summary>How long AI Players pause before each step, so their moves can be followed.</summary>
    public enum AISpeed
    {
        Slow,
        Normal,
        Fast,
    }

    /// <summary>Whether the game fills the screen or runs in a window.</summary>
    public enum DisplayMode
    {
        Fullscreen,
        Windowed,
    }

    /// <summary>How big the interface text is drawn, as a percentage of its normal size; card faces keep their size.</summary>
    public enum TextSize
    {
        Percent100 = 100,
        Percent115 = 115,
        Percent130 = 130,
    }

    /// <summary>A screen resolution, in pixels.</summary>
    public readonly struct DisplayResolution : IEquatable<DisplayResolution>
    {
        public int Width { get; }
        public int Height { get; }

        public DisplayResolution(int width, int height)
        {
            Width = width;
            Height = height;
        }

        /// <summary>The resolution <paramref name="text"/> names as width x height, or null when it names none.</summary>
        internal static DisplayResolution? Parse(string text)
        {
            var parts = (text ?? "").Split('x');
            if (parts.Length != 2 || !int.TryParse(parts[0], out var width) || !int.TryParse(parts[1], out var height)) return null;
            return width > 0 && height > 0 ? new DisplayResolution(width, height) : (DisplayResolution?)null;
        }

        /// <summary>The resolution as it is stored: width x height.</summary>
        internal string Store() => $"{Width}x{Height}";

        public bool Equals(DisplayResolution other) => Width == other.Width && Height == other.Height;

        public override bool Equals(object obj) => obj is DisplayResolution other && Equals(other);

        public override int GetHashCode() => Width * 31 + Height;

        public override string ToString() => $"{Width} × {Height}";
    }

    /// <summary>
    /// The player's settings, each with a default, loaded from and saved to an <see cref="ISettingsStore"/>: the Human
    /// Player's name, which the main menu prefills and remembers when a game starts, Auto end turn, AI speed, and the
    /// display mode and resolution, which the game applies to the window, and the Music and Sound volumes, Reduce Motion,
    /// Text Size, Tips with the Tips already shown, and Action Summary.
    /// </summary>
    public sealed class Settings
    {
        private const string PlayerNameKey = "PlayerName";
        private const string AutoEndTurnKey = "AutoEndTurn";
        private const string AISpeedKey = "AISpeed";
        private const string DisplayModeKey = "DisplayMode";
        private const string ResolutionKey = "Resolution";
        private const string MusicVolumeKey = "MusicVolume";
        private const string SoundVolumeKey = "SoundVolume";
        private const string ReduceMotionKey = "ReduceMotion";
        private const string TextSizeKey = "TextSize";
        private const string TipsOnKey = "TipsOn";
        private const string TipsSeenKey = "TipsSeen";
        private const string ActionSummaryOnKey = "ActionSummaryOn";
        private const string TutorialOfferedKey = "TutorialOffered";

        private int _musicVolume = 60;
        private int _soundVolume = 80;

        /// <summary>
        /// The name the first Human Player seat is prefilled with; blank by default, which leaves the seat its default
        /// name.
        /// </summary>
        public string PlayerName { get; set; } = "";

        /// <summary>
        /// End the Human Player's turn on its own once ending it is the only legal move left (see
        /// <see cref="HotSeatSession.AutoEndTurn"/>); on by default.
        /// </summary>
        public bool AutoEndTurn { get; set; } = true;

        /// <summary>How long AI Players pause before each step; Normal by default.</summary>
        public AISpeed AISpeed { get; set; } = AISpeed.Normal;

        /// <summary>
        /// Seconds an AI Player waits before each step at <see cref="AISpeed"/>, once the events before it have played:
        /// 1.2 at Normal, long enough to follow their moves.
        /// </summary>
        public float AIStepDelay => StepDelayOf(AISpeed);

        /// <summary>Whether the game fills the screen or runs in a window; fullscreen by default.</summary>
        public DisplayMode DisplayMode { get; set; } = DisplayMode.Fullscreen;

        /// <summary>The resolution the game runs at; none by default, which keeps the one the game starts at.</summary>
        public DisplayResolution? Resolution { get; set; }

        /// <summary>How loud the music plays, as a whole percentage from 0 (silent) to 100; 60 by default. Values outside the range stop at its ends.</summary>
        public int MusicVolume
        {
            get => _musicVolume;
            set => _musicVolume = Clamp(value);
        }

        /// <summary>How loud sound effects play, as a whole percentage from 0 (silent) to 100; 80 by default. Values outside the range stop at its ends.</summary>
        public int SoundVolume
        {
            get => _soundVolume;
            set => _soundVolume = Clamp(value);
        }

        /// <summary>
        /// Keep the screen calm: cards stop swaying and drifting, and <see cref="Feedback"/> leaves out shakes, flashes and
        /// bursts, while card flights stay; off by default.
        /// </summary>
        public bool ReduceMotion { get; set; }

        /// <summary>
        /// How big every text except those on card faces is drawn: 100, 115 or 130 percent; 100 by default.
        /// </summary>
        public TextSize TextSize { get; set; } = TextSize.Percent100;

        /// <summary><see cref="TextSize"/> as a factor: 1, 1.15 or 1.3.</summary>
        public float TextScale => (int)TextSize / 100f;
        /// <summary>The Tips setting: on by default, and which Tips the player has been shown (see <see cref="TipBook"/>).</summary>
        public TipBook Tips { get; } = new TipBook();

        /// <summary>Whether to show the Action Summary after actions against the viewer. On by default.</summary>
        public bool ActionSummaryOn { get; set; } = true;

        /// <summary>Whether the game still offers the Tutorial Game: on the first launch only, until <see cref="MarkTutorialOffered"/> and a save remember it was offered.</summary>
        public bool OffersTutorial => !TutorialOffered;

        /// <summary>Whether the Tutorial Game was offered or started before; saved with the other settings.</summary>
        public bool TutorialOffered { get; set; }

        /// <summary>Remembers that the Tutorial Game was offered or started, so it is not offered again once the settings are saved.</summary>
        public void MarkTutorialOffered() => TutorialOffered = true;

        /// <summary><see cref="MusicVolume"/> as a gain from 0 (silent) to 1.</summary>
        public float MusicLevel => _musicVolume / 100f;

        /// <summary><see cref="SoundVolume"/> as a gain from 0 (silent) to 1.</summary>
        public float SoundLevel => _soundVolume / 100f;

        private static int Clamp(int percent) => percent < 0 ? 0 : percent > 100 ? 100 : percent;

        /// <summary>The settings in <paramref name="store"/>, with the defaults for any it lacks.</summary>
        public static Settings Load(ISettingsStore store)
        {
            var settings = new Settings();
            if (store.TryGet(PlayerNameKey, out var name)) settings.PlayerName = name ?? "";
            if (store.TryGet(AutoEndTurnKey, out var autoEndTurn) && bool.TryParse(autoEndTurn, out var on)) settings.AutoEndTurn = on;
            if (store.TryGet(AISpeedKey, out var aiSpeed) && Enum.TryParse(aiSpeed, out AISpeed speed) && Enum.IsDefined(typeof(AISpeed), speed))
                settings.AISpeed = speed;
            if (store.TryGet(DisplayModeKey, out var displayMode) && Enum.TryParse(displayMode, out DisplayMode mode) && Enum.IsDefined(typeof(DisplayMode), mode))
                settings.DisplayMode = mode;
            if (store.TryGet(ResolutionKey, out var resolution)) settings.Resolution = DisplayResolution.Parse(resolution);
            if (store.TryGet(MusicVolumeKey, out var music) && int.TryParse(music, out var musicVolume)) settings.MusicVolume = musicVolume;
            if (store.TryGet(SoundVolumeKey, out var sound) && int.TryParse(sound, out var soundVolume)) settings.SoundVolume = soundVolume;
            if (store.TryGet(ReduceMotionKey, out var reduceMotion) && bool.TryParse(reduceMotion, out var reduced)) settings.ReduceMotion = reduced;
            if (store.TryGet(TextSizeKey, out var textSize) && int.TryParse(textSize, out var percent) && Enum.IsDefined(typeof(TextSize), percent))
                settings.TextSize = (TextSize)percent;
            if (store.TryGet(TipsOnKey, out var tipsOn) && bool.TryParse(tipsOn, out var tipsAreOn)) settings.Tips.On = tipsAreOn;
            if (store.TryGet(TipsSeenKey, out var tipsSeen)) settings.Tips.LoadSeen(tipsSeen);
            if (store.TryGet(ActionSummaryOnKey, out var actionSummaryOn) && bool.TryParse(actionSummaryOn, out var summariesAreOn))
                settings.ActionSummaryOn = summariesAreOn;
            if (store.TryGet(TutorialOfferedKey, out var tutorialOffered) && bool.TryParse(tutorialOffered, out var offered)) settings.TutorialOffered = offered;
            return settings;
        }

        /// <summary>Writes every setting to <paramref name="store"/> and saves it.</summary>
        public void Save(ISettingsStore store)
        {
            store.Set(PlayerNameKey, PlayerName);
            store.Set(AutoEndTurnKey, AutoEndTurn.ToString());
            store.Set(AISpeedKey, AISpeed.ToString());
            store.Set(DisplayModeKey, DisplayMode.ToString());
            store.Set(ResolutionKey, Resolution?.Store() ?? "");
            store.Set(MusicVolumeKey, MusicVolume.ToString());
            store.Set(SoundVolumeKey, SoundVolume.ToString());
            store.Set(ReduceMotionKey, ReduceMotion.ToString());
            store.Set(TextSizeKey, ((int)TextSize).ToString());
            store.Set(TipsOnKey, Tips.On.ToString());
            store.Set(TipsSeenKey, Tips.StoreSeen());
            store.Set(ActionSummaryOnKey, ActionSummaryOn.ToString());
            store.Set(TutorialOfferedKey, TutorialOffered.ToString());
            store.Save();
        }

        /// <summary>
        /// The names the main menu's name fields open with, by seat: <see cref="PlayerName"/> in the first Human Player
        /// seat of <paramref name="seats"/>, and none in the others.
        /// </summary>
        public IReadOnlyList<string> PrefilledNames(IReadOnlyList<SeatKind> seats)
        {
            var names = new string[seats.Count];
            var seat = FirstHumanPlayerSeat(seats);
            if (seat >= 0 && PlayerName.Length > 0) names[seat] = PlayerName;
            return names;
        }

        /// <summary>
        /// Takes the name of the first Human Player in <paramref name="setup"/> as <see cref="PlayerName"/>, or a blank
        /// name when that seat kept its default name. A setup with no Human Player leaves it as it is.
        /// </summary>
        public void RememberPlayerName(GameSetup setup)
        {
            var seat = FirstHumanPlayerSeat(setup.Seats);
            if (seat < 0) return;
            var name = setup.PlayerNames[seat];
            PlayerName = name == GameSetup.DefaultNames(setup.Seats)[seat] ? "" : name;
        }

        /// <summary>
        /// The resolutions the Settings screen offers out of those the screen supports, <paramref name="available"/>:
        /// each once, from the smallest.
        /// </summary>
        public static IReadOnlyList<DisplayResolution> ResolutionChoices(IEnumerable<DisplayResolution> available) =>
            available.Distinct().OrderBy(r => r.Width).ThenBy(r => r.Height).ToList();

        /// <summary>The supported sizes that fit the work area after allowing for the window frame.</summary>
        public static IReadOnlyList<DisplayResolution> ResolutionChoices(IEnumerable<DisplayResolution> available, DisplayResolution clientArea) =>
            ResolutionChoices(available.Where(r => Fits(r, clientArea)));

        /// <summary>The size to apply. Fullscreen uses the monitor size; a window must fit inside the available client area.</summary>
        public DisplayResolution DisplayResolutionFor(DisplayResolution native, DisplayResolution current, IReadOnlyList<DisplayResolution> choices,
            DisplayResolution clientArea)
        {
            if (DisplayMode == DisplayMode.Fullscreen) return native;
            if (Resolution.HasValue && Fits(Resolution.Value, clientArea)) return Resolution.Value;
            if (Fits(current, clientArea)) return current;
            var smaller = ResolutionChoices(choices, clientArea);
            return smaller.Count > 0 ? smaller[smaller.Count - 1]
                : new DisplayResolution(Math.Max(1, clientArea.Width * 4 / 5), Math.Max(1, clientArea.Height * 4 / 5));
        }

        private static bool Fits(DisplayResolution size, DisplayResolution clientArea) =>
            size.Width <= clientArea.Width && size.Height <= clientArea.Height;

        /// <summary>
        /// Chooses the resolution <paramref name="step"/> places after <paramref name="current"/>
        /// among <paramref name="choices"/>, wrapping around. From a resolution outside the list it starts
        /// at the first choice going forward or the last going back.
        /// </summary>
        public void StepResolution(IReadOnlyList<DisplayResolution> choices, DisplayResolution current, int step)
        {
            if (choices.Count == 0) return;
            var index = choices.ToList().IndexOf(current);
            var next = index < 0 ? (step > 0 ? 0 : choices.Count - 1) : ((index + step) % choices.Count + choices.Count) % choices.Count;
            Resolution = choices[next];
        }

        /// <summary>Seconds an AI Player waits before each step at <paramref name="speed"/>.</summary>
        public static float StepDelayOf(AISpeed speed)
        {
            switch (speed)
            {
                case AISpeed.Slow: return 2f;
                case AISpeed.Fast: return 0.5f;
                case AISpeed.Normal:
                default: return 1.2f;
            }
        }

        /// <summary>The first Human Player seat in <paramref name="seats"/>, or -1 when there is none.</summary>
        private static int FirstHumanPlayerSeat(IReadOnlyList<SeatKind> seats)
        {
            for (var seat = 0; seat < seats.Count; seat++)
                if (seats[seat] == SeatKind.HumanPlayer) return seat;
            return -1;
        }
    }
}
