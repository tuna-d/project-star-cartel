using System.Collections.Generic;
using System.Linq;
using StarCartel.GameCore;

namespace StarCartel.Interaction
{
    /// <summary>The English text the screen shows to say what the player a decision waits on is asked to do.</summary>
    public static class Prompts
    {
        /// <summary>The banner line for a viewer at Match Point who is free to play, in place of the plays-left line.</summary>
        public const string OneSystemFromVictory = "One system from victory";

        /// <summary>The banner line for a viewer at Match Point who is free to play and can win with one more Planet (see <see cref="WinningHint"/>).</summary>
        public const string OnePlanetFromVictory = "One Planet from victory";

        public static string For(PlayerView view, IReadOnlyList<string> names)
        {
            string Name(PlayerId player) => names[player.Index];

            if (view.Outcome != null) return Result(view.Outcome, names);

            switch (view.PendingDecision)
            {
                case DiscardDecision discard:
                    return $"{Name(discard.Player)}: discard {Cards(discard.Count)} to end your turn.";
                case PaymentDecision payment:
                    return $"{Name(payment.Player)}: pay {Name(payment.Creditor)} {Crystals.Format(payment.Amount)}.";
                case ShieldDecision shield when shield.ActionIsCancelled:
                    return $"{Name(shield.Player)}: raise shields to restore your action, or let it be cancelled.";
                case ShieldDecision shield:
                    return $"{Name(shield.Player)}: raise shields against {Name(shield.Action.Player)}'s action, or let it through.";
                case RoguePlanetDecision received:
                    return $"{Name(received.Player)}: place your new {Notifications.PlanetName(received.Planet.Definition)} on an Unassigned Rogue Planet, or as usual.";
            }

            var active = Name(view.ActivePlayer);
            return view.PlaysLeft > 0
                ? $"{active}: {Plays(view.PlaysLeft)} left, or end your turn."
                : $"{active}: no plays left, end your turn.";
        }

        /// <summary>Who won a game that is over: "Ada wins!", or for a Tie "Ada and Grace tie!", "Ada, Grace and Linus tie!".</summary>
        public static string Result(GameOutcome outcome, IReadOnlyList<string> names)
        {
            var winners = outcome.Winners.Select(p => names[p.Index]).ToList();
            if (winners.Count == 1) return $"{winners[0]} wins!";
            return $"{string.Join(", ", winners.Take(winners.Count - 1))} and {winners[winners.Count - 1]} tie!";
        }

        private static string Cards(int count) => count == 1 ? "1 card" : $"{count} cards";

        private static string Plays(int count) => count == 1 ? "1 play" : $"{count} plays";
    }
}
