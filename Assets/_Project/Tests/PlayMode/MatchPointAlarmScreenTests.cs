using System.Collections;
using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;
using StarCartel.Presentation;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace StarCartel.Tests
{
    /// <summary>
    /// An opponent arriving at Match Point: the screen edges glow red once, a ribbon names them across the middle and fades, and
    /// their Comm Pod pulses red for as long as they stay there.
    /// </summary>
    public class MatchPointAlarmScreenTests : PlayModeInputFixture
    {
        private const string AlarmName = "Match Point alarm";
        private static readonly PlayerId AtMatchPoint = new PlayerId(0);
        private static readonly PlayerId Opponent = new PlayerId(1);

        private ScreenRenderer _renderer;
        private GameEffects _effects;

        [TearDown]
        public void Clean()
        {
            _effects?.Stop();
            GameLaunch.Setup = null;
        }

        private IEnumerator Open()
        {
            GameLaunch.Setup = new GameSetup(Scenarios.Find(Scenarios.OneMoveFromWinning), openHands: true,
                seats: new[] { SeatKind.HumanPlayer, SeatKind.HumanPlayer });
            SceneManager.LoadScene(GameLaunch.GameScene);
            yield return new WaitUntil(() => Object.FindFirstObjectByType<EventPlayer>() != null);
            var playback = Object.FindFirstObjectByType<EventPlayer>();
            for (var waited = 0f; playback.IsPlaying && waited < 30f; waited += Time.unscaledDeltaTime) yield return null;
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            yield return null;
            yield return null;
            _renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            _effects = new GameEffects(_renderer);
        }

        private static FeedbackCue[] AlarmFor(PlayerId player) =>
            new[] { FeedbackCue.PlayMotion(MotionCueKind.MatchPointAlarm, CueTarget.Screen, player) };

        private RectTransform Alarm() => _effects.Layer != null ? _effects.Layer.Find(AlarmName) as RectTransform : null;

        /// <summary>The viewer's screen after the Scenario's player ends their turn: the other player (at Match Point) is the opponent.</summary>
        private static HotSeatSession SessionWhereTheOpponentIsAtMatchPoint()
        {
            var session = HotSeatSession.Start(Scenarios.Find(Scenarios.OneMoveFromWinning).CreateGame(), openHands: true);
            session.PlaybackFinished();
            session.EndTurn();
            return session;
        }

        [UnityTest]
        public IEnumerator TheAlarm_WritesTheRibbonAcrossTheMiddle_SweepsTheEdgesOnce_ThenFadesAway()
        {
            yield return Open();
            _renderer.ReduceMotion = false;

            _effects.Play(AlarmFor(Opponent));
            yield return null;

            var alarm = Alarm();
            Assert.IsNotNull(alarm, "The alarm is drawn on the effects layer.");
            var name = _renderer.NameOf(Opponent).ToUpperInvariant();
            Assert.AreEqual($"{name} · MATCH POINT", alarm.Find("Ribbon/Title").GetComponent<TMP_Text>().text);
            Assert.AreEqual("One more Complete System wins the game.", alarm.Find("Ribbon/Subtitle").GetComponent<TMP_Text>().text);
            var centre = _effects.Layer.TransformPoint(_effects.Layer.rect.center);
            var ribbon = (RectTransform)alarm.Find("Ribbon");
            Assert.Less(Mathf.Abs(ribbon.TransformPoint(ribbon.rect.center).y - centre.y), 2f, "The ribbon lies across the middle.");
            var sweep = alarm.Find("Sweep");
            Assert.IsNotNull(sweep, "Red lines sweep the screen edges.");
            Assert.AreEqual(4, sweep.childCount, "One line along each edge.");
            Assert.IsTrue(sweep.GetComponentsInChildren<Image>().All(i => i.color.r > i.color.g && i.color.r > i.color.b), "The lines are red.");
            var first = sweep.GetChild(0).GetComponent<RectTransform>().rect.width + sweep.GetChild(0).GetComponent<RectTransform>().rect.height;

            var longest = first;
            var alarms = 1;
            for (var waited = 0f; Alarm() != null && waited < 8f; waited += Time.unscaledDeltaTime)
            {
                var edge = Alarm().Find("Sweep");
                if (edge != null)
                {
                    var rect = edge.GetChild(0).GetComponent<RectTransform>().rect;
                    longest = Mathf.Max(longest, rect.width + rect.height);
                }
                alarms = Mathf.Max(alarms, _effects.Layer.Cast<Transform>().Count(t => t.name == AlarmName));
                yield return null;
            }

            Assert.Greater(longest, first + 20f, "The line grows along the edge: a sweep, not a still frame.");
            Assert.AreEqual(1, alarms, "The sweep and ribbon show once.");
            Assert.IsNull(Alarm(), "Both fade away and clean themselves up.");
        }

        [UnityTest]
        public IEnumerator WithReduceMotion_TheTextOnlyFades_AndThereIsNoEdgeSweep()
        {
            yield return Open();
            _renderer.ReduceMotion = true;

            _effects.Play(AlarmFor(Opponent));
            yield return null;

            var alarm = Alarm();
            Assert.IsNotNull(alarm);
            Assert.IsNull(alarm.Find("Sweep"), "No edge sweep with Reduce Motion.");
            var title = (RectTransform)alarm.Find("Ribbon/Title");
            var start = title.position;
            var group = alarm.GetComponent<CanvasGroup>();
            var peak = 0f;
            for (var waited = 0f; Alarm() != null && waited < 8f; waited += Time.unscaledDeltaTime)
            {
                peak = Mathf.Max(peak, group.alpha);
                if (Alarm() != null) Assert.Less(Vector3.Distance(start, title.position), 0.01f, "The text stays where it is and only fades.");
                yield return null;
            }

            Assert.Greater(peak, 0.9f, "The text becomes fully visible before it fades.");
            Assert.IsNull(Alarm());
        }

        [UnityTest]
        public IEnumerator ThePodOfAnOpponentAtMatchPoint_PulsesRed_AndStandsStillWithReduceMotion([Values(false, true)] bool reduceMotion)
        {
            yield return Open();
            var session = SessionWhereTheOpponentIsAtMatchPoint();
            _renderer.ReduceMotion = reduceMotion;
            _renderer.Render(session.Screen, false);
            yield return null;

            var pod = _renderer.CommPodOf(AtMatchPoint);
            var pulse = pod.Find("Match Point pulse");
            Assert.IsNotNull(pulse, "The Comm Pod of a player at Match Point has a red pulse.");
            var image = pulse.GetComponent<Image>();
            Assert.Greater(image.color.r, image.color.g * 2f, "The pulse is red.");
            var low = 1f;
            var high = 0f;
            for (var waited = 0f; waited < 1.1f; waited += Time.unscaledDeltaTime)
            {
                low = Mathf.Min(low, image.color.a);
                high = Mathf.Max(high, image.color.a);
                yield return null;
            }
            if (reduceMotion) Assert.AreEqual(low, high, 0.001f, "Reduce Motion: the pulse is still.");
            else Assert.Greater(high - low, 0.1f, "The pulse breathes while motion is enabled.");
        }

        [UnityTest]
        public IEnumerator ThePodOfAnOpponentBelowMatchPoint_DoesNotPulse()
        {
            yield return Open();
            var session = HotSeatSession.Start(Scenarios.Find(Scenarios.OneMoveFromWinning).CreateGame(), openHands: true);
            session.PlaybackFinished();
            _renderer.Render(session.Screen, false);
            yield return null;

            Assert.IsFalse(session.Screen.Opponents.Single().IsMatchPoint, "Test setup: the opponent has not reached Match Point.");
            Assert.IsNull(_renderer.CommPodOf(Opponent).Find("Match Point pulse"));
        }

        [UnityTest]
        public IEnumerator ARealArrival_PlaysTheAlarmAfterTheEvents_OnceAndWithTheSound()
        {
            yield return Open();
            var session = SessionWhereTheOpponentIsAtMatchPoint();
            var screen = session.Screen;
            CollectionAssert.AreEqual(new[] { AtMatchPoint }, screen.MatchPointAlerts, "Test setup: the player who ended their turn is at Match Point.");
            _renderer.Render(screen, false);
            var playback = Object.FindFirstObjectByType<EventPlayer>();
            var clip = Resources.Load<AudioCueTable>("AudioCueTable").Find(SoundCue.MatchPoint);
            Assert.IsNotNull(clip, "The placeholder Match Point sound is routed through AudioCueTable, for the art ticket to replace.");

            var finished = false;
            playback.Play(screen, "Space", 0.4f, FeedbackContext.For(screen, false, AISpeed.Normal), () => finished = true);
            var heard = false;
            var seen = 0;
            for (var waited = 0f; !finished && waited < 20f; waited += Time.unscaledDeltaTime)
            {
                heard |= Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None).Any(s => s.clip == clip && s.isPlaying);
                seen = Mathf.Max(seen, Object.FindObjectsByType<RectTransform>(FindObjectsSortMode.None).Count(r => r.name == AlarmName));
                yield return null;
            }
            yield return null;
            heard |= Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None).Any(s => s.clip == clip && s.isPlaying);
            seen = Mathf.Max(seen, Object.FindObjectsByType<RectTransform>(FindObjectsSortMode.None).Count(r => r.name == AlarmName));

            Assert.IsTrue(finished);
            Assert.AreEqual(1, seen, "One alarm for the one arrival.");
            Assert.IsTrue(heard, "The warning sound plays.");
            var name = screen.NameOf(AtMatchPoint).ToUpperInvariant();
            Assert.IsTrue(Object.FindObjectsByType<TMP_Text>(FindObjectsSortMode.None).Any(t => t.text == $"{name} · MATCH POINT"));
            session.PlaybackFinished();
            CollectionAssert.IsEmpty(session.Screen.MatchPointAlerts);
        }
    }
}
