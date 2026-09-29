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

        public override string ToString() => Id;
    }
}
