using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    /// <summary>The summaries wait their turn: one shows at a time for five seconds, never stacked, in the order they came.</summary>
    public class SummaryQueueTests
    {
        private static int _nextId;

        private static ActionSummary Summary(string text) =>
            new ActionSummary(new TurnStarted(P0), P0, text, new Card[0], 0);

        [Test]
        public void ANewQueue_ShowsNothing()
        {
            var queue = new SummaryQueue();

            Assert.IsNull(queue.Current);
            Assert.AreEqual(0, queue.Waiting);
        }

        [Test]
        public void ASummary_ShowsAtOnce_AndHoldsForFiveSeconds()
        {
            var queue = new SummaryQueue();
            var summary = Summary("one");

            queue.Enqueue(new[] { summary });

            Assert.AreSame(summary, queue.Current);
            queue.Advance(4.9f);
            Assert.AreSame(summary, queue.Current);
            queue.Advance(0.2f);
            Assert.IsNull(queue.Current);
        }

        [Test]
        public void SeveralSummaries_ShowOneAfterAnother_InOrder_NeverTogether()
        {
            var queue = new SummaryQueue();
            var first = Summary("one");
            var second = Summary("two");
            var third = Summary("three");

            queue.Enqueue(new[] { first, second, third });

            Assert.AreSame(first, queue.Current);
            Assert.AreEqual(2, queue.Waiting);
            queue.Advance(SummaryQueue.HoldSeconds);
            Assert.AreSame(second, queue.Current);
            Assert.AreEqual(1, queue.Waiting);
            queue.Advance(SummaryQueue.HoldSeconds);
            Assert.AreSame(third, queue.Current);
            queue.Advance(SummaryQueue.HoldSeconds);
            Assert.IsNull(queue.Current);
        }

        [Test]
        public void ASummaryThatComesWhileAnotherShows_WaitsForIt()
        {
            var queue = new SummaryQueue();
            var first = Summary("one");
            var later = Summary("later");
            queue.Enqueue(new[] { first });
            queue.Advance(3f);

            queue.Enqueue(new[] { later });

            Assert.AreSame(first, queue.Current);
            queue.Advance(2f);
            Assert.AreSame(later, queue.Current);
            queue.Advance(4.9f);
            Assert.AreSame(later, queue.Current, "It holds for its own five seconds, not what was left of the one before.");
        }

        [Test]
        public void ALongFrame_NeverSkipsASummary()
        {
            var queue = new SummaryQueue();
            var second = Summary("two");
            queue.Enqueue(new[] { Summary("one"), second });

            queue.Advance(60f);

            Assert.AreSame(second, queue.Current);
        }

        [Test]
        public void Dismissing_ShowsTheNextAtOnce()
        {
            var queue = new SummaryQueue();
            var second = Summary("two");
            queue.Enqueue(new[] { Summary("one"), second });
            queue.Advance(1f);

            queue.Dismiss();

            Assert.AreSame(second, queue.Current);
            queue.Advance(4.9f);
            Assert.AreSame(second, queue.Current, "The next one has its whole time.");
            queue.Dismiss();
            Assert.IsNull(queue.Current);
        }

        [Test]
        public void Clearing_DropsTheShownAndTheWaiting()
        {
            var queue = new SummaryQueue();
            queue.Enqueue(new[] { Summary("one"), Summary("two") });

            queue.Clear();

            Assert.IsNull(queue.Current);
            Assert.AreEqual(0, queue.Waiting);
        }

        [Test]
        public void TimeThatPassesWithNothingShowing_IsIgnored()
        {
            var queue = new SummaryQueue();
            queue.Advance(100f);
            var summary = Summary("one");

            queue.Enqueue(new[] { summary });
            queue.Advance(4f);

            Assert.AreSame(summary, queue.Current);
        }
    }
}
