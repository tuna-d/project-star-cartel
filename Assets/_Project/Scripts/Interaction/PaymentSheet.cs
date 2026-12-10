using System.Collections.Generic;
using System.Linq;
using StarCartel.GameCore;

namespace StarCartel.Interaction
{
    /// <summary>
    /// What the viewer holds on the Payment Sheet while GameCore still asks the payers ahead of them: the sheet is open and usable, and
    /// what they choose is held until GameCore asks them. Null on the <see cref="ScreenModel"/> once it is their turn to pay.
    /// </summary>
    public sealed class EarlyPayment
    {
        /// <summary>Whether Pay locked the cards picked in: they are paid, unchanged, when GameCore asks the viewer. Undo unlocks them.</summary>
        public bool PaymentLocked { get; }

        /// <summary>Whether the Turn Timer ran out and locked in the Auto-Pick payment: it cannot be undone, as a timed-out payment cannot be today.</summary>
        public bool TimedOut { get; }

        /// <summary>Whether Raise Shields was chosen: it is played when GameCore asks the viewer.</summary>
        public bool ShieldsHeld { get; }

        /// <summary>Whether the viewer holds a Raise Shields to choose.</summary>
        public bool HoldsRaiseShields { get; }

        /// <summary>The payer GameCore asks now, whom the viewer's choice waits for; null when it asks none.</summary>
        public PlayerId? WaitingFor { get; }

        internal EarlyPayment(bool paymentLocked, bool timedOut, bool shieldsHeld, bool holdsRaiseShields, PlayerId? waitingFor)
        {
            PaymentLocked = paymentLocked;
            TimedOut = timedOut;
            ShieldsHeld = shieldsHeld;
            HoldsRaiseShields = holdsRaiseShields;
            WaitingFor = waitingFor;
        }
    }

    /// <summary>
    /// The Payment Sheet: the full-screen sheet a viewer pays a Tax Levy, Bounty or Galactic Gala on. It states what the screen
    /// draws and decides nothing: the header (who charges the viewer what, for which card, and how the other payers stand),
    /// the body (the viewer's Vault as Value Stacks and their Planet Groups, with what is picked) and the footer (the meter, the
    /// overpay note and which controls are live). It stands while the viewer is the one paying and has something to pay with;
    /// the layout of it, landscape or portrait, is the screen's.
    /// </summary>
    public sealed class PaymentSheet
    {
        /// <summary>The player who played the demand and receives what is paid.</summary>
        public PlayerId Creditor { get; }

        /// <summary>What the header's avatar stands for: the creditor's name.</summary>
        public string CreditorName { get; }

        /// <summary>The demand the sheet pays, which names it for as long as it lasts (see <see cref="PaymentLedger.DemandId"/>).</summary>
        public int DemandId { get; }

        public PaymentKind Kind { get; }

        /// <summary>The card the demand was played with, shown beside the header; null when the screen did not see it played.</summary>
        public Card PlayedCard { get; }

        /// <summary>"VEX CHARGES YOU 8◆", the header in large type; the amount carries the Cut Gem.</summary>
        public string Headline { get; }

        /// <summary>The card and its target, such as "Tax Levy · Aquila · Double Tax".</summary>
        public string CardLine { get; }

        /// <summary>
        /// One small line on the other payers, such as "Nyra ✓ paid 4◆ · Korr deciding…", ending "you are the last" once every other
        /// payer has answered, which is all it says when the viewer is the only payer.
        /// </summary>
        public string OthersLine { get; }

        /// <summary>What the viewer owes.</summary>
        public int Owed { get; }

        /// <summary>What the cards picked so far are worth.</summary>
        public int PickedTotal { get; }

        /// <summary>Whether the picks cover what is owed.</summary>
        public bool Covered => PickedTotal >= Owed;

        /// <summary>The footer's meter, such as "8 / 8◆".</summary>
        public string Meter { get; }

        /// <summary>"overpaid 1◆, no change" when the picks are worth more than is owed; null otherwise.</summary>
        public string OverpayNote { get; }

        /// <summary>The Value Stacks of the Vault, highest first, at most one per Cash Value (so at most six), each with how many are picked.</summary>
        public IReadOnlyList<VaultStack> Stacks { get; }

        /// <summary>What the whole Vault is worth.</summary>
        public int VaultTotal { get; }

        /// <summary>The Planet Groups of the viewer's Table and, last, their Unassigned Rogue Planets, each a column of cards to pick from.</summary>
        public IReadOnlyList<FloorColumn> Groups { get; }

        /// <summary>The instance ids of the cards the viewer can pick to pay with.</summary>
        public IReadOnlyCollection<int> Payable { get; }

        /// <summary>The instance ids of the cards picked so far, in the order picked.</summary>
        public IReadOnlyList<int> Picked { get; }

        /// <summary>Whether there is a pick, a lock or a held Raise Shields to take back.</summary>
        public bool CanUndo { get; }

        /// <summary>Whether Pay locked the payment in and it waits for the viewer's turn to pay.</summary>
        public bool Locked { get; }

        /// <summary>Whether Raise Shields is chosen and waits for the viewer's turn to pay.</summary>
        public bool ShieldsHeld { get; }

        /// <summary>
        /// The footer's line while a locked payment or a chosen Raise Shields waits: "Ready · waiting for Nyra"; null otherwise, including
        /// once it is the viewer's turn to pay.
        /// </summary>
        public string ReadyLine { get; }

        /// <summary>Whether Auto-Pick can pick for the viewer.</summary>
        public bool CanAutoPick { get; }

        /// <summary>Whether the picks settle the payment, so Pay is live.</summary>
        public bool CanPay { get; }

        /// <summary>Whether the footer offers Raise Shields at all: the demand can still be shielded against.</summary>
        public bool ShowsRaiseShields { get; }

        /// <summary>Whether Raise Shields can be played now.</summary>
        public bool CanRaiseShields { get; }

        /// <summary>Why Raise Shields is dimmed, such as "Not in hand"; null when it is live or needs no reason.</summary>
        public string RaiseShieldsReason { get; }

        private PaymentSheet(ScreenModel screen, PaymentLedger ledger, LedgerRow row)
        {
            Creditor = ledger.Creditor;
            CreditorName = screen.NameOf(ledger.Creditor);
            DemandId = ledger.DemandId;
            Kind = ledger.Kind;
            PlayedCard = ledger.PlayedCard;
            Owed = row.Owed ?? 0;
            PickedTotal = row.ChosenTotal;
            Headline = $"{CreditorName.ToUpperInvariant()} CHARGES YOU {Crystals.Format(Owed)}";
            CardLine = CardLineOf(ledger);
            OthersLine = OthersLineOf(screen, ledger);
            Meter = $"{PickedTotal} / {Crystals.Format(Owed)}";
            OverpayNote = PickedTotal > Owed ? $"overpaid {Crystals.Format(PickedTotal - Owed)}, no change" : null;
            Stacks = screen.VaultStacks;
            VaultTotal = screen.Vault.Sum(c => c.Definition.CashValue);
            Groups = screen.Floor;
            Payable = screen.SelectableCards;
            Picked = screen.ChosenCards;
            var early = screen.EarlyPayment;
            Locked = early != null && early.PaymentLocked;
            ShieldsHeld = early != null && early.ShieldsHeld;
            ReadyLine = early != null && (early.PaymentLocked || early.ShieldsHeld)
                ? early.WaitingFor is PlayerId waiting ? $"Ready · waiting for {screen.NameOf(waiting)}" : "Ready"
                : null;
            CanUndo = early == null ? screen.ChosenCards.Count > 0 : !early.TimedOut && (screen.ChosenCards.Count > 0 || Locked || ShieldsHeld);
            CanAutoPick = screen.CanAutoPickPayment;
            CanPay = screen.CanConfirm;
            // Raise Shields is always answered to before the viewer pays, so it is offered from the moment the sheet opens.
            ShowsRaiseShields = screen.ShieldPrompt != null || early != null;
            CanRaiseShields = early != null ? early.HoldsRaiseShields && !early.TimedOut : screen.CanRaiseShields;
            RaiseShieldsReason = early != null ? early.HoldsRaiseShields ? null : "Not in hand" : screen.RaiseShieldsDisabledReason;
        }

        /// <summary>
        /// The sheet for <paramref name="screen"/>; null unless its viewer owes a payment and has cards to pay with. While the payers ahead
        /// pay, a locked payment leaves nothing to pick, and the sheet stands all the same.
        /// </summary>
        internal static PaymentSheet Of(ScreenModel screen)
        {
            if (!screen.ViewerPays || (screen.EarlyPayment == null && screen.SelectableCards.Count == 0)) return null;
            return new PaymentSheet(screen, screen.Ledger, screen.Ledger.RowOf(screen.Viewer));
        }

        private static string CardLineOf(PaymentLedger ledger)
        {
            switch (ledger.Kind)
            {
                case PaymentKind.TaxLevy:
                    var line = $"Tax Levy · {StarSystems.Get(ledger.ChargedSystem.Value).Name}";
                    return ledger.DoubleTaxes.Count == 0 ? line
                        : ledger.DoubleTaxes.Count == 1 ? line + " · Double Tax" : line + $" · Double Tax ×{ledger.DoubleTaxes.Count}";
                case PaymentKind.Bounty: return "Bounty";
                case PaymentKind.GalacticGala: return "Galactic Gala";
                default: return "Payment";
            }
        }

        private static string OthersLineOf(ScreenModel screen, PaymentLedger ledger)
        {
            var others = ledger.Rows.Where(r => r.Payer != screen.Viewer).ToArray();
            var parts = others.Select(r => PartOf(screen.NameOf(r.Payer), r)).ToList();
            // With no other payer left to wait for (none ahead of the viewer, or every one has answered), they are the last.
            if (others.All(r => r.State == PayerState.Paid || r.State == PayerState.Shielded)) parts.Add("you are the last");
            return string.Join(" · ", parts);
        }

        private static string PartOf(string name, LedgerRow row)
        {
            switch (row.State)
            {
                case PayerState.Paid:
                    return row.GaveNothing ? $"{name} ✓ nothing to pay" : $"{name} ✓ paid {Crystals.Format(row.Total)}";
                case PayerState.Shielded: return $"{name} ✓ raised shields";
                case PayerState.Paying: return $"{name} {Notifications.Deciding}";
                default: return $"{name} {Notifications.LedgerState(PayerState.Waiting)}";
            }
        }
    }
}
