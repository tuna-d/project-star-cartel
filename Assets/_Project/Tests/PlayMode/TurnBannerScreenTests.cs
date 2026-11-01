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
    public class TurnBannerScreenTests : PlayModeInputFixture
    {
        private ScreenRenderer _renderer;

        [TearDown] public void Cleanup() => GameLaunch.Setup = null;

        private IEnumerator Open(bool portrait = false)
        {
            GameLaunch.Setup = new GameSetup(2, new[] { "Ada", "Grace" }, seed: 7UL, openHands: true,
                seats: new[] { SeatKind.HumanPlayer, SeatKind.HumanPlayer });
            SceneManager.LoadScene(GameLaunch.GameScene);
            yield return null;
            yield return null;
            var playback = Object.FindFirstObjectByType<EventPlayer>();
            for (var waited = 0f; playback.IsPlaying && waited < 30f; waited += Time.unscaledDeltaTime) yield return null;
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            _renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var layout = Object.FindFirstObjectByType<DeviceLayout>();
            var canvas = layout.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var width = portrait ? 720 : 1920;
            var height = portrait ? 1280 : 1080;
            layout.Simulate(portrait ? DevicePlatform.Mobile : DevicePlatform.Desktop, portrait ? 360f : 800f,
                new Vector2Int(width, height), new Rect(0f, 0f, width, height));
            ((RectTransform)canvas.transform).sizeDelta = new Vector2(width, height);
            yield return null;
            yield return null;
            Canvas.ForceUpdateCanvases();
        }

        [UnityTest]
        public IEnumerator OpponentAtMatchPoint_ReplacesNextWithRedTag_AndReduceMotionStopsItsPulse(
            [Values(false, true)] bool portrait, [Values(false, true)] bool reduceMotion)
        {
            yield return Open(portrait);
            var game = Scenarios.Find(Scenarios.OneMoveFromWinning).CreateGame();
            Assert.IsTrue(game.Execute(new EndTurn(new PlayerId(0))).Accepted);
            var session = HotSeatSession.Start(game, openHands: true);
            Assert.IsTrue(session.Screen.Opponents.Single(o => o.Player.Index == 0).IsNext);
            _renderer.OneCommPodAtATime = portrait;
            _renderer.ReduceMotion = reduceMotion;
            _renderer.Render(session.Screen, false);
            yield return null;
            var pod = _renderer.CommPodOf(new PlayerId(0));
            var tag = pod.Find("Match Point");
            Assert.IsNotNull(tag);
            Assert.AreEqual("MATCH POINT", tag.GetComponentInChildren<TMP_Text>().text);
            Assert.AreEqual(CardPalette.Attack, tag.GetComponent<Image>().color);
            Assert.IsNull(pod.Find("Next"), "Match Point takes the NEXT tag's place.");
            var alpha = tag.GetComponent<CanvasGroup>();
            Assert.IsNotNull(alpha);
            yield return new WaitForSecondsRealtime(0.25f);
            if (reduceMotion) Assert.AreEqual(1f, alpha.alpha, "The tag remains steadily visible.");
            else Assert.Less(alpha.alpha, 1f, "The threat tag pulses while motion is enabled.");
        }

        [UnityTest]
        public IEnumerator ViewerAtMatchPoint_WithAWinningGroup_SeesOnePlanetFromVictoryInTheBanner([Values(false, true)] bool portrait)
        {
            yield return Open(portrait);
            var game = Scenarios.Find(Scenarios.OneMoveFromWinning).CreateGame();
            _renderer.Render(HotSeatSession.Start(game, openHands: true).Screen, false);
            yield return null;
            Assert.IsTrue(_renderer.TurnText.parent.GetComponentsInChildren<TMP_Text>()
                .Any(t => t.text == "One Planet from victory"));
            var ordinary = HotSeatSession.Start(Game.Create(2, 7UL), openHands: true).Screen;
            _renderer.Render(ordinary, false);
            yield return null;
            Assert.IsFalse(_renderer.TurnText.parent.GetComponentsInChildren<TMP_Text>()
                .Any(t => t.text == "One system from victory"), "The ordinary prompt returns outside Match Point.");
        }

        [UnityTest]
        public IEnumerator Banner_ShowsActivePlayerUsedPlaysAndViewerSystems_WithoutHudStars([Values(false, true)] bool portrait)
        {
            yield return Open(portrait);
            var game = Scenarios.Find(Scenarios.OneMoveFromWinning).CreateGame();
            _renderer.Render(HotSeatSession.Start(game, openHands: true).Screen, false);
            yield return null;
            Assert.That(_renderer.TurnText.GetComponent<TMP_Text>().text, Does.EndWith("'S TURN"));
            var count = _renderer.TurnText.parent.Find("Systems count");
            Assert.IsNotNull(count, "The banner shows progress as a readable count.");
            Assert.AreEqual("SYSTEMS 2 / 3", count.GetComponent<TMP_Text>().text);
            Assert.IsNull(_renderer.TurnText.parent.Find("Complete Systems"), "The loose HUD stars are removed.");
            Assert.IsFalse(_renderer.GetComponentsInChildren<TMP_Text>().Any(t => t.text == "MY SYSTEMS"));
            var pips = _renderer.TurnText.parent.Find("Plays");
            Assert.AreEqual(3, pips.childCount);
            Assert.AreEqual(0, pips.Cast<Transform>().Count(p => p.name == "Used"));
            var player = new PlayerId(0);
            var card = game.ViewFor(player).Hand.Single(c => c.Definition.Id == "planet.draco");
            Assert.IsTrue(game.Execute(new PlacePlanet(player, card.InstanceId, StarSystemId.Draco)).Accepted);
            _renderer.Render(HotSeatSession.Start(game, openHands: true).Screen, false);
            yield return null;
            Assert.AreEqual("SYSTEMS 3 / 3", count.GetComponent<TMP_Text>().text);
            Assert.AreEqual(1, pips.Cast<Transform>().Count(p => p.name == "Used"));
        }
        [UnityTest]
        public IEnumerator PressingEndTurnOverTheHandLimit_KeepsTheKeyPressable_AndTheStatusLineWarns([Values(false, true)] bool portrait)
        {
            yield return Open(portrait);
            // P0's second turn: nine cards in hand, three plays left.
            var game = Game.Create(2, 7UL);
            Assert.IsTrue(game.Execute(new EndTurn(new PlayerId(0))).Accepted);
            Assert.IsTrue(game.Execute(new EndTurn(new PlayerId(1))).Accepted);
            var session = HotSeatSession.Start(game, openHands: true);
            session.PlaybackFinished();
            var endTurn = Object.FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Single(b => b.GetComponentsInChildren<TMP_Text>(true).Any(t => t.text == "END TURN"));
            _renderer.Render(session.Screen, false);
            yield return null;
            Assert.IsTrue(endTurn.interactable, "END TURN never looks disabled on the viewer's own turn.");
            Assert.IsFalse(_renderer.GetComponentsInChildren<TMP_Text>().Any(t => t.text.StartsWith("Play 2 more cards")));

            session.EndTurn();
            _renderer.Render(session.Screen, false);
            yield return null;

            Assert.IsTrue(_renderer.GetComponentsInChildren<TMP_Text>().Any(t => t.text == "Play 2 more cards first: 9 of 7 in hand"),
                "The turn status line shows the warning.");
            Assert.IsTrue(endTurn.interactable);
        }
        [UnityTest]
        public IEnumerator OpponentTurn_UsesTheirSeatColour_AndOwnTurnUsesAccent()
        {
            yield return Open();
            var session = HotSeatSession.Start(2, 7UL, new[] { "Ada", "Grace" }, openHands: true,
                seats: new[] { SeatKind.HumanPlayer, SeatKind.AIPlayer });
            session.PlaybackFinished();
            _renderer.Render(session.Screen, false);
            Assert.AreEqual(Tokens.Colors.Accent, _renderer.TurnText.GetComponent<TMP_Text>().color);
            session.EndTurn();
            session.PlaybackFinished();
            _renderer.Render(session.Screen, false);
            yield return null;
            Assert.AreEqual(new PlayerId(0), session.Screen.Viewer);
            Assert.AreEqual("GRACE'S TURN", _renderer.TurnText.GetComponent<TMP_Text>().text);
            var seat = _renderer.CommPodOf(new PlayerId(1)).Find("Pill").GetComponent<Outline>().effectColor;
            seat.a = 1f;
            Assert.AreEqual(seat, _renderer.TurnText.GetComponent<TMP_Text>().color);
        }
        [UnityTest]
        public IEnumerator TurnTimer_CountsDownItsBarAndSeconds_TurnsAmberForLastTenSeconds_AndHidesWhenOff()
        {
            yield return Open();
            var session = HotSeatSession.Start(2, 7UL, openHands: true, turnTimerSeconds: 60);
            session.PlaybackFinished();
            _renderer.Render(session.Screen, false);
            var timer = _renderer.TurnText.parent.Find("Turn timer");
            Assert.IsNotNull(timer, "The timed turn shows a countdown bar under the banner.");
            Assert.IsTrue(timer.gameObject.activeInHierarchy);
            var bar = _renderer.TurnTimerBar;
            var seconds = _renderer.TurnTimerSeconds;
            Assert.AreEqual("60s", seconds.text);
            Assert.AreEqual(1f, bar.rectTransform.anchorMax.x, 0.001f);
            session.TimePassed(30f);
            _renderer.ShowTimeLeft(session.Screen);
            Assert.AreEqual("30s", seconds.text);
            Assert.AreEqual(0.5f, bar.rectTransform.anchorMax.x, 0.001f);
            session.TimePassed(19f);
            _renderer.ShowTimeLeft(session.Screen);
            Assert.AreEqual(Tokens.Colors.Accent, bar.color, "Eleven seconds is outside the warning interval.");
            session.TimePassed(1f);
            _renderer.ShowTimeLeft(session.Screen);
            Assert.AreEqual("10s", seconds.text);
            Assert.AreEqual(Tokens.Colors.Warning, bar.color);
            Assert.AreEqual(Tokens.Colors.Warning, seconds.color);
            var untimed = HotSeatSession.Start(2, 7UL, openHands: true);
            untimed.PlaybackFinished();
            _renderer.Render(untimed.Screen, false);
            Assert.IsFalse(timer.gameObject.activeInHierarchy, "An untimed turn has no countdown bar or seconds.");
        }
    }
}
