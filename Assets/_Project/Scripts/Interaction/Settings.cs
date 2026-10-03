using System;
using System.Collections.Generic;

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

    /// <summary>
    /// The player's settings, each with a default, loaded from and saved to an <see cref="ISettingsStore"/>: the Human
    /// Player's name, which the main menu prefills and remembers when a game starts, Auto end turn and AI speed.
    /// </summary>
    public sealed class Settings
    {
        private const string PlayerNameKey = "PlayerName";
        private const string AutoEndTurnKey = "AutoEndTurn";
        private const string AISpeedKey = "AISpeed";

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

        /// <summary>The settings in <paramref name="store"/>, with the defaults for any it lacks.</summary>
        public static Settings Load(ISettingsStore store)
        {
            var settings = new Settings();
            if (store.TryGet(PlayerNameKey, out var name)) settings.PlayerName = name ?? "";
            if (store.TryGet(AutoEndTurnKey, out var autoEndTurn) && bool.TryParse(autoEndTurn, out var on)) settings.AutoEndTurn = on;
            if (store.TryGet(AISpeedKey, out var aiSpeed) && Enum.TryParse(aiSpeed, out AISpeed speed) && Enum.IsDefined(typeof(AISpeed), speed))
                settings.AISpeed = speed;
            return settings;
        }

        /// <summary>Writes every setting to <paramref name="store"/> and saves it.</summary>
        public void Save(ISettingsStore store)
        {
            store.Set(PlayerNameKey, PlayerName);
            store.Set(AutoEndTurnKey, AutoEndTurn.ToString());
            store.Set(AISpeedKey, AISpeed.ToString());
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

        private static float StepDelayOf(AISpeed speed)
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
