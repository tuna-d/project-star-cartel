using System.Collections.Generic;
using System.Linq;

namespace StarCartel.GameCore
{
    /// <summary>
    /// What one player may see: their own hand, but only the sizes of the other hands and of the draw pile. Every
    /// player's table (add-ons and Unassigned Rogue Planets included) and Vault, the discard pile's cards (it is face up), the turn, the pending
    /// decision and what is still to be resolved after it are public. Hidden cards are the only thing it leaves out, so
    /// a possible game can be built from it alone (see <see cref="Game.Determinize"/>).
    /// A snapshot: later commands do not change it.
    /// </summary>
    public sealed class PlayerView
    {
        public PlayerId Viewer { get; }
        public IReadOnlyList<Card> Hand { get; }
        public IReadOnlyDictionary<PlayerId, int> OpponentHandSizes { get; }
        public IReadOnlyDictionary<PlayerId, IReadOnlyList<PlanetGroup>> Tables { get; }

        /// <summary>Each player's Unassigned Rogue Planets, outside every Planet Group of their table (ADR-0004).</summary>
        public IReadOnlyDictionary<PlayerId, IReadOnlyList<Card>> UnassignedRoguePlanets { get; }

        public IReadOnlyDictionary<PlayerId, IReadOnlyList<Card>> Vaults { get; }
        public int DrawPileSize { get; }

        /// <summary>The discard pile's cards in the order they were discarded, the top card last.</summary>
        public IReadOnlyList<Card> DiscardPile { get; }

        public int DiscardPileSize => DiscardPile.Count;
        public PlayerId ActivePlayer { get; }

        /// <summary>
        /// Plays the active player has used this turn, out of <see cref="CoreInfo.MaxPlaysPerTurn"/>: cards played from
        /// the hand and Wildcard Planets moved.
        /// </summary>
        public int PlaysThisTurn { get; }

        /// <summary>The player whose turn comes after the <see cref="ActivePlayer"/>'s; null once the game is over.</summary>
        public PlayerId? NextPlayer => Outcome != null ? (PlayerId?)null : new PlayerId((ActivePlayer.Index + 1) % Tables.Count);

        /// <summary>Plays the active player has left this turn.</summary>
        public int PlaysLeft => CoreInfo.MaxPlaysPerTurn - PlaysThisTurn;

        public PendingDecision PendingDecision { get; }

        /// <summary>
        /// The actions still to be put to their targets after the pending decision, in order: the rest of the targets of a
        /// Galactic Gala or a Regional Tax Levy.
        /// </summary>
        public IReadOnlyList<TargetedAction> ActionsToResolve { get; }

        /// <summary>
        /// The Planets just received whose receiver is still to be asked, after the pending decision and in order, whether
        /// to place them on an Unassigned Rogue Planet (ADR-0004); each is asked only if it still qualifies by then. The
        /// rest of a payment, or the Planet Swap victim's Planet. Asked before <see cref="ActionsToResolve"/>.
        /// </summary>
        public IReadOnlyList<RoguePlanetDecision> ReceivedPlanets { get; }

        /// <summary>How the game ended and who won, or null while it is running.</summary>
        public GameOutcome Outcome { get; }

        public PlayerView(
            PlayerId viewer,
            IReadOnlyList<Card> hand,
            IReadOnlyDictionary<PlayerId, int> opponentHandSizes,
            IReadOnlyDictionary<PlayerId, IReadOnlyList<PlanetGroup>> tables,
            IReadOnlyDictionary<PlayerId, IReadOnlyList<Card>> unassignedRoguePlanets,
            IReadOnlyDictionary<PlayerId, IReadOnlyList<Card>> vaults,
            int drawPileSize,
            IReadOnlyList<Card> discardPile,
            PlayerId activePlayer,
            int playsThisTurn,
            PendingDecision pendingDecision,
            IReadOnlyList<TargetedAction> actionsToResolve,
            IReadOnlyList<RoguePlanetDecision> receivedPlanets,
            GameOutcome outcome)
        {
            Viewer = viewer;
            Hand = hand;
            OpponentHandSizes = opponentHandSizes;
            Tables = tables;
            UnassignedRoguePlanets = unassignedRoguePlanets;
            Vaults = vaults;
            DrawPileSize = drawPileSize;
            DiscardPile = discardPile;
            ActivePlayer = activePlayer;
            PlaysThisTurn = playsThisTurn;
            PendingDecision = pendingDecision;
            ActionsToResolve = actionsToResolve;
            ReceivedPlanets = receivedPlanets;
            Outcome = outcome;
        }

        /// <summary>
        /// Every card the view shows: the viewer's hand, every table (add-ons and Unassigned Rogue Planets included), every
        /// Vault and the discard pile. The rest of the deck is unseen.
        /// </summary>
        public IEnumerable<Card> ShownCards =>
            Hand
                .Concat(Tables.Values.SelectMany(groups => groups.SelectMany(g => g.Cards.Concat(g.AddOns))))
                .Concat(UnassignedRoguePlanets.Values.SelectMany(cards => cards))
                .Concat(Vaults.Values.SelectMany(vault => vault))
                .Concat(DiscardPile);

        /// <summary>Total Cash Value of the cards in a player's Vault.</summary>
        public int VaultValue(PlayerId player) => Vaults[player].Sum(c => c.Definition.CashValue);

        /// <summary>The current Tax of a Star System for its owner, by the Planets they hold in it and their add-ons.</summary>
        public int Tax(PlayerId owner, StarSystemId system) => PlanetGroup.Tax(Tables[owner], system);

        /// <summary>A player's Complete Systems that count towards winning, one per Star System, in the order of their Table.</summary>
        public IReadOnlyList<PlanetGroup> CountedCompleteSystems(PlayerId player) => PlanetGroup.CountedCompleteSystems(Tables[player]);

        /// <summary>Whether a player holds one counted Complete System fewer than it takes to win (see <see cref="CoreInfo.IsMatchPoint"/>).</summary>
        public bool IsAtMatchPoint(PlayerId player) => CoreInfo.IsMatchPoint(CountedCompleteSystems(player).Count);

        /// <summary>
        /// The indexes, in the player's Planet Groups, of those one Planet short of the Complete System that wins them the
        /// game (see <see cref="PlanetGroup.WinningGroupIndexes"/>).
        /// </summary>
        public IReadOnlyList<int> WinningGroupIndexes(PlayerId player) => PlanetGroup.WinningGroupIndexes(Tables[player]);

        /// <summary>What a Tax Levy on a Star System charges for its owner, played with <paramref name="doubleTaxes"/> Double Taxes.</summary>
        public int TaxLevyAmount(PlayerId owner, StarSystemId system, int doubleTaxes) =>
            PlayTaxLevy.Amount(Tax(owner, system), doubleTaxes);
    }
}
