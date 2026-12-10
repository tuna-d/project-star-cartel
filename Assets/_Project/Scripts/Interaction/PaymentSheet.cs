using System.Collections.Generic;
using System.Linq;
using StarCartel.GameCore;

namespace StarCartel.Interaction
{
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
        /// payer has answered; null when the viewer is the only payer.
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

        /// <summary>Whether there is a pick to take back.</summary>
        public bool CanUndo { get; }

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
            CanUndo = screen.ChosenCards.Count > 0;
            CanAutoPick = screen.CanAutoPickPayment;
            CanPay = screen.CanConfirm;
            ShowsRaiseShields = screen.ShieldPrompt != null;
            CanRaiseShields = screen.CanRaiseShields;
            RaiseShieldsReason = screen.RaiseShieldsDisabledReason;
        }

        /// <summary>The sheet for <paramref name="screen"/>; null unless its viewer is paying and has cards to pay with.</summary>
        internal static PaymentSheet Of(ScreenModel screen)
        {
            if (!screen.ViewerPays || screen.SelectableCards.Count == 0) return null;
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
            if (others.Length == 0) return null;
            var parts = others.Select(r => PartOf(screen.NameOf(r.Payer), r)).ToList();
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
