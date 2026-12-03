using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;
using StarCartel.Presentation;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace StarCartel.Tests
{
    public class PlaybackFlightScreenTests : PlayModeInputFixture
    {
        private EventPlayer _playback;
        private ScreenRenderer _renderer;
        private Transform _flights;

        [TearDown] public void Clean() => GameLaunch.Setup = null;

        private IEnumerator Open()
        {
            GameLaunch.Setup = new GameSetup(4, seed: 7UL);
            SceneManager.LoadScene(GameLaunch.GameScene);
            yield return null;
            yield return null;
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            _playback = Object.FindFirstObjectByType<EventPlayer>();
            _renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            _flights = GameObject.Find("Flights").transform;
        }

        private IEnumerator Finish()
        {
            for (var elapsed = 0f; _playback.IsPlaying && elapsed < 20f; elapsed += Time.unscaledDeltaTime)
                yield return null;
            Assert.IsFalse(_playback.IsPlaying);
            yield return null;
        }

        private void Draw(bool reduceMotion = false)
        {
            var game = Game.Create(4, 7UL);
            var screen = HotSeatSession.Start(game, seats: new[] { SeatKind.HumanPlayer, SeatKind.AIPlayer, SeatKind.AIPlayer, SeatKind.AIPlayer }).Screen;
            var draw = new CardsDrawn(new PlayerId(1), game.ViewFor(new PlayerId(1)).Hand.Take(2).ToArray()).SeenBy(new PlayerId(0));
            screen = WithEvents(screen, new[] { draw });
            _renderer.Render(screen, false);
            Canvas.ForceUpdateCanvases();
            _playback.Play(screen, "Space", 0f, FeedbackContext.For(screen, reduceMotion, AISpeed.Normal), () => { });
        }

        [UnityTest]
        public IEnumerator FourPlayerOpeningDeal_LeavesNoFlightsOrCardBacks()
        {
            yield return Open();
            yield return Finish();
            Assert.AreEqual(0, _flights.childCount);
        }

        [UnityTest]
        public IEnumerator HiddenDraw_FliesAsCardBackIntoTheCommPod_AndFlashesOnArrival()
        {
            yield return Open();
            yield return Finish();
            Draw();
            Assert.IsNotNull(_flights.Find("Card back"));
            Assert.IsEmpty(_flights.GetComponentsInChildren<CardView>(true), "A hidden draw never carries a card identity.");
            Assert.IsTrue(_flights.GetComponentsInChildren<Image>(true)
                .Any(i => i.sprite != null && i.sprite.texture.name == "card-back"));
            var sphere = (RectTransform)_renderer.CommPodOf(new PlayerId(1)).Find("Avatar");
            var target = sphere.TransformPoint(sphere.rect.center);
            Transform flash = null;
            for (var time = 0f; flash == null && time < 3f; time += Time.unscaledDeltaTime)
            {
                flash = _flights.Find("CommPod arrival flash");
                if (flash != null && !flash.gameObject.activeInHierarchy) flash = null;
                if (flash == null) yield return null;
            }
            Assert.IsNotNull(flash);
            Assert.Less(Vector3.Distance(target, flash.position), 1f, "The trail arrives on the Comm Pod sphere.");
            yield return Finish();
            Assert.AreEqual(0, _flights.childCount);
        }

        [UnityTest]
        public IEnumerator DisablingPlaybackMidFlight_ClearsEveryFlight()
        {
            yield return Open();
            Assert.Greater(_flights.childCount, 0);
            _playback.enabled = false;
            yield return null;
            Assert.AreEqual(0, _flights.childCount);
            Assert.IsFalse(_playback.IsPlaying);
        }

        [UnityTest]
        public IEnumerator SpeedingUpAHiddenDraw_ClearsEveryFlight()
        {
            yield return Open();
            yield return Finish();
            Draw();
            yield return null;
            _playback.SetSpeed(PlaybackSpeed.Fast);
            for (var time = 0f; _playback.IsPlaying && time < 8f; time += Time.unscaledDeltaTime) yield return null;
            yield return null;
            Assert.IsFalse(_playback.IsPlaying);
            Assert.AreEqual(0, _flights.childCount);
        }

        [UnityTest]
        public IEnumerator ReduceMotion_MovesHiddenDrawWithoutFlashOrLingeringFlights()
        {
            yield return Open();
            yield return Finish();
            Draw(true);
            Assert.IsNotNull(_flights.Find("Card back"));
            for (var time = 0f; _playback.IsPlaying && time < 2f; time += Time.unscaledDeltaTime)
            {
                Assert.IsNull(_flights.Find("CommPod arrival flash"));
                yield return null;
            }
            yield return null;
            Assert.AreEqual(0, _flights.childCount);
        }

        [UnityTest]
        public IEnumerator PublicDraw_FliesFaceDown_ThenRevealsTheLandedHandCard()
        {
            yield return Open();
            yield return Finish();
            var screen = HotSeatSession.Start(Game.Create(4, 7UL),
                seats: new[] { SeatKind.HumanPlayer, SeatKind.AIPlayer, SeatKind.AIPlayer, SeatKind.AIPlayer }).Screen;
            var card = screen.Hand[0];
            screen = WithEvents(screen, new[] { new CardsDrawn(screen.Viewer, new[] { card }) });
            _renderer.Render(screen, false);
            Canvas.ForceUpdateCanvases();
            _playback.Play(screen, "Space", 0f, FeedbackContext.For(screen, false, AISpeed.Normal), () => { });
            Assert.IsNotNull(_flights.Find("Card back"));
            Assert.IsEmpty(_flights.GetComponentsInChildren<CardView>(true));
            yield return Finish();
            Assert.IsTrue(_renderer.FindCard(card.InstanceId).gameObject.activeInHierarchy);
            Assert.AreEqual(1f, _renderer.FindCard(card.InstanceId).GetComponent<CanvasGroup>().alpha);
        }
        private static ScreenModel WithEvents(ScreenModel screen, IReadOnlyList<GameEvent> events) =>
            new ScreenModel(
                viewer: screen.Viewer,
                view: screen.View,
                playerNames: screen.PlayerNames,
                difficulties: screen.Difficulties,
                opponents: screen.Opponents,
                vault: screen.Vault,
                hand: screen.Hand,
                autoSort: screen.AutoSort,
                selectableCards: screen.SelectableCards,
                selectedCard: screen.SelectedCard,
                playOptions: screen.PlayOptions,
                selectableSystems: screen.SelectableSystems,
                canSelectUnassigned: screen.CanSelectUnassigned,
                selectablePlayers: screen.SelectablePlayers,
                confirmation: screen.Confirmation,
                chosenCards: screen.ChosenCards,
                highlightedCards: screen.HighlightedCards,
                targetedCards: screen.TargetedCards,
                targetText: screen.TargetText,
                playedPile: screen.PlayedPile,
                moveLog: screen.MoveLog,
                canEndTurn: screen.CanEndTurn,
                canConfirm: screen.CanConfirm,
                canAcceptAction: screen.CanAcceptAction,
                canRaiseShields: screen.CanRaiseShields,
                shieldPrompt: screen.ShieldPrompt,
                canCancel: screen.CanCancel,
                prompt: screen.Prompt,
                panel: screen.Panel,
                panelText: screen.PanelText,
                shieldsWindowTimeLeft: screen.ShieldsWindowTimeLeft,
                turnTimeLeft: screen.TurnTimeLeft,
                eventsToPlay: events,
                playback: PlaybackSpeed.Normal,
                showsHandoffScreen: screen.ShowsHandoffScreen,
                inputLocked: screen.InputLocked,
                rejection: screen.Rejection,
                winnerScreen: screen.WinnerScreen,
                waitingOnAI: screen.WaitingOnAI,
                aiStepDue: screen.AIStepDue,
                aiThinking: screen.AIThinking,
                hands: screen.Hands,
                dropZones: screen.DropZones,
                floor: screen.Floor,
                ledgersToPlay: screen.LedgersToPlay,
                ledger: screen.Ledger);

    }
}
