using System.Collections.Generic;
using System.Linq;

namespace StarCartel.GameCore
{
    /// <summary>A snapshot of Planets a player holds together in one Star System.</summary>
    public sealed class PlanetGroup
    {
        public StarSystemId System { get; }
        public IReadOnlyList<Card> Cards { get; }

        /// <summary>The Space Station on this group, or null.</summary>
        public Card SpaceStation { get; }

        /// <summary>The Orbital Colony on this group, or null; only a group with a Space Station has one.</summary>
        public Card OrbitalColony { get; }

        /// <summary>
        /// The Rogue Planets of this group that System Invasion took (ADR-0004): they are no longer wildcards and stay in
        /// this Star System for good.
        /// </summary>
        public IReadOnlyList<Card> CapturedRoguePlanets { get; }

        /// <summary>The group holds as many Planets as the Star System's size.</summary>
        public bool IsComplete => Cards.Count >= StarSystems.Get(System).Size;

        public PlanetGroup(StarSystemId system, IReadOnlyList<Card> cards, Card spaceStation = null, Card orbitalColony = null,
            IReadOnlyList<Card> capturedRoguePlanets = null)
        {
            System = system;
            Cards = cards;
            SpaceStation = spaceStation;
            OrbitalColony = orbitalColony;
            CapturedRoguePlanets = capturedRoguePlanets ?? new Card[0];
        }

        /// <summary>
        /// Whether a Planet of this group is a wildcard its owner may move between Star Systems: a Dual Planet, or a
        /// Rogue Planet System Invasion has not taken.
        /// </summary>
        public bool IsWildcard(Card planet) => planet.Definition.IsWildcardPlanet && !CapturedRoguePlanets.Contains(planet);

        /// <summary>The group's add-ons: its Space Station, then its Orbital Colony, when it has them.</summary>
        public IEnumerable<Card> AddOns => new[] { SpaceStation, OrbitalColony }.Where(c => c != null);

        /// <summary>What this group's add-ons add to the Tax.</summary>
        public int AddOnTax => (SpaceStation != null ? CoreInfo.SpaceStationTax : 0) + (OrbitalColony != null ? CoreInfo.OrbitalColonyTax : 0);

        /// <summary>
        /// The current Tax of a Star System for the owner of <paramref name="groups"/>: the Tax table's value for the
        /// Planets they hold in it, plus the add-ons of their best-equipped Planet Group of that system.
        /// </summary>
        public static int Tax(IEnumerable<PlanetGroup> groups, StarSystemId system)
        {
            var inSystem = groups.Where(g => g.System == system).ToList();
            if (inSystem.Count == 0) return 0;
            return StarSystems.Get(system).GetTax(inSystem.Sum(g => g.Cards.Count)) + inSystem.Max(g => g.AddOnTax);
        }

        /// <summary>
        /// The Complete Systems among <paramref name="groups"/> that count towards winning: the first of each Star System,
        /// since a second Complete System of the same system does not count.
        /// </summary>
        public static IReadOnlyList<PlanetGroup> CountedCompleteSystems(IEnumerable<PlanetGroup> groups) =>
            groups.Where(g => g.IsComplete).GroupBy(g => g.System).Select(g => g.First()).ToArray();
    }

    /// <summary>
    /// The Planets a player has placed, kept in Planet Groups per Star System. A Planet joins the first group of its system
    /// that is not complete; once every group of the system is complete, it starts a new one.
    /// </summary>
    internal sealed class Table
    {
        /// <summary>The Rogue Planets on this table that System Invasion took, which are no longer wildcards (see <see cref="PlanetGroup.CapturedRoguePlanets"/>).</summary>
        private readonly HashSet<Card> _capturedRoguePlanets = new HashSet<Card>();

        private sealed class Group
        {
            public readonly StarSystemId System;
            public readonly List<Card> Cards = new List<Card>();
            public Card SpaceStation;
            public Card OrbitalColony;

            public Group(StarSystemId system) => System = system;

            public bool IsComplete => Cards.Count >= StarSystems.Get(System).Size;

            public IEnumerable<Card> AddOns => new[] { SpaceStation, OrbitalColony }.Where(c => c != null);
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

        /// <summary>
        /// The Complete System of <paramref name="system"/> that can take the add-on: for a Space Station one without a
        /// Space Station, in a Star System that allows add-ons; for an Orbital Colony one with a Space Station and no
        /// Orbital Colony. Returns whether there is one.
        /// </summary>
        public bool CanPlaceAddOn(Card addOn, StarSystemId system) => GroupForAddOn(addOn, system) != null;

        /// <summary>Places the add-on on the first Complete System of <paramref name="system"/> that can take it (see <see cref="CanPlaceAddOn"/>).</summary>
        public void PlaceAddOn(Card addOn, StarSystemId system)
        {
            var group = GroupForAddOn(addOn, system);
            if (addOn.Definition.ActionType == ActionType.SpaceStation) group.SpaceStation = addOn;
            else group.OrbitalColony = addOn;
        }

        private Group GroupForAddOn(Card addOn, StarSystemId system)
        {
            var complete = _groups.Where(g => g.System == system && g.IsComplete);
            if (addOn.Definition.ActionType == ActionType.SpaceStation)
                return StarSystems.Get(system).AllowsAddOns ? complete.FirstOrDefault(g => g.SpaceStation == null) : null;
            return complete.FirstOrDefault(g => g.SpaceStation != null && g.OrbitalColony == null);
        }

        /// <summary>The card on this table with the given instance id, and the Star System it is in; null if absent.</summary>
        public (Card card, StarSystemId system)? Find(int cardId)
        {
            foreach (var group in _groups)
                foreach (var card in group.Cards)
                    if (card.InstanceId == cardId) return (card, group.System);
            return null;
        }

        /// <summary>Whether a Planet on this table is a wildcard its owner may move (see <see cref="PlanetGroup.IsWildcard"/>).</summary>
        public bool IsWildcard(Card planet) => planet.Definition.IsWildcardPlanet && !_capturedRoguePlanets.Contains(planet);

        /// <summary>Whether the Planet Group holding the card, a Planet or an add-on, is a Complete System.</summary>
        public bool IsInCompleteSystem(Card card) => GroupOf(card).IsComplete;

        /// <summary>The Star System of the Planet Group holding the card, a Planet or an add-on.</summary>
        public StarSystemId SystemOf(Card card) => GroupOf(card).System;

        private Group GroupOf(Card card) =>
            _groups.First(g => g.Cards.Contains(card) || g.SpaceStation == card || g.OrbitalColony == card);

        /// <summary>
        /// Removes a Planet or an add-on and returns the add-ons that can no longer stay on the table, for the owner's
        /// Vault. Removing a Space Station takes its Orbital Colony off with it. Removing a Planet regroups the rest of
        /// its Star System so no Planets are stranded in a second group while an earlier one has room; the system's
        /// add-ons then stay on its Complete Systems, as many as there are, and the rest come off.
        /// </summary>
        public IReadOnlyList<Card> Remove(Card card) =>
            card.Definition.IsAddOn ? RemoveAddOn(GroupOf(card), card) : RemovePlanet(GroupOf(card).System, card);

        private static IReadOnlyList<Card> RemoveAddOn(Group group, Card addOn)
        {
            if (group.OrbitalColony == addOn)
            {
                group.OrbitalColony = null;
                return new Card[0];
            }
            var colony = group.OrbitalColony;
            group.SpaceStation = null;
            group.OrbitalColony = null;
            return colony == null ? new Card[0] : new[] { colony };
        }

        private IReadOnlyList<Card> RemovePlanet(StarSystemId system, Card planet)
        {
            var inSystem = _groups.Where(g => g.System == system).ToList();
            var remaining = inSystem.SelectMany(g => g.Cards).Where(c => c != planet).ToList();
            var groupsWithAddOns = new Queue<Group>(inSystem.Where(g => g.SpaceStation != null));

            var firstIndex = _groups.IndexOf(inSystem[0]);
            _groups.RemoveAll(g => g.System == system);
            var size = StarSystems.Get(system).Size;
            var regrouped = new List<Group>();
            for (var i = 0; i < remaining.Count; i += size)
            {
                var regroup = new Group(system);
                regroup.Cards.AddRange(remaining.Skip(i).Take(size));
                if (regroup.IsComplete && groupsWithAddOns.Count > 0)
                {
                    var previous = groupsWithAddOns.Dequeue();
                    regroup.SpaceStation = previous.SpaceStation;
                    regroup.OrbitalColony = previous.OrbitalColony;
                }
                regrouped.Add(regroup);
            }
            _groups.InsertRange(firstIndex, regrouped);

            return groupsWithAddOns.SelectMany(g => g.AddOns).ToArray();
        }

        /// <summary>
        /// Takes the Planet Group holding <paramref name="planet"/> off the table, add-ons included, and returns it. The
        /// caller makes sure it is a Complete System (see <see cref="IsInCompleteSystem"/>).
        /// </summary>
        public PlanetGroup TakeCompleteSystem(Card planet)
        {
            var group = GroupOf(planet);
            var taken = Snapshot(group);
            _groups.Remove(group);
            _capturedRoguePlanets.ExceptWith(group.Cards);
            return taken;
        }

        /// <summary>
        /// Adds a Complete System taken from another table by System Invasion as a Planet Group of its own, add-ons
        /// included. Its Rogue Planets are captured: they stop being wildcards (ADR-0004).
        /// </summary>
        public void AddCompleteSystem(PlanetGroup completeSystem)
        {
            AddGroup(completeSystem);
            _capturedRoguePlanets.UnionWith(completeSystem.Cards.Where(c => c.Definition.Kind == CardKind.RoguePlanet));
        }

        private void AddGroup(PlanetGroup planetGroup)
        {
            var group = new Group(planetGroup.System)
            {
                SpaceStation = planetGroup.SpaceStation,
                OrbitalColony = planetGroup.OrbitalColony,
            };
            group.Cards.AddRange(planetGroup.Cards);
            _groups.Add(group);
            _capturedRoguePlanets.UnionWith(planetGroup.CapturedRoguePlanets);
        }

        /// <summary>A table with the same Planet Groups, which changes independently of this one.</summary>
        public Table Copy()
        {
            var copy = new Table();
            foreach (var group in _groups)
            {
                var groupCopy = new Group(group.System) { SpaceStation = group.SpaceStation, OrbitalColony = group.OrbitalColony };
                groupCopy.Cards.AddRange(group.Cards);
                copy._groups.Add(groupCopy);
            }
            copy._capturedRoguePlanets.UnionWith(_capturedRoguePlanets);
            return copy;
        }

        /// <summary>A table with the Planet Groups of a <see cref="Snapshot()"/>, in the same order.</summary>
        public static Table FromSnapshot(IEnumerable<PlanetGroup> groups)
        {
            var table = new Table();
            foreach (var group in groups) table.AddGroup(group);
            return table;
        }

        /// <summary>Every Planet on the table.</summary>
        public IEnumerable<Card> Cards => _groups.SelectMany(g => g.Cards);

        /// <summary>Every Space Station and Orbital Colony on the table.</summary>
        public IEnumerable<Card> AddOns => _groups.SelectMany(g => g.AddOns);

        /// <summary>The current Tax of the Star System, by how many of its Planets are on this table and their add-ons.</summary>
        public int Tax(StarSystemId system) => PlanetGroup.Tax(Snapshot(), system);

        /// <summary>How many distinct Star Systems have at least one Complete System; a second one of the same system does not count.</summary>
        public int DistinctCompleteSystemCount() => PlanetGroup.CountedCompleteSystems(Snapshot()).Count;

        public IReadOnlyList<PlanetGroup> Snapshot() => _groups.Select(Snapshot).ToArray();

        private PlanetGroup Snapshot(Group group) =>
            new PlanetGroup(group.System, group.Cards.ToArray(), group.SpaceStation, group.OrbitalColony,
                group.Cards.Where(_capturedRoguePlanets.Contains).ToArray());
    }
}
