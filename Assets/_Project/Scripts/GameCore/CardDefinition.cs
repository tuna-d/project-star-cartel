using System.Collections.Generic;

namespace StarCartel.GameCore
{
    /// <summary>
    /// Immutable description of one kind of card. The deck holds several copies of the same definition.
    /// </summary>
    public sealed class CardDefinition
    {
        private static readonly StarSystemId[] NoSystems = new StarSystemId[0];

        public string Id { get; }
        public CardKind Kind { get; }
        public int CashValue { get; }

        /// <summary>Star Systems the card belongs to or names: one for a Planet, two for a Dual Planet or Regional Tax Levy, none otherwise.</summary>
        public IReadOnlyList<StarSystemId> Systems { get; }

        /// <summary>Set only when <see cref="Kind"/> is <see cref="CardKind.Action"/>.</summary>
        public ActionType? ActionType { get; }

        public CardDefinition(string id, CardKind kind, int cashValue, StarSystemId[] systems = null, ActionType? actionType = null)
        {
            Id = id;
            Kind = kind;
            CashValue = cashValue;
            Systems = systems ?? NoSystems;
            ActionType = actionType;
        }

        public bool IsPlanet => Kind == CardKind.Planet || Kind == CardKind.DualPlanet || Kind == CardKind.RoguePlanet;

        /// <summary>Dual Planets and Rogue Planets, which their owner may move between Star Systems.</summary>
        public bool IsWildcardPlanet => Kind == CardKind.DualPlanet || Kind == CardKind.RoguePlanet;

        /// <summary>Space Stations and Orbital Colonies, which are placed on Complete Systems.</summary>
        public bool IsAddOn => ActionType == GameCore.ActionType.SpaceStation || ActionType == GameCore.ActionType.OrbitalColony;

        /// <summary>Everything except Planets can be played into a Vault as cash.</summary>
        public bool CanBePlayedAsCash => !IsPlanet;

        /// <summary>A Planet fits its own Star System, a Dual Planet either of its two, a Rogue Planet any.</summary>
        public bool FitsIn(StarSystemId system)
        {
            switch (Kind)
            {
                case CardKind.Planet:
                case CardKind.DualPlanet:
                    for (var i = 0; i < Systems.Count; i++)
                        if (Systems[i] == system) return true;
                    return false;
                case CardKind.RoguePlanet:
                    return true;
                default:
                    return false;
            }
        }

        public override string ToString() => Id;
    }
}
