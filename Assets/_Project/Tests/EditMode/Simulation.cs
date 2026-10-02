using System;
using System.Linq;
using StarCartel.AI;
using StarCartel.GameCore;

namespace StarCartel.Tests
{
    /// <summary>
    /// Plays one seeded game with a policy in every seat (the <see cref="RandomPolicy"/> unless told otherwise), through
    /// <see cref="Game.Execute"/> only.
    /// Before the first and after every step it checks that exactly <see cref="CoreInfo.TotalCardCount"/> cards exist
    /// and none is in two places; at every step the player who must act gets a legal command from their policy, decided
    /// from their Player View, which the game has to accept; an optional check runs before every step too. Every game
    /// must end with a result, by three Complete Systems or by Deck Exhaustion: one still running after
    /// <see cref="TurnCap"/> turns fails. The cap belongs to this test, not to the rules.
    /// </summary>
    internal static class Simulation
    {
        public const int TurnCap = 2000;

        /// <summary>Guards against a game that never reaches the turn cap because a turn never ends; far more steps than any real game takes.</summary>
        private const int StepCap = TurnCap * 100;

        public sealed class Outcome
        {
            /// <summary>How the game ended, or null when it failed.</summary>
            public GameOutcome Result { get; }

            /// <summary>The turns started, the first one included.</summary>
            public int Turns { get; }

            /// <summary>What broke, starting with the seed; null when the game kept every invariant.</summary>
            public string Failure { get; }

            public Outcome(GameOutcome result, int turns, string failure)
            {
                Result = result;
                Turns = turns;
                Failure = failure;
            }
        }

        /// <summary>The number of players the game for <paramref name="seed"/> has, so the seed alone replays it.</summary>
        public static int PlayerCountFor(ulong seed) =>
            CoreInfo.MinPlayers + (int)(seed % (ulong)(CoreInfo.MaxPlayers - CoreInfo.MinPlayers + 1));

        /// <param name="check">Runs on the game before every step; returns what is wrong, or null.</param>
        /// <param name="policyFor">The policy of each seat, made from the seat and its own random stream; the Random policy by default.</param>
        /// <param name="onCommand">Runs on every command the game accepted.</param>
        public static Outcome Play(ulong seed, Func<Game, string> check = null, Func<int, IRandom, IPolicy> policyFor = null,
            Action<Command> onCommand = null)
        {
            policyFor = policyFor ?? ((seat, random) => new RandomPolicy(random));
            var playerCount = PlayerCountFor(seed);
            var turns = 1;
            var step = 0;
            Command last = null;
            string Fail(string what) =>
                $"Seed {seed} ({playerCount} players), turn {turns}, step {step}, after {Describe(last)}: {what}";

            try
            {
                var game = Game.Create(playerCount, seed);
                // Each policy gets its own stream, apart from the one the game shuffles with.
                var policies = Enumerable.Range(0, playerCount)
                    .Select(i => policyFor(i, new Pcg32(seed, 1000UL + (ulong)i)))
                    .ToArray();

                var broken = CheckCards(game);
                if (broken != null) return new Outcome(null, turns, Fail(broken));

                while (game.Outcome == null)
                {
                    if (turns > TurnCap) return new Outcome(null, turns, Fail($"the game is still running after {TurnCap} turns."));
                    if (++step > StepCap) return new Outcome(null, turns, Fail($"more than {StepCap} steps without reaching the turn cap; a turn may never end."));

                    broken = check?.Invoke(game);
                    if (broken != null) return new Outcome(null, turns, Fail(broken));

                    var actor = game.PendingDecision?.Player ?? game.ActivePlayer;
                    var moves = game.LegalMoves();
                    if (moves.Player != actor)
                        return new Outcome(null, turns, Fail($"{actor} must act ({Describe(game.PendingDecision)}) but the legal moves are {moves.Player}'s."));
                    var command = policies[actor.Index].Decide(game.ViewFor(actor), moves)?.Command;
                    if (command == null)
                        return new Outcome(null, turns, Fail($"{actor} must act ({Describe(game.PendingDecision)}) but has no legal move."));

                    var result = game.Execute(command);
                    if (!result.Accepted)
                        return new Outcome(null, turns, Fail($"{Describe(command)} was rejected: {result.RejectionReason}"));
                    last = command;
                    onCommand?.Invoke(command);
                    turns += result.Events.OfType<TurnStarted>().Count();

                    broken = CheckCards(game);
                    if (broken != null) return new Outcome(null, turns, Fail(broken));
                }
                return new Outcome(game.Outcome, turns, null);
            }
            catch (Exception e)
            {
                return new Outcome(null, turns, Fail(e.ToString()));
            }
        }

        /// <summary>Returns what is wrong with where the cards are, or null.</summary>
        private static string CheckCards(Game game)
        {
            // Runs after every step of thousands of games, so it counts into an array rather than grouping.
            var seen = new string[CoreInfo.TotalCardCount];
            var count = 0;
            foreach (var (zone, card) in game.CardLocations())
            {
                count++;
                if (seen[card.InstanceId] != null) return $"card {card} is in {seen[card.InstanceId]} and {zone}.";
                seen[card.InstanceId] = zone;
            }
            return count == CoreInfo.TotalCardCount ? null : $"{count} cards exist instead of {CoreInfo.TotalCardCount}.";
        }

        public static string Describe(object value)
        {
            switch (value)
            {
                case null: return "-";
                case PendingDecision decision: return decision.ToString();
                case Command command:
                    var properties = command.GetType().GetProperties()
                        .Select(p => $"{p.Name}={Format(p.GetValue(command))}");
                    return $"{command.GetType().Name}({string.Join(", ", properties)})";
                default: return value.ToString();
            }
        }

        private static string Format(object value)
        {
            switch (value)
            {
                case null: return "-";
                case string text: return text;
                case System.Collections.IEnumerable items: return "[" + string.Join(",", items.Cast<object>()) + "]";
                default: return value.ToString();
            }
        }
    }
}
