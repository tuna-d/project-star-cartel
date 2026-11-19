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
    /// winning move; it spends Raise Shields at the first chance; it pays its debts as Normal does, without noise; and it
    /// decides at random whether to place a received Planet on an Unassigned Rogue Planet. It decides from its Player
    /// View alone and keeps no memory between decisions; its randomness comes from the seeded random source it was made with.
    /// </summary>
    public sealed class EasyPolicy : IPolicy
    {
        /// <summary>How many of its best moves it chooses among.</summary>
        public const int ChoiceCount = 4;

        /// <summary>
        /// How often it plays its best, second best, third best and fourth best move, out of twelve. Set by tournament so
        /// that Normal wins about two 2-player games in three against it, now that Easy pays its debts as Normal does.
        /// </summary>
        private static readonly int[] RankWeights = { 5, 3, 2, 2 };

        private readonly IRandom _random;

        public EasyPolicy(IRandom random) => _random = random ?? throw new ArgumentNullException(nameof(random));

        public AIDecision Decide(PlayerView view, LegalMoves moves)
        {
            var ranked = NormalPolicy.Rank(view, moves, Heuristic.NoLeaderShare);
            if (ranked == null) return null;

            // Where a received Planet's Rogue Planet waits is a coin toss for a novice.
            if (view.PendingDecision is RoguePlanetDecision)
            {
                var answer = ranked[_random.NextInt(ranked.Count)];
                return new AIDecision(answer.Command, new[] { answer }.Concat(ranked.Where(m => m != answer)).ToArray());
            }

            // Paying a debt is no place for a novice's noise: it pays as Normal would (see NormalPolicy).
            if (moves.Payment != null) return new AIDecision(ranked[0].Command, ranked.Take(NormalPolicy.CandidateCount).ToArray());

            var raise = ranked.FirstOrDefault(m => m.Command is PlayRaiseShields);
            if (raise != null) return new AIDecision(raise.Command, new[] { raise });

            var best = ranked.Take(ChoiceCount).ToList();
            if (best[0].Score >= Heuristic.Winning) return new AIDecision(best[0].Command, best);

            var chosen = best[Weighted(RankWeights.Take(best.Count).ToArray())];
            var candidates = new List<ScoredMove> { chosen };
            candidates.AddRange(best.Where(m => m != chosen));
            return new AIDecision(chosen.Command, candidates);
        }

        /// <summary>An index into <paramref name="weights"/>, each chosen as often as its weight.</summary>
        private int Weighted(IReadOnlyList<int> weights)
        {
            var point = _random.NextInt(weights.Sum());
            for (var i = 0; i < weights.Count - 1; i++)
            {
                point -= weights[i];
                if (point < 0) return i;
            }
            return weights.Count - 1;
        }
    }
}
