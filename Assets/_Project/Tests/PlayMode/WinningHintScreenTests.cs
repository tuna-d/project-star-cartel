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
    /// The winning hint on the Game scene: the missing outline of the winning Planet Group pulses with "1 Planet to win", the
    /// completing hand card rises and glows, and both hold still under Reduce Motion, in both layouts.
    /// </summary>
    public class WinningHintScreenTests : PlayModeInputFixture
    {
        private ScreenRenderer _renderer;

        [TearDown] public void Cleanup() => GameLaunch.Setup = null;

        private IEnumerator Open(bool portrait)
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

        /// <summary>The scenario in which Player 1 holds Complete Lyra and Phoenix, Draco 1 of 2, and the second Draco Planet in hand.</summary>
        private static ScreenModel WinningScreen() =>
            HotSeatSession.Start(Scenarios.Find(Scenarios.OneMoveFromWinning).CreateGame(), openHands: true).Screen;

        private static ScreenModel WithoutHint(ScreenModel s) => new ScreenModel(
            s.Viewer, s.View, s.PlayerNames, s.Difficulties, s.Opponents, s.Vault, s.Hand, s.AutoSort,
            s.SelectableCards, s.SelectedCard, s.PlayOptions, s.SelectableSystems, s.CanSelectUnassigned,
            s.SelectablePlayers, s.Confirmation, s.ChosenCards, s.HighlightedCards, s.TargetedCards,
            s.TargetText, s.DiscardPile, s.MoveLog, s.CanEndTurn, s.CanConfirm, s.CanAcceptAction,
            s.CanRaiseShields, s.ShieldPrompt, s.CanCancel, s.Prompt, s.Panel, s.PanelText,
            s.ShieldsWindowTimeLeft, s.TurnTimeLeft, s.EventsToPlay, s.Playback, s.ShowsHandoffScreen,
            s.InputLocked, s.Rejection, s.WinnerScreen, s.WaitingOnAI, s.AIStepDue, s.AIThinking, s.Hands,
            s.DropZones, s.Floor, s.Payments, s.OpenPaymentDemand, s.DiscardPileTopOwner, s.TurnTimeLimit);

        [UnityTest]
        public IEnumerator TheMissingOutline_PulsesWithOnePlanetToWin_AndStandsStillUnderReduceMotion(
            [Values(false, true)] bool portrait, [Values(false, true)] bool reduceMotion)
        {
            yield return Open(portrait);
            _renderer.ReduceMotion = reduceMotion;
            var screen = WinningScreen();
            var group = screen.WinningHint.Groups.Single();
            _renderer.Render(screen, false);
            yield return null;

            var column = _renderer.FloorColumns[group.ColumnIndex];
            var label = column.Find("Win hint");
            Assert.IsNotNull(label);
            Assert.AreEqual("1 Planet to win", label.GetComponent<TMP_Text>().text);
            var ring = column.Find("Winning outline");
            Assert.IsNotNull(ring, "The outline of the missing Planet is the one that pulses.");
            Assert.AreEqual(1, column.Cast<Transform>().Count(c => c.name == "Winning outline"));
            Assert.AreEqual(1, _renderer.FloorColumns.Count(n => n != null && n.Find("Win hint") != null), "Only the winning group carries the hint.");
            var alpha = ring.GetComponent<CanvasGroup>();
            yield return new WaitForSecondsRealtime(0.25f);
            if (reduceMotion)
            {
                Assert.AreEqual(1f, alpha.alpha, "The outline stays steadily visible.");
                Assert.AreEqual(Vector3.one, ring.localScale);
            }
            else Assert.Less(alpha.alpha, 1f, "The outline pulses while motion is enabled.");
        }

        [UnityTest]
        public IEnumerator TheCompletingCard_RisesAndGlows_ButOthersDoNot([Values(false, true)] bool portrait)
        {
            yield return Open(portrait);
            _renderer.ReduceMotion = true;
            var screen = WinningScreen();
            var id = screen.WinningHint.CompletingCardIds.Single();
            Assert.AreEqual("planet.draco", screen.Hand.Single(c => c.InstanceId == id).Definition.Id);

            _renderer.Render(WithoutHint(screen), false);
            yield return null;
            var resting = _renderer.FindCard(id).GetComponent<RectTransform>().anchoredPosition.y;
            Assert.IsNull(_renderer.FindCard(id).transform.Find("Winning glow"));

            _renderer.Render(screen, false);
            yield return null;
            var card = _renderer.FindCard(id);
            Assert.Greater(card.GetComponent<RectTransform>().anchoredPosition.y, resting + 20f, "The card rises out of the hand.");
            var glow = card.transform.Find("Winning glow");
            Assert.IsNotNull(glow);
            Assert.AreEqual(1f, glow.GetComponent<CanvasGroup>().alpha, "Under Reduce Motion the glow stays on without moving.");
            foreach (var other in screen.Hand.Where(c => c.InstanceId != id))
                Assert.IsNull(_renderer.FindCard(other.InstanceId).transform.Find("Winning glow"));
        }

        [UnityTest]
        public IEnumerator TheCompletingCardGlow_PulsesWhileMotionIsEnabled([Values(false, true)] bool portrait)
        {
            yield return Open(portrait);
            _renderer.ReduceMotion = false;
            var screen = WinningScreen();
            _renderer.Render(screen, false);
            yield return null;
            var glow = _renderer.FindCard(screen.WinningHint.CompletingCardIds.Single()).transform.Find("Winning glow");
            yield return new WaitForSecondsRealtime(0.25f);
            Assert.Less(glow.GetComponent<CanvasGroup>().alpha, 1f);
        }

        [UnityTest]
        public IEnumerator TheCompletingCardGlow_StandsStillUnderReduceMotion([Values(false, true)] bool portrait)
        {
            yield return Open(portrait);
            _renderer.ReduceMotion = true;
            var screen = WinningScreen();
            _renderer.Render(screen, false);
            yield return null;
            var glow = _renderer.FindCard(screen.WinningHint.CompletingCardIds.Single()).transform.Find("Winning glow");
            yield return new WaitForSecondsRealtime(0.25f);
            Assert.AreEqual(1f, glow.GetComponent<CanvasGroup>().alpha);
            Assert.AreEqual(Vector3.one, glow.localScale);
        }

        [UnityTest]
        public IEnumerator WithoutAWinningGroup_NothingIsHinted([Values(false, true)] bool portrait)
        {
            yield return Open(portrait);
            var screen = WithoutHint(WinningScreen());
            _renderer.Render(screen, false);
            yield return null;
            Assert.IsFalse(_renderer.FloorColumns.Any(n => n != null && n.Find("Win hint") != null));
            Assert.IsFalse(_renderer.HandOf(_renderer.Viewer).GetComponentsInChildren<Image>().Any(i => i.name == "Winning glow"));
        }
    }
}
