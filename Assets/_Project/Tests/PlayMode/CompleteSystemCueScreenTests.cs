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
    /// <summary>A Complete System presents its title card, lights its owner's counter and updates the Tax pill.</summary>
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
            yield return new WaitUntil(() => Object.FindFirstObjectByType<EventPlayer>() != null);
            var playback = Object.FindFirstObjectByType<EventPlayer>();
            for (var waited = 0f; playback.IsPlaying && waited < 30f; waited += Time.unscaledDeltaTime) yield return null;
            yield return null;
            yield return null;
            _renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            _effects = new GameEffects(_renderer);
        }

        private static int SystemsCount(ScreenRenderer renderer) => int.Parse(renderer.SystemsCount.text.Split(' ')[1]);

        private static string TaxOf(RectTransform column) => column.Find("Group Header/Tax/Amount").GetComponent<TMP_Text>().text;

        /// <summary>The scenario's Complete Lyra carries a Space Station.</summary>
        private static readonly int LyraTaxNow = StarSystems.Get(StarSystemId.Lyra).TaxTable[1] + CoreInfo.SpaceStationTax;

        private static FeedbackCue[] CompletionOfLyra() => new[]
        {
            FeedbackCue.PlayAtPlanetGroup(MotionCueKind.Glow, Viewer, StarSystemId.Lyra, 0),
            FeedbackCue.PlayAtPlanetGroup(MotionCueKind.Rings, Viewer, StarSystemId.Lyra, 0),
            FeedbackCue.PlayAtPlanetGroup(MotionCueKind.StarFlight, Viewer, StarSystemId.Lyra, 0),
            FeedbackCue.PlayTaxUpdate(Viewer, StarSystemId.Lyra, 0, 1, LyraTaxNow),
        };

        [UnityTest]
        public IEnumerator Completion_ShowsTheNamedTitleCard_ThenShrinksIntoTheCounterAndPulses()
        {
            yield return Open();
            var cues = CompletionOfLyra();
            _effects.Begin(cues);
            _effects.Play(cues);
            var strip = _effects.Layer.Find("System Complete") as RectTransform;
            Assert.IsNotNull(strip, "Completion presents the title card instead of a flying star.");
            Assert.AreEqual("SYSTEM COMPLETE", strip.Find("Title").GetComponent<TMP_Text>().text);
            Assert.AreEqual("LYRA", strip.Find("System").GetComponent<TMP_Text>().text);
            var centre = _effects.Layer.TransformPoint(_effects.Layer.rect.center);
            Assert.Less(Vector3.Distance(centre, strip.position), 1f);
            var largest = 0f;
            var smallest = 1f;
            var counterPulse = 1f;
            var arrived = false;
            for (var waited = 0f; waited < 4f && (strip != null || counterPulse <= 1.05f); waited += Time.unscaledDeltaTime)
            {
                if (strip != null)
                {
                    largest = Mathf.Max(largest, strip.localScale.x);
                    if (largest >= 0.99f) smallest = Mathf.Min(smallest, strip.localScale.x);
                    arrived |= Vector3.Distance(strip.position, _renderer.CounterOf(Viewer).TransformPoint(_renderer.CounterOf(Viewer).rect.center)) < 2f;
                }
                yield return null;
                counterPulse = Mathf.Max(counterPulse, _renderer.CounterOf(Viewer).localScale.x);
            }
            Assert.GreaterOrEqual(largest, 0.99f, "The title holds at full size.");
            Assert.Less(smallest, 0.3f, "The title shrinks as it lands.");
            Assert.IsTrue(arrived, "The strip reaches SYSTEMS.");
            Assert.Greater(counterPulse, 1.05f, "SYSTEMS pulses on arrival.");
            Assert.IsTrue(strip == null, "The title cleans itself up.");
        }

        [UnityTest]
        public IEnumerator ARealCompletion_PlaysItsSound_AndFinishesPlaybackAfterTheTitleLands()
        {
            yield return Open();
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var session = HotSeatSession.Start(Scenarios.Find(Scenarios.OneMoveFromWinning).CreateGame(), openHands: true);
            session.PlaybackFinished();
            _renderer.Render(session.Screen, false);
            var planet = session.Screen.Hand.Single(c => c.Definition.Id == "planet.draco");
            session.DropCard(planet.InstanceId, DropZone.OfPlanetGroup(StarSystemId.Draco));
            if (session.Screen.CanConfirm) session.Confirm();
            var screen = session.Screen;
            Assert.IsNotEmpty(screen.EventsToPlay);
            _renderer.Render(screen, false);
            var playback = Object.FindFirstObjectByType<EventPlayer>();
            var finishedEarly = false;
            playback.Play(screen, "Space", 0.4f, FeedbackContext.For(screen, false, AISpeed.Normal), () =>
            {
                var title = Object.FindObjectsByType<RectTransform>(FindObjectsSortMode.None).FirstOrDefault(r => r.name == "System Complete");
                finishedEarly = title != null && title.localScale.x > 0.2f;
            });
            var clip = Resources.Load<AudioCueTable>("AudioCueTable").Find(SoundCue.CompleteSystem);
            Assert.IsNotNull(clip, "The completion sound is replaceable through AudioCueTable.");
            var heard = false;
            for (var waited = 0f; playback.IsPlaying && waited < 8f; waited += Time.unscaledDeltaTime)
            {
                heard |= Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None).Any(s => s.clip == clip && s.isPlaying);
                yield return null;
            }
            Assert.IsFalse(playback.IsPlaying);
            Assert.IsTrue(heard, "The GameCore completion routes its sound through AudioService.");
            Assert.IsFalse(finishedEarly, "Playback must hold the completion count until the title lands.");
            Assert.AreEqual(3, SystemsCount(_renderer));
        }

        [UnityTest]
        public IEnumerator ThePlanetGroupCue_FindsTheFloorColumnOfThatGroup()
        {
            yield return Open();

            Assert.AreSame(_renderer.FloorColumns[0], _renderer.PlanetGroupOf(Viewer, StarSystemId.Lyra, 0));
            Assert.AreSame(_renderer.FloorColumns[1], _renderer.PlanetGroupOf(Viewer, StarSystemId.Phoenix, 0));
        }

        [UnityTest]
        public IEnumerator TheCompletionCue_GlowsInSystemColour_AndUpdatesTheCounterAndTaxOnArrival()
        {
            yield return Open();
            var node = _renderer.FloorColumns[0];
            var drawn = TaxOf(node);
            var lit = SystemsCount(_renderer);
            Assert.Greater(lit, 0, "Test setup: the scenario already counts Complete Systems.");

            var cues = CompletionOfLyra();
            _effects.Begin(cues);
            _effects.Play(cues);
            yield return null;

            Assert.AreEqual(lit - 1, SystemsCount(_renderer), "The count is held back while the star flies.");
            Assert.AreEqual("TAX " + Crystals.Format(1), TaxOf(node), "The pill still shows the old Tax.");
            Assert.IsNotNull(_effects.Layer.Find("Rings"), "The rings expand from the group.");
            Assert.AreEqual(CardPalette.SystemColour(StarSystemId.Lyra),
                _effects.Layer.Find("Frame/Edge").GetComponent<Image>().color);

            for (var waited = 0f; waited < 4f && SystemsCount(_renderer) < lit; waited += Time.unscaledDeltaTime) yield return null;
            yield return null;

            Assert.AreEqual(lit, SystemsCount(_renderer), "The arriving star updates the banner count.");
            Assert.AreEqual("TAX " + Crystals.Format(LyraTaxNow), TaxOf(node), "The pill shows the Tax after, as the cue says.");
            Assert.AreEqual(drawn, TaxOf(node));
        }

        [UnityTest]
        public IEnumerator TaxUpdateWithoutAStarFlightShowsTheNewAmountImmediately()
        {
            yield return Open();
            var node = _renderer.FloorColumns[0];
            var cues = new[] { FeedbackCue.PlayTaxUpdate(Viewer, StarSystemId.Lyra, 0, 1, LyraTaxNow) };

            _effects.Begin(cues);
            Assert.AreEqual("TAX " + Crystals.Format(1), TaxOf(node));

            _effects.Play(cues);

            Assert.AreEqual("TAX " + Crystals.Format(LyraTaxNow), TaxOf(node));
        }

        [UnityTest]
        public IEnumerator WithReduceMotion_TheTitleOnlyFades_AndTheCounterLightsWithoutAPulse()
        {
            yield return Open();
            _renderer.ReduceMotion = true;
            var lit = SystemsCount(_renderer);
            var cues = CompletionOfLyra().Where(c => c.Motion != MotionCueKind.Rings).ToArray();

            _effects.Begin(cues);
            _effects.Play(cues);
            var strip = _effects.Layer.Find("System Complete") as RectTransform;
            Assert.IsNotNull(strip);
            Assert.IsNull(_effects.Layer.Find("Rings"));
            Assert.IsNull(_effects.Layer.Find("Star"));
            var position = strip.position;
            var size = strip.localScale;
            var brightest = 0f;
            var faded = false;
            for (var waited = 0f; waited < 4f && strip != null; waited += Time.unscaledDeltaTime)
            {
                Assert.AreEqual(position, strip.position, "Reduce Motion never flies to the counter.");
                Assert.AreEqual(size, strip.localScale, "Reduce Motion never pops or shrinks.");
                Assert.AreEqual(Vector3.one, _renderer.CounterOf(Viewer).localScale);
                var alpha = strip.GetComponent<CanvasGroup>().alpha;
                brightest = Mathf.Max(brightest, alpha);
                faded |= brightest > 0.9f && alpha < 0.2f;
                yield return null;
            }
            Assert.Greater(brightest, 0.9f);
            Assert.IsTrue(faded);
            Assert.AreEqual(lit, SystemsCount(_renderer));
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

        /// <summary>How many of the three segments of the avatar's Dial are full: the Complete Systems the pod shows.</summary>
        private static int FullSegmentsOf(RectTransform commPod)
        {
            var avatar = commPod.Find("Avatar").GetComponent<PlayerAvatar>();
            return Enumerable.Range(0, PlayerAvatar.SegmentCount).Count(avatar.IsSegmentFull);
        }

        private static Image LitGlowOf(RectTransform commPod) => commPod.GetComponentsInChildren<Image>(true).Single(i => i.name == "Lit");

        private static FeedbackCue[] CompletionOfPhoenixByTheOpponent() => new[]
        {
            FeedbackCue.PlayAtPlanetGroup(MotionCueKind.Glow, Opponent, StarSystemId.Phoenix, 0),
            FeedbackCue.PlayAtPlanetGroup(MotionCueKind.Rings, Opponent, StarSystemId.Phoenix, 0),
            FeedbackCue.PlayAtPlanetGroup(MotionCueKind.StarFlight, Opponent, StarSystemId.Phoenix, 0),
        };

        [UnityTest]
        public IEnumerator AnOpponentsCompletion_HoldsTheirCountAndTheLight_UntilTheStarLands_ThenLightsTheCommPod()
        {
            yield return Open();
            var game = CommPodScreenTests.OpponentsAtMatchPoint(3);
            var screen = CommPodScreenTests.WithLastMoveTags(HotSeatSession.Start(game, openHands: true).Screen,
                new[] { "PLACED PHOENIX" });
            _renderer.Render(screen, false);
            Canvas.ForceUpdateCanvases();
            var commPod = _renderer.CommPodOf(Opponent);
            Assert.AreEqual("2/3", SystemsOf(commPod), "Test setup: the opponent is at Match Point.");
            Assert.AreEqual(2, FullSegmentsOf(commPod), "Test setup: two segments of the Dial are full.");
            Assert.IsFalse(LitGlowOf(commPod).enabled, "The commPod is not lit at rest.");

            var cues = CompletionOfPhoenixByTheOpponent();
            _effects.Begin(cues);
            _effects.Play(cues);
            yield return null;

            Assert.AreEqual("1/3", SystemsOf(commPod), "The count is held back while the star flies.");
            Assert.AreEqual(1, FullSegmentsOf(commPod), "The second segment is held until playback reaches the completion.");
            Assert.IsFalse(LitGlowOf(commPod).enabled);
            var strip = _effects.Layer.Find("System Complete") as RectTransform;
            Assert.IsNotNull(strip);
            Assert.AreEqual("PHOENIX", strip.Find("System").GetComponent<TMP_Text>().text);
            Assert.IsNull(_effects.Layer.Find("Frame"), "The title and counter light carry the cue on a Comm Pod.");
            Assert.IsNull(_effects.Layer.Find("Rings"), "Rings from the miniature group would cross the Comm Pod.");
            var podCorners = new Vector3[4];
            var lowestPodEdge = screen.Opponents.Select(opponent =>
            {
                var pod = _renderer.CommPodOf(opponent.Player);
                var protectedRects = new[] { pod, (RectTransform)pod.Find(ScreenRenderer.LastMoveTagName), (RectTransform)pod.Find("Match Point") };
                return protectedRects.Min(rect =>
                {
                    Assert.IsNotNull(rect);
                    rect.GetWorldCorners(podCorners);
                    return podCorners[0].y;
                });
            }).Min();
            var stripCorners = new Vector3[4];
            var largest = 0f;

            for (var waited = 0f; waited < 4f && SystemsOf(commPod) != "2/3"; waited += Time.unscaledDeltaTime)
            {
                if (strip != null)
                {
                    largest = Mathf.Max(largest, strip.localScale.x);
                    strip.GetWorldCorners(stripCorners);
                    Assert.LessOrEqual(stripCorners[1].y, lowestPodEdge,
                        "The completion strip clears every Comm Pod, Last Move Tag and MATCH POINT tab.");
                }
                yield return null;
            }
            Assert.AreEqual(0.5f, largest, 0.01f, "An opponent gets a half-size title under the Comm Pod row.");

            Assert.AreEqual("2/3", SystemsOf(commPod), "The star landed and the count shows.");
            Assert.AreEqual(2, FullSegmentsOf(commPod), "The second segment lights when the star lands.");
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
            Assert.AreEqual(Vector3.one, commPod.Find("Avatar").localScale, "The sphere is not punched.");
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
