using System.Collections;
using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;
using StarCartel.Presentation;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace StarCartel.Tests
{
    /// <summary>The pause menu on the Game scene and the Settings screen on the MainMenu scene, with a simulated mouse and keyboard.</summary>
    public class PauseMenuScreenTests : PlayModeInputFixture
    {
        private Mouse _mouse;
        private Keyboard _keyboard;

        [UnityTest]
        public IEnumerator EscapeClosesTheVaultShelfBeforeOpeningPause()
        {
            GameLaunch.Setup = new GameSetup(2, seed: 7UL);
            yield return Open(GameLaunch.GameScene);
            yield return FinishPlayback();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var vault = renderer.VaultOf(renderer.Viewer);
            yield return Click((RectTransform)vault.Find(VaultBubble.CrystalName));
            var shelf = vault.GetComponent<VaultBubble>();
            var pause = Object.FindFirstObjectByType<PauseScreen>();
            Assert.IsTrue(shelf.IsOpen);

            yield return Tap(_keyboard.escapeKey);
            Assert.IsFalse(shelf.IsOpen);
            Assert.IsFalse(pause.IsPaused);

            yield return Tap(_keyboard.escapeKey);
            Assert.IsTrue(pause.IsPaused);
        }

        [UnityTest]
        public IEnumerator PauseAndItsPages_UseTheLedgerGlass()
        {
            yield return Open(GameLaunch.GameScene);
            yield return Tap(_keyboard.pKey);
            AssertModalGlass("Pause");
            yield return Click("SETTINGS");
            AssertModalGlass("Settings");
            yield return Click("BACK");
            yield return Click("HOW TO PLAY");
            AssertModalGlass("How to Play");
            yield return Tap(_keyboard.escapeKey);
            yield return Click("MAIN MENU");
            AssertModalGlass("Pause");
        }

        private static void AssertModalGlass(string name)
        {
            var panel = Object.FindObjectsByType<RectTransform>(FindObjectsSortMode.None)
                .Single(t => t.gameObject.activeInHierarchy && t.name == name && t.parent.name == "Pause page");
            Assert.IsNull(panel.GetComponent<Image>(), "No flat panel behind the glass.");
            var glass = panel.Find("Glass");
            Assert.IsNotNull(glass, name + " uses the shared glass.");
            Assert.AreSame(Surfaces.LedgerGlass, glass.GetComponent<Image>().sprite);
            Assert.IsNotNull(panel.Find("Glass rim"));
            Assert.IsNotNull(panel.Find("Glass sheen"));
            Assert.IsNotNull(panel.Find("Glass top edge"));
            Assert.IsNotNull(panel.Find("Glass shadow"));
        }

        [TearDown]
        public void ForgetSetup()
        {
            GameLaunch.Setup = null;
            GameLaunch.Capabilities = PlatformCapabilities.Windows;
        }

        [UnityTest]
        public IEnumerator HowItWorks_OnAnEnlargedBounty_OpensItsPage_AndEscapeResumes()
        {
            yield return OpenBountyExplanation();
            yield return Tap(_keyboard.escapeKey);
            AssertReturnedToGame();
        }

        [UnityTest]
        public IEnumerator HowItWorks_BesideASelectedCardsPlayMenu_ClosesTheSelectionBeforeResuming()
        {
            GameLaunch.Setup = new GameSetup(Scenarios.Find(Scenarios.ActionsToPlay));
            yield return Open(GameLaunch.GameScene);
            yield return FinishPlayback();
            var card = Object.FindObjectsByType<CardView>(FindObjectsSortMode.None)
                .First(view => view.isActiveAndEnabled && view.Definition.Id == "action.bounty" && view.GetComponent<CardPointer>() != null);
            yield return Click((RectTransform)card.transform);
            yield return new WaitForSecondsRealtime(0.35f);
            Assert.IsTrue(ShowsBountyPlay());
            yield return Click("HOW IT WORKS");
            Assert.IsTrue(Shows("9 / 14"));
            yield return Tap(_keyboard.escapeKey);
            AssertReturnedToGame();
            Assert.IsFalse(ShowsBountyPlay() || Shows("HOW IT WORKS"));
        }

        [UnityTest]
        public IEnumerator HowItWorks_BesideASelectedCardsPlayMenu_StandsAboveTheHand()
        {
            GameLaunch.Setup = new GameSetup(Scenarios.Find(Scenarios.ActionsToPlay));
            yield return Open(GameLaunch.GameScene);
            yield return FinishPlayback();
            var card = Object.FindObjectsByType<CardView>(FindObjectsSortMode.None)
                .First(view => view.isActiveAndEnabled && view.Definition.Id == "action.bounty" && view.GetComponent<CardPointer>() != null);
            var hand = (RectTransform)card.transform.parent;
            yield return Click((RectTransform)card.transform);
            yield return new WaitForSecondsRealtime(0.35f);

            var button = (RectTransform)HowItWorksButtons().Single().transform;
            var corners = new Vector3[4];
            button.GetWorldCorners(corners);
            var buttonBottom = corners[0].y;
            hand.GetWorldCorners(corners);
            Assert.GreaterOrEqual(buttonBottom, corners[1].y, "The HOW IT WORKS button covers nothing in the hand.");
        }

        [UnityTest]
        public IEnumerator HowItWorks_OnACardEnlargedInTheMiddle_KeepsTheSelection()
        {
            GameLaunch.Setup = new GameSetup(Scenarios.Find(Scenarios.ActionsToPlay));
            yield return Open(GameLaunch.GameScene);
            yield return FinishPlayback();
            yield return Click((RectTransform)HandBounty().transform);
            yield return new WaitForSecondsRealtime(0.35f);
            yield return Click((RectTransform)HandBounty().transform, _mouse.rightButton);
            Assert.IsTrue(Object.FindFirstObjectByType<CardZoom>().IsOpen);

            var middle = HowItWorksButtons().Single(b => b.GetComponentsInParent<Transform>().Any(t => t.name == "Backdrop"));
            yield return Click((RectTransform)middle.transform);
            Assert.IsTrue(Shows("9 / 14"));
            yield return Tap(_keyboard.escapeKey);
            AssertReturnedToGame();
            Assert.IsTrue(ShowsBountyPlay(), "Only the play menu's own HOW IT WORKS gives up the selection.");
        }

        /// <summary>The Bounty in the hand as drawn now; selecting a card redraws the hand.</summary>
        private static CardView HandBounty() => Object.FindObjectsByType<CardView>(FindObjectsSortMode.None)
            .First(view => view.isActiveAndEnabled && view.Definition.Id == "action.bounty" && view.GetComponent<CardPointer>() != null);

        private static Button[] HowItWorksButtons() => Object.FindObjectsByType<Button>(FindObjectsSortMode.None)
            .Where(b => b.isActiveAndEnabled && b.LabelText() == "HOW IT WORKS").ToArray();

        private static bool ShowsBountyPlay() => Object.FindObjectsByType<TMP_Text>(FindObjectsSortMode.None)
            .Any(label => label.isActiveAndEnabled && label.text.StartsWith("Charge a player "));

        [UnityTest]
        public IEnumerator HowItWorks_IsAvailableOnTheTable_AndInACommPod()
        {
            GameLaunch.Setup = new GameSetup(Scenarios.Find(Scenarios.TablesInPlay));
            yield return Open(GameLaunch.GameScene);
            yield return FinishPlayback();
            // The viewer's Planets lie face up in the column of their Planet Group on the Holo Floor.
            var node = Object.FindFirstObjectByType<ScreenRenderer>().FloorColumns[0];
            UnityEngine.EventSystems.ExecuteEvents.Execute(node.gameObject,
                new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current), UnityEngine.EventSystems.ExecuteEvents.pointerClickHandler);
            yield return null;
            var table = Object.FindObjectsByType<CardView>(FindObjectsSortMode.None)
                .First(card => card.isActiveAndEnabled && card.Definition.Id == "planet.orion"
                    && card.GetComponent<CardPointer>() != null && card.GetComponentsInParent<Transform>().Any(t => t.name == "Table"));
            yield return ExplainPlanet((RectTransform)table.transform);

            Object.FindFirstObjectByType<ScreenRenderer>().ToggleCommPod(new PlayerId(1));
            yield return null;
            var opponent = Object.FindObjectsByType<CardPointer>(FindObjectsSortMode.None)
                .First(pointer => pointer.isActiveAndEnabled && pointer.GetComponent<CardView>() == null
                    && pointer.name.StartsWith("planet.lyra#"));
            yield return ExplainPlanet((RectTransform)opponent.transform);
        }

        [UnityTest]
        public IEnumerator HowItWorks_IsAvailableInThePlayedPile()
        {
            GameLaunch.Setup = new GameSetup(Scenarios.Find(Scenarios.PaymentDue));
            yield return Open(GameLaunch.GameScene);
            yield return FinishPlayback();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            yield return Click(renderer.PlayedPile);
            var card = renderer.OverlayArea.GetComponentsInChildren<CardView>().Last();
            yield return Click((RectTransform)card.transform, _mouse.rightButton);
            Assert.IsTrue(Shows("HOW IT WORKS"));
            yield return Click("HOW IT WORKS");
            Assert.IsTrue(Shows("9 / 14"));
            yield return Tap(_keyboard.escapeKey);
            AssertReturnedToGame();
        }

        private IEnumerator ExplainPlanet(RectTransform card)
        {
            // The top edge stays visible when Planets are fanned over each other.
            Set(_mouse.position, RectTransformUtility.WorldToScreenPoint(null,
                card.TransformPoint(new Vector2(card.rect.center.x, card.rect.yMax - 10f))));
            yield return null;
            Press(_mouse.rightButton);
            yield return null;
            Release(_mouse.rightButton);
            yield return null;
            Assert.IsTrue(Shows("HOW IT WORKS"), "for " + card.name + " in " + card.parent.name + " at " + _mouse.position.ReadValue());
            yield return Click("HOW IT WORKS");
            Assert.IsTrue(Shows("3 / 6"));
            Assert.AreEqual(0f, Time.timeScale);
            yield return Tap(_keyboard.escapeKey);
            Assert.IsFalse(Object.FindFirstObjectByType<CardZoom>().IsOpen);
            Assert.AreEqual(1f, Time.timeScale);
        }

        [UnityTest]
        public IEnumerator HowItWorks_OnAnEnlargedBounty_TheXResumes_AndSampleCardsNeverEnlarge()
        {
            yield return OpenBountyExplanation();
            var sample = Object.FindObjectsByType<CardView>(FindObjectsSortMode.None)
                .Single(card => card.isActiveAndEnabled && card.name == "Card action.bounty");
            yield return Click((RectTransform)sample.transform, _mouse.rightButton);
            Assert.IsFalse(Object.FindFirstObjectByType<CardZoom>().IsOpen);
            Assert.IsFalse(Shows("HOW IT WORKS"));
            Assert.IsTrue(Shows("9 / 14"));
            yield return Click("X");
            AssertReturnedToGame();
        }

        private IEnumerator OpenBountyExplanation()
        {
            GameLaunch.Setup = new GameSetup(Scenarios.Find(Scenarios.ActionsToPlay));
            yield return Open(GameLaunch.GameScene);
            yield return FinishPlayback();
            var card = Object.FindObjectsByType<CardView>(FindObjectsSortMode.None)
                .First(view => view.isActiveAndEnabled && view.Definition.Id == "action.bounty" && view.GetComponent<CardPointer>() != null);
            yield return Click((RectTransform)card.transform, _mouse.rightButton);
            Assert.IsTrue(Object.FindFirstObjectByType<CardZoom>().IsOpen);
            Assert.IsTrue(Shows("HOW IT WORKS"));
            yield return Click("HOW IT WORKS");
            Assert.IsFalse(Object.FindFirstObjectByType<CardZoom>().IsOpen);
            Assert.IsTrue(Shows("9 / 14") && Shows("Bounty"));
            Assert.IsTrue(Object.FindFirstObjectByType<PauseScreen>().IsPaused);
            Assert.AreEqual(0f, Time.timeScale);
        }

        private static void AssertReturnedToGame()
        {
            Assert.IsFalse(Shows("9 / 14") || Shows("PAUSED"));
            Assert.IsFalse(Object.FindFirstObjectByType<CardZoom>().IsOpen);
            Assert.IsFalse(Object.FindFirstObjectByType<PauseScreen>().IsPaused);
            Assert.AreEqual(1f, Time.timeScale);
        }

        [UnityTest]
        public IEnumerator P_PausesTheGame_AndResumesIt()
        {
            yield return Open(GameLaunch.GameScene);

            yield return Tap(_keyboard.pKey);
            Assert.IsTrue(Shows("PAUSED"));
            Assert.AreEqual(0f, Time.timeScale);

            yield return Tap(_keyboard.pKey);
            Assert.IsFalse(Object.FindFirstObjectByType<PauseScreen>().IsPaused);
            Assert.IsFalse(Shows("PAUSED"));
            Assert.AreEqual(1f, Time.timeScale);
        }

        [UnityTest]
        public IEnumerator P_ResumesFromEveryPauseSubpage()
        {
            yield return Open(GameLaunch.GameScene);
            var pages = new[]
            {
                (button: "SETTINGS", marker: "AI SPEED"),
                (button: "HOW TO PLAY", marker: "1 / 6"),
                (button: "MAIN MENU", marker: "MAIN MENU?"),
                (button: "QUIT", marker: "QUIT?")
            };
            foreach (var page in pages)
            {
                yield return Tap(_keyboard.pKey);
                yield return Click(page.button);
                Assert.IsTrue(Shows(page.marker));
                Assert.AreEqual(0f, Time.timeScale);

                yield return Tap(_keyboard.pKey);
                Assert.IsFalse(Object.FindFirstObjectByType<PauseScreen>().IsPaused);
                Assert.IsFalse(Shows(page.marker) || Shows("PAUSED"));
                Assert.AreEqual(1f, Time.timeScale);
                Assert.AreEqual(GameLaunch.GameScene, SceneManager.GetActiveScene().name);
            }
        }

        [UnityTest]
        public IEnumerator P_KeepsTheEnlargedCardOpen_WhilePausingAndResuming()
        {
            GameLaunch.Setup = new GameSetup(Scenarios.Find(Scenarios.ActionsToPlay));
            yield return Open(GameLaunch.GameScene);
            yield return FinishPlayback();
            yield return Click((RectTransform)HandBounty().transform, _mouse.rightButton);
            var zoom = Object.FindFirstObjectByType<CardZoom>();
            Assert.IsTrue(zoom.IsOpen);

            yield return Tap(_keyboard.pKey);
            Assert.IsTrue(Shows("PAUSED"));
            Assert.AreEqual(0f, Time.timeScale);
            Assert.IsTrue(zoom.IsOpen, "P leaves the enlarged card open behind the pause menu.");

            yield return Tap(_keyboard.pKey);
            Assert.IsFalse(Object.FindFirstObjectByType<PauseScreen>().IsPaused);
            Assert.AreEqual(1f, Time.timeScale);
            Assert.IsTrue(zoom.IsOpen);

            yield return Tap(_keyboard.escapeKey);
            Assert.IsFalse(zoom.IsOpen, "Escape still closes the enlarged card before pausing.");
            Assert.IsFalse(Object.FindFirstObjectByType<PauseScreen>().IsPaused);
        }

        [UnityTest]
        public IEnumerator P_KeepsThePlayInProgress_AndEscapeStillCancelsIt()
        {
            GameLaunch.Setup = new GameSetup(Scenarios.Find(Scenarios.ActionsToPlay));
            yield return Open(GameLaunch.GameScene);
            yield return FinishPlayback();
            yield return Click((RectTransform)HandBounty().transform);
            yield return new WaitForSecondsRealtime(0.35f);
            Assert.IsTrue(ShowsBountyPlay());
            var charge = Object.FindObjectsByType<Button>(FindObjectsSortMode.None)
                .Single(button => button.isActiveAndEnabled
                    && button.LabelText()?.StartsWith("Charge a player ") == true);
            yield return Click((RectTransform)charge.transform);
            Assert.IsTrue(Shows("Choose a player"));

            yield return Tap(_keyboard.pKey);
            Assert.IsTrue(Shows("PAUSED"));
            Assert.AreEqual(0f, Time.timeScale);
            Assert.IsTrue(Shows("Choose a player"), "P preserves the play's pending target selection.");

            yield return Tap(_keyboard.pKey);
            Assert.IsFalse(Object.FindFirstObjectByType<PauseScreen>().IsPaused);
            Assert.AreEqual(1f, Time.timeScale);
            Assert.IsTrue(Shows("Choose a player"));

            yield return Tap(_keyboard.escapeKey);
            Assert.IsFalse(Shows("Choose a player") || ShowsBountyPlay(), "Escape still cancels the play before pausing.");
            Assert.IsFalse(Object.FindFirstObjectByType<PauseScreen>().IsPaused);
        }

        [UnityTest]
        public IEnumerator Escape_PausesTheGame_AndClosesThePauseMenuAgain()
        {
            yield return Open(GameLaunch.GameScene);

            yield return Tap(_keyboard.escapeKey);
            Assert.IsTrue(Shows("PAUSED"), "Escape opens the pause menu.");
            Assert.AreEqual(0f, Time.timeScale, "Nothing moves in the game while it is paused.");

            yield return Tap(_keyboard.escapeKey);
            Assert.IsFalse(Shows("PAUSED"), "Escape closes the pause menu again.");
            Assert.AreEqual(1f, Time.timeScale);
        }

        [UnityTest]
        public IEnumerator PausingDuringTheDeal_FreezesCardFlights_AndResumingContinuesThem()
        {
            GameLaunch.Setup = new GameSetup(2, seed: 7UL);
            yield return Open(GameLaunch.GameScene);
            var playback = Object.FindFirstObjectByType<EventPlayer>();
            Assert.IsTrue(playback.IsPlaying);
            yield return Tap(_keyboard.pKey);
            var flightLayer = playback.transform.Find("Flights");
            var flights = flightLayer.Cast<Transform>()
                .Where(card => card.name == "Card back" && card.gameObject.activeInHierarchy).ToArray();
            Assert.IsNotEmpty(flights, "Pause catches the initial deal in flight.");
            Assert.IsTrue(flights.All(card => card.GetComponentsInChildren<Image>()
                .Any(image => image.sprite != null && image.sprite.texture.name == "card-back")),
                "Initial deal flights show the shared card back.");
            var positions = flights.Select(card => card.position).ToArray();
            var scales = flights.Select(card => card.localScale).ToArray();
            var alphas = flights.Select(card => card.GetComponent<CanvasGroup>().alpha).ToArray();
            yield return new WaitForSecondsRealtime(0.5f);
            Assert.IsTrue(playback.IsPlaying);
            CollectionAssert.AreEqual(positions, flights.Select(card => card.position).ToArray());
            CollectionAssert.AreEqual(scales, flights.Select(card => card.localScale).ToArray());
            CollectionAssert.AreEqual(alphas, flights.Select(card => card.GetComponent<CanvasGroup>().alpha).ToArray());
            yield return Tap(_keyboard.pKey);
            yield return new WaitForSecondsRealtime(0.06f);
            Assert.IsTrue(flights.Where((card, index) => card == null || card.position != positions[index]
                || card.localScale != scales[index] || card.GetComponent<CanvasGroup>().alpha != alphas[index]).Any(),
                "Resuming lets the paused card backs move or complete their flights.");
            yield return FinishPlayback();
            Assert.AreEqual(0, flightLayer.childCount, "Every flight is removed after landing.");
        }

        [UnityTest]
        public IEnumerator SpeedingUpDuringTheDeal_CompletesTheSamePlaybackSooner()
        {
            var durations = new float[2];
            for (var run = 0; run < durations.Length; run++)
            {
                GameLaunch.Setup = new GameSetup(2, seed: 7UL);
                yield return Open(GameLaunch.GameScene);
                var playback = Object.FindFirstObjectByType<EventPlayer>();
                Assert.IsTrue(playback.IsPlaying);
                var started = Time.realtimeSinceStartup;
                yield return new WaitForSecondsRealtime(0.1f);
                if (run == 1) playback.SetSpeed(PlaybackSpeed.Fast);
                while (playback.IsPlaying && Time.realtimeSinceStartup - started < 10f) yield return null;
                Assert.IsFalse(playback.IsPlaying, "The deal completes without being skipped.");
                durations[run] = Time.realtimeSinceStartup - started;
                Assert.AreEqual(7, Object.FindFirstObjectByType<ScreenRenderer>()
                    .HandOf(new StarCartel.GameCore.PlayerId(0)).GetComponentsInChildren<CardView>().Length);
            }
            Assert.Less(durations[1], durations[0] * 0.6f, "Fast changes the running animation and subsequent events.");
        }

        [UnityTest]
        public IEnumerator ThePauseButton_OpensTheMenu_AndMainMenuAsksForConfirmation()
        {
            yield return Open(GameLaunch.GameScene);

            var pause = Object.FindObjectsByType<Button>(FindObjectsSortMode.None).First(button => button.name == "Pause");
            yield return Click((RectTransform)pause.transform);
            Assert.IsTrue(Shows("PAUSED"), "The pause button opens the pause menu.");

            yield return Click("MAIN MENU");
            Assert.IsTrue(Shows("MAIN MENU?"), "Main Menu asks before leaving the game.");

            yield return Click("STAY");
            Assert.IsTrue(Shows("PAUSED"), "Staying returns to the pause menu.");

            yield return Click("QUIT");
            Assert.IsTrue(Shows("QUIT?"), "Quit asks before quitting.");

            yield return Tap(_keyboard.escapeKey);
            yield return Click("SETTINGS");
            Assert.IsTrue(Shows("AI SPEED"), "Settings opens from the pause menu.");

            yield return Click("BACK");
            yield return Click("RESUME");
            Assert.IsFalse(Shows("PAUSED"));
            Assert.AreEqual(1f, Time.timeScale);
        }

        [UnityTest]
        public IEnumerator HowToPlay_OpensAtPageOne_AndEscapeAndXReturnToThePauseMenu()
        {
            yield return Open(GameLaunch.GameScene);
            yield return Tap(_keyboard.escapeKey);
            yield return Click("HOW TO PLAY");

            Assert.IsTrue(Shows("Goal") && Shows("1 / 6"));
            Assert.AreEqual(0f, Time.timeScale);
            yield return Tap(_keyboard.rightArrowKey);
            Assert.IsTrue(Shows("2 / 6"));
            yield return Tap(_keyboard.leftArrowKey);
            Assert.IsTrue(Shows("1 / 6"));

            yield return Tap(_keyboard.escapeKey);
            Assert.IsTrue(Shows("PAUSED"));
            Assert.IsFalse(Shows("1 / 6"));
            Assert.AreEqual(0f, Time.timeScale);

            yield return Click("HOW TO PLAY");
            yield return Click("Reference");
            Assert.IsTrue(Shows("1 / 14"));
            yield return Click("X");
            Assert.IsTrue(Shows("PAUSED"));
            Assert.AreEqual(0f, Time.timeScale);

            yield return Click("HOW TO PLAY");
            Assert.IsTrue(Shows("1 / 6"), "Every opening starts at page 1.");
            yield return Click("X");
            yield return Tap(_keyboard.escapeKey);
            Assert.AreEqual(1f, Time.timeScale);
        }

        [UnityTest]
        public IEnumerator HowToPlay_KeepsTheHumanPlayersTurnTimerStill_UntilResuming()
        {
            GameLaunch.Setup = new GameSetup(2, seed: 7UL, turnTimer: 60);
            yield return Open(GameLaunch.GameScene);
            yield return FinishPlayback();
            yield return Tap(_keyboard.escapeKey);
            yield return Click("HOW TO PLAY");
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var timer = renderer.GetComponentInChildren<TurnTimerDisplay>();
            var seconds = timer.transform.Find("Turn timer/Seconds").GetComponent<TMP_Text>();
            var pausedTime = seconds.text;
            Assert.IsTrue(timer.transform.Find("Turn timer/Ring").GetComponent<Image>().isActiveAndEnabled,
                "The Turn Timer ring is displayed.");
            Assert.IsTrue(int.TryParse(pausedTime, out _), "The Turn Timer seconds are displayed.");

            yield return new WaitForSecondsRealtime(1.5f);
            Assert.AreEqual(pausedTime, seconds.text, "Reading How to Play costs no time.");

            yield return Click("X");
            yield return Click("RESUME");
            yield return new WaitForSecondsRealtime(1.5f);
            Assert.AreNotEqual(pausedTime, seconds.text, "The Turn Timer runs again after resuming.");
        }

        [UnityTest]
        public IEnumerator HowToPlay_KeepsAIPlayersStill_EvenAfterTheirDelayAndTheSpeedUpKey()
        {
            GameLaunch.Setup = new GameSetup(2, seed: 7UL, aiPlayersOnly: true);
            yield return Open(GameLaunch.GameScene);
            yield return FinishPlayback();
            yield return Tap(_keyboard.escapeKey);
            yield return Click("HOW TO PLAY");
            var log = Object.FindFirstObjectByType<MoveLogView>();
            var before = log.GetComponentInChildren<ScrollRect>(true).content.GetComponentsInChildren<TMP_Text>(true).Select(label => label.text).ToArray();

            yield return Tap(_keyboard.spaceKey);
            yield return new WaitForSecondsRealtime(3f);
            CollectionAssert.AreEqual(before, log.GetComponentInChildren<ScrollRect>(true).content.GetComponentsInChildren<TMP_Text>(true).Select(label => label.text).ToArray(),
                "No AI move or playback advances while How to Play is open.");

            yield return Click("X");
            yield return Click("RESUME");
            yield return Tap(_keyboard.spaceKey);
            yield return new WaitForSecondsRealtime(3f);
            CollectionAssert.AreNotEqual(before, log.GetComponentInChildren<ScrollRect>(true).content.GetComponentsInChildren<TMP_Text>(true).Select(label => label.text).ToArray(),
                "AI Players continue after resuming.");
        }

        [UnityTest]
        public IEnumerator TheMainMenu_OpensTheSettingsScreen()
        {
            yield return Open(GameLaunch.MainMenuScene);

            yield return Click("SETTINGS");
            Assert.IsTrue(Shows("AI SPEED") && Shows("AUTO END TURN"), "The main menu opens the Settings screen.");
            var panel = Object.FindObjectsByType<Image>(FindObjectsSortMode.None).Single(i => i.name == "Settings");
            Assert.AreSame(Surfaces.Glass, panel.sprite, "Main menu Settings retain their original surface.");
            Assert.IsNull(panel.transform.Find("Glass"));

            yield return Click("BACK");
            Assert.IsFalse(Shows("AI SPEED"), "Back closes it.");
        }

        [UnityTest]
        public IEnumerator OnTheWeb_TheMainMenuHasNoQuit_TheSettingsHaveDisplayButNoResolution()
        {
            GameLaunch.Capabilities = PlatformCapabilities.Web;
            yield return Open(GameLaunch.MainMenuScene);
            Assert.IsTrue(Shows("SETTINGS"));
            Assert.IsFalse(Shows("QUIT"), "A browser cannot quit.");

            yield return Click("SETTINGS");
            Assert.IsTrue(Shows("DISPLAY"), "Fullscreen and Windowed can be chosen.");
            Assert.IsFalse(Shows("RESOLUTION"), "No resolution can be chosen.");
        }

        [UnityTest]
        public IEnumerator OnTheWeb_ThePauseMenuHasNoQuit()
        {
            GameLaunch.Capabilities = PlatformCapabilities.Web;
            yield return Open(GameLaunch.GameScene);
            yield return Tap(_keyboard.escapeKey);
            Assert.IsTrue(Shows("PAUSED"));
            Assert.IsTrue(Shows("MAIN MENU") && Shows("RESUME"));
            Assert.IsFalse(Shows("QUIT"), "A browser cannot quit.");
        }

        [UnityTest]
        public IEnumerator OnWindows_TheMainMenuPauseMenuAndSettingsOfferEverything()
        {
            GameLaunch.Capabilities = PlatformCapabilities.Windows;
            yield return Open(GameLaunch.MainMenuScene);
            Assert.IsTrue(Shows("QUIT"));
            yield return Click("SETTINGS");
            Assert.IsTrue(Shows("DISPLAY") && Shows("RESOLUTION"));

            yield return Open(GameLaunch.GameScene);
            yield return Tap(_keyboard.escapeKey);
            Assert.IsTrue(Shows("QUIT"));
            yield return Click("SETTINGS");
            Assert.IsTrue(Shows("DISPLAY") && Shows("RESOLUTION"));
        }

        [UnityTest]
        public IEnumerator FullscreenResolution_ShowsTheMonitorWithDimmedArrows_FromBothMenus()
        {
            var settings = GameLaunch.Settings;
            var beforeMode = settings.DisplayMode;
            var beforeResolution = settings.Resolution;
            var savedWindowSize = new DisplayResolution(Display.main.systemWidth / 2, Display.main.systemHeight / 2);
            var monitorSize = $"{Display.main.systemWidth} × {Display.main.systemHeight}";
            GameLaunch.Capabilities = PlatformCapabilities.Windows;
            settings.DisplayMode = DisplayMode.Fullscreen;
            settings.Resolution = savedWindowSize;
            try
            {
                foreach (var scene in new[] { GameLaunch.MainMenuScene, GameLaunch.GameScene })
                {
                    yield return Open(scene);
                    if (scene == GameLaunch.GameScene) yield return Tap(_keyboard.escapeKey);
                    yield return Click("SETTINGS");

                    var resolution = GameObject.Find("Resolution").GetComponent<TMP_Text>();
                    Assert.AreEqual(monitorSize, resolution.text, scene);
                    foreach (var glyph in new[] { "<", ">" })
                    {
                        var arrow = resolution.transform.parent.Find(glyph).GetComponent<Button>();
                        Assert.IsFalse(arrow.IsInteractable(), $"{scene}: the {glyph} arrow is disabled.");
                        var label = arrow.GetComponentInChildren<TMP_Text>();
                        Assert.Less(label.color.grayscale * label.color.a, resolution.color.grayscale * 0.5f,
                            $"{scene}: the {glyph} arrow is visibly dimmer than the resolution.");
                        yield return Click((RectTransform)arrow.transform);
                        Assert.AreEqual(savedWindowSize, settings.Resolution, scene);
                        Assert.AreEqual(monitorSize, resolution.text, scene);
                    }
                }
            }
            finally
            {
                settings.DisplayMode = beforeMode;
                settings.Resolution = beforeResolution;
                GameLaunch.SaveSettings();
            }
        }

        [UnityTest]
        public IEnumerator VolumeSliders_StayInsideTheirRows_InMainMenuAndPauseSettings()
        {
            var music = GameLaunch.Settings.MusicVolume;
            var sound = GameLaunch.Settings.SoundVolume;
            try
            {
                foreach (var scene in new[] { GameLaunch.MainMenuScene, GameLaunch.GameScene })
                {
                    yield return Open(scene);
                    if (scene == GameLaunch.GameScene) yield return Tap(_keyboard.escapeKey);
                    yield return Click("SETTINGS");
                    var sliders = Object.FindObjectsByType<Slider>(FindObjectsSortMode.None)
                        .Where(slider => slider.isActiveAndEnabled).ToArray();
                    Assert.AreEqual(2, sliders.Length, "Music and Sound each have a volume slider.");
                    foreach (var slider in sliders)
                    {
                        foreach (var percent in new[] { 0, 25, 50, 75, 100 })
                        {
                            slider.value = percent;
                            Canvas.ForceUpdateCanvases();
                            var row = (RectTransform)slider.transform;
                            AssertInside(row, slider.fillRect);
                            AssertInside(row, slider.handleRect);
                            AssertInside(row, (RectTransform)slider.transform.Find("Track"));
                            Assert.AreEqual(Tokens.Size.SliderHandle, slider.handleRect.rect.width, 0.01f);
                            Assert.AreEqual(Tokens.Size.SliderHandle, slider.handleRect.rect.height, 0.01f);
                        }
                    }
                }
            }
            finally
            {
                GameLaunch.Settings.MusicVolume = music;
                GameLaunch.Settings.SoundVolume = sound;
                GameLaunch.SaveSettings();
            }
        }

        [UnityTest]
        public IEnumerator VolumeSliders_FollowDragging_AndShowReadablePercentages_InBothMenus()
        {
            var music = GameLaunch.Settings.MusicVolume;
            var sound = GameLaunch.Settings.SoundVolume;
            try
            {
                foreach (var scene in new[] { GameLaunch.MainMenuScene, GameLaunch.GameScene })
                {
                    yield return Open(scene);
                    if (scene == GameLaunch.GameScene) yield return Tap(_keyboard.escapeKey);
                    yield return Click("SETTINGS");
                    var sliders = Object.FindObjectsByType<Slider>(FindObjectsSortMode.None)
                        .Where(slider => slider.isActiveAndEnabled).ToArray();
                    Assert.AreEqual(2, sliders.Length);
                    foreach (var slider in sliders)
                    {
                        var row = (RectTransform)slider.transform;
                        var shown = row.parent.GetComponentsInChildren<TMP_Text>()
                            .Single(label => label.name == "Value" && Mathf.Abs(label.rectTransform.position.y - row.position.y) < 0.01f);
                        foreach (var percent in new[] { 100, 0, 50 })
                        {
                            Set(_mouse.position, RectTransformUtility.WorldToScreenPoint(null,
                                slider.handleRect.TransformPoint(slider.handleRect.rect.center)));
                            yield return null;
                            Press(_mouse.leftButton);
                            yield return null;
                            var inset = slider.handleRect.rect.width / 2f;
                            var target = RectTransformUtility.WorldToScreenPoint(null, row.TransformPoint(
                                new Vector3(Mathf.Lerp(row.rect.xMin + inset, row.rect.xMax - inset, percent / 100f), row.rect.center.y)));
                            Set(_mouse.position, target);
                            yield return null;
                            yield return null;
                            Assert.AreEqual(percent, slider.value, "Dragging changes the volume.");
                            var handle = RectTransformUtility.WorldToScreenPoint(null,
                                slider.handleRect.TransformPoint(slider.handleRect.rect.center));
                            Assert.Less(Vector2.Distance(target, handle), 1f, "The handle follows the pointer.");
                            Assert.AreEqual(percent + "%", shown.text);
                            shown.ForceMeshUpdate();
                            Assert.IsFalse(shown.isTextOverflowing, "The percentage fits beside the slider.");
                            AssertInside(row, slider.handleRect);
                            Release(_mouse.leftButton);
                            yield return null;
                        }
                    }
                }
            }
            finally
            {
                GameLaunch.Settings.MusicVolume = music;
                GameLaunch.Settings.SoundVolume = sound;
                GameLaunch.SaveSettings();
            }
        }
        private static void AssertInside(RectTransform row, RectTransform graphic)
        {
            var corners = new Vector3[4];
            graphic.GetWorldCorners(corners);
            foreach (var corner in corners)
            {
                var local = row.InverseTransformPoint(corner);
                Assert.That(local.x, Is.InRange(row.rect.xMin - 0.01f, row.rect.xMax + 0.01f), graphic.name + " stays horizontally inside its row.");
                Assert.That(local.y, Is.InRange(row.rect.yMin - 0.01f, row.rect.yMax + 0.01f), graphic.name + " stays vertically inside its row.");
            }
        }

        private IEnumerator Open(string scene)
        {
            SceneManager.LoadScene(scene);
            yield return null;
            yield return null;
            _mouse = InputSystem.AddDevice<Mouse>();
            _keyboard = InputSystem.AddDevice<Keyboard>();
            // The input module picks up the mouse added after it was enabled.
            var module = Object.FindFirstObjectByType<InputSystemUIInputModule>();
            module.enabled = false;
            module.enabled = true;
            yield return null;
        }

        private static bool Shows(string text) =>
            Object.FindObjectsByType<TMP_Text>(FindObjectsSortMode.None).Any(label => label.isActiveAndEnabled && label.text == text);

        private IEnumerator FinishPlayback()
        {
            var playback = Object.FindFirstObjectByType<EventPlayer>();
            // Holding Space plays the deal fast.
            Press(_keyboard.spaceKey);
            var started = Time.realtimeSinceStartup;
            while (playback.IsPlaying && Time.realtimeSinceStartup - started < 10f) yield return null;
            Release(_keyboard.spaceKey);
            // A queue that starts as the key goes up (the deal's last step handing over) still plays out at Normal.
            started = Time.realtimeSinceStartup;
            do yield return null;
            while (playback.IsPlaying && Time.realtimeSinceStartup - started < 10f);
            Assert.IsFalse(playback.IsPlaying, "The initial deal has finished before testing the timer or AI wait.");
        }

        private IEnumerator Tap(ButtonControl key)
        {
            Press(key);
            yield return null;
            Release(key);
            yield return null;
        }

        private IEnumerator Click(string label)
        {
            var button = Object.FindObjectsByType<Button>(FindObjectsSortMode.None)
                .First(b => b.isActiveAndEnabled && b.LabelText() == label);
            yield return Click((RectTransform)button.transform);
        }

        private IEnumerator Click(RectTransform target, ButtonControl button = null)
        {
            button = button ?? _mouse.leftButton;
            Set(_mouse.position, RectTransformUtility.WorldToScreenPoint(null, target.TransformPoint(target.rect.center)));
            yield return null;
            Press(button);
            yield return null;
            Release(button);
            yield return null;
            yield return null;
        }
    }
}
