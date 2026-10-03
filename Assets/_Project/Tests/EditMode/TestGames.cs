using System;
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
        public static readonly CardDefinition DracoAndromeda = new CardDefinition("dual.draco-andromeda", CardKind.DualPlanet, 4, new[] { StarSystemId.Draco, StarSystemId.Andromeda });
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
        /// As <see cref="GameWhere(CardDefinition[][])"/>, with the full deck instead of filler Money: each chosen card
        /// takes the place of a copy in the deck factory's deck (by Card Definition id), whose other cards follow in its
        /// order.
        /// For what needs a game of the real deck, such as <see cref="Game.Determinize"/>.
        /// </summary>
        public static Game FullDeckGameWhere(params CardDefinition[][] hands)
        {
            var rest = DeckFactory.CreateDeck().ToList();
            var deck = new CardDefinition[rest.Count];
            for (var p = 0; p < hands.Length; p++)
            {
                var positions = Positions(hands.Length, p);
                for (var i = 0; i < hands[p].Length; i++)
                {
                    rest.Remove(rest.First(c => c.Id == hands[p][i].Id));
                    deck[positions[i]] = hands[p][i];
                }
            }
            for (int i = 0, next = 0; i < deck.Length; i++)
                if (deck[i] == null) deck[i] = rest[next++];
            return Game.Create(hands.Length, deck, new Pcg32(1));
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
        /// A two-player game in which P0 has just stolen <paramref name="dual"/>, a Cygnus/Lyra Dual Planet P1 placed in
        /// Cygnus, with a Spy Satellite: a <see cref="PlacementDecision"/> for it is pending.
        /// </summary>
        public static Game GameWhereP0MustPlaceAStolenDualPlanet(out Card dual)
        {
            var game = GameWhere(new[] { SpySatellite }, new[] { CygnusLyra });
            GameAssert.Accepted(game, new EndTurn(P0));
            GameAssert.Accepted(game, new PlacePlanet(P1, InHand(game, P1, CygnusLyra).InstanceId, StarSystemId.Cygnus));
            GameAssert.Accepted(game, new EndTurn(P1));
            dual = game.ViewFor(P0).Tables[P1].Single().Cards.Single();
            GameAssert.AcceptedUnshielded(game, new PlaySpySatellite(P0, InHand(game, P0, SpySatellite).InstanceId, dual.InstanceId));
            return game;
        }

        /// <summary>
        /// A two-player game made by <paramref name="gameWhere"/> (<see cref="GameWhere(CardDefinition[][])"/> or
        /// <see cref="FullDeckGameWhere"/>) in which P0 has swapped <paramref name="given"/>, their Phoenix-Orion Dual
        /// Planet in Phoenix, for <paramref name="taken"/>, P1's Cygnus-Lyra Dual Planet in Cygnus: P0 is asked to place
        /// the one they received, and P1's waits for them.
        /// </summary>
        public static Game GameWhereBothReceiveWildcardPlanetsFromAPlanetSwap(Func<CardDefinition[][], Game> gameWhere,
            out Card given, out Card taken)
        {
            var game = gameWhere(new[] { new[] { PlanetSwap, PhoenixOrion }, new[] { CygnusLyra } });
            given = InHand(game, P0, PhoenixOrion);
            GameAssert.Accepted(game, new PlacePlanet(P0, given.InstanceId, StarSystemId.Phoenix));
            GameAssert.Accepted(game, new EndTurn(P0));
            taken = InHand(game, P1, CygnusLyra);
            GameAssert.Accepted(game, new PlacePlanet(P1, taken.InstanceId, StarSystemId.Cygnus));
            GameAssert.Accepted(game, new EndTurn(P1));
            GameAssert.AcceptedUnshielded(game, new PlayPlanetSwap(P0, InHand(game, P0, PlanetSwap).InstanceId, given.InstanceId, taken.InstanceId));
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
            CollectionAssert.AreEqual(new[] { P0 }, game.Outcome.Winners);
            return game;
        }

        /// <summary>
        /// A two-player game with a twelve-card deck, so the draw pile is empty once P0's first turn has started: P0
        /// holds <paramref name="p0"/> (seven cards) and P1 holds <paramref name="p1"/> (five cards).
        /// </summary>
        public static Game GameOfTwelveCards(CardDefinition[] p0, CardDefinition[] p1)
        {
            Assert.AreEqual(7, p0.Length);
            Assert.AreEqual(5, p1.Length);
            // Five cards are dealt to each player in turn, then P0 draws the last two.
            var deck = new CardDefinition[12];
            for (var round = 0; round < 5; round++)
            {
                deck[round * 2] = p0[round];
                deck[round * 2 + 1] = p1[round];
            }
            deck[10] = p0[5];
            deck[11] = p0[6];
            var game = Game.Create(2, deck, new Pcg32(1));
            Assert.AreEqual(0, game.ViewFor(P0).DrawPileSize);
            return game;
        }

        /// <summary>
        /// The player to act plays their hand card by card, each Planet into its first Star System and every other card
        /// into their Vault, ending their turn after three plays, until the game ends. Returns the events of the play
        /// that ended it.
        /// </summary>
        public static GameResult PlayEveryCardOut(Game game)
        {
            for (var step = 0; step < 100; step++)
            {
                var player = game.ActivePlayer;
                var hand = game.ViewFor(player).Hand;
                if (hand.Count == 0 || game.ViewFor(player).PlaysLeft == 0)
                {
                    GameAssert.Accepted(game, new EndTurn(player));
                    continue;
                }
                var card = hand[0];
                var result = GameAssert.Accepted(game, card.Definition.IsPlanet
                    ? (Command)new PlacePlanet(player, card.InstanceId, card.Definition.Systems[0])
                    : new PlayToVault(player, card.InstanceId));
                if (game.Outcome != null) return result;
            }
            Assert.Fail("The game did not end.");
            return null;
        }

        /// <summary>The card of <paramref name="definition"/> in the player's hand, skipping the first <paramref name="skip"/> copies.</summary>
        public static Card InHand(Game game, PlayerId player, CardDefinition definition, int skip = 0) =>
            game.ViewFor(player).Hand.Where(c => c.Definition == definition).Skip(skip).First();
    }
}
