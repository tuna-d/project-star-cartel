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

    /// <summary>How fast the screen plays <see cref="ScreenModel.EventsToPlay"/>.</summary>
    public enum PlaybackSpeed
    {
        Normal,
        Fast,

        /// <summary>Straight to the end: the screen shows the outcome at once.</summary>
        Skip,
    }

    /// <summary>
    /// Everything the screen shows at one moment, produced by the <see cref="HotSeatSession"/>. The Unity layer only
    /// draws it and plays <see cref="EventsToPlay"/>; it decides nothing. A snapshot: later intents do not change it.
    /// </summary>
    public sealed class ScreenModel
    {
        /// <summary>The player at the screen, whose Player View is shown; while the Handoff Screen is shown, the player it waits for.</summary>
        public PlayerId Viewer { get; }

        /// <summary>The <see cref="Viewer"/>'s Player View; null while the Handoff Screen hides the game.</summary>
        public PlayerView View { get; }

        /// <summary>Every player's name, in seat order.</summary>
        public IReadOnlyList<string> PlayerNames { get; }

        /// <summary>
        /// Instance ids of the cards the viewer may click now: on their turn, cards in hand with a legal play and
        /// Wildcard Planets on their Table that can move; during a discard, every card in hand.
        /// </summary>
        public IReadOnlyCollection<int> SelectableCards { get; }

        /// <summary>The card being played or moved: the one whose play menu is open, or whose target is being chosen. Null otherwise.</summary>
        public int? SelectedCard { get; }

        /// <summary>The play menu of <see cref="SelectedCard"/>, one label per way to play it; empty while no menu is open.</summary>
        public IReadOnlyList<string> PlayOptions { get; }

        /// <summary>The Star Systems to choose from for the play being made; empty unless one is being chosen.</summary>
        public IReadOnlyCollection<StarSystemId> SelectableSystems { get; }

        /// <summary>The play waiting to be confirmed, such as "Place in Draco"; null unless one is.</summary>
        public string Confirmation { get; }

        /// <summary>What the open decision panel asks for, with the progress so far, such as "Choose 2 cards to discard (1 of 2)"; null without a panel.</summary>
        public string PanelText { get; }

        /// <summary>Instance ids of the cards chosen in the open decision panel (the cards to discard), in the order chosen.</summary>
        public IReadOnlyList<int> ChosenCards { get; }

        /// <summary>Instance ids of the cards to highlight as the valid targets of a play being chosen.</summary>
        public IReadOnlyCollection<int> HighlightedCards { get; }

        /// <summary>Whether the "End turn" button is enabled.</summary>
        public bool CanEndTurn { get; }

        /// <summary>Whether the confirm button is enabled: for the <see cref="Confirmation"/>, or "Discard" once the right number of cards is chosen.</summary>
        public bool CanConfirm { get; }

        /// <summary>Whether a play is in progress that the cancel button, or Escape, abandons.</summary>
        public bool CanCancel { get; }

        /// <summary>What the player a decision waits on is asked to do, in English.</summary>
        public string Prompt { get; }

        public DecisionPanel Panel { get; }

        /// <summary>
        /// Events to play in order, as the <see cref="Viewer"/> may see them; empty once played. <see cref="View"/>
        /// already shows their outcome. The screen reports when it has played them all.
        /// </summary>
        public IReadOnlyList<GameEvent> EventsToPlay { get; }

        /// <summary>How fast to play <see cref="EventsToPlay"/>; the player may speed it up while they play.</summary>
        public PlaybackSpeed Playback { get; }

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
            int? selectedCard,
            IReadOnlyList<string> playOptions,
            IReadOnlyCollection<StarSystemId> selectableSystems,
            string confirmation,
            IReadOnlyList<int> chosenCards,
            IReadOnlyCollection<int> highlightedCards,
            bool canEndTurn,
            bool canConfirm,
            bool canCancel,
            string prompt,
            DecisionPanel panel,
            string panelText,
            IReadOnlyList<GameEvent> eventsToPlay,
            PlaybackSpeed playback,
            bool showsHandoffScreen,
            bool inputLocked,
            string rejection)
        {
            Viewer = viewer;
            View = view;
            PlayerNames = playerNames;
            SelectableCards = selectableCards;
            SelectedCard = selectedCard;
            PlayOptions = playOptions;
            SelectableSystems = selectableSystems;
            Confirmation = confirmation;
            ChosenCards = chosenCards;
            HighlightedCards = highlightedCards;
            CanEndTurn = canEndTurn;
            CanConfirm = canConfirm;
            CanCancel = canCancel;
            Prompt = prompt;
            Panel = panel;
            PanelText = panelText;
            EventsToPlay = eventsToPlay;
            Playback = playback;
            ShowsHandoffScreen = showsHandoffScreen;
            InputLocked = inputLocked;
            Rejection = rejection;
        }

        public string NameOf(PlayerId player) => PlayerNames[player.Index];
    }
}
