using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using StarCartel.AI;
using StarCartel.GameCore;

namespace StarCartel.Tests
{
    /// <summary>
    /// Plays seeded games between two policies directly through <see cref="Game"/>, to measure how strong and how fast
    /// they are. In game <c>g</c> the first policy sits in seat <c>g % playerCount</c> and the second fills every other
    /// seat, so the first policy plays every seat equally often. Each seat gets its own policy with its own random stream,
    /// and decides from its own Player View. A game still running after <see cref="Simulation.TurnCap"/> turns, a missing
    /// or rejected command, or an exception is a failure, named by its seed.
    /// </summary>
    internal static class Tournament
    {
        /// <summary>The NUnit category of the long tournaments, left out of the regular run.</summary>
        public const string Category = "Tournament";

        /// <summary>A policy taking part, by name, made anew for every seat from a seeded random source.</summary>
        public sealed class Contender
        {
            public string Name { get; }
            public Func<IRandom, IPolicy> Create { get; }

            public Contender(string name, Func<IRandom, IPolicy> create)
            {
                Name = name;
                Create = create;
            }
        }

        /// <summary>How one policy did across the tournament.</summary>
        public sealed class Standing
        {
            public string Name { get; }

            /// <summary>Games one of its seats won alone.</summary>
            public int Wins { get; internal set; }

            /// <summary>Games that ended in a Tie one of its seats shared.</summary>
            public int Ties { get; internal set; }

            public int Decisions { get; internal set; }
            internal long TotalTicks { get; set; }
            internal long MaxTicks { get; set; }

            /// <summary>How long each decision took, in the order made.</summary>
            internal List<long> Ticks { get; } = new List<long>();

            public double AverageDecisionMs => Decisions == 0 ? 0 : Milliseconds(TotalTicks) / Decisions;
            public double MaxDecisionMs => Milliseconds(MaxTicks);

            /// <summary>
            /// The time <paramref name="percent"/> % of the decisions took at most. Unlike the slowest decision, it leaves
            /// out the rare pauses of the runtime itself, such as compiling code on first use or collecting garbage.
            /// </summary>
            public double DecisionMsAtPercentile(double percent)
            {
                if (Ticks.Count == 0) return 0;
                var sorted = Ticks.OrderBy(t => t).ToList();
                var index = (int)Math.Ceiling(percent / 100 * sorted.Count) - 1;
                return Milliseconds(sorted[Math.Max(0, Math.Min(sorted.Count - 1, index))]);
            }

            public Standing(string name) => Name = name;

            private static double Milliseconds(long ticks) => ticks * 1000.0 / Stopwatch.Frequency;

            public override string ToString() =>
                $"{Name}: {Wins} wins, {Ties} Ties, {Decisions} decisions taking {AverageDecisionMs:0.0000} ms on average, {DecisionMsAtPercentile(99):0.0000} ms for 99% of them and {MaxDecisionMs:0.0000} ms at most";
        }

        public sealed class Report
        {
            public int PlayerCount { get; }
            public int Games { get; }
            public Standing First { get; }
            public Standing Second { get; }

            /// <summary>Games that ended in a Tie, whoever shared it.</summary>
            public int TiedGames { get; internal set; }

            /// <summary>What went wrong in each game that ended without a result.</summary>
            public IReadOnlyList<string> Failures { get; }

            public Report(int playerCount, int games, Standing first, Standing second, IReadOnlyList<string> failures)
            {
                PlayerCount = playerCount;
                Games = games;
                First = first;
                Second = second;
                Failures = failures;
            }

            public override string ToString() =>
                $"{First.Name} vs {Second.Name}, {Games} games of {PlayerCount} players ({TiedGames} Tied, {Failures.Count} failed):\n  {First}\n  {Second}";
        }

        /// <summary>Plays <paramref name="games"/> games of <paramref name="playerCount"/> players, seeded from <paramref name="firstSeed"/> on.</summary>
        public static Report Play(Contender first, Contender second, int playerCount, int games, ulong firstSeed = 1)
        {
            var failures = new List<string>();
            var report = new Report(playerCount, games, new Standing(first.Name), new Standing(second.Name), failures);
            for (var g = 0; g < games; g++)
            {
                var seed = firstSeed + (ulong)g;
                var firstSeat = g % playerCount;
                // Each seat gets its own stream, apart from the one the game shuffles with.
                var players = Enumerable.Range(0, playerCount)
                    .Select(i => (i == firstSeat ? first : second).Create(new Pcg32(seed, 1000UL + (ulong)i)))
                    .ToArray();
                var standings = Enumerable.Range(0, playerCount)
                    .Select(i => i == firstSeat ? report.First : report.Second)
                    .ToArray();

                var outcome = PlayGame(seed, players, standings, out var failure);
                if (outcome == null)
                {
                    failures.Add($"Seed {seed} ({playerCount} players, {first.Name} in seat {firstSeat}): {failure}");
                    continue;
                }
                if (outcome.IsTie)
                {
                    report.TiedGames++;
                    foreach (var standing in outcome.Winners.Select(w => standings[w.Index]).Distinct()) standing.Ties++;
                }
                else standings[outcome.Winners.Single().Index].Wins++;
            }
            return report;
        }

        /// <summary>
        /// Plays one game, seat <c>i</c> deciding by <c>players[i]</c> and timed into <c>standings[i]</c>. Returns how it
        /// ended, or null with <paramref name="failure"/> saying why it did not.
        /// </summary>
        private static GameOutcome PlayGame(ulong seed, IReadOnlyList<IPolicy> players, IReadOnlyList<Standing> standings, out string failure)
        {
            var turns = 1;
            try
            {
                var game = Game.Create(players.Count, seed);

                while (game.Outcome == null)
                {
                    if (turns > Simulation.TurnCap)
                    {
                        failure = $"the game is still running after {Simulation.TurnCap} turns.";
                        return null;
                    }

                    var moves = game.LegalMoves();
                    var actor = moves.Player.Value;
                    var view = game.ViewFor(actor);
                    var started = Stopwatch.GetTimestamp();
                    var decision = players[actor.Index].Decide(view, moves);
                    var ticks = Stopwatch.GetTimestamp() - started;

                    var standing = standings[actor.Index];
                    standing.Decisions++;
                    standing.TotalTicks += ticks;
                    standing.MaxTicks = Math.Max(standing.MaxTicks, ticks);
                    standing.Ticks.Add(ticks);

                    if (decision?.Command == null)
                    {
                        failure = $"turn {turns}: {actor} must act ({Simulation.Describe(game.PendingDecision)}) but chose no command.";
                        return null;
                    }
                    var result = game.Execute(decision.Command);
                    if (!result.Accepted)
                    {
                        failure = $"turn {turns}: {Simulation.Describe(decision.Command)} was rejected: {result.RejectionReason}";
                        return null;
                    }
                    turns += result.Events.OfType<TurnStarted>().Count();
                }
                failure = null;
                return game.Outcome;
            }
            catch (Exception e)
            {
                failure = $"turn {turns}: {e}";
                return null;
            }
        }
    }
}
