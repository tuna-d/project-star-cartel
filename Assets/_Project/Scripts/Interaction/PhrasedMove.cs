using System.Collections.Generic;
using StarCartel.GameCore;

namespace StarCartel.Interaction
{
    /// <summary>
    /// One move of a player (a card played, with everything that came of it: the target's answer, the payments, the
    /// Planets that changed hands) phrased for the viewer by <see cref="MovePhrasing"/>.
    /// </summary>
    public sealed class PhrasedMove
    {
        /// <summary>The player who made the move.</summary>
        public PlayerId Player { get; }

        /// <summary>The events of the move as the viewer may see them, the one that opened it first.</summary>
        public IReadOnlyList<GameEvent> Events { get; }

        /// <summary>
        /// The Last Move Tag form, in capitals: "BOUNTY → YOU", "PLANET · ORION", "VAULT +3◆". Crystal amounts are written as
        /// <see cref="Crystals.Format(int)"/> does, so the text is for a TMP label.
        /// </summary>
        public string Tag { get; }

        /// <summary>
        /// The Turn Recap line: player · card → target · result ("Vex · Bounty → you · you paid 3◆"), or for a move without a
        /// target player · what they did ("Nyra · placed Orion"). The payments of the move are on it.
        /// </summary>
        public string RecapLine { get; }

        public PhrasedMove(PlayerId player, IReadOnlyList<GameEvent> events, string tag, string recapLine)
        {
            Player = player;
            Events = events;
            Tag = tag;
            RecapLine = recapLine;
        }
    }
}
