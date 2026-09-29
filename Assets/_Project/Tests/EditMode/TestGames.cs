using System.Linq;
using StarCartel.GameCore;

namespace StarCartel.Tests
{
    /// <summary>
    /// Fixture shared by the <see cref="Game"/> tests: players, card definitions, and two-player games in which P0 is
    /// given chosen cards. Import it with <c>using static StarCartel.Tests.TestGames;</c>.
    /// </summary>
    internal static class TestGames
    {
        public static readonly PlayerId P0 = new PlayerId(0);
        public static readonly PlayerId P1 = new PlayerId(1);

        public const int DefaultDeckSize = 40;

        public static readonly CardDefinition Money3 = new CardDefinition("money.3", CardKind.Money, 3);
        public static readonly CardDefinition Lyra = new CardDefinition("planet.lyra", CardKind.Planet, 1, new[] { StarSystemId.Lyra });
        public static readonly CardDefinition Draco = new CardDefinition("planet.draco", CardKind.Planet, 4, new[] { StarSystemId.Draco });
        public static readonly CardDefinition Phoenix = new CardDefinition("planet.phoenix", CardKind.Planet, 2, new[] { StarSystemId.Phoenix });
        public static readonly CardDefinition CygnusLyra = new CardDefinition("dual.cygnus-lyra", CardKind.DualPlanet, 1, new[] { StarSystemId.Cygnus, StarSystemId.Lyra });
        public static readonly CardDefinition Rogue = new CardDefinition("rogue.planet", CardKind.RoguePlanet, 0);
        public static readonly CardDefinition Regional = new CardDefinition("tax.regional.draco-andromeda", CardKind.RegionalTaxLevy, 1, new[] { StarSystemId.Draco, StarSystemId.Andromeda });
        public static readonly CardDefinition Universal = new CardDefinition("tax.universal", CardKind.UniversalTaxLevy, 3);
        public static readonly CardDefinition Bounty = new CardDefinition("action.bounty", CardKind.Action, 3, null, ActionType.Bounty);
        public static readonly CardDefinition WarpJump = new CardDefinition("action.warp-jump", CardKind.Action, 1, null, ActionType.WarpJump);

        // With two players, P0 is dealt deck positions 0, 2, 4, 6, 8, draws 10 and 11 at the start of the first turn and
        // 14 and 15 at the start of the second (P1 draws 12 and 13 in between).
        private static readonly int[] P0Positions = { 0, 2, 4, 6, 8, 10, 11, 14, 15 };

        /// <summary>
        /// A two-player game with a <see cref="DefaultDeckSize"/>-card deck in which P0 is given <paramref name="cards"/>
        /// (plus filler Money): the first seven are in hand when P0's first turn starts, the next two arrive at the start
        /// of their second turn.
        /// </summary>
        public static Game GameWhereP0Holds(params CardDefinition[] cards) => GameWhereP0Holds(DefaultDeckSize, cards);

        /// <summary>
        /// As <see cref="GameWhereP0Holds(CardDefinition[])"/>, with a deck of <paramref name="deckSize"/> cards, so
        /// <c>deckSize - 12</c> are left in the draw pile when P0's first turn starts.
        /// </summary>
        public static Game GameWhereP0Holds(int deckSize, params CardDefinition[] cards)
        {
            var deck = Enumerable.Range(0, deckSize).Select(i => new CardDefinition($"t{i}", CardKind.Money, 1)).ToList();
            for (var i = 0; i < cards.Length; i++) deck[P0Positions[i]] = cards[i];
            return Game.Create(2, deck, new Pcg32(1));
        }

        /// <summary>The card of <paramref name="definition"/> in the player's hand, skipping the first <paramref name="skip"/> copies.</summary>
        public static Card InHand(Game game, PlayerId player, CardDefinition definition, int skip = 0) =>
            game.ViewFor(player).Hand.Where(c => c.Definition == definition).Skip(skip).First();
    }
}
