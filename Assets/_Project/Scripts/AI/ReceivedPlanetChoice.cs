using System.Linq;
using StarCartel.GameCore;

namespace StarCartel.AI
{
    /// <summary>
    /// How Normal and Hard answer a <see cref="RoguePlanetDecision"/> (ADR-0004): they place the received Planet on an
    /// Unassigned Rogue Planet whenever that makes a Complete System; otherwise they do so unless the Rogue Planet would
    /// do better in another Planet Group of theirs, one that misses fewer Planets, and no other Unassigned Rogue Planet
    /// is left for it. A rule rather than a search: the answer only decides where a Rogue Planet waits.
    /// </summary>
    internal static class ReceivedPlanetChoice
    {
        public static bool PlaceOnRoguePlanet(PlayerView view, RoguePlanetDecision decision)
        {
            var me = decision.Player;
            var groups = view.Tables[me];
            var group = groups.First(g => g.Cards.Any(c => c.InstanceId == decision.Planet.InstanceId));
            var missing = Missing(group);
            if (missing <= 1 || view.UnassignedRoguePlanets[me].Count > 1) return true;
            // Only the first Planet Group of a Star System that is not complete takes a Rogue Planet (see Table.CanTakeRoguePlanet).
            var better = groups.Where(g => g != group && !g.IsComplete)
                .GroupBy(g => g.System).Select(g => g.First())
                .Any(g => g.Cards.Any(c => c.Definition.Kind != CardKind.RoguePlanet) && Missing(g) < missing);
            return !better;
        }

        private static int Missing(PlanetGroup group) => StarSystems.Get(group.System).Size - group.Cards.Count;

        /// <summary>
        /// Both answers to <paramref name="decision"/>, the one <see cref="PlaceOnRoguePlanet"/> chooses first, each scored
        /// by the position it leads to.
        /// </summary>
        public static ScoredMove[] Rank(Lookahead lookahead, PlayerView view, RoguePlanetDecision decision)
        {
            var me = decision.Player;
            var asUsual = new ScoredMove(new PlaceReceivedPlanet(me, false), lookahead.Score(lookahead.Root));
            var assigned = lookahead.Root.Copy();
            var seat = assigned.Edit(me);
            seat.PlacePlanet(seat.TakePlanet(view.UnassignedRoguePlanets[me][0].InstanceId), decision.System);
            var onRoguePlanet = new ScoredMove(new PlaceReceivedPlanet(me, true), lookahead.Score(assigned));
            return PlaceOnRoguePlanet(view, decision) ? new[] { onRoguePlanet, asUsual } : new[] { asUsual, onRoguePlanet };
        }
    }
}
