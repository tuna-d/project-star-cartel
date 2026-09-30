using System;
using StarCartel.Interaction;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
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

        [Header("Scene")]
        [SerializeField] private ScreenRenderer screenRenderer;
        [SerializeField] private EventPlayer eventPlayer;
        [SerializeField] private Button endTurnButton;

        [Header("Input")]
        [Tooltip("Plays the events playing faster; pressed again, skips them.")]
        [SerializeField] private InputAction speedUp = new InputAction("Speed up", InputActionType.Button, "<Keyboard>/space");

        private GameSetup _setup;
        private HotSeatSession _session;
        private Vector2Int _drawnForScreenSize;

        private void Start()
        {
            _setup = GameLaunch.Setup ?? SetupFromDeveloperSettings();
            _session = StartSession(_setup);
            endTurnButton.onClick.AddListener(() => Act(_session.EndTurn));
            screenRenderer.CardClicked += cardId => Act(() => _session.ClickCard(cardId));
            screenRenderer.PlayChosen += index => Act(() => _session.ChoosePlay(index));
            screenRenderer.SystemChosen += system => Act(() => _session.SelectSystem(system));
            screenRenderer.PlayerChosen += player => Act(() => _session.SelectPlayer(player));
            screenRenderer.Confirmed += () => Act(_session.Confirm);
            screenRenderer.Cancelled += () => Act(_session.Cancel);
            screenRenderer.ActionAccepted += () => Act(_session.AcceptAction);
            screenRenderer.ShieldsRaised += () => Act(_session.RaiseShields);
            screenRenderer.HandoffConfirmed += () => Act(_session.ConfirmHandoff);
            screenRenderer.PlayerInspected += player => Act(() => _session.InspectPlayer(player));
            screenRenderer.InspectionClosed += () => Act(_session.CloseInspection);
            screenRenderer.PlayAgainChosen += PlayAgain;
            screenRenderer.MainMenuChosen += GameLaunch.ToMainMenu;
            Show();
        }

        private void OnEnable() => speedUp.Enable();

        private void OnDisable() => speedUp.Disable();

        private GameSetup SetupFromDeveloperSettings()
        {
            if (!string.IsNullOrEmpty(scenario))
            {
                var named = Scenarios.Find(scenario);
                if (named != null) return new GameSetup(named, openHands: openHands);
                Debug.LogWarning($"[Star Cartel] No scenario is called \"{scenario}\"; starting a shuffled game instead.");
            }
            return new GameSetup(playerCount, seed: randomSeed ? (ulong?)null : (ulong)seed, openHands: openHands);
        }

        private static HotSeatSession StartSession(GameSetup setup)
        {
            if (setup.Scenario != null)
            {
                Debug.Log($"[Star Cartel] Starting scenario \"{setup.Scenario.Name}\": {setup.Scenario.Description}");
                return setup.Start(0UL);
            }

            var seed = setup.SeedFor(GameLaunch.RandomSeed());
            Debug.Log($"[Star Cartel] Starting a {setup.PlayerCount}-player game with seed {seed}.");
            return setup.Start(seed);
        }

        /// <summary>A new game with the same players and settings, from the winner screen.</summary>
        private void PlayAgain()
        {
            if (eventPlayer.IsPlaying) return;
            _session = StartSession(_setup);
            Show();
        }

        /// <summary>
        /// Speeds up the events playing on the speed-up action (Space), cancels the play in progress on the UI Cancel
        /// action (Escape), and redraws when the window is resized, since the layout depends on the canvas size.
        /// </summary>
        private void Update()
        {
            if (_session == null) return;
            if (eventPlayer.IsPlaying)
            {
                if (speedUp.WasPressedThisFrame())
                {
                    _session.SpeedUpPlayback();
                    eventPlayer.SetSpeed(_session.Screen.Playback);
                }
                return;
            }

            var module = EventSystem.current != null ? EventSystem.current.currentInputModule as InputSystemUIInputModule : null;
            if (module != null && module.cancel != null && module.cancel.action.WasPressedThisFrame())
                Act(_session.Cancel);
            else if (new Vector2Int(Screen.width, Screen.height) != _drawnForScreenSize) Show();
        }

        /// <summary>Passes an intent to the session and shows the outcome; nothing while events play, which the session would ignore anyway.</summary>
        private void Act(Action intent)
        {
            if (eventPlayer.IsPlaying) return;
            intent();
            // A clicked button stays selected; a key that submits it must not repeat the intent once events have played.
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            Show();
        }

        /// <summary>Draws the screen, then plays its events over it; once they are played the session unlocks input and the screen is drawn again.</summary>
        private void Show()
        {
            _drawnForScreenSize = new Vector2Int(Screen.width, Screen.height);
            Canvas.ForceUpdateCanvases();
            var screen = _session.Screen;
            screenRenderer.Render(screen);
            if (screen.InputLocked && !eventPlayer.IsPlaying)
                eventPlayer.Play(screen, speedUp.GetBindingDisplayString(), OnPlaybackFinished);
        }

        private void OnPlaybackFinished()
        {
            _session.PlaybackFinished();
            Show();
        }
    }
}
