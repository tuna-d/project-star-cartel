using System.Collections;
using System.Linq;
using NUnit.Framework;
using StarCartel.Interaction;
using StarCartel.Presentation;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace StarCartel.Tests
{
    /// <summary>
    /// The main menu takes the first click on a button: right after the menu opens, after Settings closes and after a game
    /// returns to it, however the click is made. Diagnosis of finding B-08 of the v0.7.8.4 QA run.
    /// </summary>
    public class MainMenuFirstClickTests : PlayModeInputFixture
    {
        /// <summary>How the simulated mouse makes a click.</summary>
        public enum Style
        {
            /// <summary>The pointer arrives a frame before the press, and the button is released the frame after.</summary>
            Careful,

            /// <summary>The pointer arrives and presses in the same frame, as a tool that warps the cursor does.</summary>
            WarpAndPress,

            /// <summary>The pointer arrives, presses and releases in a single frame.</summary>
            AllInOneFrame,

            /// <summary>The button is held down for longer than a button takes to sink.</summary>
            Held,
        }

        private Mouse _mouse;
        private float _fromTop = 0.5f;

        public override void Setup()
        {
            base.Setup();
            _mouse = null;
            _fromTop = 0.5f;
        }

        [UnityTest]
        public IEnumerator FirstClickRightAfterLaunch([Values] Style style)
        {
            yield return LoadMenu();
            yield return ClickOnce(style, "HOW TO PLAY");
        }

        [UnityTest]
        public IEnumerator FirstClickAfterClosingSettings([Values] Style style)
        {
            yield return LoadMenu();
            yield return ClickOnce(style, "SETTINGS");
            yield return WaitSeconds(PanelMotion.OpenDuration + 0.2f);
            yield return ClickOnce(style, "BACK");
            yield return ClickOnce(style, "CREDITS");
        }

        [UnityTest]
        public IEnumerator FirstClickWhileSettingsStillFadesOut([Values] Style style)
        {
            yield return LoadMenu();
            yield return ClickOnce(style, "SETTINGS");
            yield return ClickOnce(style, "BACK");
            Assert.IsNotNull(GameObject.Find(PanelMotion.ClosingName), "Settings is still fading out.");
            yield return ClickOnce(style, "CREDITS");
        }

        [UnityTest]
        public IEnumerator FirstClickAfterReturningFromAGame([Values] Style style)
        {
            GameLaunch.Setup = new GameSetup(2, seed: 7UL);
            SceneManager.LoadScene(GameLaunch.GameScene);
            yield return null;
            yield return null;
            GameLaunch.ToMainMenu();
            yield return PlayModeWait.Until(() => SceneManager.GetActiveScene().name == GameLaunch.MainMenuScene, "the main menu scene");
            yield return PlayModeWait.Until(() => !ScreenFade.IsFading, "the fade to the main menu to end");
            yield return PlayModeWait.Until(() => GameObject.Find("Version") != null, "the main menu to draw");
            yield return ClickOnce(style, "CREDITS");
        }

        /// <summary>
        /// A pressed button sinks by <see cref="Tokens.Motion.PressDepth"/>. The press must not carry the button out from under
        /// the pointer: a click on its top edge, held until the button has sunk, would otherwise be released outside it, and
        /// the button would only have been highlighted. The top row's buttons are the shortest in the game.
        /// </summary>
        [UnityTest]
        public IEnumerator ClickOnTheTopEdgeOfAButton_IsTakenWhileTheButtonSinks([Values(0.03f, 0.1f, 0.14f)] float fromTop,
            [Values("QUIT", "HOW TO PLAY")] string label, [Values] Style style)
        {
            yield return LoadMenu();
            _fromTop = fromTop;
            yield return ClickOnce(style, label);
        }

        private static IEnumerator LoadMenu()
        {
            SceneManager.LoadScene(GameLaunch.MainMenuScene);
            yield return PlayModeWait.Until(() => GameObject.Find("Version") != null, "the main menu to draw");
        }

        private static IEnumerator WaitSeconds(float seconds)
        {
            var end = Time.unscaledTime + seconds;
            while (Time.unscaledTime < end) yield return null;
        }

        /// <summary>Clicks the button labelled <paramref name="label"/> once and checks that the click is taken.</summary>
        private IEnumerator ClickOnce(Style style, string label)
        {
            _mouse ??= InputSystem.AddDevice<Mouse>();
            var button = Object.FindObjectsByType<Button>(FindObjectsSortMode.None).First(b => b.isActiveAndEnabled && b.LabelText() == label);
            var clicks = 0;
            button.onClick.AddListener(() => clicks++);
            var target = (RectTransform)button.transform;
            var point = new Vector2(target.rect.center.x, Mathf.Lerp(target.rect.yMax, target.rect.yMin, _fromTop));
            Set(_mouse.position, RectTransformUtility.WorldToScreenPoint(null, target.TransformPoint(point)));
            switch (style)
            {
                case Style.Careful:
                    yield return null;
                    Press(_mouse.leftButton);
                    yield return null;
                    Release(_mouse.leftButton);
                    break;
                case Style.WarpAndPress:
                    Press(_mouse.leftButton);
                    yield return null;
                    Release(_mouse.leftButton);
                    break;
                case Style.AllInOneFrame:
                    Press(_mouse.leftButton);
                    Release(_mouse.leftButton);
                    break;
                default:
                    yield return null;
                    Press(_mouse.leftButton);
                    yield return WaitSeconds(Tokens.Motion.PressDuration + 0.1f);
                    Release(_mouse.leftButton);
                    break;
            }
            yield return null;
            yield return null;
            Assert.AreEqual(1, clicks, $"The first click on {label} ({style}, {_fromTop:P0} from its top) is taken.");
        }
    }
}
