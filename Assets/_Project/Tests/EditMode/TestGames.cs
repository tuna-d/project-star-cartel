using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;

namespace StarCartel.Tests
{
    /// <summary>
    /// Fixture shared by the <see cref="Game"/> tests: players, card definitions, and games in which players are given
    /// chosen cards. Import it with <c>using static StarCartel.Tests.TestGames;</c>.
    /// </summary>
    internal static class TestGames
    {
        public static readonly PlayerId P0 = new PlayerId(0);
        public static readonly PlayerId P1 = new PlayerId(1);
        public static readonly PlayerId P2 = new PlayerId(2);

        public const int DefaultDeckSize = 40;

        public static readonly CardDefinition Money1 = new CardDefinition("money.1", CardKind.Money, 1);
        public static readonly CardDefinition Money2 = new CardDefinition("money.2", CardKind.Money, 2);
        public static readonly CardDefinition Money3 = new CardDefinition("money.3", CardKind.Money, 3);
        public static readonly CardDefinition Money5 = new CardDefinition("money.5", CardKind.Money, 5);
        public static readonly CardDefinition Lyra = new CardDefinition("planet.lyra", CardKind.Planet, 1, new[] { StarSystemId.Lyra });
        public static readonly CardDefinition Andromeda = new CardDefinition("planet.andromeda", CardKind.Planet, 3, new[] { StarSystemId.Andromeda });
        public static readonly CardDefinition Draco = new CardDefinition("planet.draco", CardKind.Planet, 4, new[] { StarSystemId.Draco });
        public static readonly CardDefinition Phoenix = new CardDefinition("planet.phoenix", CardKind.Planet, 2, new[] { StarSystemId.Phoenix });
        public static readonly CardDefinition Orion = new CardDefinition("planet.orion", CardKind.Planet, 2, new[] { StarSystemId.Orion });
        public static readonly CardDefinition PhoenixOrion = new CardDefinition("dual.phoenix-orion", CardKind.DualPlanet, 2, new[] { StarSystemId.Phoenix, StarSystemId.Orion });
        public static readonly CardDefinition CygnusLyra = new CardDefinition("dual.cygnus-lyra", CardKind.DualPlanet, 1, new[] { StarSystemId.Cygnus, StarSystemId.Lyra });
        public static readonly CardDefinition Rogue = new CardDefinition("rogue.planet", CardKind.RoguePlanet, 0);
        public static readonly CardDefinition Regional = new CardDefinition("tax.regional.draco-andromeda", CardKind.RegionalTaxLevy, 1, new[] { StarSystemId.Draco, StarSystemId.Andromeda });
        public static readonly CardDefinition Universal = new CardDefinition("tax.universal", CardKind.UniversalTaxLevy, 3);
        public static readonly CardDefinition Bounty = new CardDefinition("action.bounty", CardKind.Action, 3, null, ActionType.Bounty);
        public static readonly CardDefinition GalacticGala = new CardDefinition("action.galactic-gala", CardKind.Action, 2, null, ActionType.GalacticGala);
        public static readonly CardDefinition DoubleTax = new CardDefinition("action.double-tax", CardKind.Action, 1, null, ActionType.DoubleTax);
        public static readonly CardDefinition SpaceStation = new CardDefinition("action.space-station", CardKind.Action, 3, null, ActionType.SpaceStation);
        public static readonly CardDefinition OrbitalColony = new CardDefinition("action.orbital-colony", CardKind.Action, 4, null, ActionType.OrbitalColony);
        public static readonly CardDefinition SpySatellite = new CardDefinition("action.spy-satellite", CardKind.Action, 3, null, ActionType.SpySatellite);
        public static readonly CardDefinition PlanetSwap = new CardDefinition("action.planet-swap", CardKind.Action, 3, null, ActionType.PlanetSwap);
        public static readonly CardDefinition SystemInvasion = new CardDefinition("action.system-invasion", CardKind.Action, 5, null, ActionType.SystemInvasion);
        public static readonly CardDefinition WarpJump = new CardDefinition("action.warp-jump", CardKind.Action, 1, null, ActionType.WarpJump);
        public static readonly CardDefinition RaiseShields = new CardDefinition("action.raise-shields", CardKind.Action, 4, null, ActionType.RaiseShields);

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
        public static Game GameWhereP0Holds(int deckSize, params CardDefinition[] cards) =>
            GameWhere(2, deckSize, cards);

        /// <summary>
        /// A game of <c>hands.Length</c> players with a <see cref="DefaultDeckSize"/>-card deck in which player <c>p</c>
        /// is given <c>hands[p]</c> (plus filler Money): the first seven are in hand when that player's first turn
        /// starts, the next two arrive at the start of their second turn. Holds as long as nobody draws extra cards.
        /// </summary>
        public static Game GameWhere(params CardDefinition[][] hands) => GameWhere(hands.Length, DefaultDeckSize, hands);

        private static Game GameWhere(int playerCount, int deckSize, params CardDefinition[][] hands)
        {
            var deck = Enumerable.Range(0, deckSize).Select(i => new CardDefinition($"t{i}", CardKind.Money, 1)).ToList();
            for (var p = 0; p < hands.Length; p++)
            {
                var positions = Positions(playerCount, p);
                for (var i = 0; i < hands[p].Length; i++) deck[positions[i]] = hands[p][i];
            }
            return Game.Create(playerCount, deck, new Pcg32(1));
        }

        /// <summary>
        /// The deck positions a player receives: five dealt round-robin, then two drawn at the start of each of their
        /// first two turns (every player draws two per turn in seat order).
        /// </summary>
        private static int[] Positions(int playerCount, int player)
        {
            var dealt = Enumerable.Range(0, CoreInfo.StartingHandSize).Select(round => round * playerCount + player);
            var firstDraw = CoreInfo.StartingHandSize * playerCount + CoreInfo.CardsDrawnPerTurn * player;
            var secondDraw = firstDraw + CoreInfo.CardsDrawnPerTurn * playerCount;
            return dealt.Concat(new[] { firstDraw, firstDraw + 1, secondDraw, secondDraw + 1 }).ToArray();
        }

        /// <summary>
        /// A two-player game in which P0 has just stolen <paramref name="rogue"/>, a Rogue Planet P1 placed in Draco, with
        /// a Spy Satellite: a <see cref="PlacementDecision"/> for it is pending.
        /// </summary>
        public static Game GameWhereP0MustPlaceAStolenRoguePlanet(out Card rogue)
        {
            var game = GameWhere(new[] { SpySatellite }, new[] { Rogue });
            GameAssert.Accepted(game, new EndTurn(P0));
            GameAssert.Accepted(game, new PlacePlanet(P1, InHand(game, P1, Rogue).InstanceId, StarSystemId.Draco));
            GameAssert.Accepted(game, new EndTurn(P1));
            rogue = game.ViewFor(P0).Tables[P1].Single().Cards.Single();
            GameAssert.AcceptedUnshielded(game, new PlaySpySatellite(P0, InHand(game, P0, SpySatellite).InstanceId, rogue.InstanceId));
            return game;
        }

        /// <summary>A two-player game P0 has won on their second turn with Complete Systems of Lyra, Phoenix and Draco.</summary>
        public static Game GameWhereP0HasWon()
        {
            var game = GameWhereP0Holds(Lyra, Lyra, Phoenix, Phoenix, Draco, Draco);
            foreach (var planet in new[] { Lyra, Lyra, Phoenix })
                GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, planet).InstanceId, planet.Systems[0]));
            GameAssert.Accepted(game, new EndTurn(P0));
            GameAssert.Accepted(game, new EndTurn(P1));
            foreach (var planet in new[] { Phoenix, Draco, Draco })
                GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, planet).InstanceId, planet.Systems[0]));
            Assert.AreEqual(P0, game.Winner);
            return game;
        }

        /// <summary>The card of <paramref name="definition"/> in the player's hand, skipping the first <paramref name="skip"/> copies.</summary>
        public static Card InHand(Game game, PlayerId player, CardDefinition definition, int skip = 0) =>
            game.ViewFor(player).Hand.Where(c => c.Definition == definition).Skip(skip).First();
    }
}
