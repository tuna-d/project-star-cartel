namespace StarCartel.GameCore
{
    /// <summary>Input the game is waiting for. While one is pending, only the deciding player's answer is accepted.</summary>
    public abstract class PendingDecision
    {
        /// <summary>The player who must answer.</summary>
        public PlayerId Player { get; }

        protected PendingDecision(PlayerId player) => Player = player;
    }

    /// <summary>The active player holds more than <see cref="CoreInfo.MaxHandSizeAtTurnEnd"/> cards at the end of their turn and must discard <see cref="Count"/> of them.</summary>
    public sealed class DiscardDecision : PendingDecision
    {
        public int Count { get; }

        public DiscardDecision(PlayerId player, int count) : base(player) => Count = count;

        public override string ToString() => $"Discard({Player},{Count})";
    }
}
