using System;
using System.Linq;
using StarCartel.AI;
using StarCartel.Interaction;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace StarCartel.Presentation
{
    /// <summary>
    /// A scripted game for measuring the AI-turn stutter with <see cref="FrameSpikeLog"/>: with <c>-ai-only-baseline</c> on
    /// the command line, a development build (or the Editor) opens the main menu, starts a game of AI Players only (the
    /// developer setting of that name: Spectator View, every hand open) at once, plays it at the AI speed the settings
    /// have, and quits when the game is over or after <c>-ai-only-turns N</c> AI turns, once the summary is written.
    /// In a player build it exits with code 1 if PrimeTween logs a capacity increase.
    /// <para>
    /// Options: <c>-ai-only-seed N</c> (default 1), <c>-ai-only-players N</c> (2 to 5, default 3),
    /// <c>-ai-only-difficulty easy|normal|hard</c> (default normal), <c>-ai-only-turns N</c> (default: until the game ends).
    /// A release build ignores all of it.
    /// </para>
    /// </summary>
    public sealed class AIOnlyBaselineRun : MonoBehaviour
    {
        public const string Flag = "-ai-only-baseline";
        /// <summary>The start of the warning PrimeTween logs when it grows its tween capacity; it must match PrimeTween's own text.</summary>
        private const string TweenGrowthWarning = "Tweens capacity has been increased from ";

        private enum Stage { WaitingForMenu, Playing, Done }

        private Stage _stage;
        private ulong _seed = 1;
        private int _players = 3;
        private Difficulty _difficulty = Difficulties.Default;
        private int _turns;
        private bool _gameWasOn;
        private bool _tweenCapacityGrew;
        private int _nextProgress = 10;

        // BeforeSceneLoad so the log hook is in place before PrimeTween can log in the first scene.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void StartIfAsked()
        {
            if (!DeveloperTools.Available) return;
            var args = Environment.GetCommandLineArgs();
            if (Array.IndexOf(args, Flag) < 0) return;
            var host = new GameObject("AI-only baseline run") { hideFlags = HideFlags.HideAndDontSave };
            DontDestroyOnLoad(host);
            var run = host.AddComponent<AIOnlyBaselineRun>();
            run._seed = (ulong)Math.Max(0L, IntAfter(args, "-ai-only-seed", 1));
            run._players = Mathf.Clamp((int)IntAfter(args, "-ai-only-players", 3), 2, 5);
            run._turns = (int)Math.Max(0L, IntAfter(args, "-ai-only-turns", 0));
            var difficulty = ValueAfter(args, "-ai-only-difficulty");
            if (difficulty != null && Enum.TryParse(difficulty, true, out Difficulty parsed)) run._difficulty = parsed;
        }

        private static string ValueAfter(string[] args, string name)
        {
            var at = Array.IndexOf(args, name);
            return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
        }

        private static long IntAfter(string[] args, string name, long fallback) =>
            long.TryParse(ValueAfter(args, name), out var value) ? value : fallback;

        private void OnEnable() => Application.logMessageReceived += OnLogMessage;

        private void OnDisable() => Application.logMessageReceived -= OnLogMessage;

        private void OnLogMessage(string message, string stackTrace, LogType type)
        {
            if (type == LogType.Warning && message.StartsWith(TweenGrowthWarning, StringComparison.Ordinal))
                _tweenCapacityGrew = true;
        }

        private void Update()
        {
            if (_stage != Stage.Done && _tweenCapacityGrew)
            {
                _stage = Stage.Done;
                FrameSpikeLog.Write("[Frame spike] AI-only baseline run failed: PrimeTween capacity grew.");
                Application.Quit(1);
                return;
            }

            switch (_stage)
            {
                case Stage.WaitingForMenu:
                    if (SceneManager.GetActiveScene().name != GameLaunch.MainMenuScene) return;
                    var difficulties = Enumerable.Repeat(_difficulty, _players).ToArray();
                    FrameSpikeLog.Write($"[Frame spike] AI-only baseline run: players={_players} seed={_seed} difficulty={_difficulty} " +
                              $"turns={(_turns > 0 ? _turns.ToString() : "until the game ends")}");
                    GameLaunch.StartGame(new GameSetup(_players, seed: _seed, difficulties: difficulties, aiPlayersOnly: true));
                    // A window that lost focus must not pause the game: nothing would be measured.
                    Application.runInBackground = true;
                    _stage = Stage.Playing;
                    return;
                case Stage.Playing:
                    _gameWasOn |= FrameSpikeLog.GameOn;
                    if (FrameSpikeLog.GameOn && FrameSpikeLog.AITurns >= _nextProgress)
                    {
                        FrameSpikeLog.Write($"[Frame spike] progress: aiTurns={FrameSpikeLog.AITurns}");
                        _nextProgress = FrameSpikeLog.AITurns + 10;
                    }
                    if (_turns > 0 && FrameSpikeLog.AITurns >= _turns) FrameSpikeLog.GameEnded();
                    if (!_gameWasOn || FrameSpikeLog.GameOn) return;
                    _stage = Stage.Done;
                    FrameSpikeLog.Write("[Frame spike] AI-only baseline run finished; quitting.");
                    Application.Quit();
                    return;
            }
        }
    }
}
