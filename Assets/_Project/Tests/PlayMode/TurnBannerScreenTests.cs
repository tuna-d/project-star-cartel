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
        public IEnumerator BannerAndThrusterPips_ShowTheSamePlaysLeft([Values(false, true)] bool portrait)
        {
            yield return Open(portrait);
            var session = HotSeatSession.Start(2, 7UL, openHands: true);
            session.PlaybackFinished();
            _renderer.Render(session.Screen, false);
            var key = _renderer.GetComponentsInChildren<Button>().Single(b => b.name == "EndTurn");
            var pips = key.transform.Find("Thruster/Plays");
            Assert.IsNotNull(pips, "Three play pips sit above the Thruster key.");
            Assert.AreEqual(3, pips.childCount);
            for (var left = 3; left >= 0; left--)
            {
                var banner = _renderer.TurnText.parent.Find("Plays");
                yield return PlayModeWait.Until(() => banner.childCount == 3 && banner.Cast<Transform>().All(p => p.gameObject.activeSelf),
                    "the current banner play boxes");
                Assert.AreEqual(left, pips.Cast<Transform>().Count(p => p.GetComponent<Image>().color == Tokens.Colors.Accent));
                Assert.AreEqual(left, banner.Cast<Transform>().Count(p => p.GetComponent<Image>().color == Tokens.Colors.Accent),
                    "The banner and END TURN both count plays left.");
                Assert.AreEqual("PLAYS LEFT", _renderer.TurnText.parent.Find("Plays left label").GetComponent<TMP_Text>().text);
                if (left == 0) break;
                session.DropCard(session.Screen.Hand[0].InstanceId, DropZone.Vault);
                session.PlaybackFinished();
                _renderer.Render(session.Screen, false);
                yield return null;
            }
            Assert.IsTrue(key.interactable, "The ready key can end the turn.");
        }

        [UnityTest]
        public IEnumerator ThrusterReady_SweepsUnlessMotionIsReduced_AndOpponentTurnIsQuiet(
            [Values(false, true)] bool portrait, [Values(false, true)] bool reduceMotion)
        {
            yield return Open(portrait);
            var session = HotSeatSession.Start(2, 7UL, openHands: true,
                seats: new[] { SeatKind.HumanPlayer, SeatKind.AIPlayer });
            session.PlaybackFinished();
            _renderer.ReduceMotion = reduceMotion;
            _renderer.Render(session.Screen, false);
            yield return null;
            var key = _renderer.GetComponentsInChildren<Button>().Single(b => b.name == "EndTurn");
            var graphic = key.GetComponentInChildren<ThrusterKeyGraphic>();
            Canvas.ForceUpdateCanvases();
            var beforeHover = graphic.canvasRenderer.GetMesh().colors32;
            UnityEngine.EventSystems.ExecuteEvents.Execute(key.gameObject,
                new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current),
                UnityEngine.EventSystems.ExecuteEvents.pointerEnterHandler);
            yield return null;
            Canvas.ForceUpdateCanvases();
            CollectionAssert.AreNotEqual(beforeHover, graphic.canvasRenderer.GetMesh().colors32, "Hover lights the key.");
            UnityEngine.EventSystems.ExecuteEvents.Execute(key.gameObject,
                new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current),
                UnityEngine.EventSystems.ExecuteEvents.pointerExitHandler);
            for (var i = 0; i < 3; i++)
            {
                session.DropCard(session.Screen.Hand[0].InstanceId, DropZone.Vault);
                session.PlaybackFinished();
            }
            _renderer.Render(session.Screen, false);
            yield return null;
            Assert.AreEqual(Tokens.Colors.Background, key.GetComponentInChildren<TMP_Text>().color,
                "The ready key has dark lettering over a teal fill.");
            Canvas.ForceUpdateCanvases();
            Assert.AreEqual((Color32)Tokens.Colors.Accent, graphic.canvasRenderer.GetMesh().colors32[0]);
            var initial = graphic.canvasRenderer.GetMesh().colors32;
            var swept = false;
            var until = Time.unscaledTime + 2.8f;
            while (Time.unscaledTime < until)
            {
                yield return null;
                Canvas.ForceUpdateCanvases();
                swept |= !initial.SequenceEqual(graphic.canvasRenderer.GetMesh().colors32);
            }
            Assert.AreEqual(!reduceMotion, swept, "Only motion-enabled ready keys sweep.");
            session.EndTurn();
            session.PlaybackFinished();
            _renderer.Render(session.Screen, false);
            yield return null;
            Assert.IsFalse(key.interactable);
            Assert.AreNotEqual(Tokens.Colors.Accent, key.GetComponentInChildren<TMP_Text>().color);
            Canvas.ForceUpdateCanvases();
            initial = graphic.canvasRenderer.GetMesh().colors32;
            yield return new WaitForSecondsRealtime(0.2f);
            Canvas.ForceUpdateCanvases();
            CollectionAssert.AreEqual(initial, graphic.canvasRenderer.GetMesh().colors32, "The opponent's turn is dim and still.");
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
        public IEnumerator Banner_ShowsActivePlayerPlaysLeftAndViewerSystems_WithoutHudStars([Values(false, true)] bool portrait)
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
            Assert.AreEqual(3, pips.Cast<Transform>().Count(p => p.GetComponent<Image>().color == Tokens.Colors.Accent));
            var player = new PlayerId(0);
            var card = game.ViewFor(player).Hand.Single(c => c.Definition.Id == "planet.draco");
            Assert.IsTrue(game.Execute(new PlacePlanet(player, card.InstanceId, StarSystemId.Draco)).Accepted);
            _renderer.Render(HotSeatSession.Start(game, openHands: true).Screen, false);
            yield return null;
            Assert.AreEqual("SYSTEMS 3 / 3", count.GetComponent<TMP_Text>().text);
            Assert.AreEqual(2, pips.Cast<Transform>().Count(p => p.GetComponent<Image>().color == Tokens.Colors.Accent));
        }
        [UnityTest]
        public IEnumerator PressingEndTurnOverTheHandLimit_KeepsTheKeyPressable_AndTheStatusLineWarns(
            [Values(false, true)] bool portrait, [Values(false, true)] bool reduceMotion)
        {
            yield return Open(portrait);
            // P0's second turn: nine cards in hand, three plays left.
            var game = Game.Create(2, 7UL);
            Assert.IsTrue(game.Execute(new EndTurn(new PlayerId(0))).Accepted);
            Assert.IsTrue(game.Execute(new EndTurn(new PlayerId(1))).Accepted);
            var session = HotSeatSession.Start(game, openHands: true, turnTimerSeconds: 60);
            session.PlaybackFinished();
            var endTurn = Object.FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Single(b => b.GetComponentsInChildren<TMP_Text>(true).Any(t => t.text == "END TURN"));
            _renderer.Render(session.Screen, false);
            yield return null;
            Assert.IsTrue(endTurn.interactable, "END TURN never looks disabled on the viewer's own turn.");
            Assert.IsFalse(_renderer.GetComponentsInChildren<TMP_Text>().Any(t => t.text.StartsWith("Play 2 more cards")));

            _renderer.ReduceMotion = reduceMotion;
            var thruster = (RectTransform)endTurn.transform.Find("Thruster");
            session.EndTurn();
            _renderer.Render(session.Screen, false);
            yield return null;
            var moved = false;
            var until = Time.unscaledTime + 0.2f;
            while (Time.unscaledTime < until)
            {
                moved |= Mathf.Abs(thruster.anchoredPosition.x) > 0.1f;
                yield return null;
            }
            Assert.AreEqual(!reduceMotion, moved, "Refusal shakes only when Reduce Motion is off.");
            Assert.AreEqual(Tokens.Colors.Warning, thruster.GetComponentInChildren<TMP_Text>().color);
            yield return new WaitForSecondsRealtime(0.5f);
            Assert.AreEqual(Vector2.zero, thruster.anchoredPosition, "The key settles at its layout anchor.");
            Assert.AreEqual(Tokens.Colors.Accent, thruster.GetComponentInChildren<TMP_Text>().color);
            session.TimePassed(1f);
            _renderer.Render(session.Screen, false);
            yield return null;
            Assert.AreEqual(Tokens.Colors.Accent, thruster.GetComponentInChildren<TMP_Text>().color,
                "A timer refresh with the same notice does not replay the refusal.");
            session.EndTurn();
            _renderer.Render(session.Screen, false);
            yield return null;
            Assert.AreEqual(Tokens.Colors.Warning, thruster.GetComponentInChildren<TMP_Text>().color,
                "Another refused press repeats the feedback even when the warning text is unchanged.");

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
