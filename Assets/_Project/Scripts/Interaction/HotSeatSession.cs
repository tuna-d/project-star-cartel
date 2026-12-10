using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.CompilerServices;
using StarCartel.AI;
using StarCartel.GameCore;

namespace StarCartel.Interaction
{
    /// <summary>
    /// The one seam between the UI and GameCore for hot-seat play: it wraps a <see cref="Game"/>, takes the intents of
    /// the player at the screen and exposes what the screen shows as a <see cref="ScreenModel"/>. Commands reach GameCore
    /// only through it. Knows nothing of Unity, timing or platforms.
    /// </summary>
    /// <remarks>
    /// Every seat is a Human Player or an AI Player. The screen shows the Player View of the Human Player at the screen
    /// only. Whenever a decision waits on another Human Player, the Handoff Screen hides the game until that player
    /// confirms they are at the screen; what happened meanwhile then plays for them, as they may see it. With one Human
    /// Player it never shows. While a decision waits on an AI Player the screen keeps the view of the Human Player at the
    /// screen and input is locked; once the events playing are played an AI step is due, and the "step AI" intent (which
    /// the Unity layer sends after a pause of its own) has the AI Player decide and plays their command like any other,
    /// exposing what they weighed through <see cref="AIDecided"/>. A game with no Human Player shows the Spectator View:
    /// every hand open, the screen following the player whose turn it is and every event playing as it happened.
    /// With open hands (a developer setting) nothing is hidden and the screen follows the Human Player a decision waits
    /// on. Once the game is won nothing is hidden either, and once the events that won it have played the winner screen
    /// names the winner and shows their Complete Systems. A player taking the screen sees what happened since they last
    /// had it and the last Human Player's turn ended: the next player sees how the last turn ended and every AI Player's
    /// turn since, the active player getting the screen back sees every answer to their action.
    /// <para>
    /// On their turn a player plays cards into their Vault, onto their Table or as actions and moves Wildcard Planets;
    /// at its end they discard down to the hand limit. With <see cref="AutoEndTurn"/> on, a Human Player's turn ends on
    /// its own once ending it is the only legal move left. A card is played by selecting it, choosing a play from its menu
    /// and, when the play needs a Star System or a player, choosing one and confirming. A Tax Levy chooses the Star
    /// System, then the player for a Universal one, and while it waits to be confirmed the Double Taxes in hand can be
    /// added to it, the amount shown growing with each. A Spy Satellite, Planet Swap or System Invasion chooses the
    /// Planets it takes or gives, or the Complete System it takes, by clicking them on the Tables, where clicking another
    /// switches a choice and clicking the chosen one again clears it, until the play is confirmed. Every Human Player
    /// is asked about an action against them, or about restoring their own when the Shield Chain comes back to them,
    /// whether or not they hold a Raise Shields, so the question never gives their hand away; without one, Raise Shields
    /// is shown but not enabled. Against a demand they choose the cards to pay with straight away, beside a Raise
    /// Shields button; otherwise the Shields Window waits for Raise Shields or Let it through, with no time limit unless the
    /// Turn Timer is on, when it lets the action through after half the Turn Timer of <see cref="TimePassed"/>. AI
    /// Players answer on their own step. An action against every opponent asks each target in turn. A payer chooses
    /// the cards to pay with. A player who received a Planet is asked whether it goes on an Unassigned Rogue Planet. The events of each accepted command join a queue the
    /// screen plays, as the viewer may see them; every intent but speeding playback up is ignored until the screen
    /// reports it has played them all. Each player arranges their own hand by moving its cards, and the order lasts the
    /// whole game: cards that leave drop out and new ones join on the right.
    /// </para>
    /// <para>
    /// With a Turn Timer, <see cref="TimePassed"/> counts each Human Player's turn down while they can act, a discard,
    /// a received Planet and a payment on another player's turn each having their own time, and the Shields Window half the Turn
    /// Timer; when it runs out the session answers for them. AI Players have no Turn Timer.
    /// </para>
    /// </remarks>
    public sealed class HotSeatSession
    {
        private static readonly GameEvent[] NoEvents = new GameEvent[0];
        private static readonly int[] NoCards = new int[0];
        private static readonly PlayOption[] NoOptions = new PlayOption[0];
        private static readonly StarSystemId[] NoSystems = new StarSystemId[0];
        private static readonly PlayerId[] NoPlayers = new PlayerId[0];
        private static readonly OpponentTable[] NoOpponents = new OpponentTable[0];
        private static readonly Target[] NoTargets = new Target[0];
        private static readonly MenuEntry[] NoEntries = new MenuEntry[0];
        private static readonly Card[] NoHandCards = new Card[0];
        private static readonly Card[] NoVaultCards = new Card[0];
        private static readonly HashSet<int> NoReceived = new HashSet<int>();
        private static readonly int[] NoTargetCards = new int[0];
        private static readonly int?[] NoPicks = new int?[0];
        private static readonly string[] NoLines = new string[0];
        private static readonly ActionSummary[] NoSummaries = new ActionSummary[0];

        /// <summary>The first of the AI Players' random streams; each seat's is this plus its index.</summary>
        private const ulong AIStreamBase = 1000UL;

        /// <summary>From how many seconds left the Turn Timer stands out on the screen.</summary>
        public const int TurnTimerWarningSeconds = 10;

        /// <summary>How long a Tip stays on the screen, in seconds of <see cref="TimePassed"/>, before it closes by itself.</summary>
        public const float TipSeconds = 6f;


        private readonly Game _game;
        private readonly IReadOnlyList<string> _names;
        private readonly bool _openHands;

        /// <summary>The Turn Timer, in seconds for each Human Player's turn; 0 when it is off.</summary>
        private readonly int _turnTimer;

        /// <summary>The policy each seat's AI Player decides with; null for a Human Player.</summary>
        private readonly IPolicy[] _policies;

        /// <summary>Each seat's AI Player's Difficulty; null for a Human Player.</summary>
        private readonly Difficulty?[] _difficulties;

        /// <summary>Whether <see cref="BeginAIThinking"/> was sent for the decision now waiting.</summary>
        private bool _aiThinking;

        /// <summary>The Human Player in the first such seat, who takes the screen when an AI Player moves before anyone has it; null without one.</summary>
        private readonly PlayerId? _firstHuman;

        /// <summary>
        /// The Human Player at the screen: who last confirmed the Handoff Screen or, with open hands, whose view was last
        /// shown; the only Human Player from the start. Null before anyone has the screen.
        /// </summary>
        private PlayerId? _atScreen;

        /// <summary>
        /// For each player, the events since they last had the screen and the last Human Player's turn ended, to play once
        /// they confirm the Handoff Screen.
        /// </summary>
        private readonly List<GameEvent>[] _unseenEvents;
        private readonly PaymentBreakdown _payments = new PaymentBreakdown();

        /// <summary>The player whose payment the Turn Timer is making now, while it is submitted; otherwise null.</summary>
        private PlayerId? _timedOutPayer;

        /// <summary>
        /// The Human Player who let a steal, swap or invasion through and keeps the screen while its events play, so their
        /// Action Summary shows before the Handoff Screen passes it on; null otherwise.
        /// </summary>
        private PlayerId? _answeredAtScreen;

        /// <summary>
        /// Whether <see cref="_answeredAtScreen"/> has seen their events play and now holds the screen until they close their
        /// Action Summary (<see cref="CloseActionSummary"/>), so the Handoff Screen does not replace it unread.
        /// </summary>
        private bool _summaryHeld;

        /// <summary>The queue of events the screen is still to play, as the viewer may see them; input is locked until it is empty.</summary>
        private IReadOnlyList<GameEvent> _eventsToPlay;
        // An event can wait for a different viewer's Handoff Screen. Keep its line with the event until it is released.
        private readonly ConditionalWeakTable<GameEvent, string> _beforeAfterLines = new ConditionalWeakTable<GameEvent, string>();
        private readonly List<GameEvent> _planetReceipts = new();
        private string _winningMove;

        /// <summary>Who has been told of which opponent's stretch at Match Point, and the opponents that arrived there among <see cref="_eventsToPlay"/>.</summary>
        private readonly MatchPointWatch _matchPointWatch = new MatchPointWatch();
        private readonly List<PlayerId> _alertsToPlay = new List<PlayerId>();

        /// <summary>Whether the speed-up key is held, as the screen last reported (see <see cref="SetSpeedUpHeld"/>).</summary>
        private bool _speedUpHeld;
        private string _rejection;

        /// <summary>The Hand limit hint the viewer last earned by pressing End Turn while it was blocked; null after their next move.</summary>
        private string _notice;
        private int _endTurnRefusals;

        /// <summary>How many moves the Tutorial Game's coach refused: a move the open step does not accept.</summary>
        private int _coachRefusals;

        /// <summary>The moves of the player at the screen, or null while input is locked.</summary>
        private LegalMoves _moves;

        // The play in progress: a card is selected, then its menu is open, a Star System or a player is being chosen or
        // the play waits to be confirmed.
        private Step _step;
        private int? _selectedCard;
        private IReadOnlyList<MenuEntry> _options = NoEntries;
        private IReadOnlyList<Target> _targets = NoTargets;
        private Target _toConfirm;

        /// <summary>Whether the target being chosen came of a drop on the Table, a Planet Group or the Vault: a play that only affects the viewer, so choosing it is the confirmation. False for an action or Tax Levy dropped on the Played Pile, which keeps the steps of its play entry.</summary>
        private bool _choosingForDrop;

        /// <summary>
        /// For a play whose targets are cards on the Tables (a Spy Satellite, Planet Swap or System Invasion), one card of
        /// the target picked at each step of <see cref="_targets"/>, such as the Planet to take and then the one to give;
        /// null for a step not picked, or picked and cleared again. Empty for any other play.
        /// </summary>
        private int?[] _picks = NoPicks;

        /// <summary>Whether the player is looking at the Played Pile's cards.</summary>
        private bool _playedPileOpen;


        /// <summary>Each player's Move Log: the line of every event since the session started, as that player may see it.</summary>
        private readonly List<string>[] _moveLogs;

        /// <summary>Every event since the session started as each player may see it, from which their Comm Pods' Last Move Tags are phrased.</summary>
        private readonly List<GameEvent>[] _seenEvents;

        /// <summary>The Last Move Tags of each player's played events, and how many events they were phrased from, so Refresh phrases again only when more have played.</summary>
        private readonly (int Played, int Seen, IReadOnlyDictionary<PlayerId, SequencedTag> Tags)[] _lastMoveTags;

        /// <summary>Whether each player closed the Turn Recap of their current turn, by a click, its × or their first play; reset when their next turn starts.</summary>
        private readonly bool[] _recapClosed;

        /// <summary>Each player's Turn Recap and how many events it was phrased from, so Refresh phrases again only when more have played.</summary>
        private readonly (int Played, TurnRecap Recap)[] _turnRecaps;
        private readonly PlayedPileOwners _playedPileOwners = new PlayedPileOwners();

        /// <summary>The cards chosen in the discard prompt or the Payment Ledger, or the Double Taxes added to a Tax Levy, in the order chosen.</summary>
        private readonly List<int> _chosen = new List<int>();

        // From the moment a Tax Levy is chosen (its Star System, its player or its confirmation is being chosen): the Double
        // Taxes in hand, and how many of them the plays left allow. They are chosen in _chosen and carry across the steps.
        private bool _levyInProgress;
        private IReadOnlyList<Card> _doubleTaxes = NoHandCards;
        private int _maxDoubleTaxes;

        private bool _autoEndTurn;

        private TipBook _tips;
        private bool _actionSummaryOn = true;
        private bool _isTutorialGame;

        /// <summary>The Tutorial Game's script; null in a real game.</summary>
        private TutorialScript _tutorial;

        /// <summary>The index in the script's steps of the step now open; the step count once the Tutorial Game is complete.</summary>
        private int _tutorialStep;

        /// <summary>How many of the script's opponent moves have been played.</summary>
        private int _scriptedOpponentMoves;

        /// <summary>The Tip the screen shows now, null when none; it counts as seen from the moment it shows.</summary>
        private Tip? _tip;

        /// <summary>The seconds the Tip showing has been up.</summary>
        private float _tipTime;

        /// <summary>The seconds the Shields Window has been open, counted only with a Turn Timer (see <see cref="ShieldsWindowLimit"/>).</summary>
        private float _shieldsWindowTime;

        /// <summary>Whether the Shields Window was open at the last drawing of the screen model; a window opening starts its time again.</summary>
        private bool _shieldsWindowOpen;

        /// <summary>Whether the Pause menu is open (see <see cref="SetPaused"/>), which stops every clock of the session.</summary>
        private bool _paused;

        /// <summary>The seconds of the Turn Timer the active player has used this turn.</summary>
        private float _turnTime;

        /// <summary>The most cards each seat's hand held since the current turn started, seen at each drawing of the screen.</summary>
        private readonly int[] _handPeak;
        private int _turnTimerExpirations;

        /// <summary>The seconds of the Turn Timer used since the last accepted command, by a discard or a decision on another player's turn.</summary>
        private float _decisionTime;

        /// <summary>What the viewer holds on the Payment Sheet while GameCore still asks the payers ahead of them.</summary>
        private readonly EarlyPaymentState _early = new EarlyPaymentState();

        /// <summary>
        /// The seconds the decision waiting now has on the Turn Timer, and whether they are the turn's own; null when no
        /// Turn Timer counts for it.
        /// </summary>
        private (float Limit, bool Turn)? _timed;

        /// <summary>
        /// Each player's hand order, by instance id, as they arranged it; brought up to date with their hand whenever they
        /// have the screen.
        /// </summary>
        private readonly List<int>[] _handOrders;

        /// <summary>Whether each player has Auto-sort on, which keeps their hand order sorted; off at the start.</summary>
        private readonly bool[] _autoSorts;

        public ScreenModel Screen { get; private set; }

        /// <summary>
        /// Whether a Human Player's turn ends on its own, once the events playing have played, when ending it is the only
        /// legal move left: no plays left, or nothing to play. With more than the hand limit in hand the discard comes
        /// first, and the turn ends after it. Off unless turned on; turning it on when ending the turn is all that is left
        /// ends it. AI Players end their turns themselves either way.
        /// </summary>
        public bool AutoEndTurn
        {
            get => _autoEndTurn;
            set
            {
                if (_autoEndTurn == value) return;
                _autoEndTurn = value;
                Refresh();
            }
        }

        /// <summary>
        /// The Tips setting and the Tips already shown (see <see cref="Settings.Tips"/>), which the Unity layer hands over and saves
        /// when a Tip shows; null for none, which shows no Tip. A game shows Tips to a Human Player at the screen only, one at a
        /// time and each once, when the thing it explains is happening and the events playing have played.
        /// </summary>
        public TipBook Tips
        {
            get => _tips;
            set
            {
                _tips = value;
                Refresh();
            }
        }

        /// <summary>Whether to offer the Action Summary after an action against the viewer. On by default.</summary>
        public bool ActionSummaryOn
        {
            get => _actionSummaryOn;
            set
            {
                if (_actionSummaryOn == value) return;
                _actionSummaryOn = value;
                Refresh();
            }
        }

        /// <summary>
        /// Makes this session a Tutorial Game over a game with a stacked deck whose opponent is an AI Player, or a real game
        /// again with null. The Human Player may only make the move of the current step (see <see cref="ScreenModel.Coach"/>),
        /// the opponent plays the script's fixed moves, and once the last step's goal is met the game is complete
        /// (<see cref="ScreenModel.TutorialComplete"/>), though nobody has won. Starts over at the first step.
        /// </summary>
        public TutorialScript Tutorial
        {
            get => _tutorial;
            set
            {
                _tutorial = value;
                _tutorialStep = 0;
                _scriptedOpponentMoves = 0;
                _isTutorialGame = value != null;
                Refresh();
            }
        }

        /// <summary>Whether the game counts toward the player's stats: a Tutorial Game counts toward none.</summary>
        public bool CountsTowardStats => !_isTutorialGame;

        private bool TutorialIsComplete => _tutorial != null && _tutorialStep >= _tutorial.Steps.Count;

        /// <summary>The step of the Tutorial Game now open; null in a real game and once the Tutorial Game is complete.</summary>
        private TutorialStep CurrentStep => _tutorial != null && !TutorialIsComplete ? _tutorial.Steps[_tutorialStep] : null;

        /// <summary>Whether this is the Tutorial Game, which shows no Tips; false for a real game.</summary>
        public bool IsTutorialGame
        {
            get => _isTutorialGame;
            set
            {
                _isTutorialGame = value;
                Refresh();
            }
        }

        /// <summary>The player closes the Tip showing, which stays seen. Ignored while none shows.</summary>
        public void DismissTip()
        {
            if (_tip == null) return;
            _tip = null;
            Refresh();
        }

        /// <summary>
        /// An AI Player decided, on the "step AI" intent, just before their command is submitted: what they chose and the
        /// moves they weighed, for the "AI reasoning" developer setting.
        /// </summary>
        public event Action<AIReasoning> AIDecided;

        /// <summary>
        /// An AI Player decided, with the policy's name and how long deciding took, for the developer tools' timing log.
        /// Raised just before <see cref="AIDecided"/>.
        /// </summary>
        public event Action<AIDecisionTiming> AIDecisionTimed;

        private HotSeatSession(Game game, IReadOnlyList<string> playerNames, bool openHands, IReadOnlyList<SeatKind> seats,
            IReadOnlyList<Difficulty> difficulties, ulong aiSeed, bool playOpeningEvents, int turnTimerSeconds)
        {
            if (turnTimerSeconds < 0) throw new ArgumentOutOfRangeException(nameof(turnTimerSeconds), turnTimerSeconds, "The Turn Timer cannot be negative.");
            _turnTimer = turnTimerSeconds;
            _game = game;
            _handPeak = new int[game.PlayerCount];
            _names = playerNames ?? Enumerable.Range(0, game.PlayerCount).Select(GameSetup.DefaultName).ToArray();
            if (_names.Count != game.PlayerCount)
                throw new ArgumentException($"Expected {game.PlayerCount} player names, got {_names.Count}.", nameof(playerNames));
            seats = seats ?? Enumerable.Repeat(SeatKind.HumanPlayer, game.PlayerCount).ToArray();
            if (seats.Count != game.PlayerCount)
                throw new ArgumentException($"Expected {game.PlayerCount} seats, got {seats.Count}.", nameof(seats));
            difficulties = difficulties ?? Enumerable.Repeat(Difficulties.Default, game.PlayerCount).ToArray();
            if (difficulties.Count != game.PlayerCount)
                throw new ArgumentException($"Expected {game.PlayerCount} Difficulties, got {difficulties.Count}.", nameof(difficulties));
            _difficulties = seats.Select((kind, seat) => kind == SeatKind.AIPlayer ? difficulties[seat] : (Difficulty?)null).ToArray();
            // Each AI Player gets its own random stream, apart from the one the game shuffles with.
            _policies = _difficulties.Select((difficulty, seat) => difficulty == null ? null
                : Difficulties.PolicyFor(difficulty.Value, new Pcg32(aiSeed, AIStreamBase + (ulong)seat))).ToArray();
            var humans = Enumerable.Range(0, game.PlayerCount).Where(seat => _policies[seat] == null)
                .Select(seat => new PlayerId(seat)).ToList();
            _firstHuman = humans.Count > 0 ? humans[0] : (PlayerId?)null;
            if (humans.Count == 1) _atScreen = humans[0];
            _openHands = openHands;
            _unseenEvents = Enumerable.Range(0, game.PlayerCount).Select(_ => new List<GameEvent>()).ToArray();
            _handOrders = Enumerable.Range(0, game.PlayerCount).Select(_ => new List<int>()).ToArray();
            _autoSorts = new bool[game.PlayerCount];
            _moveLogs = Enumerable.Range(0, game.PlayerCount).Select(_ => new List<string>()).ToArray();
            _seenEvents = Enumerable.Range(0, game.PlayerCount).Select(_ => new List<GameEvent>()).ToArray();
            _lastMoveTags = new (int, int, IReadOnlyDictionary<PlayerId, SequencedTag>)[game.PlayerCount];
            _recapClosed = new bool[game.PlayerCount];
            _turnRecaps = new (int, TurnRecap)[game.PlayerCount];
            _eventsToPlay = NoEvents;
            // A game started at a payment (a scenario) did not show the demand being played, but who owes what is known.
            _payments.Resume(game.PendingDecision, ActionsToResolve);
            if (playOpeningEvents) Show(game.InitialEvents);
            Refresh();
        }

        /// <summary>
        /// A new game of <paramref name="playerCount"/> players with the deck shuffled by <paramref name="seed"/>, which
        /// seeds the AI Players' randomness too; the deal plays first.
        /// </summary>
        /// <remarks>
        /// With several Human Players it opens on the Handoff Screen, as nobody is at the screen yet, unless
        /// <paramref name="openHands"/> is set.
        /// </remarks>
        /// <param name="playerNames">One name per seat, or null for "Player 1", "Player 2"…</param>
        /// <param name="openHands">Never show the Handoff Screen: a developer setting for testing alone.</param>
        /// <param name="seats">Each seat's kind, or null for Human Players only.</param>
        /// <param name="difficulties">Each seat's Difficulty, which only an AI Player's seat uses; null for Normal in every seat.</param>
        /// <param name="turnTimerSeconds">The Turn Timer, in seconds for each Human Player's turn; 0 for none.</param>
        /// <param name="startingPlayer">The seat taking the first turn of the shuffled game.</param>
        public static HotSeatSession Start(int playerCount, ulong seed, IReadOnlyList<string> playerNames = null, bool openHands = false,
            IReadOnlyList<SeatKind> seats = null, IReadOnlyList<Difficulty> difficulties = null, int turnTimerSeconds = 0,
            int startingPlayer = 0) =>
            new HotSeatSession(Game.Create(playerCount, seed, startingPlayer), playerNames, openHands, seats, difficulties, seed, true, turnTimerSeconds);

        /// <summary>A game set up by <paramref name="scenario"/>, opening on the situation its script leads to.</summary>
        /// <param name="aiSeed">Seeds the decisions of AI Players whose Difficulty uses randomness; Normal uses none.</param>
        /// <param name="turnTimerSeconds">The Turn Timer, in seconds for each Human Player's turn; 0 for none.</param>
        public static HotSeatSession Start(Scenario scenario, IReadOnlyList<string> playerNames = null, bool openHands = false,
            IReadOnlyList<SeatKind> seats = null, ulong aiSeed = 0, IReadOnlyList<Difficulty> difficulties = null, int turnTimerSeconds = 0) =>
            new HotSeatSession(scenario.CreateGame(), playerNames, openHands, seats, difficulties, aiSeed, false, turnTimerSeconds);

        /// <summary>A session over <paramref name="game"/> as it is now, with nothing to play first unless <paramref name="playOpeningEvents"/> says to play the deal.</summary>
        /// <param name="aiSeed">Seeds the decisions of AI Players whose Difficulty uses randomness; Normal uses none.</param>
        /// <param name="turnTimerSeconds">The Turn Timer, in seconds for each Human Player's turn; 0 for none.</param>
        /// <param name="playOpeningEvents">Play the deal and the first turn's start, as a new shuffled game does.</param>
        public static HotSeatSession Start(Game game, IReadOnlyList<string> playerNames = null, bool openHands = false,
            IReadOnlyList<SeatKind> seats = null, ulong aiSeed = 0, IReadOnlyList<Difficulty> difficulties = null, int turnTimerSeconds = 0,
            bool playOpeningEvents = false) =>
            new HotSeatSession(game, playerNames, openHands, seats, difficulties, aiSeed, playOpeningEvents, turnTimerSeconds);

        /// <summary>
        /// The actions still to be put to their targets. Every player sees the same list (who is charged, how much), so any
        /// seat's view serves.
        /// </summary>
        private IReadOnlyList<TargetedAction> ActionsToResolve => _game.ViewFor(new PlayerId(0)).ActionsToResolve;

        /// <summary>The player a decision waits on.</summary>
        private PlayerId Decider => _game.PendingDecision?.Player ?? _game.ActivePlayer;

        private bool IsAI(PlayerId player) => _policies[player.Index] != null;

        /// <summary>The AI Player a decision waits on; null when it waits on a Human Player, or once the game is over.</summary>
        private PlayerId? WaitingOnAI => _game.Outcome == null && IsAI(Decider) ? Decider : (PlayerId?)null;

        /// <summary>Whether the screen shows the Spectator View, in a game with no Human Player.</summary>
        private bool Spectating => _firstHuman == null;

        /// <summary>
        /// The player the screen is for: the Human Player a decision waits on; while it waits on an AI Player, the Human
        /// Player at the screen, or the first one before anyone is; in the Spectator View, the player whose turn it is; the
        /// first winner once the game is over. While the Handoff Screen is shown, the one it waits for. While the events
        /// of their own answer play (<see cref="_answeredAtScreen"/>), the Human Player who gave it.
        /// </summary>
        private PlayerId Viewer => _game.Outcome?.Winners[0]
            ?? _answeredAtScreen
            ?? (Spectating ? _game.ActivePlayer : WaitingOnAI != null ? _atScreen ?? _firstHuman.Value : Decider);

        /// <summary>
        /// Whether the Handoff Screen hides the game, because the screen is for a Human Player other than the one at it.
        /// Never in a game of AI Players only.
        /// </summary>
        private bool Hidden => !_openHands && _game.Outcome == null && _firstHuman != null && _atScreen != Viewer;

        /// <summary>
        /// The player clicks one of <see cref="ScreenModel.SelectableCards"/>: it is chosen or unchosen during a discard or
        /// payment, or as a Double Tax for a Tax Levy waiting to be confirmed, picked as the target of the play being
        /// made when it is one of <see cref="ScreenModel.HighlightedCards"/> (in place of the target picked before at
        /// that step), unpicked when it is one of <see cref="ScreenModel.TargetedCards"/>, and selected otherwise. While the viewer
        /// answers an action (<see cref="ScreenModel.HandAnswersOnly"/>), a usable Raise Shields in hand is played as
        /// <see cref="RaiseShields"/> does, and no other hand card reacts.
        /// </summary>
        public void ClickCard(int cardId)
        {
            if (Screen.IsUsableWhileAnswering(cardId))
            {
                RaiseShields();
                return;
            }
            if (_moves != null && _selectedCard != null && _selectedCard != cardId
                && Screen.Hand.Any(c => c.InstanceId == cardId && OptionsFor(c, Screen.View).Count > 0)
                && (!_levyInProgress || !_doubleTaxes.Any(c => c.InstanceId == cardId))
                && (Choosable == null || !Choosable.Any(c => c.InstanceId == cardId)))
            {
                Cancel();
                SelectCard(cardId);
                return;
            }
            if (Choosable != null) ToggleCard(cardId);
            else if (_picks.Length > 0) PickCard(cardId);
            else if (_step == Step.ChoosingTarget) SelectTarget(_targets.FirstOrDefault(t => t.Cards.Contains(cardId)));
            else
            {
                if (!Screen.SelectableCards.Contains(cardId)) RefuseTutorialMove();
                SelectCard(cardId);
            }
        }

        /// <summary>
        /// The player clicks one of <see cref="ScreenModel.SelectableCards"/> on their turn: a card in hand opens its
        /// play menu, a Wildcard Planet on their Table starts choosing where to move it. Another card may be selected
        /// while a menu is open, and selecting the card whose menu is open closes it; otherwise ignored.
        /// </summary>
        public void SelectCard(int cardId)
        {
            if (PastMenu) return;
            if (Screen.Panel != DecisionPanel.None || !Screen.SelectableCards.Contains(cardId)) return;

            var reselected = _step == Step.Menu && _selectedCard == cardId;
            ClearPlay();
            if (reselected)
            {
                Refresh();
                return;
            }
            _selectedCard = cardId;
            var inHand = Screen.View.Hand.FirstOrDefault(c => c.InstanceId == cardId);
            if (inHand != null)
            {
                _recapClosed[Screen.Viewer.Index] = true;
                _options = MenuFor(inHand, Screen.View);
                _step = Step.Menu;
            }
            else
            {
                ChooseTarget(MovesOf(cardId).Select(m => m.System is StarSystemId system
                    ? Target.Of(system, m, "Move to")
                    : Target.ToUnassigned(m, "Make unassigned")).ToArray());
            }
            Refresh();
        }

        /// <summary>
        /// The player lets go of a card from their hand or Table on <paramref name="zone"/>: when it is one of the card's
        /// <see cref="ScreenModel.DropZones"/>, the play that zone stands for is made as if its entry of the play menu
        /// had been chosen (so a play needing no further choice is made at once), abandoning any play in progress.
        /// An action or Tax Levy dropped on the Played Pile goes on through the steps of its play entry: the player,
        /// Star System or card choices, Double Tax and Confirmation.
        /// During a payment, a payable Vault or Table card is chosen by a drop on the payment area, and a chosen card
        /// is unchosen by any drop outside it (null means no Drop Zone). Only Confirm submits the payment.
        /// During a discard, a drop on the Played Pile marks a hand card; returning it through MoveHandCard unmarks it.
        /// Only Confirm discards the marked cards.
        /// Other drops are ignored. Never changes the Hand order or Auto-sort.
        /// </summary>
        public void DropCard(int cardId, DropZone? zone)
        {
            if (zone == DropZone.PlayedPile && Screen.CanRaiseShields
                && Screen.Hand.Any(c => c.InstanceId == cardId && c.Definition.ActionType == ActionType.RaiseShields))
            {
                RaiseShields();
                return;
            }
            if (_moves?.Discard != null && Screen.SelectableCards.Contains(cardId))
            {
                if (zone == DropZone.PlayedPile && !_chosen.Contains(cardId)) ToggleCard(cardId);
                return;
            }
            if (PaymentToMake != null && Screen.SelectableCards.Contains(cardId))
            {
                var choose = zone == DropZone.PaymentArea;
                if (choose == _chosen.Contains(cardId)) return;
                ToggleCard(cardId);
                return;
            }
            if (!zone.HasValue || !Screen.DropZones.TryGetValue(cardId, out var offers)
                || !offers.Any(o => o.Zone.Equals(zone.Value)))
            {
                // A card dropped nowhere is only refused when the step does not name it; on a wrong zone it always is.
                if (zone.HasValue || !Screen.SelectableCards.Contains(cardId)) RefuseTutorialMove();
                return;
            }

            var inHand = Screen.View.Hand.FirstOrDefault(c => c.InstanceId == cardId);
            var card = inHand ?? Screen.View.Tables[Screen.Viewer].SelectMany(g => g.Cards)
                .Concat(Screen.View.UnassignedRoguePlanets[Screen.Viewer]).First(c => c.InstanceId == cardId);
            var play = (inHand != null ? DropPlaysOf(card, Screen.View) : DropMovesOf(card, Screen.View))
                .FirstOrDefault(p => p.Zone.Equals(zone.Value));
            if (play == null) return;

            if (play.Command != null)
            {
                Submit(play.Command);
                return;
            }
            ClearPlay();
            _selectedCard = cardId;
            _choosingForDrop = zone != DropZone.PlayedPile;
            ChooseTarget(play.Targets, pickSingle: inHand != null);
            Refresh();
        }

        /// <summary>The player chooses entry <paramref name="index"/> of <see cref="ScreenModel.PlayOptions"/>. Ignored without an open menu, and for a locked entry.</summary>
        public void ChoosePlay(int index)
        {
            if (_step != Step.Menu || index < 0 || index >= _options.Count) return;

            var option = _options[index];
            if (option.Option.IsLocked) return;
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

        /// <summary>
        /// The player picks unassigned, outside every Star System, for the Rogue Planet being moved. Ignored unless
        /// <see cref="ScreenModel.CanSelectUnassigned"/>.
        /// </summary>
        public void SelectUnassigned() => SelectTarget(_targets.FirstOrDefault(t => t.Unassigned));

        private void SelectTarget(Target target)
        {
            if (_step != Step.ChoosingTarget || target == null) return;
            Pick(target);
            Refresh();
        }

        /// <summary>
        /// The player confirms the play waiting for it, the discard once the right cards are chosen, or the payment once
        /// the chosen cards are enough (letting the demand through first, when it is still to be answered). Ignored
        /// unless <see cref="ScreenModel.CanConfirm"/>.
        /// </summary>
        public void Confirm()
        {
            if (!Screen.CanConfirm) return;
            if (_early.IsOpen)
            {
                // Not yet asked: the payment is locked in and made when GameCore asks the viewer.
                _early.Locked = true;
                _early.ShieldsHeld = false;
                Refresh();
            }
            else if (_step == Step.Confirming) Submit(CommandToConfirm);
            else if (_moves.Discard != null) Submit(new DiscardCards(Screen.Viewer, _chosen.ToArray()));
            else if (_moves.Payment != null || _moves.PaymentOnDecline != null) Submit(PayCommands(Screen.Viewer, _chosen.ToArray()));
        }

        /// <summary>
        /// The player continues from the Shields Window, raising no shields and ending the Shield Chain: the action takes
        /// effect, or stays cancelled when they played it. Ignored unless <see cref="ScreenModel.CanAcceptAction"/>.
        /// </summary>
        public void AcceptAction()
        {
            if (Screen.CanAcceptAction) Submit(new DeclineShields(Screen.Viewer));
        }

        /// <summary>
        /// The player who received a Planet places it on an Unassigned Rogue Planet, which joins its Planet Group, or as
        /// usual. Ignored unless <see cref="ScreenModel.Panel"/> is <see cref="DecisionPanel.RoguePlanet"/>.
        /// </summary>
        public void PlaceReceivedPlanet(bool onUnassignedRoguePlanet)
        {
            if (Screen.Panel == DecisionPanel.RoguePlanet) Submit(new PlaceReceivedPlanet(Screen.Viewer, onUnassignedRoguePlanet));
        }

        /// <summary>
        /// The player to answer an action plays a Raise Shields from their hand: the target cancels the action, its
        /// player restores it. Ignored unless <see cref="ScreenModel.CanRaiseShields"/>.
        /// </summary>
        public void RaiseShields()
        {
            if (_early.IsOpen)
            {
                // Not yet asked: Raise Shields is chosen, or taken back, and played when GameCore asks the viewer. It replaces a locked payment.
                if (_early.LockedByTimer || Screen.View.Hand.All(c => c.Definition.ActionType != ActionType.RaiseShields)) return;
                _early.ShieldsHeld = !_early.ShieldsHeld;
                if (_early.ShieldsHeld) _early.Locked = false;
                Refresh();
                return;
            }
            // Every Raise Shields in hand is alike, so the first will do.
            if (Screen.CanRaiseShields) Submit(_moves.Commands.OfType<PlayRaiseShields>().First());
        }

        /// <summary>
        /// The player abandons the play in progress, and nothing is played; or else closes the
        /// Played Pile or the Move Log. Ignored unless <see cref="ScreenModel.CanCancel"/>.
        /// </summary>
        public void Cancel()
        {
            if (!Screen.CanCancel) return;
            if (_step != Step.Idle)
                ClearPlay();
            else CloseInspected();
            Refresh();
        }

        /// <summary>
        /// The player looks at the Played Pile's cards, which are face up. Ignored while the
        /// game is hidden or events play.
        /// </summary>
        public void InspectPlayedPile()
        {
            if (Screen.View == null || Screen.InputLocked) return;
            _playedPileOpen = true;
            Refresh();
        }

        /// <summary>The player closes the Played Pile. Ignored while none is open.</summary>
        public void CloseInspection()
        {
            if (!Inspecting) return;
            CloseInspected();
            Refresh();
        }

        /// <summary>Whether the Played Pile is open.</summary>
        private bool Inspecting => _playedPileOpen;

        private void CloseInspected()
        {
            _playedPileOpen = false;
        }

        /// <summary>
        /// The player chooses or unchooses a card in hand to discard, a card of their Vault or Table to pay with, or a
        /// Double Tax to add to the Tax Levy waiting to be confirmed. Ignored unless one of those is open.
        /// </summary>
        public void ToggleCard(int cardId)
        {
            if (Choosable == null || Choosable.All(c => c.InstanceId != cardId) || _early.IsOpen && _early.Locked) return;
            if (!_chosen.Remove(cardId)) _chosen.Add(cardId);
            Refresh();
        }

        /// <summary>
        /// The player takes back every card they have chosen so far to discard or pay with, or to double a Tax Levy. Ignored
        /// unless one of those is open.
        /// </summary>
        public void UnchooseAll()
        {
            if (_early.IsOpen && _early.HoldsChoice)
            {
                // Undo takes back what is held first, the picks stay; the next Undo takes the picks back. A payment the time ran out for stands.
                if (_early.LockedByTimer) return;
                _early.ForgetHeld();
                Refresh();
                return;
            }
            if (Choosable == null || _chosen.Count == 0) return;
            _chosen.Clear();
            Refresh();
        }

        /// <summary>Replaces the viewer's payment selection with Auto-Pick. The viewer can edit it before paying.</summary>
        public void AutoPickPayment()
        {
            if (!Screen.CanAutoPickPayment) return;
            _chosen.Clear();
            _chosen.AddRange(AutoPickedCards(PaymentToMake));
            Refresh();
        }

        private int[] AutoPickedCards(PaymentChoice payment) => Ids(payment.AutoPick(Screen.View.Vaults[Screen.Viewer]));

        /// <summary>
        /// The player moves a card of <see cref="ScreenModel.Hand"/> to <paramref name="index"/> in it, or to the nearer end
        /// when that is past either; the order lasts until they move a card again. Moving a card, even back where it was,
        /// turns their Auto-sort off and keeps the hand as it is. Allowed at any moment the hand is on screen, while an AI
        /// Player decides and while events play; ignored for a card not in their hand, while the game is hidden and in the
        /// Spectator View.
        /// During a discard, landing back inside the hand also unmarks the card, even at its original index.
        /// </summary>
        public void MoveHandCard(int cardId, int index)
        {
            if (Screen.View == null || Spectating) return;
            var seat = Screen.Viewer.Index;
            var order = _handOrders[seat];
            var from = order.IndexOf(cardId);
            var to = Math.Max(0, Math.Min(index, order.Count - 1));
            if (from < 0) return;
            var unmarked = _moves?.Discard != null && _chosen.Remove(cardId);
            if (from == to && !_autoSorts[seat] && !unmarked) return;
            _autoSorts[seat] = false;
            order.RemoveAt(from);
            order.Insert(to, cardId);
            Refresh();
        }

        /// <summary>
        /// The player at the screen turns their Auto-sort on or off: while it is on, their hand is kept in
        /// <see cref="AutoSort"/>'s order, and turning it off leaves the hand as it is. Allowed at any moment the hand is on
        /// screen, while an AI Player decides and while events play; ignored while the game is hidden and in the Spectator View.
        /// </summary>
        public void SetAutoSort(bool on)
        {
            if (Screen.View == null || Spectating) return;
            var seat = Screen.Viewer.Index;
            if (_autoSorts[seat] == on) return;
            _autoSorts[seat] = on;
            Refresh();
        }

        /// <summary>
        /// The player at the screen ends their turn, abandoning any play in progress. Ignored unless
        /// <see cref="ScreenModel.CanEndTurn"/>; while <see cref="ScreenModel.EndTurnBlocked"/> it only raises the
        /// <see cref="ScreenModel.Notice"/>.
        /// </summary>
        public void EndTurn()
        {
            if (Screen.CanEndTurn) Submit(new EndTurn(Screen.Viewer));
            else if (Screen.EndTurnBlocked)
            {
                _endTurnRefusals++;
                _notice = $"Play {Screen.CardsToPlayFirst} more {(Screen.CardsToPlayFirst == 1 ? "card" : "cards")} first: {Screen.HandCount} of {Screen.HandLimit} in hand";
                Refresh();
            }
            else RefuseTutorialMove();
        }

        /// <summary>
        /// Counts a move the Tutorial Game's open step does not accept, for the screen to shake the coach (see
        /// <see cref="ScreenModel.CoachRefusals"/>). Nothing outside a Tutorial Game, or while the coach is not showing.
        /// </summary>
        private void RefuseTutorialMove()
        {
            if (Screen.Coach == null) return;
            _coachRefusals++;
            Refresh();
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

        /// <summary>
        /// Before <see cref="StepAI"/>, when the AI Player's decision takes a real search (a Hard AI Player choosing among
        /// several moves): the screen now says they are thinking (<see cref="ScreenModel.AIThinking"/>), so the Unity layer
        /// can draw it and send "step AI" a frame later, as the search freezes the screen. Returns whether it does; a
        /// decision with a single option, or by an AI Player who does not search, shows nothing. Ignored unless
        /// <see cref="ScreenModel.AIStepDue"/>.
        /// </summary>
        public bool BeginAIThinking()
        {
            if (!Screen.AIStepDue) return false;
            if (_aiThinking) return true;
            var player = Decider;
            if (_difficulties[player.Index] != Difficulty.Hard) return false;
            var moves = _game.LegalMoves();
            if (moves.Payment != null || moves.Discard != null || moves.Commands.Count <= 1) return false;
            _aiThinking = true;
            Refresh();
            return true;
        }

        /// <summary>
        /// The AI Player a decision waits on decides from their Player View, and their command is submitted; its events
        /// then play like any other. Ignored unless <see cref="ScreenModel.AIStepDue"/>.
        /// </summary>
        public void StepAI()
        {
            if (!Screen.AIStepDue) return;
            _aiThinking = false;
            var player = Decider;
            if (ScriptedOpponentMove() is Command scripted)
            {
                Execute(scripted);
                return;
            }
            var view = _game.ViewFor(player);
            var policy = _policies[player.Index];
            var clock = Stopwatch.StartNew();
            var decision = policy.Decide(view, _game.LegalMoves());
            clock.Stop();
            AIDecisionTimed?.Invoke(new AIDecisionTiming(policy.GetType().Name, clock.Elapsed.TotalMilliseconds));
            AIDecided?.Invoke(new AIReasoning(player, _difficulties[player.Index].Value, decision, view, _names));
            Execute(decision.Command);
        }

        /// <summary>
        /// <paramref name="seconds"/> of real time passed. The Unity layer reports it every frame, in unscaled time, while
        /// no Handoff Screen waits. With a Turn Timer it counts the Shields Window down, while the window is open and
        /// nothing plays over it, and lets the action through once half the Turn Timer is over; without one the window
        /// has no time limit. Counts the Turn Timer down while the Human Player it times can act, and once it has run out
        /// answers for them (see <see cref="TimeRanOut"/>). Ignored while the game is paused (see <see cref="SetPaused"/>)
        /// and while nothing counts.
        /// </summary>
        public void TimePassed(float seconds)
        {
            if (seconds <= 0f || _paused) return;
            if (_tip != null)
            {
                _tipTime += seconds;
                if (_tipTime >= TipSeconds) DismissTip();
            }
            var shieldsWindow = _shieldsWindowOpen && ShieldsWindowLimit != null;
            if (shieldsWindow)
            {
                _shieldsWindowTime += seconds;
                if (_shieldsWindowTime >= ShieldsWindowLimit.Value)
                {
                    Submit(new DeclineShields(Screen.Viewer));
                    return;
                }
            }
            if ((_moves != null || _early.IsOpen) && _timed is { } timed)
            {
                if (timed.Turn) _turnTime += seconds;
                else _decisionTime += seconds;
                if (TimeUsed(timed) >= timed.Limit)
                {
                    _turnTimerExpirations++;
                    TimeRanOut();
                    return;
                }
            }
            // The Turn Timer shows whole seconds, so the screen only changes when one has passed.
            if (shieldsWindow || (_timed is { } shown && Screen.TurnTimeLeft != SecondsLeft(shown))) Refresh();
        }

        /// <summary>
        /// The Pause menu opened or closed. While it is open no time passes for the session: the Shields Window, the Turn
        /// Timer and the Tip it shows all stand still. Reporting the state it already has changes nothing.
        /// </summary>
        public void SetPaused(bool paused) => _paused = paused;

        /// <summary>
        /// How long the Shields Window lasts, in seconds of <see cref="TimePassed"/>: half the Turn Timer, the same share as a
        /// payment owed on another player's turn. Null without a Turn Timer, and in a Tutorial Game: the window then has no
        /// time limit and waits for the player's answer.
        /// </summary>
        private float? ShieldsWindowLimit => _turnTimer > 0 && _tutorial == null ? HalfTurnTimer : (float?)null;

        /// <summary>
        /// The next fixed move of the Tutorial Game's opponent, chosen from what is legal now; null in a real game and when
        /// the script has no move left or leaves this one to the AI Player.
        /// </summary>
        private Command ScriptedOpponentMove()
        {
            if (_tutorial == null || _scriptedOpponentMoves >= _tutorial.OpponentMoves.Count) return null;
            var move = _tutorial.OpponentMoves[_scriptedOpponentMoves++];
            return move(_game.LegalMoves());
        }

        /// <summary>The share of the Turn Timer a decision owed on another player's turn has: a payment, a received Planet and the Shields Window.</summary>
        private float HalfTurnTimer => _turnTimer / 2f;

        private float TimeUsed((float Limit, bool Turn) timed) => timed.Turn ? _turnTime : _decisionTime;

        /// <summary>The whole seconds left of <paramref name="timed"/>, rounded up.</summary>
        private int SecondsLeft((float Limit, bool Turn) timed) => Math.Max(0, (int)Math.Ceiling(timed.Limit - TimeUsed(timed)));

        /// <summary>
        /// The Turn Timer ran out for the Human Player a decision waits on: what they are asked is answered for them. A
        /// discard drops the rightmost cards of their hand order, a payment uses Auto-Pick (letting
        /// the demand through first, when it is still to be answered), a question to restore their own action is
        /// declined, a received Planet is placed as usual, and otherwise their turn ends. A turn whose time has run out goes on being answered so, once each
        /// answer has played, until it ends.
        /// </summary>
        private void TimeRanOut()
        {
            var player = Screen.Viewer;
            if (_early.IsOpen)
            {
                // Not yet asked: the Auto-Pick payment is locked in, and made, with its note, when GameCore asks the viewer.
                _chosen.Clear();
                _chosen.AddRange(AutoPickedCards(_early.Choice));
                _early.Locked = _early.LockedByTimer = true;
                _early.ShieldsHeld = false;
                Refresh();
                return;
            }
            if (_moves.Discard is DiscardChoice discard)
                Submit(new DiscardCards(player, Ids(Screen.Hand.Skip(Screen.Hand.Count - discard.Count))));
            else if ((_moves.Payment ?? _moves.PaymentOnDecline) is PaymentChoice payment)
                SubmitTimedOutPayment(PayCommands(player, AutoPickedCards(payment)));
            else if (_game.PendingDecision is ShieldDecision) Submit(new DeclineShields(player));
            else if (_game.PendingDecision is RoguePlanetDecision) Submit(new PlaceReceivedPlanet(player, false));
            else Submit(new EndTurn(player, forced: true));
        }

        /// <summary>
        /// Submits the payment the Turn Timer makes for a Human Player, and notes that it was made by Auto-Pick, not chosen
        /// (see <see cref="Notifications.TimedOutNote"/>), before its events are put into the Move Log and the summaries.
        /// </summary>
        private void SubmitTimedOutPayment(params Command[] commands)
        {
            _timedOutPayer = commands.OfType<PayDebt>().Single().Player;
            try { Submit(commands); }
            finally { _timedOutPayer = null; }
        }

        private static int[] Ids(IEnumerable<Card> cards) => cards.Select(c => c.InstanceId).ToArray();

        /// <summary>
        /// The seconds the decision waiting now has on the Turn Timer, and whether they are the turn's own; null when the
        /// Turn Timer is off, the game is hidden or over, or the decision waits on an AI Player. The active player's turn
        /// has the whole Turn Timer, and so have a discard and a received Planet of its own; a payment or a received
        /// Planet on another player's turn has half of it.
        /// A Shields Window has its own time instead.
        /// </summary>
        private (float Limit, bool Turn)? Timed(bool hidden)
        {
            if (_turnTimer == 0 || hidden || _game.Outcome != null) return null;
            // The sheet opened early counts the payment time from when it opened until Pay locks the payment, whoever GameCore asks meanwhile.
            if (_early.IsOpen) return _early.Locked ? ((float, bool)?)null : (HalfTurnTimer, false);
            if (IsAI(Decider)) return null;
            var decision = _game.PendingDecision;
            if (decision is DiscardDecision || (decision is RoguePlanetDecision && Decider == _game.ActivePlayer)) return (_turnTimer, false);
            if (Decider == _game.ActivePlayer) return (_turnTimer, true);
            if (decision is ShieldDecision && (_moves ?? _game.LegalMoves()).PaymentOnDecline == null) return null;
            return (HalfTurnTimer, false);
        }

        /// <summary>The screen finished playing <see cref="ScreenModel.EventsToPlay"/>, which unlocks input. Ignored when nothing plays.</summary>
        public void PlaybackFinished()
        {
            if (_eventsToPlay.Count == 0) return;
            // The Unity layer offers the summaries of these events right before it reports them played, in the same frame: the
            // next player's Handoff Screen would clear them unread, so the viewer who answered keeps the screen until they close them.
            var holdsScreen = _answeredAtScreen != null && SummariesToPlay(Viewer).Count > 0;
            _eventsToPlay = NoEvents;
            _alertsToPlay.Clear();
            if (holdsScreen) _summaryHeld = true;
            else _answeredAtScreen = null;
            Refresh();
        }

        /// <summary>
        /// The player who let a steal, swap or invasion through closes the Action Summary of it, and the screen goes on to the
        /// next player's Handoff Screen. Ignored unless <see cref="ScreenModel.HoldsForActionSummary"/> and the events have played.
        /// </summary>
        public void CloseActionSummary()
        {
            if (!_summaryHeld) return;
            _summaryHeld = false;
            _answeredAtScreen = null;
            Refresh();
        }

        /// <summary>
        /// The screen reports, every frame, whether the speed-up key is held. While it is, a due AI step needs no pause
        /// (<see cref="ScreenModel.AIStepInstant"/>) and playback runs at <see cref="PlaybackSpeed.Fast"/>
        /// except for the winning move; letting go brings back <see cref="PlaybackSpeed.Normal"/> and the pause at once. It
        /// answers nothing: a question that waits for the viewer (a payment, the Shields Window, the Handoff Screen) stays
        /// as it is. Reporting the state it already has changes nothing.
        /// </summary>
        public void SetSpeedUpHeld(bool held)
        {
            if (held == _speedUpHeld) return;
            _speedUpHeld = held;
            Refresh();
        }

        /// <summary>Closes what the player inspects, then submits <paramref name="commands"/> (see <see cref="Execute"/>).</summary>
        private void Submit(params Command[] commands)
        {
            CloseInspected();
            var step = CurrentStep;
            if (step != null && !commands.All(step.Allows))
            {
                _rejection = $"Not now: {step.Coach}";
                _coachRefusals++;
                Refresh();
                return;
            }
            if (Execute(commands) && step != null) FinishTutorialStepIfMet(step);
        }

        /// <summary>
        /// Opens the next step of the Tutorial Game once the Human Player made <paramref name="step"/>'s move and its goal, if it
        /// has one, is met; after the last step the Tutorial Game is complete.
        /// </summary>
        private void FinishTutorialStepIfMet(TutorialStep step)
        {
            if (step.Goal != null && !step.Goal(_game.ViewFor(_firstHuman.Value))) return;
            _tutorialStep++;
            Refresh();
        }

        /// <summary>Submits <paramref name="commands"/> in order, stopping at the first GameCore refuses, and shows the events of those it accepted together. Whether all were accepted.</summary>
        private bool Execute(params Command[] commands)
        {
            ClearPlay();
            var events = new List<GameEvent>();
            var accepted = true;
            foreach (var command in commands)
            {
                var before = Spectating ? null : TableFigures.Of(_game.ViewFor(command.Player));
                var result = _game.Execute(command);
                _rejection = result.RejectionReason;
                if (!result.Accepted)
                {
                    accepted = false;
                    break;
                }
                if (before != null) RecordBeforeAfter(result.Events, before, command.Player);
                _recapClosed[command.Player.Index] = true;
                events.AddRange(result.Events);
                if (command is PayDebt && command.Player == _timedOutPayer)
                    foreach (var payment in result.Events.OfType<PaymentMade>().Where(p => p.Payer == command.Player)) _payments.MarkTimedOut(payment);
            }
            if (events.Count > 0)
            {
                // A payment of a payer ahead of the viewer leaves what the viewer chose on the sheet, and the time it has taken, alone.
                if (!_early.IsOpen)
                {
                    _chosen.Clear();
                    _decisionTime = 0f;
                }
                if (events.OfType<TurnStarted>().Any()) _turnTime = 0f;
                Show(events);
            }
            Refresh();
            return accepted;
        }

        private void RecordBeforeAfter(IReadOnlyList<GameEvent> events, TableFigures before, PlayerId commandPlayer)
        {
            TableFigures after = null;
            foreach (var gameEvent in events)
            {
                var target = MovePhrasing.TakenFrom(gameEvent);
                if (target == null) continue;

                after ??= TableFigures.Of(_game.ViewFor(commandPlayer));
                var line = new MovePhrasing(target, _names).BeforeAfter(gameEvent.SeenBy(target.Value), before, after);
                if (line != null) _beforeAfterLines.Add(gameEvent, line);
            }
        }

        /// <summary>
        /// Hands <paramref name="events"/> to the screen to play as the viewer may see them, and keeps them for every
        /// player not looking at the screen (everyone while the Handoff Screen hides the game) until they take it. What
        /// players missed before is dropped when a Human Player's turn ends, so the AI Players' turns since are kept.
        /// </summary>
        private void Show(IReadOnlyList<GameEvent> events)
        {
            RecordWinningMove(events);
            foreach (var started in events.OfType<TurnStarted>())
            {
                Array.Clear(_handPeak, 0, _handPeak.Length);
                _recapClosed[started.Player.Index] = false;
            }
            _payments.Record(events, _game.PendingDecision, ActionsToResolve);
            _answeredAtScreen = HumanAtScreenWhoLostAPlanet(events);
            _playedPileOwners.Record(events);
            for (var i = 0; i < _moveLogs.Length; i++)
            {
                var seen = SeenBy(new PlayerId(i), events);
                _moveLogs[i].AddRange(seen.Select(e => Notifications.Describe(e, _names, _payments.IsTimedOut)).Where(line => line != null));
                _seenEvents[i].AddRange(seen);
            }

            if (events.OfType<TurnEnded>().Any(e => !IsAI(e.Player)))
                foreach (var unseen in _unseenEvents) unseen.Clear();

            var hidden = Hidden;
            for (var i = 0; i < _unseenEvents.Length; i++)
                if (hidden || i != Viewer.Index) _unseenEvents[i].AddRange(events);
            if (!hidden) Enqueue(SeenByViewer(events));
        }

        /// <summary>
        /// The Human Player at the screen when <paramref name="events"/> took a Planet or a Complete System from them (a steal,
        /// swap or invasion they let through), while the game is about to pass the screen to another Human Player: they see it
        /// resolve and its Action Summary before the Handoff Screen comes, as with an AI Player in the other seats. Null otherwise,
        /// and in the Spectator View, with open hands, with the Action Summary setting off and in a Tutorial Game.
        /// </summary>
        private PlayerId? HumanAtScreenWhoLostAPlanet(IReadOnlyList<GameEvent> events)
        {
            if (!_actionSummaryOn || _openHands || Spectating || _isTutorialGame || _game.Outcome != null || _atScreen is not { } answerer
                || IsAI(answerer) || Viewer == answerer)
                return null;
            var tookFromThem = events.Any(e => MovePhrasing.PlanetTakenFrom(e) == answerer);
            return tookFromThem ? answerer : (PlayerId?)null;
        }

        /// <summary><paramref name="events"/> as the viewer may see them; in the Spectator View, as they happened.</summary>
        private IReadOnlyList<GameEvent> SeenByViewer(IEnumerable<GameEvent> events) => SeenBy(Viewer, events);

        /// <summary><paramref name="events"/> as <paramref name="player"/> may see them; in the Spectator View, as they happened.</summary>
        private IReadOnlyList<GameEvent> SeenBy(PlayerId player, IEnumerable<GameEvent> events) =>
            Spectating ? events.ToArray() : events.Select(e => e.SeenBy(player)).ToArray();

        /// <summary>
        /// The <paramref name="viewer"/>'s Move Log as far as the screen has played it: the lines of the events still to
        /// play, the last ones in it, join once they have played. Empty while the game is hidden.
        /// </summary>
        private IReadOnlyList<string> PlayedMoveLog(PlayerId viewer, bool hidden)
        {
            if (hidden) return NoLines;
            var log = _moveLogs[viewer.Index];
            return log.Take(log.Count - LinesToPlay).ToArray();
        }

        /// <summary>
        /// The Last Move Tag of each player as <paramref name="viewer"/> sees it, from the events that have played on their
        /// screen: the events still to play, the last ones of what they may see, join once they have played (as the Move Log does).
        /// </summary>
        private IReadOnlyDictionary<PlayerId, SequencedTag> LastMoveTagsFor(PlayerId viewer)
        {
            var seen = _seenEvents[viewer.Index];
            var played = Math.Max(0, seen.Count - _eventsToPlay.Count);
            var cached = _lastMoveTags[viewer.Index];
            if (cached.Tags != null && cached.Played == played && cached.Seen == seen.Count) return cached.Tags;

            var tags = new MovePhrasing(Spectating ? (PlayerId?)null : viewer, _names).LastMoveTagsWithSequence(seen, played);
            _lastMoveTags[viewer.Index] = (played, seen.Count, tags);
            return tags;
        }

        /// <summary>
        /// The Turn Recap of <paramref name="viewer"/>: the opponents' moves and reshuffles that have played since the viewer's
        /// previous turn ended (or since the game started), once the viewer's turn has started and until they close it or
        /// play. Null when there are no entries, with the Action Summary setting off, in the Spectator View and in a Tutorial Game.
        /// </summary>
        private TurnRecap TurnRecapFor(PlayerId viewer)
        {
            if (!_actionSummaryOn || Spectating || _isTutorialGame || IsAI(viewer) || _game.Outcome != null
                || _recapClosed[viewer.Index] || _game.ActivePlayer != viewer)
                return null;

            var seen = _seenEvents[viewer.Index];
            var played = Math.Max(0, seen.Count - _eventsToPlay.Count);
            var cached = _turnRecaps[viewer.Index];
            if (cached.Played == played && played > 0) return cached.Recap;

            var since = 0;
            for (var i = played - 1; i >= 0 && since == 0; i--)
                if (seen[i] is TurnEnded ended && ended.Player == viewer) since = i + 1;
            var slice = seen.Skip(since).Take(played - since).ToArray();
            var turnStarted = slice.OfType<TurnStarted>().Any(e => e.Player == viewer);
            var recap = turnStarted ? TurnRecap.Of(new MovePhrasing(viewer, _names, _payments.IsTimedOut).RecapEntries(slice), viewer) : null;
            _turnRecaps[viewer.Index] = (played, recap);
            return recap;
        }

        /// <summary>
        /// The viewer closes the Turn Recap, by a click on it, its ×, or by picking up a hand card; it stays closed until their next
        /// turn starts. Takes effect while events play too, so a Redraw or a Settings round trip does not offer it again.
        /// </summary>
        public void DismissTurnRecap()
        {
            if (Screen.TurnRecap == null) return;
            _recapClosed[Screen.Viewer.Index] = true;
            Refresh();
        }

        /// <summary>How many of the last lines of every Move Log belong to the events still to play.</summary>
        private int LinesToPlay => _eventsToPlay.Count(e => Notifications.Describe(e, _names) != null);

        /// <summary>
        /// The summaries of the actions against <paramref name="viewer"/> among the events to play, each pointing at its line of
        /// their Move Log. None in the Spectator View or with the Action Summary setting off. The Move Log records the
        /// actions regardless of the setting.
        /// </summary>
        private IReadOnlyList<ActionSummary> SummariesToPlay(PlayerId viewer)
        {
            if (!_actionSummaryOn || Spectating || _eventsToPlay.Count == 0) return NoSummaries;
            return ActionSummaries.Of(_eventsToPlay, viewer, _names, _payments, _moveLogs[viewer.Index].Count - LinesToPlay,
                gameEvent => _beforeAfterLines.TryGetValue(gameEvent, out var line) ? line : null);
        }

        /// <summary>
        /// Adds <paramref name="events"/> to the queue to play; it plays fast while the speed-up key is held. Every
        /// intent is ignored while events play, so the queue is only still playing here when the session declined
        /// shields for a Human Player right after the command that asked them.
        /// </summary>
        private void Enqueue(IReadOnlyList<GameEvent> events)
        {
            _eventsToPlay = _eventsToPlay.Concat(events).ToArray();
            if (events.Count > 0) _alertsToPlay.AddRange(NewMatchPointArrivals());
        }

        /// <summary>
        /// The opponents who arrived at Match Point since the viewer last looked, as <see cref="MatchPointWatch"/> counts
        /// stretches. The Spectator View is told of every player, as it has no opponents of its own. None once the game is over.
        /// </summary>
        private IReadOnlyList<PlayerId> NewMatchPointArrivals()
        {
            if (_game.Outcome != null) return NoPlayers;
            var viewer = Viewer;
            var view = _game.ViewFor(viewer);
            var atMatchPoint = Enumerable.Range(0, _game.PlayerCount).Select(seat => new PlayerId(seat))
                .Where(player => (Spectating || player != viewer) && view.IsAtMatchPoint(player));
            return _matchPointWatch.Arrivals(Spectating ? _game.PlayerCount : viewer.Index, atMatchPoint);
        }

        /// <summary>
        /// The play menu a card in hand opens: its legal plays as <see cref="OptionsFor"/> has them, with each way to play
        /// it that is not legal now listed locked between the plays and the Vault entry, with its reason.
        /// </summary>
        private IReadOnlyList<MenuEntry> MenuFor(Card card, PlayerView view)
        {
            var legal = OptionsFor(card, view);
            var locked = LockedEntriesFor(card, view, _moves.PlaysOf(card));
            if (legal.Count == 0 || locked.Count == 0) return legal;
            return legal.Where(e => e.Option.Kind == PlayKind.Primary).Concat(locked)
                .Concat(legal.Where(e => e.Option.Kind == PlayKind.Vault)).ToArray();
        }

        /// <summary>
        /// The ways to play <paramref name="card"/> for what it does that none of its <paramref name="plays"/> offers, each
        /// as a locked entry with its reason in one plain sentence. A Planet, Crystal card, Bounty, Galactic Gala or Warp Jump
        /// has no such way: whenever it can be played at all, each of its entries can.
        /// </summary>
        private List<MenuEntry> LockedEntriesFor(Card card, PlayerView view, IReadOnlyList<Command> plays)
        {
            var locked = new List<MenuEntry>();
            var definition = card.Definition;
            var me = view.ActivePlayer;
            var mine = view.Tables[me];
            var theirs = view.Tables.Where(t => !t.Key.Equals(me)).SelectMany(t => t.Value).ToArray();

            void Lock(string label, string reason) => locked.Add(new MenuEntry(label, PlayKind.Primary, reason));

            if (definition.Kind == CardKind.RoguePlanet)
            {
                if (!plays.OfType<PlacePlanet>().Any(p => p.System != null))
                    Lock("Place in a Star System", "No Planet of yours has room for a Rogue Planet.");
                return locked;
            }
            if (definition.Kind == CardKind.RegionalTaxLevy)
            {
                if (!plays.OfType<PlayTaxLevy>().Any())
                    Lock("Charge every opponent Tax", $"No {string.Join(" or ", definition.Systems.Select(s => StarSystems.Get(s).Name))} on your table yet.");
                return locked;
            }
            if (definition.Kind == CardKind.UniversalTaxLevy)
            {
                if (!plays.OfType<PlayTaxLevy>().Any()) Lock("Charge a player Tax", "You have no Planet on your table to charge Tax for.");
                return locked;
            }

            switch (definition.ActionType)
            {
                case ActionType.SpySatellite when !plays.OfType<PlaySpySatellite>().Any():
                    Lock("Steal a Planet", "No opponent has a Planet outside a Complete System.");
                    break;
                case ActionType.PlanetSwap when !plays.OfType<PlayPlanetSwap>().Any():
                    Lock("Swap Planets", mine.Count == 0 ? "You have no Planet to give."
                        : theirs.Any(g => !g.IsComplete && g.Cards.Any(c => c.Definition.Kind != CardKind.RoguePlanet))
                            ? "You have no Planet you can give." : "No opponent has a Planet outside a Complete System.");
                    break;
                case ActionType.SystemInvasion when !plays.OfType<PlaySystemInvasion>().Any():
                    Lock("Invade a Complete System", "No opponent has a Complete System.");
                    break;
                case ActionType.SpaceStation when !plays.OfType<PlaceAddOn>().Any():
                    Lock("Place on a Complete System", mine.Any(g => g.IsComplete) ? "Every Complete System of yours that can take a Space Station has one."
                        : "You have no Complete System yet.");
                    break;
                case ActionType.OrbitalColony when !plays.OfType<PlaceAddOn>().Any():
                    Lock("Place on a Space Station", mine.Any(g => g.SpaceStation != null) ? "Every Space Station of yours already has an Orbital Colony."
                        : "You have no Space Station yet.");
                    break;
                case ActionType.DoubleTax:
                    Lock("Play with a Tax Levy", view.Hand.Any(c => c.Definition.Kind == CardKind.RegionalTaxLevy || c.Definition.Kind == CardKind.UniversalTaxLevy)
                        ? LevyForDoubleTaxReason() : "You have no Tax Levy in hand.");
                    break;
                case ActionType.RaiseShields:
                    Lock("Raise Shields", "Only in answer to an action played against you.");
                    break;
            }
            return locked;
        }

        /// <summary>
        /// Why a Double Tax in hand cannot be played alone while a Tax Levy is in hand too: the one thing to do is to
        /// choose a Tax Levy first, unless the plays left leave no room for a Double Tax beside it, or no Tax Levy can be played now.
        /// </summary>
        private string LevyForDoubleTaxReason()
        {
            var levies = _moves.Commands.OfType<PlayTaxLevy>().ToArray();
            if (levies.Any(l => l.DoubleTaxCardIds.Count > 0)) return "Choose a Tax Levy first";
            return levies.Length > 0 ? "The Tax Levy and each Double Tax use a play." : "No Tax Levy in hand can be played yet.";
        }

        /// <summary>The Tax Levies in hand a Double Tax could go with, while the menu of a Double Tax is open; none otherwise.</summary>
        private IEnumerable<int> LeviesToLightForDoubleTax(PlayerView view)
        {
            if (_step != Step.Menu || !view.Hand.Any(c => c.InstanceId == _selectedCard && c.Definition.ActionType == ActionType.DoubleTax))
                return NoCards;
            return _moves.Commands.OfType<PlayTaxLevy>().Where(l => l.DoubleTaxCardIds.Count > 0).Select(l => l.CardId).Distinct().ToArray();
        }

        /// <summary>
        /// The menu of a card in hand, from its legal plays: into each Star System it fits and as an action, then into
        /// the Vault last, so the plays that use the card for what it does come first. A Planet or Dual Planet also offers
        /// each Star System on an Unassigned Rogue Planet, where its Planet Group has room for one. A Rogue Planet offers
        /// to lie unassigned, and one entry that goes on to choosing among the Star
        /// Systems where a Planet has room for it; a Bounty offers one that goes on to choosing the player, and a Tax Levy
        /// one that goes on to choosing the Star System (and the player, for a Universal Tax Levy). An add-on offers each
        /// Star System whose Complete System can take it. A Spy Satellite goes on to choosing the Planet to take, a Planet
        /// Swap the Planet to take and then the one to give, a System Invasion the Complete System to take, by any of its
        /// cards.
        /// </summary>
        private IReadOnlyList<MenuEntry> OptionsFor(Card card, PlayerView view)
        {
            var plays = _moves.PlaysOf(card);
            var options = new List<MenuEntry>();

            var placements = plays.OfType<PlacePlanet>().ToList();
            if (card.Definition.Kind == CardKind.RoguePlanet)
            {
                options.AddRange(placements.Where(p => p.System == null).Select(p => new MenuEntry("Place unassigned", p)));
                var systems = placements.Where(p => p.System != null).Select(p => Target.Of(p.System.Value, p, "Place in")).ToArray();
                if (systems.Length > 0) options.Add(new MenuEntry("Place in a Star System", systems));
            }
            else
            {
                // In the order the Star Systems are printed on the card, each off and then on an Unassigned Rogue Planet.
                var printed = card.Definition.Systems.ToList();
                options.AddRange(placements.OrderBy(p => printed.IndexOf(p.System.Value)).ThenBy(p => p.OnUnassignedRoguePlanet)
                    .Select(p => new MenuEntry(
                        $"Place in {StarSystems.Get(p.System.Value).Name}{(p.OnUnassignedRoguePlanet ? " on an Unassigned Rogue Planet" : "")}", p)));
            }

            options.AddRange(plays.OfType<PlaceAddOn>().Select(p => new MenuEntry($"Place on {StarSystems.Get(p.System).Name}", p)));

            var actions = plays.OfType<PlayAction>().ToList();
            switch (card.Definition.ActionType)
            {
                case ActionType.WarpJump:
                    options.AddRange(actions.Select(p => new MenuEntry($"Draw {CoreInfo.CardsDrawnByWarpJump} cards", p)));
                    break;
                case ActionType.GalacticGala:
                    // Like Bounty and the Tax Levies, it asks to confirm before it charges anyone.
                    var gala = $"Charge every opponent {Crystals.Format(CoreInfo.GalacticGalaAmount)}";
                    options.AddRange(actions.Select(p => new MenuEntry(gala, new[] { Target.Confirm(p, gala) })));
                    break;
                case ActionType.Bounty when actions.Count > 0:
                    var amount = Crystals.Format(CoreInfo.BountyAmount);
                    options.Add(new MenuEntry($"Charge a player {amount}",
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
                options.Add(new MenuEntry(universal ? "Charge a player Tax" : "Charge every opponent Tax", systems));
            }

            var steals = plays.OfType<PlaySpySatellite>()
                .Select(p => Target.Of(new[] { p.PlanetId }, p, $"Steal {TheirPlanet(view, p.PlanetId)}")).ToArray();
            if (steals.Length > 0) options.Add(new MenuEntry("Steal a Planet", steals));

            var swaps = plays.OfType<PlayPlanetSwap>().GroupBy(p => p.TakenPlanetId).Select(taken => Target.Of(new[] { taken.Key },
                taken.Select(p => Target.Of(new[] { p.GivenPlanetId }, p,
                    $"Swap your {Notifications.PlanetName(Locate(view, p.GivenPlanetId).Card.Definition)} for {TheirPlanet(view, taken.Key)}"))
                    .ToArray())).ToArray();
            if (swaps.Length > 0) options.Add(new MenuEntry("Swap Planets", swaps));

            // Naming any Planet of a Complete System takes all of it, so each is offered once, by all of its cards.
            var invasions = plays.OfType<PlaySystemInvasion>().GroupBy(p => Locate(view, p.PlanetId).Group).Select(g =>
            {
                var owner = Locate(view, g.First().PlanetId).Owner;
                var cards = g.Key.Cards.Concat(g.Key.AddOns);
                return Target.Of(cards.Select(c => c.InstanceId).ToArray(), g.First(),
                    $"Invade {_names[owner.Index]}'s {StarSystems.Get(g.Key.System).Name}");
            }).ToArray();
            if (invasions.Length > 0) options.Add(new MenuEntry("Invade a Complete System", invasions));

            options.AddRange(plays.OfType<PlayToVault>()
                .Select(p => new MenuEntry($"Put in Vault ({Crystals.Format(card.Definition.CashValue)})", p, PlayKind.Vault)));
            return options;
        }

        /// <summary>A Planet on an opponent's Table as a sentence names it with its owner, such as "Player 2's Orion Planet".</summary>
        private string TheirPlanet(PlayerView view, int planetId)
        {
            var place = Locate(view, planetId);
            return $"{_names[place.Owner.Index]}'s {Notifications.PlanetName(place.Card.Definition)}";
        }

        /// <summary>Whose Table holds the card, a Planet or an add-on, and in which Planet Group.</summary>
        private static (PlayerId Owner, PlanetGroup Group, Card Card) Locate(PlayerView view, int cardId)
        {
            foreach (var table in view.Tables)
                foreach (var group in table.Value)
                    foreach (var card in group.Cards.Concat(group.AddOns))
                        if (card.InstanceId == cardId) return (table.Key, group, card);
            throw new ArgumentException($"Card {cardId} is on no Table.", nameof(cardId));
        }

        /// <summary>
        /// Takes <paramref name="target"/> for the play being made: goes on to the targets it leads to, or to confirming.
        /// A Tax Levy to confirm offers the Double Taxes in hand, as many as the plays left allow.
        /// </summary>
        private void Pick(Target target)
        {
            if (_choosingForDrop && !CanAddDoubleTax && target.Then == null && target.Command != null)
            {
                Submit(target.Command);
                return;
            }
            if (target.Then != null)
            {
                ChooseTarget(target.Then);
                return;
            }
            _toConfirm = target;
            _step = Step.Confirming;
        }

        /// <summary>
        /// Once the card being played is a Tax Levy, whose Star System, player or confirmation is chosen next, takes
        /// the Double Taxes in hand to choose from at every one of those steps, as many as the plays left allow.
        /// </summary>
        private void BeginLevyIfChosen()
        {
            if (_levyInProgress || _selectedCard == null) return;
            var hand = Screen.View.Hand;
            var levy = hand.FirstOrDefault(c => c.InstanceId == _selectedCard
                && (c.Definition.Kind == CardKind.RegionalTaxLevy || c.Definition.Kind == CardKind.UniversalTaxLevy));
            if (levy == null) return;
            _levyInProgress = true;
            _doubleTaxes = hand.Where(c => c.Definition.ActionType == ActionType.DoubleTax).ToArray();
            _maxDoubleTaxes = _moves.PlaysOf(levy).OfType<PlayTaxLevy>().Select(l => l.DoubleTaxCardIds.Count).DefaultIfEmpty(0).Max();
        }

        /// <summary>Whether the Tax Levy being played can take a Double Tax from the hand, so its confirm step has a choice to offer.</summary>
        private bool CanAddDoubleTax => _levyInProgress && _maxDoubleTaxes > 0;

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
        /// While the Star System of a Tax Levy is being chosen, what each choice would charge: the Tax the Star System
        /// demands of the viewer now, Add-ons included and doubled by each Double Tax chosen so far, to every opponent for
        /// a Regional Tax Levy or to one for a Universal Tax Levy. Empty for any other choice.
        /// </summary>
        private IReadOnlyList<SystemTaxOffer> SystemTaxOffers(PlayerView view, PlayerId viewer)
        {
            var offers = new List<SystemTaxOffer>();
            foreach (var target in _targets)
            {
                if (target.System == null) continue;
                TaxPayers payers;
                if (target.Command is PlayTaxLevy) payers = TaxPayers.EveryOpponent;
                else if (target.Then != null && target.Then.Count > 0 && target.Then.All(t => t.Command is PlayTaxLevy)) payers = TaxPayers.OneOpponent;
                else continue;
                offers.Add(new SystemTaxOffer(target.System.Value, view.TaxLevyAmount(viewer, target.System.Value, _chosen.Count), payers, _chosen.Count));
            }
            return offers.OrderByDescending(offer => offer.Tax).ToArray();
        }

        private IReadOnlyList<PlayerPaymentOffer> PlayerPaymentOffers(PlayerView view)
        {
            var offers = new List<PlayerPaymentOffer>();
            var isBounty = view.Hand.Any(c => c.InstanceId == _selectedCard && c.Definition.ActionType == ActionType.Bounty);
            foreach (var target in _targets)
            {
                if (!(target.Player is PlayerId player)) continue;
                int owed;
                if (target.Command is PlayTaxLevy levy)
                    owed = view.TaxLevyAmount(levy.Player, levy.System, _chosen.Count);
                else if (isBounty && target.Command is PlayAction)
                    owed = CoreInfo.BountyAmount;
                else
                    continue;

                var tableValue = _game.PayableCards(player).Sum(c => c.Definition.CashValue);
                offers.Add(new PlayerPaymentOffer(player, owed, Math.Min(owed, tableValue)));
            }
            return offers;
        }

        private bool BountyAgainstNothing(PlayerView view) => _step == Step.Confirming
            && _toConfirm.Command is PlayAction action && action.Target != null
            && view.Hand.First(c => c.InstanceId == action.CardId).Definition.ActionType == ActionType.Bounty
            && _game.PayableCards(action.Target.Value).Count == 0;

        private MovePlanet DualMoveToConfirm(PlayerView view) => _step == Step.Confirming
            && _toConfirm.Command is MovePlanet move
            && view.Tables[view.Viewer].SelectMany(g => g.Cards)
                .Any(c => c.InstanceId == move.CardId && c.Definition.Kind == CardKind.DualPlanet) ? move : null;

        private string ConfirmationOutcome(PlayerView view)
        {
            if (BountyAgainstNothing(view))
                return $"{_names[((PlayAction)_toConfirm.Command).Target.Value.Index]} has nothing to pay: you collect {Crystals.Format(0)}.\nThe card and a play are still spent.";
            if (DualMoveToConfirm(view) == null) return null;
            var left = view.PlaysLeft - 1;
            return $"Uses 1 play · {left} {(left == 1 ? "play" : "plays")} left after.";
        }

        private IReadOnlyList<ConfirmationGroup> ConfirmationGroups(PlayerView view)
        {
            var move = DualMoveToConfirm(view);
            if (move == null) return null;
            var groups = view.Tables[view.Viewer];
            var source = groups.Single(g => g.Cards.Any(c => c.InstanceId == move.CardId));
            var after = _game.PreviewPlanetMove(move).Tables[view.Viewer];
            var sourceAfter = after.FirstOrDefault(g => g.Cards.Any(c => c.InstanceId != move.CardId && source.Cards.Contains(c)));
            var destination = after.Single(g => g.Cards.Any(c => c.InstanceId == move.CardId));
            return new[]
            {
                new ConfirmationGroup(source.System, source.Cards.Count, sourceAfter?.Cards.Count ?? 0),
                new ConfirmationGroup(destination.System, destination.Cards.Count - 1, destination.Cards.Count),
            };
        }

        /// <summary>
        /// While a Tax Levy waits to be confirmed, the Double Taxes that can be added to it or taken off: the ones added,
        /// and the others while the plays left allow more. Null otherwise.
        /// </summary>
        private IReadOnlyList<Card> DoubleTaxesToChoose => _levyInProgress && PastMenu
            ? _doubleTaxes.Where(c => _chosen.Contains(c.InstanceId) || _chosen.Count < _maxDoubleTaxes).ToArray()
            : null;

        /// <summary>The cards the open discard prompt or Payment Ledger chooses from, or the Double Taxes a Tax Levy can take; null without either.</summary>
        private IReadOnlyList<Card> Choosable => _moves?.Discard?.Cards ?? PaymentToMake?.Cards ?? DoubleTaxesToChoose;

        /// <summary>
        /// The payment the viewer chooses the cards for: the one they owe, or the one letting a demand through leads to
        /// while they can still raise shields against it instead; while the payers ahead of them are asked, the one they prepare on the
        /// Payment Sheet (<see cref="EarlyPaymentState.Choice"/>). Null without any.
        /// </summary>
        private PaymentChoice PaymentToMake => _moves?.Payment ?? _moves?.PaymentOnDecline ?? _early.Choice;

        /// <summary>
        /// Whether the Shields Window is open: the Human Player at the screen answers an action in a Shield Chain, and
        /// letting it through demands no payment from them. They need not hold a Raise Shields.
        /// </summary>
        private bool ShieldsWindowOpen => _moves != null && _game.PendingDecision is ShieldDecision && _moves.PaymentOnDecline == null;

        /// <summary>Whether the play in progress is past its menu: a target is being chosen or the play waits to be confirmed.</summary>
        private bool PastMenu => _step == Step.ChoosingTarget || _step == Step.Confirming;

        private IEnumerable<MovePlanet> MovesOf(int cardId) => _moves.Commands.OfType<MovePlanet>().Where(m => m.CardId == cardId);

        /// <summary>
        /// Goes on to choosing among <paramref name="targets"/>, or straight on when there is only one. Cards to choose
        /// that are all on one opponent's Table open it.
        /// </summary>
        private void ChooseTarget(IReadOnlyList<Target> targets, bool pickSingle = true)
        {
            BeginLevyIfChosen();
            _options = NoEntries;
            _targets = targets;
            _step = Step.ChoosingTarget;
            if (targets.Any(t => t.Cards.Count > 0))
            {
                _picks = new int?[StepCount(targets)];
                PickSingleChoices(0);
                ConfirmOnceAllPicked();
            }
            else if (pickSingle && targets.Count == 1) Pick(targets[0]);
        }

        /// <summary>How many targets one after another a play whose targets are cards picks: two for a Planet Swap, one otherwise.</summary>
        private static int StepCount(IReadOnlyList<Target> targets)
        {
            var next = targets.Where(t => t.Then != null).SelectMany(t => t.Then).ToArray();
            return 1 + (next.Length > 0 ? StepCount(next) : 0);
        }

        /// <summary>
        /// The targets to choose from at <paramref name="step"/> of a play whose targets are cards: those the target
        /// picked at the step before leads to or, while none is picked there, any of them could lead to, once each.
        /// </summary>
        private IReadOnlyList<Target> CardTargetsAt(int step)
        {
            var targets = _targets;
            for (var before = 0; before < step; before++)
            {
                var picked = PickedAt(before, targets);
                // The targets at a step have no card in common, so one card tells them apart.
                targets = picked != null ? picked.Then
                    : targets.SelectMany(t => t.Then).GroupBy(t => t.Cards.First()).Select(g => g.First()).ToArray();
            }
            return targets;
        }

        private Target PickedAt(int step, IReadOnlyList<Target> choices) =>
            _picks[step] is int card ? choices.FirstOrDefault(t => t.Cards.Contains(card)) : null;

        private Target PickedAt(int step) => PickedAt(step, CardTargetsAt(step));

        /// <summary>
        /// Whether the cards of <paramref name="step"/> can be clicked: every step before it has a target picked, or it
        /// has one of its own to switch or clear.
        /// </summary>
        private bool IsClickable(int step) => _picks[step] != null || _picks.Take(step).All(p => p != null);

        /// <summary>
        /// The player clicks a card of a target of the play being made: the target is unpicked when it was the one
        /// picked at its step, and picked there otherwise, unpicking a later step's target the new one does not lead to.
        /// </summary>
        private void PickCard(int cardId)
        {
            for (var step = 0; step < _picks.Length; step++)
            {
                if (!IsClickable(step)) continue;
                var target = CardTargetsAt(step).FirstOrDefault(t => t.Cards.Contains(cardId));
                if (target == null) continue;
                var unpicked = PickedAt(step) == target;
                _picks[step] = unpicked ? (int?)null : cardId;
                for (var later = step + 1; later < _picks.Length; later++)
                    if (_picks[later] != null && PickedAt(later) == null) _picks[later] = null;
                if (!unpicked) PickSingleChoices(step + 1);
                ConfirmOnceAllPicked();
                Refresh();
                return;
            }
        }

        /// <summary>
        /// Picks the target of each step from <paramref name="first"/> on that has only one to choose from, while the
        /// steps before it have theirs.
        /// </summary>
        private void PickSingleChoices(int first)
        {
            for (var step = first; step < _picks.Length && _picks.Take(step).All(p => p != null); step++)
            {
                if (_picks[step] != null) continue;
                var choices = CardTargetsAt(step);
                if (choices.Count != 1) return;
                _picks[step] = choices[0].Cards.First();
            }
        }

        /// <summary>A play whose targets are cards waits to be confirmed once every step has a target picked, and goes back to choosing otherwise.</summary>
        private void ConfirmOnceAllPicked()
        {
            var complete = _picks.All(p => p != null);
            _toConfirm = complete ? PickedAt(_picks.Length - 1) : null;
            _step = complete ? Step.Confirming : Step.ChoosingTarget;
        }

        /// <summary>The cards of the targets picked so far for a play whose targets are cards; empty for any other play.</summary>
        private IReadOnlyCollection<int> TargetedCards =>
            Enumerable.Range(0, _picks.Length).Select(PickedAt).Where(t => t != null).SelectMany(t => t.Cards).ToArray();

        /// <summary>
        /// The cards that pick a target of the play being made: for a play whose targets are cards, those of the
        /// targets at each step whose cards can be clicked, other than the ones picked.
        /// </summary>
        private IReadOnlyCollection<int> TargetCards
        {
            get
            {
                if (_picks.Length == 0) return _step == Step.ChoosingTarget ? _targets.SelectMany(t => t.Cards).ToArray() : NoTargetCards;
                return Enumerable.Range(0, _picks.Length).Where(IsClickable).SelectMany(CardTargetsAt).SelectMany(t => t.Cards)
                    .Except(TargetedCards).ToArray();
            }
        }

        /// <summary>The first step of a play whose targets are cards with no target picked; null when every step has one.</summary>
        private int? StepToPick => Enumerable.Range(0, _picks.Length).Where(step => _picks[step] == null).Cast<int?>().FirstOrDefault();

        private void ClearPlay()
        {
            // Double Taxes added to the play go with it; the cards chosen in a discard or payment stay chosen.
            if (_step != Step.Idle) _chosen.Clear();
            _step = Step.Idle;
            _choosingForDrop = false;
            _levyInProgress = false;
            _doubleTaxes = NoHandCards;
            _maxDoubleTaxes = 0;
            _selectedCard = null;
            _options = NoEntries;
            _targets = NoTargets;
            _toConfirm = null;
            _picks = NoPicks;
            _notice = null;
        }

        private void Refresh()
        {
            var viewer = Viewer;
            var hidden = Hidden;
            if (!hidden && !IsAI(viewer)) _atScreen = viewer;
            var view = hidden ? null : _game.ViewFor(viewer);
            var waitingOnAI = WaitingOnAI;
            var playing = _eventsToPlay.Count > 0;
            var tutorialComplete = TutorialIsComplete;
            var inputLocked = playing || waitingOnAI != null || tutorialComplete || _summaryHeld;
            var aiStepDue = waitingOnAI != null && !hidden && !playing && !tutorialComplete;
            var aiThinking = _aiThinking = _aiThinking && aiStepDue;
            // Only the Human Player a decision waits on has moves, and only they see the game.
            _moves = inputLocked || hidden ? null : OpenMoves(_game.LegalMoves());
            _early.Choice = hidden ? null : EarlyPaymentOf(viewer, waitingOnAI != null, playing);
            var winningHint = WinningHint.Of(view, viewer, hidden ? NoHandCards : view.Hand, _moves);
            // An AI Player's decision is theirs to answer: the viewer gets no panel for it.
            var decision = hidden || waitingOnAI != null || _answeredAtScreen != null ? null : view.PendingDecision;

            var discard = _moves?.Discard;
            var payment = PaymentToMake;
            var canEndTurn = _moves != null && _moves.Commands.OfType<EndTurn>().Any();
            // The Hand limit (ADR 0007) leaves End Turn out of the legal moves: the button stays pressable, to warn.
            var playsLeft = _moves != null && view.ActivePlayer == viewer && _game.PendingDecision == null ? view.PlaysLeft : (int?)null;
            var cardsToPlayFirst = _moves != null ? _game.CardsToPlayBeforeEndingTurn(viewer) : 0;
            var endTurnBlocked = cardsToPlayFirst > 0;
            var shieldsWindow = ShieldsWindowOpen;
            // A window that opens starts its time from nothing: nothing counted while the events leading to it played or a Handoff Screen waited.
            if (shieldsWindow && !_shieldsWindowOpen) _shieldsWindowTime = 0f;
            _shieldsWindowOpen = shieldsWindow;
            var shieldsWindowLimit = shieldsWindow ? ShieldsWindowLimit : null;
            var canRaiseShields = _moves != null && _moves.Commands.OfType<PlayRaiseShields>().Any();
            var shield = decision as ShieldDecision;
            var canConfirm = _step == Step.Confirming
                || (discard != null && _chosen.Count == discard.Count)
                || (payment != null && !(_early.IsOpen && _early.Locked) && payment.Accepts(ChosenCards));
            var choosing = _step == Step.ChoosingTarget;
            var targetCards = TargetCards;
            var systems = choosing ? _targets.Where(t => t.System != null).Select(t => t.System.Value).ToArray()
                : (IReadOnlyCollection<StarSystemId>)NoSystems;
            var canSelectUnassigned = choosing && _targets.Any(t => t.Unassigned);
            var joinsUnassignedRoguePlanet = systems.Count > 0 &&
                _targets.All(t => t.Command is PlacePlanet { OnUnassignedRoguePlanet: true });
            var targetText = joinsUnassignedRoguePlanet ? "Place on the Unassigned Rogue Planet in:"
                : choosing && targetCards.Count > 0 ? TargetText(view) : null;
            var moveLog = PlayedMoveLog(viewer, hidden);
            _timed = Timed(hidden || _answeredAtScreen != null);
            var tip = TipToShow(view, viewer, hidden, playing, shieldsWindow, payment != null);

            var summaries = hidden ? null : SummariesToPlay(viewer);
            var ledgersToPlay = hidden ? null : _payments.LedgersOf(_eventsToPlay);
            var openLedger = _payments.Open(viewer, payment != null ? ChosenCards : NoHandCards);
            var received = hidden ? NoReceived : ReceivedBy(viewer, ledgersToPlay, openLedger);
            var vault = hidden ? NoVaultCards : view.Vaults[viewer].OrderByDescending(c => c.Definition.CashValue).ToArray();

            var hand = hidden ? NoHandCards : UpdateHandOrder(view);
            _handPeak[viewer.Index] = Math.Max(_handPeak[viewer.Index], hand.Count);

            Screen = new ScreenModel(viewer, view, _names, _difficulties,
                hidden ? NoOpponents : OpponentTables(view, LastMoveTagsFor(viewer)),
                received.Count == 0 ? vault : vault.Where(c => !received.Contains(c.InstanceId)).ToArray(),
                hand,
                _autoSorts[viewer.Index],
                SelectableCards(view),
                _selectedCard,
                _step == Step.Menu ? _options.Select(o => o.Option).ToArray() : NoOptions,
                systems,
                canSelectUnassigned,
                choosing ? _targets.Where(t => t.Player != null).Select(t => t.Player.Value).ToArray() : NoPlayers,
                _step == Step.Confirming ? Confirmation(view) : null,
                _chosen.ToArray(),
                targetCards,
                TargetedCards,
                targetText,
                !hidden && _playedPileOpen ? view.PlayedPile : null,
                moveLog,
                canEndTurn,
                canConfirm,
                shieldsWindow,
                canRaiseShields,
                shield != null ? PromptFor(view, shield) : null,
                _step != Step.Idle || (!hidden && Inspecting),
                hidden ? $"Pass the screen to {_names[viewer.Index]}."
                    : waitingOnAI != null ? ""
                    : Prompt(view),
                PanelFor(decision, _moves),
                decision == null ? null : PanelText(view),
                shieldsWindowLimit - _shieldsWindowTime,
                _timed is { } timed ? SecondsLeft(timed) : (int?)null,
                _eventsToPlay, playing && _speedUpHeld && _game.Outcome?.Ending != GameEnding.ThreeCompleteSystems
                    ? PlaybackSpeed.Fast : PlaybackSpeed.Normal, hidden, inputLocked, _rejection,
                playing ? null : WinnerScreenFor(view),
                waitingOnAI,
                aiStepDue,
                aiThinking,
                Spectating ? Enumerable.Range(0, _game.PlayerCount).Select(seat => new PlayerId(seat))
                    .ToDictionary(p => p, p => _game.ViewFor(p).Hand) : null,
                hidden ? null : DropZonesOf(view),
                hidden ? null : FloorColumn.Of(view, viewer, received),
                ledgersToPlay,
                // Shown on the Handoff Screen too, in the form every viewer may see: no one's chosen cards, only what is paid.
                openLedger,
                hidden ? null : _playedPileOwners.TopOwner(view.PlayedPile),
                turnTimeLimit: _timed?.Limit,
                turnTimerExpirations: _turnTimerExpirations,
                winningHint: winningHint,
                choiceSide: hidden ? CardChoiceSide.Neither : ChoiceSideFor(view),
                usableSpecialCards: UsableSpecialCards(view, canRaiseShields),
                playsLeft: playsLeft,
                endTurnBlocked: endTurnBlocked,
                cardsToPlayFirst: cardsToPlayFirst,
                notice: endTurnBlocked ? _notice : null,
                endTurnRefusals: _endTurnRefusals,
                handPeakThisTurn: _handPeak[viewer.Index],
                receivedCards: received,
                floorOnArrival: hidden ? null : FloorColumn.Of(view, viewer),
                vaultOnArrival: vault,
                confirmationOutcome: ConfirmationOutcome(view),
                confirmLabel: BountyAgainstNothing(view) ? "CHARGE ANYWAY" : DualMoveToConfirm(view) != null ? "MOVE" : "CONFIRM",
                confirmationGroups: ConfirmationGroups(view),
                summariesToPlay: summaries,
                matchPointAlerts: hidden ? null : _alertsToPlay.ToArray(),
                aiStepInstant: aiStepDue && !aiThinking && (_speedUpHeld || _game.LegalMoves().HasSingleOption),
                tip: tip,
                coach: CurrentStep is TutorialStep open && !hidden && !playing && waitingOnAI == null ? new CoachNote(open.Coach, _tutorialStep + 1, _tutorial.Steps.Count) : null,
                tutorialComplete: tutorialComplete && !playing,
                systemTaxOffers: choosing && !hidden ? SystemTaxOffers(view, viewer) : null,
                confirmationHint: ConfirmationHintFor(view),
                raiseShieldsDisabledReason: RaiseShieldsDisabledReason(view, shield, canRaiseShields),
                playerPaymentOffers: choosing && !hidden ? PlayerPaymentOffers(view) : null,
                turnRecap: hidden ? null : TurnRecapFor(viewer),
                coachRefusals: _coachRefusals,
                holdsForActionSummary: _summaryHeld || (_answeredAtScreen != null && summaries?.Count > 0),
                shieldsWindowTimeLimit: shieldsWindowLimit,
                earlyPayment: !_early.IsOpen ? null : new EarlyPayment(_early.Locked, _early.LockedByTimer, _early.ShieldsHeld,
                    view.Hand.Any(c => c.Definition.ActionType == ActionType.RaiseShields), _payments.AskedNow));

            MakeHeldChoice();
            EndTurnIfNothingElseLeft();
        }

        /// <summary>The moves the Human Player may make now: all that are legal, or in a Tutorial Game those the current step allows.</summary>
        private LegalMoves OpenMoves(LegalMoves legal) => CurrentStep is TutorialStep step ? legal.Restrict(step.Allows) : legal;

        /// <summary>
        /// The Tip the screen shows: the one already showing, or the first one due that was not shown before, which is marked seen
        /// now. None without <see cref="Tips"/>, with Tips off, in a Tutorial Game, in the Spectator View, for an AI Player's
        /// screen, while the game is hidden or over, while events play or the viewer cannot act yet. A Tip not shown because
        /// another is up is shown once that one closes, as long as it is still due.
        /// </summary>
        private Tip? TipToShow(PlayerView view, PlayerId viewer, bool hidden, bool playing, bool shieldsWindow, bool paying)
        {
            if (_tips == null || !_tips.On || _isTutorialGame || Spectating || hidden || IsAI(viewer) || _game.Outcome != null)
                return _tip = null;
            if (_tip != null) return _tip;
            if (playing || _moves == null) return null;
            var happening = new List<Tip>();
            if (shieldsWindow) happening.Add(Tip.ShieldsWindow);
            if (paying) happening.Add(Tip.FirstPayment);
            if (Enumerable.Range(0, _game.PlayerCount).Any(seat => seat != viewer.Index && view.IsAtMatchPoint(new PlayerId(seat))))
                happening.Add(Tip.MatchPoint);
            if (view.Hand.Count > CoreInfo.MaxHandSizeAtTurnEnd) happening.Add(Tip.HandLimit);
            if (view.Hand.Any(c => c.Definition.Kind == CardKind.DualPlanet)) happening.Add(Tip.DualPlanet);
            if (view.Hand.Any(c => c.Definition.Kind == CardKind.RoguePlanet)) happening.Add(Tip.RoguePlanet);
            var due = happening.Where(t => !_tips.IsSeen(t)).Cast<Tip?>().FirstOrDefault();
            if (due == null) return null;
            _tips.MarkSeen(due.Value);
            _tipTime = 0f;
            return _tip = due;
        }

        /// <summary>
        /// The ids of the cards <paramref name="viewer"/> receives from the Payment Ledgers being played or still open: what
        /// every payer of a demand gave them, which stays in the Ledger, out of their Floor and Vault, until it closes.
        /// </summary>
        private static HashSet<int> ReceivedBy(PlayerId viewer, IReadOnlyList<PaymentLedger> playing, PaymentLedger open)
        {
            var received = new HashSet<int>();
            var ledgers = playing == null ? new List<PaymentLedger>() : new List<PaymentLedger>(playing);
            if (open != null) ledgers.Add(open);
            foreach (var ledger in ledgers)
            {
                if (ledger.Creditor != viewer) continue;
                foreach (var row in ledger.Rows)
                    if (row.Event != null)
                        foreach (var card in row.Given) received.Add(card.InstanceId);
            }
            return received;
        }

        /// <summary>
        /// The payment the viewer prepares on the Payment Sheet while GameCore still asks the payers ahead of them: what they owe the open
        /// demand and the cards they may pay with. Null when they owe it already and GameCore asks them now, when they are not among those
        /// still waiting, when they have nothing to pay with, and when no Human Player has the screen to pay on (a Tutorial Game, the
        /// Spectator View, a held Action Summary). Forgets what was held for a demand that is over.
        /// The sheet that is open stays open, with what was chosen on it and the time it has run, while the payments of the payers
        /// ahead play (<paramref name="playing"/>), even the one right before the viewer's own turn to pay; one not open yet waits for
        /// the events that played the charge to finish.
        /// </summary>
        private PaymentChoice EarlyPaymentOf(PlayerId viewer, bool waitingOnAI, bool playing)
        {
            var demand = _payments.OpenDemand ?? 0;
            if (demand != _early.Demand) _early.Begin(demand);
            var payerAheadPlaying = playing && _payments.AskedNow == viewer;
            if (!(waitingOnAI || payerAheadPlaying) || Spectating || IsAI(viewer) || _tutorial != null || _summaryHeld || _answeredAtScreen != null
                || _game.Outcome != null || (playing && !_early.Opened))
                return null;
            var owed = payerAheadPlaying ? _payments.OwedWhenAsked(viewer) : _payments.OwedWhileWaiting(viewer);
            if (owed == null || _game.PayableCards(viewer).Count == 0) return null;
            _early.Opened = true;
            return _game.PaymentChoiceFor(viewer, owed.Value);
        }

        /// <summary>
        /// Once GameCore asks the viewer to pay, makes what they held on the Payment Sheet: the Raise Shields they chose, or the payment
        /// they locked in (with the note of a payment the Turn Timer made when it ran out). What cannot be made as it was held, because the
        /// card or the amount changed, is dropped and left to the viewer.
        /// </summary>
        private void MakeHeldChoice()
        {
            if (!_early.HoldsChoice) return;
            if (_moves == null || (_moves.Payment ?? _moves.PaymentOnDecline) is not PaymentChoice payment) return;
            var viewer = Screen.Viewer;
            var raise = _early.ShieldsHeld ? _moves.Commands.OfType<PlayRaiseShields>().FirstOrDefault() : null;
            var pay = _early.Locked && payment.Accepts(ChosenCards) ? _early.LockedByTimer : (bool?)null;
            _early.ForgetHeld();
            if (raise != null) Submit(raise);
            else if (pay == true) SubmitTimedOutPayment(PayCommands(viewer, _chosen.ToArray()));
            else if (pay == false) Submit(PayCommands(viewer, _chosen.ToArray()));
        }

        /// <summary>What paying with <paramref name="cards"/> submits: the payment, after letting the demand through when it is still to be answered.</summary>
        private Command[] PayCommands(PlayerId payer, int[] cards) => _moves.Payment != null
            ? new Command[] { new PayDebt(payer, cards) }
            : new Command[] { new DeclineShields(payer), new PayDebt(payer, cards) };

        /// <summary>
        /// With <see cref="AutoEndTurn"/> on, ends the turn of the Human Player at the screen when ending it is their only
        /// legal move. Their moves are null while events play, the game is hidden or an AI Player decides, so the turn
        /// ends once the last play has played, and the turn passed on never ends again here at once.
        /// </summary>
        private void EndTurnIfNothingElseLeft()
        {
            if (_autoEndTurn && _tutorial == null && _moves != null && _moves.Commands.Count == 1 && _moves.Commands[0] is EndTurn endTurn) Submit(endTurn);
        }

        /// <summary>
        /// Brings the hand order of <paramref name="view"/>'s viewer up to date with their hand, the cards that left
        /// dropping out and the new ones joining on the right in the order they arrived, or in their place while the
        /// viewer has Auto-sort on, and returns their hand in it.
        /// </summary>
        private IReadOnlyList<Card> UpdateHandOrder(PlayerView view)
        {
            var order = _handOrders[view.Viewer.Index];
            var hand = view.Hand.ToDictionary(c => c.InstanceId);
            order.RemoveAll(id => !hand.ContainsKey(id));
            order.AddRange(view.Hand.Select(c => c.InstanceId).Where(id => !order.Contains(id)).ToArray());
            if (_autoSorts[view.Viewer.Index])
            {
                var sorted = AutoSort.Sort(order.Select(id => hand[id])).Select(c => c.InstanceId).ToArray();
                order.Clear();
                order.AddRange(sorted);
            }
            return order.Select(id => hand[id]).ToArray();
        }

        /// <summary>
        /// Every opponent's Table in <paramref name="view"/>, in turn order from the player after its viewer.
        /// </summary>
        private static IReadOnlyList<OpponentTable> OpponentTables(PlayerView view,
            IReadOnlyDictionary<PlayerId, SequencedTag> lastMoveTags)
        {
            var count = view.Tables.Count;
            return Enumerable.Range(1, count - 1)
                .Select(i => new PlayerId((view.Viewer.Index + i) % count))
                .Select(player =>
                {
                    var hasTag = lastMoveTags.TryGetValue(player, out var tag);
                    return new OpponentTable(player,
                        FloorColumn.Of(view, player),
                        view.OpponentHandSizes[player],
                        view.VaultValue(player),
                        view.Vaults[player].OrderByDescending(c => c.Definition.CashValue).ToArray(),
                        view.CountedCompleteSystems(player).Count,
                        player == view.ActivePlayer ? view.PlaysLeft : (int?)null,
                        player == view.NextPlayer, tag.Text, hasTag ? tag.Sequence : (int?)null);
                })
                .ToArray();
        }

        /// <summary>
        /// Remembers the line that tells how the game was won when this batch of events ends it, and keeps the public transfer
        /// events (steals, swaps, payments) while the receiver decides where to place a received Planet, so that line can name them.
        /// </summary>
        private void RecordWinningMove(IReadOnlyList<GameEvent> events)
        {
            if (events.LastOrDefault() is GameEnded ended && ended.Outcome.Ending == GameEnding.ThreeCompleteSystems)
            {
                var winner = ended.Outcome.Winners[0];
                // The result model shows the winner's Table, but the line speaks to the person who was at the screen.
                PlayerId? viewer = Spectating ? null : _atScreen ?? Screen.Viewer;
                _winningMove = new MovePhrasing(viewer, _names).WinningMove(winner, events, _planetReceipts,
                    _game.ViewFor(winner).CountedCompleteSystems(winner));
            }
            if (_game.PendingDecision is RoguePlanetDecision && _game.Outcome == null)
                _planetReceipts.AddRange(events.Where(e => e is PlanetStolen || e is PlanetsSwapped || e is PaymentMade));
            else
                _planetReceipts.Clear();
        }

        /// <summary>The winner screen once the game is over, with each winner's Complete Systems; null before.</summary>
        private WinnerScreen WinnerScreenFor(PlayerView view)
        {
            // Once the game is over, nothing is hidden.
            var outcome = _game.Outcome;
            if (outcome == null) return null;
            var completeSystems = outcome.Winners.ToDictionary(p => p, view.CountedCompleteSystems);
            var summary = _game.Summary.Select(row => new WinnerSummaryRow(row, outcome.Winners.Contains(row.Player))).ToArray();
            return new WinnerScreen(outcome.Winners, outcome.Ending, Prompts.Result(outcome, _names),
                WinnerNote(outcome, summary[outcome.Winners[0].Index]), completeSystems, summary, _winningMove);
        }

        /// <summary>The line under the winner screen's heading (see <see cref="WinnerScreen.Note"/>).</summary>
        private string WinnerNote(GameOutcome outcome, WinnerSummaryRow winner)
        {
            var systems = winner.CompleteSystems;
            var count = systems == 1 ? "1 Complete System" : $"{systems} Complete Systems";
            if (outcome.Ending == GameEnding.ThreeCompleteSystems) return $"with {count}";
            if (outcome.WonByVault) return $"Tied on {count}; {_names[winner.Player.Index]} had the larger Vault";
            // Every winner of a Tie holds as many Complete Systems and as much in the Vault.
            return $"The cards ran out: {count} and {Crystals.Format(winner.VaultValue)} in the Vault{(outcome.IsTie ? " each" : "")}";
        }

        private static string RaiseShieldsDisabledReason(PlayerView view, ShieldDecision shield, bool canRaiseShields)
        {
            if (shield == null || shield.Player != view.Viewer || canRaiseShields) return null;
            if (!view.Hand.Any(c => c.Definition.ActionType == ActionType.RaiseShields)) return "Not in hand";
            return view.Viewer == view.ActivePlayer && view.PlaysLeft == 0 ? "No plays left" : null;
        }

        /// <summary>
        /// The hand cards whose special use is available now, from the legal moves: Raise Shields while the viewer may
        /// answer an action; Double Tax at every step of a chosen levy, while it can still be added to or taken off that
        /// levy; and the Tax Levies in hand while the menu of a Double Tax with no levy chosen is open.
        /// </summary>
        private IReadOnlyCollection<int> UsableSpecialCards(PlayerView view, bool canRaiseShields)
        {
            // The sheet open before the viewer is asked takes a Raise Shields from the hand, held until they are.
            if (_early.IsOpen)
                return _early.LockedByTimer ? NoCards : view.Hand.Where(c => c.Definition.ActionType == ActionType.RaiseShields).Select(c => c.InstanceId).ToArray();
            if (_moves == null) return NoCards;
            var usable = new List<int>();
            if (canRaiseShields)
                usable.AddRange(view.Hand.Where(c => c.Definition.ActionType == ActionType.RaiseShields).Select(c => c.InstanceId));
            var doubleTaxes = DoubleTaxesToChoose;
            if (doubleTaxes != null) usable.AddRange(doubleTaxes.Select(c => c.InstanceId));
            usable.AddRange(LeviesToLightForDoubleTax(view));
            return usable;
        }

        private IReadOnlyCollection<int> SelectableCards(PlayerView view)
        {
            if (_early.IsOpen) return _early.Locked ? NoCards : _early.Choice.Cards.Select(c => c.InstanceId).ToArray();
            if (_moves == null) return NoCards;
            if (Choosable != null) return Choosable.Select(c => c.InstanceId).ToArray();
            if (_picks.Length > 0) return TargetCards.Concat(TargetedCards).ToArray();
            if (_step == Step.ChoosingTarget) return _targets.SelectMany(t => t.Cards).ToArray();
            if (PastMenu) return NoCards;

            var inHand = view.Hand.Where(c => OptionsFor(c, view).Count > 0).Select(c => c.InstanceId);
            var onTable = _moves.Commands.OfType<MovePlanet>().Select(m => m.CardId).Distinct();
            return inHand.Concat(onTable).ToArray();
        }

        /// <summary>
        /// The Drop Zones of hand plays, Table moves and payment/discard choices, derived from the legal choices
        /// clicking offers. Hand plays and Table moves are available only before a play is past its menu, with no
        /// decision open. Payment and discard choices instead offer the area that marks each unchosen card.
        /// </summary>
        private IReadOnlyDictionary<int, IReadOnlyList<DropOffer>> DropZonesOf(PlayerView view)
        {
            var zones = new Dictionary<int, IReadOnlyList<DropOffer>>();
            if (_moves == null) return zones;
            if (_moves.Discard is DiscardChoice discard)
            {
                foreach (var card in discard.Cards.Where(c => !_chosen.Contains(c.InstanceId)))
                    zones[card.InstanceId] = new[] { new DropOffer(DropZone.PlayedPile, "Choose for discard") };
                return zones;
            }
            if (_moves.Commands.OfType<PlayRaiseShields>().Any())
                foreach (var card in view.Hand.Where(c => c.Definition.ActionType == ActionType.RaiseShields))
                    zones[card.InstanceId] = new[] { new DropOffer(DropZone.PlayedPile, "Raise Shields") };
            if (PaymentToMake is PaymentChoice payment)
            {
                foreach (var card in payment.Cards.Where(c => !_chosen.Contains(c.InstanceId)))
                    zones[card.InstanceId] = new[] { new DropOffer(DropZone.PaymentArea, "Choose for payment") };
                return zones;
            }
            if (PastMenu || Choosable != null || view.PendingDecision != null) return zones;

            foreach (var card in view.Hand)
            {
                var offers = DropPlaysOf(card, view).Select(p => new DropOffer(p.Zone, p.Label)).ToArray();
                if (offers.Length > 0) zones[card.InstanceId] = offers;
            }
            foreach (var card in view.Tables[view.Viewer].SelectMany(g => g.Cards).Concat(view.UnassignedRoguePlanets[view.Viewer]))
            {
                var offers = DropMovesOf(card, view).Select(p => new DropOffer(p.Zone, p.Label)).ToArray();
                if (offers.Length > 0) zones[card.InstanceId] = offers;
            }
            return zones;
        }

        /// <summary>Legal moves of a Table wildcard: fitting groups move directly, the Table opens its destination choice.</summary>
        private IReadOnlyList<DropPlay> DropMovesOf(Card card, PlayerView view)
        {
            var moves = MovesOf(card.InstanceId).ToArray();
            if (moves.Length == 0) return new DropPlay[0];
            var placements = moves.Where(m => m.System.HasValue).Select(m => new Placement(m.System.Value, m,
                $"Move to {StarSystems.Get(m.System.Value).Name}", false)).ToArray();
            var plays = PlanetGroupPlays(card, view, placements).ToList();
            var unassign = moves.FirstOrDefault(m => !m.System.HasValue);
            if (unassign != null)
                foreach (var rogue in view.UnassignedRoguePlanets[view.Viewer])
                    plays.Add(new DropPlay(DropZone.OfUnassignedRoguePlanet(rogue.InstanceId), "Make unassigned", unassign, null));
            var targets = moves.Select(m => m.System.HasValue ? Target.Of(m.System.Value, m, "Move to")
                : Target.ToUnassigned(m, "Make unassigned")).ToArray();
            plays.Add(new DropPlay(DropZone.Table, $"Move {GeneralName(card)}", null, targets));
            return plays;
        }

        /// <summary>
        /// The one mapping from a Drop Zone to the play dropping a card there stands for, so a zone the Screen Model lists
        /// is always one <see cref="DropCard"/> accepts. Derived from the card's play menu (<see cref="OptionsFor"/>), the
        /// more specific zones first: the Planet Groups the card would go to, then each Unassigned Rogue Planet a Planet
        /// can go on, then the Table, the Vault and the Played Pile. A play whose result is certain reads as its menu
        /// entry; one that goes on to choosing a target reads as a general label. An action or Tax Levy dropped on the Played Pile continues exactly as its play entry does when clicked, Confirmation included.
        /// </summary>
        private IReadOnlyList<DropPlay> DropPlaysOf(Card card, PlayerView view)
        {
            var entries = OptionsFor(card, view);
            var placements = PlacementsOf(card, entries);
            var onGroups = placements.Where(p => !p.OnUnassignedRoguePlanet).ToList();
            var onUnassigned = placements.Where(p => p.OnUnassignedRoguePlanet).ToList();

            var plays = new List<DropPlay>();
            plays.AddRange(PlanetGroupPlays(card, view, onGroups));
            plays.AddRange(UnassignedRoguePlanetPlays(card, view, onUnassigned));
            var table = TablePlay(card, view, entries, onGroups);
            if (table != null) plays.Add(table);

            var vault = entries.FirstOrDefault(e => e.Option.Kind == PlayKind.Vault && e.Command != null);
            if (vault != null) plays.Add(new DropPlay(DropZone.Vault, $"Put in Vault · +{Crystals.Format(card.Definition.CashValue)}", vault.Command, null));
            if (IsStandalonePlay(card.Definition))
            {
                var action = entries.FirstOrDefault(e => e.Option.Kind == PlayKind.Primary);
                if (action != null)
                    plays.Add(new DropPlay(DropZone.PlayedPile,
                        action.Command != null ? action.Option.Label : $"Play {GeneralName(card)}", action.Command, action.Targets));
            }
            return plays;
        }

        /// <summary>Whether the card is played as itself and then discarded, as an action or a Tax Levy is, rather than placed on the Table.</summary>
        private static bool IsStandalonePlay(CardDefinition definition) =>
            (definition.Kind == CardKind.Action && !definition.IsAddOn)
            || definition.Kind == CardKind.RegionalTaxLevy || definition.Kind == CardKind.UniversalTaxLevy;

        /// <summary>Where the card can go in a Star System, as its play menu has it: the command and how that reads.</summary>
        private static List<Placement> PlacementsOf(Card card, IReadOnlyList<MenuEntry> entries)
        {
            var placements = new List<Placement>();
            if (card.Definition.Kind == CardKind.RoguePlanet)
            {
                // A Rogue Planet's Star Systems are the targets of one entry; its other entries are not placements here.
                placements.AddRange(entries.Where(e => e.Targets != null).SelectMany(e => e.Targets)
                    .Select(t => new Placement(t.System.Value, t.Command, t.Label, false)));
                return placements;
            }
            foreach (var entry in entries)
            {
                if (entry.Command is PlacePlanet place && place.System != null)
                    placements.Add(new Placement(place.System.Value, place, entry.Option.Label, place.OnUnassignedRoguePlanet));
                else if (entry.Command is PlaceAddOn addOn)
                    placements.Add(new Placement(addOn.System, addOn, entry.Option.Label, false));
            }
            return placements;
        }

        /// <summary>
        /// The Planet Groups the card would go to: a Dual Planet, Rogue Planet or add-on lists the group GameCore puts it
        /// in for each Star System it can go in; a single-system Planet lists the Planet Group of its Star System it joins,
        /// if it has one. None listed means the card starts a new Planet Group, so only the Table is offered.
        /// </summary>
        private static IEnumerable<DropPlay> PlanetGroupPlays(Card card, PlayerView view, IReadOnlyList<Placement> onGroups)
        {
            var groups = view.Tables[view.Viewer];
            var joined = onGroups.Select(p => (Placement: p, Index: GroupIndexTaking(card, p.System, view))).Where(j => j.Index >= 0);
            foreach (var (placement, index) in joined.OrderBy(j => j.Index))
                yield return new DropPlay(DropZone.OfPlanetGroup(placement.System, TableGroup.IndexInSystem(groups, index)),
                    placement.Label, placement.Command, null);
        }

        /// <summary>One play for each Unassigned Rogue Planet a Planet can go on; the core joins the first, so each reads the same.</summary>
        private static IEnumerable<DropPlay> UnassignedRoguePlanetPlays(Card card, PlayerView view, IReadOnlyList<Placement> onUnassigned)
        {
            if (onUnassigned.Count == 0 || !view.UnassignedRoguePlanets.TryGetValue(view.Viewer, out var unassigned)) yield break;
            foreach (var roguePlanet in unassigned)
                yield return PlayOrChoice(card, DropZone.OfUnassignedRoguePlanet(roguePlanet.InstanceId), onUnassigned,
                    "Place on an Unassigned Rogue Planet in");
        }

        /// <summary>
        /// Dropping the card on the Table: placing it in the Star System it can go in, or a choice of them. A Planet is
        /// offered the Table only for the Star Systems where it would start a new Planet Group; where it would join an
        /// existing one, only that group is offered. A Rogue Planet with none to join lies unassigned instead. Null when
        /// the card cannot be placed that way.
        /// </summary>
        private static DropPlay TablePlay(Card card, PlayerView view, IReadOnlyList<MenuEntry> entries, IReadOnlyList<Placement> onGroups)
        {
            if (onGroups.Count > 0)
            {
                var starting = card.Definition.IsPlanet
                    ? onGroups.Where(p => GroupIndexTaking(card, p.System, view) < 0).ToList()
                    : onGroups;
                return starting.Count == 0 ? null : PlayOrChoice(card, DropZone.Table, starting, card.Definition.IsPlanet ? "Place in" : "Place on");
            }
            if (card.Definition.Kind != CardKind.RoguePlanet) return null;
            var unassigned = entries.FirstOrDefault(e => e.Command is PlacePlanet place && place.System == null);
            return unassigned == null ? null : new DropPlay(DropZone.Table, unassigned.Option.Label, unassigned.Command, null);
        }

        /// <summary>The play for a zone with these placements: the one when there is just one, else a choice of Star System.</summary>
        private static DropPlay PlayOrChoice(Card card, DropZone zone, IReadOnlyList<Placement> choices, string choiceVerb) => choices.Count == 1
            ? new DropPlay(zone, choices[0].Label, choices[0].Command, null)
            : new DropPlay(zone, $"Place {GeneralName(card)}", null, choices.Select(c => Target.Of(c.System, c.Command, choiceVerb)).ToArray());

        /// <summary>
        /// The index in the viewer's Planet Groups of the one the card goes to in <paramref name="system"/>, or -1 when it
        /// starts a new one. Mirrors GameCore's choice (a Planet joins the first group of its Star System that is not
        /// complete, an add-on goes on the first Complete System that can take it), which GameCore does not expose as a query.
        /// </summary>
        private static int GroupIndexTaking(Card card, StarSystemId system, PlayerView view)
        {
            var groups = view.Tables[view.Viewer];
            for (var index = 0; index < groups.Count; index++)
                if (groups[index].System == system && GoesTo(card, groups[index])) return index;
            return -1;
        }

        private static bool GoesTo(Card card, PlanetGroup group)
        {
            if (card.Definition.IsPlanet) return !group.IsComplete;
            if (!group.IsComplete) return false;
            if (card.Definition.ActionType == ActionType.SpaceStation) return StarSystems.Get(group.System).AllowsAddOns && group.SpaceStation == null;
            return group.SpaceStation != null && group.OrbitalColony == null;
        }

        /// <summary>What a drop naming the card reads when a choice follows: "Dual Planet", "Rogue Planet", "Space Station".</summary>
        private static string GeneralName(Card card) =>
            card.Definition.Kind == CardKind.DualPlanet ? "Dual Planet"
            : card.Definition.Kind == CardKind.RoguePlanet ? "Rogue Planet"
            : Notifications.CardName(card);

        /// <summary>The cards chosen in the open discard prompt or Payment Ledger.</summary>
        private IReadOnlyList<Card> ChosenCards => _chosen.Select(id => Choosable.First(c => c.InstanceId == id)).ToArray();

        /// <summary>The side of the first unfinished card choice, or a payment that can use Planets.</summary>
        private CardChoiceSide ChoiceSideFor(PlayerView view)
        {
            if (view == null) return CardChoiceSide.Neither;
            if (PaymentToMake != null)
                return view.Tables[view.Viewer].SelectMany(g => g.Cards)
                    .Any(c => Choosable.Any(p => p.InstanceId == c.InstanceId))
                    ? CardChoiceSide.Own : CardChoiceSide.Neither;
            if (_picks.Length > 0 && StepToPick == null) return CardChoiceSide.Neither;
            if (_picks.Length == 0 && _step != Step.ChoosingTarget) return CardChoiceSide.Neither;
            var choices = _picks.Length > 0 ? CardTargetsAt(StepToPick.Value) : _targets;
            var cards = choices.SelectMany(t => t.Cards).ToArray();
            if (cards.Length == 0) return CardChoiceSide.Neither;
            return cards.All(id => Locate(view, id).Owner == view.Viewer) ? CardChoiceSide.Own : CardChoiceSide.Opponent;
        }

        /// <summary>What clicking one of the highlighted cards chooses, for the play being made.</summary>
        private string TargetText(PlayerView view)
        {
            var card = view.Hand.FirstOrDefault(c => c.InstanceId == _selectedCard);
            if (card?.Definition.ActionType == ActionType.SystemInvasion) return "Choose a Complete System to invade";
            var choices = _picks.Length > 0 ? CardTargetsAt(StepToPick ?? 0) : _targets;
            return choices.SelectMany(t => t.Cards).All(id => Locate(view, id).Owner == view.Viewer)
                ? "Choose one of your Planets to give"
                : "Choose a Planet to take";
        }

        /// <summary>What the open decision panel asks for, with the progress so far; null without a panel it describes.</summary>
        private string PanelText(PlayerView view)
        {
            if (_moves?.Discard is DiscardChoice discard)
                return $"Choose {discard.Count} {(discard.Count == 1 ? "card" : "cards")} to discard ({_chosen.Count} of {discard.Count})";

            if (PaymentToMake is PaymentChoice payment)
            {
                var creditor = _names[Creditor(view.PendingDecision).Index];
                var owed = $"Pay {creditor} {Crystals.Format(payment.Amount)}";
                var chosen = $"({Crystals.Format(ChosenCards.Sum(c => c.Definition.CashValue))} chosen)";
                return payment.Value < payment.Amount
                    ? $"{owed}: you only have {Crystals.Format(payment.Value)}, pay all of it {chosen}"
                    : $"{owed} {chosen}";
            }

            if (view.PendingDecision is RoguePlanetDecision received)
                return $"You received {Notifications.CardName(received.Planet)}: place it on an Unassigned Rogue Planet, or as usual?";

            if (view.PendingDecision is ShieldDecision shield)
            {
                var action = shield.Action;
                if (shield.Player != action.Target)
                    return $"{_names[action.Target.Index]} raised shields against your {Notifications.CardName(action.Card)}";
                return $"{_names[action.Player.Index]} played {ActionName(action)} on you: {WhatItTakes(view, action)}";
            }
            return null;
        }

        /// <summary>Who a payment owed, or about to be owed, goes to.</summary>
        private static PlayerId Creditor(PendingDecision decision) =>
            decision is PaymentDecision payment ? payment.Creditor : ((ShieldDecision)decision).Action.Player;

        /// <summary>An action card as played, with the Double Taxes played with it: "Bounty", "Regional Tax Levy with 1 Double Tax".</summary>
        private static string ActionName(TargetedAction action)
        {
            var doubles = action.DoubleTaxes.Count;
            var name = Notifications.CardName(action.Card);
            return doubles == 0 ? name : $"{name} with {doubles} Double Tax{(doubles == 1 ? "" : "es")}";
        }

        /// <summary>
        /// Who or what an action is aimed at, as the viewer reads it: "you", "your Orion Planet" or "your Complete System
        /// Orion" when they are its target, otherwise the target's name. Reads the action only, never the viewer's hand.
        /// </summary>
        private string AimedAt(PlayerView view, ShieldDecision shield)
        {
            var action = shield.Action;
            if (shield.Player != action.Target) return _names[action.Target.Index];
            if (action.Planet == null) return "you";
            if (action.Card.Definition.ActionType == ActionType.SystemInvasion)
                return $"your Complete System {StarSystems.Get(Locate(view, action.Planet.InstanceId).Group.System).Name}";
            return $"your {Notifications.PlanetName(action.Planet.Definition)}";
        }

        /// <summary>What an action takes from its target, who is the viewer: "5 Cr", "they take your Orion Planet"…</summary>
        private static string WhatItTakes(PlayerView view, TargetedAction action)
        {
            if (action.Amount > 0 || action.Planet == null) return Crystals.Format(action.Amount);
            var planet = Notifications.PlanetName(action.Planet.Definition);
            switch (action.Card.Definition.ActionType)
            {
                case ActionType.SystemInvasion:
                    return $"they take your Complete System {StarSystems.Get(Locate(view, action.Planet.InstanceId).Group.System).Name}";
                case ActionType.PlanetSwap:
                    return $"they take your {planet} for their {Notifications.PlanetName(action.GivenPlanet.Definition)}";
                default:
                    return $"they take your {planet}";
            }
        }

        /// <summary>
        /// The Shield Chain so far, a line per Raise Shields saying who raised it and whether that cancelled or restored
        /// the action, and the question for the current responder. The wording never depends on whether the viewer
        /// holds a Raise Shields, so it gives nothing of their hand away.
        /// </summary>
        private ShieldPrompt PromptFor(PlayerView view, ShieldDecision shield)
        {
            var action = shield.Action;
            var card = Notifications.CardName(action.Card);
            var chain = shield.ShieldsRaisedBy.Select(player =>
                $"{_names[player.Index]} raised shields: the {card} is {(player == action.Target ? "cancelled" : "restored")}").ToArray();
            var answeringTarget = shield.Player == action.Target;
            string status;
            if (!answeringTarget)
                status = $"{_names[action.Target.Index]} raised shields against your {card}. Raise yours to restore it, or let it go.";
            else if (action.Amount > 0)
                status = $"The {card} takes effect unless you raise shields.";
            else
            {
                var play = chain.Length == 0 ? $"played {ActionName(action)} on you" : $"restored {ActionName(action)}";
                status = $"{_names[action.Player.Index]} {play}, so {WhatItTakes(view, action)} unless you raise shields.";
            }
            var source = answeringTarget ? $"Incoming · {_names[action.Player.Index]}" : $"Shields raised · {_names[action.Target.Index]}";
            var counterpart = answeringTarget ? action.Player : action.Target;
            var title = answeringTarget
                ? $"{_names[action.Player.Index]} · {card}".ToUpperInvariant()
                : $"{_names[action.Target.Index]} · shields raised".ToUpperInvariant();
            var text = answeringTarget && chain.Length == 0 ? FirstLinkText(view, action) : status;
            return new ShieldPrompt(chain, status, shield.ActionIsCancelled, source, ActionName(action), AimedAt(view, shield),
                counterpart, action.Card, PlanetsTaken(view, action), action.GivenPlanet?.InstanceId, title, text);
        }

        /// <summary>The ids of the cards <paramref name="action"/> would take: its Planet, or the whole Planet Group of a System Invasion.</summary>
        private static IReadOnlyCollection<int> PlanetsTaken(PlayerView view, TargetedAction action)
        {
            if (action.Planet == null) return new int[0];
            if (action.Card.Definition.ActionType != ActionType.SystemInvasion) return new[] { action.Planet.InstanceId };
            var group = Locate(view, action.Planet.InstanceId).Group;
            return group.Cards.Concat(group.AddOns).Select(c => c.InstanceId).ToArray();
        }

        /// <summary>A Planet as the decision bar names it: its Star System ("Centaurus"), "Cygnus/Lyra" for a Dual Planet, "Rogue Planet".</summary>
        private static string ShortPlanet(CardDefinition planet) =>
            planet.Kind == CardKind.RoguePlanet ? "Rogue Planet"
            : string.Join("/", planet.Systems.Select(s => StarSystems.Get(s).Name));

        /// <summary>What the action would do, in a line for the decision bar of the first link of a Shield Chain, as the target reads it.</summary>
        private string FirstLinkText(PlayerView view, TargetedAction action)
        {
            var actor = _names[action.Player.Index];
            if (action.Planet == null) return $"{actor} charges you {Crystals.Format(action.Amount)}";
            switch (action.Card.Definition.ActionType)
            {
                case ActionType.PlanetSwap:
                    return $"Your {ShortPlanet(action.Planet.Definition)} ⇄ {actor}'s {ShortPlanet(action.GivenPlanet.Definition)}";
                case ActionType.SystemInvasion:
                    return $"{actor} takes your Complete System {StarSystems.Get(Locate(view, action.Planet.InstanceId).Group.System).Name}";
                default:
                    return $"{actor} takes your {ShortPlanet(action.Planet.Definition)}";
            }
        }

        /// <summary>The status line while the confirm bar asks the question: "Confirm the Tax Levy", "Confirm the Galactic Gala".</summary>
        private static string ShortConfirmation(PlayerView view, Command command)
        {
            switch (command)
            {
                case PlayTaxLevy _: return "Confirm the Tax Levy";
                case PlaySystemInvasion _: return "Confirm the System Invasion";
                case PlaySpySatellite _: return "Confirm the Spy Satellite";
                case PlayPlanetSwap _: return "Confirm the Planet Swap";
                case PlayAction action:
                    var played = view.Hand.FirstOrDefault(c => c.InstanceId == action.CardId)?.Definition.ActionType;
                    return played == ActionType.GalacticGala ? "Confirm the Galactic Gala"
                        : played == ActionType.Bounty ? "Confirm the Bounty" : "Confirm the play";
                case MovePlanet _: return "Confirm the move";
                default: return "Confirm the play";
            }
        }

        private const string DoubleTaxHint = "Click a Double Tax to add or take it off.";

        /// <summary>The hint that ends the status line while a Tax Levy's Star System or player is chosen and a Double Tax can be added; nothing otherwise.</summary>
        private string DoubleTaxNote => CanAddDoubleTax ? " " + DoubleTaxHint : "";

        /// <summary>What else the player can do while the confirm bar waits: add Double Taxes, or pick another target; null without one.</summary>
        private string ConfirmationHintFor(PlayerView view)
        {
            if (_step != Step.Confirming) return null;
            if (CanAddDoubleTax) return DoubleTaxHint;
            if (_picks.Length == 0) return null;
            if (_toConfirm.Command is PlaySystemInvasion)
                return TargetCards.Count > 0 ? "Pick another Complete System to change." : null;
            return "Click a target to change or clear it.";
        }

        private string Prompt(PlayerView view)
        {
            var name = _names[Viewer.Index];
            switch (_step)
            {
                case Step.Menu: return $"{name}: choose how to play the card, or cancel.";
                case Step.ChoosingTarget when _targets.Any(t => t.Player != null): return $"{name}: choose a player, or cancel.{DoubleTaxNote}";
                case Step.ChoosingTarget when _targets.Any(t => t.Cards.Count > 0):
                    var target = TargetText(view);
                    return $"{name}: {char.ToLowerInvariant(target[0])}{target.Substring(1)}, or cancel.";
                case Step.ChoosingTarget when _targets.Any(t => t.Unassigned): return $"{name}: choose a Star System or unassigned, or cancel.";
                case Step.ChoosingTarget: return $"{name}: choose a Star System, or cancel.{DoubleTaxNote}";
                case Step.Confirming: return ShortConfirmation(view, _toConfirm.Command);
            }
            if (_moves?.PaymentOnDecline is PaymentChoice payment)
                return $"{name}: pay {_names[Creditor(view.PendingDecision).Index]} {Crystals.Format(payment.Amount)}, or raise shields.";
            if (view.PendingDecision != null && view.PendingDecision.Player != Viewer) return "";
            return Prompts.For(view, _names);
        }

        /// <summary>The panel for <paramref name="decision"/>: a demand still to be answered shows the payment it leads to.</summary>
        private static DecisionPanel PanelFor(PendingDecision decision, LegalMoves moves)
        {
            switch (decision)
            {
                case DiscardDecision _: return DecisionPanel.Discard;
                case PaymentDecision _: return DecisionPanel.Payment;
                case ShieldDecision _ when moves?.PaymentOnDecline != null: return DecisionPanel.Payment;
                case ShieldDecision _: return DecisionPanel.Shields;
                case RoguePlanetDecision _: return DecisionPanel.RoguePlanet;
                default: return DecisionPanel.None;
            }
        }

        /// <summary>
        /// What the viewer holds on the Payment Sheet while GameCore still asks the payers ahead of them: the payment they prepare, and what
        /// they chose on the sheet, kept until GameCore asks them (see <see cref="EarlyPayment"/>).
        /// </summary>
        private sealed class EarlyPaymentState
        {
            /// <summary>The cards the viewer may pay with and what they owe; set at each drawing of the screen, null when the sheet is not open for them.</summary>
            public PaymentChoice Choice { get; set; }

            /// <summary>Whether the sheet is open: the viewer pays before GameCore asks them.</summary>
            public bool IsOpen => Choice != null;

            /// <summary>Whether Pay locked the picks in: they are paid when GameCore asks the viewer.</summary>
            public bool Locked { get; set; }

            /// <summary>Whether the lock was made by the Turn Timer running out (an Auto-Pick payment, which cannot be undone).</summary>
            public bool LockedByTimer { get; set; }

            /// <summary>Whether Raise Shields was chosen on the sheet: it is played when GameCore asks the viewer.</summary>
            public bool ShieldsHeld { get; set; }

            /// <summary>The demand what is held belongs to (see <see cref="PaymentBreakdown.OpenDemand"/>); 0 for none.</summary>
            public int Demand { get; private set; }

            /// <summary>Whether the sheet has been open for <see cref="Demand"/>: it stays open while payments play, unlike a sheet not opened yet.</summary>
            public bool Opened { get; set; }

            /// <summary>Whether a payment is locked in or a Raise Shields is held.</summary>
            public bool HoldsChoice => Locked || ShieldsHeld;

            /// <summary>Takes back what is held, the picks stay.</summary>
            public void ForgetHeld() => Locked = LockedByTimer = ShieldsHeld = false;

            /// <summary>Starts over for <paramref name="demand"/>: nothing is held, and its sheet has not been open.</summary>
            public void Begin(int demand)
            {
                Demand = demand;
                Opened = false;
                ForgetHeld();
            }
        }

        /// <summary>What dropping a card on a Drop Zone does: a command to submit as it is, or the targets still to choose from.</summary>
        private sealed class DropPlay
        {
            public DropZone Zone { get; }
            public string Label { get; }
            public Command Command { get; }
            public IReadOnlyList<Target> Targets { get; }

            public DropPlay(DropZone zone, string label, Command command, IReadOnlyList<Target> targets)
            {
                Zone = zone;
                Label = label;
                Command = command;
                Targets = targets;
            }
        }

        /// <summary>A play of a Planet or add-on into a Star System, as its menu entry has it.</summary>
        private sealed class Placement
        {
            public StarSystemId System { get; }
            public Command Command { get; }
            public string Label { get; }

            /// <summary>Whether the Planet goes on an Unassigned Rogue Planet.</summary>
            public bool OnUnassignedRoguePlanet { get; }

            public Placement(StarSystemId system, Command command, string label, bool onUnassignedRoguePlanet)
            {
                System = system;
                Command = command;
                Label = label;
                OnUnassignedRoguePlanet = onUnassignedRoguePlanet;
            }
        }

        private enum Step
        {
            Idle,
            Menu,
            ChoosingTarget,
            Confirming,
        }

        /// <summary>One entry of a play menu, as the screen shows it: a command to submit as it is, or the targets still to choose from.</summary>
        private sealed class MenuEntry
        {
            public PlayOption Option { get; }
            public Command Command { get; }
            public IReadOnlyList<Target> Targets { get; }

            public MenuEntry(string label, Command command, PlayKind kind = PlayKind.Primary)
            {
                Option = new PlayOption(label, kind);
                Command = command;
            }

            /// <summary>A locked entry: not a play now, so it has no command or targets.</summary>
            public MenuEntry(string label, PlayKind kind, string lockReason)
            {
                Option = new PlayOption(label, kind, lockReason);
            }

            public MenuEntry(string label, IReadOnlyList<Target> targets)
            {
                Option = new PlayOption(label, PlayKind.Primary);
                Targets = targets;
            }
        }

        /// <summary>
        /// A Star System, unassigned, a player or cards on a Table to choose, with the command it leads to and how that
        /// play reads to confirm, or the targets still to choose after it.
        /// </summary>
        private sealed class Target
        {
            public StarSystemId? System { get; }

            /// <summary>Whether this target is unassigned, outside every Star System, for a Rogue Planet.</summary>
            public bool Unassigned { get; private set; }

            public PlayerId? Player { get; }

            /// <summary>The instance ids of the cards whose click chooses this target; empty for a Star System or a player.</summary>
            public IReadOnlyCollection<int> Cards { get; }

            public Command Command { get; }
            public string Label { get; }
            public IReadOnlyList<Target> Then { get; }

            private Target(StarSystemId? system, PlayerId? player, IReadOnlyCollection<int> cards, Command command, string label,
                IReadOnlyList<Target> then = null)
            {
                System = system;
                Player = player;
                Cards = cards ?? NoTargetCards;
                Command = command;
                Label = label;
                Then = then;
            }

            /// <summary>A Star System that leads on to choosing among <paramref name="then"/>.</summary>
            public static Target Of(StarSystemId system, IReadOnlyList<Target> then) =>
                new Target(system, null, null, null, null, then);

            /// <summary>A Star System read as <paramref name="verb"/> and its name, such as "Place in Draco".</summary>
            public static Target Of(StarSystemId system, Command command, string verb) =>
                new Target(system, null, null, command, $"{verb} {StarSystems.Get(system).Name}");

            /// <summary>Unassigned, outside every Star System, the play read as <paramref name="label"/>, such as "Make unassigned".</summary>
            public static Target ToUnassigned(Command command, string label) =>
                new Target(null, null, null, command, label) { Unassigned = true };

            /// <summary>The play to confirm as it stands, read as <paramref name="label"/>, such as "Charge every opponent 2 Cr".</summary>
            public static Target Confirm(Command command, string label) => new Target(null, null, null, command, label);

            /// <summary>A player, the play read as <paramref name="label"/>, such as "Charge Player 2 5 Cr".</summary>
            public static Target Of(PlayerId player, Command command, string label) =>
                new Target(null, player, null, command, label);

            /// <summary>Cards on a Table, the play read as <paramref name="label"/>, such as "Steal Player 2's Orion Planet".</summary>
            public static Target Of(IReadOnlyCollection<int> cards, Command command, string label) =>
                new Target(null, null, cards, command, label);

            /// <summary>Cards on a Table that lead on to choosing among <paramref name="then"/>.</summary>
            public static Target Of(IReadOnlyCollection<int> cards, IReadOnlyList<Target> then) =>
                new Target(null, null, cards, null, null, then);
        }
    }
}
