using System;
using System.Collections.Generic;
using System.Linq;
using StarCartel.GameCore;

namespace StarCartel.Interaction
{
    /// <summary>
    /// The named scenarios the developer settings can start a game from. Each uses only cards of the real deck, so they
    /// show with their card visuals.
    /// </summary>
    public static class Scenarios
    {
        public const string TablesInPlay = "Tables in play";
        public const string PlanetsToPlace = "Planets to place";
        public const string OverTheHandLimit = "Over the hand limit";
        public const string ActionsToPlay = "Actions to play";
        public const string PaymentDue = "Payment due";
        public const string TaxesToLevy = "Taxes to levy";
        public const string PlanetsToTake = "Planets to take";
        public const string AddOnsAtStake = "Add-ons at stake";
        public const string ShieldChainReady = "Shield Chain ready";
        public const string OneMoveFromWinning = "One move from winning";
        public const string ScreenShowcase = "Screen showcase";

        private static readonly PlayerId P0 = new PlayerId(0);
        private static readonly PlayerId P1 = new PlayerId(1);
        private static readonly PlayerId P2 = new PlayerId(2);
        private static readonly PlayerId P3 = new PlayerId(3);

        public static IReadOnlyList<Scenario> All { get; } = new[]
        {
            new Scenario(TablesInPlay,
                "Three players on Player 1's third turn. Player 1 has Orion 3/4 with a Dual Planet and 5 Cr in their Vault; " +
                "Player 2 has a Complete Lyra with a Space Station and an Orbital Colony; Player 3 has a Complete Phoenix and " +
                "10 Cr in their Vault.",
                3,
                DeckWhere(3,
                    new[] { "planet.orion", "planet.orion", "money.5", "dual.phoenix-orion", "action.bounty", "planet.andromeda", "tax.universal", "money.1", "action.planet-swap" },
                    new[] { "planet.lyra", "planet.lyra", "action.space-station", "money.3", "planet.draco", "action.raise-shields", "money.2", "action.orbital-colony", "money.4" },
                    new[] { "planet.phoenix", "planet.phoenix", "money.10", "rogue.planet", "action.warp-jump", "action.galactic-gala", "planet.cygnus" }),
                new[]
                {
                    Place(P0, "planet.orion", StarSystemId.Orion),
                    Place(P0, "planet.orion", StarSystemId.Orion),
                    ToVault(P0, "money.5"),
                    End(P0),
                    Place(P1, "planet.lyra", StarSystemId.Lyra),
                    Place(P1, "planet.lyra", StarSystemId.Lyra),
                    AddOn(P1, "action.space-station", StarSystemId.Lyra),
                    End(P1),
                    Place(P2, "planet.phoenix", StarSystemId.Phoenix),
                    Place(P2, "planet.phoenix", StarSystemId.Phoenix),
                    ToVault(P2, "money.10"),
                    End(P2),
                    Place(P0, "dual.phoenix-orion", StarSystemId.Orion),
                    End(P0),
                    AddOn(P1, "action.orbital-colony", StarSystemId.Lyra),
                    End(P1),
                    End(P2),
                }),

            new Scenario(PlanetsToPlace,
                "Two players on Player 1's second turn. Player 1 holds a Planet, a Dual Planet, a Rogue Planet, Money and " +
                "an action card, and has a Dual Planet in Orion to move and an Unassigned Rogue Planet to assign.",
                2,
                DeckWhere(2,
                    new[] { "dual.phoenix-orion", "rogue.planet", "planet.andromeda", "money.3", "action.bounty", "rogue.planet", "dual.cygnus-lyra", "planet.orion", "money.2" },
                    new string[0]),
                new[]
                {
                    Place(P0, "dual.phoenix-orion", StarSystemId.Orion),
                    Place(P0, "rogue.planet", null),
                    End(P0),
                    End(P1),
                }),

            new Scenario(OverTheHandLimit,
                "Two players. Player 1 ends their second turn without playing and must discard 2 of their 9 cards.",
                2,
                DeckWhere(2,
                    new[] { "planet.lyra", "money.5", "action.warp-jump", "dual.aquila-pegasus", "tax.universal", "money.1", "rogue.planet", "action.raise-shields", "planet.draco" },
                    new string[0]),
                new[]
                {
                    End(P0),
                    End(P1),
                    End(P0),
                }),

            new Scenario(ActionsToPlay,
                "Three players on Player 1's second turn. Player 1 holds Warp Jump, Bounty and Galactic Gala. Player 2 has " +
                "3 Cr in their Vault and a Draco Planet and a Rogue Planet in Draco; Player 3 has nothing to pay with.",
                3,
                DeckWhere(3,
                    new[] { "action.warp-jump", "action.bounty", "action.galactic-gala", "money.1", "planet.orion", "money.2", "planet.cygnus", "action.warp-jump", "money.1" },
                    new[] { "money.3", "planet.draco", "rogue.planet", "money.4", "planet.lyra", "planet.phoenix", "money.2" },
                    new[] { "planet.aquila", "planet.pegasus", "money.1", "planet.centaurus", "planet.cassiopeia", "money.2", "planet.andromeda" }),
                new[]
                {
                    End(P0),
                    ToVault(P1, "money.3"),
                    Place(P1, "planet.draco", StarSystemId.Draco),
                    Place(P1, "rogue.planet", StarSystemId.Draco),
                    End(P1),
                    End(P2),
                }),

            new Scenario(PaymentDue,
                "Two players. Player 1 played Bounty on Player 2, who accepted it and must now pay 5 Cr from 3 Cr in their " +
                "Vault and a Draco Planet (4 Cr) and a Rogue Planet in Draco.",
                2,
                DeckWhere(2,
                    new[] { "action.bounty", "money.1", "planet.orion", "money.2", "planet.cygnus", "action.warp-jump", "money.1" },
                    new[] { "money.3", "planet.draco", "rogue.planet", "money.4", "planet.lyra", "planet.phoenix", "money.2" }),
                new[]
                {
                    End(P0),
                    ToVault(P1, "money.3"),
                    Place(P1, "planet.draco", StarSystemId.Draco),
                    Place(P1, "rogue.planet", StarSystemId.Draco),
                    End(P1),
                    Action(P0, "action.bounty", P1),
                    Accept(P1),
                }),

            new Scenario(TaxesToLevy,
                "Three players on Player 1's second turn. Player 1 has a Draco Planet (Tax 3 Cr) and two Andromeda Planets " +
                "(Tax 4 Cr) and holds a Draco / Andromeda Regional Tax Levy, a Universal Tax Levy and two Double Taxes. " +
                "Player 2 has 8 Cr in their Vault, Player 3 has 6 Cr.",
                3,
                DeckWhere(3,
                    new[] { "planet.draco", "planet.andromeda", "planet.andromeda", "tax.regional.draco-andromeda", "tax.universal", "action.double-tax", "action.double-tax", "money.1", "money.2" },
                    new[] { "money.5", "money.3", "planet.lyra", "money.1", "planet.phoenix", "money.2", "planet.orion" },
                    new[] { "money.4", "money.2", "planet.cygnus", "money.1", "planet.aquila", "money.3", "planet.pegasus" }),
                new[]
                {
                    Place(P0, "planet.draco", StarSystemId.Draco),
                    Place(P0, "planet.andromeda", StarSystemId.Andromeda),
                    Place(P0, "planet.andromeda", StarSystemId.Andromeda),
                    End(P0),
                    ToVault(P1, "money.5"),
                    ToVault(P1, "money.3"),
                    End(P1),
                    ToVault(P2, "money.4"),
                    ToVault(P2, "money.2"),
                    End(P2),
                }),

            new Scenario(PlanetsToTake,
                "Three players on Player 1's second turn. Player 1 has a Complete Lyra and an Orion Planet and holds Spy " +
                "Satellite, Planet Swap, System Invasion, a Space Station, an Orbital Colony and a Rogue Planet. Player 2 has an " +
                "Andromeda Planet, a Phoenix / Orion Dual Planet in Phoenix and an Unassigned Rogue Planet; Player 3 has a " +
                "Complete Draco with a Space Station.",
                3,
                DeckWhere(3,
                    new[] { "planet.lyra", "planet.lyra", "planet.orion", "action.spy-satellite", "action.planet-swap", "action.system-invasion", "action.space-station", "action.orbital-colony", "rogue.planet" },
                    new[] { "planet.andromeda", "dual.phoenix-orion", "rogue.planet", "money.1", "planet.cygnus", "money.2", "planet.pegasus" },
                    new[] { "planet.draco", "planet.draco", "action.space-station", "money.2", "money.1", "planet.centaurus", "money.4" }),
                new[]
                {
                    Place(P0, "planet.lyra", StarSystemId.Lyra),
                    Place(P0, "planet.lyra", StarSystemId.Lyra),
                    Place(P0, "planet.orion", StarSystemId.Orion),
                    End(P0),
                    Place(P1, "planet.andromeda", StarSystemId.Andromeda),
                    Place(P1, "dual.phoenix-orion", StarSystemId.Phoenix),
                    Place(P1, "rogue.planet", null),
                    End(P1),
                    Place(P2, "planet.draco", StarSystemId.Draco),
                    Place(P2, "planet.draco", StarSystemId.Draco),
                    AddOn(P2, "action.space-station", StarSystemId.Draco),
                    End(P2),
                }),

            new Scenario(AddOnsAtStake,
                "Two players. Player 1 played Bounty on Player 2, who accepted it and must now pay 5 Cr from 1 Cr in their " +
                "Vault and a Complete Draco with a Space Station. Paying with a Draco Planet and the 1 Cr moves the Space " +
                "Station to their Vault.",
                2,
                DeckWhere(2,
                    new[] { "action.bounty", "money.2", "planet.orion", "money.3", "planet.cygnus", "action.warp-jump", "money.2" },
                    new[] { "planet.draco", "planet.draco", "money.1", "planet.lyra", "planet.phoenix", "money.2", "planet.pegasus", "action.space-station", "money.4" }),
                new[]
                {
                    End(P0),
                    Place(P1, "planet.draco", StarSystemId.Draco),
                    Place(P1, "planet.draco", StarSystemId.Draco),
                    ToVault(P1, "money.1"),
                    End(P1),
                    ToVault(P0, "money.2"),
                    ToVault(P0, "money.3"),
                    End(P0),
                    AddOn(P1, "action.space-station", StarSystemId.Draco),
                    End(P1),
                    Action(P0, "action.bounty", P1),
                    Accept(P1),
                }),

            new Scenario(ShieldChainReady,
                "Three players on Player 1's second turn. Player 1 has a Draco Planet (Tax 3 Cr) and holds Bounty, Galactic " +
                "Gala, a Draco / Andromeda Regional Tax Levy, a Double Tax and Raise Shields. Player 2 holds two Raise " +
                "Shields and has 8 Cr in their Vault; Player 3 holds none and has 6 Cr.",
                3,
                DeckWhere(3,
                    new[] { "planet.draco", "action.bounty", "action.galactic-gala", "tax.regional.draco-andromeda", "action.double-tax", "action.raise-shields", "money.1", "money.2", "money.1" },
                    new[] { "action.raise-shields", "action.raise-shields", "money.5", "money.3", "planet.lyra", "money.2", "planet.orion" },
                    new[] { "money.4", "money.2", "planet.cygnus", "money.1", "planet.aquila", "money.3", "planet.pegasus" }),
                new[]
                {
                    Place(P0, "planet.draco", StarSystemId.Draco),
                    End(P0),
                    ToVault(P1, "money.5"),
                    ToVault(P1, "money.3"),
                    End(P1),
                    ToVault(P2, "money.4"),
                    ToVault(P2, "money.2"),
                    End(P2),
                }),

            new Scenario(OneMoveFromWinning,
                "Two players on Player 1's third turn. Player 1 has a Complete Lyra with a Space Station, a Complete " +
                "Phoenix and a Draco Planet, and holds the second Draco Planet: placing it in Draco wins the game.",
                2,
                DeckWhere(2,
                    new[] { "planet.lyra", "planet.lyra", "action.space-station", "planet.phoenix", "planet.draco", "money.3", "money.2", "planet.phoenix", "planet.draco" },
                    new[] { "planet.andromeda", "money.4", "action.bounty", "money.1", "planet.orion", "money.2", "planet.cygnus" }),
                new[]
                {
                    Place(P0, "planet.lyra", StarSystemId.Lyra),
                    Place(P0, "planet.lyra", StarSystemId.Lyra),
                    AddOn(P0, "action.space-station", StarSystemId.Lyra),
                    End(P0),
                    Place(P1, "planet.andromeda", StarSystemId.Andromeda),
                    ToVault(P1, "money.4"),
                    End(P1),
                    Place(P0, "planet.phoenix", StarSystemId.Phoenix),
                    Place(P0, "planet.phoenix", StarSystemId.Phoenix),
                    Place(P0, "planet.draco", StarSystemId.Draco),
                    End(P0),
                    End(P1),
                }),

            new Scenario(ScreenShowcase,
                "Four players on Player 1's sixth turn, staged for screenshots. Player 1 holds a full hand of seven, has five " +
                "Planet Groups (a Complete Lyra with a Space Station, a Complete Phoenix, Orion, Cygnus and Andromeda), an " +
                "Unassigned Rogue Planet and 5 Cr in their Vault. The others have Planet Groups, an Unassigned Rogue Planet " +
                "(Player 3) and Money in their Vaults.",
                4,
                DeckWhere(4, 6,
                    new[]
                    {
                        "planet.lyra", "planet.lyra", "planet.phoenix", "planet.phoenix", "action.space-station", "planet.orion",
                        "planet.cygnus", "planet.andromeda", "rogue.planet", "money.5",
                        "action.bounty", "tax.universal", "dual.draco-andromeda", "money.3", "action.warp-jump", "planet.cassiopeia", "action.raise-shields",
                    },
                    new[]
                    {
                        "planet.draco", "planet.draco", "money.4", "money.3", "planet.cassiopeia", "planet.centaurus", "money.2", "money.1",
                    },
                    new[]
                    {
                        "planet.aquila", "planet.aquila", "money.4", "rogue.planet", "planet.pegasus", "planet.pegasus", "money.2", "money.3",
                    },
                    new[]
                    {
                        "planet.andromeda", "planet.andromeda", "planet.cygnus", "planet.cygnus", "money.10", "money.5", "money.1", "money.2",
                    }),
                new[]
                {
                    Place(P0, "planet.lyra", StarSystemId.Lyra), Place(P0, "planet.lyra", StarSystemId.Lyra), End(P0),
                    Place(P1, "planet.draco", StarSystemId.Draco), Place(P1, "planet.draco", StarSystemId.Draco), End(P1),
                    Place(P2, "planet.aquila", StarSystemId.Aquila), Place(P2, "planet.aquila", StarSystemId.Aquila), End(P2),
                    Place(P3, "planet.andromeda", StarSystemId.Andromeda), Place(P3, "planet.andromeda", StarSystemId.Andromeda), End(P3),

                    Place(P0, "planet.phoenix", StarSystemId.Phoenix), Place(P0, "planet.phoenix", StarSystemId.Phoenix), End(P0),
                    ToVault(P1, "money.4"), ToVault(P1, "money.3"), End(P1),
                    ToVault(P2, "money.4"), Place(P2, "rogue.planet", null), End(P2),
                    Place(P3, "planet.cygnus", StarSystemId.Cygnus), Place(P3, "planet.cygnus", StarSystemId.Cygnus), End(P3),

                    AddOn(P0, "action.space-station", StarSystemId.Lyra), Place(P0, "planet.orion", StarSystemId.Orion), End(P0),
                    Place(P1, "planet.cassiopeia", StarSystemId.Cassiopeia), Place(P1, "planet.centaurus", StarSystemId.Centaurus), End(P1),
                    Place(P2, "planet.pegasus", StarSystemId.Pegasus), Place(P2, "planet.pegasus", StarSystemId.Pegasus), End(P2),
                    ToVault(P3, "money.10"), ToVault(P3, "money.5"), End(P3),

                    Place(P0, "planet.cygnus", StarSystemId.Cygnus), Place(P0, "planet.andromeda", StarSystemId.Andromeda), End(P0),
                    ToVault(P1, "money.2"), ToVault(P1, "money.1"), End(P1),
                    ToVault(P2, "money.2"), ToVault(P2, "money.3"), End(P2),
                    ToVault(P3, "money.1"), ToVault(P3, "money.2"), End(P3),

                    Place(P0, "rogue.planet", null), ToVault(P0, "money.5"), End(P0),
                    End(P1), End(P2), End(P3),
                }),
        };

        /// <summary>The scenario called <paramref name="name"/>, or null.</summary>
        public static Scenario Find(string name) => All.FirstOrDefault(s => s.Name == name);

        /// <summary>
        /// The full deck ordered so that player <c>p</c> receives the cards <c>hands[p]</c> names (Card Definition ids,
        /// at most nine): the first five dealt, the next two drawn at the start of their first turn and the last two at
        /// the start of their second. Holds as long as every player draws two cards per turn and nobody draws extra. The
        /// other cards follow in deck factory order.
        /// </summary>
        private static IReadOnlyList<CardDefinition> DeckWhere(int playerCount, params string[][] hands) =>
            DeckWhere(playerCount, 2, hands);

        /// <summary><see cref="DeckWhere(int, string[][])"/> for a scenario that runs <paramref name="turns"/> turns of draws: each player receives up to 5 + 2 * turns cards.</summary>
        private static IReadOnlyList<CardDefinition> DeckWhere(int playerCount, int turns, params string[][] hands)
        {
            var rest = DeckFactory.CreateDeck().ToList();
            var deck = new CardDefinition[rest.Count];
            for (var p = 0; p < hands.Length; p++)
            {
                var positions = Positions(playerCount, p, turns);
                if (hands[p].Length > positions.Length)
                    throw new ArgumentException($"A scenario can give player {p + 1} at most {positions.Length} cards.", nameof(hands));
                for (var i = 0; i < hands[p].Length; i++)
                {
                    var card = rest.FirstOrDefault(d => d.Id == hands[p][i])
                        ?? throw new ArgumentException($"The deck has no more copies of {hands[p][i]}.", nameof(hands));
                    rest.Remove(card);
                    deck[positions[i]] = card;
                }
            }
            for (int i = 0, next = 0; i < deck.Length; i++)
                if (deck[i] == null) deck[i] = rest[next++];
            return deck;
        }

        private static int[] Positions(int playerCount, int player, int turns)
        {
            var dealt = Enumerable.Range(0, CoreInfo.StartingHandSize).Select(round => round * playerCount + player);
            var firstDraw = CoreInfo.StartingHandSize * playerCount + CoreInfo.CardsDrawnPerTurn * player;
            var draws = Enumerable.Range(0, turns).SelectMany(turn =>
                Enumerable.Range(0, CoreInfo.CardsDrawnPerTurn).Select(i => firstDraw + turn * CoreInfo.CardsDrawnPerTurn * playerCount + i));
            return dealt.Concat(draws).ToArray();
        }

        /// <summary>Places a Planet from the hand in <paramref name="system"/>, or a Rogue Planet unassigned when it is null.</summary>
        private static Func<Game, Command> Place(PlayerId player, string cardId, StarSystemId? system) =>
            game => new PlacePlanet(player, InHand(game, player, cardId), system);

        private static Func<Game, Command> ToVault(PlayerId player, string cardId) =>
            game => new PlayToVault(player, InHand(game, player, cardId));

        private static Func<Game, Command> AddOn(PlayerId player, string cardId, StarSystemId system) =>
            game => new PlaceAddOn(player, InHand(game, player, cardId), system);

        private static Func<Game, Command> Action(PlayerId player, string cardId, PlayerId? target = null) =>
            game => new PlayAction(player, InHand(game, player, cardId), target);

        /// <summary>The player an action was played against lets it take effect.</summary>
        private static Func<Game, Command> Accept(PlayerId player) => game => new DeclineShields(player);

        /// <summary>Ends the player's turn whatever their hand and plays, as a scenario skips the plays the Hand limit would ask for.</summary>
        private static Func<Game, Command> End(PlayerId player) => game => new EndTurn(player, forced: true);

        /// <summary>The instance id of the first card with Card Definition id <paramref name="cardId"/> in the player's hand.</summary>
        private static int InHand(Game game, PlayerId player, string cardId) =>
            game.ViewFor(player).Hand.First(c => c.Definition.Id == cardId).InstanceId;
    }
}
