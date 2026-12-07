using System;
using System.Collections.Generic;
using System.Linq;
using StarCartel.AI;
using StarCartel.GameCore;

namespace StarCartel.Interaction
{
    /// <summary>Who makes a seat's decisions: a person at the screen, or the computer.</summary>
    public enum SeatKind
    {
        HumanPlayer,
        AIPlayer,
    }

    /// <summary>
    /// A game as the main menu sets it up: the seats, each a Human Player or an AI Player with a name, each AI Player's
    /// Difficulty, the Turn Timer, and the developer settings. It can start any number of games, so "Play again" on the winner screen
    /// keeps the same seats and passes the Starting Player to the next seat.
    /// </summary>
    public sealed class GameSetup
    {
        /// <summary>The themed names AI Players get until the Human Player enters others, in the order of the AI seats.</summary>
        public static readonly IReadOnlyList<string> AINames = new[] { "Vex", "Nyra", "Korr", "Zael", "Orrin" };

        /// <summary>The Turn Timers a game can be set up with, in seconds: Off (0, the default), 60, 90 and 120.</summary>
        public static readonly IReadOnlyList<int> TurnTimers = new[] { 0, 60, 90, 120 };

        public int PlayerCount { get; }

        /// <summary>The seat taking the first turn of a shuffled game; a fresh menu setup starts with seat 0.</summary>
        public int StartingPlayer { get; }

        /// <summary>The Turn Timer, in seconds for each Human Player's turn, one of <see cref="TurnTimers"/>; 0 when it is off.</summary>
        public int TurnTimer { get; }

        /// <summary>
        /// Each seat's kind; by default the first seat is a Human Player and every other an AI Player, and with
        /// <see cref="AIPlayersOnly"/> every seat is an AI Player.
        /// </summary>
        public IReadOnlyList<SeatKind> Seats { get; }

        /// <summary>
        /// Each seat's Difficulty, which only an AI Player's seat uses; by default <see cref="AI.Difficulties.Default"/>.
        /// </summary>
        public IReadOnlyList<Difficulty> Difficulties { get; }

        /// <summary>The Difficulty of each AI Player's seat, in seat order; empty in a game of Human Players only.</summary>
        public IReadOnlyList<Difficulty> AIDifficulties =>
            Enumerable.Range(0, PlayerCount).Where(seat => Seats[seat] == SeatKind.AIPlayer).Select(seat => Difficulties[seat]).ToArray();

        /// <summary>One distinct name per seat, with blank names replaced by the defaults.</summary>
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

        /// <summary>
        /// Make every seat an AI Player, whatever the seats chosen, so the game plays itself in the Spectator View: a
        /// developer setting for watching AI Players play each other.
        /// </summary>
        public bool AIPlayersOnly { get; }

        /// <summary>
        /// Log each AI decision, with the best few moves weighed and their scores, to the Unity Console (see
        /// <see cref="HotSeatSession.AIDecided"/>): a developer setting for tuning AI Players.
        /// </summary>
        public bool LogAIReasoning { get; }

        /// <summary>Whether this setup starts the Tutorial Game: the fixed deck and script, against Vex, counting toward no Stats.</summary>
        public bool IsTutorialGame { get; private set; }

        /// <summary>The named scenario every game of this setup starts from, or null for a shuffled deck.</summary>
        public Scenario Scenario { get; }

        /// <param name="playerNames">Names by seat; blank ones and missing ones are defaults, ones beyond the player count ignored.</param>
        /// <param name="seed">Shuffle every game with this seed instead of a new one.</param>
        /// <param name="seats">Kinds by seat; missing ones are defaults, ones beyond the player count ignored.</param>
        /// <param name="difficulties">Difficulties by seat; missing ones are defaults, ones beyond the player count ignored.</param>
        /// <param name="startingPlayer">The seat taking the first turn; menu setups leave it at 0.</param>
        public GameSetup(int playerCount = CoreInfo.MinPlayers, IReadOnlyList<string> playerNames = null, ulong? seed = null,
            bool openHands = false, bool autoPlay = false, IReadOnlyList<SeatKind> seats = null,
            IReadOnlyList<Difficulty> difficulties = null, bool aiPlayersOnly = false, bool logAIReasoning = false, int turnTimer = 0,
            int startingPlayer = 0)
        {
            if (!TurnTimers.Contains(turnTimer))
                throw new ArgumentOutOfRangeException(nameof(turnTimer), turnTimer, "The Turn Timer is off, 60, 90 or 120 seconds.");
            TurnTimer = turnTimer;
            if (playerCount < CoreInfo.MinPlayers || playerCount > CoreInfo.MaxPlayers)
                throw new ArgumentOutOfRangeException(nameof(playerCount), playerCount,
                    $"A game has {CoreInfo.MinPlayers} to {CoreInfo.MaxPlayers} players.");
            PlayerCount = playerCount;
            if (startingPlayer < 0 || startingPlayer >= playerCount)
                throw new ArgumentOutOfRangeException(nameof(startingPlayer), startingPlayer, "The Starting Player must be a seat in this game.");
            StartingPlayer = startingPlayer;
            Seats = Enumerable.Range(0, playerCount)
                .Select(seat => aiPlayersOnly ? SeatKind.AIPlayer : At(seats, seat) ?? DefaultSeat(seat)).ToArray();
            Difficulties = Enumerable.Range(0, playerCount).Select(seat => At(difficulties, seat) ?? AI.Difficulties.Default).ToArray();
            PlayerNames = ResolveNames(Seats, playerNames);
            Seed = seed;
            OpenHands = openHands;
            AutoPlay = autoPlay;
            AIPlayersOnly = aiPlayersOnly;
            LogAIReasoning = logAIReasoning;
        }

        /// <summary>A setup starting from <paramref name="scenario"/>, whose player count wins over the menu's.</summary>
        public GameSetup(Scenario scenario, IReadOnlyList<string> playerNames = null, bool openHands = false, bool autoPlay = false,
            IReadOnlyList<SeatKind> seats = null, IReadOnlyList<Difficulty> difficulties = null, bool aiPlayersOnly = false,
            bool logAIReasoning = false, int turnTimer = 0)
            : this(scenario.PlayerCount, playerNames, null, openHands, autoPlay, seats, difficulties, aiPlayersOnly, logAIReasoning, turnTimer)
        {
            Scenario = scenario;
        }

        /// <summary>The Tutorial Game for the Human Player <paramref name="playerName"/> (blank for the default name).</summary>
        public static GameSetup ForTutorialGame(string playerName) =>
            new GameSetup(CoreInfo.MinPlayers, new[] { playerName, TutorialGame.OpponentName }) { IsTutorialGame = true };

        /// <summary>The kind of the seat <paramref name="seat"/> (from 0) until the player chooses: a Human Player first, AI Players after.</summary>
        public static SeatKind DefaultSeat(int seat) => seat == 0 ? SeatKind.HumanPlayer : SeatKind.AIPlayer;

        /// <summary>The name "Player 1", "Player 2"… of the seat <paramref name="seat"/> (from 0) until a player enters their own.</summary>
        public static string DefaultName(int seat) => $"Player {seat + 1}";

        /// <summary>
        /// The name of each of <paramref name="seats"/> until the player enters their own: "Player 1", "Player 2"… by seat
        /// for a Human Player, the <see cref="AINames"/> in turn for the AI Players.
        /// </summary>
        public static IReadOnlyList<string> DefaultNames(IReadOnlyList<SeatKind> seats)
        {
            var aiSeatsSoFar = 0;
            return seats.Select((kind, seat) => kind == SeatKind.AIPlayer ? AINames[aiSeatsSoFar++] : DefaultName(seat)).ToArray();
        }

        /// <summary>
        /// Reserves entered names before assigning defaults. A default that collides is replaced by the next unused themed name;
        /// a typed name that repeats another gets a number.
        /// </summary>
        public static IReadOnlyList<string> ResolveNames(IReadOnlyList<SeatKind> seats, IReadOnlyList<string> names)
        {
            var defaults = DefaultNames(seats);
            var resolved = new string[seats.Count];
            var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (var seat = 0; seat < seats.Count; seat++)
            {
                var name = At(names, seat)?.Trim();
                if (!string.IsNullOrEmpty(name) && used.Add(name))
                    resolved[seat] = name;
            }
            for (var seat = 0; seat < seats.Count; seat++)
            {
                if (resolved[seat] != null) continue;
                var typed = At(names, seat)?.Trim();
                var typedByTheHuman = !string.IsNullOrEmpty(typed);
                var preferred = typedByTheHuman ? typed : defaults[seat];
                // A themed default another seat already holds is replaced by the next themed name nobody holds; a number is only
                // for a typed name that repeats another, or when the themed names have run out.
                if (!typedByTheHuman && seats[seat] == SeatKind.AIPlayer && used.Contains(preferred))
                    preferred = AINames.FirstOrDefault(themed => !used.Contains(themed)) ?? preferred;
                var name = preferred;
                for (var number = 2; !used.Add(name); number++)
                    name = $"{preferred} {number}";
                resolved[seat] = name;
            }
            return resolved;
        }

        /// <summary>The seed a shuffled game shuffles with: the fixed <see cref="Seed"/>, or else <paramref name="randomSeed"/>.</summary>
        public ulong SeedFor(ulong randomSeed) => Seed ?? randomSeed;

        /// <summary>
        /// The same seats and settings for "Play again", with the next seat as Starting Player, wrapping around.
        /// Developer scenarios replay their scripted situation instead of starting a new shuffled game.
        /// </summary>
        public GameSetup ForNextGame() => Scenario != null || IsTutorialGame ? this
            : new GameSetup(PlayerCount, PlayerNames, Seed, OpenHands, AutoPlay, Seats, Difficulties, AIPlayersOnly,
                LogAIReasoning, TurnTimer, (StartingPlayer + 1) % PlayerCount);

        /// <summary>A new game of this setup; a shuffled one uses <see cref="SeedFor"/> <paramref name="randomSeed"/>.</summary>
        /// <remarks>The AI Players of a scenario decide with <paramref name="randomSeed"/>, as its deck is never shuffled.</remarks>
        public HotSeatSession Start(ulong randomSeed) => IsTutorialGame ? TutorialGame.Start(PlayerNames[0])
            : Scenario != null
            ? HotSeatSession.Start(Scenario, PlayerNames, OpenHands, Seats, randomSeed, Difficulties, TurnTimer)
            : HotSeatSession.Start(PlayerCount, SeedFor(randomSeed), PlayerNames, OpenHands, Seats, Difficulties, TurnTimer, StartingPlayer);

        /// <summary>The menu's choice for <paramref name="seat"/>, or null when it made none.</summary>
        private static string At(IReadOnlyList<string> choices, int seat) => choices != null && seat < choices.Count ? choices[seat] : null;

        private static T? At<T>(IReadOnlyList<T> choices, int seat) where T : struct =>
            choices != null && seat < choices.Count ? choices[seat] : (T?)null;
    }
}
