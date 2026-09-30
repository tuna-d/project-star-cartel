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
    /// The screen shows the Player View of the player at the screen only. Whenever the player a decision waits on is
    /// someone else, the Handoff Screen hides the game until that player confirms they are at the screen; what happened
    /// meanwhile then plays for them, as they may see it. With open hands (a developer setting) nothing is hidden and
    /// the screen follows the player a decision waits on. Once the game is won nothing is hidden either.
    /// <para>
    /// On their turn a player plays cards into their Vault and onto their Table and moves Wildcard Planets; at its end
    /// they discard down to the hand limit. A card is played by selecting it, choosing a play from its menu and, when
    /// the play needs a Star System, choosing one and confirming. The events of each accepted command join a queue the
    /// screen plays, as the viewer may see them; every intent but speeding playback up is ignored until the screen
    /// reports it has played them all. Action plays and the other decision panels build on this.
    /// </para>
    /// </remarks>
    public sealed class HotSeatSession
    {
        private static readonly GameEvent[] NoEvents = new GameEvent[0];
        private static readonly int[] NoCards = new int[0];
        private static readonly string[] NoOptions = new string[0];
        private static readonly StarSystemId[] NoSystems = new StarSystemId[0];
        private static readonly Target[] NoTargets = new Target[0];
        private static readonly PlayOption[] NoPlayOptions = new PlayOption[0];

        private readonly Game _game;
        private readonly IReadOnlyList<string> _names;
        private readonly bool _openHands;

        /// <summary>The player who last confirmed the Handoff Screen, or null before anyone has.</summary>
        private PlayerId? _atScreen;

        /// <summary>The events of what happened since the Handoff Screen appeared, to play for the next player once they confirm.</summary>
        private readonly List<GameEvent> _hiddenEvents = new List<GameEvent>();

        /// <summary>The queue of events the screen is still to play, as the viewer may see them; input is locked until it is empty.</summary>
        private IReadOnlyList<GameEvent> _eventsToPlay;
        private PlaybackSpeed _playback;
        private string _rejection;

        /// <summary>The moves of the player at the screen, or null while input is locked.</summary>
        private LegalMoves _moves;

        // The play in progress: a card is selected, then its menu is open, a Star System is being chosen or the play
        // waits to be confirmed.
        private Step _step;
        private int? _selectedCard;
        private IReadOnlyList<PlayOption> _options = NoPlayOptions;
        private IReadOnlyList<Target> _targets = NoTargets;
        private Target _toConfirm;

        /// <summary>The cards chosen in the discard panel, in the order chosen.</summary>
        private readonly List<int> _chosen = new List<int>();

        public ScreenModel Screen { get; private set; }

        private HotSeatSession(Game game, IReadOnlyList<string> playerNames, bool openHands, bool playOpeningEvents)
        {
            _game = game;
            _names = playerNames ?? Enumerable.Range(1, game.PlayerCount).Select(n => $"Player {n}").ToArray();
            if (_names.Count != game.PlayerCount)
                throw new ArgumentException($"Expected {game.PlayerCount} player names, got {_names.Count}.", nameof(playerNames));
            _openHands = openHands;
            _eventsToPlay = NoEvents;
            if (playOpeningEvents) Show(game.InitialEvents);
            Refresh();
        }

        /// <summary>A new game of <paramref name="playerCount"/> players with the deck shuffled by <paramref name="seed"/>; the deal plays first.</summary>
        /// <remarks>Like every session, it opens on the Handoff Screen, as nobody is at the screen yet, unless <paramref name="openHands"/> is set.</remarks>
        /// <param name="playerNames">One name per seat, or null for "Player 1", "Player 2"…</param>
        /// <param name="openHands">Never show the Handoff Screen: a developer setting for testing alone.</param>
        public static HotSeatSession Start(int playerCount, ulong seed, IReadOnlyList<string> playerNames = null, bool openHands = false) =>
            new HotSeatSession(Game.Create(playerCount, seed), playerNames, openHands, true);

        /// <summary>A game set up by <paramref name="scenario"/>, opening on the situation its script leads to.</summary>
        public static HotSeatSession Start(Scenario scenario, IReadOnlyList<string> playerNames = null, bool openHands = false) =>
            new HotSeatSession(scenario.CreateGame(), playerNames, openHands, false);

        /// <summary>A session over <paramref name="game"/> as it is now, with nothing to play first.</summary>
        public static HotSeatSession Start(Game game, IReadOnlyList<string> playerNames = null, bool openHands = false) =>
            new HotSeatSession(game, playerNames, openHands, false);

        /// <summary>
        /// The player the screen is for: the one a decision waits on, or the winner once the game is over. While the
        /// Handoff Screen is shown, the one it waits for.
        /// </summary>
        private PlayerId Viewer => _game.Winner ?? _game.PendingDecision?.Player ?? _game.ActivePlayer;

        /// <summary>Whether the Handoff Screen hides the game, because the player a decision waits on is not the one at the screen.</summary>
        private bool Hidden => !_openHands && _game.Winner == null && _atScreen != Viewer;

        /// <summary>The player clicks one of <see cref="ScreenModel.SelectableCards"/>: it is chosen or unchosen during a discard, and selected otherwise.</summary>
        public void ClickCard(int cardId)
        {
            if (_moves?.Discard != null) ToggleCard(cardId);
            else SelectCard(cardId);
        }

        /// <summary>
        /// The player clicks one of <see cref="ScreenModel.SelectableCards"/> on their turn: a card in hand opens its
        /// play menu, a Wildcard Planet on their Table starts choosing where to move it. Another card may be selected
        /// while a menu is open; otherwise ignored.
        /// </summary>
        public void SelectCard(int cardId)
        {
            if (ChoosingTarget) return;
            if (Screen.Panel != DecisionPanel.None || !Screen.SelectableCards.Contains(cardId)) return;

            ClearPlay();
            _selectedCard = cardId;
            var inHand = Screen.View.Hand.FirstOrDefault(c => c.InstanceId == cardId);
            if (inHand != null)
            {
                _options = OptionsFor(inHand);
                _step = Step.Menu;
            }
            else
            {
                ChooseTarget(MovesOf(cardId).Select(m => Target.Of(m.System, m, "Move to")).ToArray());
            }
            Refresh();
        }

        /// <summary>The player chooses entry <paramref name="index"/> of <see cref="ScreenModel.PlayOptions"/>. Ignored without an open menu.</summary>
        public void ChoosePlay(int index)
        {
            if (_step != Step.Menu || index < 0 || index >= _options.Count) return;

            var option = _options[index];
            if (option.Command != null)
            {
                Submit(option.Command);
                return;
            }
            ChooseTarget(option.Targets);
            Refresh();
        }

        /// <summary>The player picks one of <see cref="ScreenModel.SelectableSystems"/> for the play being made. Ignored otherwise.</summary>
        public void SelectSystem(StarSystemId system)
        {
            if (_step != Step.ChoosingSystem) return;
            var target = _targets.FirstOrDefault(t => t.System == system);
            if (target == null) return;

            _toConfirm = target;
            _step = Step.Confirming;
            Refresh();
        }

        /// <summary>The player confirms the play waiting for it, or the discard once the right cards are chosen. Ignored unless <see cref="ScreenModel.CanConfirm"/>.</summary>
        public void Confirm()
        {
            if (!Screen.CanConfirm) return;
            if (_step == Step.Confirming) Submit(_toConfirm.Command);
            else Submit(new DiscardCards(Screen.Viewer, _chosen.ToArray()));
        }

        /// <summary>The player abandons the play in progress; nothing is played. Ignored unless <see cref="ScreenModel.CanCancel"/>.</summary>
        public void Cancel()
        {
            if (!Screen.CanCancel) return;
            ClearPlay();
            Refresh();
        }

        /// <summary>The player chooses or unchooses a card in hand to discard. Ignored unless a discard is open.</summary>
        public void ToggleCard(int cardId)
        {
            if (_moves?.Discard == null || _moves.Discard.Cards.All(c => c.InstanceId != cardId)) return;
            if (!_chosen.Remove(cardId)) _chosen.Add(cardId);
            Refresh();
        }

        /// <summary>The player at the screen ends their turn, abandoning any play in progress. Ignored unless <see cref="ScreenModel.CanEndTurn"/>.</summary>
        public void EndTurn()
        {
            if (Screen.CanEndTurn) Submit(new EndTurn(Screen.Viewer));
        }

        /// <summary>
        /// The player the Handoff Screen names confirms they are at the screen: their Player View is shown and what
        /// happened while the game was hidden plays for them. Ignored unless <see cref="ScreenModel.ShowsHandoffScreen"/>.
        /// </summary>
        public void ConfirmHandoff()
        {
            if (!Screen.ShowsHandoffScreen) return;
            _atScreen = Viewer;
            Enqueue(SeenByViewer(_hiddenEvents));
            _hiddenEvents.Clear();
            Refresh();
        }

        /// <summary>The screen finished playing <see cref="ScreenModel.EventsToPlay"/>, which unlocks input. Ignored when nothing plays.</summary>
        public void PlaybackFinished()
        {
            if (_eventsToPlay.Count == 0) return;
            _eventsToPlay = NoEvents;
            Refresh();
        }

        /// <summary>
        /// The player asks for the events playing to go faster: at <see cref="PlaybackSpeed.Fast"/> first, then skipped
        /// to the end. The screen still reports when it has finished. Ignored when nothing plays.
        /// </summary>
        public void SpeedUpPlayback()
        {
            if (_eventsToPlay.Count == 0 || _playback == PlaybackSpeed.Skip) return;
            _playback = _playback == PlaybackSpeed.Normal ? PlaybackSpeed.Fast : PlaybackSpeed.Skip;
            Refresh();
        }

        private void Submit(Command command)
        {
            ClearPlay();
            var result = _game.Execute(command);
            _rejection = result.RejectionReason;
            if (result.Accepted)
            {
                _chosen.Clear();
                Show(result.Events);
            }
            Refresh();
        }

        /// <summary>
        /// Hands <paramref name="events"/> to the screen to play as the viewer may see them or, while the Handoff Screen
        /// hides the game, keeps them for the next player.
        /// </summary>
        private void Show(IReadOnlyList<GameEvent> events)
        {
            if (Hidden) _hiddenEvents.AddRange(events);
            else Enqueue(SeenByViewer(events));
        }

        private IReadOnlyList<GameEvent> SeenByViewer(IEnumerable<GameEvent> events) => events.Select(e => e.SeenBy(Viewer)).ToArray();

        /// <summary>
        /// Adds <paramref name="events"/> to the queue to play; a queue that starts anew plays at normal speed. Every
        /// intent is ignored while events play and nothing plays while the game is hidden, so for now the queue is
        /// always empty here.
        /// </summary>
        private void Enqueue(IReadOnlyList<GameEvent> events)
        {
            if (_eventsToPlay.Count == 0) _playback = PlaybackSpeed.Normal;
            _eventsToPlay = _eventsToPlay.Concat(events).ToArray();
        }

        /// <summary>
        /// The menu of a card in hand, from its legal plays: into the Vault, and into each Star System it fits. A Rogue
        /// Planet fits every Star System, so it offers one entry that goes on to choosing the system. Action plays come later.
        /// </summary>
        private IReadOnlyList<PlayOption> OptionsFor(Card card)
        {
            var plays = _moves.PlaysOf(card);
            var options = plays.OfType<PlayToVault>()
                .Select(p => new PlayOption($"Put in Vault ({Crystals.Format(card.Definition.CashValue)})", p))
                .ToList();

            var placements = plays.OfType<PlacePlanet>().Select(p => Target.Of(p.System, p, "Place in")).ToList();
            if (card.Definition.Kind == CardKind.RoguePlanet)
            {
                if (placements.Count > 0) options.Add(new PlayOption("Place in a Star System", placements));
            }
            else
            {
                // In the order the Star Systems are printed on the card.
                var printed = card.Definition.Systems.ToList();
                options.AddRange(placements.OrderBy(t => printed.IndexOf(t.System))
                    .Select(t => new PlayOption(t.Label, t.Command)));
            }
            return options;
        }

        /// <summary>Whether the play in progress is past its menu: a Star System is being chosen or the play waits to be confirmed.</summary>
        private bool ChoosingTarget => _step == Step.ChoosingSystem || _step == Step.Confirming;

        private IEnumerable<MovePlanet> MovesOf(int cardId) => _moves.Commands.OfType<MovePlanet>().Where(m => m.CardId == cardId);

        /// <summary>Goes on to choosing among <paramref name="targets"/>, or straight to confirming when there is only one.</summary>
        private void ChooseTarget(IReadOnlyList<Target> targets)
        {
            _options = NoPlayOptions;
            _targets = targets;
            _step = Step.ChoosingSystem;
            if (targets.Count == 1)
            {
                _toConfirm = targets[0];
                _step = Step.Confirming;
            }
        }

        private void ClearPlay()
        {
            _step = Step.Idle;
            _selectedCard = null;
            _options = NoPlayOptions;
            _targets = NoTargets;
            _toConfirm = null;
        }

        private void Refresh()
        {
            var viewer = Viewer;
            var hidden = Hidden;
            var view = hidden ? null : _game.ViewFor(viewer);
            var inputLocked = _eventsToPlay.Count > 0;
            // Only the player a decision waits on has moves, and only they see the game.
            _moves = inputLocked || hidden ? null : _game.LegalMoves();

            var discard = _moves?.Discard;
            var canEndTurn = _moves != null && _moves.Commands.OfType<EndTurn>().Any();
            var canConfirm = _step == Step.Confirming || (discard != null && _chosen.Count == discard.Count);

            Screen = new ScreenModel(viewer, view, _names,
                SelectableCards(view),
                _selectedCard,
                _step == Step.Menu ? _options.Select(o => o.Label).ToArray() : NoOptions,
                _step == Step.ChoosingSystem ? _targets.Select(t => t.System).ToArray() : NoSystems,
                _step == Step.Confirming ? _toConfirm.Label : null,
                _chosen.ToArray(),
                NoCards,
                canEndTurn,
                canConfirm,
                _step != Step.Idle,
                hidden ? $"Pass the screen to {_names[viewer.Index]}." : Prompt(view),
                hidden ? DecisionPanel.None : PanelFor(view.PendingDecision),
                discard != null ? $"Choose {discard.Count} cards to discard ({_chosen.Count} of {discard.Count})" : null,
                _eventsToPlay, _playback, hidden, inputLocked, _rejection);
        }

        private IReadOnlyCollection<int> SelectableCards(PlayerView view)
        {
            if (_moves == null || ChoosingTarget) return NoCards;
            if (_moves.Discard != null) return _moves.Discard.Cards.Select(c => c.InstanceId).ToArray();

            var inHand = view.Hand.Where(c => OptionsFor(c).Count > 0).Select(c => c.InstanceId);
            var onTable = _moves.Commands.OfType<MovePlanet>().Select(m => m.CardId).Distinct();
            return inHand.Concat(onTable).ToArray();
        }

        private string Prompt(PlayerView view)
        {
            var name = _names[Viewer.Index];
            switch (_step)
            {
                case Step.Menu: return $"{name}: choose how to play the card, or cancel.";
                case Step.ChoosingSystem: return $"{name}: choose a Star System, or cancel.";
                case Step.Confirming: return $"{name}: {_toConfirm.Label}? Confirm or cancel.";
            }
            return Prompts.For(view, _names);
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

        private enum Step
        {
            Idle,
            Menu,
            ChoosingSystem,
            Confirming,
        }

        /// <summary>One entry of a play menu: a command to submit as it is, or the Star Systems still to choose from.</summary>
        private sealed class PlayOption
        {
            public string Label { get; }
            public Command Command { get; }
            public IReadOnlyList<Target> Targets { get; }

            public PlayOption(string label, Command command)
            {
                Label = label;
                Command = command;
            }

            public PlayOption(string label, IReadOnlyList<Target> targets)
            {
                Label = label;
                Targets = targets;
            }
        }

        /// <summary>A Star System to choose, with the command it leads to and how that play reads to confirm.</summary>
        private sealed class Target
        {
            public StarSystemId System { get; }
            public Command Command { get; }
            public string Label { get; }

            private Target(StarSystemId system, Command command, string label)
            {
                System = system;
                Command = command;
                Label = label;
            }

            /// <summary>A target read as <paramref name="verb"/> and the Star System's name, such as "Place in Draco".</summary>
            public static Target Of(StarSystemId system, Command command, string verb) =>
                new Target(system, command, $"{verb} {StarSystems.Get(system).Name}");
        }
    }
}
