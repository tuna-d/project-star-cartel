using System;
using System.Collections.Generic;
using System.Linq;
using StarCartel.AI;
using StarCartel.GameCore;

namespace StarCartel.Interaction
{
    /// <summary>Whose Table cards the pending choice asks the viewer to pick.</summary>
    public enum CardChoiceSide { Neither, Own, Opponent }

    /// <summary>The decision panel the screen shows over the table, if any.</summary>
    public enum DecisionPanel
    {
        None,
        Discard,
        Payment,
        Shields,

        /// <summary>A Planet the viewer received goes on an Unassigned Rogue Planet or as usual (see <see cref="RoguePlanetDecision"/>).</summary>
        RoguePlanet,
    }

    /// <summary>How fast the screen plays <see cref="ScreenModel.EventsToPlay"/>.</summary>
    public enum PlaybackSpeed
    {
        Normal,
        Fast,
    }

    /// <summary>Who pays the Tax a Tax Levy charges: every opponent (Regional) or one chosen opponent (Universal).</summary>
    public enum TaxPayers { EveryOpponent, OneOpponent }

    /// <summary>
    /// What choosing a Star System for a Tax Levy would charge each payer: the Tax that Star System demands of its owner
    /// now, Add-ons included, doubled by each of the Double Taxes chosen so far.
    /// </summary>
    public sealed class SystemTaxOffer
    {
        public StarSystemId System { get; }

        /// <summary>The amount charged, with the <see cref="DoubleTaxes"/> chosen so far.</summary>
        public int Tax { get; }
        public TaxPayers Payers { get; }

        /// <summary>How many Double Taxes the amount already includes.</summary>
        public int DoubleTaxes { get; }

        /// <summary>The final amount on the Star System strip, with a note for any Double Taxes already included.</summary>
        public string AmountText => Crystals.Format(Tax) + (DoubleTaxes switch
        {
            0 => "",
            1 => " (doubled)",
            2 => " (doubled twice)",
            _ => $" (doubled {DoubleTaxes} times)"
        });

        public SystemTaxOffer(StarSystemId system, int tax, TaxPayers payers, int doubleTaxes = 0)
        {
            System = system;
            Tax = tax;
            Payers = payers;
            DoubleTaxes = doubleTaxes;
        }
    }

    /// <summary>How far a player's Table covers what a play would charge them.</summary>
    public enum PaymentCoverage { Nothing, Partial, Full }

    /// <summary>What choosing a player would charge and how much their Table can cover.</summary>
    public sealed class PlayerPaymentOffer
    {
        public PlayerId Player { get; }
        public int Owed { get; }
        public int Payable { get; }

        /// <summary>Whether the player can pay nothing, only part of <see cref="Owed"/>, or all of it.</summary>
        public PaymentCoverage Coverage => Payable == 0 ? PaymentCoverage.Nothing
            : Payable == Owed ? PaymentCoverage.Full : PaymentCoverage.Partial;

        /// <summary>The hint on the player's button: "pays 3◆", "can pay only 2◆" or "nothing to pay".</summary>
        public string Text => Coverage switch
        {
            PaymentCoverage.Nothing => "nothing to pay",
            PaymentCoverage.Full => $"pays {Crystals.Format(Payable)}",
            _ => $"can pay only {Crystals.Format(Payable)}",
        };

        public PlayerPaymentOffer(PlayerId player, int owed, int payable)
        {
            Player = player;
            Owed = owed;
            Payable = payable;
        }
    }

    /// <summary>A Planet Group's count before and after a move awaiting confirmation.</summary>
    public sealed class ConfirmationGroup
    {
        public StarSystemId System { get; }
        public int Before { get; }
        public int After { get; }
        public bool CompleteAfter => After == StarSystems.Get(System).Size;
        public string Text => $"{StarSystems.Get(System).Name} {Before}/{StarSystems.Get(System).Size} → {After}/{StarSystems.Get(System).Size}";

        public ConfirmationGroup(StarSystemId system, int before, int after)
        {
            System = system;
            Before = before;
            After = after;
        }
    }

    /// <summary>
    /// Everything the screen shows at one moment, produced by the <see cref="HotSeatSession"/>. The Unity layer only
    /// draws it and plays <see cref="EventsToPlay"/>; it decides nothing. A snapshot: later intents do not change it.
    /// </summary>
    public sealed class ScreenModel
    {
        /// <summary>The player at the screen, whose Player View is shown; while the Handoff Screen is shown, the player it waits for.</summary>
        public PlayerId Viewer { get; }

        /// <summary>Whose cards the unfinished choice needs; Neither once every target is picked.</summary>
        public CardChoiceSide ChoiceSide { get; }

        /// <summary>The <see cref="Viewer"/>'s Player View; null while the Handoff Screen hides the game.</summary>
        public PlayerView View { get; }

        /// <summary>The viewer's Complete Systems toward the three needed to win; hidden during Handoff.</summary>
        public int ViewerCompleteSystems => View?.CountedCompleteSystems(Viewer).Count ?? 0;

        /// <summary>The viewer holds Complete Systems of two different Star Systems; hidden during Handoff.</summary>
        public bool ViewerAtMatchPoint => CoreInfo.IsMatchPoint(ViewerCompleteSystems);

        /// <summary>
        /// For a viewer at Match Point who may play now: the Planet Groups one more Planet wins, and the hand cards that
        /// complete them (see <see cref="Interaction.WinningHint"/>); empty otherwise, and during Handoff.
        /// </summary>
        public WinningHint WinningHint { get; }

        /// <summary>Every player's name, in seat order.</summary>
        public IReadOnlyList<string> PlayerNames { get; }

        /// <summary>Every AI Player's Difficulty, shown next to their name, in seat order; null for a Human Player.</summary>
        public IReadOnlyList<Difficulty?> Difficulties { get; }

        /// <summary>
        /// Every opponent's Table as their panel shows it, in turn order from the player after the <see cref="Viewer"/>;
        /// empty while the Handoff Screen hides the game.
        /// </summary>
        public IReadOnlyList<OpponentTable> Opponents { get; }

        /// <summary>
        /// The cards of the <see cref="Viewer"/>'s Vault as one stack, from the highest Cash Value, cards of equal value in
        /// the order they went in; empty while the Handoff Screen hides the game.
        /// </summary>
        public IReadOnlyList<Card> Vault { get; }

        /// <summary>
        /// The <see cref="Vault"/> grouped into Value Stacks, one per Cash Value from the highest, each with how many of its
        /// cards are in <see cref="ChosenCards"/>. At most as many stacks as there are Cash Values, whatever the Vault holds;
        /// empty while the Vault is. The screen draws these while the viewer pays.
        /// </summary>
        public IReadOnlyList<VaultStack> VaultStacks => _vaultStacks ??= VaultStack.Of(Vault, ChosenCards);

        private IReadOnlyList<VaultStack> _vaultStacks;

        /// <summary>
        /// The <see cref="Viewer"/>'s hand in the order they arranged it, new cards on the right; empty while the Handoff
        /// Screen hides the game.
        /// </summary>
        public IReadOnlyList<Card> Hand { get; }

        /// <summary>The viewer's hand count, hidden along with the hand during Handoff.</summary>
        public int HandCount => Hand.Count;

        /// <summary>
        /// The most cards the viewer's hand held since this turn started (the turn of whoever is active), for <see cref="HandRows.IsTwoRows(int, int, ScreenLayout, bool)"/>
        /// to keep a crowded hand in two rows until the turn ends.
        /// </summary>
        public int HandPeakThisTurn { get; }

        /// <summary>The number of cards a player may keep at the end of their turn.</summary>
        public int HandLimit => CoreInfo.MaxHandSizeAtTurnEnd;

        /// <summary>
        /// Whether the <see cref="Viewer"/> has Auto-sort on, which keeps their <see cref="Hand"/> in a fixed order with
        /// new cards in their place; off at the start of every game.
        /// </summary>
        public bool AutoSort { get; }

        /// <summary>
        /// Instance ids of the cards the viewer may click now: on their turn, cards in hand with a legal play and
        /// Wildcard Planets on their Table that can move; while a Tax Levy waits to be confirmed, the Double Taxes in hand
        /// that can be added to it or taken off; during a discard, every card in hand; during a payment, the cards of
        /// their Vault and Table they can pay with (not Rogue Planets).
        /// </summary>
        public IReadOnlyCollection<int> SelectableCards { get; }

        /// <summary>
        /// For each card the viewer may drag out to play or choose for payment right now, the Drop Zones it can go to
        /// with the label to show while it is over each (see <see cref="DropZone"/>). A card without an entry has none;
        /// it can still be dragged within the hand. Derived from the play options, so it never offers a play clicking
        /// would not; empty off the viewer's turn, with no plays left, while a play is being made or a decision panel is
        /// open, while events play or input is locked, and in the Spectator View. During payment, unchosen payable
        /// cards in the viewer's Vault and Table instead offer the payment area. Movable Wildcard Planets on the
        /// viewer's Table offer their fitting Planet Groups and the Table for the destination choice.
        /// </summary>
        public IReadOnlyDictionary<int, IReadOnlyList<DropOffer>> DropZones { get; }

        /// <summary>
        /// The columns of the <see cref="Viewer"/>'s Holo Floor, one per Planet Group in the order started (a group keeps
        /// its place as it grows and completes, new groups join at the end) and a last one for all Unassigned Rogue
        /// Planets when they have any; empty while the Handoff Screen hides the game.
        /// </summary>
        public IReadOnlyList<FloorColumn> Floor { get; }

        /// <summary>How the columns of <see cref="Floor"/> lie in rows in <paramref name="layout"/>: one row in landscape, two in portrait.</summary>
        public IReadOnlyList<IReadOnlyList<FloorColumn>> FloorRows(ScreenLayout layout) => FloorColumn.RowsOf(Floor, layout);

        /// <summary>
        /// The ids of the cards the <see cref="Viewer"/> receives from a Payment Ledger that has not closed yet. They are in the
        /// game already, but the screen shows none of them, nor any column part they bring, until the Ledger closes and they
        /// fly in: <see cref="Floor"/> and <see cref="Vault"/> leave them out. Empty when nothing is on its way to the viewer.
        /// </summary>
        public IReadOnlyCollection<int> ReceivedCards { get; }

        /// <summary>The columns of <see cref="Floor"/> once the <see cref="ReceivedCards"/> have landed; <see cref="Floor"/> itself when none is on its way.</summary>
        public IReadOnlyList<FloorColumn> FloorOnArrival { get; }

        /// <summary>How the columns of <see cref="FloorOnArrival"/> lie in rows in <paramref name="layout"/>.</summary>
        public IReadOnlyList<IReadOnlyList<FloorColumn>> FloorRowsOnArrival(ScreenLayout layout) => FloorColumn.RowsOf(FloorOnArrival, layout);

        /// <summary>The <see cref="Vault"/> once the <see cref="ReceivedCards"/> have landed; <see cref="Vault"/> itself when none is on its way.</summary>
        public IReadOnlyList<Card> VaultOnArrival { get; }

        /// <summary>
        /// The Payment Ledgers of the payments among <see cref="EventsToPlay"/>, one per Tax Levy, Bounty or Galactic Gala
        /// being paid: every payer's row as it stands once the events have played, and which rows they pay
        /// (<see cref="PaymentLedger.FirstNewRow"/>). Cards are public once paid, so the ledgers reveal nothing hidden.
        /// Empty when no payment plays, and while the Handoff Screen hides the game.
        /// </summary>
        public IReadOnlyList<PaymentLedger> LedgersToPlay { get; }

        /// <summary>
        /// The summaries of the actions against the viewer among <see cref="EventsToPlay"/>, in order: the screen offers each
        /// on the side card once its event has played. Empty when none is, while the Handoff Screen hides the game, and in
        /// the Spectator View.
        /// </summary>
        public IReadOnlyList<ActionSummary> SummariesToPlay { get; }

        /// <summary>
        /// Whether the Handoff Screen waits for the viewer to close the Action Summary: in hot-seat, a Human Player who let a steal,
        /// swap or invasion through keeps the screen, from the moment their summary is offered until they close it
        /// (<see cref="HotSeatSession.CloseActionSummary"/>), so the next player's Handoff Screen does not replace it unread. The
        /// summary then stays up until it is tapped instead of leaving by itself. Input is locked while it holds the screen.
        /// </summary>
        public bool HoldsForActionSummary { get; }

        /// <summary>
        /// Whether an Action Summary on screen leaves now: a payment or a choice (the Shields Window, a discard, a received
        /// Planet's placement) is open and asks the viewer, who has no room for the summary as well. The Payment Sheet open before
        /// GameCore asks the viewer to pay (<see cref="EarlyPayment"/>) is a payment open too.
        /// </summary>
        public bool ClosesActionSummary => Panel != DecisionPanel.None || EarlyPayment != null;

        /// <summary>
        /// The Turn Recap the screen opens under the LOG pill once the Action Summary cards have played: what the opponents did
        /// since the viewer's previous turn. Present from the start of a Human Player's turn when at least one opponent moved,
        /// until the viewer closes it or plays; null otherwise, with the Action Summary setting off, while the Handoff Screen
        /// hides the game, in the Spectator View and in a Tutorial Game.
        /// </summary>
        public TurnRecap TurnRecap { get; }

        /// <summary>
        /// The opponents that arrived at Match Point (two Complete Systems) among <see cref="EventsToPlay"/>, each once per
        /// stretch at Match Point: the screen warns of them once the events have played. Empty when none did, while the Handoff
        /// Screen hides the game, and once the events have played. Never holds the viewer; the Spectator View hears of everyone.
        /// </summary>
        public IReadOnlyList<PlayerId> MatchPointAlerts { get; }

        /// <summary>
        /// The Tip the screen shows now, as a small note that closes on a click or after <see cref="HotSeatSession.TipSeconds"/>;
        /// null when none shows, while the Handoff Screen hides the game, in the Spectator View and in a Tutorial Game.
        /// </summary>
        public Tip? Tip { get; }

        /// <summary>
        /// In a Tutorial Game, the coach message of the current step, which allows only its own move: every other card and
        /// control is left out of <see cref="SelectableCards"/>, <see cref="DropZones"/>, <see cref="PlayOptions"/> and the
        /// like, for the screen to dim. Null in a real game, while the Handoff Screen hides the game, once the Tutorial
        /// Game is complete, and while the screen is not the Human Player's to act on: events playing or an AI Player acting.
        /// A step that is met opens the next at once; its message waits until it is the Human Player's move.
        /// </summary>
        public CoachNote Coach { get; }

        /// <summary>
        /// Whether the Tutorial Game is complete: its last step's goal is met and the events that met it have played. Input
        /// stays locked; the screen offers "Play a real match" and the main menu.
        /// </summary>
        public bool TutorialComplete { get; }

        /// <summary>
        /// The Payment Ledger still open once the events have played: a payer of its demand is still to be asked or to
        /// pay. While the viewer pays, their row holds the cards chosen so far. Null when no payer is awaited, so the
        /// ledger closes. The Handoff Screen shows it too, in the form every viewer may see: the rows, their states, the cards
        /// already paid and the totals, but never anyone's chosen cards.
        /// </summary>
        public PaymentLedger Ledger { get; }

        /// <summary>
        /// Whether the viewer pays, on the Payment Sheet: it is their turn to pay (the Payment Ledger is open and their row of it is the one
        /// paying), or the payers ahead of them are still being asked and the sheet is open for them to prepare their payment
        /// (<see cref="EarlyPayment"/>).
        /// </summary>
        public bool ViewerPays => EarlyPayment != null || (Panel == DecisionPanel.Payment && Ledger?.RowOf(Viewer)?.State == PayerState.Paying);

        /// <summary>
        /// While the payers ahead of the viewer are still being asked and the viewer has cards to pay with, what the Payment Sheet holds
        /// for them until GameCore asks them; null otherwise, including when it is their turn to pay.
        /// </summary>
        public EarlyPayment EarlyPayment { get; }

        /// <summary>
        /// The Payment Sheet the viewer pays on while it is their turn to pay and they have cards to pay with; null otherwise, so
        /// a payer with nothing to pay gets no sheet.
        /// </summary>
        public PaymentSheet PaymentSheet => _paymentSheetBuilt ? _paymentSheet : BuildPaymentSheet();

        private PaymentSheet _paymentSheet;
        private bool _paymentSheetBuilt;

        private PaymentSheet BuildPaymentSheet()
        {
            _paymentSheet = PaymentSheet.Of(this);
            _paymentSheetBuilt = true;
            return _paymentSheet;
        }

        /// <summary>Whether the viewer has cards they can choose for Auto-Pick in their Payment Ledger row.</summary>
        public bool CanAutoPickPayment => ViewerPays && SelectableCards.Count > 0;

        /// <summary>
        /// While the viewer pays and has chosen cards, the line saying where they go and what is overpaid (see
        /// <see cref="Notifications.PaymentOutcome"/>); null otherwise.
        /// </summary>
        public string PaymentOutcome => ViewerPays ? Notifications.PaymentOutcome(Ledger.RowOf(Viewer), NameOf(Ledger.Creditor)) : null;

        /// <summary>The card being played or moved: the one whose play menu is open, or whose target is being chosen. Null otherwise.</summary>
        public int? SelectedCard { get; }

        /// <summary>
        /// The play menu of <see cref="SelectedCard"/>, one entry per way to play it: the plays that use the card for what
        /// it does first, then putting it in the Vault when it can go there; empty while no menu is open. A way to play it
        /// that is not legal now stays listed, locked, with its <see cref="PlayOption.LockReason"/>, after the plays.
        /// </summary>
        public IReadOnlyList<PlayOption> PlayOptions { get; }

        /// <summary>
        /// The Star Systems to choose from for the play being made; empty unless one is being chosen.
        /// </summary>
        public IReadOnlyCollection<StarSystemId> SelectableSystems { get; }

        /// <summary>
        /// While the Star System of a Tax Levy is being chosen, one offer per entry of <see cref="SelectableSystems"/> with
        /// what choosing it charges each payer; empty for any other choice.
        /// </summary>
        public IReadOnlyList<SystemTaxOffer> SystemTaxOffers { get; }

        /// <summary>Payment hints while choosing the target of a Bounty or Universal Tax Levy.</summary>
        public IReadOnlyList<PlayerPaymentOffer> PlayerPaymentOffers { get; }

        /// <summary>
        /// Whether unassigned, outside every Star System, can be chosen for the Rogue Planet being moved, besides
        /// <see cref="SelectableSystems"/>.
        /// </summary>
        public bool CanSelectUnassigned { get; }

        /// <summary>The players to choose from as the target of the play being made; empty unless one is being chosen.</summary>
        public IReadOnlyCollection<PlayerId> SelectablePlayers { get; }

        /// <summary>
        /// The play waiting to be confirmed, such as "Place in Draco", "Charge Player 2 5 Cr" or, for a Tax Levy with the
        /// amount it charges, "Charge every opponent 6 Cr (Draco Tax 3 Cr, doubled)"; null unless one is.
        /// </summary>
        public string Confirmation { get; }

        /// <summary>A line under the confirmation question saying what else can be done while it waits, such as "Pick another Complete System to change."; null without one.</summary>
        public string ConfirmationHint { get; }

        /// <summary>The cost and expected outcome of the confirmation, when it needs explanation.</summary>
        public string ConfirmationOutcome { get; }

        /// <summary>The confirmation button's action label.</summary>
        public string ConfirmLabel { get; } = "CONFIRM";

        /// <summary>The source and destination of a Dual Planet move awaiting confirmation.</summary>
        public IReadOnlyList<ConfirmationGroup> ConfirmationGroups { get; } = new ConfirmationGroup[0];

        /// <summary>
        /// What the open decision panel asks for, with the progress so far, such as "Choose 2 cards to discard (1 of 2)",
        /// "Pay Player 1 5 Cr (3 Cr chosen)", "Player 1 played Bounty on you: 5 Cr" or "Player 2 raised shields against
        /// your Bounty"; null without a panel.
        /// </summary>
        public string PanelText { get; }

        /// <summary>
        /// Instance ids of the cards chosen in the open decision panel (to discard or to pay with), or of the Double Taxes
        /// added to the Tax Levy waiting to be confirmed, in the order chosen.
        /// </summary>
        public IReadOnlyList<int> ChosenCards { get; }

        /// <summary>
        /// Instance ids of the cards to highlight as the valid targets of the play being made: the Planets a Spy Satellite
        /// or Planet Swap can take or give, or the cards of the Complete Systems a System Invasion can take, other than
        /// the <see cref="TargetedCards"/>; clicking one picks it in place of the target picked before for the same
        /// choice. They are also <see cref="SelectableCards"/>; empty unless a target is being chosen or can be switched.
        /// </summary>
        public IReadOnlyCollection<int> HighlightedCards { get; }

        /// <summary>
        /// Instance ids of the cards of the targets picked so far for a Spy Satellite, Planet Swap or System Invasion,
        /// such as the Planet to take and the one to give, or every card of the Complete System to invade. They are also
        /// <see cref="SelectableCards"/>: clicking one clears its target. Empty for any other play.
        /// </summary>
        public IReadOnlyCollection<int> TargetedCards { get; }

        /// <summary>
        /// The prompt for <see cref="HighlightedCards"/> or for a Star System choice that joins an Unassigned Rogue Planet.
        /// Null when neither choice is open.
        /// </summary>
        public string TargetText { get; }

        /// <summary>Whether End Turn is a legal move for the viewer now: the "End turn" button ends the turn.</summary>
        public bool CanEndTurn { get; }

        /// <summary>The plays the viewer has left this turn; null unless it is their turn and they can see it.</summary>
        public int? PlaysLeft { get; }

        /// <summary>
        /// Whether the Hand limit (ADR 0007) stops the viewer from ending their turn: it is their turn, they have plays
        /// left and more than <see cref="HandLimit"/> cards. The "End turn" button stays pressable then; pressing it only
        /// raises a <see cref="Notice"/>.
        /// </summary>
        public bool EndTurnBlocked { get; }

        /// <summary>
        /// While <see cref="EndTurnBlocked"/>, how many more cards the viewer has to play before they may end the turn:
        /// the cards over <see cref="HandLimit"/>, or the plays they have left when those are fewer; 0 otherwise.
        /// </summary>
        public int CardsToPlayFirst { get; }

        /// <summary>
        /// Why End Turn is locked, such as "Over the Hand limit: play 2 more cards", for the tooltip the key shows before
        /// it is pressed; null while it is not <see cref="EndTurnBlocked"/>.
        /// </summary>
        public string EndTurnLockReason => EndTurnBlocked
            ? $"Over the Hand limit: play {CardsToPlayFirst} more {(CardsToPlayFirst == 1 ? "card" : "cards")}" : null;

        /// <summary>
        /// A short hint for the turn status line, such as "Play 2 more cards first: 9 of 7 in hand", raised when the
        /// viewer presses End Turn while <see cref="EndTurnBlocked"/>; null until then, and again after their next play.
        /// </summary>
        public string Notice { get; }

        /// <summary>
        /// How many times the viewer has pressed End Turn while it was <see cref="EndTurnBlocked"/>, counting up for as
        /// long as the session lives. A change since the last screen means a fresh refusal, even with the same
        /// <see cref="Notice"/>, so the End Turn key can answer it.
        /// </summary>
        public int EndTurnRefusals { get; }

        /// <summary>
        /// How many moves the Tutorial Game's coach has refused so far: a move the open step does not accept (a card, a drop or
        /// End Turn). Each one raises it, for the screen to shake the coach and flash its instruction; 0 in a real game.
        /// </summary>
        public int CoachRefusals { get; }

        /// <summary>
        /// Whether the confirm button is enabled: for the <see cref="Confirmation"/>, "Discard" once the right number of
        /// cards is chosen, or "Pay" once the chosen cards are a payment GameCore accepts.
        /// </summary>
        public bool CanConfirm { get; }

        /// <summary>
        /// Whether the Shields Window's "Continue" button is enabled: the viewer is to answer an action in a Shield Chain
        /// and may raise no shields, letting the action take effect as its target or be cancelled as its player.
        /// </summary>
        public bool CanAcceptAction { get; }

        /// <summary>
        /// Whether the "Raise Shields" button is enabled: the viewer is to answer an action and may play a Raise Shields,
        /// in the Shields Window or beside the payment a demand leads to.
        /// </summary>
        public bool CanRaiseShields { get; }

        /// <summary>Why the offered Raise Shields is disabled, or null when there is no reason to show.</summary>
        public string RaiseShieldsDisabledReason { get; }

        /// <summary>
        /// The hand cards whose special use is available right now: a Raise Shields while the viewer may answer an action
        /// (<see cref="CanRaiseShields"/>), a Double Tax while a chosen levy's confirm step offers adding or removing it.
        /// Derived from the legal choices; the screen glows and hops these.
        /// </summary>
        public IReadOnlyCollection<int> UsableSpecialCards { get; }

        /// <summary>
        /// Whether the viewer is answering an action played on them, paying a demand (<see cref="DecisionPanel.Payment"/>) or under the
        /// Shields Window (<see cref="DecisionPanel.Shields"/>): the only hand cards usable right then are the ones of
        /// <see cref="UsableSpecialCards"/>, a Raise Shields that can answer, and every other hand card is dimmed and takes no click.
        /// </summary>
        public bool HandAnswersOnly => Panel == DecisionPanel.Payment || Panel == DecisionPanel.Shields || EarlyPayment != null;

        /// <summary>
        /// Whether the hand holds a card the viewer can play right now while they answer (see <see cref="HandAnswersOnly"/>): a Raise
        /// Shields that can answer the action. The HAND button glows with it.
        /// </summary>
        public bool ShieldsPlayableFromHand => HandAnswersOnly && Hand.Any(c => UsableSpecialCards.Contains(c.InstanceId));

        /// <summary>
        /// Whether the hand card is usable while the viewer answers an action played on them: a Raise Shields that can answer
        /// (see <see cref="HandAnswersOnly"/>). False for any card outside the hand.
        /// </summary>
        public bool IsUsableWhileAnswering(int cardId) =>
            HandAnswersOnly && UsableSpecialCards.Contains(cardId) && Hand.Any(c => c.InstanceId == cardId);

        /// <summary>The Shield Chain the viewer is to answer, as the Shields Window or the payment shows it; null outside one.</summary>
        public ShieldPrompt ShieldPrompt { get; }

        /// <summary>
        /// Whether the cancel button, or Escape, has something to undo: it abandons the play in progress, or else closes
        /// the Played Pile or the Move Log.
        /// </summary>
        public bool CanCancel { get; }

        /// <summary>What the player a decision waits on is asked to do, in English.</summary>
        public string Prompt { get; }

        /// <summary>
        /// The open decision panel: <see cref="DecisionPanel.Shields"/> for the Shields Window,
        /// <see cref="DecisionPanel.Payment"/> for a payment, also while the demand behind it can still be shielded
        /// against (<see cref="CanRaiseShields"/>), and <see cref="DecisionPanel.RoguePlanet"/> for a received Planet.
        /// </summary>
        public DecisionPanel Panel { get; }

        /// <summary>
        /// The seconds left before the Shields Window lets the action through, out of <see cref="ShieldsWindowTimeLimit"/>;
        /// null while it is not open and, without a Turn Timer, always: the window then waits for the player's answer.
        /// </summary>
        public float? ShieldsWindowTimeLeft { get; }

        /// <summary>
        /// How many seconds the open Shields Window lasts, half the Turn Timer; null while it is not open or has no time limit.
        /// </summary>
        public float? ShieldsWindowTimeLimit { get; }

        /// <summary>
        /// The whole seconds the Turn Timer has left for the decision waiting on the Human Player at the screen, rounded
        /// up: their turn's, their discard's, or their payment's on another player's turn. Null while the Turn Timer is
        /// off or times nothing: on an AI Player's decision, in a Shields Window, while the game is hidden. It stands
        /// still while events play.
        /// </summary>
        public int? TurnTimeLeft { get; }

        /// <summary>The full duration of the timed decision, so its countdown ring can show the fraction left.</summary>
        public float? TurnTimeLimit { get; }

        /// <summary>Number of Turn Timer expirations in this session, so redraws do not repeat the TIME UP stamp.</summary>
        public int TurnTimerExpirations { get; }

        /// <summary>
        /// Events to play in order, as the <see cref="Viewer"/> may see them; empty once played. <see cref="View"/>
        /// already shows their outcome. The screen reports when it has played them all.
        /// </summary>
        public IReadOnlyList<GameEvent> EventsToPlay { get; }

        /// <summary>How fast to play <see cref="EventsToPlay"/>: <see cref="PlaybackSpeed.Fast"/> while the player holds the speed-up key.</summary>
        public PlaybackSpeed Playback { get; }

        /// <summary>Whether the Handoff Screen hides the game until the next player confirms they are at the screen.</summary>
        public bool ShowsHandoffScreen { get; }

        /// <summary>Whether intents are ignored, because events are still playing or a decision waits on an AI Player.</summary>
        public bool InputLocked { get; }

        /// <summary>Why the last intent was refused by GameCore, or null. Never expected in normal play.</summary>
        public string Rejection { get; }

        /// <summary>The Played Pile's cards in the order they were discarded, while the player looks at them; null while it is closed.</summary>
        public IReadOnlyList<Card> PlayedPile { get; }

        /// <summary>
        /// The player who discarded or played the top card of the Played Pile, from the game events the session has seen;
        /// null when the pile is empty, the owner is unknown or the Handoff Screen hides the game. Public information.
        /// </summary>
        public PlayerId? PlayedPileTopOwner { get; }

        /// <summary>The draw pile holds fewer than <see cref="LowDrawPileBelow"/> cards, so its count shows as a warning.</summary>
        public bool IsDrawPileLow { get; }

        /// <summary>The draw pile size under which <see cref="IsDrawPileLow"/> is on.</summary>
        public const int LowDrawPileBelow = 12;

        /// <summary>
        /// The Move Log: one line per event the <see cref="Viewer"/> may see since the game started, oldest first, such as
        /// "Player 2 drew 2 cards."; the lines of <see cref="EventsToPlay"/> join once they have played. Empty while the
        /// Handoff Screen hides the game.
        /// </summary>
        public IReadOnlyList<string> MoveLog { get; }

        /// <summary>The winner screen, once the game is over and the events that ended it have played; null before.</summary>
        public WinnerScreen WinnerScreen { get; }

        /// <summary>The AI Player a decision waits on, whom the <see cref="Prompt"/> names; null when it waits on a Human Player or the game is over.</summary>
        public PlayerId? WaitingOnAI { get; }

        /// <summary>
        /// Whether the session waits for the "step AI" intent: a decision waits on an AI Player and no events play. The
        /// Unity layer sends it after a short pause, so the player can follow the AI Player's moves.
        /// </summary>
        public bool AIStepDue { get; }

        /// <summary>
        /// Whether the AI Player a step is due for is about to make a decision that takes a real search; the
        /// <see cref="Prompt"/> then says they are thinking. The Unity layer draws it, then sends the step a frame later.
        /// </summary>
        public bool AIThinking { get; }

        /// <summary>
        /// Whether the AI Player a step is due for has a single sensible option (see <see cref="LegalMoves.HasSingleOption"/>),
        /// or the speed-up key is held (see <see cref="HotSeatSession.SetSpeedUpHeld"/>): the Unity layer then sends the step
        /// at once, without the AI Speed delay. Implies <see cref="AIStepDue"/>.
        /// </summary>
        public bool AIStepInstant { get; }

        /// <summary>
        /// Whether the "hold to speed up" hint shows: an AI Player is on the move (a decision waits on them, or the events
        /// before it still play) and the game is neither hidden by the Handoff Screen nor over.
        /// </summary>
        public bool ShowsSpeedUpHint => WaitingOnAI != null && !ShowsHandoffScreen && WinnerScreen == null;

        /// <summary>
        /// Every player's hand, by player, in the Spectator View of a game with no Human Player; null otherwise, when only
        /// the <see cref="Viewer"/>'s hand is open.
        /// </summary>
        public IReadOnlyDictionary<PlayerId, IReadOnlyList<Card>> Hands { get; }

        /// <summary>
        /// Whether the screen shows the Spectator View: the game has no Human Player, every hand is open in
        /// <see cref="Hands"/>, the <see cref="Viewer"/> is the player whose turn it is and every event plays as it happened.
        /// </summary>
        public bool IsSpectatorView => Hands != null;

        /// <summary>
        /// This model as it is, except for the Table given: another <paramref name="hand"/>, or another
        /// <paramref name="view"/> with the viewer's <paramref name="vault"/> and Planet Group <paramref name="floor"/>
        /// and the cards <paramref name="selectableCards"/> and <paramref name="chosenCards"/>. A Table that is given
        /// is also the Table the viewer's cards arrive at (see <see cref="FloorOnArrival"/>). Every argument of the
        /// constructor is carried over: when the constructor gains one, it is added here.
        /// </summary>
        public ScreenModel With(IReadOnlyList<Card> hand = null, PlayerView view = null, IReadOnlyList<Card> vault = null,
            IReadOnlyList<FloorColumn> floor = null, IReadOnlyCollection<int> selectableCards = null, IReadOnlyList<int> chosenCards = null)
        {
            return new ScreenModel(Viewer, view ?? View, PlayerNames, Difficulties, Opponents, vault ?? Vault, hand ?? Hand,
                AutoSort, selectableCards ?? SelectableCards, SelectedCard, PlayOptions, SelectableSystems, CanSelectUnassigned,
                SelectablePlayers, Confirmation, chosenCards ?? ChosenCards, HighlightedCards, TargetedCards, TargetText,
                PlayedPile, MoveLog, CanEndTurn, CanConfirm, CanAcceptAction, CanRaiseShields, ShieldPrompt, CanCancel, Prompt,
                Panel, PanelText, ShieldsWindowTimeLeft, TurnTimeLeft, EventsToPlay, Playback, ShowsHandoffScreen, InputLocked,
                Rejection, WinnerScreen, WaitingOnAI, AIStepDue, AIThinking, Hands,
                dropZones: DropZones,
                floor: floor ?? Floor,
                ledgersToPlay: LedgersToPlay,
                ledger: Ledger,
                playedPileTopOwner: PlayedPileTopOwner,
                turnTimeLimit: TurnTimeLimit,
                winningHint: WinningHint,
                choiceSide: ChoiceSide,
                usableSpecialCards: UsableSpecialCards,
                playsLeft: PlaysLeft,
                endTurnBlocked: EndTurnBlocked,
                cardsToPlayFirst: CardsToPlayFirst,
                notice: Notice,
                endTurnRefusals: EndTurnRefusals,
                handPeakThisTurn: hand != null ? hand.Count : HandPeakThisTurn,
                receivedCards: ReceivedCards,
                floorOnArrival: floor ?? FloorOnArrival,
                vaultOnArrival: vault ?? VaultOnArrival,
                confirmationOutcome: ConfirmationOutcome,
                confirmLabel: ConfirmLabel,
                confirmationGroups: ConfirmationGroups,
                turnTimerExpirations: TurnTimerExpirations,
                summariesToPlay: SummariesToPlay,
                matchPointAlerts: MatchPointAlerts,
                aiStepInstant: AIStepInstant,
                tip: Tip,
                coach: Coach,
                tutorialComplete: TutorialComplete,
                systemTaxOffers: SystemTaxOffers,
                confirmationHint: ConfirmationHint,
                raiseShieldsDisabledReason: RaiseShieldsDisabledReason,
                playerPaymentOffers: PlayerPaymentOffers,
                turnRecap: TurnRecap,
                coachRefusals: CoachRefusals,
                holdsForActionSummary: HoldsForActionSummary,
                shieldsWindowTimeLimit: ShieldsWindowTimeLimit,
                earlyPayment: EarlyPayment);
        }

        public ScreenModel(
            PlayerId viewer,
            PlayerView view,
            IReadOnlyList<string> playerNames,
            IReadOnlyList<Difficulty?> difficulties,
            IReadOnlyList<OpponentTable> opponents,
            IReadOnlyList<Card> vault,
            IReadOnlyList<Card> hand,
            bool autoSort,
            IReadOnlyCollection<int> selectableCards,
            int? selectedCard,
            IReadOnlyList<PlayOption> playOptions,
            IReadOnlyCollection<StarSystemId> selectableSystems,
            bool canSelectUnassigned,
            IReadOnlyCollection<PlayerId> selectablePlayers,
            string confirmation,
            IReadOnlyList<int> chosenCards,
            IReadOnlyCollection<int> highlightedCards,
            IReadOnlyCollection<int> targetedCards,
            string targetText,
            IReadOnlyList<Card> playedPile,
            IReadOnlyList<string> moveLog,
            bool canEndTurn,
            bool canConfirm,
            bool canAcceptAction,
            bool canRaiseShields,
            ShieldPrompt shieldPrompt,
            bool canCancel,
            string prompt,
            DecisionPanel panel,
            string panelText,
            float? shieldsWindowTimeLeft,
            int? turnTimeLeft,
            IReadOnlyList<GameEvent> eventsToPlay,
            PlaybackSpeed playback,
            bool showsHandoffScreen,
            bool inputLocked,
            string rejection,
            WinnerScreen winnerScreen,
            PlayerId? waitingOnAI,
            bool aiStepDue,
            bool aiThinking,
            IReadOnlyDictionary<PlayerId, IReadOnlyList<Card>> hands,
            IReadOnlyDictionary<int, IReadOnlyList<DropOffer>> dropZones = null,
            IReadOnlyList<FloorColumn> floor = null,
            IReadOnlyList<PaymentLedger> ledgersToPlay = null,
            PaymentLedger ledger = null,
            PlayerId? playedPileTopOwner = null,
            float? turnTimeLimit = null,
            WinningHint winningHint = null,
            CardChoiceSide choiceSide = CardChoiceSide.Neither,
            IReadOnlyCollection<int> usableSpecialCards = null,
            int? playsLeft = null,
            bool endTurnBlocked = false,
            int cardsToPlayFirst = 0,
            string notice = null,
            int endTurnRefusals = 0,
            IReadOnlyCollection<int> receivedCards = null,
            IReadOnlyList<FloorColumn> floorOnArrival = null,
            IReadOnlyList<Card> vaultOnArrival = null,
            string confirmationOutcome = null,
            string confirmLabel = "CONFIRM",
            IReadOnlyList<ConfirmationGroup> confirmationGroups = null,
            int turnTimerExpirations = 0,
            IReadOnlyList<ActionSummary> summariesToPlay = null,
            IReadOnlyList<PlayerId> matchPointAlerts = null,
            bool aiStepInstant = false,
            Tip? tip = null,
            CoachNote coach = null,
            bool tutorialComplete = false,
            IReadOnlyList<SystemTaxOffer> systemTaxOffers = null,
            string confirmationHint = null,
            string raiseShieldsDisabledReason = null,
            IReadOnlyList<PlayerPaymentOffer> playerPaymentOffers = null,
            TurnRecap turnRecap = null,
            int handPeakThisTurn = 0,
            int coachRefusals = 0,
            bool holdsForActionSummary = false,
            float? shieldsWindowTimeLimit = null,
            EarlyPayment earlyPayment = null)
        {
            HoldsForActionSummary = holdsForActionSummary;
            CoachRefusals = coachRefusals;
            TurnRecap = turnRecap;
            HandPeakThisTurn = handPeakThisTurn;
            ConfirmationHint = confirmationHint;
            SystemTaxOffers = systemTaxOffers ?? new SystemTaxOffer[0];
            PlayerPaymentOffers = playerPaymentOffers ?? Array.Empty<PlayerPaymentOffer>();
            ConfirmationOutcome = confirmationOutcome;
            ConfirmLabel = confirmLabel;
            ConfirmationGroups = confirmationGroups ?? new ConfirmationGroup[0];
            Tip = tip;
            Coach = coach;
            TutorialComplete = tutorialComplete;
            AIStepInstant = aiStepInstant && aiStepDue;
            MatchPointAlerts = matchPointAlerts ?? new PlayerId[0];
            SummariesToPlay = summariesToPlay ?? new ActionSummary[0];
            PlaysLeft = playsLeft;
            EndTurnBlocked = endTurnBlocked;
            CardsToPlayFirst = cardsToPlayFirst;
            Notice = notice;
            EndTurnRefusals = endTurnRefusals;
            UsableSpecialCards = usableSpecialCards ?? new int[0];
            ChoiceSide = choiceSide;
            WinningHint = winningHint ?? WinningHint.None;
            PlayedPileTopOwner = playedPileTopOwner;
            IsDrawPileLow = view != null && view.DrawPileSize < LowDrawPileBelow;
            Ledger = ledger;
            Floor = floor ?? new FloorColumn[0];
            ReceivedCards = receivedCards ?? new int[0];
            FloorOnArrival = floorOnArrival ?? Floor;
            LedgersToPlay = ledgersToPlay ?? new PaymentLedger[0];
            DropZones = dropZones ?? new Dictionary<int, IReadOnlyList<DropOffer>>();
            Viewer = viewer;
            View = view;
            PlayerNames = playerNames;
            Difficulties = difficulties;
            Opponents = opponents;
            Vault = vault;
            VaultOnArrival = vaultOnArrival ?? vault;
            Hand = hand;
            AutoSort = autoSort;
            SelectableCards = selectableCards;
            SelectedCard = selectedCard;
            PlayOptions = playOptions;
            SelectableSystems = selectableSystems;
            CanSelectUnassigned = canSelectUnassigned;
            SelectablePlayers = selectablePlayers;
            Confirmation = confirmation;
            ChosenCards = chosenCards;
            HighlightedCards = highlightedCards;
            TargetedCards = targetedCards;
            TargetText = targetText;
            PlayedPile = playedPile;
            MoveLog = moveLog;
            CanEndTurn = canEndTurn;
            CanConfirm = canConfirm;
            CanAcceptAction = canAcceptAction;
            CanRaiseShields = canRaiseShields;
            RaiseShieldsDisabledReason = raiseShieldsDisabledReason;
            ShieldPrompt = shieldPrompt;
            CanCancel = canCancel;
            Prompt = prompt;
            Panel = panel;
            PanelText = panelText;
            ShieldsWindowTimeLeft = shieldsWindowTimeLeft;
            ShieldsWindowTimeLimit = shieldsWindowTimeLimit;
            EarlyPayment = earlyPayment;
            TurnTimeLeft = turnTimeLeft;
            TurnTimeLimit = turnTimeLimit;
            TurnTimerExpirations = turnTimerExpirations;
            EventsToPlay = eventsToPlay;
            Playback = playback;
            ShowsHandoffScreen = showsHandoffScreen;
            InputLocked = inputLocked;
            Rejection = rejection;
            WinnerScreen = winnerScreen;
            WaitingOnAI = waitingOnAI;
            AIStepDue = aiStepDue;
            AIThinking = aiThinking;
            Hands = hands;
        }

        public string NameOf(PlayerId player) => PlayerNames[player.Index];

        /// <summary>The Difficulty of <paramref name="player"/> if they are an AI Player; null for a Human Player.</summary>
        public Difficulty? DifficultyOf(PlayerId player) => Difficulties[player.Index];
    }

    /// <summary>
    /// An opponent's Table as their panel shows it: their Planet Groups and Unassigned Rogue Planets, and in the header
    /// their hand size, Vault total and Complete Systems, the plays they have left while it is their turn, and whether they play next.
    /// </summary>
    public sealed class OpponentTable
    {
        /// <summary>Whether this opponent holds Complete Systems of two different Star Systems.</summary>
        public bool IsMatchPoint => CoreInfo.IsMatchPoint(CompleteSystems);
        public PlayerId Player { get; }

        /// <summary>
        /// The columns of their Table, as on the Holo Floor: their Planet Groups in the order of their Table, each with its
        /// Star System's Tax, then their Unassigned Rogue Planets. Their miniature Holo Floor and opened Comm Pod draw these.
        /// </summary>
        public IReadOnlyList<FloorColumn> Floor { get; }

        public int HandSize { get; }

        /// <summary>The Crystals in their Vault.</summary>
        public int VaultTotal { get; }

        /// <summary>The cards of their Vault (a public zone), from the highest Cash Value, cards of equal value in the order they went in, for an opened Comm Pod.</summary>
        public IReadOnlyList<Card> VaultCards { get; }

        /// <summary>Their Complete Systems as they count towards winning: one per Star System.</summary>
        public int CompleteSystems { get; }

        /// <summary>The plays they have left while it is their turn, out of <see cref="CoreInfo.MaxPlaysPerTurn"/>; null otherwise.</summary>
        public int? PlaysLeft { get; }

        /// <summary>Whether their turn comes after the active player's.</summary>
        public bool IsNext { get; }

        /// <summary>Whether it is their turn, so their Comm Pod pulses.</summary>
        public bool IsActive => PlaysLeft != null;

        /// <summary>
        /// The Last Move Tag of their latest resolved move ("CHARGED YOU 5◆", see <see cref="MovePhrasing"/>).
        /// </summary>
        public string LastMoveTag { get; }

        /// <summary>The position of the event behind the tag, stable across redraws.</summary>
        public int? LastMoveTagSequence { get; }

        public OpponentTable(PlayerId player, IReadOnlyList<FloorColumn> floor, int handSize, int vaultTotal,
            IReadOnlyList<Card> vaultCards, int completeSystems, int? playsLeft, bool isNext, string lastMoveTag = null,
            int? lastMoveTagSequence = null)
        {
            LastMoveTag = lastMoveTag;
            LastMoveTagSequence = lastMoveTagSequence;
            Player = player;
            Floor = floor;
            HandSize = handSize;
            VaultTotal = vaultTotal;
            VaultCards = vaultCards;
            CompleteSystems = completeSystems;
            PlaysLeft = playsLeft;
            IsNext = isNext;
        }
    }

    /// <summary>Where a Planet Group lies among the Planet Groups of its Star System on a Table.</summary>
    public static class TableGroup
    {
        /// <summary>
        /// The number of <c>groups[index]</c> among the Planet Groups of its Star System in <paramref name="groups"/>,
        /// counting from 1 in Table order, or null when it is the only one; so two Planet Groups of one Star System read
        /// as separate groups, such as the Complete System System Invasion can take and the Planets beside it.
        /// </summary>
        public static int? NumberOf(IReadOnlyList<PlanetGroup> groups, int index)
        {
            var system = groups[index].System;
            if (groups.Count(g => g.System == system) < 2) return null;
            return IndexInSystem(groups, index) + 1;
        }

        /// <summary>
        /// The position of <c>groups[index]</c> among the Planet Groups of its Star System in <paramref name="groups"/>,
        /// counting from 0 in Table order (0 for the only one); <see cref="NumberOf"/> less one, and the index of its
        /// Drop Zone (<see cref="DropZone.OfPlanetGroup"/>).
        /// </summary>
        public static int IndexInSystem(IReadOnlyList<PlanetGroup> groups, int index) =>
            groups.Take(index).Count(g => g.System == groups[index].System);
    }

    /// <summary>What an entry of the play menu does with the card, which the screen shows in its own colour.</summary>
    public enum PlayKind
    {
        /// <summary>Uses the card for what it does: places a Planet or add-on, or plays an action or Tax Levy.</summary>
        Primary,

        /// <summary>Puts the card in the Vault for its Cash Value.</summary>
        Vault,
    }

    /// <summary>One entry of the play menu of the <see cref="ScreenModel.SelectedCard"/>.</summary>
    public sealed class PlayOption
    {
        /// <summary>How the entry reads, such as "Place in Draco" or "Put in Vault (3 Cr)".</summary>
        public string Label { get; }

        /// <summary>Whether the entry plays the card for what it does or puts it in the Vault.</summary>
        public PlayKind Kind { get; }

        /// <summary>
        /// Why the entry cannot be chosen now, in one plain sentence such as "No Cygnus or Lyra on your table yet."; null
        /// when it can. The screen shows a locked entry dimmed with a lock, and the sentence in a tooltip.
        /// </summary>
        public string LockReason { get; }

        /// <summary>Whether the entry is not a legal play now: choosing it does nothing, <see cref="LockReason"/> says why.</summary>
        public bool IsLocked => LockReason != null;

        /// <summary>An entry reading <paramref name="label"/> that does what <paramref name="kind"/> says, locked for <paramref name="lockReason"/> if given.</summary>
        public PlayOption(string label, PlayKind kind, string lockReason = null)
        {
            Label = label;
            Kind = kind;
            LockReason = lockReason;
        }

        public override string ToString() => Label;
    }

    /// <summary>The Shields Window prompt and the Shield Chain behind it.</summary>
    public sealed class ShieldPrompt
    {
        /// <summary>One line per Raise Shields in order, such as "Player 2 raised shields: the Bounty is cancelled"; empty before anyone raised shields.</summary>
        public IReadOnlyList<string> Chain { get; }

        /// <summary>
        /// What happened to the action and what the viewer can do about it.
        /// </summary>
        public string Status { get; }

        /// <summary>Whether the action is cancelled as the chain stands.</summary>
        public bool ActionIsCancelled { get; }

        /// <summary>
        /// Who the window is about: "Incoming · Player 1" when the viewer is the target of an action, "Shields raised ·
        /// Player 2" when the viewer is the action's player and its target raised shields against it.
        /// </summary>
        public string Source { get; }

        /// <summary>The action card played, with the Double Taxes played with it: "Spy Satellite", "Regional Tax Levy with 1 Double Tax".</summary>
        public string Action { get; }

        /// <summary>
        /// Who or what the action is aimed at, as the viewer reads it: "your Orion Planet", "your Complete System Orion" or
        /// "you" when they are its target, otherwise the target's name such as "Player 2".
        /// </summary>
        public string Target { get; }

        /// <summary>
        /// The other player of the action, the one the decision bar shows: the player who acted when the viewer is its target,
        /// the target who raised shields when the viewer is the player who acted.
        /// </summary>
        public PlayerId Counterpart { get; }

        /// <summary>The action card as played; it shows beside the Counterpart's Comm Pod.</summary>
        public Card PlayedCard { get; }

        /// <summary>
        /// The ids of the Planets the action would take, wherever they lie on the table: the one Planet of a Spy Satellite or
        /// Planet Swap, every card of the Planet Group a System Invasion takes. Empty for an action that demands Crystals.
        /// They glow red.
        /// </summary>
        public IReadOnlyCollection<int> TakenPlanets { get; }

        /// <summary>The id of the Planet a Planet Swap would give the target, which glows teal; null for any other action.</summary>
        public int? GivenPlanet { get; }

        /// <summary>The bar's first line: who it is about and what: "VEX · PLANET SWAP", "ADA · SHIELDS RAISED".</summary>
        public string BarTitle { get; }

        /// <summary>
        /// The bar's second line. At the first link what the action would do ("Your Centaurus ⇄ Vex's Lyra"), at every later
        /// link the question for the viewer, which is <see cref="Status"/>.
        /// </summary>
        public string BarText { get; }

        public ShieldPrompt(IReadOnlyList<string> chain, string status, bool actionIsCancelled, string source, string action, string target,
            PlayerId counterpart = default, Card playedCard = null, IReadOnlyCollection<int> takenPlanets = null, int? givenPlanet = null,
            string barTitle = null, string barText = null)
        {
            Source = source;
            Action = action;
            Target = target;
            Chain = chain;
            Status = status;
            ActionIsCancelled = actionIsCancelled;
            Counterpart = counterpart;
            PlayedCard = playedCard;
            TakenPlanets = takenPlanets ?? new int[0];
            GivenPlanet = givenPlanet;
            BarTitle = barTitle ?? Source;
            BarText = barText ?? Status;
        }
    }

    /// <summary>A Game Summary row with its winner mark for the winner screen.</summary>
    public sealed class WinnerSummaryRow
    {
        private readonly GameSummaryRow _summary;
        public PlayerId Player => _summary.Player;
        public int TurnsPlayed => _summary.TurnsPlayed;
        public int CrystalsCollected => _summary.CrystalsCollected;
        public int PlanetsTaken => _summary.PlanetsTaken;
        public int ActionsBlocked => _summary.ActionsBlocked;
        public int CompleteSystems => _summary.CompleteSystems;
        public int VaultValue => _summary.VaultValue;
        public bool IsWinner { get; }

        public WinnerSummaryRow(GameSummaryRow summary, bool isWinner)
        {
            _summary = summary;
            IsWinner = isWinner;
        }
    }

    /// <summary>Who won, how the game ended, their Complete Systems and every Game Summary row.</summary>
    public sealed class WinnerScreen
    {
        /// <summary>Every winner in seat order; more than one in a Tie.</summary>
        public IReadOnlyList<PlayerId> Winners { get; }

        /// <summary>Public Game Summary rows in seat order, with every winner marked.</summary>
        public IReadOnlyList<WinnerSummaryRow> Summary { get; }

        public GameEnding Ending { get; }

        /// <summary>The heading naming the winners, such as "Player 1 wins!" or "Player 1 and Player 3 tie!".</summary>
        public string Title { get; }

        /// <summary>
        /// The line under the heading: "with 3 Complete Systems", or after a Deck Exhaustion what won it, such as "The
        /// cards ran out: 2 Complete Systems and 14 Cr in the Vault".
        /// </summary>
        public string Note { get; }

        /// <summary>
        /// Each winner's Complete Systems with their Planets and add-ons, one per Star System as they count towards
        /// winning, in the order of their Table: three after a win by Complete Systems, unless one play completed more;
        /// any number, none included, after a Deck Exhaustion.
        /// </summary>
        public IReadOnlyDictionary<PlayerId, IReadOnlyList<PlanetGroup>> CompleteSystems { get; }

        /// <summary>How the winning move completed the game, if known.</summary>
        public string WinningMove { get; }

        public WinnerScreen(IReadOnlyList<PlayerId> winners, GameEnding ending, string title, string note,
            IReadOnlyDictionary<PlayerId, IReadOnlyList<PlanetGroup>> completeSystems, IReadOnlyList<WinnerSummaryRow> summary,
            string winningMove = null)
        {
            Winners = winners;
            Ending = ending;
            Title = title;
            Note = note;
            CompleteSystems = completeSystems;
            Summary = summary;
            WinningMove = winningMove;
        }
    }
}
