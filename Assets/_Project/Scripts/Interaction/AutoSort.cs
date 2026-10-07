using System.Collections.Generic;
using System.Linq;
using StarCartel.GameCore;

namespace StarCartel.Interaction
{
    /// <summary>
    /// The order Auto-sort keeps a hand in: Raise Shields, System Invasion, then Planets (plain Planets in Star System
    /// order, then Dual Planets, then Rogue Planets), then the other actions in a fixed order, Regional and then Universal
    /// Tax Levies, then Money from the lowest value. It is the screen's, not a rule of the game.
    /// </summary>
    public static class AutoSort
    {
        private enum Group
        {
            RaiseShields,
            SystemInvasion,
            Planet,
            DualPlanet,
            RoguePlanet,
            OtherAction,
            RegionalTaxLevy,
            UniversalTaxLevy,
            Money,
        }

        /// <summary>
        /// <paramref name="cards"/> in Auto-sort's order; cards that rank alike keep the order they come in, so a hand
        /// sorted again stays as it is and cards joining it go after their like.
        /// </summary>
        public static IEnumerable<Card> Sort(IEnumerable<Card> cards) => cards
            .OrderBy(c => GroupOf(c.Definition))
            .ThenBy(c => FirstKey(c.Definition))
            .ThenBy(c => SecondKey(c.Definition));

        private static Group GroupOf(CardDefinition card)
        {
            switch (card.Kind)
            {
                case CardKind.Money: return Group.Money;
                case CardKind.Planet: return Group.Planet;
                case CardKind.DualPlanet: return Group.DualPlanet;
                case CardKind.RoguePlanet: return Group.RoguePlanet;
                case CardKind.RegionalTaxLevy: return Group.RegionalTaxLevy;
                case CardKind.UniversalTaxLevy: return Group.UniversalTaxLevy;
                default:
                    return card.ActionType == ActionType.RaiseShields ? Group.RaiseShields
                        : card.ActionType == ActionType.SystemInvasion ? Group.SystemInvasion
                        : Group.OtherAction;
            }
        }

        /// <summary>Within a group: a Planet's (first) Star System, an action's type, Money's value.</summary>
        private static int FirstKey(CardDefinition card) =>
            card.Kind == CardKind.Money ? card.CashValue
            : card.ActionType != null ? (int)card.ActionType.Value
            : card.Systems.Count > 0 ? (int)card.Systems[0]
            : 0;

        /// <summary>The second Star System of a Dual Planet or Regional Tax Levy.</summary>
        private static int SecondKey(CardDefinition card) => card.Systems.Count > 1 ? (int)card.Systems[1] : 0;
    }
}
