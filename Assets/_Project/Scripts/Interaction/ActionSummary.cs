using System.Collections.Generic;
using StarCartel.GameCore;

namespace StarCartel.Interaction
{
    /// <summary>
    /// What an action against the viewer did, for the side card under the LOG pill: who did it, one line saying what
    /// it cost or took, the cards that changed hands, and the Move Log entry it comes from.
    /// </summary>
    public sealed class ActionSummary
    {
        /// <summary>The event that resolved the action; the screen offers the summary when it has played.</summary>
        public GameEvent Event { get; }

        /// <summary>The player who acted against the viewer: the avatar on the card.</summary>
        public PlayerId Actor { get; }

        /// <summary>The one-line summary, Crystal amounts written as <see cref="Crystals.Format"/> does.</summary>
        public string Text { get; }

        /// <summary>The cards that changed hands, shown as thumbnails; empty when none did.</summary>
        public IReadOnlyList<Card> Cards { get; }

        /// <summary>The index of the entry of the viewer's Move Log that VIEW IN LOG opens the log at.</summary>
        public int LogIndex { get; }

        public ActionSummary(GameEvent gameEvent, PlayerId actor, string text, IReadOnlyList<Card> cards, int logIndex)
        {
            Event = gameEvent;
            Actor = actor;
            Text = text;
            Cards = cards;
            LogIndex = logIndex;
        }
    }
}
