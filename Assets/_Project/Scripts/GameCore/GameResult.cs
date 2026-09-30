using System.Collections.Generic;
using System.Linq;

namespace StarCartel.GameCore
{
    /// <summary>Outcome of <see cref="Game.Execute"/>: the events of an accepted command, or the reason for a rejection.</summary>
    public sealed class GameResult
    {
        private static readonly GameEvent[] NoEvents = new GameEvent[0];

        public bool Accepted { get; }
        public string RejectionReason { get; }
        public IReadOnlyList<GameEvent> Events { get; }

        /// <summary><see cref="Events"/> as <paramref name="viewer"/> may see them (see <see cref="GameEvent.SeenBy"/>).</summary>
        public IReadOnlyList<GameEvent> EventsFor(PlayerId viewer) => Events.Select(e => e.SeenBy(viewer)).ToArray();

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
