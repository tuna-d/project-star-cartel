using System.Collections.Generic;

namespace StarCartel.GameCore
{
    /// <summary>Outcome of <see cref="Game.Execute"/>: the events of an accepted command, or the reason for a rejection.</summary>
    public sealed class GameResult
    {
        private static readonly GameEvent[] NoEvents = new GameEvent[0];

        public bool Accepted { get; }
        public string RejectionReason { get; }
        public IReadOnlyList<GameEvent> Events { get; }

        private GameResult(bool accepted, string rejectionReason, IReadOnlyList<GameEvent> events)
        {
            Accepted = accepted;
            RejectionReason = rejectionReason;
            Events = events;
        }

        public static GameResult Accept(IReadOnlyList<GameEvent> events) => new GameResult(true, null, events);

        public static GameResult Reject(string reason) => new GameResult(false, reason, NoEvents);
    }
}
