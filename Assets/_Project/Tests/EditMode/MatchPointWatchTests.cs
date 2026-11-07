using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;

namespace StarCartel.Tests
{
    /// <summary>The once-per-stretch rule of the Match Point alert: a player is announced when they arrive at Match Point, not while they stay.</summary>
    public class MatchPointWatchTests
    {
        private static readonly PlayerId P1 = new PlayerId(1);
        private static readonly PlayerId P2 = new PlayerId(2);

        [Test]
        public void APlayerArrivingAtMatchPoint_IsAnnouncedOnce_AndNotWhileTheyStay()
        {
            var watch = new MatchPointWatch();

            CollectionAssert.IsEmpty(watch.Arrivals(0, new PlayerId[0]));
            CollectionAssert.AreEqual(new[] { P1 }, watch.Arrivals(0, new[] { P1 }));
            CollectionAssert.IsEmpty(watch.Arrivals(0, new[] { P1 }));
            CollectionAssert.IsEmpty(watch.Arrivals(0, new[] { P1 }));
        }

        [Test]
        public void APlayerWhoDropsBackAndReachesMatchPointAgain_BeginsANewStretch_AndIsAnnouncedAgain()
        {
            var watch = new MatchPointWatch();
            watch.Arrivals(0, new[] { P1 });

            CollectionAssert.IsEmpty(watch.Arrivals(0, new PlayerId[0]));
            CollectionAssert.AreEqual(new[] { P1 }, watch.Arrivals(0, new[] { P1 }));
        }

        [Test]
        public void EachWatcherIsAnnouncedToSeparately()
        {
            var watch = new MatchPointWatch();

            CollectionAssert.AreEqual(new[] { P2 }, watch.Arrivals(0, new[] { P2 }));
            CollectionAssert.AreEqual(new[] { P2 }, watch.Arrivals(1, new[] { P2 }), "Another viewer has not been told yet.");
            CollectionAssert.IsEmpty(watch.Arrivals(0, new[] { P2 }));
        }

        [Test]
        public void SeveralPlayersArrivingTogether_AreAllAnnounced_InTheOrderGiven()
        {
            var watch = new MatchPointWatch();
            watch.Arrivals(0, new[] { P1 });

            CollectionAssert.AreEqual(new[] { P2 }, watch.Arrivals(0, new[] { P1, P2 }), "Only the newcomer is announced.");
            watch.Arrivals(0, new PlayerId[0]);
            CollectionAssert.AreEqual(new[] { P1, P2 }, watch.Arrivals(0, new[] { P1, P2 }));
        }
    }
}
