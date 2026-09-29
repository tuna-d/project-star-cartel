using System.Collections.Generic;
using System.Linq;

namespace StarCartel.GameCore
{
    /// <summary>A snapshot of Planets a player holds together in one Star System.</summary>
    public sealed class PlanetGroup
    {
        public StarSystemId System { get; }
        public IReadOnlyList<Card> Cards { get; }

        /// <summary>The group holds as many Planets as the Star System's size.</summary>
        public bool IsComplete => Cards.Count >= StarSystems.Get(System).Size;

        public PlanetGroup(StarSystemId system, IReadOnlyList<Card> cards)
        {
            System = system;
            Cards = cards;
        }

        /// <summary>The current Tax of a Star System for the owner of <paramref name="groups"/>, by the Planets they hold in it.</summary>
        public static int Tax(IEnumerable<PlanetGroup> groups, StarSystemId system) =>
            StarSystems.Get(system).GetTax(groups.Where(g => g.System == system).Sum(g => g.Cards.Count));
    }

    /// <summary>
    /// The Planets a player has placed, kept in Planet Groups per Star System. A Planet joins the first group of its system
    /// that is not complete; once every group of the system is complete, it starts a new one.
    /// </summary>
    internal sealed class Table
    {
        private sealed class Group
        {
            public readonly StarSystemId System;
            public readonly List<Card> Cards = new List<Card>();

            public Group(StarSystemId system) => System = system;

            public bool IsComplete => Cards.Count >= StarSystems.Get(System).Size;
        }

        private readonly List<Group> _groups = new List<Group>();

        public void Place(Card card, StarSystemId system)
        {
            var group = _groups.FirstOrDefault(g => g.System == system && !g.IsComplete);
            if (group == null)
            {
                group = new Group(system);
                _groups.Add(group);
            }
            group.Cards.Add(card);
        }

        /// <summary>The card on this table with the given instance id, and the Star System it is in; null if absent.</summary>
        public (Card card, StarSystemId system)? Find(int cardId)
        {
            foreach (var group in _groups)
                foreach (var card in group.Cards)
                    if (card.InstanceId == cardId) return (card, group.System);
            return null;
        }

        /// <summary>
        /// Removes the card, then regroups the rest of its Star System so no Planets are stranded in a second group
        /// while an earlier one has room.
        /// </summary>
        public void Remove(Card card)
        {
            var system = _groups.First(g => g.Cards.Contains(card)).System;
            var remaining = _groups.Where(g => g.System == system).SelectMany(g => g.Cards).Where(c => c != card).ToList();

            var firstIndex = _groups.FindIndex(g => g.System == system);
            _groups.RemoveAll(g => g.System == system);
            var size = StarSystems.Get(system).Size;
            var regrouped = new List<Group>();
            for (var i = 0; i < remaining.Count; i += size)
            {
                var group = new Group(system);
                group.Cards.AddRange(remaining.Skip(i).Take(size));
                regrouped.Add(group);
            }
            _groups.InsertRange(firstIndex, regrouped);
        }

        /// <summary>Every Planet on the table.</summary>
        public IEnumerable<Card> Cards => _groups.SelectMany(g => g.Cards);

        /// <summary>The current Tax of the Star System, by how many of its Planets are on this table.</summary>
        public int Tax(StarSystemId system) => PlanetGroup.Tax(Snapshot(), system);

        /// <summary>How many distinct Star Systems have at least one Complete System; a second one of the same system does not count.</summary>
        public int DistinctCompleteSystemCount() =>
            _groups.Where(g => g.IsComplete).Select(g => g.System).Distinct().Count();

        public IReadOnlyList<PlanetGroup> Snapshot() =>
            _groups.Select(g => new PlanetGroup(g.System, g.Cards.ToArray())).ToArray();
    }
}
