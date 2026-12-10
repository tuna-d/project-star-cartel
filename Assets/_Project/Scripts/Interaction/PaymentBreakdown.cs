using System.Collections.Generic;
using System.Linq;
using StarCartel.GameCore;

namespace StarCartel.Interaction
{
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

        private readonly HashSet<PaymentMade> _timedOut = new HashSet<PaymentMade>();
        private readonly Dictionary<PaymentMade, Answer> _answers = new Dictionary<PaymentMade, Answer>();
        private readonly Dictionary<PlayerId, int> _owed = new Dictionary<PlayerId, int>();
        private Demand _current;
        private int _lastId;

        /// <summary>The demand a payer is still to be asked or to pay for, as of the last <see cref="Record"/>; null when there is none.</summary>
        public int? OpenDemand => _current != null && _current.Open ? _current.Id : (int?)null;

        /// <summary>
        /// What <paramref name="payer"/> owes the open demand while they are still waiting to be asked, as of the last
        /// <see cref="Record"/>; null when no demand is open or they are not among those waiting (they paid, are asked now or do not pay it).
        /// </summary>
        public int? OwedWhileWaiting(PlayerId payer) =>
            _current != null && _current.Open && _current.Waiting.Contains(payer) ? _current.Amount : (int?)null;

        /// <summary>
        /// What <paramref name="payer"/> owes the open demand when it asks them now, as of the last <see cref="Record"/>; null when no
        /// demand is open or it asks someone else.
        /// </summary>
        public int? OwedWhenAsked(PlayerId payer) =>
            _current != null && _current.Open && _current.Paying == payer ? (_owed.TryGetValue(payer, out var known) ? known : _current.Amount) : (int?)null;

        /// <summary>The payer the open demand asks now, as of the last <see cref="Record"/>; null when no demand is open or it asks none.</summary>
        public PlayerId? AskedNow => _current != null && _current.Open ? _current.Paying : null;

        /// <summary>
        /// The demand <paramref name="payment"/> answered and what its payer owed, as of the last <see cref="Record"/>; null
        /// when the payment was never <see cref="Record"/>ed.
        /// </summary>
        public PaymentCause CauseOf(PaymentMade payment)
        {
            if (!_answers.TryGetValue(payment, out var answer) || answer.Demand == null) return null;
            var demand = answer.Demand;
            return new PaymentCause(demand.Kind, demand.Card, demand.DoubleTaxes, demand.System, answer.Owed ?? demand.Amount);
        }

        /// <summary>Notes that <paramref name="payment"/> was made by Auto-Pick because the Turn Timer ran out.</summary>
        public void MarkTimedOut(PaymentMade payment) => _timedOut.Add(payment);

        /// <summary>Whether <paramref name="payment"/> was made by Auto-Pick because the Turn Timer ran out.</summary>
        public bool IsTimedOut(PaymentMade payment) => _timedOut.Contains(payment);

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
            // The viewer may choose what to pay before they are asked, so their row holds their choice while they wait too.
            rows.AddRange(demand.Waiting.Select(p => new LedgerRow(p, PayerState.Waiting, demand.Amount, chosen: p == viewer ? chosen : null)));
            return rows;
        }
    }

    /// <summary>What a payment was for: the demand it answered, and what its payer owed.</summary>
    public sealed class PaymentCause
    {
        public PaymentKind Kind { get; }

        /// <summary>The Bounty, Galactic Gala or Tax Levy card; null for a demand whose start the screen did not see.</summary>
        public Card Card { get; }

        /// <summary>The Double Taxes played with a Tax Levy; null or empty for the rest.</summary>
        public IReadOnlyList<Card> DoubleTaxes { get; }

        /// <summary>The Star System a Tax Levy charged; null for the rest.</summary>
        public StarSystemId? System { get; }

        /// <summary>What the payer owed.</summary>
        public int Owed { get; }

        public PaymentCause(PaymentKind kind, Card card, IReadOnlyList<Card> doubleTaxes, StarSystemId? system, int owed)
        {
            Kind = kind;
            Card = card;
            DoubleTaxes = doubleTaxes;
            System = system;
            Owed = owed;
        }
    }
}
