using System;
using StarCartel.Interaction;
using UnityEngine;

namespace StarCartel.Presentation
{
    /// <summary>
    /// The Turn Recap in <see cref="ScreenRenderer"/>: the <see cref="TurnRecapView"/> under the LOG pill, made on first use,
    /// which shows the recap the screen model carries once the Action Summary card has nothing left to show. A click on it
    /// or its × reports <see cref="TurnRecapDismissed"/>; VIEW IN LOG opens the Move Log (and closes it too).
    /// </summary>
    public sealed partial class ScreenRenderer
    {
        private TurnRecapView _turnRecapView;

        /// <summary>The Vault's area, the column the Turn Recap and the Action Summary card stand clear of in landscape.</summary>
        public RectTransform VaultArea => vaultArea;

        /// <summary>The player closed the Turn Recap by a click on it or its ×, or by VIEW IN LOG.</summary>
        public event Action TurnRecapDismissed;

        /// <summary>Closes the panel at once, for a hand card picked up; the session is told by the caller.</summary>
        private void CloseTurnRecap()
        {
            if (_turnRecapView != null) _turnRecapView.Close();
        }

        /// <summary>The panel under the LOG pill.</summary>
        public TurnRecapView TurnRecapPanel
        {
            get
            {
                if (_turnRecapView != null) return _turnRecapView;
                _turnRecapView = TurnRecapView.Build((RectTransform)moveLogView.transform, _style,
                    CommPodColour, () => moveLogView.OpenAt(int.MaxValue),
                    () => _summaryCard != null && (_summaryCard.Shown != null || _summaryCard.Current != null));
                _turnRecapView.VaultColumn = vaultArea;
                _turnRecapView.Dismissed += () => TurnRecapDismissed?.Invoke();
                // LOG opens the Move Log on top and closes the recap.
                moveLogView.Opened += _turnRecapView.DismissForMoveLog;
                moveLogView.StayAbove(_turnRecapView.transform);
                return _turnRecapView;
            }
        }

        /// <summary>Offers the recap of <paramref name="screen"/> to the panel; it closes when the model carries none.</summary>
        private void ShowTurnRecap(ScreenModel screen)
        {
            if (screen.TurnRecap == null && _turnRecapView == null) return;
            TurnRecapPanel.Set(screen.TurnRecap, screen.PlayerNames);
        }
    }
}
