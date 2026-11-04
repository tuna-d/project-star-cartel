using System.Diagnostics;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.SceneManagement;
using StarCartel.Interaction;
using Debug = UnityEngine.Debug;

namespace StarCartel.Presentation
{
    /// <summary>
    /// The development build's frame-spike log: while a game is on, a frame over <see cref="FrameSpikeSampler.BudgetMs"/>
    /// writes one <c>[Frame spike]</c> line to <c>Player.log</c> (the Editor's log in the Editor) naming how much of it
    /// went to the screen render, card creation, the canvas rebuild, garbage collection and the AI decision; at the end
    /// of the game one <c>[Frame spike summary]</c> gives the spikes per AI turn, the worst frame and each part's share.
    /// Like the other developer tools it exists only where <see cref="DeveloperTools.Available"/>: a release build never
    /// creates it, and the calls into it that stay in the game code (<see cref="Measure"/> and the rest) return at once.
    /// <para>
    /// A frame's parts are measured while it runs and reported at the start of the next frame, when its length is known.
    /// </para>
    /// </summary>
    [DefaultExecutionOrder(-32000)]
    public sealed class FrameSpikeLog : MonoBehaviour
    {
        private static FrameSpikeLog _instance;
        private static bool _gameOn;

        /// <summary>Measures a part of the frame until disposed; does nothing outside a development build or the Editor.</summary>
        public static Scope Measure(FramePart part) => _instance != null && _gameOn ? new Scope(part) : default;

        /// <summary>A game started: the totals start over and the log is on until <see cref="GameEnded"/>.</summary>
        public static void GameStarted()
        {
            if (!DeveloperTools.Available) return;
            if (_instance == null)
            {
                var host = new GameObject("Frame spike log") { hideFlags = HideFlags.HideAndDontSave };
                DontDestroyOnLoad(host);
                _instance = host.AddComponent<FrameSpikeLog>();
            }
            _instance.Begin();
        }

        /// <summary>The game is over or left: writes the summary once and turns the log off.</summary>
        public static void GameEnded()
        {
            if (_instance != null && _gameOn) _instance.End();
        }

        /// <summary>An AI Player's turn started, for the spikes per AI turn.</summary>
        public static void AITurnStarted()
        {
            if (_instance != null && _gameOn) _instance._sampler.AITurnStarted();
        }

        /// <summary>An AI Player's decision took <paramref name="timing"/>.</summary>
        public static void AIDecided(AIDecisionTiming timing)
        {
            if (_instance != null && _gameOn) _instance._sampler.Add(FramePart.AIDecision, timing.Milliseconds);
        }

        /// <summary>Writes one line to the log without the stack trace Unity adds to every plain <c>Debug.Log</c>.</summary>
        public static void Write(string line) => Debug.LogFormat(LogType.Log, LogOption.NoStacktrace, null, "{0}", line);

        /// <summary>Whether a game is on and being measured.</summary>
        public static bool GameOn => _instance != null && _gameOn;

        /// <summary>How many AI turns have started in the game on.</summary>
        public static int AITurns => _instance != null ? _instance._sampler.AITurns : 0;

        /// <summary>The totals so far, as <see cref="FrameSpikeSampler.Summary"/> writes them; empty while no game is on.</summary>
        public static string CurrentSummary => _instance != null && _gameOn ? _instance._sampler.Summary() : "";

        public readonly struct Scope : System.IDisposable
        {
            private readonly FramePart _part;
            private readonly long _start;

            public Scope(FramePart part)
            {
                _part = part;
                _start = Stopwatch.GetTimestamp();
            }

            public void Dispose()
            {
                if (_start == 0L || _instance == null) return;
                _instance._sampler.Add(_part, (Stopwatch.GetTimestamp() - _start) * 1000d / Stopwatch.Frequency);
            }
        }

        private readonly FrameSpikeSampler _sampler = new FrameSpikeSampler();
        private ProfilerRecorder _gcCollect;
        private double _frameStarted;
        private int _collections;
        private bool _skipFrame;

        private void Begin()
        {
            _sampler.ResetTotals();
            _sampler.DiscardFrame();
            _gameOn = true;
            _skipFrame = true;
            _collections = System.GC.CollectionCount(0);
            if (!_gcCollect.Valid) _gcCollect = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC.Collect", 1);
            _frameStarted = Time.realtimeSinceStartupAsDouble;
            Write($"[Frame spike] log on: budgetMs={FrameSpikeSampler.BudgetMs:0.0} aiStepDelay={GameLaunch.Settings.AIStepDelay:0.0}s " +
                      $"screen={Screen.width}x{Screen.height} vSyncCount={QualitySettings.vSyncCount} targetFrameRate={Application.targetFrameRate} " +
                      $"editor={Application.isEditor}");
        }

        private void End()
        {
            _gameOn = false;
            Write(_sampler.Summary());
        }

        private void Awake() => SceneManager.sceneLoaded += OnSceneLoaded;

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            if (_gcCollect.Valid) _gcCollect.Dispose();
            if (_instance == this) _instance = null;
        }

        // A scene load is one long frame and not a spike of the game.
        private void OnSceneLoaded(Scene scene, LoadSceneMode mode) => _skipFrame = true;

        private void OnApplicationQuit()
        {
            if (_gameOn) End();
        }

        private void Update()
        {
            var now = Time.realtimeSinceStartupAsDouble;
            if (!_gameOn)
            {
                _frameStarted = now;
                return;
            }
            // The frame that just ended: its parts were measured while it ran.
            var collections = System.GC.CollectionCount(0);
            var gcMs = _gcCollect.Valid ? _gcCollect.LastValue / 1e6 : 0d;
            if (_skipFrame)
            {
                _skipFrame = false;
                _sampler.DiscardFrame();
            }
            else
            {
                var spike = _sampler.EndFrame(Time.frameCount - 1, (now - _frameStarted) * 1000d, collections - _collections, gcMs);
                if (spike != null) Write(spike.ToString());
            }
            _collections = collections;
            _frameStarted = now;
        }
    }
}
