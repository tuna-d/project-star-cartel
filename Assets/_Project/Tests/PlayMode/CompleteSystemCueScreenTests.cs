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

        /// <summary>The scenario's Complete Lyra carries a Space Station.</summary>
        private static readonly int LyraTaxNow = StarSystems.Get(StarSystemId.Lyra).TaxTable[1] + CoreInfo.SpaceStationTax;

        private static FeedbackCue[] CompletionOfLyra() => new[]
        {
            FeedbackCue.PlayAtPlanetGroup(MotionCueKind.Rings, Viewer, StarSystemId.Lyra, 0),
            FeedbackCue.PlayAtPlanetGroup(MotionCueKind.StarFlight, Viewer, StarSystemId.Lyra, 0),
            FeedbackCue.PlayTaxUpdate(Viewer, StarSystemId.Lyra, 0, 1, LyraTaxNow),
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
            Assert.AreEqual(Crystals.Format(LyraTaxNow), TaxOf(node), "The pill shows the Tax after, as the cue says.");
            Assert.AreEqual(drawn, TaxOf(node));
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

        private static readonly PlayerId Opponent = new PlayerId(2);

        private IEnumerator Show(Game game)
        {
            _renderer.Render(HotSeatSession.Start(game, openHands: true).Screen, false);
            yield return null;
        }

        /// <summary>Three players with tables; after Player 1 ends their turn Player 2 is the viewer and Player 3 holds a Complete Phoenix.</summary>
        private static Game TablesInPlay()
        {
            var game = Scenarios.Find(Scenarios.TablesInPlay).CreateGame();
            Assert.IsTrue(game.Execute(new EndTurn(Viewer)).Accepted);
            return game;
        }

        private static string SystemsOf(RectTransform commPod) => commPod.GetComponentsInChildren<TMP_Text>().Single(t => t.name == "Systems").text;

        private static Image LitGlowOf(RectTransform commPod) => commPod.GetComponentsInChildren<Image>(true).Single(i => i.name == "Lit");

        private static FeedbackCue[] CompletionOfPhoenixByTheOpponent() => new[]
        {
            FeedbackCue.PlayAtPlanetGroup(MotionCueKind.StarFlight, Opponent, StarSystemId.Phoenix, 0),
        };

        [UnityTest]
        public IEnumerator AnOpponentsCompletion_HoldsTheirCountAndTheLight_UntilTheStarLands_ThenLightsTheCommPod()
        {
            yield return Open();
            yield return Show(TablesInPlay());
            var commPod = _renderer.CommPodOf(Opponent);
            Assert.AreEqual("1/3", SystemsOf(commPod), "Test setup: the opponent counts a Complete System.");
            Assert.IsFalse(LitGlowOf(commPod).enabled, "The commPod is not lit at rest.");

            var cues = CompletionOfPhoenixByTheOpponent();
            _effects.Begin(cues);
            _effects.Play(cues);
            yield return null;

            Assert.AreEqual("0/3", SystemsOf(commPod), "The count is held back while the star flies.");
            Assert.IsFalse(LitGlowOf(commPod).enabled);
            Assert.IsNotNull(_effects.Layer.Find("Star"));

            for (var waited = 0f; waited < 4f && SystemsOf(commPod) != "1/3"; waited += Time.unscaledDeltaTime) yield return null;

            Assert.AreEqual("1/3", SystemsOf(commPod), "The star landed and the count shows.");
            var glow = LitGlowOf(commPod);
            Assert.IsTrue(glow.enabled, "The commPod is lit.");
            Assert.Greater(glow.color.a, 0.1f);
        }

        [UnityTest]
        public IEnumerator AnOpponentsCompletion_WithReduceMotion_StillLightsTheCommPod_ButDoesNotPunchIt()
        {
            yield return Open();
            yield return Show(TablesInPlay());
            _renderer.ReduceMotion = true;
            var commPod = _renderer.CommPodOf(Opponent);

            var cues = CompletionOfPhoenixByTheOpponent();
            _effects.Begin(cues);
            _effects.Play(cues);
            for (var waited = 0f; waited < 4f && SystemsOf(commPod) != "1/3"; waited += Time.unscaledDeltaTime) yield return null;
            yield return null;

            Assert.IsTrue(LitGlowOf(commPod).enabled, "The light is not motion, so Reduce Motion keeps it.");
            Assert.AreEqual(Vector3.one, commPod.Find("Sphere").localScale, "The sphere is not punched.");
        }

        [UnityTest]
        public IEnumerator TheUnassignedRoguePlanetsOfAnOpponent_HaveAnOrbitThePlanetGroupLookupFinds()
        {
            yield return Open();
            var game = Scenarios.Find(Scenarios.PlanetsToPlace).CreateGame();
            Assert.IsTrue(game.Execute(new EndTurn(Viewer)).Accepted);
            yield return Show(game);

            var orbit = _renderer.CommPodOf(Viewer).GetComponentsInChildren<Transform>().Single(t => t.name == "Unassigned");
            Assert.AreSame(orbit, _renderer.PlanetGroupOf(Viewer, null, 0));
        }

        [UnityTest]
        public IEnumerator APlanetGroupThatNoLongerExists_IsStillFoundWhereItWasDrawnBeforeTheLastRender()
        {
            yield return Open();
            yield return Show(TablesInPlay());
            var drawn = _renderer.PlanetGroupOf(Opponent, StarSystemId.Phoenix, 0);
            var centre = drawn.TransformPoint(drawn.rect.center);
            Assert.IsNull(_renderer.PlanetGroupBefore(Opponent, StarSystemId.Phoenix, 0), "Nothing was drawn before the first render of the test.");

            var other = Scenarios.Find(Scenarios.PlanetsToPlace).CreateGame();
            Assert.IsTrue(other.Execute(new EndTurn(Viewer)).Accepted);
            yield return Show(other);

            Assert.AreNotSame(drawn, _renderer.PlanetGroupOf(Opponent, StarSystemId.Phoenix, 0), "The group is gone from the screen now.");
            Assert.AreEqual(centre, _renderer.PlanetGroupBefore(Opponent, StarSystemId.Phoenix, 0));
        }
    }
}
