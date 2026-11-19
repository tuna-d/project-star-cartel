using System.Collections;
using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;
using StarCartel.Presentation;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace StarCartel.Tests
{
    /// <summary>The Tutorial Game as a player meets it: the main menu entry, the first-launch offer, the coach note and the end panel.</summary>
    public class TutorialGameScreenTests : PlayModeInputFixture
    {
        private GameSetup _lastSetup;
        private string _playerName;
        private bool _tutorialOffered;

        public override void Setup()
        {
            base.Setup();
            _lastSetup = GameLaunch.Setup;
            _playerName = GameLaunch.Settings.PlayerName;
            _tutorialOffered = GameLaunch.Settings.TutorialOffered;
            GameLaunch.Setup = null;
        }

        public override void TearDown()
        {
            GameLaunch.Setup = _lastSetup;
            GameLaunch.Settings.PlayerName = _playerName;
            GameLaunch.Settings.TutorialOffered = _tutorialOffered;
            GameLaunch.SaveSettings();
            var fade = Object.FindFirstObjectByType<ScreenFade>();
            if (fade != null) Object.DestroyImmediate(fade.gameObject);
            base.TearDown();
        }

        private static Button ButtonLabelled(string label) => Object.FindObjectsByType<Button>(FindObjectsSortMode.None)
            .First(b => b.isActiveAndEnabled && b.LabelText() == label);

        private IEnumerator Click(Mouse mouse, RectTransform target)
        {
            Set(mouse.position, RectTransformUtility.WorldToScreenPoint(null, target.TransformPoint(target.rect.center)));
            yield return null;
            Press(mouse.leftButton);
            yield return null;
            Release(mouse.leftButton);
            yield return null;
            yield return null;
        }

        private static IEnumerator OpenMenu()
        {
            var previous = Object.FindFirstObjectByType<MainMenuScreen>();
            SceneManager.LoadScene(GameLaunch.MainMenuScene);
            yield return PlayModeWait.Until(() =>
            {
                var shown = Object.FindFirstObjectByType<MainMenuScreen>();
                return shown != null && shown != previous && GameObject.Find("Mission tab") != null;
            }, "the main menu to be drawn");
        }

        private static void ResetInputModule()
        {
            var module = Object.FindFirstObjectByType<InputSystemUIInputModule>();
            module.enabled = false;
            module.enabled = true;
        }

        private static IEnumerator WaitForGameScene()
        {
            yield return PlayModeWait.Until(() => SceneManager.GetActiveScene().name == GameLaunch.GameScene && !ScreenFade.IsFading,
                "the game scene to open");
        }

        [UnityTest]
        public IEnumerator TheMainMenuEntry_StartsTheTutorialGame()
        {
            GameLaunch.Settings.TutorialOffered = true;
            yield return OpenMenu();
            var mouse = InputSystem.AddDevice<Mouse>();
            ResetInputModule();

            yield return Click(mouse, (RectTransform)ButtonLabelled("TUTORIAL GAME").transform);
            yield return WaitForGameScene();

            Assert.IsNull(GameLaunch.Setup, "The tutorial is separate from the last real match.");
            yield return PlayModeWait.Until(() => Object.FindFirstObjectByType<ScreenRenderer>() is ScreenRenderer r && r.ShowsCoach,
                "the coach note of the first step");
            Assert.IsTrue(GameLaunch.Settings.TutorialOffered, "Starting the Tutorial Game counts as the offer taken.");
        }

        [UnityTest]
        public IEnumerator TheMainMenuEntry_FitsOnScreen([Values(false, true)] bool portrait)
        {
            GameLaunch.Settings.TutorialOffered = true;
            yield return OpenMenu();
            var menu = Object.FindFirstObjectByType<MainMenuScreen>();
            var canvas = menu.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var root = (RectTransform)canvas.transform;
            root.sizeDelta = portrait ? new Vector2(720f, 1280f) : new Vector2(1920f, 1080f);
            root.localScale = Vector3.one;
            Canvas.ForceUpdateCanvases();
            menu.Rebuild();
            yield return null;
            Canvas.ForceUpdateCanvases();

            var button = (RectTransform)ButtonLabelled("TUTORIAL GAME").transform;
            var corners = new Vector3[4];
            button.GetWorldCorners(corners);
            Assert.GreaterOrEqual(corners[0].x, 0f, "The button's left edge is on screen.");
            Assert.LessOrEqual(corners[2].x, root.sizeDelta.x, "The button's right edge is on screen.");
            foreach (var other in new[] { "CREDITS", "HOW TO PLAY", "SETTINGS" })
            {
                var neighbour = new Vector3[4];
                ((RectTransform)ButtonLabelled(other).transform).GetWorldCorners(neighbour);
                var apart = corners[2].x <= neighbour[0].x || neighbour[2].x <= corners[0].x
                    || corners[0].y >= neighbour[1].y || neighbour[0].y >= corners[1].y;
                Assert.IsTrue(apart, $"TUTORIAL GAME does not overlap {other}.");
            }
        }

        [UnityTest]
        public IEnumerator TheFirstLaunch_OffersTheTutorialGame_OnceAndOnlyOnce()
        {
            GameLaunch.Settings.TutorialOffered = false;
            yield return OpenMenu();
            var mouse = InputSystem.AddDevice<Mouse>();
            ResetInputModule();

            yield return PlayModeWait.Until(() => GameObject.Find("Tutorial offer") != null, "the first-launch offer");
            Assert.IsTrue(GameLaunch.Settings.TutorialOffered, "The offer is remembered as soon as it shows.");
            yield return Click(mouse, (RectTransform)ButtonLabelled("NOT NOW").transform);
            yield return PlayModeWait.Until(() => GameObject.Find("Tutorial offer") == null, "the offer to close");

            yield return OpenMenu();
            yield return null;
            Assert.IsNull(GameObject.Find("Tutorial offer"), "The next visit to the menu does not offer it again.");
        }

        [UnityTest]
        public IEnumerator TheFirstLaunchOffer_CanStartTheTutorialGame()
        {
            GameLaunch.Settings.TutorialOffered = false;
            yield return OpenMenu();
            var mouse = InputSystem.AddDevice<Mouse>();
            ResetInputModule();
            yield return PlayModeWait.Until(() => GameObject.Find("Tutorial offer") != null, "the first-launch offer");

            yield return Click(mouse, (RectTransform)ButtonLabelled("PLAY THE TUTORIAL GAME").transform);
            yield return WaitForGameScene();

            yield return PlayModeWait.Until(() => Object.FindFirstObjectByType<ScreenRenderer>() is ScreenRenderer r && r.ShowsCoach,
                "the coach note of the first step");
        }

        [UnityTest]
        public IEnumerator TheTutorialGame_ShowsTheCoachNote_AndNoTip()
        {
            GameLaunch.Setup = GameSetup.ForTutorialGame("Ada");
            yield return PlayModeWait.OpenGameScene();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();

            yield return PlayModeWait.Until(() => renderer.ShowsCoach, "the coach note");

            var glass = renderer.OverlayArea.Find("Coach/Glass").GetComponent<UnityEngine.UI.Image>();
            Assert.AreSame(Surfaces.LedgerGlass, glass.sprite, "The coach uses the shared modal glass.");
            Assert.IsFalse(renderer.ShowsTip);
            Assert.IsFalse(renderer.ShowsTutorialComplete);
        }

        [UnityTest]
        public IEnumerator ARealGame_ShowsNoCoachNote()
        {
            GameLaunch.Setup = new GameSetup(Scenarios.Find(Scenarios.ScreenShowcase));
            yield return PlayModeWait.OpenGameScene();

            Assert.IsFalse(Object.FindFirstObjectByType<ScreenRenderer>().ShowsCoach);
        }

        [UnityTest]
        public IEnumerator WhenTheFirstSystemIsComplete_TheEndPanelOffersARealMatchOrTheMainMenu()
        {
            GameLaunch.Setup = GameSetup.ForTutorialGame("Ada");
            yield return PlayModeWait.OpenGameScene();
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();

            renderer.Render(TutorialWalkthrough.PlayToTheEnd().Screen, false);
            // The note the scene drew before is destroyed at the end of the frame.
            yield return null;
            Canvas.ForceUpdateCanvases();

            Assert.IsTrue(renderer.ShowsTutorialComplete);
            Assert.IsFalse(renderer.ShowsCoach);
            Assert.IsNotNull(ButtonLabelled("PLAY A REAL MATCH"));
            Assert.IsNotNull(ButtonLabelled("MAIN MENU"));
        }

        [UnityTest]
        public IEnumerator PlayARealMatch_StartsANormalGameForTheSamePlayer()
        {
            GameLaunch.Setup = GameSetup.ForTutorialGame("Ada");
            yield return PlayModeWait.OpenGameScene();
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            renderer.Render(TutorialWalkthrough.PlayToTheEnd().Screen, false);
            Canvas.ForceUpdateCanvases();

            ButtonLabelled("PLAY A REAL MATCH").onClick.Invoke();
            yield return PlayModeWait.Until(() => SceneManager.GetActiveScene().name == GameLaunch.GameScene && !ScreenFade.IsFading
                && GameLaunch.Setup != null && !GameLaunch.Setup.IsTutorialGame, "the real match to open");

            Assert.IsFalse(GameLaunch.Setup.IsTutorialGame);
            Assert.AreEqual("Ada", GameLaunch.Setup.PlayerNames[0]);
            Assert.AreEqual(SeatKind.AIPlayer, GameLaunch.Setup.Seats[1]);
            yield return PlayModeWait.Until(() => Object.FindFirstObjectByType<ScreenRenderer>() is ScreenRenderer r
                && !r.ShowsCoach && r.HandOf(r.Viewer).GetComponentsInChildren<CardView>().Length > 0, "the real match to be drawn");
        }

        [UnityTest]
        public IEnumerator PlayARealMatch_ReusesTheLastSetupAndTheMenuShowsItOnReturn()
        {
            var remembered = new GameSetup(3, playerNames: new[] { "Ada", "Vex", "Nova" }, turnTimer: 90);
            GameLaunch.Setup = remembered;
            GameLaunch.Settings.TutorialOffered = true;
            yield return OpenMenu();
            ButtonLabelled("TUTORIAL GAME").onClick.Invoke();
            yield return WaitForGameScene();
            yield return PlayModeWait.ForPlaybackToEnd();
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var tutorial = Object.FindFirstObjectByType<ScreenRenderer>();
            tutorial.Render(TutorialWalkthrough.PlayToTheEnd().Screen, false);
            Canvas.ForceUpdateCanvases();

            ButtonLabelled("PLAY A REAL MATCH").onClick.Invoke();
            yield return PlayModeWait.Until(() => !ScreenFade.IsFading
                && Object.FindFirstObjectByType<ScreenRenderer>() is ScreenRenderer match && match != tutorial && !match.ShowsCoach,
                "the remembered match to open");
            Assert.AreSame(remembered, GameLaunch.Setup);
            GameLaunch.ToMainMenu();
            yield return PlayModeWait.Until(() => SceneManager.GetActiveScene().name == GameLaunch.MainMenuScene && !ScreenFade.IsFading,
                "the main menu to reopen");
            Assert.AreEqual("3", GameObject.Find("Player count").GetComponent<TMPro.TMP_Text>().text);
            Assert.AreEqual("Ada", GameObject.Find("Seat 1").GetComponentInChildren<TMPro.TMP_InputField>().text);
        }

        [UnityTest]
        public IEnumerator FromTheEndPanel_MainMenuLeavesForTheMenu()
        {
            GameLaunch.Setup = GameSetup.ForTutorialGame("Ada");
            yield return PlayModeWait.OpenGameScene();
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            renderer.Render(TutorialWalkthrough.PlayToTheEnd().Screen, false);
            Canvas.ForceUpdateCanvases();

            ButtonLabelled("MAIN MENU").onClick.Invoke();
            yield return PlayModeWait.Until(() => SceneManager.GetActiveScene().name == GameLaunch.MainMenuScene && !ScreenFade.IsFading,
                "the main menu to open");
        }
    }

    /// <summary>Plays the Tutorial Game's whole script at session level, as a person following the coach would.</summary>
    internal static class TutorialWalkthrough
    {
        private static int Hand(HotSeatSession session, string definitionId) =>
            session.Screen.View.Hand.First(c => c.Definition.Id == definitionId).InstanceId;

        private static void PlayOut(HotSeatSession session)
        {
            for (var guard = 0; session.Screen.AIStepDue && guard < 40; guard++)
            {
                session.StepAI();
                session.PlaybackFinished();
            }
        }

        private static void Play(HotSeatSession session, string definitionId)
        {
            session.SelectCard(Hand(session, definitionId));
            session.ChoosePlay(0);
            if (session.Screen.Confirmation != null) session.Confirm();
            session.PlaybackFinished();
            PlayOut(session);
        }

        private static void EndTurn(HotSeatSession session)
        {
            session.EndTurn();
            session.PlaybackFinished();
            PlayOut(session);
        }

        /// <summary>A Tutorial Game for "Ada" played up to <paramref name="steps"/> steps (all of them by default), the events of each played.</summary>
        public static HotSeatSession PlayToTheEnd(int steps = int.MaxValue)
        {
            var session = TutorialGame.Start("Ada");
            session.PlaybackFinished();
            var moves = new System.Action[]
            {
                () => Play(session, "planet.draco"),
                () => Play(session, "money.2"),
                () => EndTurn(session),
                () => Play(session, "tax.regional.draco-andromeda"),
                () => Play(session, "money.3"),
                () => EndTurn(session),
                () =>
                {
                    session.ClickCard(session.Screen.View.Vaults[new PlayerId(0)].First(c => c.Definition.Id == "money.2").InstanceId);
                    session.Confirm();
                    session.PlaybackFinished();
                    PlayOut(session);
                },
                () => EndTurn(session),
                () =>
                {
                    session.RaiseShields();
                    session.PlaybackFinished();
                    PlayOut(session);
                },
                () => Play(session, "planet.draco"),
            };
            for (var i = 0; i < moves.Length && i < steps; i++) moves[i]();
            return session;
        }
    }
}
