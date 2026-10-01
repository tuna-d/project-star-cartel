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
            string Card(int id) => CardIn(view, id) is Card card ? Notifications.CardName(card) : $"card {id}";
            string Planet(int id) => CardIn(view, id) is Card card ? Notifications.PlanetName(card.Definition) : $"card {id}";
            string Owner(int id) => Name(view.Tables.First(t => t.Value.Any(g => g.Cards.Any(c => c.InstanceId == id))).Key);

            switch (command)
            {
                case EndTurn _:
                    return "end the turn";
                case DiscardCards discard:
                    return $"discard {List(discard.CardIds.Select(Card))}";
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
                    var group = view.Tables.SelectMany(t => t.Value).First(g => g.Cards.Any(c => c.InstanceId == invasion.PlanetId));
                    return $"invade {Owner(invasion.PlanetId)}'s Complete System {System(group.System)}";
                case PlayTaxLevy levy:
                    var doubles = levy.DoubleTaxCardIds.Count;
                    var with = doubles == 0 ? "" : doubles == 1 ? " and 1 Double Tax" : $" and {doubles} Double Taxes";
                    var whom = levy.Target == null ? "every opponent" : Name(levy.Target.Value);
                    return $"levy {System(levy.System)} Tax on {whom} with {Card(levy.CardId)}{with}";
                case PayDebt pay:
                    return pay.CardIds.Count == 0 ? "pay with nothing" : $"pay with {List(pay.CardIds.Select(Card))}";
                case PlayRaiseShields _:
                    return "raise shields";
                case DeclineShields _:
                    return "raise no shields";
                case PlaceReceivedPlanets placement:
                    return $"place {List(placement.Systems.Select(p => $"{Card(p.Key)} in {System(p.Value)}"))}";
                case PlacePlanet place:
                    return $"place {Card(place.CardId)} in {System(place.System)}";
                case PlaceAddOn addOn:
                    return $"place {Card(addOn.CardId)} on {System(addOn.System)}";
                case MovePlanet move:
                    return $"move {Card(move.CardId)} to {System(move.System)}";
                default:
                    return command.GetType().Name;
            }
        }

        /// <summary>The card with instance id <paramref name="id"/> wherever <paramref name="view"/> shows it, or null.</summary>
        private static Card CardIn(PlayerView view, int id)
        {
            var received = (view.PendingDecision as PlacementDecision)?.Cards ?? Enumerable.Empty<Card>();
            return view.Hand
                .Concat(view.Tables.Values.SelectMany(groups => groups.SelectMany(g => g.Cards.Concat(g.AddOns))))
                .Concat(view.Vaults.Values.SelectMany(vault => vault))
                .Concat(received)
                .FirstOrDefault(c => c.InstanceId == id);
        }

        /// <summary>Phrases one after another: "a", "a and b", "a, b and c".</summary>
        private static string List(IEnumerable<string> phrases)
        {
            var all = phrases.ToList();
            return all.Count == 1 ? all[0] : $"{string.Join(", ", all.Take(all.Count - 1))} and {all[all.Count - 1]}";
        }

        private static string System(StarSystemId id) => StarSystems.Get(id).Name;
    }
}
