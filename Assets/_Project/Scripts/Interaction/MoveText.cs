using System.Collections.Generic;
using System.Linq;
using StarCartel.GameCore;

namespace StarCartel.Interaction
{
    /// <summary>A command as an English phrase for the AI reasoning log, such as "play Bounty on Ada" or "pay with 3 Cr and 1 Cr".</summary>
    public static class MoveText
    {
        /// <summary>
        /// <paramref name="command"/> as its player would say it, naming cards as <paramref name="view"/>, the Player View
        /// it was chosen from, shows them, and players by <paramref name="names"/> in seat order.
        /// </summary>
        public static string Describe(Command command, PlayerView view, IReadOnlyList<string> names)
        {
            string Name(PlayerId player) => names[player.Index];
            string Card(int id)
            {
                var card = CardIn(view, id);
                if (card == null) return $"card {id}";
                return card.Definition.Kind == CardKind.Money
                    ? Crystals.FormatPlainText(card.Definition.CashValue, false)
                    : Notifications.CardName(card);
            }
            string Planet(int id) => CardIn(view, id) is Card card ? Notifications.PlanetName(card.Definition) : $"card {id}";
            string Owner(int id) => Name(OnTable(view, id).Owner);

            switch (command)
            {
                case EndTurn _:
                    return "end the turn";
                case DiscardCards discard:
                    return $"discard {Notifications.Phrases(discard.CardIds.Select(Card))}";
                case PlayToVault toVault:
                    return $"put {Card(toVault.CardId)} in the Vault";
                case PlayAction action when action.Target != null:
                    return $"play {Card(action.CardId)} on {Name(action.Target.Value)}";
                case PlayAction action:
                    return $"play {Card(action.CardId)}";
                case PlaySpySatellite spy:
                    return $"steal {Owner(spy.PlanetId)}'s {Planet(spy.PlanetId)} with Spy Satellite";
                case PlayPlanetSwap swap:
                    return $"swap their {Planet(swap.GivenPlanetId)} for {Owner(swap.TakenPlanetId)}'s {Planet(swap.TakenPlanetId)}";
                case PlaySystemInvasion invasion:
                    return $"invade {Owner(invasion.PlanetId)}'s Complete System {System(OnTable(view, invasion.PlanetId).Group.System)}";
                case PlayTaxLevy levy:
                    var doubles = levy.DoubleTaxCardIds.Count;
                    var with = doubles == 0 ? "" : doubles == 1 ? " and 1 Double Tax" : $" and {doubles} Double Taxes";
                    var whom = levy.Target == null ? "every opponent" : Name(levy.Target.Value);
                    return $"levy {System(levy.System)} Tax on {whom} with {Card(levy.CardId)}{with}";
                case PayDebt pay:
                    return pay.CardIds.Count == 0 ? "pay with nothing" : $"pay with {Notifications.Phrases(pay.CardIds.Select(Card))}";
                case PlayRaiseShields _:
                    return "raise shields";
                case DeclineShields _:
                    return "raise no shields";
                case PlaceReceivedPlanet received:
                    var planet = view.PendingDecision is RoguePlanetDecision decision
                        ? $"the new {Notifications.PlanetName(decision.Planet.Definition)}" : "the new Planet";
                    return received.OnUnassignedRoguePlanet ? $"place {planet} on an Unassigned Rogue Planet" : $"place {planet} as usual";
                case PlacePlanet place when place.System == null:
                    return $"place {Card(place.CardId)} unassigned";
                case PlacePlanet place:
                    var along = place.OnUnassignedRoguePlanet ? " on an Unassigned Rogue Planet" : "";
                    return $"place {Card(place.CardId)} in {System(place.System.Value)}{along}";
                case PlaceAddOn addOn:
                    return $"place {Card(addOn.CardId)} on {System(addOn.System)}";
                case MovePlanet move when move.System == null:
                    return $"make {Card(move.CardId)} unassigned";
                case MovePlanet move:
                    return $"move {Card(move.CardId)} to {System(move.System.Value)}";
                default:
                    return command.GetType().Name;
            }
        }

        /// <summary>The card with instance id <paramref name="id"/> wherever <paramref name="view"/> shows it, or null.</summary>
        private static Card CardIn(PlayerView view, int id)
        {
            return view.Hand
                .Concat(view.Tables.Values.SelectMany(groups => groups.SelectMany(g => g.Cards.Concat(g.AddOns))))
                .Concat(view.UnassignedRoguePlanets.Values.SelectMany(cards => cards))
                .Concat(view.Vaults.Values.SelectMany(vault => vault))
                .FirstOrDefault(c => c.InstanceId == id);
        }

        /// <summary>Whose Table holds the Planet with instance id <paramref name="id"/>, and in which Planet Group.</summary>
        private static (PlayerId Owner, PlanetGroup Group) OnTable(PlayerView view, int id)
        {
            foreach (var table in view.Tables)
                foreach (var group in table.Value)
                    if (group.Cards.Any(c => c.InstanceId == id)) return (table.Key, group);
            throw new System.ArgumentException($"Card {id} is on no Table.", nameof(id));
        }

        private static string System(StarSystemId id) => Notifications.System(id);
    }
}
