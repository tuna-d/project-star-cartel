using System.Collections.Generic;
using StarCartel.GameCore;
using StarCartel.Interaction;

namespace StarCartel.Presentation
{
    /// <summary>
    /// What the <see cref="EventPlayer"/> keeps while payments play: which row of which <see cref="PaymentLedger"/> each
    /// payment fills and which row is the last its events fill, the ledger whose cards fly on to the receiver once it has
    /// held, and the viewer's Vault bubble while it is held open for the money to arrive. Holds state only; the ledger on
    /// screen is the <see cref="ScreenRenderer"/>'s and the flights are the event player's.
    /// </summary>
    internal sealed class PaymentPlayback
    {
        private readonly Dictionary<PaymentMade, (PaymentLedger Ledger, int Row)> _rowOf =
            new Dictionary<PaymentMade, (PaymentLedger, int)>();

        private readonly Dictionary<PaymentLedger, int> _lastRow = new Dictionary<PaymentLedger, int>();

        /// <summary>
        /// The cues of Planets paid to the viewer that wait for the Planet to land on the Floor, which happens once the ledger
        /// closes, by the last Planet of each payment. They outlive the playback of one screen: a ledger can stay open over
        /// several.
        /// </summary>
        private readonly Dictionary<int, IReadOnlyList<FeedbackCue>> _arrivalCues = new Dictionary<int, IReadOnlyList<FeedbackCue>>();

        private bool _vaultWasOpen;
        private bool _vaultHeldOpen;

        /// <summary>The ledger whose payers have all answered: after the hold, its cards fly to the receiver; null when none waits.</summary>
        public PaymentLedger LedgerPendingRelease { get; private set; }

        /// <summary>Playback of <paramref name="ledgers"/> starts: remembers which row each of their payments fills.</summary>
        public void Begin(IReadOnlyList<PaymentLedger> ledgers)
        {
            _rowOf.Clear();
            _lastRow.Clear();
            foreach (var ledger in ledgers)
                for (var row = 0; row < ledger.Rows.Count; row++)
                {
                    var payment = ledger.Rows[row].Event;
                    if (payment == null || row < ledger.FirstNewRow) continue;
                    _rowOf[payment] = (ledger, row);
                    _lastRow[ledger] = row;
                }
        }

        /// <summary>Keeps <paramref name="cues"/>, which wait for the Planet <paramref name="lastPlanet"/> to land, until it does.</summary>
        public void DeferArrival(int lastPlanet, IReadOnlyList<FeedbackCue> cues) => _arrivalCues[lastPlanet] = cues;

        /// <summary>The cues waiting for the Planet <paramref name="planet"/> to land, which are then no longer waiting; null when none is.</summary>
        public IReadOnlyList<FeedbackCue> TakeArrival(int planet)
        {
            if (!_arrivalCues.TryGetValue(planet, out var cues)) return null;
            _arrivalCues.Remove(planet);
            return cues;
        }

        /// <summary>The ledger and row <paramref name="payment"/> fills, if the screen states a ledger for it.</summary>
        public bool TryRowOf(PaymentMade payment, out PaymentLedger ledger, out int row)
        {
            var found = _rowOf.TryGetValue(payment, out var at);
            ledger = at.Ledger;
            row = at.Row;
            return found;
        }

        /// <summary>Whether <paramref name="row"/> is the last row of <paramref name="ledger"/> the events being played fill.</summary>
        public bool IsLastRowPlayed(PaymentLedger ledger, int row) => _lastRow.TryGetValue(ledger, out var last) && last == row;

        /// <summary>
        /// The ledger on screen when the demand it shows is over: <paramref name="screen"/> pays no more of it and waits
        /// for no payer of it, yet it still holds cards to send on. Null when none is, or it stays open.
        /// </summary>
        public static PaymentLedger LedgerToCloseFor(LedgerView view, ScreenModel screen)
        {
            if (view == null || !view.HoldsCards) return null;
            var demand = view.Ledger.DemandId;
            var stays = demand != 0 && (screen.Ledger?.DemandId == demand || HasDemand(screen.LedgersToPlay, demand));
            return stays ? null : view.Ledger;
        }

        private static bool HasDemand(IReadOnlyList<PaymentLedger> ledgers, int demand)
        {
            foreach (var ledger in ledgers)
                if (ledger.DemandId == demand) return true;
            return false;
        }

        /// <summary>Every payer of <paramref name="ledger"/> has answered: once it has held, <see cref="TakeLedgerToRelease"/> hands it back.</summary>
        public void ReleaseAfterHold(PaymentLedger ledger) => LedgerPendingRelease = ledger;

        /// <summary>The ledger waiting to be released, which is then no longer waiting; null when none is.</summary>
        public PaymentLedger TakeLedgerToRelease()
        {
            var ledger = LedgerPendingRelease;
            LedgerPendingRelease = null;
            return ledger;
        }

        /// <summary>Whether the viewer's Vault bubble is held open for money to arrive.</summary>
        public bool VaultHeldOpen => _vaultHeldOpen;

        /// <summary>Opens the viewer's Vault bubble to show money arrive, remembering whether it was open already.</summary>
        public void HoldVaultOpen(ScreenRenderer renderer)
        {
            _vaultWasOpen = renderer.IsVaultOpen;
            _vaultHeldOpen = true;
            renderer.SetVaultOpen(true);
        }

        /// <summary>Puts the Vault bubble back as it was before <see cref="HoldVaultOpen"/>.</summary>
        public void RestoreVault(ScreenRenderer renderer)
        {
            if (_vaultHeldOpen && renderer != null) renderer.SetVaultOpen(_vaultWasOpen);
            _vaultHeldOpen = false;
        }

        /// <summary>Playback ended: forgets the ledger waiting to be released and puts the Vault bubble as it was.</summary>
        public void End(ScreenRenderer renderer)
        {
            LedgerPendingRelease = null;
            _arrivalCues.Clear();
            RestoreVault(renderer);
        }
    }
}
