using System.Collections.Generic;
using System.Linq;
using StarCartel.GameCore;

namespace StarCartel.Interaction
{
    /// <summary>
    /// The Turn Recap, "SINCE YOUR TURN": what the opponents did since the viewer's previous turn, as the screen model carries
    /// it when a Human Player's turn starts. Up to <see cref="MaxLines"/> lines, oldest first, every opponent move including
    /// those against the viewer, each phrased by <see cref="MovePhrasing"/> (so it shows only what the viewer may see), and the
    /// number of moves that did not fit (<see cref="MoreCount"/>).
    /// </summary>
    public sealed class TurnRecap
    {
        /// <summary>The panel's title.</summary>
        public const string Title = "SINCE YOUR TURN";

        /// <summary>The most lines the panel shows; further moves are only counted.</summary>
        public const int MaxLines = 5;

        /// <summary>The words that end a panel with moves left over, after "+N more · ": they open the Move Log.</summary>
        public const string ViewInLogLabel = "VIEW IN LOG";

        /// <summary>The lines, oldest first: "Vex · Bounty → you · you paid 3◆".</summary>
        public IReadOnlyList<string> Lines { get; }

        /// <summary>The player who made the move of each of <see cref="Lines"/>, for their avatar.</summary>
        public IReadOnlyList<PlayerId> Players { get; }

        /// <summary>How many moves came after the last of <see cref="Lines"/>.</summary>
        public int MoreCount { get; }

        /// <summary>"+2 more · VIEW IN LOG", or null when every move has a line.</summary>
        public string MoreText => MoreCount == 0 ? null : $"+{MoreCount} more · {ViewInLogLabel}";

        private TurnRecap(IReadOnlyList<string> lines, IReadOnlyList<PlayerId> players, int moreCount)
        {
            Lines = lines;
            Players = players;
            MoreCount = moreCount;
        }

        /// <summary>
        /// The recap of <paramref name="moves"/>, the moves among the events since <paramref name="viewer"/>'s previous turn, in
        /// the order they were made; the viewer's own moves are left out. Null when no opponent moved.
        /// </summary>
        public static TurnRecap Of(IEnumerable<PhrasedMove> moves, PlayerId viewer)
        {
            var theirs = moves.Where(move => move.Player != viewer).ToArray();
            if (theirs.Length == 0) return null;
            var shown = theirs.Take(MaxLines).ToArray();
            return new TurnRecap(shown.Select(m => m.RecapLine).ToArray(), shown.Select(m => m.Player).ToArray(),
                theirs.Length - shown.Length);
        }
    }
}
