using System.Collections.Generic;
using System.Linq;
using StarCartel.GameCore;

namespace StarCartel.Interaction
{
    /// <summary>
    /// A Planet Group that one more Planet turns into the winning Complete System, with the hand cards that can be
    /// placed to complete it.
    /// </summary>
    public sealed class WinningGroup
    {
        /// <summary>The group's index among the viewer's Planet Groups in Table order, which is its node's index in <see cref="ScreenModel.Rail"/>.</summary>
        public int NodeIndex { get; }

        public StarSystemId System { get; }

        /// <summary>The Planet, Dual Planet and Rogue Planet cards in hand the rules let complete this group now.</summary>
        public IReadOnlyList<Card> CompletingCards { get; }

        public WinningGroup(int nodeIndex, StarSystemId system, IReadOnlyList<Card> completingCards)
        {
            NodeIndex = nodeIndex;
            System = system;
            CompletingCards = completingCards;
        }
    }

    /// <summary>
    /// What the screen shows a viewer at Match Point who can win now: the Planet Groups one Planet short whose Star System
    /// differs from both Complete Systems (so completing one makes the third) and that a card in hand can complete.
    /// Which cards can is the game's own Planet placement (<see cref="LegalMoves"/>), so no rule lives here. Empty when
    /// nothing can win now.
    /// </summary>
    public sealed class WinningHint
    {
        public static readonly WinningHint None = new WinningHint(new WinningGroup[0]);

        public IReadOnlyList<WinningGroup> Groups { get; }

        public bool Exists => Groups.Count > 0;

        /// <summary>Instance ids of every card in hand that completes a winning group.</summary>
        public IReadOnlyCollection<int> CompletingCardIds { get; }

        private WinningHint(IReadOnlyList<WinningGroup> groups)
        {
            Groups = groups;
            CompletingCardIds = groups.SelectMany(g => g.CompletingCards).Select(c => c.InstanceId).Distinct().ToArray();
        }

        /// <summary>
        /// The hint for <paramref name="viewer"/> in <paramref name="view"/>, who holds <paramref name="hand"/> and may
        /// make <paramref name="moves"/> now (null when they may not play).
        /// </summary>
        public static WinningHint Of(PlayerView view, PlayerId viewer, IReadOnlyList<Card> hand, LegalMoves moves)
        {
            if (view == null || moves == null || moves.Player != viewer) return None;
            var counted = view.CountedCompleteSystems(viewer);
            if (counted.Count != CoreInfo.CompleteSystemsToWin - 1) return None;
            var held = counted.Select(g => g.System).ToArray();
            var groups = view.Tables[viewer];
            var winning = new List<WinningGroup>();
            for (var i = 0; i < groups.Count; i++)
            {
                var group = groups[i];
                if (group.IsComplete || held.Contains(group.System)) continue;
                if (group.Cards.Count != StarSystems.Get(group.System).Size - 1) continue;
                // A Planet joins the first group of its Star System that is not complete.
                if (groups.First(g => g.System == group.System && !g.IsComplete) != group) continue;
                var completing = hand.Where(card => moves.PlaysOf(card).OfType<PlacePlanet>()
                    .Any(play => play.System == group.System && !play.OnUnassignedRoguePlanet)).ToArray();
                if (completing.Length > 0) winning.Add(new WinningGroup(i, group.System, completing));
            }
            return winning.Count == 0 ? None : new WinningHint(winning);
        }
    }
}
