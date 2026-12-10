using System.Collections.Generic;
using System.Linq;
using StarCartel.GameCore;

namespace StarCartel.Interaction
{
    /// <summary>
    /// The Turn Recap, "SINCE YOUR TURN": opponent moves and reshuffles since the viewer's previous turn, as the screen model carries
    /// it when a Human Player's turn starts. Up to <see cref="MaxLines"/> lines, prioritizing moves against the viewer,
    /// saving Warp Jumps for spare slots, and showing the selected entries in order, followed by the
    /// number of entries that did not fit (<see cref="MoreCount"/>).
    /// </summary>
    public sealed class TurnRecap
    {
        /// <summary>The panel's title.</summary>
        public const string Title = "SINCE YOUR TURN";

        /// <summary>The most lines the panel shows; further entries are only counted.</summary>
        public const int MaxLines = 5;

        /// <summary>The words that end a panel with moves left over, after "+N more · ": they open the Move Log.</summary>
        public const string ViewInLogLabel = "VIEW IN LOG";

        /// <summary>The lines, oldest first: "Vex · Bounty → you · you paid 3◆".</summary>
        public IReadOnlyList<string> Lines { get; }

        /// <summary>The player avatar for each line, if the line has an actor.</summary>
        public IReadOnlyList<PlayerId?> Players { get; }

        /// <summary>How many entries did not fit in <see cref="Lines"/>.</summary>
        public int MoreCount { get; }

        /// <summary>"+2 more · VIEW IN LOG", or null when every entry has a line.</summary>
        public string MoreText => MoreCount == 0 ? null : $"+{MoreCount} more · {ViewInLogLabel}";

        private TurnRecap(IReadOnlyList<string> lines, IReadOnlyList<PlayerId?> players, int moreCount)
        {
            Lines = lines;
            Players = players;
            MoreCount = moreCount;
        }

        /// <summary>
        /// The recap of <paramref name="moves"/> since <paramref name="viewer"/>'s previous turn, in event order.
        /// The viewer's own moves are left out. Null when there are no entries to show.
        /// </summary>
        public static TurnRecap Of(IEnumerable<PhrasedMove> moves, PlayerId viewer)
        {
            var entries = moves.Where(move => move.Player != viewer).ToArray();
            if (entries.Length == 0) return null;
            var shown = entries.Select((move, index) => (move, index))
                .OrderByDescending(entry => MovePhrasing.IsAgainst(entry.move, viewer))
                .ThenBy(entry => entry.move.Events.FirstOrDefault() is ActionPlayed action &&
                    action.Card.Definition.ActionType == ActionType.WarpJump)
                .Take(MaxLines)
                .OrderBy(entry => entry.index)
                .Select(entry => entry.move)
                .ToArray();
            return new TurnRecap(shown.Select(m => m.RecapLine).ToArray(), shown.Select(m => m.Player).ToArray(),
                entries.Length - shown.Length);
        }
    }
}
