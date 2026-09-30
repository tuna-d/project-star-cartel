using System.Collections.Generic;
using StarCartel.GameCore;

namespace StarCartel.Interaction
{
    /// <summary>The decision panel the screen shows over the table, if any.</summary>
    public enum DecisionPanel
    {
        None,
        Discard,
        Payment,
        Shields,
        Placement,
    }

    /// <summary>
    /// Everything the screen shows at one moment, produced by the <see cref="HotSeatSession"/>. The Unity layer only
    /// draws it and plays <see cref="EventsToPlay"/>; it decides nothing. A snapshot: later intents do not change it.
    /// </summary>
    public sealed class ScreenModel
    {
        /// <summary>The player at the screen, whose Player View is shown.</summary>
        public PlayerId Viewer { get; }

        /// <summary>The <see cref="Viewer"/>'s Player View; null while the Handoff Screen hides the game.</summary>
        public PlayerView View { get; }

        /// <summary>Every player's name, in seat order.</summary>
        public IReadOnlyList<string> PlayerNames { get; }

        /// <summary>Instance ids of the cards the viewer may click now: cards in hand with a legal play.</summary>
        public IReadOnlyCollection<int> SelectableCards { get; }

        /// <summary>Instance ids of the cards to highlight as the valid targets of a play being chosen.</summary>
        public IReadOnlyCollection<int> HighlightedCards { get; }

        /// <summary>Whether the "End turn" button is enabled.</summary>
        public bool CanEndTurn { get; }

        /// <summary>What the player a decision waits on is asked to do, in English.</summary>
        public string Prompt { get; }

        public DecisionPanel Panel { get; }

        /// <summary>Events to play in order, as the <see cref="Viewer"/> may see them; empty once played.</summary>
        public IReadOnlyList<GameEvent> EventsToPlay { get; }

        /// <summary>Whether the Handoff Screen hides the game until the next player confirms they are at the screen.</summary>
        public bool ShowsHandoffScreen { get; }

        /// <summary>Whether intents are ignored, because events are still playing.</summary>
        public bool InputLocked { get; }

        /// <summary>Why the last intent was refused by GameCore, or null. Never expected in normal play.</summary>
        public string Rejection { get; }

        public ScreenModel(
            PlayerId viewer,
            PlayerView view,
            IReadOnlyList<string> playerNames,
            IReadOnlyCollection<int> selectableCards,
            IReadOnlyCollection<int> highlightedCards,
            bool canEndTurn,
            string prompt,
            DecisionPanel panel,
            IReadOnlyList<GameEvent> eventsToPlay,
            bool showsHandoffScreen,
            bool inputLocked,
            string rejection)
        {
            Viewer = viewer;
            View = view;
            PlayerNames = playerNames;
            SelectableCards = selectableCards;
            HighlightedCards = highlightedCards;
            CanEndTurn = canEndTurn;
            Prompt = prompt;
            Panel = panel;
            EventsToPlay = eventsToPlay;
            ShowsHandoffScreen = showsHandoffScreen;
            InputLocked = inputLocked;
            Rejection = rejection;
        }

        public string NameOf(PlayerId player) => PlayerNames[player.Index];
    }
}
