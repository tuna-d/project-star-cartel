using System;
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

        /// <summary>
        /// The indexes, in <paramref name="groups"/>, of the Planet Groups whose next Planet wins the game for their owner
        /// at Match Point: the group that Planet would join (the first of its Star System that is not complete) is one
        /// Planet short, and its Star System differs from every counted Complete System. Empty away from Match Point.
        /// </summary>
        public static IReadOnlyList<int> WinningGroupIndexes(IReadOnlyList<PlanetGroup> groups)
        {
            var counted = CountedCompleteSystems(groups);
            var winning = new List<int>();
            if (!CoreInfo.IsMatchPoint(counted.Count)) return winning;
            for (var i = 0; i < groups.Count; i++)
            {
                var group = groups[i];
                if (group.IsComplete || counted.Any(c => c.System == group.System)) continue;
                if (group.Cards.Count != StarSystems.Get(group.System).Size - 1) continue;
                if (groups.First(g => g.System == group.System && !g.IsComplete) != group) continue;
                winning.Add(i);
            }
            return winning;
        }
    }

    /// <summary>
    /// The Planets a player has placed, kept in Planet Groups per Star System, and their Unassigned Rogue Planets outside
    /// every group (ADR-0004). A Planet joins the first group of its system that is not complete; once every group of the
    /// system is complete, it starts a new one.
    /// </summary>
    internal sealed class Table
    {
        /// <summary>The Rogue Planets on this table that System Invasion took, which are no longer wildcards (see <see cref="PlanetGroup.CapturedRoguePlanets"/>).</summary>
        private readonly HashSet<Card> _capturedRoguePlanets = new HashSet<Card>();

        private readonly List<Card> _unassignedRoguePlanets = new List<Card>();

        /// <summary>The Rogue Planets lying outside every Star System, in the order they came.</summary>
        public IReadOnlyList<Card> UnassignedRoguePlanets => _unassignedRoguePlanets;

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
            var group = OpenGroup(system);
            if (group == null)
            {
                group = new Group(system);
                _groups.Add(group);
            }
            group.Cards.Add(card);
        }

        /// <summary>The group of <paramref name="system"/> a Planet placed there joins, or null when it would start a new one.</summary>
        private Group OpenGroup(StarSystemId system) => _groups.FirstOrDefault(g => g.System == system && !g.IsComplete);

        /// <summary>Lays a Rogue Planet outside every Star System.</summary>
        public void PlaceUnassigned(Card roguePlanet) => _unassignedRoguePlanets.Add(roguePlanet);

        /// <summary>
        /// Whether a wildcard Rogue Planet can join <paramref name="system"/>: the group it would join holds a Planet that
        /// is not a Rogue Planet (ADR-0004), so Rogue Planets never make up a Planet Group on their own.
        /// </summary>
        public bool CanTakeRoguePlanet(StarSystemId system) => OpenGroup(system)?.Cards.Any(CanHostRoguePlanets) ?? false;

        /// <summary>Whether a Planet lets wildcard Rogue Planets lie in its Planet Group: any Planet but a Rogue Planet.</summary>
        private static bool CanHostRoguePlanets(Card planet) => planet.Definition.Kind != CardKind.RoguePlanet;

        /// <summary>
        /// Whether a Planet placed in <paramref name="system"/> can go on an Unassigned Rogue Planet: there is one, and the
        /// Planet Group the Planet would join has room for both.
        /// </summary>
        public bool CanPlaceOnRoguePlanet(StarSystemId system) =>
            _unassignedRoguePlanets.Count > 0 && StarSystems.Get(system).Size - (OpenGroup(system)?.Cards.Count ?? 0) >= 2;

        /// <summary>
        /// Whether a Planet on this table, just received, can have an Unassigned Rogue Planet join it: there is one, and
        /// the Planet's group has room for it.
        /// </summary>
        public bool CanAssignRoguePlanetTo(Card planet) => _unassignedRoguePlanets.Count > 0 && !GroupOf(planet).IsComplete;

        /// <summary>
        /// Moves the first Unassigned Rogue Planet into the Planet Group holding <paramref name="planet"/>, which has room
        /// for it, and returns it.
        /// </summary>
        public Card AssignRoguePlanet(Card planet)
        {
            var roguePlanet = _unassignedRoguePlanets[0];
            _unassignedRoguePlanets.RemoveAt(0);
            GroupOf(planet).Cards.Add(roguePlanet);
            return roguePlanet;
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

        /// <summary>
        /// The card on this table with the given instance id, and the Star System it is in, null for an Unassigned Rogue
        /// Planet; null if absent.
        /// </summary>
        public (Card card, StarSystemId? system)? Find(int cardId)
        {
            foreach (var group in _groups)
                foreach (var card in group.Cards)
                    if (card.InstanceId == cardId) return (card, group.System);
            foreach (var card in _unassignedRoguePlanets)
                if (card.InstanceId == cardId) return (card, null);
            return null;
        }

        /// <summary>Whether a Planet on this table is a wildcard its owner may move (see <see cref="PlanetGroup.IsWildcard"/>).</summary>
        public bool IsWildcard(Card planet) => planet.Definition.IsWildcardPlanet && !_capturedRoguePlanets.Contains(planet);

        private bool IsWildcardRoguePlanet(Card planet) => planet.Definition.Kind == CardKind.RoguePlanet && IsWildcard(planet);

        /// <summary>Whether the card, a Planet or an add-on, is in a Planet Group that is a Complete System; never an Unassigned Rogue Planet.</summary>
        public bool IsInCompleteSystem(Card card) => !_unassignedRoguePlanets.Contains(card) && GroupOf(card).IsComplete;

        /// <summary>Whether the card is in a Planet Group that is a Complete System carrying a Space Station or an Orbital Colony.</summary>
        public bool IsInCompleteSystemWithAddOn(Card card) => IsInCompleteSystem(card) && GroupOf(card).AddOns.Any();

        /// <summary>The Star System of the Planet Group holding the card, a Planet or an add-on.</summary>
        public StarSystemId SystemOf(Card card) => GroupOf(card).System;

        private Group GroupOf(Card card) =>
            _groups.First(g => g.Cards.Contains(card) || g.SpaceStation == card || g.OrbitalColony == card);

        /// <summary>
        /// Removes a Planet, an Unassigned Rogue Planet or an add-on. Returns the add-ons that can no longer stay on the
        /// table, for the owner's Vault, and the wildcard Rogue Planets that became unassigned. Removing a Space Station
        /// takes its Orbital Colony off with it. Removing a Planet makes the wildcard Rogue Planets of its Planet Group
        /// unassigned when no other Planet is left there (ADR-0004), then regroups the rest of its Star System so no
        /// Planets are stranded in a second group while an earlier one has room. The system's add-ons then stay on its
        /// Complete Systems, as many as there are, and the rest come off.
        /// </summary>
        public (IReadOnlyList<Card> AddOns, IReadOnlyList<Card> Unassigned) Remove(Card card)
        {
            if (_unassignedRoguePlanets.Remove(card)) return (NoCards, NoCards);
            return card.Definition.IsAddOn ? (RemoveAddOn(GroupOf(card), card), NoCards) : RemovePlanet(GroupOf(card).System, card);
        }

        private static readonly Card[] NoCards = new Card[0];

        private static IReadOnlyList<Card> RemoveAddOn(Group group, Card addOn)
        {
            if (group.OrbitalColony == addOn)
            {
                group.OrbitalColony = null;
                return NoCards;
            }
            var colony = group.OrbitalColony;
            group.SpaceStation = null;
            group.OrbitalColony = null;
            return colony == null ? NoCards : new[] { colony };
        }

        private (IReadOnlyList<Card> AddOns, IReadOnlyList<Card> Unassigned) RemovePlanet(StarSystemId system, Card planet)
        {
            var inSystem = _groups.Where(g => g.System == system).ToList();
            var left = GroupOf(planet);
            left.Cards.Remove(planet);
            // Only the wildcard Rogue Planets of the group that lost its last other Planet become unassigned.
            var unassigned = left.Cards.Any(CanHostRoguePlanets) ? new List<Card>() : left.Cards.Where(IsWildcardRoguePlanet).ToList();
            var remaining = inSystem.SelectMany(g => g.Cards).Except(unassigned).ToList();
            var groupsWithAddOns = new Queue<Group>(inSystem.Where(g => g.SpaceStation != null));

            var firstIndex = _groups.IndexOf(inSystem[0]);
            _groups.RemoveAll(g => g.System == system);
            var size = StarSystems.Get(system).Size;
            var regrouped = new List<Group>();
            for (var i = 0; i < remaining.Count; i += size)
            {
                var regroup = new Group(system);
                regroup.Cards.AddRange(remaining.Skip(i).Take(size));
                // A regrouped Planet Group of wildcard Rogue Planets alone would hold no other Planet either.
                if (!regroup.Cards.Any(CanHostRoguePlanets))
                {
                    var alone = regroup.Cards.Where(IsWildcardRoguePlanet).ToList();
                    unassigned.AddRange(alone);
                    regroup.Cards.RemoveAll(alone.Contains);
                    if (regroup.Cards.Count == 0) continue;
                }
                regrouped.Add(regroup);
            }
            foreach (var regroup in regrouped.Where(g => g.IsComplete))
            {
                if (groupsWithAddOns.Count == 0) break;
                var previous = groupsWithAddOns.Dequeue();
                regroup.SpaceStation = previous.SpaceStation;
                regroup.OrbitalColony = previous.OrbitalColony;
            }
            _groups.InsertRange(firstIndex, regrouped);
            _unassignedRoguePlanets.AddRange(unassigned);

            return (groupsWithAddOns.SelectMany(g => g.AddOns).ToArray(), unassigned);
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
            copy._unassignedRoguePlanets.AddRange(_unassignedRoguePlanets);
            return copy;
        }

        /// <summary>A table with the Planet Groups of a <see cref="Snapshot()"/>, in the same order, and the Unassigned Rogue Planets.</summary>
        public static Table FromSnapshot(IEnumerable<PlanetGroup> groups, IEnumerable<Card> unassignedRoguePlanets)
        {
            var table = new Table();
            foreach (var group in groups) table.AddGroup(group);
            table._unassignedRoguePlanets.AddRange(unassignedRoguePlanets);
            return table;
        }

        /// <summary>Every Planet on the table, Unassigned Rogue Planets included.</summary>
        public IEnumerable<Card> Cards => _groups.SelectMany(g => g.Cards).Concat(_unassignedRoguePlanets);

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
