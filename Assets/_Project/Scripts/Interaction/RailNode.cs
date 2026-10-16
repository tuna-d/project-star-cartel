using System.Collections.Generic;
using System.Linq;
using StarCartel.GameCore;

namespace StarCartel.Interaction
{
    /// <summary>
    /// One node of the viewer's Orbit Rail: a Planet Group, or all Unassigned Rogue Planets together. The screen draws
    /// what it states and decides nothing.
    /// </summary>
    public sealed class RailNode
    {
        /// <summary>The Planet Group this node shows; null for the node of the Unassigned Rogue Planets.</summary>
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

        public bool IsComplete { get; }

        /// <summary>Its Planets, or the Unassigned Rogue Planets, without add-ons.</summary>
        public IReadOnlyList<Card> Cards { get; }

        /// <summary>Its Space Station and Orbital Colony, when it has them.</summary>
        public IReadOnlyList<Card> AddOns { get; }

        public bool HasAddOns => AddOns.Count > 0;

        /// <summary>What the add-ons of this Planet Group add to the Tax.</summary>
        public int AddOnTax { get; }

        /// <summary>The Tax the owner charges for its Star System now, with the add-ons; 0 for the Unassigned Rogue Planets.</summary>
        public int Tax { get; }

        /// <summary>The Tax for each number of Planets, from one Planet, without add-ons; empty for the Unassigned Rogue Planets.</summary>
        public IReadOnlyList<int> TaxLadder { get; }

        /// <summary>The step of <see cref="TaxLadder"/> the owner is on, from 0, counting every Planet they hold in the Star System.</summary>
        public int LadderStep { get; }

        private RailNode(PlanetGroup group, int? number, int zoneIndex, int planets, int size, IReadOnlyList<Card> cards,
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
            AddOnTax = group?.AddOnTax ?? 0;
            Tax = tax;
            TaxLadder = ladder;
            LadderStep = ladderStep;
        }

        /// <summary>
        /// The nodes of <paramref name="owner"/>'s Table in <paramref name="view"/>: a node per Planet Group in the order of
        /// the Table, which keeps a group in place as it grows and adds new ones at the end, then one node for all their
        /// Unassigned Rogue Planets when they have any.
        /// </summary>
        public static IReadOnlyList<RailNode> Of(PlayerView view, PlayerId owner)
        {
            var groups = view.Tables[owner];
            var nodes = new List<RailNode>();
            for (var i = 0; i < groups.Count; i++)
            {
                var group = groups[i];
                var system = StarSystems.Get(group.System);
                var held = groups.Where(g => g.System == group.System).Sum(g => g.Cards.Count);
                nodes.Add(new RailNode(group, TableGroup.NumberOf(groups, i), TableGroup.IndexInSystem(groups, i), group.Cards.Count,
                    system.Size, group.Cards, view.Tax(owner, group.System), system.TaxTable, global::System.Math.Min(held, system.Size) - 1));
            }
            var unassigned = view.UnassignedRoguePlanets[owner];
            if (unassigned.Count > 0)
                nodes.Add(new RailNode(null, null, 0, unassigned.Count, 0, unassigned, 0, new int[0], -1));
            return nodes;
        }
    }
}
