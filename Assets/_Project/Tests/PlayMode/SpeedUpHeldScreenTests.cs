using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;
using StarCartel.Presentation;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace StarCartel.Tests
{
    /// <summary>Holding the speed-up key (Space) through a whole AI turn keeps the AI Players' steps and their playback fast.</summary>
    public class SpeedUpHeldScreenTests : PlayModeInputFixture
    {
        private Keyboard _keyboard;

        [TearDown]
        public void Clean() => GameLaunch.Setup = null;

        private IEnumerator Open()
        {
            GameLaunch.Setup = new GameSetup(2, seed: 7UL, aiPlayersOnly: true);
            yield return PlayModeWait.OpenGameScene();
            _keyboard = InputSystem.AddDevice<Keyboard>();
            yield return null;
        }

        private static int MoveLogLines() =>
            Object.FindFirstObjectByType<MoveLogView>().GetComponentInChildren<UnityEngine.UI.ScrollRect>(true)
                .content.GetComponentsInChildren<TMP_Text>(true).Length;

        /// <summary>How many Move Log lines the game gains in <paramref name="seconds"/>, with the key held or not.</summary>
        private IEnumerator LinesGainedIn(float seconds, bool held, int[] result)
        {
            var before = MoveLogLines();
            if (held) Press(_keyboard.spaceKey);
            var started = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - started < seconds) yield return null;
            if (held) Release(_keyboard.spaceKey);
            yield return null;
            result[0] = MoveLogLines() - before;
        }

        [UnityTest]
        public IEnumerator HoldingSpace_LeavesTheWinningMoveAtNormalSpeed_AndShowsHowTheAIWon()
        {
            var scenario = Scenarios.Find(Scenarios.OneMoveFromWinning);
            GameLaunch.Setup = new GameSetup(scenario, new[] { "Korr", "Nyra" },
                seats: new[] { SeatKind.AIPlayer, SeatKind.HumanPlayer });
            yield return PlayModeWait.LoadGameScene();
            _keyboard = InputSystem.AddDevice<Keyboard>();
            Press(_keyboard.spaceKey);

            var game = Object.FindFirstObjectByType<GameScreen>();
            var session = (HotSeatSession)typeof(GameScreen).GetField("_session", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(game);
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            yield return PlayModeWait.Until(() => session.Screen.EventsToPlay.OfType<GameEnded>().Any(),
                "the AI's winning move to start playing");

            Assert.AreEqual(PlaybackSpeed.Normal, session.Screen.Playback);
            var started = Time.time;
            yield return PlayModeWait.Until(() => session.Screen.WinnerScreen != null, "the winner screen");
            Assert.Greater(Time.time - started, 0.5f, "The winning play remains visible while Space is held.");
            Assert.IsTrue(_keyboard.spaceKey.isPressed);
            var labels = renderer.GetComponentsInChildren<TMP_Text>();
            var result = labels.Single(text => text.text == "with 3 Complete Systems");
            var move = labels.Single(text => text.text == "Korr completed Draco");
            Assert.Less(move.rectTransform.position.y, result.rectTransform.position.y);
        }

        [UnityTest]
        public IEnumerator ATapOfSpaceThatGoesDownAndUpInsideOneFrame_StillActsAsABriefHold()
        {
            yield return Open();
            var game = Object.FindFirstObjectByType<GameScreen>();
            var session = (HotSeatSession)typeof(GameScreen).GetField("_session", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(game);
            var player = Object.FindFirstObjectByType<EventPlayer>();
            yield return PlayModeWait.Until(() => !player.IsPlaying && session.Screen.AIStepDue, "an AI step waiting out its pause");
            // A long pause, so only the key can end it.
            typeof(GameScreen).GetField("_nextAIStep", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(game, Time.unscaledTime + 600f);
            var before = MoveLogLines();
            for (var frame = 0; frame < 5; frame++) yield return null;
            Assert.IsFalse(player.IsPlaying, "Control: without the key the AI step waits out its pause.");
            Assert.AreEqual(before, MoveLogLines());

            // Down and up before the Input System's next update: the action is never pressed at a poll, only pressed this frame.
            Press(_keyboard.spaceKey, queueEventOnly: true);
            Release(_keyboard.spaceKey, queueEventOnly: true);
            yield return PlayModeWait.Until(() => player.IsPlaying || MoveLogLines() > before, "the AI step to run without its pause");
        }

        [UnityTest]
        public IEnumerator HoldingSpace_KeepsTheAIPlayersFastForALongStretch_AndLettingGoSlowsThemAtOnce()
        {
            yield return Open();
            var normal = new int[1];
            var held = new int[1];
            var afterRelease = new int[1];

            yield return LinesGainedIn(4f, held: false, normal);
            yield return LinesGainedIn(4f, held: true, held);
            yield return LinesGainedIn(4f, held: false, afterRelease);

            Debug.Log($"[SpeedUpHeld] lines in 4 s: normal {normal[0]}, held {held[0]}, after release {afterRelease[0]}");
            Assert.Greater(held[0], normal[0] * 2, "Holding Space through the AI turns plays far more of them than the pause allows.");
            Assert.Less(afterRelease[0], held[0], "Letting go brings the pause back.");
        }
    }
}
