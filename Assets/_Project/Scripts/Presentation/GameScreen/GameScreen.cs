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
    /// Runs a hot-seat game on the Game scene: starts a <see cref="HotSeatSession"/> from the developer settings, forwards
    /// the player's input to it as intents, hands every new <see cref="ScreenModel"/> to the <see cref="ScreenRenderer"/>
    /// and has the <see cref="EventPlayer"/> play its events, reporting back when they are played.
    /// </summary>
    public sealed class GameScreen : MonoBehaviour
    {
        [Header("Developer settings")]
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

        private HotSeatSession _session;
        private Vector2Int _drawnForScreenSize;

        private void Start()
        {
            _session = CreateSession();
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
            Show();
        }

        private void OnEnable() => speedUp.Enable();

        private void OnDisable() => speedUp.Disable();

        private HotSeatSession CreateSession()
        {
            if (!string.IsNullOrEmpty(scenario))
            {
                var named = Scenarios.Find(scenario);
                if (named != null)
                {
                    Debug.Log($"[Star Cartel] Starting scenario \"{named.Name}\": {named.Description}");
                    return HotSeatSession.Start(named, openHands: openHands);
                }
                Debug.LogWarning($"[Star Cartel] No scenario is called \"{scenario}\"; starting a shuffled game instead.");
            }

            var gameSeed = randomSeed ? (ulong)DateTime.Now.Ticks : (ulong)seed;
            Debug.Log($"[Star Cartel] Starting a {playerCount}-player game with seed {gameSeed}.");
            return HotSeatSession.Start(playerCount, gameSeed, openHands: openHands);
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
