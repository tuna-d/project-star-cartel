using System;
using System.Collections.Generic;
using System.Linq;
using StarCartel.GameCore;

namespace StarCartel.Interaction
{
    /// <summary>
    /// The summaries of what actions against the viewer did (<see cref="ActionSummary"/>): a payment they made, a Planet
    /// stolen or swapped, a Complete System invaded, an action their shields stopped. Built from the same events as the Move
    /// Log, so each points at the entry of the event it comes from.
    /// </summary>
    public static class ActionSummaries
    {
        /// <summary>
        /// The summaries of <paramref name="events"/> for <paramref name="viewer"/>, in order, naming players by
        /// <paramref name="names"/> in seat order. <paramref name="payments"/> has <see cref="PaymentBreakdown.Record"/>ed the
        /// events, which says what each payment was for; <paramref name="firstLogIndex"/> is the index in the viewer's Move
        /// Log of the line of the first of <paramref name="events"/>.
        /// </summary>
        public static IReadOnlyList<ActionSummary> Of(IReadOnlyList<GameEvent> events, PlayerId viewer,
            IReadOnlyList<string> names, PaymentBreakdown payments, int firstLogIndex, Func<GameEvent, string> beforeAfterOf = null)
        {
            var summaries = new List<ActionSummary>();
            var logIndex = firstLogIndex;
            foreach (var gameEvent in events)
            {
                var summary = SummaryOf(gameEvent, viewer, names, payments);
                if (summary != null)
                    summaries.Add(new ActionSummary(gameEvent, summary.Value.Actor, summary.Value.Text, summary.Value.Cards,
                        logIndex, beforeAfterOf?.Invoke(gameEvent)));
                if (Notifications.Describe(gameEvent, names) != null) logIndex++;
            }
            return summaries;
        }

        private static (PlayerId Actor, string Text, IReadOnlyList<Card> Cards)? SummaryOf(GameEvent gameEvent, PlayerId viewer,
            IReadOnlyList<string> names, PaymentBreakdown payments)
        {
            string Name(PlayerId player) => names[player.Index];

            // Only what happened to the viewer: a payment or a Planet taken from them, or their shields stopping an action.
            if (MovePhrasing.TakenFrom(gameEvent) != viewer && !(gameEvent is ActionCancelled shielded && shielded.Action.Target == viewer))
                return null;

            switch (gameEvent)
            {
                case PaymentMade payment:
                    return (payment.Creditor, PaymentText(payment, payments.CauseOf(payment), Name(payment.Creditor), payments.IsTimedOut(payment)), payment.Cards);
                case PlanetStolen stolen:
                    return (stolen.Player, $"{Name(stolen.Player)} stole your {Notifications.PlanetName(stolen.Card.Definition)}.",
                        new[] { stolen.Card });
                case PlanetsSwapped swapped:
                    return (swapped.Player, $"{Name(swapped.Player)} swapped your {Notifications.PlanetName(swapped.Taken.Definition)} " +
                                            $"for their {Notifications.PlanetName(swapped.Given.Definition)}.", new[] { swapped.Taken, swapped.Given });
                case SystemInvaded invaded:
                    return (invaded.Player, $"{Name(invaded.Player)} invaded your Complete System {Notifications.System(invaded.Group.System)}.",
                        invaded.Group.Cards.Concat(invaded.Group.AddOns).ToArray());
                case ActionCancelled cancelled:
                    return (cancelled.Action.Player,
                        $"Your shields stopped {Name(cancelled.Action.Player)}'s {Notifications.CardName(cancelled.Action.Card)}.", cancelled.Shields);
                default:
                    return null;
            }
        }

        /// <summary>"Vex charged you 5◆ (Bounty) · Vault empty, you gave Cygnus and Lyra."</summary>
        private static string PaymentText(PaymentMade payment, PaymentCause cause, string creditor, bool timedOut)
        {
            var charged = cause == null ? $"{creditor} charged you" : $"{creditor} charged you {Crystals.Format(cause.Owed)}{CauseName(cause)}";
            return $"{charged} · {WhatWasGiven(payment, cause)}{Notifications.TimedOutSuffix(timedOut)}.";
        }

        /// <summary>" (Bounty)", " (Draco Tax + Double Tax)"; nothing for a demand whose card is not known.</summary>
        private static string CauseName(PaymentCause cause)
        {
            switch (cause.Kind)
            {
                case PaymentKind.Bounty: return " (Bounty)";
                case PaymentKind.GalacticGala: return " (Galactic Gala)";
                case PaymentKind.TaxLevy when cause.System != null:
                    var doubles = cause.DoubleTaxes?.Count ?? 0;
                    var tax = $"{Notifications.System(cause.System.Value)} Tax";
                    return doubles == 0 ? $" ({tax})" : doubles == 1 ? $" ({tax} + Double Tax)" : $" ({tax} + {doubles} Double Taxes)";
                default: return "";
            }
        }

        /// <summary>"you paid 3◆ and 2◆", "Vault empty, you gave Lyra", "you had nothing to pay with"; overpaying adds that no change is given.</summary>
        private static string WhatWasGiven(PaymentMade payment, PaymentCause cause)
        {
            if (payment.Cards.Count == 0)
                return payment.HeldOnlyRoguePlanets ? "you only had Rogue Planets, which can't pay" : "you had nothing to pay with";

            var total = payment.Cards.Sum(c => c.Definition.CashValue);
            var given = AssetsGiven(payment, "you");
            if (cause != null && total > cause.Owed) given += $", overpaid by {Crystals.Format(total - cause.Owed)}, no change";
            return given;
        }

        /// <summary>Phrases the Cash from the Vault and any cards handed over from the Table.</summary>
        internal static string AssetsGiven(PaymentMade payment, string payer)
        {
            var tableCards = payment.Cards.Where(card => !payment.VaultCards.Contains(card)).ToArray();
            var parts = new List<string>();
            if (payment.VaultCards.Count > 0)
                parts.Add($"paid {Notifications.Phrases(payment.VaultCards.Select(card => Crystals.Format(card.Definition.CashValue)))}");
            if (tableCards.Length > 0)
                parts.Add($"gave {Notifications.Phrases(tableCards.Select(Given))}");
            var note = payment.EmptiedVault ? "Vault empty, " : "";
            return $"{note}{payer} {string.Join(" and ", parts)}";
        }

        /// <summary>A card handed over in payment: a Planet by its Star System ("Lyra", "Cygnus / Lyra"), an add-on by its name.</summary>
        private static string Given(Card card) =>
            card.Definition.IsPlanet
                ? string.Join(" / ", card.Definition.Systems.Select(Notifications.System))
                : Notifications.CardName(card);
    }
}
