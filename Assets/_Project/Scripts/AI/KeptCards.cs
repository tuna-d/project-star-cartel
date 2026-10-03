using System;
using System.Collections.Generic;
using System.Linq;
using StarCartel.GameCore;

namespace StarCartel.AI
{
    /// <summary>
    /// The cards every AI Player keeps in hand, Raise Shields and System Invasion, and the filter that keeps them there,
    /// shared by every Difficulty through <see cref="NormalPolicy.Rank"/> (Hard's play-outs included). An AI Player
    /// never puts one into its Vault, except the one ending the turn would make it discard while it has a play left,
    /// and it discards them after every other card. The Random policy does not use it.
    /// </summary>
    internal static class KeptCards
    {
        public static bool IsKept(Card card) =>
            card.Definition.ActionType == ActionType.RaiseShields || card.Definition.ActionType == ActionType.SystemInvasion;

        /// <summary>
        /// The cards in the order an AI Player gives them up: the others before the kept ones, each the least valuable in
        /// hand first, the earlier first among equals.
        /// </summary>
        public static List<Card> DiscardOrder(IEnumerable<Card> cards) =>
            cards.OrderBy(IsKept).ThenBy(c => Heuristic.InHand(c.Definition)).ToList();

        /// <summary>
        /// The commands of a turn an AI Player may play from <paramref name="hand"/>: no kept card goes into the Vault,
        /// except the first kept card ending the turn now would discard. While that card can still go into the Vault,
        /// ending the turn is no choice.
        /// </summary>
        public static List<Command> Filter(IReadOnlyList<Card> hand, IReadOnlyList<Command> commands)
        {
            var atRisk = FirstKeptDiscarded(hand);
            var banksAtRisk = atRisk != null && commands.Any(c => c is PlayToVault play && play.CardId == atRisk.InstanceId);
            return commands.Where(c =>
            {
                if (c is EndTurn) return !banksAtRisk;
                if (!(c is PlayToVault play)) return true;
                return play.CardId == atRisk?.InstanceId || !IsKept(hand.First(card => card.InstanceId == play.CardId));
            }).ToList();
        }

        /// <summary>The first kept card the discard at the end of the turn would take from <paramref name="hand"/>, or null.</summary>
        private static Card FirstKeptDiscarded(IReadOnlyList<Card> hand)
        {
            var excess = hand.Count - CoreInfo.MaxHandSizeAtTurnEnd;
            if (excess <= 0) return null;
            return DiscardOrder(hand).Take(excess).FirstOrDefault(IsKept);
        }

        /// <summary>The fewest kept cards a discard of <paramref name="count"/> from <paramref name="cards"/> must take.</summary>
        public static int KeptInDiscard(IReadOnlyList<Card> cards, int count) =>
            Math.Max(0, count - cards.Count(c => !IsKept(c)));
    }
}
