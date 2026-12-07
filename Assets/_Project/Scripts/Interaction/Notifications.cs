using System;
using System.Collections.Generic;
using System.Linq;
using StarCartel.GameCore;

namespace StarCartel.Interaction
{
    /// <summary>The English line the Move Log shows for an event, such as "Grace paid Ada 5 Cr with Bounty."</summary>
    public static class Notifications
    {
        /// <summary>The notes under a paid Payment Ledger row, one per line: nothing to pay with, overpaid (no change is given), paid with Planets.</summary>
        public static string PaymentNotes(LedgerRow row)
        {
            var lines = new List<string>();
            if (row.GaveNothing)
                lines.Add(row.HeldOnlyRoguePlanets ? "Only Rogue Planets, which can't pay" : "Nothing to pay with");
            if (row.Overpaid > 0) lines.Add($"Overpaid by {Crystals.Format(row.Overpaid)}, no change");
            if (row.PaidWithPlanets) lines.Add(row.Planets.Count == 1 ? "Paid with a Planet" : $"Paid with {row.Planets.Count} Planets");
            return string.Join("\n", lines);
        }

        /// <summary>What a Payment Ledger row says while its payer is still choosing what to pay with.</summary>
        public const string Deciding = "deciding…";

        /// <summary>Where a Payment Ledger row's payer stands, such as "waiting…" or "raised shields".</summary>
        public static string LedgerState(PayerState state)
        {
            switch (state)
            {
                case PayerState.Waiting: return "waiting…";
                case PayerState.Paying: return "paying…";
                case PayerState.Shielded: return "raised shields";
                default: return "paid";
            }
        }

        /// <summary>
        /// The viewer's progress while they pay, such as "Selected 6 / owes 5◆": what the chosen cards are worth against what is
        /// owed. "Paid" is for after the payment is made.
        /// </summary>
        public static string LedgerSelected(LedgerRow row) =>
            $"Selected {row.ChosenTotal} / owes {Crystals.Format(row.Owed ?? 0)}";

        /// <summary>
        /// The line under "Selected x / owes y◆" once something is chosen: how many Planets go to <paramref name="creditor"/>
        /// (or, with no Planet chosen, the Crystals that do), and "overpaid z◆, no change" when the choice overpays. Null
        /// while nothing is chosen.
        /// </summary>
        public static string PaymentOutcome(LedgerRow row, string creditor)
        {
            if (row.Chosen.Count == 0) return null;
            var planets = row.Chosen.Count(c => c.Definition.IsPlanet);
            var parts = new List<string>
            {
                planets == 0 ? $"{Crystals.Format(row.ChosenTotal)} goes to {creditor}"
                    : planets == 1 ? $"1 Planet goes to {creditor}" : $"{planets} Planets go to {creditor}",
            };
            var overpaid = row.Owed != null && row.ChosenTotal > row.Owed.Value ? row.ChosenTotal - row.Owed.Value : 0;
            if (overpaid > 0) parts.Add($"overpaid {Crystals.Format(overpaid)}, no change");
            return string.Join(" · ", parts);
        }

        /// <summary>The header of a Payment Ledger, such as "TAX LEVY  Draco  6 each  DOUBLE TAX x1".</summary>
        public static string PaymentTitle(PaymentLedger scene)
        {
            var each = scene.Rows.Count > 1 ? " each" : "";
            switch (scene.Kind)
            {
                case PaymentKind.TaxLevy:
                    var title = $"TAX LEVY  {StarSystems.Get(scene.ChargedSystem.Value).Name}  {Crystals.Format(scene.Amount)}{each}";
                    return scene.DoubleTaxes.Count > 0 ? title + $"  DOUBLE TAX x{scene.DoubleTaxes.Count}" : title;
                case PaymentKind.Bounty:
                    return $"BOUNTY  {Crystals.Format(scene.Amount)}{each}";
                case PaymentKind.GalacticGala:
                    return $"GALACTIC GALA  {Crystals.Format(scene.Amount)}{each}";
                default:
                    return "PAYMENT";
            }
        }

        /// <summary>What a payment made by Auto-Pick because the Turn Timer ran out adds to its text.</summary>
        public const string TimedOutNote = "time ran out, Auto-Pick paid";

        /// <summary>" · time ran out, Auto-Pick paid" when the payment was <paramref name="timedOut"/>, else nothing: the one place the note is joined to a text.</summary>
        public static string TimedOutSuffix(bool timedOut) => timedOut ? " · " + TimedOutNote : "";

        /// <summary>
        /// The line for <paramref name="gameEvent"/>, naming players by <paramref name="names"/> in seat order; null for an event
        /// without one. A payment <paramref name="timedOut"/> says that the Turn Timer ran out.
        /// </summary>
        public static string Describe(GameEvent gameEvent, IReadOnlyList<string> names, Func<PaymentMade, bool> timedOut = null)
        {
            string Name(PlayerId player) => names[player.Index];

            switch (gameEvent)
            {
                case CardsDealt dealt:
                    return $"{Name(dealt.Player)} was dealt {Cards(dealt.Count)}.";
                case TurnStarted started:
                    return $"{Name(started.Player)}'s turn.";
                case CardsDrawn drawn:
                    return $"{Name(drawn.Player)} drew {Cards(drawn.Count)}.";
                case DrawPileReshuffled reshuffled:
                    return $"The Played Pile was shuffled into a new draw pile of {Cards(reshuffled.CardCount)}.";
                case DiscardRequired required:
                    return $"{Name(required.Player)} must discard {Cards(required.Count)}.";
                case CardsDiscarded discarded:
                    return $"{Name(discarded.Player)} discarded {List(discarded.Cards)}.";
                case TurnEnded ended:
                    return $"{Name(ended.Player)} ended their turn.";
                case CardPlayedToVault toVault:
                    return toVault.Card.Definition.Kind == CardKind.Money
                        ? $"{Name(toVault.Player)} put {CardName(toVault.Card)} in their Vault."
                        : $"{Name(toVault.Player)} put {CardName(toVault.Card)} in their Vault as {Crystals.Format(toVault.Card.Definition.CashValue)}.";
                case ActionPlayed action:
                    return $"{Name(action.Player)} played {CardName(action.Card)}.";
                case TaxLevied levy:
                    var doubles = levy.DoubleTaxes.Count == 0 ? ""
                        : levy.DoubleTaxes.Count == 1 ? " and 1 Double Tax" : $" and {levy.DoubleTaxes.Count} Double Taxes";
                    return $"{Name(levy.Player)} levied {Crystals.Format(levy.Amount)} of {System(levy.System)} Tax with {CardName(levy.Levy)}{doubles}.";
                case PaymentRequired required:
                    return $"{Name(required.Payer)} owes {Name(required.Creditor)} {Crystals.Format(required.Amount)}.";
                case PaymentMade payment when payment.Cards.Count == 0 && payment.HeldOnlyRoguePlanets:
                    return $"{Name(payment.Payer)} had nothing to pay {Name(payment.Creditor)} with: Rogue Planets can't be used to pay.";
                case PaymentMade payment when payment.Cards.Count == 0:
                    return $"{Name(payment.Payer)} had nothing to pay {Name(payment.Creditor)} with.";
                case PaymentMade payment:
                    var total = payment.Cards.Sum(c => c.Definition.CashValue);
                    return $"{Name(payment.Payer)} paid {Name(payment.Creditor)} {Crystals.Format(total)} with {List(payment.Cards)}" +
                           $"{TimedOutSuffix(timedOut != null && timedOut(payment))}.";
                case ShieldDecisionRequired shield:
                    return $"{Name(shield.Player)} may raise shields {ShieldAim(shield.Player, shield.Action, names)}.";
                case ShieldsRaised shields:
                    return $"{Name(shields.Player)} raised shields {ShieldAim(shields.Player, shields.Action, names)}.";
                case ActionAccepted accepted:
                    return $"{Name(accepted.Action.Player)}'s {CardName(accepted.Action.Card)} against {Name(accepted.Action.Target)} goes through.";
                case ActionCancelled cancelled:
                    return $"{Name(cancelled.Action.Player)}'s {CardName(cancelled.Action.Card)} against {Name(cancelled.Action.Target)} was cancelled.";
                case DualPlanetJoined received:
                    return $"{Name(received.Player)}'s new {PlanetName(received.Card.Definition)} joined {System(received.System)}.";
                case PlanetStolen stolen:
                    return $"{Name(stolen.Player)} stole {CardName(stolen.Card)} from {Name(stolen.Victim)}'s {System(stolen.System)}.";
                case PlanetsSwapped swapped:
                    return $"{Name(swapped.Player)} swapped their {PlanetName(swapped.Given.Definition)} for " +
                           $"{Name(swapped.Opponent)}'s {PlanetName(swapped.Taken.Definition)}.";
                case SystemInvaded invaded:
                    return $"{Name(invaded.Player)} invaded {Name(invaded.Victim)}'s Complete System {System(invaded.Group.System)}.";
                case PlanetPlaced placed when placed.System == null:
                    return $"{Name(placed.Player)} placed {CardName(placed.Card)} unassigned.";
                case PlanetPlaced placed:
                    return $"{Name(placed.Player)} placed {CardName(placed.Card)} in {System(placed.System.Value)}.";
                case PlanetMoved moved:
                    return $"{Name(moved.Player)} moved {CardName(moved.Card)} from {SystemOrUnassigned(moved.From)} to {SystemOrUnassigned(moved.To)}.";
                case RoguePlanetDecisionRequired required:
                    return $"{Name(required.Player)} may place their new {PlanetName(required.Planet.Definition)} on an Unassigned Rogue Planet.";
                case RoguePlanetAssigned assigned when assigned.ReceivedPlanet != null:
                    return $"{Name(assigned.Player)} placed their new {PlanetName(assigned.ReceivedPlanet.Definition)} on an Unassigned Rogue Planet, " +
                           $"which joined {System(assigned.System)}.";
                case RoguePlanetAssigned assigned:
                    return $"{Name(assigned.Player)}'s Unassigned Rogue Planet joined {System(assigned.System)}.";
                case RoguePlanetsUnassigned unassigned:
                    return unassigned.Cards.Count == 1
                        ? $"{Name(unassigned.Player)}'s Rogue Planet in {System(unassigned.From)} is unassigned again."
                        : $"{Name(unassigned.Player)}'s {unassigned.Cards.Count} Rogue Planets in {System(unassigned.From)} are unassigned again.";
                case AddOnPlaced addOn:
                    return $"{Name(addOn.Player)} placed {CardName(addOn.Card)} on {System(addOn.System)}.";
                case AddOnsMovedToVault addOns:
                    return $"{Name(addOns.Player)}'s {List(addOns.Cards)} on {System(addOns.System)} moved to their Vault.";
                case GameEnded ended when ended.Outcome.Ending == GameEnding.DeckExhaustion:
                    return $"The cards ran out. {Prompts.Result(ended.Outcome, names)}";
                case GameEnded ended:
                    return Prompts.Result(ended.Outcome, names);
                default:
                    return null;
            }
        }

        /// <summary>What <paramref name="player"/>'s Raise Shields is for: against the action as its target, or to restore it as its player.</summary>
        private static string ShieldAim(PlayerId player, TargetedAction action, IReadOnlyList<string> names) =>
            player == action.Target
                ? $"against {names[action.Player.Index]}'s {CardName(action.Card)}"
                : $"to restore their {CardName(action.Card)}";

        /// <summary>A card as a sentence names it: "3 Cr", "a Draco Planet", "Bounty".</summary>
        internal static string CardName(Card card)
        {
            var definition = card.Definition;
            if (definition.IsPlanet)
            {
                var planet = PlanetName(definition);
                return ("AEIOU".IndexOf(planet[0]) >= 0 ? "an " : "a ") + planet;
            }
            switch (definition.Kind)
            {
                case CardKind.Money: return Crystals.Format(definition.CashValue);
                case CardKind.RegionalTaxLevy: return "Regional Tax Levy";
                case CardKind.UniversalTaxLevy: return "Universal Tax Levy";
            }
            switch (definition.ActionType)
            {
                case ActionType.SystemInvasion: return "System Invasion";
                case ActionType.SpySatellite: return "Spy Satellite";
                case ActionType.PlanetSwap: return "Planet Swap";
                case ActionType.Bounty: return "Bounty";
                case ActionType.GalacticGala: return "Galactic Gala";
                case ActionType.DoubleTax: return "Double Tax";
                case ActionType.SpaceStation: return "Space Station";
                case ActionType.OrbitalColony: return "Orbital Colony";
                case ActionType.RaiseShields: return "Raise Shields";
                case ActionType.WarpJump: return "Warp Jump";
                default: return definition.ActionType.ToString();
            }
        }

        /// <summary>A Planet without an article: "Draco Planet", "Phoenix / Orion Dual Planet", "Rogue Planet".</summary>
        internal static string PlanetName(CardDefinition planet)
        {
            switch (planet.Kind)
            {
                case CardKind.DualPlanet: return $"{System(planet.Systems[0])} / {System(planet.Systems[1])} Dual Planet";
                case CardKind.RoguePlanet: return "Rogue Planet";
                default: return $"{System(planet.Systems[0])} Planet";
            }
        }

        /// <summary>Cards named one after another: "Bounty", "Bounty and 3 Cr", "Bounty, 1 Cr and 3 Cr".</summary>
        private static string List(IReadOnlyList<Card> cards) => Phrases(cards.Select(CardName));

        /// <summary>Phrases one after another: "a", "a and b", "a, b and c".</summary>
        internal static string Phrases(IEnumerable<string> phrases)
        {
            var all = phrases.ToList();
            return all.Count == 1 ? all[0] : $"{string.Join(", ", all.Take(all.Count - 1))} and {all[all.Count - 1]}";
        }

        internal static string System(StarSystemId id) => StarSystems.Get(id).Name;

        /// <summary>A Star System's name, or "unassigned" for a Rogue Planet outside every Star System.</summary>
        private static string SystemOrUnassigned(StarSystemId? id) => id == null ? "unassigned" : System(id.Value);

        private static string Cards(int count) => count == 1 ? "1 card" : $"{count} cards";
    }
}
