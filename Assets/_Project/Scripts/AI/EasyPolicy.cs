using System;
using System.Collections.Generic;
using System.Linq;
using StarCartel.GameCore;

namespace StarCartel.AI
{
    /// <summary>
    /// The Easy AI Player (ADR-0003): Normal with noise, so it plays like a novice rather than at random. It weighs the
    /// moves as Normal does, but ignores who is about to win, judging the opponents' threat by their average strength
    /// alone; it makes a weighted choice among its <see cref="ChoiceCount"/> best moves, though it never misses a
    /// winning move; and it spends Raise Shields at the first chance. It decides from its Player View alone and keeps no
    /// memory between decisions; its randomness comes from the seeded random source it was made with.
    /// </summary>
    public sealed class EasyPolicy : IPolicy
    {
        /// <summary>How many of its best moves it chooses among.</summary>
        public const int ChoiceCount = 3;

        /// <summary>
        /// How often it plays its best, second best and third best move, out of ten. Set by tournament so that Normal
        /// wins about three 2-player games in four against it.
        /// </summary>
        private static readonly double[] RankWeights = { 6, 3, 1 };

        /// <summary>A move scoring at least this leads to a win; nothing else comes close (see <see cref="Heuristic.Win"/>).</summary>
        private const double Winning = Heuristic.Win / 2;

        private readonly IRandom _random;

        public EasyPolicy(IRandom random) => _random = random ?? throw new ArgumentNullException(nameof(random));

        public AIDecision Decide(PlayerView view, LegalMoves moves)
        {
            var ranked = NormalPolicy.Rank(view, moves, 0);
            if (ranked == null) return null;

            var raise = ranked.FirstOrDefault(m => m.Command is PlayRaiseShields);
            if (raise != null) return new AIDecision(raise.Command, new[] { raise });

            var best = ranked.Take(ChoiceCount).ToList();
            if (best[0].Score >= Winning) return new AIDecision(best[0].Command, best);

            var chosen = best[Weighted(RankWeights.Take(best.Count).ToArray())];
            var candidates = new List<ScoredMove> { chosen };
            candidates.AddRange(best.Where(m => m != chosen));
            return new AIDecision(chosen.Command, candidates);
        }

        /// <summary>An index into <paramref name="weights"/>, each chosen as often as its weight.</summary>
        private int Weighted(IReadOnlyList<double> weights)
        {
            var point = _random.NextUInt() / 4294967296.0 * weights.Sum();
            for (var i = 0; i < weights.Count - 1; i++)
            {
                point -= weights[i];
                if (point < 0) return i;
            }
            return weights.Count - 1;
        }
    }
}
