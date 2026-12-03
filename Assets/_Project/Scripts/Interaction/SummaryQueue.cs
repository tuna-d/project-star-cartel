using System.Collections.Generic;

namespace StarCartel.Interaction
{
    /// <summary>
    /// The summaries waiting to show on the side card: one at a time, each for <see cref="HoldSeconds"/>, in the order they
    /// came, never stacked.
    /// </summary>
    public sealed class SummaryQueue
    {
        /// <summary>How long a summary stays on screen.</summary>
        public const float HoldSeconds = 5f;

        private readonly Queue<ActionSummary> _waiting = new Queue<ActionSummary>();
        private float _shownFor;

        /// <summary>The summary on screen now; null when none is.</summary>
        public ActionSummary Current { get; private set; }

        /// <summary>How many summaries wait behind <see cref="Current"/>.</summary>
        public int Waiting => _waiting.Count;

        /// <summary>Adds <paramref name="summaries"/> behind those already here; the first shows at once when nothing does.</summary>
        public void Enqueue(IEnumerable<ActionSummary> summaries)
        {
            foreach (var summary in summaries) _waiting.Enqueue(summary);
            if (Current == null) ShowNext();
        }

        /// <summary>
        /// <paramref name="seconds"/> of real time passed. Once <see cref="Current"/> has had its <see cref="HoldSeconds"/> the
        /// next one takes its place, with a whole hold of its own however long the frame was.
        /// </summary>
        public void Advance(float seconds)
        {
            if (Current == null || seconds <= 0f) return;
            _shownFor += seconds;
            if (_shownFor >= HoldSeconds) ShowNext();
        }

        /// <summary>Takes <see cref="Current"/> off the screen now, for the next one.</summary>
        public void Dismiss() => ShowNext();

        /// <summary>Drops every summary, shown or waiting.</summary>
        public void Clear()
        {
            _waiting.Clear();
            Current = null;
            _shownFor = 0f;
        }

        private void ShowNext()
        {
            Current = _waiting.Count > 0 ? _waiting.Dequeue() : null;
            _shownFor = 0f;
        }
    }
}
