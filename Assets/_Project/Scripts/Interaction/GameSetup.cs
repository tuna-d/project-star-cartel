using System;
using System.Collections.Generic;
using System.Linq;
using StarCartel.GameCore;

namespace StarCartel.Interaction
{
    /// <summary>
    /// A game as the main menu sets it up: the players and the developer settings. It can start any number of games, so
    /// "Play again" on the winner screen starts the same setup over with the same players.
    /// </summary>
    public sealed class GameSetup
    {
        public int PlayerCount { get; }

        /// <summary>One name per seat, with blank names replaced by "Player 1", "Player 2"…</summary>
        public IReadOnlyList<string> PlayerNames { get; }

        /// <summary>The seed every game of this setup shuffles with, or null to shuffle each one anew.</summary>
        public ulong? Seed { get; }

        /// <summary>Never show the Handoff Screen: a developer setting for testing alone.</summary>
        public bool OpenHands { get; }

        /// <summary>
        /// Start every game with auto-play on, making random legal moves for every player (see <see cref="AutoPlayer"/>):
        /// a developer setting for watching long games.
        /// </summary>
        public bool AutoPlay { get; }

        /// <summary>The named scenario every game of this setup starts from, or null for a shuffled deck.</summary>
        public Scenario Scenario { get; }

        /// <param name="playerNames">Names by seat; blank ones and missing ones are defaults, ones beyond the player count ignored.</param>
        /// <param name="seed">Shuffle every game with this seed instead of a new one.</param>
        public GameSetup(int playerCount, IReadOnlyList<string> playerNames = null, ulong? seed = null, bool openHands = false,
            bool autoPlay = false)
        {
            if (playerCount < CoreInfo.MinPlayers || playerCount > CoreInfo.MaxPlayers)
                throw new ArgumentOutOfRangeException(nameof(playerCount), playerCount,
                    $"A game has {CoreInfo.MinPlayers} to {CoreInfo.MaxPlayers} players.");
            PlayerCount = playerCount;
            PlayerNames = Enumerable.Range(0, playerCount).Select(seat => NameFor(seat, playerNames)).ToArray();
            Seed = seed;
            OpenHands = openHands;
            AutoPlay = autoPlay;
        }

        /// <summary>A setup starting from <paramref name="scenario"/>, whose player count wins over the menu's.</summary>
        public GameSetup(Scenario scenario, IReadOnlyList<string> playerNames = null, bool openHands = false, bool autoPlay = false)
            : this(scenario.PlayerCount, playerNames, null, openHands, autoPlay)
        {
            Scenario = scenario;
        }

        /// <summary>The name "Player 1", "Player 2"… of the seat <paramref name="seat"/> (from 0) until a player enters their own.</summary>
        public static string DefaultName(int seat) => $"Player {seat + 1}";

        /// <summary>The seed a shuffled game shuffles with: the fixed <see cref="Seed"/>, or else <paramref name="randomSeed"/>.</summary>
        public ulong SeedFor(ulong randomSeed) => Seed ?? randomSeed;

        /// <summary>A new game of this setup; a shuffled one uses <see cref="SeedFor"/> <paramref name="randomSeed"/>.</summary>
        public HotSeatSession Start(ulong randomSeed) => Scenario != null
            ? HotSeatSession.Start(Scenario, PlayerNames, OpenHands)
            : HotSeatSession.Start(PlayerCount, SeedFor(randomSeed), PlayerNames, OpenHands);

        private static string NameFor(int seat, IReadOnlyList<string> names)
        {
            var name = names != null && seat < names.Count ? names[seat]?.Trim() : null;
            return string.IsNullOrEmpty(name) ? DefaultName(seat) : name;
        }
    }
}
