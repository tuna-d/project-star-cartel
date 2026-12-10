using System;
using System.Collections.Generic;
using StarCartel.AI;
using StarCartel.GameCore;
using StarCartel.Interaction;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace StarCartel.Presentation
{
    /// <summary>Marks a string field that names one of the <see cref="Scenarios"/>; the inspector shows it as a list.</summary>
    public sealed class ScenarioNameAttribute : PropertyAttribute { }

    /// <summary>
    /// Runs a hot-seat game on the Game scene: starts a <see cref="HotSeatSession"/> from the main menu's
    /// <see cref="GameSetup"/>, forwards the player's input to it as intents, hands every new <see cref="ScreenModel"/>
    /// to the <see cref="ScreenRenderer"/> and has the <see cref="EventPlayer"/> play its events, reporting back when
    /// they are played. From the winner screen it plays the same setup again or returns to the main menu.
    /// <para>
    /// While a decision waits on an AI Player it waits the AI step delay of the player's AI speed setting, so the player
    /// can follow the AI Player's moves, then sends the session the "step AI" intent; the speed-up action sends it at
    /// once. The cards AI Players play stay highlighted where they land for a share of that delay. With "AI
    /// reasoning" on (a developer setting, left out of a release build) each AI decision is logged to the Console: who
    /// decided, the move chosen and the best few moves weighed, with their scores.
    /// </para>
    /// <para>
    /// Esc (the Android back button too) closes the enlarged card, else cancels the play in progress, else opens the
    /// <see cref="PauseScreen"/>, as the pause button does; Esc closes it again. P toggles the whole pause menu without
    /// closing an enlarged card or cancelling a play in progress. While it is open nothing in the game
    /// happens: playback stands still (game time is stopped), no AI Player steps, auto-play waits and the game takes no
    /// input. Resuming draws the screen again, starting the AI Player's pause afresh at the AI speed now set, unless
    /// events still play, which carry on where they stood. A changed Auto end turn setting is taken up once no events play.
    /// </para>
    /// <para>
    /// With auto-play on (a developer toggle, from the menu or the auto-play action; a release build has neither) an
    /// <see cref="AutoPlayer"/> makes an intent every <see cref="autoPlayInterval"/> seconds while no events play, for
    /// whoever a decision waits on, and a
    /// while after a win it plays again, so it can run unattended for as long as wanted; so does a game that has run out
    /// of cards, with a warning. A move GameCore refuses, an intent the session ignores or a screen auto-play finds
    /// nothing to do on is logged as an error and turns auto-play off.
    /// </para>
    /// </summary>
    public sealed class GameScreen : MonoBehaviour
    {
        [Header("Developer settings, when the Game scene is played without the main menu")]
        [SerializeField, Range(2, 5)] private int playerCount = 3;
        [Tooltip("Shuffle with a new seed each run (logged to the console) instead of the seed below.")]
        [SerializeField] private bool randomSeed = true;
        [SerializeField] private long seed = 1;
        [Tooltip("Start from a named scenario instead of a shuffled deck; its player count wins over the one above.")]
        [SerializeField, ScenarioName] private string scenario = "";
        [Tooltip("Never show the Handoff Screen: the screen follows whoever a decision waits on, hands open.")]
        [SerializeField] private bool openHands;
        [Tooltip("Make random legal moves for every player, through the same clicks, animations and Handoff Screen.")]
        [SerializeField] private bool autoPlay;
        [Tooltip("Make every seat an AI Player and watch them play in the Spectator View, every hand open.")]
        [SerializeField] private bool aiPlayersOnly;
        [Tooltip("Log each AI decision's chosen move and best few candidates, with their scores, to the Console.")]
        [SerializeField] private bool logAIReasoning;

        [Header("Auto-play")]
        [Tooltip("Seconds between auto-play's intents.")]
        [SerializeField, Range(0f, 2f)] private float autoPlayInterval = 0.3f;
        [Tooltip("Seconds the winner screen shows before auto-play starts the next game.")]
        [SerializeField, Range(0f, 10f)] private float autoPlayRestartDelay = 3f;

        [Header("Scene")]
        [SerializeField] private ScreenRenderer screenRenderer;
        [SerializeField] private EventPlayer eventPlayer;
        [SerializeField] private Button endTurnButton;
        [SerializeField] private Button pauseButton;
        [SerializeField] private PauseScreen pauseScreen;
        [SerializeField] private DeviceLayout deviceLayout;

        [Header("Input")]
        [Tooltip("Plays the events playing faster; pressed again, skips them. While an AI Player is due to move, moves at once.")]
        [SerializeField] private InputAction speedUp = new InputAction("Speed up", InputActionType.Button, "<Keyboard>/space");
        [Tooltip("Turns auto-play on or off.")]
        [SerializeField] private InputAction toggleAutoPlay = new InputAction("Toggle auto-play", InputActionType.Button, "<Keyboard>/a");
        [Tooltip("Closes the enlarged card, cancels the play in progress or opens the pause menu, and closes it again. The Android back button is Escape.")]
        [SerializeField] private InputAction back = new InputAction("Back", InputActionType.Button, "<Keyboard>/escape");
        [Tooltip("Opens or closes the whole pause menu without closing the enlarged card or cancelling the play in progress.")]
        [SerializeField] private InputAction togglePause = new InputAction("Toggle pause", InputActionType.Button, "<Keyboard>/p");

        private GameSetup _setup;
        private HotSeatSession _session;
        private bool _reduceMotionApplied;
        private GameEffects _celebration;
        private bool _celebrated;
        private Vector2Int _drawnForScreenSize;
        private int _drawnForLayout = -1;
        private int _drawnForTextSize = -1;
        private Vector2 _drawnForAreaSize;
        private AutoPlayer _autoPlayer;
        private bool _autoPlaying;

        /// <summary>When auto-play makes its next intent, or plays again from the winner screen, in unscaled seconds.</summary>
        private float _nextAutoPlay;

        /// <summary>When the AI Player a decision waits on is stepped, in unscaled seconds.</summary>
        private float _nextAIStep;

        /// <summary>The frame the screen was last drawn in; the next frame's time is the drawing's own and is not passed to the session.</summary>
        private int _lastDrawFrame = -1;

        /// <summary>The speed the event player was last told to play at after the speed-up key changed; the event player only hears about changes.</summary>
        private PlaybackSpeed _playbackSpeed;
        private InputAction _pointerClick;
        private readonly Dictionary<InputControl, Vector2> _pointerPresses = new Dictionary<InputControl, Vector2>();


        private void Start()
        {
            _setup = GameLaunch.TakeGameSetup() ?? SetupFromDeveloperSettings();
            _session = StartSession(_setup);
            pauseScreen.WarnsBeforeLeaving = !_session.IsTutorialGame;
            var autoPlaySeed = GameLaunch.RandomSeed();
            if (DeveloperTools.Available)
                Debug.Log($"[Star Cartel] Auto-play shuffles its choices with seed {autoPlaySeed}.");
            _autoPlayer = new AutoPlayer(new Pcg32(autoPlaySeed));
            _autoPlaying = _setup.AutoPlay;
            endTurnButton.onClick.AddListener(() => Act(_session.EndTurn));
            screenRenderer.CardClicked += cardId => Act(() => _session.ClickCard(cardId));
            screenRenderer.HandCardMoved += (cardId, index) => ActOnHand(() => _session.MoveHandCard(cardId, index));
            screenRenderer.CardDropped += (cardId, zone) => Act(() => _session.DropCard(cardId, zone));
            screenRenderer.AutoSortToggled += on => ActOnHand(() => _session.SetAutoSort(on));
            screenRenderer.PlayChosen += index => Act(() => _session.ChoosePlay(index));
            screenRenderer.SystemChosen += system => Act(() => _session.SelectSystem(system));
            screenRenderer.UnassignedChosen += () => Act(_session.SelectUnassigned);
            screenRenderer.PlayerChosen += player => Act(() => _session.SelectPlayer(player));
            screenRenderer.Confirmed += () => Act(_session.Confirm);
            screenRenderer.Cancelled += () => Act(_session.Cancel);
            screenRenderer.Undone += () => Act(_session.UnchooseAll);
            screenRenderer.PaymentAutoPicked += () => Act(_session.AutoPickPayment);
            screenRenderer.ActionAccepted += () => Act(_session.AcceptAction);
            screenRenderer.ShieldsRaised += () => Act(_session.RaiseShields);
            screenRenderer.TipDismissed += () => Act(_session.DismissTip);
            // The recap panel is already gone when this fires: the session must hear of it even while events play, or the next
            // draw (a resize, a Settings round trip) offers it again.
            screenRenderer.TurnRecapDismissed += () =>
            {
                if (eventPlayer.IsPlaying || pauseScreen.IsPaused) _session.DismissTurnRecap();
                else Act(_session.DismissTurnRecap);
            };
            screenRenderer.HandCardPickedUp += () => { if (!pauseScreen.IsPaused) _session.DismissTurnRecap(); };
            screenRenderer.ReceivedPlanetPlaced += onRoguePlanet => Act(() => _session.PlaceReceivedPlanet(onRoguePlanet));
            screenRenderer.HandoffConfirmed += () => Act(_session.ConfirmHandoff);
            screenRenderer.PlayedPileInspected += InspectPlayedPile;
            screenRenderer.InspectionClosed += () =>
            {
                if (!screenRenderer.ClosePlayedPilePreview()) Act(_session.CloseInspection);
            };
            screenRenderer.PlayAgainChosen += PlayAgain;
            screenRenderer.MainMenuChosen += GameLaunch.ToMainMenu;
            screenRenderer.RealMatchChosen += PlayRealMatch;
            screenRenderer.ReferenceChosen += pauseScreen.OpenHowToPlayReference;
            pauseButton.onClick.AddListener(pauseScreen.Open);
            pauseScreen.PausedChanged += OnPausedChanged;
            pauseScreen.Exited += Leave;
            FindFirstObjectByType<CardZoom>().HowItWorksChosen += (card, besidePlayMenu) =>
            {
                // Only the play menu's card gives up the selection; a card enlarged in the middle of the screen
                // must not close an inspected Table or the Played Pile, nor drop a play being set up.
                if (besidePlayMenu) Act(_session.Cancel);
                pauseScreen.OpenHowToPlay(card);
            };
            _pointerClick = FindFirstObjectByType<InputSystemUIInputModule>().leftClick.action;
            _pointerClick.performed += OnPointerClickChanged;
            Show();
        }

        private void OnDestroy()
        {
            if (_pointerClick != null) _pointerClick.performed -= OnPointerClickChanged;
            FrameSpikeLog.GameEnded();
        }

        private void OnApplicationFocus(bool focused) => _pointerPresses.Clear();

        private void InspectPlayedPile()
        {
            if (pauseScreen.IsPaused || _session.Screen.ShowsHandoffScreen) return;
            // Reading public cards is available like card zoom, even while game intents are locked.
            if (_session.Screen.InputLocked) screenRenderer.PreviewPlayedPile();
            else Act(_session.InspectPlayedPile);
        }

        private void OnPointerClickChanged(InputAction.CallbackContext context)
        {
            Vector2 position;
            if (context.control.parent is TouchControl touch) position = touch.position.ReadValue();
            else if (context.control.device is Pointer pointer) position = pointer.position.ReadValue();
            else return;
            if (context.ReadValue<float>() > 0f)
            {
                _pointerPresses[context.control] = position;
                return;
            }
            if (!_pointerPresses.TryGetValue(context.control, out var pressed)) return;
            _pointerPresses.Remove(context.control);
            if (pauseScreen.IsPaused || EventSystem.current == null) return;
            var threshold = EventSystem.current.pixelDragThreshold;
            if ((position - pressed).sqrMagnitude >= threshold * threshold) return;
            // The Vault and the Move Log only show cards and entries, so a touch elsewhere closes them even while events play.
            screenRenderer.CloseBubblesOutside(position);
            screenRenderer.CloseCommPodDrawersOutside(position);
            if (eventPlayer.IsPlaying) return;
            // Cancel before the UI dispatches this release. Redrawing retires its pressed control,
            // so an outside click cannot also select or activate whatever was under it.
            screenRenderer.CancelSelectionOutside(position);
        }

        private void OnEnable()
        {
            speedUp.Enable();
            toggleAutoPlay.Enable();
            back.Enable();
            togglePause.Enable();
        }

        private void OnDisable()
        {
            _pointerPresses.Clear();
            speedUp.Disable();
            toggleAutoPlay.Disable();
            back.Disable();
            togglePause.Disable();
            // Leaving the scene while paused must not leave game time stopped for the next one.
            Time.timeScale = 1f;
            SetThinkingSignal(false);
            _celebration?.Stop();
        }

        private GameSetup SetupFromDeveloperSettings()
        {
            if (!DeveloperTools.Available) return new GameSetup(playerCount);
            if (!string.IsNullOrEmpty(scenario))
            {
                var named = Scenarios.Find(scenario);
                if (named != null)
                    return new GameSetup(named, openHands: openHands, autoPlay: autoPlay, aiPlayersOnly: aiPlayersOnly, logAIReasoning: logAIReasoning);
                Debug.LogWarning($"[Star Cartel] No scenario is called \"{scenario}\"; starting a shuffled game instead.");
            }
            return new GameSetup(playerCount, seed: randomSeed ? (ulong?)null : (ulong)seed, openHands: openHands, autoPlay: autoPlay,
                aiPlayersOnly: aiPlayersOnly, logAIReasoning: logAIReasoning);
        }

        private static HotSeatSession StartSession(GameSetup setup)
        {
            // Hidden AI decisions of a game of their own, so the first real ones do not pay the JIT cost.
            AIWarmUp.Run(setup.AIDifficulties);
            HotSeatSession session;
            if (setup.Scenario != null)
            {
                Debug.Log($"[Star Cartel] Starting scenario \"{setup.Scenario.Name}\": {setup.Scenario.Description}");
                session = setup.Start(0UL);
            }
            else
            {
                var seed = setup.SeedFor(GameLaunch.RandomSeed());
                if (DeveloperTools.Available)
                    Debug.Log($"[Star Cartel] Starting a {setup.PlayerCount}-player game with seed {seed}.");
                session = setup.Start(seed);
            }
            if (DeveloperTools.Available)
            {
                session.AIDecisionTimed += timing =>
                {
                    Debug.Log(timing.ToString());
                    FrameSpikeLog.AIDecided(timing);
                };
                if (setup.LogAIReasoning)
                    session.AIDecided += reasoning => Debug.Log($"[Star Cartel] AI reasoning: {reasoning.Describe()}");
            }
            session.AutoEndTurn = GameLaunch.Settings.AutoEndTurn;
            session.ActionSummaryOn = GameLaunch.Settings.ActionSummaryOn;
            session.Tips = GameLaunch.Settings.Tips;
            FrameSpikeLog.GameStarted();
            return session;
        }

        /// <summary>
        /// Stops game time while the pause menu is open. On resuming, applies the Action Summary setting before playback
        /// can offer further summaries. When idle, applies Auto end turn and Tips and draws the screen again, dropping
        /// a card left mid-drag back into place.
        /// </summary>
        private void OnPausedChanged(bool paused)
        {
            Time.timeScale = paused ? 0f : 1f;
            // The page's spinner is for a search about to run; it must not sit there over the pause menu.
            if (paused)
            {
                SetThinkingSignal(false);
                return;
            }

            _session.ActionSummaryOn = GameLaunch.Settings.ActionSummaryOn;
            if (!_session.ActionSummaryOn) screenRenderer.ClearSummaries();
            Act(() =>
            {
                TakeUpAutoEndTurn();
                _session.Tips = GameLaunch.Settings.Tips;
            });
        }

        private bool _signalledThinking;

        /// <summary>Tells the page whether an AI Player is thinking, when that changed.</summary>
        private void SetThinkingSignal(bool thinking)
        {
            if (_signalledThinking == thinking) return;
            _signalledThinking = thinking;
            GameLaunch.ThinkingSignal.Set(thinking, thinking ? screenRenderer.PromptEnd() : default);
        }

        private void TakeUpAutoEndTurn() => _session.AutoEndTurn = GameLaunch.Settings.AutoEndTurn;

        /// <summary>Leaves the game for the main menu or quits, once the pause menu confirmed it.</summary>
        private static void Leave(PauseExit exit)
        {
            if (exit == PauseExit.MainMenu) GameLaunch.ToMainMenu();
            else if (exit == PauseExit.Quit) Application.Quit();
        }

        /// <summary>Resumes the remembered setup, or starts a first match against Vex for the Tutorial Game's Human Player.</summary>
        private void PlayRealMatch()
        {
            if (eventPlayer.IsPlaying) return;
            var remembered = GameLaunch.Setup;
            GameLaunch.FadeToGame(remembered != null && !remembered.IsTutorialGame ? remembered
                : new GameSetup(playerNames: new[] { _setup.PlayerNames[0] }));
        }

        /// <summary>A new game with the same players and settings, from the winner screen.</summary>
        private void PlayAgain()
        {
            if (eventPlayer.IsPlaying) return;
            _setup = _setup.ForNextGame();
            _session = StartSession(_setup);
            screenRenderer.ResetLastMoveTagTiming();
            pauseScreen.WarnsBeforeLeaving = !_session.IsTutorialGame;
            Show();
        }

        /// <summary>
        /// On the back action (Escape) closes the pause menu or steps back in it, or else closes the enlarged card,
        /// cancels the play in progress or opens the pause menu. P opens or closes the whole pause menu, preserving the
        /// enlarged card and play in progress; while paused does nothing else. Otherwise passes the
        /// frame's time to the session unless the Handoff Screen waits, turns
        /// auto-play on or off on its action (A), speeds up the events playing on the speed-up action (Space), steps the
        /// AI Player a decision waits on when their pause is over or on the speed-up action, makes auto-play's next move
        /// when it is due, and redraws when the window is resized, since the layout depends on the canvas size.
        /// </summary>
        private void Update()
        {
            if (_session == null) return;
            // While the Pause menu is open no time passes for the game: not the Shields Window's, not the Turn Timer's.
            _session.SetPaused(pauseScreen.IsPaused);
            // The window may have been resized or the safe area changed; the screen is drawn again once no events play.
            deviceLayout.Refresh();
            // Reduce Motion may be changed on the Settings screen from the pause menu.
            if (GameLaunch.Settings.ReduceMotion != _reduceMotionApplied)
                ApplyMotion(FeedbackContext.For(_session.Screen, GameLaunch.Settings.ReduceMotion, GameLaunch.Settings.AISpeed));
            if (togglePause.WasPressedThisFrame())
            {
                pauseScreen.Toggle();
                return;
            }
            if (back.WasPressedThisFrame())
            {
                // Escape lowers a raised hand first, then dismisses the Vault Shelf, then the other open surfaces.
                if (pauseScreen.IsPaused) pauseScreen.Back();
                else if (!screenRenderer.LowerRaisedHand() && !screenRenderer.CloseVaultShelf() && !screenRenderer.CloseMoveLog() && !screenRenderer.CloseZoom()
                    && !screenRenderer.ClosePlayedPilePreview() && !screenRenderer.CloseNewestCommPodDrawer())
                {
                    if (!eventPlayer.IsPlaying && _session.Screen.CanCancel) Act(_session.Cancel);
                    else pauseScreen.Back();
                }
                return;
            }
            if (pauseScreen.IsPaused) return;
            // Holding the key speeds up the AI Players and the playback; the session decides what that means.
            // A tap that goes down and up between two frames is still a brief hold: the frame it went down counts as held.
            _session.SetSpeedUpHeld(speedUp.IsPressed() || speedUp.WasPressedThisFrame());
            if (!_session.Screen.ShowsHandoffScreen) PassTime();
            ShowAIStepProgress();
            if (DeveloperTools.Available && toggleAutoPlay.WasPressedThisFrame())
            {
                _autoPlaying = !_autoPlaying;
                Debug.Log($"[Star Cartel] Auto-play {(_autoPlaying ? "on" : "off")}.");
                if (!eventPlayer.IsPlaying) Show();
            }
            if (eventPlayer.IsPlaying)
            {
                if (_session.Screen.Playback != _playbackSpeed)
                {
                    _playbackSpeed = _session.Screen.Playback;
                    eventPlayer.SetSpeed(_playbackSpeed);
                }
                return;
            }

            // The Handoff Screen waits for the Action Summary of a steal the viewer let through (hot-seat): once it is closed, or
            // there is none to read, the screen goes on.
            if (_session.Screen.HoldsForActionSummary && screenRenderer.ActionSummaryIdle)
            {
                Act(_session.CloseActionSummary);
                return;
            }

            if (_session.Screen.AIStepDue && _session.Screen.AIThinking)
            {
                // The thinking label was drawn last frame; the search freezes the screen, so it starts only now.
                Act(_session.StepAI);
                SetThinkingSignal(false);
            }
            else if (_session.Screen.AIStepDue && (_session.Screen.AIStepInstant || Time.unscaledTime >= _nextAIStep))
            {
                var thinking = false;
                Act(() => thinking = _session.BeginAIThinking());
                if (thinking) SetThinkingSignal(true);
                else Act(_session.StepAI);
            }
            else if (_autoPlaying && !_session.Screen.AIStepDue && Time.unscaledTime >= _nextAutoPlay) AutoPlay();
            else if (new Vector2Int(Screen.width, Screen.height) != _drawnForScreenSize || deviceLayout.Version != _drawnForLayout
                     || deviceLayout.SafeArea.rect.size != _drawnForAreaSize || Tokens.Type.ScaleVersion != _drawnForTextSize) Redraw();
        }

        /// <summary>
        /// Reports this frame's unscaled time to the session. While only the time left changes (the Shields Window's time
        /// bar, the Turn Timer) only that is redrawn; once the time runs out and something is played the screen is drawn
        /// again.
        /// </summary>
        private void PassTime()
        {
            var before = _session.Screen;
            // The frame that drew a timed Shields Window is not counted: its length is the drawing's, and the window must
            // not lose time to the drawing of itself.
            var drawingOfTheWindow = before.ShieldsWindowTimeLimit != null && Time.frameCount - _lastDrawFrame == 1;
            if (!drawingOfTheWindow) _session.TimePassed(Time.unscaledDeltaTime);
            var after = _session.Screen;
            if (ReferenceEquals(before, after) || eventPlayer.IsPlaying) return;
            var onlyTimePassed = after.EventsToPlay.Count == 0 && !after.ShowsHandoffScreen && after.Rejection == before.Rejection
                && after.Viewer == before.Viewer && after.Panel == before.Panel && after.Tip == before.Tip;
            if (onlyTimePassed) screenRenderer.ShowTimeLeft(after);
            else Show();
        }

        /// <summary>
        /// Auto-play's next move: plays again from the winner screen, and otherwise one intent. Turns auto-play off with an
        /// error when it finds nothing to do, the session ignores its intent or GameCore refuses its move, which would mean
        /// the UI is stuck or broken.
        /// </summary>
        private void AutoPlay()
        {
            var before = _session.Screen;
            if (before.WinnerScreen != null)
            {
                PlayAgain();
                return;
            }

            var acted = false;
            Act(() => acted = _autoPlayer.Step(_session));
            var after = _session.Screen;
            var problem = !acted ? $"auto-play found nothing to do; prompt \"{after.Prompt}\""
                : ReferenceEquals(before, after) ? $"the session ignored auto-play's intent; prompt \"{after.Prompt}\""
                : after.Rejection != null && before.Rejection == null ? $"GameCore refused auto-play's move: {after.Rejection}"
                : null;
            if (problem == null) return;
            Debug.LogError($"[Star Cartel] Auto-play stopped: {problem}");
            _autoPlaying = false;
            Show();
        }

        /// <summary>
        /// Passes an intent to the session and shows the outcome; nothing while events play, which the session would
        /// ignore anyway, or while the game is paused.
        /// </summary>
        private void Act(Action intent)
        {
            if (eventPlayer.IsPlaying || pauseScreen.IsPaused) return;
            intent();
            // A clicked button stays selected; a key that submits it must not repeat the intent once events have played.
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            Show();
        }

        /// <summary>
        /// Like <see cref="Act"/> for a change of the Hand order or Auto-sort, which is also welcome while events play: the
        /// hand alone is drawn again then, so the events carry on over it.
        /// </summary>
        private void ActOnHand(Action intent)
        {
            if (!eventPlayer.IsPlaying) { Act(intent); return; }
            if (pauseScreen.IsPaused) return;
            var before = _session.Screen;
            intent();
            if (!ReferenceEquals(before, _session.Screen)) screenRenderer.RedrawHand(_session.Screen);
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        }

        /// <summary>Draws the screen again for a new window size, keeping the AI Player's pause where it was.</summary>
        private void Redraw()
        {
            var nextAIStep = _nextAIStep;
            Show();
            _nextAIStep = nextAIStep;
            ShowAIStepProgress();
        }

        /// <summary>Draws the screen, then plays its events over it; once they are played the session unlocks input and the screen is drawn again.</summary>
        private void Show()
        {
            // The areas' sizes are read while drawing, so the canvas is brought up to date when the window or the layout changed
            // since the last draw (and on the first). Between two steps nothing moves an area, and rebuilding every text mesh and layout
            // synchronously at each step is what made a step hitch.
            var sizeChanged = _drawnForScreenSize != new Vector2Int(Screen.width, Screen.height) || _drawnForLayout != deviceLayout.Version
                || _drawnForAreaSize != deviceLayout.SafeArea.rect.size
                || _drawnForTextSize != Tokens.Type.ScaleVersion;
            _drawnForTextSize = Tokens.Type.ScaleVersion;
            _drawnForScreenSize = new Vector2Int(Screen.width, Screen.height);
            _drawnForLayout = deviceLayout.Version;
            _drawnForAreaSize = deviceLayout.SafeArea.rect.size;
            screenRenderer.OneCommPodAtATime = deviceLayout.Layout == ScreenLayout.Portrait;
            if (sizeChanged)
                using (FrameSpikeLog.Measure(FramePart.Canvas)) Canvas.ForceUpdateCanvases();
            _lastDrawFrame = Time.frameCount;
            var screen = _session.Screen;
            RememberTip(screen);
            // The Payment Ledger goes when no payer is awaited any more and no payment plays, or the game is hidden or over.
            if (!eventPlayer.IsPlaying && screen.EventsToPlay.Count == 0 && screen.Ledger == null)
                eventPlayer.DismissPayment();
            var feedback = FeedbackContext.For(screen, GameLaunch.Settings.ReduceMotion, GameLaunch.Settings.AISpeed);
            ApplyMotion(feedback);
            AudioService.PlayMusic(screen.WinnerScreen != null || screen.TutorialComplete ? MusicTrack.VictoryJingle : MusicTrack.GameLoop);
            screenRenderer.SpeedUpHintText = SpeedUpHint.Text(speedUp.GetBindingDisplayString(), Application.isMobilePlatform);
            using (FrameSpikeLog.Measure(FramePart.Render)) screenRenderer.Render(screen, _autoPlaying);
            eventPlayer.HidePaidCards();
            Celebrate(screen, feedback);
            // Auto-play waits a moment on each new screen, and longer on the winner screen.
            _nextAutoPlay = Time.unscaledTime + (screen.WinnerScreen != null ? autoPlayRestartDelay : autoPlayInterval);
            var aiStepDelay = GameLaunch.Settings.AIStepDelay;
            _nextAIStep = Time.unscaledTime + aiStepDelay;
            ShowAIStepProgress();
            if (screen.EventsToPlay.Count > 0 && !eventPlayer.IsPlaying)
            {
                CountAITurns(screen);
                eventPlayer.Play(screen, speedUp.GetBindingDisplayString(), aiStepDelay, feedback, OnPlaybackFinished);
            }
        }

        private Tip? _lastTip;

        /// <summary>A Tip that just showed is seen for good: the settings are saved, so it is not shown again in another run.</summary>
        private void RememberTip(ScreenModel screen)
        {
            if (screen.Tip == _lastTip) return;
            _lastTip = screen.Tip;
            if (_lastTip != null) GameLaunch.SaveSettings();
        }

        private void ShowAIStepProgress() =>
            screenRenderer.ShowAIStepProgress(_nextAIStep - Time.unscaledTime, GameLaunch.Settings.AIStepDelay);

        /// <summary>Tells the frame-spike log (development builds) about each AI Player's turn that starts in <paramref name="screen"/>'s events.</summary>
        private void CountAITurns(ScreenModel screen)
        {
            if (!DeveloperTools.Available) return;
            foreach (var gameEvent in screen.EventsToPlay)
                if (gameEvent is TurnStarted started && _setup.Seats[started.Player.Index] == SeatKind.AIPlayer)
                    FrameSpikeLog.AITurnStarted();
        }

        /// <summary>
        /// Plays the winner screen's celebration once as it appears (the cues are Feedback's, Reduce Motion included) and
        /// clears it away when the next game starts. Redrawing the winner screen, for a resized window, does not replay it.
        /// </summary>
        private void Celebrate(ScreenModel screen, FeedbackContext feedback)
        {
            if (screen.WinnerScreen == null)
            {
                if (_celebrated) _celebration?.Stop();
                _celebrated = false;
                return;
            }
            if (_celebrated) return;
            _celebrated = true;
            FrameSpikeLog.GameEnded();
            _celebration ??= new GameEffects(screenRenderer);
            var cues = Feedback.ForWinnerScreen(screen.WinnerScreen, feedback);
            AudioService.Play(cues);
            _celebration.Celebrate(cues);
        }

        /// <summary>Makes the hand sway and the card illustrations drift, or not, as Reduce Motion says.</summary>
        private void ApplyMotion(FeedbackContext feedback)
        {
            _reduceMotionApplied = feedback.ReduceMotion;
            screenRenderer.HandSways = Feedback.HandSways(feedback);
            screenRenderer.ReduceMotion = feedback.ReduceMotion;
            CardIllustration.MotionEnabled = !feedback.ReduceMotion;
        }

        private void OnPlaybackFinished()
        {
            TakeUpAutoEndTurn();
            screenRenderer.OfferSummaries(_session.Screen);
            _session.PlaybackFinished();
            Show();
        }
    }
}
