using System.Collections.Generic;
using System.Linq;

namespace StarCartel.GameCore
{
    /// <summary>Input the game is waiting for. While one is pending, only the deciding player's answer is accepted.</summary>
    public abstract class PendingDecision
    {
        /// <summary>The player who must answer.</summary>
        public PlayerId Player { get; }

        protected PendingDecision(PlayerId player) => Player = player;
    }

    /// <summary>The active player holds more than <see cref="CoreInfo.MaxHandSizeAtTurnEnd"/> cards at the end of their turn and must discard <see cref="Count"/> of them.</summary>
    public sealed class DiscardDecision : PendingDecision
    {
        public int Count { get; }

        public DiscardDecision(PlayerId player, int count) : base(player) => Count = count;

        public override string ToString() => $"Discard({Player},{Count})";
    }

    /// <summary><see cref="PendingDecision.Player"/> owes <see cref="Creditor"/> <see cref="Amount"/> Crystals and must choose the cards to pay with.</summary>
    public sealed class PaymentDecision : PendingDecision
    {
        public PlayerId Creditor { get; }
        public int Amount { get; }

        public PaymentDecision(PlayerId payer, PlayerId creditor, int amount) : base(payer)
        {
            Creditor = creditor;
            Amount = amount;
        }

        public override string ToString() => $"Payment({Player}->{Creditor},{Amount})";
    }

    /// <summary>
    /// <see cref="PendingDecision.Player"/> received Wildcard Planets, as payment or through a Spy Satellite or Planet
    /// Swap, and must choose a Star System for each.
    /// </summary>
    public sealed class PlacementDecision : PendingDecision
    {
        public IReadOnlyList<Card> Cards { get; }

        public PlacementDecision(PlayerId player, IReadOnlyList<Card> cards) : base(player) => Cards = cards;

        public override string ToString() => $"Placement({Player},{string.Join(",", Cards.Select(c => c.InstanceId))})";
    }
}
