using System.Collections.Generic;
using System.Linq;

namespace StarCartel.GameCore
{
    /// <summary>
    /// What one player may see: their own hand, but only the sizes of the other hands and of the draw pile. Every
    /// player's table (add-ons included) and Vault, the discard pile size, the turn and the pending decision are public.
    /// A snapshot: later commands do not change it.
    /// </summary>
    public sealed class PlayerView
    {
        public PlayerId Viewer { get; }
        public IReadOnlyList<Card> Hand { get; }
        public IReadOnlyDictionary<PlayerId, int> OpponentHandSizes { get; }
        public IReadOnlyDictionary<PlayerId, IReadOnlyList<PlanetGroup>> Tables { get; }
        public IReadOnlyDictionary<PlayerId, IReadOnlyList<Card>> Vaults { get; }
        public int DrawPileSize { get; }
        public int DiscardPileSize { get; }
        public PlayerId ActivePlayer { get; }

        /// <summary>Cards the active player has played this turn, out of <see cref="CoreInfo.MaxPlaysPerTurn"/>.</summary>
        public int PlaysThisTurn { get; }

        /// <summary>Cards the active player may still play this turn.</summary>
        public int PlaysLeft => CoreInfo.MaxPlaysPerTurn - PlaysThisTurn;

        public PendingDecision PendingDecision { get; }

        /// <summary>The player who won, or null while the game is running.</summary>
        public PlayerId? Winner { get; }

        public PlayerView(
            PlayerId viewer,
            IReadOnlyList<Card> hand,
            IReadOnlyDictionary<PlayerId, int> opponentHandSizes,
            IReadOnlyDictionary<PlayerId, IReadOnlyList<PlanetGroup>> tables,
            IReadOnlyDictionary<PlayerId, IReadOnlyList<Card>> vaults,
            int drawPileSize,
            int discardPileSize,
            PlayerId activePlayer,
            int playsThisTurn,
            PendingDecision pendingDecision,
            PlayerId? winner)
        {
            Viewer = viewer;
            Hand = hand;
            OpponentHandSizes = opponentHandSizes;
            Tables = tables;
            Vaults = vaults;
            DrawPileSize = drawPileSize;
            DiscardPileSize = discardPileSize;
            ActivePlayer = activePlayer;
            PlaysThisTurn = playsThisTurn;
            PendingDecision = pendingDecision;
            Winner = winner;
        }

        /// <summary>Total Cash Value of the cards in a player's Vault.</summary>
        public int VaultValue(PlayerId player) => Vaults[player].Sum(c => c.Definition.CashValue);

        /// <summary>The current Tax of a Star System for its owner, by the Planets they hold in it and their add-ons.</summary>
        public int Tax(PlayerId owner, StarSystemId system) => PlanetGroup.Tax(Tables[owner], system);

        /// <summary>A player's Complete Systems that count towards winning, one per Star System, in the order of their Table.</summary>
        public IReadOnlyList<PlanetGroup> CountedCompleteSystems(PlayerId player) => PlanetGroup.CountedCompleteSystems(Tables[player]);

        /// <summary>What a Tax Levy on a Star System charges for its owner, played with <paramref name="doubleTaxes"/> Double Taxes.</summary>
        public int TaxLevyAmount(PlayerId owner, StarSystemId system, int doubleTaxes) =>
            PlayTaxLevy.Amount(Tax(owner, system), doubleTaxes);
    }
}
