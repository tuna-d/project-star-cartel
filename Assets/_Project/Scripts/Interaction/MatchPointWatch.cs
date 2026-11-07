using System.Collections.Generic;
using System.Linq;
using StarCartel.GameCore;

namespace StarCartel.Interaction
{
    /// <summary>
    /// The once-per-stretch rule of the Match Point alert. A stretch is an unbroken time a player stays at Match Point: the
    /// alert is for the arrival, not for every turn they stay, and it is for each viewer on their own, since a Human Player
    /// who was not at the screen when it happened still has to be told.
    /// </summary>
    public sealed class MatchPointWatch
    {
        private readonly Dictionary<int, HashSet<PlayerId>> _announced = new Dictionary<int, HashSet<PlayerId>>();

        /// <summary>
        /// Those of <paramref name="atMatchPoint"/> whose stretch <paramref name="watcher"/> has not been told about yet, in the
        /// order given; they count as told from now on. A player not in <paramref name="atMatchPoint"/> has left their stretch, so
        /// their next arrival is announced again.
        /// </summary>
        public IReadOnlyList<PlayerId> Arrivals(int watcher, IEnumerable<PlayerId> atMatchPoint)
        {
            var now = atMatchPoint.ToList();
            if (!_announced.TryGetValue(watcher, out var told)) _announced[watcher] = told = new HashSet<PlayerId>();
            told.IntersectWith(now);
            return now.Where(player => told.Add(player)).ToList();
        }
    }
}
