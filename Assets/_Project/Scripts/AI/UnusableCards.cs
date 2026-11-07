using System.Collections.Generic;
using System.Linq;
using StarCartel.GameCore;

namespace StarCartel.AI
{
    /// <summary>
    /// Cards the viewer cannot use now, judged from a <see cref="Position"/>: an action with nothing to act on or a Tax
    /// Levy with no Planet to tax. They are the first cards an AI Player gives up over the Hand limit. It is cautious:
    /// a card counts as unusable only when it surely is, so a doubtful case keeps its card in hand.
    /// </summary>
    internal static class UnusableCards
    {
        public static bool HasNoUseNow(Card card, IEnumerable<Card> hand, Position position)
        {
            var me = position[position.Me];
            var definition = card.Definition;
            switch (definition.Kind)
            {
                case CardKind.RegionalTaxLevy: return !definition.Systems.Any(s => me.PlanetsIn((int)s).Count > 0);
                case CardKind.UniversalTaxLevy: return !Enumerable.Range(0, Holdings.SystemCount).Any(s => me.PlanetsIn(s).Count > 0);
            }
            switch (definition.ActionType)
            {
                case ActionType.DoubleTax:
                    return !hand.Any(c => c.Definition.Kind == CardKind.RegionalTaxLevy || c.Definition.Kind == CardKind.UniversalTaxLevy);
                case ActionType.SpySatellite:
                    return !HasStealablePlanet(position);
                case ActionType.PlanetSwap:
                    return !HasStealablePlanet(position) || !HasPlanetToGive(me);
                case ActionType.SpaceStation:
                    return !CompleteSystems(me).Any(s => StarSystems.All[s].AllowsAddOns && !HasAddOn(me, s, ActionType.SpaceStation));
                case ActionType.OrbitalColony:
                    return !CompleteSystems(me).Any(s => HasAddOn(me, s, ActionType.SpaceStation) && !HasAddOn(me, s, ActionType.OrbitalColony));
                default:
                    return false;
            }
        }

        /// <summary>Whether an opponent has a Planet in a Star System that is not complete, other than a Rogue Planet.</summary>
        private static bool HasStealablePlanet(Position position)
        {
            foreach (var opponent in position.Opponents())
            {
                var seat = position[opponent];
                for (var s = 0; s < Holdings.SystemCount; s++)
                {
                    var planets = seat.PlanetsIn(s);
                    if (planets.Count < StarSystems.All[s].Size && planets.Any(p => p.Definition.Kind != CardKind.RoguePlanet)) return true;
                }
            }
            return false;
        }

        /// <summary>Whether the viewer has a Planet to give: one outside a Star System with add-ons, or an Unassigned Rogue Planet.</summary>
        private static bool HasPlanetToGive(Holdings me) =>
            me.UnassignedRoguePlanets.Count > 0
            || Enumerable.Range(0, Holdings.SystemCount).Any(s => me.PlanetsIn(s).Count > 0 && me.AddOnsIn(s).Count == 0);

        private static IEnumerable<int> CompleteSystems(Holdings me) =>
            Enumerable.Range(0, Holdings.SystemCount).Where(s => me.PlanetsIn(s).Count >= StarSystems.All[s].Size);

        private static bool HasAddOn(Holdings me, int system, ActionType type) =>
            me.AddOnsIn(system).Any(a => a.Definition.ActionType == type);
    }
}
