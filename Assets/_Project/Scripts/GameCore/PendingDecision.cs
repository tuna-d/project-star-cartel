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

    /// <summary>
    /// <see cref="Action"/> was played against its target, who may answer it with a Raise Shields; the player who played
    /// it may answer that with their own Raise Shields, and so on (the Shield Chain). <see cref="PendingDecision.Player"/> is the one to
    /// answer now: the target after an even number of <see cref="Shields"/>, the player who played the action after an
    /// odd number. Declining ends the chain: the action is then cancelled if <see cref="ActionIsCancelled"/>, otherwise
    /// it takes effect.
    /// </summary>
    public sealed class ShieldDecision : PendingDecision
    {
        public TargetedAction Action { get; }

        /// <summary>The Raise Shields played in this Shield Chain so far, in order.</summary>
        public IReadOnlyList<Card> Shields { get; }

        /// <summary>The player who raised each of <see cref="Shields"/>: the target first, then the two in turn.</summary>
        public IReadOnlyList<PlayerId> ShieldsRaisedBy => Shields.Select((_, i) => Answering(Action, i)).ToArray();

        /// <summary>Whether the last Raise Shields cancelled the action, so it stays cancelled if nobody answers.</summary>
        public bool ActionIsCancelled => Shields.Count % 2 == 1;

        public ShieldDecision(TargetedAction action, IReadOnlyList<Card> shields)
            : base(Answering(action, shields.Count))
        {
            Action = action;
            Shields = shields;
        }

        /// <summary>Who answers <paramref name="action"/> after <paramref name="shieldCount"/> Raise Shields: the target after an even number, its player after an odd one.</summary>
        private static PlayerId Answering(TargetedAction action, int shieldCount) =>
            shieldCount % 2 == 0 ? action.Target : action.Player;

        public override string ToString() => $"Shield({Player},{Action},{string.Join(",", Shields.Select(c => c.InstanceId))})";
    }
}
