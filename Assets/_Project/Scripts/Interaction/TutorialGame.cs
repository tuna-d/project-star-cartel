using System;
using System.Collections.Generic;
using System.Linq;
using StarCartel.GameCore;

namespace StarCartel.Interaction
{
    /// <summary>
    /// The Tutorial Game: a two-player game against Vex over a deck dealt in a fixed order, a coach that asks the Human
    /// Player for one move at a time, and an opponent whose moves are scripted. Place a Planet, put money in the Vault,
    /// charge a Tax, pay a Tax, raise shields, place a Dual Planet, steal a Planet with a Spy Satellite, complete a Star System;
    /// the game ends there, at the first Complete System.
    /// </summary>
    /// <remarks>
    /// GameCore only sees the stacked deck and ordinary commands. Cards are named by their place in the deck (their
    /// instance id), so the script never depends on how the hands look.
    /// </remarks>
    public static class TutorialGame
    {
        /// <summary>The opponent's name; the first name an AI Player gets in a real game too.</summary>
        public static readonly string OpponentName = GameSetup.AINames[0];

        private static readonly PlayerId You = new PlayerId(0);
        private static readonly PlayerId Vex = new PlayerId(1);

        // The deck, top first. Two players are dealt five cards each in turn (even places to you, odd to Vex), then every
        // turn draws two: you at 10-11, Vex at 12-13, you at 14-15, Vex 16-17, you 18-19, Vex 20-21, you 22-23. Your last
        // turn plays three cards, all drawn by then: the Dual Planet (22) and the Spy Satellite (23) arrive on it, the
        // second Draco a turn earlier (19) so it can wait for the finale.
        private const int YourDraco = 0, YourRegionalTaxLevy = 4, YourMoney3 = 2, YourMoney2 = 6;
        private const int YourRaiseShields = 18, YourSecondDraco = 19, YourDualPlanet = 22, YourSpySatellite = 23;
        private const int VexCassiopeia = 1, VexMoney3 = 3, VexRegionalTaxLevy = 5, VexUniversalTaxLevy = 7;

        private static readonly string[] Opening =
        {
            "planet.draco", "planet.cassiopeia", "money.3", "money.3", "tax.regional.draco-andromeda",
            "tax.regional.cassiopeia-centaurus", "money.2", "tax.universal", "action.warp-jump", "money.2",
            "money.4", "action.galactic-gala", "money.1", "planet.aquila", "money.4", "action.warp-jump",
            "money.1", "action.bounty", "action.raise-shields", "planet.draco", "money.1", "action.warp-jump",
            "dual.andromeda-orion", "action.spy-satellite",
        };

        /// <summary>The deck in the order it is drawn: the cards the lesson needs first, then every other card of the real deck.</summary>
        public static IReadOnlyList<CardDefinition> Deck()
        {
            var rest = DeckFactory.CreateDeck().ToList();
            var deck = new List<CardDefinition>(rest.Count);
            foreach (var id in Opening)
            {
                var card = rest.First(c => c.Id == id);
                rest.Remove(card);
                deck.Add(card);
            }
            deck.AddRange(rest);
            return deck;
        }

        /// <summary>A new game on the fixed deck. Its random source only reshuffles the Played Pile, which the lesson never reaches.</summary>
        public static Game CreateGame() => Game.Create(2, Deck(), new Pcg32(1));

        /// <summary>
        /// A Tutorial Game for the Human Player <paramref name="playerName"/> (blank for the default name) against Vex, its deal
        /// still to play.
        /// </summary>
        public static HotSeatSession Start(string playerName)
        {
            var names = new[] { string.IsNullOrWhiteSpace(playerName) ? GameSetup.DefaultName(0) : playerName.Trim(), OpponentName };
            var session = HotSeatSession.Start(CreateGame(), names, seats: new[] { SeatKind.HumanPlayer, SeatKind.AIPlayer },
                playOpeningEvents: true);
            session.Tutorial = Script();
            return session;
        }

        /// <summary>The coach steps of the Human Player and the moves of Vex, in the order they happen.</summary>
        public static TutorialScript Script()
        {
            var steps = new[]
            {
                new TutorialStep("Welcome aboard! Place your Draco Planet on your Table to start a Star System.",
                    c => c is PlacePlanet p && p.CardId == YourDraco),
                new TutorialStep("Money is kept in the Vault until you need it. Put your 2◆ Money card in the Vault.",
                    c => c is PlayToVault v && v.CardId == YourMoney2),
                new TutorialStep("That is enough for one turn. Press END TURN to hand the game to Vex.",
                    c => c is EndTurn),
                new TutorialStep("Your turn again. Play your Regional Tax Levy on Draco: Vex pays you the Tax of your Draco, 3◆.",
                    c => c is PlayTaxLevy t && t.CardId == YourRegionalTaxLevy && t.System == StarSystemId.Draco && t.DoubleTaxCardIds.Count == 0),
                new TutorialStep("Put your 3◆ Money card in the Vault too. You will need money there to pay Taxes yourself.",
                    c => c is PlayToVault v && v.CardId == YourMoney3),
                new TutorialStep("Press END TURN. Vex plays next.",
                    c => c is EndTurn),
                new TutorialStep("Vex charges you a Tax of 2◆. Pay it with Money from your Vault and keep your Planet: you need it.",
                    c => c is DeclineShields || (c is PayDebt d && !d.CardIds.Contains(YourDraco)),
                    goal: view => view.PendingDecision == null || view.PendingDecision.Player != You),
                new TutorialStep("A Raise Shields card is coming to your hand. Keep it there and press END TURN: Vex is about to charge you again.",
                    c => c is EndTurn),
                new TutorialStep("Vex charges you another Tax! Play Raise Shields to cancel it.",
                    c => c is PlayRaiseShields s && s.CardId == YourRaiseShields),
                new TutorialStep("A Dual Planet has arrived: it fits two Star Systems. Place it and choose Andromeda.",
                    c => c is PlacePlanet p && p.CardId == YourDualPlanet && p.System == StarSystemId.Andromeda && !p.OnUnassignedRoguePlanet),
                new TutorialStep("A Spy Satellite lets you steal a Planet from a Star System that is not complete. Play it on Vex's Cassiopeia.",
                    c => c is PlaySpySatellite s && s.CardId == YourSpySatellite && s.PlanetId == VexCassiopeia),
                new TutorialStep("Now place your second Draco next to the first to complete the Draco Star System.",
                    c => c is PlacePlanet p && p.CardId == YourSecondDraco,
                    goal: view => view.CountedCompleteSystems(You).Count == 1),
            };
            var vexMoves = new Func<LegalMoves, Command>[]
            {
                // Its first turn: a Planet for the Tax to be charged on, and money to pay with.
                _ => new PlacePlanet(Vex, VexCassiopeia, StarSystemId.Cassiopeia),
                _ => new PlayToVault(Vex, VexMoney3),
                _ => new EndTurn(Vex),
                // Your Tax Levy: it lets the Tax through and pays it from the Vault.
                _ => new DeclineShields(Vex),
                _ => new PayDebt(Vex, new[] { VexMoney3 }),
                // Its second turn: it charges you the Tax of its Cassiopeia.
                _ => new PlayTaxLevy(Vex, VexRegionalTaxLevy, StarSystemId.Cassiopeia),
                _ => new EndTurn(Vex),
                // Its third turn: it charges you again, and does not answer your Raise Shields.
                _ => new PlayTaxLevy(Vex, VexUniversalTaxLevy, StarSystemId.Cassiopeia, You),
                _ => new DeclineShields(Vex),
                _ => new EndTurn(Vex),
                // Your Spy Satellite: it lets the Planet go.
                _ => new DeclineShields(Vex),
            };
            return new TutorialScript(steps, vexMoves);
        }
    }
}
