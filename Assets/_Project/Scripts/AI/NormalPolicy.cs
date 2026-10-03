using System;
using System.Collections.Generic;
using System.Linq;
using StarCartel.GameCore;

namespace StarCartel.AI
{
    /// <summary>
    /// The Normal AI Player (ADR-0003): scores each legal move by where it leads, judged by a hand-written
    /// <see cref="Heuristic"/>, and plays the best one. It takes a winning move when it has one, keeps Raise Shields for
    /// actions that matter, pays with and discards its least valuable cards, and puts Wildcard Planets where they help
    /// most. Like every AI Player, it keeps Raise Shields and System Invasion out of its Vault (see <see cref="KeptCards"/>).
    /// It decides from its Player View alone, counting the cards it has not seen, and keeps no memory between
    /// decisions; it uses no randomness, so the same view and moves always give the same decision.
    /// </summary>
    public sealed class NormalPolicy : IPolicy
    {
        /// <summary>How many of the best moves a decision lists with their scores.</summary>
        public const int CandidateCount = 5;

        /// <summary>Above this many ways to place received Wildcard Planets, each is placed on its own, one after another.</summary>
        private const int MaxPlacementsTried = 100;

        public AIDecision Decide(PlayerView view, LegalMoves moves)
        {
            var ranked = Rank(view, moves, Heuristic.LeaderShare);
            if (ranked == null) return null;
            var candidates = ranked.Take(CandidateCount).ToArray();
            return new AIDecision(candidates[0].Command, candidates);
        }

        /// <summary>
        /// The moves Normal weighs for <paramref name="moves"/>, each scored by where it leads, best first; among moves
        /// scored alike, the one listed first. Null when there is no move.
        /// </summary>
        /// <param name="leaderShare">How much of the opponents' threat comes from the strongest of them (see <see cref="Heuristic.Score"/>).</param>
        /// <exception cref="ArgumentException"><paramref name="view"/> is another player's.</exception>
        internal static IReadOnlyList<ScoredMove> Rank(PlayerView view, LegalMoves moves, double leaderShare)
        {
            if (moves.Player == null) return null;
            var me = moves.Player.Value;
            if (view.Viewer != me) throw new ArgumentException($"The decision is {me}'s, but the view is {view.Viewer}'s.", nameof(view));

            var lookahead = new Lookahead(view, leaderShare);
            List<ScoredMove> scored;
            if (moves.Payment != null) scored = Payments(lookahead, moves.Payment, ((PaymentDecision)view.PendingDecision).Creditor);
            else if (moves.Discard != null) scored = Discards(lookahead, moves.Discard);
            else if (moves.Placements.Count > 0) scored = Placements(lookahead, moves.Placements);
            else scored = KeptCards.Filter(view.Hand, moves.Commands).Select(c => new ScoredMove(c, lookahead.ScoreCommand(c))).ToList();
            if (scored.Count == 0) return null;

            // A stable sort: among moves scored alike, the one listed first wins.
            return scored.OrderByDescending(m => m.Score).ToArray();
        }

        /// <summary>
        /// The cheapest payments by two measures, how much each card alone weakens the payer and cash before the table,
        /// and paying with everything, scored by where they lead with the cards in the creditor's hands.
        /// </summary>
        private static List<ScoredMove> Payments(Lookahead lookahead, PaymentChoice payment, PlayerId creditor)
        {
            var me = lookahead.Me;
            var choices = new[]
            {
                lookahead.ChoosePayment(lookahead.Root, me, payment.Amount, false),
                lookahead.ChoosePayment(lookahead.Root, me, payment.Amount, true),
                payment.Cards,
            };
            return Distinct(choices).Select(cards =>
            {
                var after = lookahead.Root.Copy();
                lookahead.Transfer(after, me, creditor, cards);
                return new ScoredMove(new PayDebt(me, Ids(cards)), lookahead.Score(after));
            }).ToList();
        }

        /// <summary>
        /// The cards given up first, the least valuable in hand with Raise Shields and System Invasion last (see
        /// <see cref="KeptCards"/>), and a few choices that keep one of them and give up the next card instead, as long as
        /// they give up no more of those two; scored by what the hand is left with.
        /// </summary>
        private static List<ScoredMove> Discards(Lookahead lookahead, DiscardChoice discard)
        {
            var me = lookahead.Me;
            var ordered = Lookahead.FirstDiscarded(discard.Cards, discard.Cards.Count);
            var kept = KeptCards.KeptInDiscard(discard.Cards, discard.Count);
            var choices = new List<IReadOnlyList<Card>> { ordered.Take(discard.Count).ToList() };
            for (var next = discard.Count; next < ordered.Count && choices.Count < CandidateCount; next++)
            {
                var choice = ordered.Take(discard.Count - 1).Append(ordered[next]).ToList();
                if (choice.Count(KeptCards.IsKept) == kept) choices.Add(choice);
            }
            return choices.Select(cards =>
            {
                var after = lookahead.Root.Copy();
                var seat = after.Edit(me);
                foreach (var card in cards) seat.TakeFromHand(card.InstanceId);
                return new ScoredMove(new DiscardCards(me, Ids(cards)), lookahead.Score(after));
            }).ToList();
        }

        /// <summary>
        /// Every way to place the received Wildcard Planets when there are few; otherwise each Planet in turn where it
        /// helps most with the ones before it placed.
        /// </summary>
        private static List<ScoredMove> Placements(Lookahead lookahead, IReadOnlyList<PlanetPlacement> placements)
        {
            var me = lookahead.Me;
            double ScoreOf(IReadOnlyList<StarSystemId> systems)
            {
                var after = lookahead.Root.Copy();
                var seat = after.Edit(me);
                for (var i = 0; i < systems.Count; i++) seat.AddPlanet(placements[i].Card, systems[i]);
                return lookahead.Score(after);
            }
            ScoredMove Move(IReadOnlyList<StarSystemId> systems) =>
                new ScoredMove(new PlaceReceivedPlanets(me, placements.Select((p, i) => (p.Card.InstanceId, systems[i]))
                    .ToDictionary(x => x.InstanceId, x => x.Item2)), ScoreOf(systems));

            var ways = placements.Aggregate(1L, (product, p) => product * p.Systems.Count);
            if (ways <= MaxPlacementsTried)
            {
                IEnumerable<IReadOnlyList<StarSystemId>> all = new[] { new StarSystemId[0] };
                foreach (var placement in placements)
                    all = all.SelectMany(prefix => placement.Systems.Select(s => (IReadOnlyList<StarSystemId>)prefix.Append(s).ToArray()));
                return all.Select(Move).ToList();
            }

            var chosen = new List<StarSystemId>();
            foreach (var placement in placements)
                chosen.Add(placement.Systems.OrderByDescending(s => ScoreOf(chosen.Append(s).ToArray())).First());
            return new List<ScoredMove> { Move(chosen) };
        }

        private static IEnumerable<IReadOnlyList<Card>> Distinct(IEnumerable<IReadOnlyList<Card>> choices) =>
            choices.GroupBy(cards => string.Join(",", cards.Select(c => c.InstanceId).OrderBy(id => id))).Select(g => g.First());

        private static int[] Ids(IEnumerable<Card> cards) => cards.Select(c => c.InstanceId).ToArray();
    }
}
