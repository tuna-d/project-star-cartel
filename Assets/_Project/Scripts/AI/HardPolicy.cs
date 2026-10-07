using System;
using System.Linq;
using StarCartel.GameCore;

namespace StarCartel.AI
{
    /// <summary>
    /// The Hard AI Player (ADR-0003): a determinized Monte Carlo search over Normal's best moves. For each decision it
    /// builds possible games from its Player View through <see cref="Game.Determinize"/>, plays each of Normal's
    /// <see cref="MovesSearched"/> best moves in every one of them and plays on with Normal in every seat for
    /// <see cref="PlayOutTurns"/> more turns, and picks the move whose play-outs go best on average. Every move is tried
    /// on the same possible games, so the moves are compared on the same luck. It takes a winning move straight away and
    /// does not search a decision with only one move, nor where a received Planet goes (see <see cref="ReceivedPlanetChoice"/>).
    /// It decides from its Player View alone and keeps no memory between decisions. Its randomness comes from the seeded
    /// random source it was made with, and it plays out a fixed number of possible games rather than searching for a
    /// fixed time, so its decisions are the same for the same seed on every machine.
    /// </summary>
    public sealed class HardPolicy : IPolicy
    {
        /// <summary>How many possible games each move is played out in, unless told otherwise. Set by tournament.</summary>
        public const int DefaultSamples = 24;

        /// <summary>How many of Normal's best moves it searches; Normal's judgement prunes the rest. Set by tournament.</summary>
        public const int MovesSearched = 4;

        /// <summary>
        /// How many turns a play-out goes on for after the turn the move is made in. Set by tournament: further makes the
        /// play-outs slower and, with the luck of more draws, no better.
        /// </summary>
        public const int PlayOutTurns = 2;

        /// <summary>The play-out policy every seat of a possible game plays with; Normal keeps no state, so one serves all.</summary>
        private static readonly NormalPolicy PlayOutPolicy = new NormalPolicy();

        private readonly IRandom _random;
        private readonly int _samples;

        /// <param name="samples">How many possible games each move is played out in: more is stronger and slower.</param>
        public HardPolicy(IRandom random, int samples = DefaultSamples)
        {
            if (samples < 1) throw new ArgumentOutOfRangeException(nameof(samples), samples, "Hard needs at least one possible game.");
            _random = random ?? throw new ArgumentNullException(nameof(random));
            _samples = samples;
        }

        /// <summary>
        /// The searched move that does best; its candidates are the searched moves best first, each scored by how its
        /// play-outs went on average. A winning move, the only move, or the answer about a received Planet comes with
        /// Normal's scores instead.
        /// </summary>
        public AIDecision Decide(PlayerView view, LegalMoves moves)
        {
            var ranked = NormalPolicy.Rank(view, moves, Heuristic.LeaderShare);
            if (ranked == null) return null;
            if (ranked.Count == 1 || ranked[0].Score >= Heuristic.Winning || view.PendingDecision is RoguePlanetDecision)
                return new AIDecision(ranked[0].Command, ranked.Take(NormalPolicy.CandidateCount).ToArray());

            var searched = ranked.Take(MovesSearched).Select(m => m.Command).ToArray();
            var totals = new double[searched.Length];
            for (var sample = 0; sample < _samples; sample++)
            {
                // One seed per possible game: every move is played out from the same deal with the same draws after it.
                var seed = ((ulong)_random.NextUInt() << 32) | _random.NextUInt();
                for (var i = 0; i < searched.Length; i++)
                    totals[i] += PlayOut(Game.Determinize(view, new Pcg32(seed)), view.Viewer, searched[i]);
            }

            // A stable sort: among moves scored alike, the one Normal ranked higher wins.
            var scored = searched.Select((command, i) => new ScoredMove(command, totals[i] / _samples))
                .OrderByDescending(m => m.Score).ToArray();
            return new AIDecision(scored[0].Command, scored);
        }

        /// <summary>
        /// How well <paramref name="move"/> turns out for <paramref name="me"/> in <paramref name="possible"/>: the move is
        /// played, then Normal plays every seat until the game ends or <see cref="PlayOutTurns"/> more turns have passed.
        /// A game that ended counts <see cref="Heuristic.Win"/> won, as much lost, and nothing for a Tie; otherwise the
        /// <see cref="Heuristic"/> judges <paramref name="me"/>'s Player View each time a turn starts, and the play-out
        /// scores the average, which steadies it against the luck of a single moment.
        /// </summary>
        private static double PlayOut(Game possible, PlayerId me, Command move)
        {
            var result = Execute(possible, move);
            var turns = 0;
            double judged = 0;
            var judgements = 0;
            while (possible.Outcome == null)
            {
                var started = result.Events.OfType<TurnStarted>().Count();
                if (started > 0)
                {
                    judged += Heuristic.Score(Position.Of(possible.ViewFor(me)), Heuristic.LeaderShare);
                    judgements++;
                    turns += started;
                    if (turns > PlayOutTurns) return judged / judgements;
                }
                var moves = possible.LegalMoves();
                result = Execute(possible, PlayOutPolicy.Decide(possible.ViewFor(moves.Player.Value), moves).Command);
            }
            if (!possible.Outcome.Winners.Contains(me)) return -Heuristic.Win;
            return possible.Outcome.IsTie ? 0 : Heuristic.Win;
        }

        private static GameResult Execute(Game possible, Command command)
        {
            var result = possible.Execute(command);
            if (!result.Accepted) throw new InvalidOperationException($"The possible game rejected {command}: {result.RejectionReason}");
            return result;
        }
    }
}
