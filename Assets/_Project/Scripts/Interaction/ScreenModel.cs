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
        /// Wildcard Planets on their Table that can move; while a Tax Levy waits to be confirmed, the Double Taxes in hand
        /// that can be added to it or taken off; during a discard, every card in hand; during a payment, the cards of
        /// their Vault and Table they can pay with (not Rogue Planets).
        /// </summary>
        public IReadOnlyCollection<int> SelectableCards { get; }

        /// <summary>The card being played or moved: the one whose play menu is open, or whose target is being chosen. Null otherwise.</summary>
        public int? SelectedCard { get; }

        /// <summary>The play menu of <see cref="SelectedCard"/>, one label per way to play it; empty while no menu is open.</summary>
        public IReadOnlyList<string> PlayOptions { get; }

        /// <summary>The Star Systems to choose from for the play being made; empty unless one is being chosen.</summary>
        public IReadOnlyCollection<StarSystemId> SelectableSystems { get; }

        /// <summary>The players to choose from as the target of the play being made; empty unless one is being chosen.</summary>
        public IReadOnlyCollection<PlayerId> SelectablePlayers { get; }

        /// <summary>
        /// The play waiting to be confirmed, such as "Place in Draco", "Charge Player 2 5 Cr" or, for a Tax Levy with the
        /// amount it charges, "Charge every opponent 6 Cr (Draco Tax 3 Cr, doubled)"; null unless one is.
        /// </summary>
        public string Confirmation { get; }

        /// <summary>
        /// What the open decision panel asks for, with the progress so far, such as "Choose 2 cards to discard (1 of 2)",
        /// "Pay Player 1 5 Cr (3 Cr chosen)" or "Player 1 played Bounty on you: 5 Cr"; null without a panel.
        /// </summary>
        public string PanelText { get; }

        /// <summary>
        /// Instance ids of the cards chosen in the open decision panel (to discard or to pay with), or of the Double Taxes
        /// added to the Tax Levy waiting to be confirmed, in the order chosen.
        /// </summary>
        public IReadOnlyList<int> ChosenCards { get; }

        /// <summary>Instance ids of the cards to highlight as the valid targets of a play being chosen.</summary>
        public IReadOnlyCollection<int> HighlightedCards { get; }

        /// <summary>Whether the "End turn" button is enabled.</summary>
        public bool CanEndTurn { get; }

        /// <summary>
        /// Whether the confirm button is enabled: for the <see cref="Confirmation"/>, "Discard" once the right number of
        /// cards is chosen, or "Pay" once the chosen cards are a payment GameCore accepts.
        /// </summary>
        public bool CanConfirm { get; }

        /// <summary>Whether the "Accept" button is enabled: the viewer is the target of an action and may let it take effect.</summary>
        public bool CanAcceptAction { get; }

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
            IReadOnlyCollection<PlayerId> selectablePlayers,
            string confirmation,
            IReadOnlyList<int> chosenCards,
            IReadOnlyCollection<int> highlightedCards,
            bool canEndTurn,
            bool canConfirm,
            bool canAcceptAction,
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
            SelectablePlayers = selectablePlayers;
            Confirmation = confirmation;
            ChosenCards = chosenCards;
            HighlightedCards = highlightedCards;
            CanEndTurn = canEndTurn;
            CanConfirm = canConfirm;
            CanAcceptAction = canAcceptAction;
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
