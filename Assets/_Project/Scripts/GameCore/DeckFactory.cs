using System.Collections.Generic;

namespace StarCartel.GameCore
{
    /// <summary>Builds the 106-card playable deck described in docs/rules.md (the 4 rule cards are not part of GameCore).</summary>
    public static class DeckFactory
    {
        public static IReadOnlyList<CardDefinition> CreateDeck()
        {
            var deck = new List<CardDefinition>(CoreInfo.TotalCardCount);

            AddMoney(deck, 1, 6);
            AddMoney(deck, 2, 5);
            AddMoney(deck, 3, 3);
            AddMoney(deck, 4, 3);
            AddMoney(deck, 5, 2);
            AddMoney(deck, 10, 1);

            foreach (var system in StarSystems.All)
            {
                var planet = new CardDefinition($"planet.{Slug(system.Id)}", CardKind.Planet, system.PlanetCashValue, new[] { system.Id });
                Add(deck, planet, system.Size);
            }

            AddDual(deck, StarSystemId.Draco, StarSystemId.Andromeda, 4, 1);
            AddDual(deck, StarSystemId.Andromeda, StarSystemId.Orion, 4, 1);
            AddDual(deck, StarSystemId.Cygnus, StarSystemId.Orion, 4, 1);
            AddDual(deck, StarSystemId.Phoenix, StarSystemId.Orion, 2, 1);
            AddDual(deck, StarSystemId.Cygnus, StarSystemId.Lyra, 1, 1);
            AddDual(deck, StarSystemId.Aquila, StarSystemId.Pegasus, 2, 2);
            AddDual(deck, StarSystemId.Cassiopeia, StarSystemId.Centaurus, 3, 2);

            Add(deck, new CardDefinition("rogue.planet", CardKind.RoguePlanet, 0), 2);

            AddRegionalLevy(deck, StarSystemId.Draco, StarSystemId.Andromeda);
            AddRegionalLevy(deck, StarSystemId.Cassiopeia, StarSystemId.Centaurus);
            AddRegionalLevy(deck, StarSystemId.Aquila, StarSystemId.Pegasus);
            AddRegionalLevy(deck, StarSystemId.Cygnus, StarSystemId.Lyra);
            AddRegionalLevy(deck, StarSystemId.Orion, StarSystemId.Phoenix);

            Add(deck, new CardDefinition("tax.universal", CardKind.UniversalTaxLevy, 3), 3);

            AddAction(deck, "system-invasion", ActionType.SystemInvasion, 5, 2);
            AddAction(deck, "spy-satellite", ActionType.SpySatellite, 3, 3);
            AddAction(deck, "planet-swap", ActionType.PlanetSwap, 3, 3);
            AddAction(deck, "bounty", ActionType.Bounty, 3, 3);
            AddAction(deck, "galactic-gala", ActionType.GalacticGala, 2, 3);
            AddAction(deck, "double-tax", ActionType.DoubleTax, 1, 2);
            AddAction(deck, "space-station", ActionType.SpaceStation, 3, 3);
            AddAction(deck, "orbital-colony", ActionType.OrbitalColony, 4, 2);
            AddAction(deck, "raise-shields", ActionType.RaiseShields, 4, 3);
            AddAction(deck, "warp-jump", ActionType.WarpJump, 1, 10);

            return deck;
        }

        private static void Add(List<CardDefinition> deck, CardDefinition card, int copies)
        {
            for (var i = 0; i < copies; i++) deck.Add(card);
        }

        private static void AddMoney(List<CardDefinition> deck, int value, int copies) =>
            Add(deck, new CardDefinition($"money.{value}", CardKind.Money, value), copies);

        private static void AddDual(List<CardDefinition> deck, StarSystemId a, StarSystemId b, int cash, int copies) =>
            Add(deck, new CardDefinition($"dual.{Slug(a)}-{Slug(b)}", CardKind.DualPlanet, cash, new[] { a, b }), copies);

        private static void AddRegionalLevy(List<CardDefinition> deck, StarSystemId a, StarSystemId b) =>
            Add(deck, new CardDefinition($"tax.regional.{Slug(a)}-{Slug(b)}", CardKind.RegionalTaxLevy, 1, new[] { a, b }), 2);

        private static void AddAction(List<CardDefinition> deck, string slug, ActionType type, int cash, int copies) =>
            Add(deck, new CardDefinition($"action.{slug}", CardKind.Action, cash, null, type), copies);

        private static string Slug(StarSystemId id) => id.ToString().ToLowerInvariant();
    }
}
