using System;
using StarCartel.Interaction;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace StarCartel.Presentation
{
    /// <summary>Marks a string field that names one of the <see cref="Scenarios"/>; the inspector shows it as a list.</summary>
    public sealed class ScenarioNameAttribute : PropertyAttribute { }

    /// <summary>
    /// Runs a hot-seat game on the Game scene: starts a <see cref="HotSeatSession"/> from the developer settings, forwards
    /// the player's input to it as intents and hands every new <see cref="ScreenModel"/> to the <see cref="ScreenRenderer"/>.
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

        [Header("Scene")]
        [SerializeField] private ScreenRenderer screenRenderer;
        [SerializeField] private Button endTurnButton;

        private HotSeatSession _session;
        private Vector2Int _drawnForScreenSize;

        private void Start()
        {
            _session = CreateSession();
            endTurnButton.onClick.AddListener(() => Act(_session.EndTurn));
            screenRenderer.CardClicked += ClickCard;
            screenRenderer.PlayChosen += index => Act(() => _session.ChoosePlay(index));
            screenRenderer.SystemChosen += system => Act(() => _session.SelectSystem(system));
            screenRenderer.Confirmed += () => Act(_session.Confirm);
            screenRenderer.Cancelled += () => Act(_session.Cancel);
            Show();
        }

        private HotSeatSession CreateSession()
        {
            if (!string.IsNullOrEmpty(scenario))
            {
                var named = Scenarios.Find(scenario);
                if (named != null)
                {
                    Debug.Log($"[Star Cartel] Starting scenario \"{named.Name}\": {named.Description}");
                    return HotSeatSession.Start(named);
                }
                Debug.LogWarning($"[Star Cartel] No scenario is called \"{scenario}\"; starting a shuffled game instead.");
            }

            var gameSeed = randomSeed ? (ulong)DateTime.Now.Ticks : (ulong)seed;
            Debug.Log($"[Star Cartel] Starting a {playerCount}-player game with seed {gameSeed}.");
            return HotSeatSession.Start(playerCount, gameSeed);
        }

        /// <summary>
        /// Cancels the play in progress on the UI Cancel action (Escape), and redraws when the window is resized, since
        /// the layout depends on the canvas size.
        /// </summary>
        private void Update()
        {
            if (_session == null) return;
            var module = EventSystem.current != null ? EventSystem.current.currentInputModule as InputSystemUIInputModule : null;
            if (module != null && module.cancel != null && module.cancel.action.WasPressedThisFrame() && _session.Screen.CanCancel)
                Act(_session.Cancel);
            else if (new Vector2Int(Screen.width, Screen.height) != _drawnForScreenSize) Show();
        }

        /// <summary>A click on a card chooses it to discard while a discard is open, and selects it to play otherwise.</summary>
        private void ClickCard(int cardId)
        {
            if (_session.Screen.Panel == DecisionPanel.Discard) Act(() => _session.ToggleCard(cardId));
            else Act(() => _session.SelectCard(cardId));
        }

        private void Act(Action intent)
        {
            intent();
            Show();
        }

        private void Show()
        {
            // Events are not animated yet, so they count as played as soon as they arrive.
            if (_session.Screen.InputLocked) _session.PlaybackFinished();
            _drawnForScreenSize = new Vector2Int(Screen.width, Screen.height);
            Canvas.ForceUpdateCanvases();
            screenRenderer.Render(_session.Screen);
        }
    }
}
