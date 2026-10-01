using System;
using System.Collections.Generic;
using System.Linq;
using StarCartel.GameCore;

namespace StarCartel.AI
{
    /// <summary>
    /// The Random policy: picks a random legal move and plays no strategy. Not a Difficulty; the simulation and the
    /// tournaments use it to drive whole games through every rule and as the opponent to measure the other policies by.
    /// Its only candidate is the move it picked, scored 0.
    /// </summary>
    public sealed class RandomPolicy : IAIPlayer
    {
        private readonly IRandom _random;

        public RandomPolicy(IRandom random) => _random = random ?? throw new ArgumentNullException(nameof(random));

        /// <summary>
        /// A random answer to <paramref name="moves"/>: one of its commands, a payment of either just enough or everything
        /// payable, a random discard, or a random Star System for each received Planet.
        /// </summary>
        public AIDecision Decide(PlayerView view, LegalMoves moves)
        {
            if (moves.Player == null) return null;
            var me = moves.Player.Value;
            if (view.Viewer != me) throw new ArgumentException($"The decision is {me}'s, but the view is {view.Viewer}'s.", nameof(view));

            var command = Choose(me, moves);
            return command == null ? null : new AIDecision(command, new[] { new ScoredMove(command, 0) });
        }

        private Command Choose(PlayerId me, LegalMoves moves)
        {
            if (moves.Payment != null)
                return new PayDebt(me, _random.NextInt(2) == 0 ? JustEnough(moves.Payment) : Ids(moves.Payment.Cards));
            if (moves.Discard != null)
                return new DiscardCards(me, Ids(Shuffled(moves.Discard.Cards).Take(moves.Discard.Count)));
            if (moves.Placements.Count > 0)
                return new PlaceReceivedPlanets(me, moves.Placements.ToDictionary(p => p.Card.InstanceId, p => p.Systems[_random.NextInt(p.Systems.Count)]));
            return moves.Commands.Count == 0 ? null : moves.Commands[_random.NextInt(moves.Commands.Count)];
        }

        /// <summary>Payable cards in random order until they cover the amount, or all of them if they cannot.</summary>
        private int[] JustEnough(PaymentChoice payment)
        {
            var chosen = new List<Card>();
            var paid = 0;
            foreach (var card in Shuffled(payment.Cards))
            {
                if (paid >= payment.Amount) break;
                chosen.Add(card);
                paid += card.Definition.CashValue;
            }
            return Ids(chosen);
        }

        private static int[] Ids(IEnumerable<Card> cards) => cards.Select(c => c.InstanceId).ToArray();

        private List<Card> Shuffled(IEnumerable<Card> cards)
        {
            var list = cards.ToList();
            list.Shuffle(_random);
            return list;
        }
    }
}
