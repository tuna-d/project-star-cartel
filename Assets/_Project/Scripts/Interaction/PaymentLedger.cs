using System.Collections.Generic;
using System.Linq;
using StarCartel.GameCore;

namespace StarCartel.Interaction
{
    /// <summary>The demands a Payment Ledger shows.</summary>
    public enum PaymentKind
    {
        /// <summary>A payment whose demand the screen did not see the start of.</summary>
        Unknown,
        TaxLevy,
        Bounty,
        GalacticGala,
    }

    /// <summary>Where a payer of a Payment Ledger stands.</summary>
    public enum PayerState
    {
        /// <summary>Still to be asked: an earlier payer is answering.</summary>
        Waiting,

        /// <summary>Being asked now: choosing what to pay, or whether to raise shields.</summary>
        Paying,

        /// <summary>Handed over what they gave, which may be nothing when they had nothing to pay with.</summary>
        Paid,

        /// <summary>Raised shields, so the demand was cancelled for them and they paid nothing.</summary>
        Shielded,
    }

    /// <summary>
    /// One payer's row of the Payment Ledger: their state, what they owed, and once paid the cards in the order given with
    /// the running total and the notes. The cards given come only from a <see cref="PaymentMade"/> event, so the row shows
    /// exactly the cards that became public by being paid and reveals nothing hidden. While the viewer pays, their own row
    /// also holds the cards they have chosen so far.
    /// </summary>
    public sealed class LedgerRow
    {
        private static readonly Card[] NoCards = new Card[0];

        public PlayerId Payer { get; }

        public PayerState State { get; }

        /// <summary>The event of this payment, which the screen plays when the row fills; null until the payer has paid.</summary>
        public PaymentMade Event { get; }

        /// <summary>What the payer owed; null when that is not known (a payment whose demand the screen never saw), so no figure is shown.</summary>
        public int? Owed { get; }

        /// <summary>The cards given, money and Planets, in the order given; empty until paid.</summary>
        public IReadOnlyList<Card> Given { get; }

        /// <summary>The total after each card of <see cref="Given"/>: Planets count for their Cash Value.</summary>
        public IReadOnlyList<int> RunningTotals { get; }

        /// <summary>Everything given, in Crystals.</summary>
        public int Total => RunningTotals.Count == 0 ? 0 : RunningTotals[RunningTotals.Count - 1];

        /// <summary>
        /// How much more than owed was given. No change is given, so the receiver keeps it. 0 when the payer gave exactly
        /// or less than owed (everything they could pay with, when less).
        /// </summary>
        public int Overpaid => Owed != null && Total > Owed.Value ? Total - Owed.Value : 0;

        /// <summary>The Planets among <see cref="Given"/>, in the order given.</summary>
        public IReadOnlyList<Card> Planets { get; }

        public bool PaidWithPlanets => Planets.Count > 0;

        /// <summary>Whether the payer paid and gave nothing, because they had nothing to pay with.</summary>
        public bool GaveNothing => State == PayerState.Paid && Given.Count == 0;

        /// <summary>Whether they gave nothing though their Table held cards: only Rogue Planets, which cannot be used to pay.</summary>
        public bool HeldOnlyRoguePlanets { get; }

        /// <summary>The cards the viewer has chosen to pay with so far, in the order chosen: only in the viewer's own row while they pay.</summary>
        public IReadOnlyList<Card> Chosen { get; }

        /// <summary>The Crystals <see cref="Chosen"/> is worth: the "paid" of "paid / owed".</summary>
        public int ChosenTotal => Chosen.Sum(c => c.Definition.CashValue);

        internal LedgerRow(PaymentMade payment, int? owed)
            : this(payment.Payer, PayerState.Paid, owed, payment, null)
        {
        }

        internal LedgerRow(PlayerId payer, PayerState state, int? owed, PaymentMade payment = null, IReadOnlyList<Card> chosen = null)
        {
            Payer = payer;
            State = state;
            Event = payment;
            Owed = owed;
            Given = payment?.Cards.ToArray() ?? NoCards;
            var total = 0;
            RunningTotals = Given.Select(c => total += c.Definition.CashValue).ToArray();
            Planets = Given.Where(c => c.Definition.IsPlanet).ToArray();
            HeldOnlyRoguePlanets = payment != null && payment.HeldOnlyRoguePlanets;
            Chosen = chosen ?? NoCards;
        }
    }

    /// <summary>
    /// The Payment Ledger of one demand (Tax Levy, Bounty or Galactic Gala): the card played, what it charges each payer,
    /// who receives it, and one row per payer in turn order with their state. It is open while a payer is still to be asked
    /// or to pay, and closes once every payer has paid or raised shields.
    /// </summary>
    public sealed class PaymentLedger
    {
        /// <summary>
        /// Names the demand, the same in every ledger stated for it, so one panel serves it from start to end; 0 for a
        /// payment whose demand the screen did not see the start of and could not tell from the game.
        /// </summary>
        public int DemandId { get; }

        /// <summary>
        /// The first of <see cref="Rows"/> paid in the events being played; the rows before it were paid, and played,
        /// earlier. <see cref="Rows"/>' count when none is paid in them.
        /// </summary>
        public int FirstNewRow { get; }

        /// <summary>Whether a payer is still to be asked or to pay, so the ledger stays open instead of sending the cards on to the receiver.</summary>
        public bool IsOpen { get; }

        public PaymentKind Kind { get; }

        /// <summary>The player who played the demand and receives what is paid.</summary>
        public PlayerId Creditor { get; }

        /// <summary>The Tax Levy, Bounty or Galactic Gala played, shown large; null when the screen did not see it played.</summary>
        public Card PlayedCard { get; }

        /// <summary>The Double Taxes played with a Tax Levy, in the order played.</summary>
        public IReadOnlyList<Card> DoubleTaxes { get; }

        /// <summary>The Planet Group's Star System a Tax Levy charged, marked with its Tax; null for Bounty and Galactic Gala.</summary>
        public StarSystemId? ChargedSystem { get; }

        /// <summary>What each payer is charged, doubled for each Double Tax; 0 when unknown.</summary>
        public int Amount { get; }

        /// <summary>The Tax of the charged Planet Group before any Double Tax, which its column is marked with; 0 for Bounty and Galactic Gala.</summary>
        public int ChargedTax => ChargedSystem == null ? 0 : Amount >> DoubleTaxes.Count;

        /// <summary>One row per payer, in turn order: those who answered, the one being asked, then those still waiting.</summary>
        public IReadOnlyList<LedgerRow> Rows { get; }

        /// <summary>The row of <paramref name="payer"/>, or null when they do not pay this demand.</summary>
        public LedgerRow RowOf(PlayerId payer) => Rows.FirstOrDefault(r => r.Payer == payer);

        internal PaymentLedger(PaymentBreakdown.Demand demand, PlayerId creditor, IReadOnlyList<LedgerRow> rows, int firstNewRow, bool isOpen)
        {
            DemandId = demand?.Id ?? 0;
            FirstNewRow = firstNewRow;
            IsOpen = isOpen;
            Kind = demand?.Kind ?? PaymentKind.Unknown;
            Creditor = creditor;
            PlayedCard = demand?.Card;
            DoubleTaxes = demand?.DoubleTaxes ?? new Card[0];
            ChargedSystem = demand?.System;
            Amount = demand?.Amount ?? 0;
            Rows = rows;
        }
    }

    /// <summary>
    /// States, from the payment events and the decisions the game waits for, the Payment Ledger of each demand (Tax Levy
    /// with or without Double Tax, Bounty, Galactic Gala). A payment can be made in a later batch of events than the demand
    /// that asked for it, so <see cref="Record"/> is fed every event as it happens and remembers what each payment
    /// answered; <see cref="LedgersOf"/> then states the ledgers of the events being played, and <see cref="Open"/> the
    /// ledger still open once they have played.
    /// </summary>
    public sealed class PaymentBreakdown
    {
        internal sealed class Demand
        {
            public int Id;
            public PlayerId Creditor;

            /// <summary>The payers who answered, in order: their payment, or null when they raised shields, and what they owed.</summary>
            public readonly List<(PlayerId Payer, PaymentMade Payment, int? Owed)> Answered = new List<(PlayerId, PaymentMade, int?)>();

            /// <summary>The payer being asked, as of the last <see cref="Record"/>; null when none is.</summary>
            public PlayerId? Paying;

            /// <summary>The payers still to be asked after <see cref="Paying"/>, in order, as of the last <see cref="Record"/>.</summary>
            public IReadOnlyList<PlayerId> Waiting = new PlayerId[0];

            public bool Open => Paying != null || Waiting.Count > 0;
            public PaymentKind Kind;
            public Card Card;
            public IReadOnlyList<Card> DoubleTaxes;
            public StarSystemId? System;
            public int Amount;
        }

        private readonly struct Answer
        {
            public Demand Demand { get; }
            public int? Owed { get; }

            public Answer(Demand demand, int? owed)
            {
                Demand = demand;
                Owed = owed;
            }
        }

        private static readonly TargetedAction[] NoActions = new TargetedAction[0];

        private readonly Dictionary<PaymentMade, Answer> _answers = new Dictionary<PaymentMade, Answer>();
        private readonly Dictionary<PlayerId, int> _owed = new Dictionary<PlayerId, int>();
        private Demand _current;
        private int _lastId;

        /// <summary>The demand a payer is still to be asked or to pay for, as of the last <see cref="Record"/>; null when there is none.</summary>
        public int? OpenDemand => _current != null && _current.Open ? _current.Id : (int?)null;

        /// <summary>The ledgers of <paramref name="events"/> on their own, when nothing came before them.</summary>
        public static IReadOnlyList<PaymentLedger> Of(IReadOnlyList<GameEvent> events)
        {
            var breakdown = new PaymentBreakdown();
            breakdown.Record(events);
            return breakdown.LedgersOf(events);
        }

        /// <summary>
        /// Takes note of events as they happen, in order: which demand each payment answers, what the payer owed and who
        /// raised shields. <paramref name="pending"/> is the decision the game waits for after them and
        /// <paramref name="actionsToResolve"/> the actions still to be put to their targets, which say who of the last
        /// demand is being asked and who is still waiting.
        /// </summary>
        public void Record(IEnumerable<GameEvent> events, PendingDecision pending = null, IReadOnlyList<TargetedAction> actionsToResolve = null)
        {
            foreach (var gameEvent in events)
            {
                switch (gameEvent)
                {
                    case TaxLevied levy:
                        Begin(new Demand
                        {
                            Creditor = levy.Player, Kind = PaymentKind.TaxLevy, Card = levy.Levy, DoubleTaxes = levy.DoubleTaxes, System = levy.System, Amount = levy.Amount,
                        });
                        break;
                    case ActionPlayed action when action.Card.Definition.ActionType == ActionType.Bounty:
                        Begin(new Demand { Creditor = action.Player, Kind = PaymentKind.Bounty, Card = action.Card, Amount = CoreInfo.BountyAmount });
                        break;
                    case ActionPlayed action when action.Card.Definition.ActionType == ActionType.GalacticGala:
                        Begin(new Demand { Creditor = action.Player, Kind = PaymentKind.GalacticGala, Card = action.Card, Amount = CoreInfo.GalacticGalaAmount });
                        break;
                    case PaymentRequired required:
                        _owed[required.Payer] = required.Amount;
                        break;
                    case PaymentMade payment:
                        var known = _owed.TryGetValue(payment.Payer, out var owed) ? owed : (int?)null;
                        _answers[payment] = new Answer(_current, known);
                        _owed.Remove(payment.Payer);
                        _current?.Answered.Add((payment.Payer, payment, known ?? _current.Amount));
                        break;
                    case ActionCancelled cancelled when _current != null && Answers(_current, cancelled.Action):
                        _current.Answered.Add((cancelled.Action.Target, null, _current.Amount));
                        break;
                }
            }
            if (_current == null) return;
            var asked = Asked(_current, pending);
            _current.Paying = asked;
            _current.Waiting = (actionsToResolve ?? NoActions).Where(a => Answers(_current, a)).Select(a => a.Target)
                .Where(p => p != asked && _current.Answered.All(done => done.Payer != p)).ToArray();
        }

        /// <summary>Whether <paramref name="action"/> is one of the demands of <paramref name="demand"/>, put to one of its payers.</summary>
        private static bool Answers(Demand demand, TargetedAction action) =>
            action.Player == demand.Creditor && action.Amount > 0
            && (demand.Card == null || action.Card.InstanceId == demand.Card.InstanceId);

        /// <summary>The payer of <paramref name="demand"/> that <paramref name="pending"/> asks to pay or to raise shields; null when it asks none.</summary>
        private static PlayerId? Asked(Demand demand, PendingDecision pending)
        {
            switch (pending)
            {
                case PaymentDecision payment when payment.Creditor == demand.Creditor:
                    return payment.Player;
                case ShieldDecision shields when Answers(demand, shields.Action):
                    return shields.Action.Target;
                default:
                    return null;
            }
        }

        /// <summary>
        /// Takes note of the demand <paramref name="pending"/> is part of, for a game started at it (a scenario): the
        /// screen never saw it played, so its card is not known, but who is charged how much is.
        /// </summary>
        public void Resume(PendingDecision pending, IReadOnlyList<TargetedAction> actionsToResolve)
        {
            switch (pending)
            {
                case PaymentDecision payment:
                    Begin(new Demand { Creditor = payment.Creditor, Amount = payment.Amount });
                    _owed[payment.Player] = payment.Amount;
                    break;
                case ShieldDecision shields when shields.Action.Amount > 0:
                    Begin(new Demand { Creditor = shields.Action.Player, Amount = shields.Action.Amount });
                    break;
                default:
                    return;
            }
            Record(new GameEvent[0], pending, actionsToResolve);
        }

        private void Begin(Demand demand)
        {
            demand.Id = ++_lastId;
            _current = demand;
            _owed.Clear();
        }

        /// <summary>
        /// The ledgers of the payments among <paramref name="events"/>, in order: payments of one demand are one ledger,
        /// whatever happens between them, stating every payer as they stand now and which rows these events pay. Events
        /// not <see cref="Record"/>ed state what they can alone.
        /// </summary>
        public IReadOnlyList<PaymentLedger> LedgersOf(IReadOnlyList<GameEvent> events)
        {
            var ledgers = new List<PaymentLedger>();
            Demand demand = null;
            PlayerId? creditor = null;
            var paid = new List<PaymentMade>();

            void Flush()
            {
                if (paid.Count > 0) ledgers.Add(LedgerOf(demand, creditor.Value, paid));
                paid.Clear();
            }

            foreach (var payment in events.OfType<PaymentMade>())
            {
                var answer = _answers.TryGetValue(payment, out var known) ? known : default;
                if (paid.Count > 0 && (answer.Demand != demand || payment.Creditor != creditor)) Flush();
                demand = answer.Demand;
                creditor = payment.Creditor;
                paid.Add(payment);
            }
            Flush();
            return ledgers;
        }

        /// <summary>
        /// The ledger still open once the recorded events have played, with <paramref name="chosen"/> in the row of
        /// <paramref name="viewer"/> while they are the one paying; null when no payer is awaited.
        /// </summary>
        public PaymentLedger Open(PlayerId viewer, IReadOnlyList<Card> chosen)
        {
            if (_current == null || !_current.Open) return null;
            var rows = Rows(_current, viewer, chosen);
            return new PaymentLedger(_current, _current.Creditor, rows, rows.Count, true);
        }

        private PaymentLedger LedgerOf(Demand demand, PlayerId creditor, IReadOnlyList<PaymentMade> paid)
        {
            if (demand == null)
            {
                var alone = paid.Select(p => new LedgerRow(p, _answers.TryGetValue(p, out var a) ? a.Owed : null)).ToArray();
                return new PaymentLedger(null, creditor, alone, 0, false);
            }
            var rows = Rows(demand, null, null);
            var first = rows.ToList().FindIndex(r => r.Event != null && paid.Contains(r.Event));
            return new PaymentLedger(demand, creditor, rows, first < 0 ? rows.Count : first, demand.Open);
        }

        private IReadOnlyList<LedgerRow> Rows(Demand demand, PlayerId? viewer, IReadOnlyList<Card> chosen)
        {
            var rows = demand.Answered.Select(a => new LedgerRow(a.Payer, a.Payment == null ? PayerState.Shielded : PayerState.Paid,
                a.Owed, a.Payment)).ToList();
            if (demand.Paying is PlayerId paying)
            {
                var owed = _owed.TryGetValue(paying, out var known) ? known : demand.Amount;
                rows.Add(new LedgerRow(paying, PayerState.Paying, owed, chosen: paying == viewer ? chosen : null));
            }
            rows.AddRange(demand.Waiting.Select(p => new LedgerRow(p, PayerState.Waiting, demand.Amount)));
            return rows;
        }
    }

    /// <summary>
    /// How long the Payment Ledger holds once its last payer has paid, and what Reduce Motion leaves out of it. The speed-up
    /// key shortens playback as a whole and needs no rule here.
    /// </summary>
    public static class LedgerTiming
    {
        /// <summary>Seconds the ledger holds for one payer at Normal AI speed: long enough to read the cards given.</summary>
        public const float BaseHold = 1.4f;

        /// <summary>Seconds more it holds for each payer after the first.</summary>
        public const float HoldPerExtraRow = 0.5f;

        /// <summary>The AI step delay at Normal AI speed, which the hold is scaled against; <see cref="Settings"/> is its one source.</summary>
        private static readonly float NormalAIStepDelay = Settings.StepDelayOf(AISpeed.Normal);

        /// <summary>The least share of the hold left however quick the AI speed.</summary>
        private const float LeastScale = 0.25f;

        /// <summary>
        /// Seconds the ledger holds once every row is answered. When an AI Player plays the demand or pays it, the hold
        /// follows the AI speed (<paramref name="aiStepDelay"/> against Normal's): shorter when Fast, longer when Slow. A
        /// payment between Human Players is held the same at every AI speed.
        /// </summary>
        public static float HoldSeconds(PaymentLedger ledger, FeedbackContext context, float aiStepDelay)
        {
            var hold = BaseHold + HoldPerExtraRow * System.Math.Max(0, ledger.Rows.Count - 1);
            var involvesAI = context.IsAI(ledger.Creditor) || ledger.Rows.Any(r => context.IsAI(r.Payer));
            return involvesAI ? hold * System.Math.Max(LeastScale, aiStepDelay / NormalAIStepDelay) : hold;
        }

        /// <summary>Whether the ledger's trails and bursts play: Reduce Motion leaves them out, and every card still moves.</summary>
        public static bool ShowsTrailsAndBursts(FeedbackContext context) => !context.ReduceMotion;
    }
}
