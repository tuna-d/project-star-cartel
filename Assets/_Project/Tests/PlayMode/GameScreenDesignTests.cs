using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;
using StarCartel.Presentation;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace StarCartel.Tests
{
    /// <summary>The game screen is built from the Holo Arcade design system: its buttons are <see cref="HoloButton"/>s and its panels use the surface token.</summary>
    public class GameScreenDesignTests : PlayModeInputFixture
    {
        [TearDown]
        public void ForgetSetup() => GameLaunch.Setup = null;

        [UnityTest]
        public IEnumerator HudButtons_AreDesignSystemButtons()
        {
            GameLaunch.Setup = new GameSetup(2, seed: 7UL);
            yield return Open();

            var buttons = Object.FindObjectsByType<Button>(FindObjectsSortMode.None);
            var pause = buttons.Single(b => b.name == "Pause");
            var endTurn = buttons.Single(b => b.name == "EndTurn");
            Assert.IsInstanceOf<HoloButton>(pause);
            Assert.AreEqual(ButtonKind.Icon, ((HoloButton)pause).Kind);
            Assert.IsInstanceOf<HoloButton>(endTurn);
            Assert.AreEqual(ButtonKind.Primary, ((HoloButton)endTurn).Kind);
        }

        [UnityTest]
        public IEnumerator EveryLabelledButtonOfThePrompts_IsADesignSystemButton()
        {
            GameLaunch.Setup = new GameSetup(2, seed: 7UL);
            yield return Open();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var player = new PlayerId(0);
            var seen = new HashSet<string>();

            // A selected card with its play menu and Cancel.
            var game = Scenarios.Find(Scenarios.ActionsToPlay).CreateGame();
            var session = HotSeatSession.Start(game, openHands: true);
            var bounty = session.Screen.Hand.First(c => c.Definition.Id == "action.bounty");
            session.ClickCard(bounty.InstanceId);
            renderer.Render(session.Screen, false);
            yield return null;
            AssertAllHolo(renderer, seen);

            // The payment bar.
            game = Scenarios.Find(Scenarios.ShieldChainReady).CreateGame();
            var attack = game.ViewFor(player).Hand.First(c => c.Definition.Id == "action.bounty");
            Assert.IsTrue(game.Execute(new PlayAction(player, attack.InstanceId, new PlayerId(1))).Accepted);
            renderer.Render(HotSeatSession.Start(game, openHands: true).Screen, false);
            yield return null;
            AssertAllHolo(renderer, seen);

            // The winner screen.
            var won = Scenarios.Find(Scenarios.OneMoveFromWinning).CreateGame();
            var draco = won.ViewFor(player).Hand.Single(c => c.Definition.Id == "planet.draco");
            Assert.IsTrue(won.Execute(new PlacePlanet(player, draco.InstanceId, StarSystemId.Draco)).Accepted);
            renderer.Render(HotSeatSession.Start(won, openHands: true).Screen, false);
            yield return null;
            AssertAllHolo(renderer, seen);

            foreach (var label in new[] { "CANCEL", "PAY", "PLAY AGAIN", "MAIN MENU" })
                Assert.Contains(label, seen.ToList(), $"The {label} button was among those checked.");
        }

        [UnityTest]
        public IEnumerator PayButton_IsTheCrystalTintOfTheDesignSystem()
        {
            GameLaunch.Setup = new GameSetup(2, seed: 7UL);
            yield return Open();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var game = Scenarios.Find(Scenarios.ShieldChainReady).CreateGame();
            var player = new PlayerId(0);
            var bounty = game.ViewFor(player).Hand.First(c => c.Definition.Id == "action.bounty");
            Assert.IsTrue(game.Execute(new PlayAction(player, bounty.InstanceId, new PlayerId(1))).Accepted);
            renderer.Render(HotSeatSession.Start(game, openHands: true).Screen, false);
            yield return null;

            var pay = (HoloButton)renderer.GetComponentsInChildren<Button>().Single(b => b.GetComponentInChildren<TMP_Text>()?.text == "PAY");
            Assert.AreEqual(ButtonKind.Tinted, pay.Kind);
            Assert.AreEqual(CardPalette.Crystal, pay.LookFor(ButtonState.Normal).Fill);
            Assert.AreEqual(Tokens.Colors.Background, pay.LookFor(ButtonState.Normal).Label);
        }

        [UnityTest]
        public IEnumerator Panels_UseTheSurfaceTokenAndTheRoundedPanelSprite()
        {
            GameLaunch.Setup = new GameSetup(2, seed: 7UL);
            yield return Open();

            var images = Object.FindObjectsByType<Image>(FindObjectsSortMode.None).Where(i => i.isActiveAndEnabled).ToArray();
            var panels = new[]
            {
                images.First(i => i.name == "Middle"),
                images.First(i => i.name == "Background" && i.transform.parent.name == "Vault"),
                images.First(i => i.name == "Background" && i.transform.parent.name == "Move log"),
                images.First(i => i.transform.parent.name == "Opponents"),
            };
            foreach (var panel in panels)
            {
                Assert.AreEqual(Tokens.Colors.Surface, panel.color, $"{panel.name} in {panel.transform.parent.name}");
                Assert.IsNotNull(panel.sprite, $"{panel.name} is rounded.");
                Assert.AreEqual(Tokens.Radius.Panel, panel.pixelsPerUnitMultiplier, 0.001f, panel.name);
            }
        }

        private static void AssertAllHolo(ScreenRenderer renderer, HashSet<string> seen)
        {
            var buttons = renderer.GetComponentsInChildren<Button>().Where(b => b.isActiveAndEnabled && b.transform.Find("Label") != null).ToArray();
            Assert.IsNotEmpty(buttons);
            foreach (var button in buttons)
            {
                Assert.IsInstanceOf<HoloButton>(button, $"{button.name} on {button.transform.parent.name}");
                seen.Add(button.GetComponentInChildren<TMP_Text>().text);
            }
        }

        private static IEnumerator Open()
        {
            SceneManager.LoadScene(GameLaunch.GameScene);
            yield return null;
            yield return null;
            var playback = Object.FindFirstObjectByType<EventPlayer>();
            for (var waited = 0f; playback.IsPlaying && waited < 30f; waited += Time.unscaledDeltaTime) yield return null;
            Assert.IsFalse(playback.IsPlaying);
            yield return null;
        }
    }
}
