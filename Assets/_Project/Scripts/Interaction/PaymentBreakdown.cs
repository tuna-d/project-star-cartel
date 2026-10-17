using System.Collections.Generic;
using System.Linq;
using StarCartel.GameCore;

namespace StarCartel.Interaction
{
    /// <summary>The demands a payment panel plays back.</summary>
    public enum PaymentKind
    {
        /// <summary>A payment whose demand the screen did not see the start of.</summary>
        Unknown,
        TaxLevy,
        Bounty,
        GalacticGala,
    }

    /// <summary>
    /// What one payer handed over, as the payment panel's row shows it: what they owed, the cards in the order given with the
    /// running total, and the notes. Built only from a <see cref="PaymentMade"/> event, so it shows exactly the cards that
    /// became public by being paid and reveals nothing hidden.
    /// </summary>
    public sealed class PaymentRow
    {
        public PlayerId Payer { get; }

        /// <summary>The event of this payment, which the screen plays when the row fills.</summary>
        public PaymentMade Event { get; }

        /// <summary>What the payer owed; null when that is not known (a payment whose demand the screen never saw), so no figure is shown.</summary>
        public int? Owed { get; }

        /// <summary>The cards given, money and Planets, in the order given.</summary>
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

        /// <summary>Whether the payer gave nothing, because they had nothing to pay with.</summary>
        public bool GaveNothing => Given.Count == 0;

        /// <summary>Whether they gave nothing though their Table held cards: only Rogue Planets, which cannot be used to pay.</summary>
        public bool HeldOnlyRoguePlanets { get; }

        internal PaymentRow(PaymentMade payment, int? owed)
        {
            Payer = payment.Payer;
            Event = payment;
            Owed = owed;
            Given = payment.Cards.ToArray();
            var total = 0;
            RunningTotals = Given.Select(c => total += c.Definition.CashValue).ToArray();
            Planets = Given.Where(c => c.Definition.IsPlanet).ToArray();
            HeldOnlyRoguePlanets = payment.HeldOnlyRoguePlanets;
        }
    }

    /// <summary>
    /// One demand being paid, as the payment panel plays it: the card played, what it charged, and a row per payer who paid
    /// (a payer who raised shields has none). The payers of one demand can pay in different batches of events; the scene
    /// of each batch states every row paid so far, and which of them that batch adds.
    /// </summary>
    public sealed class PaymentScene
    {
        /// <summary>
        /// Names the demand, the same in the scene of every batch that pays it, so one panel serves them all; 0 for a
        /// payment whose demand the screen did not see the start of, which has a panel of its own.
        /// </summary>
        public int DemandId { get; }

        /// <summary>The first of <see cref="Rows"/> paid in this batch of events; the rows before it were paid, and played, in earlier ones.</summary>
        public int FirstNewRow { get; }

        /// <summary>
        /// Whether a payer of the demand is still to be asked or to pay after this batch, so its panel stays open (the
        /// screen may fade it down while a decision is up) instead of sending the cards on to the receiver.
        /// </summary>
        public bool Continues { get; }

        public PaymentKind Kind { get; }

        /// <summary>The player who played the demand and receives what is paid.</summary>
        public PlayerId Creditor { get; }

        /// <summary>The Tax Levy, Bounty or Galactic Gala played, shown large; null when the screen did not see it played.</summary>
        public Card PlayedCard { get; }

        /// <summary>The Double Taxes played with a Tax Levy, in the order played.</summary>
        public IReadOnlyList<Card> DoubleTaxes { get; }

        /// <summary>The Planet Group's Star System a Tax Levy charged, marked with its Tax; null for Bounty and Galactic Gala.</summary>
        public StarSystemId? ChargedSystem { get; }

        /// <summary>What each payer was charged, doubled for each Double Tax; 0 when unknown.</summary>
        public int Amount { get; }

        /// <summary>The Tax of the charged Planet Group before any Double Tax, which its node is marked with; 0 for Bounty and Galactic Gala.</summary>
        public int ChargedTax => ChargedSystem == null ? 0 : Amount >> DoubleTaxes.Count;

        /// <summary>One row per payer, in the order they paid.</summary>
        public IReadOnlyList<PaymentRow> Rows { get; }

        internal PaymentScene(PaymentBreakdown.Demand demand, PlayerId creditor, IReadOnlyList<PaymentRow> rows, int firstNewRow, bool continues)
        {
            DemandId = demand?.Id ?? 0;
            FirstNewRow = firstNewRow;
            Continues = continues;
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
    /// States, from the payment events, what the payment panel plays: per demand (Tax Levy with or without Double Tax,
    /// Bounty, Galactic Gala) one <see cref="PaymentScene"/> with a <see cref="PaymentRow"/> per payer. A payment can be
    /// made in a later batch of events than the demand that asked for it, so <see cref="Record"/> is fed every event as it
    /// happens and remembers what each payment answered; <see cref="ScenesOf"/> then states the scenes of the events being played.
    /// </summary>
    public sealed class PaymentBreakdown
    {
        internal sealed class Demand
        {
            public int Id;
            public PlayerId Creditor;
            public readonly List<PaymentRow> Rows = new List<PaymentRow>();

            /// <summary>Whether a payer is still to be asked or to pay, as of the last <see cref="Record"/>.</summary>
            public bool Open;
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

        private readonly Dictionary<PaymentMade, Answer> _answers = new Dictionary<PaymentMade, Answer>();
        private readonly Dictionary<PlayerId, int> _owed = new Dictionary<PlayerId, int>();
        private Demand _current;
        private int _lastId;

        /// <summary>The demand a payer is still to be asked or to pay for, as of the last <see cref="Record"/>; null when there is none.</summary>
        public int? OpenDemand => _current != null && _current.Open ? _current.Id : (int?)null;

        /// <summary>The scenes of <paramref name="events"/> on their own, when nothing came before them.</summary>
        public static IReadOnlyList<PaymentScene> Of(IReadOnlyList<GameEvent> events)
        {
            var breakdown = new PaymentBreakdown();
            breakdown.Record(events);
            return breakdown.ScenesOf(events);
        }

        /// <summary>
        /// Takes note of events as they happen, in order: which demand each payment answers and what the payer owed.
        /// <paramref name="pending"/> is the decision the game waits for after them, which says whether the last demand
        /// has a payer still to be asked or to pay.
        /// </summary>
        public void Record(IEnumerable<GameEvent> events, PendingDecision pending = null)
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
                        _current?.Rows.Add(new PaymentRow(payment, known ?? _current.Amount));
                        break;
                }
            }
            if (_current != null) _current.Open = Awaits(_current, pending);
        }

        /// <summary>Whether <paramref name="pending"/> asks a payer of <paramref name="demand"/> to pay or to raise shields against it.</summary>
        private static bool Awaits(Demand demand, PendingDecision pending)
        {
            switch (pending)
            {
                case PaymentDecision payment:
                    return payment.Creditor == demand.Creditor;
                case ShieldDecision shields:
                    return shields.Action.Player == demand.Creditor
                        && (demand.Card == null || shields.Action.Card.InstanceId == demand.Card.InstanceId);
                default:
                    return false;
            }
        }

        /// <summary>
        /// Takes note that <paramref name="payer"/> owes <paramref name="amount"/> for a demand the screen never saw played,
        /// such as a game started at a payment. Its payment then states what was owed, with no card played.
        /// </summary>
        public void Expect(PlayerId payer, int amount) => _owed[payer] = amount;

        private void Begin(Demand demand)
        {
            demand.Id = ++_lastId;
            _current = demand;
            _owed.Clear();
        }

        /// <summary>
        /// The scenes of the payments among <paramref name="events"/>, in order: payments of one demand are one scene,
        /// whatever happens between them, and carry the rows paid in earlier batches too. Events not <see cref="Record"/>ed
        /// state what they can alone.
        /// </summary>
        public IReadOnlyList<PaymentScene> ScenesOf(IReadOnlyList<GameEvent> events)
        {
            var scenes = new List<PaymentScene>();
            Demand demand = null;
            PlayerId? creditor = null;
            var paid = new List<PaymentRow>();

            void Flush()
            {
                if (paid.Count > 0) scenes.Add(Scene(demand, creditor.Value, paid));
                paid.Clear();
            }

            foreach (var payment in events.OfType<PaymentMade>())
            {
                var answer = _answers.TryGetValue(payment, out var known) ? known : default;
                if (paid.Count > 0 && (answer.Demand != demand || payment.Creditor != creditor)) Flush();
                demand = answer.Demand;
                creditor = payment.Creditor;
                var row = demand?.Rows.FirstOrDefault(r => r.Event == payment)
                    ?? new PaymentRow(payment, answer.Owed ?? (demand != null ? demand.Amount : (int?)null));
                paid.Add(row);
            }
            Flush();
            return scenes;
        }

        private static PaymentScene Scene(Demand demand, PlayerId creditor, IReadOnlyList<PaymentRow> paid)
        {
            if (demand == null) return new PaymentScene(null, creditor, paid.ToArray(), 0, false);
            var first = demand.Rows.IndexOf(paid[0]);
            var last = demand.Rows.IndexOf(paid[paid.Count - 1]);
            return new PaymentScene(demand, creditor, demand.Rows.Take(last + 1).ToArray(), first, demand.Open || last < demand.Rows.Count - 1);
        }
    }

    /// <summary>
    /// How long the payment panel holds and what Reduce Motion leaves out of it. The speed-up key shortens playback as a whole
    /// and needs no rule here.
    /// </summary>
    public static class PaymentPanelTiming
    {
        /// <summary>Seconds the panel holds for one payer at Normal AI speed: long enough to read the cards given.</summary>
        public const float BaseHold = 1.4f;

        /// <summary>Seconds more it holds for each payer after the first.</summary>
        public const float HoldPerExtraRow = 0.5f;

        /// <summary>The AI step delay at Normal AI speed, which the hold is scaled against; <see cref="Settings"/> is its one source.</summary>
        private static readonly float NormalAIStepDelay = Settings.StepDelayOf(AISpeed.Normal);

        /// <summary>The least share of the hold left however quick the AI speed.</summary>
        private const float LeastScale = 0.25f;

        /// <summary>
        /// Seconds the panel holds once every row is filled. When an AI Player plays the demand or pays it, the hold follows
        /// the AI speed (<paramref name="aiStepDelay"/> against Normal's): shorter when Fast, longer when Slow. A payment
        /// between Human Players is held the same at every AI speed.
        /// </summary>
        public static float HoldSeconds(PaymentScene scene, FeedbackContext context, float aiStepDelay)
        {
            var hold = BaseHold + HoldPerExtraRow * System.Math.Max(0, scene.Rows.Count - 1);
            var involvesAI = context.IsAI(scene.Creditor) || scene.Rows.Any(r => context.IsAI(r.Payer));
            return involvesAI ? hold * System.Math.Max(LeastScale, aiStepDelay / NormalAIStepDelay) : hold;
        }

        /// <summary>Whether the panel's trails and bursts play: Reduce Motion leaves them out, and every card still moves.</summary>
        public static bool ShowsTrailsAndBursts(FeedbackContext context) => !context.ReduceMotion;
    }
}
