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
    /// <summary>A Planet Group becoming a Complete System: its cue plays on the right rail node, a star lights the counter, the Tax pill updates.</summary>
    public class CompleteSystemCueScreenTests : PlayModeInputFixture
    {
        private static readonly PlayerId Viewer = new PlayerId(0);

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
            yield return null;
            yield return null;
            var playback = Object.FindFirstObjectByType<EventPlayer>();
            for (var waited = 0f; playback.IsPlaying && waited < 30f; waited += Time.unscaledDeltaTime) yield return null;
            yield return null;
            yield return null;
            _renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            _effects = new GameEffects(_renderer);
        }

        private static Image[] HudStars(ScreenRenderer renderer) =>
            renderer.TurnText.parent.Find("Complete Systems").GetComponentsInChildren<Image>();

        private static int LitStars(ScreenRenderer renderer) => HudStars(renderer).Count(s => s.color == Tokens.Colors.Accent);

        private static string TaxOf(RectTransform node) => node.GetComponentsInChildren<TMP_Text>().Single(t => t.name == "Amount").text;

        private static FeedbackCue[] CompletionOfLyra() => new[]
        {
            FeedbackCue.PlayAtPlanetGroup(MotionCueKind.Rings, Viewer, StarSystemId.Lyra, 0),
            FeedbackCue.PlayAtPlanetGroup(MotionCueKind.StarFlight, Viewer, StarSystemId.Lyra, 0),
            FeedbackCue.PlayAtPlanetGroup(MotionCueKind.TaxUpdate, Viewer, StarSystemId.Lyra, 0, amount: 1),
        };

        [UnityTest]
        public IEnumerator ThePlanetGroupCue_FindsTheRailNodeOfThatGroup()
        {
            yield return Open();

            Assert.AreSame(_renderer.RailNodes[0], _renderer.PlanetGroupOf(Viewer, StarSystemId.Lyra, 0));
            Assert.AreSame(_renderer.RailNodes[1], _renderer.PlanetGroupOf(Viewer, StarSystemId.Phoenix, 0));
        }

        [UnityTest]
        public IEnumerator TheCompletionCue_PlaysOnTheNode_LightsTheCounterWhenTheStarLands_AndUpdatesTheTaxPill()
        {
            yield return Open();
            var node = _renderer.RailNodes[0];
            var drawn = TaxOf(node);
            var lit = LitStars(_renderer);
            Assert.Greater(lit, 0, "Test setup: the scenario already counts Complete Systems.");

            var cues = CompletionOfLyra();
            _effects.Begin(cues);
            _effects.Play(cues);
            yield return null;

            Assert.AreEqual(lit - 1, LitStars(_renderer), "The newest star is dark while the star flies.");
            Assert.AreEqual(Crystals.Format(1), TaxOf(node), "The pill still shows the old Tax.");
            Assert.IsNotNull(_effects.Layer.Find("Rings"), "The rings expand from the group.");

            for (var waited = 0f; waited < 4f && LitStars(_renderer) < lit; waited += Time.unscaledDeltaTime) yield return null;
            yield return null;

            Assert.AreEqual(lit, LitStars(_renderer), "The star lit the counter.");
            Assert.AreEqual(drawn, TaxOf(node), "The pill shows the new Tax.");
        }

        [UnityTest]
        public IEnumerator WithReduceMotion_TheStarStillFlies_AndTheCounterLights()
        {
            yield return Open();
            _renderer.ReduceMotion = true;
            var lit = LitStars(_renderer);
            var cues = CompletionOfLyra().Skip(1).ToArray();

            _effects.Begin(cues);
            _effects.Play(cues);
            yield return null;
            Assert.IsNotNull(_effects.Layer.Find("Star"));
            Assert.IsNull(_effects.Layer.Find("Rings"));

            for (var waited = 0f; waited < 4f && LitStars(_renderer) < lit; waited += Time.unscaledDeltaTime) yield return null;
            Assert.AreEqual(lit, LitStars(_renderer));
        }
    }
}
