using System.Collections.Generic;
using System.Linq;
using StarCartel.GameCore;

namespace StarCartel.Interaction
{
    /// <summary>
    /// One column of a Table as the screen shows it: on the viewer's Holo Floor, or on an opponent's miniature Holo Floor
    /// and opened Comm Pod. A Planet Group, or all Unassigned Rogue Planets together. The screen draws what it states and
    /// decides nothing.
    /// </summary>
    public sealed class FloorColumn
    {
        /// <summary>The Planet Group this column shows; null for the column of the Unassigned Rogue Planets.</summary>
        public PlanetGroup Group { get; }

        /// <summary>Its Star System; null for the Unassigned Rogue Planets.</summary>
        public StarSystemId? System => Group?.System;

        public bool IsUnassigned => Group == null;

        /// <summary>Its number among the Planet Groups of its Star System, or null when it is the only one (see <see cref="TableGroup.NumberOf"/>).</summary>
        public int? Number { get; }

        /// <summary>Its position among the Planet Groups of its Star System from 0, which is the index of its Drop Zone.</summary>
        public int ZoneIndex { get; }

        /// <summary>The Planets held: the Planet Group's, or the number of Unassigned Rogue Planets.</summary>
        public int Planets { get; }

        /// <summary>How many Planets the Star System needs; 0 for the Unassigned Rogue Planets.</summary>
        public int Size { get; }

        /// <summary>How many more Planets the Planet Group needs to be complete, each drawn as a faint outline; 0 for the Unassigned Rogue Planets.</summary>
        public int Missing => global::System.Math.Max(0, Size - Planets);

        public bool IsComplete { get; }

        /// <summary>Its Planets, or the Unassigned Rogue Planets, without add-ons.</summary>
        public IReadOnlyList<Card> Cards { get; }

        /// <summary>Its Space Station and Orbital Colony, when it has them.</summary>
        public IReadOnlyList<Card> AddOns { get; }

        /// <summary>Every card of the column in the order it is stacked: its Planets, then its add-ons.</summary>
        public IReadOnlyList<Card> Stack { get; }

        public bool HasAddOns => AddOns.Count > 0;

        /// <summary>What the add-ons of this Planet Group add to the Tax.</summary>
        public int AddOnTax { get; }

        /// <summary>The Tax the owner charges for its Star System now, with the add-ons; 0 for the Unassigned Rogue Planets.</summary>
        public int Tax { get; }

        /// <summary>Planets against the Star System's size and the current Tax, for an opened Comm Pod; null for the Unassigned Rogue Planets.</summary>
        public string Label => IsUnassigned ? null : $"{Planets}/{Size} · {Crystals.Format(Tax)}";

        /// <summary>The Tax for each number of Planets, from one Planet, without add-ons; empty for the Unassigned Rogue Planets.</summary>
        public IReadOnlyList<int> TaxLadder { get; }

        /// <summary>The step of <see cref="TaxLadder"/> the owner is on, from 0, counting every Planet they hold in the Star System.</summary>
        public int LadderStep { get; }

        private FloorColumn(PlanetGroup group, int? number, int zoneIndex, int planets, int size, IReadOnlyList<Card> cards,
            int tax, IReadOnlyList<int> ladder, int ladderStep)
        {
            Group = group;
            Number = number;
            ZoneIndex = zoneIndex;
            Planets = planets;
            Size = size;
            IsComplete = group != null && group.IsComplete;
            Cards = cards;
            AddOns = group == null ? new Card[0] : group.AddOns.ToArray();
            Stack = cards.Concat(AddOns).ToArray();
            AddOnTax = group?.AddOnTax ?? 0;
            Tax = tax;
            TaxLadder = ladder;
            LadderStep = ladderStep;
        }

        /// <summary>
        /// The columns of <paramref name="owner"/>'s Table in <paramref name="view"/>: a column per Planet Group in the order
        /// of the Table, which keeps a group in place as it grows and adds new ones at the end, then one column for all
        /// their Unassigned Rogue Planets when they have any.
        /// </summary>
        public static IReadOnlyList<FloorColumn> Of(PlayerView view, PlayerId owner) => Of(view, owner, null);

        /// <summary>
        /// As <see cref="Of(PlayerView, PlayerId)"/>, but as the Table was before the cards of <paramref name="withheld"/>
        /// (instance ids) landed on it: those Planets are not in their groups, a group that held only such Planets has no
        /// column, and each column's Tax, size and completeness are those of the Planets that remain. Null or empty
        /// withholds nothing.
        /// </summary>
        public static IReadOnlyList<FloorColumn> Of(PlayerView view, PlayerId owner, IReadOnlyCollection<int> withheld)
        {
            var any = withheld != null && withheld.Count > 0;
            var groups = view.Tables[owner];
            if (any)
                groups = groups
                    .Select(g => g.Cards.Any(c => withheld.Contains(c.InstanceId))
                        ? new PlanetGroup(g.System, g.Cards.Where(c => !withheld.Contains(c.InstanceId)).ToArray(), g.SpaceStation,
                            g.OrbitalColony, g.CapturedRoguePlanets)
                        : g)
                    .Where(g => g.Cards.Count > 0)
                    .ToArray();
            var columns = new List<FloorColumn>();
            for (var i = 0; i < groups.Count; i++)
            {
                var group = groups[i];
                var system = StarSystems.Get(group.System);
                var held = groups.Where(g => g.System == group.System).Sum(g => g.Cards.Count);
                columns.Add(new FloorColumn(group, TableGroup.NumberOf(groups, i), TableGroup.IndexInSystem(groups, i), group.Cards.Count,
                    system.Size, group.Cards, PlanetGroup.Tax(groups, group.System), system.TaxTable, global::System.Math.Min(held, system.Size) - 1));
            }
            var unassigned = view.UnassignedRoguePlanets[owner];
            if (any) unassigned = unassigned.Where(c => !withheld.Contains(c.InstanceId)).ToArray();
            if (unassigned.Count > 0)
                columns.Add(new FloorColumn(null, null, 0, unassigned.Count, 0, unassigned, 0, new int[0], -1));
            return columns;
        }

        /// <summary>
        /// How <paramref name="columns"/> lie in rows in <paramref name="layout"/>, in order: one row in landscape; in
        /// portrait two, the first taking the larger half. No row is empty.
        /// </summary>
        public static IReadOnlyList<IReadOnlyList<FloorColumn>> RowsOf(IReadOnlyList<FloorColumn> columns, ScreenLayout layout)
        {
            if (columns.Count == 0) return new IReadOnlyList<FloorColumn>[0];
            if (layout != ScreenLayout.Portrait || columns.Count == 1) return new[] { columns };
            var first = (columns.Count + 1) / 2;
            return new IReadOnlyList<FloorColumn>[] { columns.Take(first).ToArray(), columns.Skip(first).ToArray() };
        }
    }
}
