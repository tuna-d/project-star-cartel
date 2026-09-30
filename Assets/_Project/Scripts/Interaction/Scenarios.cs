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

        private static readonly PlayerId P0 = new PlayerId(0);
        private static readonly PlayerId P1 = new PlayerId(1);
        private static readonly PlayerId P2 = new PlayerId(2);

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
                "an action card, and has a Dual Planet in Orion and a Rogue Planet in Draco to move.",
                2,
                DeckWhere(2,
                    new[] { "dual.phoenix-orion", "rogue.planet", "planet.andromeda", "money.3", "action.bounty", "rogue.planet", "dual.cygnus-lyra", "planet.orion", "money.2" },
                    new string[0]),
                new[]
                {
                    Place(P0, "dual.phoenix-orion", StarSystemId.Orion),
                    Place(P0, "rogue.planet", StarSystemId.Draco),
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
        };

        /// <summary>The scenario called <paramref name="name"/>, or null.</summary>
        public static Scenario Find(string name) => All.FirstOrDefault(s => s.Name == name);

        /// <summary>
        /// The full deck ordered so that player <c>p</c> receives the cards <c>hands[p]</c> names (Card Definition ids,
        /// at most nine): the first five dealt, the next two drawn at the start of their first turn and the last two at
        /// the start of their second. Holds as long as every player draws two cards per turn and nobody draws extra. The
        /// other cards follow in deck factory order.
        /// </summary>
        private static IReadOnlyList<CardDefinition> DeckWhere(int playerCount, params string[][] hands)
        {
            var rest = DeckFactory.CreateDeck().ToList();
            var deck = new CardDefinition[rest.Count];
            for (var p = 0; p < hands.Length; p++)
            {
                var positions = Positions(playerCount, p);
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

        private static int[] Positions(int playerCount, int player)
        {
            var dealt = Enumerable.Range(0, CoreInfo.StartingHandSize).Select(round => round * playerCount + player);
            var firstDraw = CoreInfo.StartingHandSize * playerCount + CoreInfo.CardsDrawnPerTurn * player;
            var secondDraw = firstDraw + CoreInfo.CardsDrawnPerTurn * playerCount;
            return dealt.Concat(new[] { firstDraw, firstDraw + 1, secondDraw, secondDraw + 1 }).ToArray();
        }

        private static Func<Game, Command> Place(PlayerId player, string cardId, StarSystemId system) =>
            game => new PlacePlanet(player, InHand(game, player, cardId), system);

        private static Func<Game, Command> ToVault(PlayerId player, string cardId) =>
            game => new PlayToVault(player, InHand(game, player, cardId));

        private static Func<Game, Command> AddOn(PlayerId player, string cardId, StarSystemId system) =>
            game => new PlaceAddOn(player, InHand(game, player, cardId), system);

        private static Func<Game, Command> End(PlayerId player) => game => new EndTurn(player);

        /// <summary>The instance id of the first card with Card Definition id <paramref name="cardId"/> in the player's hand.</summary>
        private static int InHand(Game game, PlayerId player, string cardId) =>
            game.ViewFor(player).Hand.First(c => c.Definition.Id == cardId).InstanceId;
    }
}
