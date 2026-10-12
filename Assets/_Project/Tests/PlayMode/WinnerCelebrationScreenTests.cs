using System.Collections;
using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;
using StarCartel.Presentation;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace StarCartel.Tests
{
    /// <summary>The winner screen: the Game Summary table, the celebration over it, and the buttons that stay where they are.</summary>
    public class WinnerCelebrationScreenTests : PlayModeInputFixture
    {
        private Mouse _mouse;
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
            GameLaunch.Setup = new GameSetup(2, seed: 7UL);
            SceneManager.LoadScene(GameLaunch.GameScene);
            yield return null;
            yield return null;
            _mouse = InputSystem.AddDevice<Mouse>();
            var module = Object.FindFirstObjectByType<InputSystemUIInputModule>();
            module.enabled = false;
            module.enabled = true;
            var playback = Object.FindFirstObjectByType<EventPlayer>();
            for (var waited = 0f; playback.IsPlaying && waited < 30f; waited += Time.unscaledDeltaTime) yield return null;
            Assert.IsFalse(playback.IsPlaying);
            yield return null;
            _renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            _effects = new GameEffects(_renderer);
        }

        private static ScreenModel WinnerScreenModel()
        {
            var won = Scenarios.Find(Scenarios.OneMoveFromWinning).CreateGame();
            var player = new PlayerId(0);
            var draco = won.ViewFor(player).Hand.Single(c => c.Definition.Id == "planet.draco");
            Assert.IsTrue(won.Execute(new PlacePlanet(player, draco.InstanceId, StarSystemId.Draco)).Accepted);
            return HotSeatSession.Start(won, openHands: true).Screen;
        }

        private IEnumerator Click(RectTransform target)
        {
            Set(_mouse.position, RectTransformUtility.WorldToScreenPoint(null, target.TransformPoint(target.rect.center)));
            yield return null;
            Press(_mouse.leftButton);
            yield return null;
            Release(_mouse.leftButton);
            yield return null;
            yield return null;
        }

        private static Rect WorldRect(RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
        }

        [UnityTest]
        public IEnumerator TheGameSummary_HasARowPerPlayer_WithTheWinnerRowHighlighted_AboveTheButtons()
        {
            yield return Open();
            var screen = WinnerScreenModel();

            _renderer.Render(screen, false);
            yield return null;

            var table = _renderer.GetComponentsInChildren<RectTransform>().Single(r => r.name == "Game Summary");
            var rows = table.Cast<Transform>().Where(t => t.name != "Header").ToList();
            Assert.AreEqual(screen.WinnerScreen.Summary.Count, rows.Count, "One row per player.");
            Assert.AreEqual(screen.WinnerScreen.Winners.Count, rows.Count(r => r.name == "Winner row"), "Every winner's row is highlighted.");
            var headings = table.Find("Header").GetComponentsInChildren<TMP_Text>().Select(t => t.text).ToList();
            CollectionAssert.AreEqual(new[] { "PLAYER", "TURNS", "CRYSTALS", "PLANETS TAKEN", "BLOCKED" }, headings);
            var winnerCells = rows.Single(r => r.name == "Winner row").GetComponentsInChildren<TMP_Text>().Select(t => t.text).ToList();
            Assert.AreEqual(screen.NameOf(screen.WinnerScreen.Winners[0]).ToUpperInvariant(), winnerCells[0]);
            Assert.AreEqual(screen.WinnerScreen.Summary.First(r => r.IsWinner).TurnsPlayed.ToString(), winnerCells[1]);

            var buttons = _renderer.GetComponentsInChildren<Button>().Where(b => b.name == "PlayAgain" || b.name == "MainMenu").ToList();
            Assert.AreEqual(2, buttons.Count);
            foreach (var button in buttons)
                Assert.GreaterOrEqual(WorldRect(table).yMin, WorldRect((RectTransform)button.transform).yMax - 0.5f, "The table does not cover the buttons.");
        }

        [UnityTest]
        public IEnumerator TheCelebration_IsDrawnOverTheWinnerScreen_CatchesNoClicks_AndLeavesPlayAgainClickable()
        {
            yield return Open();
            var screen = WinnerScreenModel();
            _renderer.Render(screen, false);
            yield return null;
            var playAgainClicks = 0;
            _renderer.PlayAgainChosen += () => playAgainClicks++;

            _effects.Celebrate(Feedback.ForWinnerScreen(screen.WinnerScreen, new FeedbackContext(new PlayerId(0), false, AISpeed.Normal, new PlayerId[0])));
            yield return null;
            yield return null;

            var celebration = _renderer.OverlayArea.parent.Cast<Transform>().Single(t => t.name == "Celebration");
            Assert.Greater(celebration.childCount, 0, "Confetti, sparks and glow are on screen.");
            Assert.Greater(celebration.GetSiblingIndex(), _renderer.OverlayArea.GetSiblingIndex(), "The celebration is drawn over the winner screen.");
            Assert.IsEmpty(celebration.GetComponentsInChildren<Graphic>().Where(g => g.raycastTarget), "No effect catches a click.");
            Assert.IsEmpty(celebration.GetComponentsInChildren<CanvasGroup>().Where(g => g.blocksRaycasts));
            Assert.IsNotNull(celebration.Find("Confetti"));

            var playAgain = _renderer.GetComponentsInChildren<Button>().Single(b => b.name == "PlayAgain");
            yield return Click((RectTransform)playAgain.transform);
            Assert.AreEqual(1, playAgainClicks);
        }

        [UnityTest]
        public IEnumerator WithReduceMotion_TheCelebrationHasNoConfettiAndNoSparks()
        {
            yield return Open();
            var screen = WinnerScreenModel();
            _renderer.Render(screen, false);
            yield return null;

            _effects.Celebrate(Feedback.ForWinnerScreen(screen.WinnerScreen, new FeedbackContext(new PlayerId(0), true, AISpeed.Normal, new PlayerId[0])));
            yield return null;

            var celebration = _renderer.OverlayArea.parent.Cast<Transform>().Single(t => t.name == "Celebration");
            Assert.IsNull(celebration.Find("Confetti"));
            Assert.IsEmpty(celebration.Cast<Transform>().Where(t => t.name == "Burst"));
            Assert.IsNotEmpty(celebration.Cast<Transform>().Where(t => t.name == "Frame"), "The glow stays.");
        }

        [UnityTest]
        public IEnumerator TheCelebration_RemovesItselfWhenItEnds()
        {
            yield return Open();
            var screen = WinnerScreenModel();
            _renderer.Render(screen, false);
            yield return null;

            _effects.Celebrate(Feedback.ForWinnerScreen(screen.WinnerScreen, new FeedbackContext(new PlayerId(0), false, AISpeed.Normal, new PlayerId[0])));
            var celebration = _renderer.OverlayArea.parent.Cast<Transform>().Single(t => t.name == "Celebration");
            for (var waited = 0f; waited < 8f && celebration.childCount > 0; waited += Time.unscaledDeltaTime) yield return null;

            Assert.AreEqual(0, celebration.childCount);
        }
    }
}
