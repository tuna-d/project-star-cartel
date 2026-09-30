using System.Collections.Generic;
using StarCartel.GameCore;

namespace StarCartel.Interaction
{
    /// <summary>The English text the screen shows to say what the player a decision waits on is asked to do.</summary>
    public static class Prompts
    {
        /// <param name="chosenToDiscard">How many cards the player has chosen so far when a discard is pending.</param>
        public static string For(PlayerView view, IReadOnlyList<string> names, int chosenToDiscard = 0)
        {
            string Name(PlayerId player) => names[player.Index];

            if (view.Winner != null) return $"{Name(view.Winner.Value)} wins!";

            switch (view.PendingDecision)
            {
                case DiscardDecision discard:
                    return $"{Name(discard.Player)}: discard {Cards(discard.Count)} to end your turn ({chosenToDiscard} of {discard.Count} chosen).";
                case PaymentDecision payment:
                    return $"{Name(payment.Player)}: pay {Name(payment.Creditor)} {Crystals.Format(payment.Amount)}.";
                case ShieldDecision shield when shield.ActionIsCancelled:
                    return $"{Name(shield.Player)}: raise shields to restore your action, or let it be cancelled.";
                case ShieldDecision shield:
                    return $"{Name(shield.Player)}: raise shields against {Name(shield.Action.Player)}'s action, or accept it.";
                case PlacementDecision placement:
                    return $"{Name(placement.Player)}: choose a Star System for each Planet you received.";
            }

            var active = Name(view.ActivePlayer);
            return view.PlaysLeft > 0
                ? $"{active}: play up to {Cards(view.PlaysLeft)}, or end your turn."
                : $"{active}: no plays left, end your turn.";
        }

        private static string Cards(int count) => count == 1 ? "1 card" : $"{count} cards";
    }
}
