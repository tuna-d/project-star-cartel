using System;
using System.Collections.Generic;
using System.Linq;
using StarCartel.GameCore;

namespace StarCartel.Interaction
{
    /// <summary>
    /// The one seam between the UI and GameCore for hot-seat play: it wraps a <see cref="Game"/>, takes the intents of
    /// the player at the screen and exposes what the screen shows as a <see cref="ScreenModel"/>. Commands reach GameCore
    /// only through it. Knows nothing of Unity, timing or platforms.
    /// </summary>
    /// <remarks>
    /// So far the screen follows the player a decision waits on, without a Handoff Screen, and only ending the turn is
    /// supported; card play, decision panels and the Handoff Screen build on this.
    /// </remarks>
    public sealed class HotSeatSession
    {
        private static readonly GameEvent[] NoEvents = new GameEvent[0];
        private static readonly int[] NoCards = new int[0];

        private readonly Game _game;
        private readonly IReadOnlyList<string> _names;
        private IReadOnlyList<GameEvent> _eventsToPlay;
        private string _rejection;

        public ScreenModel Screen { get; private set; }

        private HotSeatSession(Game game, IReadOnlyList<string> playerNames, bool playOpeningEvents)
        {
            _game = game;
            _names = playerNames ?? Enumerable.Range(1, game.PlayerCount).Select(n => $"Player {n}").ToArray();
            if (_names.Count != game.PlayerCount)
                throw new ArgumentException($"Expected {game.PlayerCount} player names, got {_names.Count}.", nameof(playerNames));
            _eventsToPlay = playOpeningEvents ? game.InitialEventsFor(Viewer) : NoEvents;
            Refresh();
        }

        /// <summary>A new game of <paramref name="playerCount"/> players with the deck shuffled by <paramref name="seed"/>; the deal plays first.</summary>
        /// <param name="playerNames">One name per seat, or null for "Player 1", "Player 2"…</param>
        public static HotSeatSession Start(int playerCount, ulong seed, IReadOnlyList<string> playerNames = null) =>
            new HotSeatSession(Game.Create(playerCount, seed), playerNames, true);

        /// <summary>A game set up by <paramref name="scenario"/>, opening on the situation its script leads to.</summary>
        public static HotSeatSession Start(Scenario scenario, IReadOnlyList<string> playerNames = null) =>
            new HotSeatSession(scenario.CreateGame(), playerNames, false);

        /// <summary>The player at the screen: the one a decision waits on, or the winner once the game is over.</summary>
        private PlayerId Viewer => _game.Winner ?? _game.PendingDecision?.Player ?? _game.ActivePlayer;

        /// <summary>The player at the screen ends their turn. Ignored unless <see cref="ScreenModel.CanEndTurn"/>.</summary>
        public void EndTurn()
        {
            if (Screen.CanEndTurn) Submit(new EndTurn(Screen.Viewer));
        }

        /// <summary>The screen finished playing <see cref="ScreenModel.EventsToPlay"/>, which unlocks input.</summary>
        public void PlaybackFinished()
        {
            _eventsToPlay = NoEvents;
            Refresh();
        }

        private void Submit(Command command)
        {
            var result = _game.Execute(command);
            _rejection = result.RejectionReason;
            if (result.Accepted) _eventsToPlay = result.EventsFor(Viewer);
            Refresh();
        }

        private void Refresh()
        {
            var viewer = Viewer;
            var view = _game.ViewFor(viewer);
            var inputLocked = _eventsToPlay.Count > 0;
            // Only the player a decision waits on has moves, and the screen always shows that player for now.
            var moves = inputLocked ? null : _game.LegalMoves();

            var selectable = moves == null
                ? NoCards
                : view.Hand.Where(c => moves.PlaysOf(c).Count > 0).Select(c => c.InstanceId).ToArray();
            var canEndTurn = moves != null && moves.Commands.OfType<EndTurn>().Any();

            Screen = new ScreenModel(viewer, view, _names, selectable, NoCards, canEndTurn,
                Prompts.For(view, _names), PanelFor(view.PendingDecision), _eventsToPlay, false, inputLocked, _rejection);
        }

        private static DecisionPanel PanelFor(PendingDecision decision)
        {
            switch (decision)
            {
                case DiscardDecision _: return DecisionPanel.Discard;
                case PaymentDecision _: return DecisionPanel.Payment;
                case ShieldDecision _: return DecisionPanel.Shields;
                case PlacementDecision _: return DecisionPanel.Placement;
                default: return DecisionPanel.None;
            }
        }
    }
}
