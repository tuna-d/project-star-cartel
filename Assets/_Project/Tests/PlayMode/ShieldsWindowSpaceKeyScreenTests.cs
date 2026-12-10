using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;
using StarCartel.Presentation;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace StarCartel.Tests
{
    /// <summary>
    /// The speed-up key (Space) never answers the Shields Window: held from before the window opens, held while a window
    /// button has the focus, or tapped, the action waits for Raise Shields or Let it through.
    /// </summary>
    public class ShieldsWindowSpaceKeyScreenTests : PlayModeInputFixture
    {
        private static readonly PlayerId P0 = new PlayerId(0);
        private static readonly PlayerId P1 = new PlayerId(1);
        private Keyboard _keyboard;

        [TearDown]
        public void ForgetSetup() => GameLaunch.Setup = null;

        /// <summary>A game in which the AI Player P0 has played a Spy Satellite on the Human P1's Orion Planet and P1 holds a Raise Shields.</summary>
        private static Scenario SpyOnP1()
        {
            var deck = DeckFactory.CreateDeck().ToList();
            var spy = deck.First(c => c.ActionType == ActionType.SpySatellite);
            var shields = deck.First(c => c.ActionType == ActionType.RaiseShields);
            var orion = deck.First(c => c.Id == "planet.orion");
            deck.Remove(spy);
            deck.Remove(shields);
            deck.Remove(orion);
            deck.Insert(0, spy);
            deck.Insert(1, shields);
            deck.Insert(3, orion);
            return new Scenario("Space key", "The AI Player spies on the Human Player's Planet.", 2, deck,
                new Func<Game, Command>[]
                {
                    game => new EndTurn(P0),
                    game => new PlacePlanet(P1, game.ViewFor(P1).Hand.First(c => c.Definition == orion).InstanceId, StarSystemId.Orion),
                    game => new EndTurn(P1),
                    game => new PlaySpySatellite(P0,
                        game.ViewFor(P0).Hand.First(c => c.Definition.ActionType == ActionType.SpySatellite).InstanceId,
                        game.ViewFor(P0).Tables[P1].SelectMany(g => g.Cards).First().InstanceId),
                });
        }

        private HotSeatSession _session;

        private IEnumerator OpenWindow(bool holdSpaceFromTheStart)
        {
            GameLaunch.Setup = new GameSetup(SpyOnP1(), openHands: true, seats: new[] { SeatKind.AIPlayer, SeatKind.HumanPlayer });
            _keyboard = InputSystem.AddDevice<Keyboard>();
            if (holdSpaceFromTheStart) Press(_keyboard.spaceKey);
            yield return PlayModeWait.LoadGameScene();
            var game = Object.FindFirstObjectByType<GameScreen>();
            _session = (HotSeatSession)typeof(GameScreen).GetField("_session", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(game);
            yield return PlayModeWait.Until(() => _session.Screen.Panel == DecisionPanel.Shields && !Object.FindFirstObjectByType<EventPlayer>().IsPlaying,
                "the Shields Window");
        }

        private static Button LetItThrough() => Object.FindObjectsByType<Button>(FindObjectsSortMode.None)
            .Single(b => b.isActiveAndEnabled && b.LabelText() == "LET IT THROUGH");

        private IEnumerator WaitRealSeconds(float seconds)
        {
            var until = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < until) yield return null;
        }

        [UnityTest]
        public IEnumerator SpaceHeldFromBeforeTheWindowOpens_NeverAnswersIt_NorDoesTheTimeThatPasses()
        {
            yield return OpenWindow(holdSpaceFromTheStart: true);
            if (!_keyboard.spaceKey.isPressed) Press(_keyboard.spaceKey);

            // Longer than the eight seconds the window once lasted, with no Turn Timer.
            yield return WaitRealSeconds(9.5f);

            Assert.IsTrue(_keyboard.spaceKey.isPressed);
            Assert.AreEqual(DecisionPanel.Shields, _session.Screen.Panel, "The window is still open.");
            Assert.IsNull(_session.Screen.ShieldsWindowTimeLeft);
            Assert.IsInstanceOf<ShieldDecision>(_session.Screen.View.PendingDecision);
        }

        [UnityTest]
        public IEnumerator TheWindowsButtons_AreNotFocusedWhenItOpens_SoOnlyADeliberateConfirmAnswersIt()
        {
            yield return OpenWindow(holdSpaceFromTheStart: false);
            Assert.IsNull(EventSystem.current.currentSelectedGameObject, "No button has the focus by default.");

            Press(_keyboard.enterKey);
            yield return WaitRealSeconds(0.5f);
            Release(_keyboard.enterKey);

            Assert.AreEqual(DecisionPanel.Shields, _session.Screen.Panel, "Enter, the UI's submit key, answers nothing either.");
        }

        [UnityTest]
        public IEnumerator SpaceHeldWhileLetItThroughHasTheFocus_NeverAnswersTheWindow()
        {
            yield return OpenWindow(holdSpaceFromTheStart: false);
            EventSystem.current.SetSelectedGameObject(LetItThrough().gameObject);
            yield return null;

            Press(_keyboard.spaceKey);
            yield return WaitRealSeconds(2f);

            Assert.AreEqual(DecisionPanel.Shields, _session.Screen.Panel, "The window is still open.");
            Assert.IsInstanceOf<ShieldDecision>(_session.Screen.View.PendingDecision);
        }
    }
}
