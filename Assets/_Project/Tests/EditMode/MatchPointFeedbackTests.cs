using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    /// <summary>The cues of a Match Point alert: one alarm sweep with its sound for each opponent that arrived, through <see cref="Feedback"/>.</summary>
    public class MatchPointFeedbackTests
    {
        private static FeedbackContext Context(bool reduceMotion = false, AISpeed aiSpeed = AISpeed.Normal) =>
            new FeedbackContext(P0, reduceMotion, aiSpeed, new[] { P1 });

        [Test]
        public void AnAlert_PlansTheMatchPointSound_AndTheAlarmAimedAtThePlayer()
        {
            var cues = Feedback.ForMatchPointAlerts(new[] { P1 }, Context());

            Assert.AreEqual(SoundCue.MatchPoint, cues.Single(c => c.IsSound).Sound);
            var alarm = cues.Single(c => c.Motion == MotionCueKind.MatchPointAlarm);
            Assert.AreEqual(P1, alarm.Player);
        }

        [Test]
        public void NoAlerts_PlanNothing()
        {
            CollectionAssert.IsEmpty(Feedback.ForMatchPointAlerts(new PlayerId[0], Context()));
        }

        [Test]
        public void ReduceMotion_KeepsTheAlarm_ItsDrawingLeavesOutTheSweep()
        {
            var cues = Feedback.ForMatchPointAlerts(new[] { P1 }, Context(reduceMotion: true));

            Assert.AreEqual(1, cues.Count(c => c.Motion == MotionCueKind.MatchPointAlarm), "The warning text still shows; GameEffects fades it without the sweep.");
            Assert.AreEqual(1, cues.Count(c => c.IsSound));
        }

        [Test]
        public void SeveralArrivals_EachGetAnAlarm_ButTheSoundPlaysOnce()
        {
            var cues = Feedback.ForMatchPointAlerts(new[] { P1, P2 }, Context());

            CollectionAssert.AreEqual(new[] { P1, P2 }, cues.Where(c => c.Motion == MotionCueKind.MatchPointAlarm).Select(c => c.Player.Value));
            Assert.AreEqual(1, cues.Count(c => c.IsSound));
        }
    }
}
