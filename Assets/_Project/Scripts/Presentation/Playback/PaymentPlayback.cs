using System.Collections.Generic;
using System.Linq;
using StarCartel.GameCore;
using StarCartel.Interaction;

namespace StarCartel.Presentation
{
    /// <summary>
    /// What the <see cref="EventPlayer"/> keeps while payments play: which row of which <see cref="PaymentScene"/> each
    /// payment fills, the open payment panel, the scene whose cards fly on to the receiver once its panel has held, and
    /// the viewer's Vault bubble while it is held open for the money to arrive. Holds state only; the flights are the
    /// event player's.
    /// </summary>
    internal sealed class PaymentPlayback
    {
        private readonly Dictionary<PaymentMade, (PaymentScene Scene, int Row)> _rowOf =
            new Dictionary<PaymentMade, (PaymentScene, int)>();

        private bool _vaultWasOpen;
        private bool _vaultHeldOpen;

        /// <summary>The open payment panel; null when none is.</summary>
        public PaymentPanelView Panel { get; private set; }

        /// <summary>The scene the open panel plays; null when none is open.</summary>
        public PaymentScene PanelScene { get; private set; }

        /// <summary>The scene whose last payer has filled their row: after the hold, its cards fly to the receiver; null when none waits.</summary>
        public PaymentScene ScenePendingRelease { get; private set; }

        /// <summary>Playback of <paramref name="scenes"/> starts: remembers which row each of their payments fills.</summary>
        public void Begin(IReadOnlyList<PaymentScene> scenes)
        {
            _rowOf.Clear();
            foreach (var scene in scenes)
                for (var row = 0; row < scene.Rows.Count; row++)
                    _rowOf[scene.Rows[row].Event] = (scene, row);
        }

        /// <summary>The scene and row <paramref name="payment"/> fills, if the screen states a panel for it.</summary>
        public bool TryRowOf(PaymentMade payment, out PaymentScene scene, out int row)
        {
            var found = _rowOf.TryGetValue(payment, out var at);
            scene = at.Scene;
            row = at.Row;
            return found;
        }

        /// <summary>Whether a payment of <paramref name="scene"/> needs a new panel opened for it.</summary>
        public bool NeedsPanelFor(PaymentScene scene) => Panel == null || PanelScene != scene;

        /// <summary>Takes <paramref name="panel"/> as the open panel for <paramref name="scene"/>, taking away any other.</summary>
        public void Open(PaymentPanelView panel, PaymentScene scene)
        {
            Panel?.Destroy();
            Panel = panel;
            PanelScene = scene;
        }

        /// <summary>
        /// The scene of the open panel when the demand it plays is over: <paramref name="screen"/> pays no more of it and
        /// waits for no payer of it. Null when no panel is open or it stays open.
        /// </summary>
        public PaymentScene SceneToCloseFor(ScreenModel screen)
        {
            if (Panel == null) return null;
            var demand = PanelScene.DemandId;
            var stays = demand != 0 && (screen.OpenPaymentDemand == demand || screen.Payments.Any(s => s.DemandId == demand));
            return stays ? null : PanelScene;
        }

        /// <summary>Whether the open panel plays the demand <paramref name="demand"/> and so stays while it is open.</summary>
        public bool StaysFor(int? demand) => Panel != null && demand != null && PanelScene.DemandId == demand.Value;

        /// <summary>The panel of <paramref name="scene"/> is full: once it has held, <see cref="TakeSceneToRelease"/> hands the scene back.</summary>
        public void ReleaseAfterHold(PaymentScene scene) => ScenePendingRelease = scene;

        /// <summary>The scene waiting to be released, which is then no longer waiting; null when none is.</summary>
        public PaymentScene TakeSceneToRelease()
        {
            var scene = ScenePendingRelease;
            ScenePendingRelease = null;
            return scene;
        }

        /// <summary>The open panel is now the caller's to close, and no panel is open any more.</summary>
        public PaymentPanelView TakePanel()
        {
            var panel = Panel;
            Panel = null;
            PanelScene = null;
            return panel;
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

        /// <summary>Playback ended: takes the panel away and puts the Vault bubble as it was.</summary>
        public void End(ScreenRenderer renderer)
        {
            ScenePendingRelease = null;
            TakePanel()?.Destroy();
            RestoreVault(renderer);
        }
    }
}
