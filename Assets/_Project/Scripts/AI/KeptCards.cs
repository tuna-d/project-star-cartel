using System.Collections.Generic;
using System.Linq;
using StarCartel.GameCore;

namespace StarCartel.AI
{
    /// <summary>
    /// The cards every AI Player keeps in hand, Raise Shields and System Invasion, and the filter that keeps them there,
    /// shared by every Difficulty through <see cref="NormalPolicy.Rank"/> (Hard's play-outs included). An AI Player
    /// never puts one into its Vault, except the one ending the turn would make it discard while it has a play left,
    /// and it discards them after every other card but Planets. The Random policy does not use it.
    /// </summary>
    internal static class KeptCards
    {
        public static bool IsKept(Card card) =>
            card.Definition.ActionType == ActionType.RaiseShields || card.Definition.ActionType == ActionType.SystemInvasion;

        /// <summary>
        /// The cards in the order an AI Player gives them up: cards with no use now (see <see cref="UnusableCards"/>)
        /// first, then the other cards, the kept ones after those and Planets only when nothing else is left; within
        /// each group the least valuable in hand first, the earlier first among equals. Money counts for its value, so
        /// the smallest goes first.
        /// </summary>
        public static List<Card> DiscardOrder(IEnumerable<Card> cards, Position position)
        {
            var hand = cards.ToList();
            return hand.OrderBy(c => DiscardGroup(c, hand, position)).ThenBy(c => Heuristic.InHand(c.Definition)).ToList();
        }

        private static int DiscardGroup(Card card, IEnumerable<Card> hand, Position position)
        {
            if (card.Definition.IsPlanet) return 3;
            if (IsKept(card)) return 2;
            return UnusableCards.HasNoUseNow(card, hand, position) ? 0 : 1;
        }

        /// <summary>
        /// The commands of a turn an AI Player may play from <paramref name="hand"/>: no kept card goes into the Vault,
        /// except the first kept card ending the turn now would discard. While that card can still go into the Vault,
        /// ending the turn is no choice.
        /// </summary>
        public static List<Command> Filter(IReadOnlyList<Card> hand, IReadOnlyList<Command> commands, Position position)
        {
            var atRisk = FirstKeptDiscarded(hand, position);
            var banksAtRisk = atRisk != null && commands.Any(c => c is PlayToVault play && play.CardId == atRisk.InstanceId);
            return commands.Where(c =>
            {
                if (c is EndTurn) return !banksAtRisk;
                if (!(c is PlayToVault play)) return true;
                return play.CardId == atRisk?.InstanceId || !IsKept(hand.First(card => card.InstanceId == play.CardId));
            }).ToList();
        }

        /// <summary>The first kept card the discard at the end of the turn would take from <paramref name="hand"/>, or null.</summary>
        private static Card FirstKeptDiscarded(IReadOnlyList<Card> hand, Position position)
        {
            var excess = hand.Count - CoreInfo.MaxHandSizeAtTurnEnd;
            if (excess <= 0) return null;
            return DiscardOrder(hand, position).Take(excess).FirstOrDefault(IsKept);
        }
    }
}
