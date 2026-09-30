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
    /// the screen follows the player a decision waits on. Once the game is won nothing is hidden either. A player taking
    /// the screen sees what happened this turn since they last had it: the next player sees how the last turn ended, the
    /// active player getting the screen back sees every answer to their action.
    /// <para>
    /// On their turn a player plays cards into their Vault, onto their Table or as actions and moves Wildcard Planets;
    /// at its end they discard down to the hand limit. A card is played by selecting it, choosing a play from its menu
    /// and, when the play needs a Star System or a player, choosing one and confirming. A Tax Levy chooses the Star
    /// System, then the player for a Universal one, and while it waits to be confirmed the Double Taxes in hand can be
    /// added to it, the amount shown growing with each. The target of an action accepts it, and a payer chooses the
    /// cards to pay with. The events of each accepted command join a queue the screen plays,
    /// as the viewer may see them; every intent but speeding playback up is ignored until the screen reports it has
    /// played them all. The other actions and decision panels build on this.
    /// </para>
    /// </remarks>
    public sealed class HotSeatSession
    {
        private static readonly GameEvent[] NoEvents = new GameEvent[0];
        private static readonly int[] NoCards = new int[0];
        private static readonly string[] NoOptions = new string[0];
        private static readonly StarSystemId[] NoSystems = new StarSystemId[0];
        private static readonly PlayerId[] NoPlayers = new PlayerId[0];
        private static readonly Target[] NoTargets = new Target[0];
        private static readonly PlayOption[] NoPlayOptions = new PlayOption[0];
        private static readonly Card[] NoHandCards = new Card[0];

        private readonly Game _game;
        private readonly IReadOnlyList<string> _names;
        private readonly bool _openHands;

        /// <summary>The player who last confirmed the Handoff Screen, or null before anyone has.</summary>
        private PlayerId? _atScreen;

        /// <summary>For each player, the events of this turn since they last had the screen, to play once they confirm the Handoff Screen.</summary>
        private readonly List<GameEvent>[] _unseenEvents;

        /// <summary>The queue of events the screen is still to play, as the viewer may see them; input is locked until it is empty.</summary>
        private IReadOnlyList<GameEvent> _eventsToPlay;
        private PlaybackSpeed _playback;
        private string _rejection;

        /// <summary>The moves of the player at the screen, or null while input is locked.</summary>
        private LegalMoves _moves;

        // The play in progress: a card is selected, then its menu is open, a Star System or a player is being chosen or
        // the play waits to be confirmed.
        private Step _step;
        private int? _selectedCard;
        private IReadOnlyList<PlayOption> _options = NoPlayOptions;
        private IReadOnlyList<Target> _targets = NoTargets;
        private Target _toConfirm;

        /// <summary>The cards chosen in the discard or payment panel, or the Double Taxes added to a Tax Levy, in the order chosen.</summary>
        private readonly List<int> _chosen = new List<int>();

        // While a Tax Levy waits to be confirmed: the Double Taxes in hand, and how many of them the plays left allow.
        private IReadOnlyList<Card> _doubleTaxes = NoHandCards;
        private int _maxDoubleTaxes;

        public ScreenModel Screen { get; private set; }

        private HotSeatSession(Game game, IReadOnlyList<string> playerNames, bool openHands, bool playOpeningEvents)
        {
            _game = game;
            _names = playerNames ?? Enumerable.Range(1, game.PlayerCount).Select(n => $"Player {n}").ToArray();
            if (_names.Count != game.PlayerCount)
                throw new ArgumentException($"Expected {game.PlayerCount} player names, got {_names.Count}.", nameof(playerNames));
            _openHands = openHands;
            _unseenEvents = Enumerable.Range(0, game.PlayerCount).Select(_ => new List<GameEvent>()).ToArray();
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

        /// <summary>
        /// The player clicks one of <see cref="ScreenModel.SelectableCards"/>: it is chosen or unchosen during a discard or
        /// payment, or as a Double Tax for a Tax Levy waiting to be confirmed, and selected otherwise.
        /// </summary>
        public void ClickCard(int cardId)
        {
            if (Choosable != null) ToggleCard(cardId);
            else SelectCard(cardId);
        }

        /// <summary>
        /// The player clicks one of <see cref="ScreenModel.SelectableCards"/> on their turn: a card in hand opens its
        /// play menu, a Wildcard Planet on their Table starts choosing where to move it. Another card may be selected
        /// while a menu is open; otherwise ignored.
        /// </summary>
        public void SelectCard(int cardId)
        {
            if (PastMenu) return;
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
        public void SelectSystem(StarSystemId system) => SelectTarget(_targets.FirstOrDefault(t => t.System == system));

        /// <summary>The player picks one of <see cref="ScreenModel.SelectablePlayers"/> as the target of the play being made. Ignored otherwise.</summary>
        public void SelectPlayer(PlayerId player) => SelectTarget(_targets.FirstOrDefault(t => t.Player == player));

        private void SelectTarget(Target target)
        {
            if (_step != Step.ChoosingTarget || target == null) return;
            Pick(target);
            Refresh();
        }

        /// <summary>
        /// The player confirms the play waiting for it, the discard once the right cards are chosen, or the payment once
        /// the chosen cards are enough. Ignored unless <see cref="ScreenModel.CanConfirm"/>.
        /// </summary>
        public void Confirm()
        {
            if (!Screen.CanConfirm) return;
            if (_step == Step.Confirming) Submit(CommandToConfirm);
            else if (_moves.Discard != null) Submit(new DiscardCards(Screen.Viewer, _chosen.ToArray()));
            else Submit(new PayDebt(Screen.Viewer, _chosen.ToArray()));
        }

        /// <summary>The target of an action lets it take effect, raising no shields. Ignored unless <see cref="ScreenModel.CanAcceptAction"/>.</summary>
        public void AcceptAction()
        {
            if (Screen.CanAcceptAction) Submit(new DeclineShields(Screen.Viewer));
        }

        /// <summary>The player abandons the play in progress; nothing is played. Ignored unless <see cref="ScreenModel.CanCancel"/>.</summary>
        public void Cancel()
        {
            if (!Screen.CanCancel) return;
            ClearPlay();
            Refresh();
        }

        /// <summary>
        /// The player chooses or unchooses a card in hand to discard, a card of their Vault or Table to pay with, or a
        /// Double Tax to add to the Tax Levy waiting to be confirmed. Ignored unless one of those is open.
        /// </summary>
        public void ToggleCard(int cardId)
        {
            if (Choosable == null || Choosable.All(c => c.InstanceId != cardId)) return;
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
            var unseen = _unseenEvents[Viewer.Index];
            Enqueue(SeenByViewer(unseen));
            unseen.Clear();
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
        /// Hands <paramref name="events"/> to the screen to play as the viewer may see them, and keeps them for every
        /// player not looking at the screen (everyone while the Handoff Screen hides the game) until they take it. What
        /// players missed in an earlier turn is dropped when a turn starts.
        /// </summary>
        private void Show(IReadOnlyList<GameEvent> events)
        {
            if (events.OfType<TurnStarted>().Any())
                foreach (var unseen in _unseenEvents) unseen.Clear();

            var hidden = Hidden;
            for (var i = 0; i < _unseenEvents.Length; i++)
                if (hidden || i != Viewer.Index) _unseenEvents[i].AddRange(events);
            if (!hidden) Enqueue(SeenByViewer(events));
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
        /// The menu of a card in hand, from its legal plays: into the Vault, into each Star System it fits, and as an
        /// action. A Rogue Planet fits every Star System, so it offers one entry that goes on to choosing the system; a
        /// Bounty offers one that goes on to choosing the player, and a Tax Levy one that goes on to choosing the Star
        /// System (and the player, for a Universal Tax Levy). The actions that move Planets come later.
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
                options.AddRange(placements.OrderBy(t => printed.IndexOf(t.System.Value))
                    .Select(t => new PlayOption(t.Label, t.Command)));
            }

            var actions = plays.OfType<PlayAction>().ToList();
            switch (card.Definition.ActionType)
            {
                case ActionType.WarpJump:
                    options.AddRange(actions.Select(p => new PlayOption($"Draw {CoreInfo.CardsDrawnByWarpJump} cards", p)));
                    break;
                case ActionType.GalacticGala:
                    options.AddRange(actions.Select(p => new PlayOption($"Charge every opponent {Crystals.Format(CoreInfo.GalacticGalaAmount)}", p)));
                    break;
                case ActionType.Bounty when actions.Count > 0:
                    var amount = Crystals.Format(CoreInfo.BountyAmount);
                    options.Add(new PlayOption($"Charge a player {amount}",
                        actions.Select(p => Target.Of(p.Target.Value, p, $"Charge {_names[p.Target.Value.Index]} {amount}")).ToArray()));
                    break;
            }

            // Double Taxes are added while confirming, so each levy is offered once, without them.
            var levies = plays.OfType<PlayTaxLevy>().Where(l => l.DoubleTaxCardIds.Count == 0).ToList();
            if (levies.Count > 0)
            {
                var universal = card.Definition.Kind == CardKind.UniversalTaxLevy;
                var systems = levies.GroupBy(l => l.System).Select(g => universal
                    ? Target.Of(g.Key, g.Select(l => Target.Of(l.Target.Value, l, _names[l.Target.Value.Index])).ToArray())
                    : Target.Of(g.Key, g.Single(), "Charge Tax in")).ToArray();
                options.Add(new PlayOption(universal ? "Charge a player Tax" : "Charge every opponent Tax", systems));
            }
            return options;
        }

        /// <summary>
        /// Takes <paramref name="target"/> for the play being made: goes on to the targets it leads to, or to confirming.
        /// A Tax Levy to confirm offers the Double Taxes in hand, as many as the plays left allow.
        /// </summary>
        private void Pick(Target target)
        {
            if (target.Then != null)
            {
                ChooseTarget(target.Then);
                return;
            }
            _toConfirm = target;
            _step = Step.Confirming;
            if (target.Command is PlayTaxLevy levy)
            {
                var hand = Screen.View.Hand;
                _doubleTaxes = hand.Where(c => c.Definition.ActionType == ActionType.DoubleTax).ToArray();
                _maxDoubleTaxes = _moves.PlaysOf(hand.First(c => c.InstanceId == levy.CardId)).OfType<PlayTaxLevy>()
                    .Where(l => l.System == levy.System && l.Target == levy.Target)
                    .Max(l => l.DoubleTaxCardIds.Count);
            }
        }

        /// <summary>The command the play waiting to be confirmed submits: for a Tax Levy, with the Double Taxes added to it.</summary>
        private Command CommandToConfirm => LevyToConfirm is PlayTaxLevy levy
            ? new PlayTaxLevy(levy.Player, levy.CardId, levy.System, levy.Target, _chosen.ToArray())
            : _toConfirm.Command;

        /// <summary>The Tax Levy waiting to be confirmed, without the Double Taxes added to it; null unless one is.</summary>
        private PlayTaxLevy LevyToConfirm => _step == Step.Confirming ? _toConfirm.Command as PlayTaxLevy : null;

        /// <summary>How the play waiting to be confirmed reads: for a Tax Levy, whom it charges and how much, by the Double Taxes added.</summary>
        private string Confirmation(PlayerView view)
        {
            if (!(LevyToConfirm is PlayTaxLevy levy)) return _toConfirm.Label;
            var who = levy.Target == null ? "every opponent" : _names[levy.Target.Value.Index];
            var amount = Crystals.Format(view.TaxLevyAmount(levy.Player, levy.System, _chosen.Count));
            var system = StarSystems.Get(levy.System).Name;
            var doubled = _chosen.Count == 0 ? ""
                : $" {Crystals.Format(view.Tax(levy.Player, levy.System))}, {(_chosen.Count == 1 ? "doubled" : _chosen.Count == 2 ? "doubled twice" : $"doubled {_chosen.Count} times")}";
            return $"Charge {who} {amount} ({system} Tax{doubled})";
        }

        /// <summary>
        /// While a Tax Levy waits to be confirmed, the Double Taxes that can be added to it or taken off: the ones added,
        /// and the others while the plays left allow more. Null otherwise.
        /// </summary>
        private IReadOnlyList<Card> DoubleTaxesToChoose => LevyToConfirm != null
            ? _doubleTaxes.Where(c => _chosen.Contains(c.InstanceId) || _chosen.Count < _maxDoubleTaxes).ToArray()
            : null;

        /// <summary>The cards the open discard or payment panel chooses from, or the Double Taxes a Tax Levy can take; null without either.</summary>
        private IReadOnlyList<Card> Choosable => _moves?.Discard?.Cards ?? _moves?.Payment?.Cards ?? DoubleTaxesToChoose;

        /// <summary>Whether the play in progress is past its menu: a target is being chosen or the play waits to be confirmed.</summary>
        private bool PastMenu => _step == Step.ChoosingTarget || _step == Step.Confirming;

        private IEnumerable<MovePlanet> MovesOf(int cardId) => _moves.Commands.OfType<MovePlanet>().Where(m => m.CardId == cardId);

        /// <summary>Goes on to choosing among <paramref name="targets"/>, or straight on when there is only one.</summary>
        private void ChooseTarget(IReadOnlyList<Target> targets)
        {
            _options = NoPlayOptions;
            _targets = targets;
            _step = Step.ChoosingTarget;
            if (targets.Count == 1) Pick(targets[0]);
        }

        private void ClearPlay()
        {
            // Double Taxes added to the play go with it; the cards chosen in a discard or payment stay chosen.
            if (_step != Step.Idle) _chosen.Clear();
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
            var payment = _moves?.Payment;
            var canEndTurn = _moves != null && _moves.Commands.OfType<EndTurn>().Any();
            var canAccept = _moves != null && _moves.Commands.OfType<DeclineShields>().Any();
            var canConfirm = _step == Step.Confirming
                || (discard != null && _chosen.Count == discard.Count)
                || (payment != null && payment.Accepts(ChosenCards));
            var choosing = _step == Step.ChoosingTarget;

            Screen = new ScreenModel(viewer, view, _names,
                SelectableCards(view),
                _selectedCard,
                _step == Step.Menu ? _options.Select(o => o.Label).ToArray() : NoOptions,
                choosing ? _targets.Where(t => t.System != null).Select(t => t.System.Value).ToArray() : NoSystems,
                choosing ? _targets.Where(t => t.Player != null).Select(t => t.Player.Value).ToArray() : NoPlayers,
                _step == Step.Confirming ? Confirmation(view) : null,
                _chosen.ToArray(),
                NoCards,
                canEndTurn,
                canConfirm,
                canAccept,
                _step != Step.Idle,
                hidden ? $"Pass the screen to {_names[viewer.Index]}." : Prompt(view),
                hidden ? DecisionPanel.None : PanelFor(view.PendingDecision),
                hidden ? null : PanelText(view),
                _eventsToPlay, _playback, hidden, inputLocked, _rejection);
        }

        private IReadOnlyCollection<int> SelectableCards(PlayerView view)
        {
            if (_moves == null) return NoCards;
            if (Choosable != null) return Choosable.Select(c => c.InstanceId).ToArray();
            if (PastMenu) return NoCards;

            var inHand = view.Hand.Where(c => OptionsFor(c).Count > 0).Select(c => c.InstanceId);
            var onTable = _moves.Commands.OfType<MovePlanet>().Select(m => m.CardId).Distinct();
            return inHand.Concat(onTable).ToArray();
        }

        /// <summary>The cards chosen in the open discard or payment panel.</summary>
        private IReadOnlyList<Card> ChosenCards => _chosen.Select(id => Choosable.First(c => c.InstanceId == id)).ToArray();

        /// <summary>What the open decision panel asks for, with the progress so far; null without a panel it describes.</summary>
        private string PanelText(PlayerView view)
        {
            if (_moves?.Discard is DiscardChoice discard)
                return $"Choose {discard.Count} cards to discard ({_chosen.Count} of {discard.Count})";

            if (_moves?.Payment is PaymentChoice payment)
            {
                var creditor = _names[((PaymentDecision)view.PendingDecision).Creditor.Index];
                var owed = $"Pay {creditor} {Crystals.Format(payment.Amount)}";
                var chosen = $"({Crystals.Format(ChosenCards.Sum(c => c.Definition.CashValue))} chosen)";
                return payment.Value < payment.Amount
                    ? $"{owed}: you only have {Crystals.Format(payment.Value)}, pay all of it {chosen}"
                    : $"{owed} {chosen}";
            }

            if (view.PendingDecision is ShieldDecision shield)
            {
                var action = shield.Action;
                if (shield.Player != action.Target)
                    return $"{_names[action.Target.Index]} raised shields against your {Notifications.CardName(action.Card)}";
                var amount = action.Amount > 0 ? $": {Crystals.Format(action.Amount)}" : "";
                return $"{_names[action.Player.Index]} played {Notifications.CardName(action.Card)} on you{amount}";
            }
            return null;
        }

        private string Prompt(PlayerView view)
        {
            var name = _names[Viewer.Index];
            switch (_step)
            {
                case Step.Menu: return $"{name}: choose how to play the card, or cancel.";
                case Step.ChoosingTarget when _targets.Any(t => t.Player != null): return $"{name}: choose a player, or cancel.";
                case Step.ChoosingTarget: return $"{name}: choose a Star System, or cancel.";
                case Step.Confirming when _maxDoubleTaxes > 0 && LevyToConfirm != null:
                    return $"{name}: {Confirmation(view)}? Click a Double Tax to add or take it off, then confirm or cancel.";
                case Step.Confirming: return $"{name}: {Confirmation(view)}? Confirm or cancel.";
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
            ChoosingTarget,
            Confirming,
        }

        /// <summary>One entry of a play menu: a command to submit as it is, or the targets still to choose from.</summary>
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

        /// <summary>
        /// A Star System or a player to choose, with the command it leads to and how that play reads to confirm, or the
        /// targets still to choose after it.
        /// </summary>
        private sealed class Target
        {
            public StarSystemId? System { get; }
            public PlayerId? Player { get; }
            public Command Command { get; }
            public string Label { get; }
            public IReadOnlyList<Target> Then { get; }

            private Target(StarSystemId? system, PlayerId? player, Command command, string label, IReadOnlyList<Target> then = null)
            {
                System = system;
                Player = player;
                Command = command;
                Label = label;
                Then = then;
            }

            /// <summary>A Star System that leads on to choosing among <paramref name="then"/>.</summary>
            public static Target Of(StarSystemId system, IReadOnlyList<Target> then) =>
                new Target(system, null, null, null, then);

            /// <summary>A Star System read as <paramref name="verb"/> and its name, such as "Place in Draco".</summary>
            public static Target Of(StarSystemId system, Command command, string verb) =>
                new Target(system, null, command, $"{verb} {StarSystems.Get(system).Name}");

            /// <summary>A player, the play read as <paramref name="label"/>, such as "Charge Player 2 5 Cr".</summary>
            public static Target Of(PlayerId player, Command command, string label) =>
                new Target(null, player, command, label);
        }
    }
}
