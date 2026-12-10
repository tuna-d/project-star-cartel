using StarCartel.Interaction;
using UnityEngine;

namespace StarCartel.Presentation
{
    /// <summary>
    /// What just happened, in <see cref="ScreenRenderer"/>: the <see cref="SummaryCardView"/> under the LOG pill, made on
    /// first use, which shows the summaries of the actions against the viewer once the events that resolved them have played.
    /// </summary>
    public sealed partial class ScreenRenderer
    {
        private SummaryCardView _summaryCard;

        /// <summary>The side card under the LOG pill.</summary>
        public SummaryCardView SummaryCard
        {
            get
            {
                if (_summaryCard != null) return _summaryCard;
                _summaryCard = SummaryCardView.Build((RectTransform)moveLogView.transform,
                    headingFont, bodyFont, boldFont, roundedSprite, CommPodColour, CreateGhost, moveLogView.OpenAt, () => ReduceMotion);
                _summaryCard.VaultColumn = vaultArea;
                moveLogView.StayAbove(_summaryCard.transform);
                return _summaryCard;
            }
        }

        /// <summary>Offers the summaries of the events <paramref name="played"/> has just played to the side card.</summary>
        public void OfferSummaries(ScreenModel played)
        {
            if (played.SummariesToPlay.Count == 0) return;
            SummaryCard.SetNames(played.PlayerNames);
            SummaryCard.HoldUntilTapped = played.HoldsForActionSummary;
            SummaryCard.Offer(played.SummariesToPlay);
        }

        /// <summary>Whether the Action Summary card has nothing on screen or waiting; a screen that holds for a summary goes on once it is.</summary>
        public bool ActionSummaryIdle => _summaryCard == null || _summaryCard.IsIdle;

        /// <summary>Dismisses the current Action Summary and drops any waiting ones.</summary>
        internal void ClearSummaries()
        {
            if (_summaryCard != null) _summaryCard.Clear();
        }

        /// <summary>
        /// Drops the summaries of another viewer, those of a game the Handoff Screen hides, and the one on screen when a payment or
        /// a choice opens (<see cref="ScreenModel.ClosesActionSummary"/>), which it would otherwise stay over.
        /// </summary>
        private void ForgetSummariesFor(ScreenModel screen)
        {
            if (screen.ShowsHandoffScreen || screen.Viewer != _viewer || screen.ClosesActionSummary) ClearSummaries();
        }
    }
}
