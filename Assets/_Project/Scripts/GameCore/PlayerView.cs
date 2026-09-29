using System.Collections.Generic;

namespace StarCartel.GameCore
{
    /// <summary>What one player may see: their own hand, but only the sizes of the other hands.</summary>
    public sealed class PlayerView
    {
        public PlayerId Viewer { get; }
        public IReadOnlyList<Card> Hand { get; }
        public IReadOnlyDictionary<PlayerId, int> OpponentHandSizes { get; }
        public int DrawPileSize { get; }
        public int DiscardPileSize { get; }
        public PlayerId ActivePlayer { get; }
        public PendingDecision PendingDecision { get; }

        public PlayerView(
            PlayerId viewer,
            IReadOnlyList<Card> hand,
            IReadOnlyDictionary<PlayerId, int> opponentHandSizes,
            int drawPileSize,
            int discardPileSize,
            PlayerId activePlayer,
            PendingDecision pendingDecision)
        {
            Viewer = viewer;
            Hand = hand;
            OpponentHandSizes = opponentHandSizes;
            DrawPileSize = drawPileSize;
            DiscardPileSize = discardPileSize;
            ActivePlayer = activePlayer;
            PendingDecision = pendingDecision;
        }
    }
}
