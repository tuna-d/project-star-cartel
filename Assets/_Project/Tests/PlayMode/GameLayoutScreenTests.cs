using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;
using StarCartel.Presentation;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace StarCartel.Tests
{
    public class GameLayoutScreenTests : InputTestFixture
    {
        private Mouse _mouse;

        [TearDown]
        public void ForgetSetup() => GameLaunch.Setup = null;

        [UnityTest]
        public IEnumerator OpponentPanels_FollowTurnOrderLeftToRight_ForTwoThroughFivePlayers()
        {
            for (var count = 2; count <= 5; count++)
            {
                var names = Enumerable.Range(1, count).Select(i => $"Seat {i}").ToArray();
                GameLaunch.Setup = new GameSetup(count, names, seed: 7UL);
                yield return Open();

                var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
                var panels = Enumerable.Range(1, count - 1).Select(i => renderer.TableOf(new PlayerId(i))).ToArray();
                Assert.AreEqual(count - 1, panels.Length);
                Assert.IsTrue(panels[0].GetComponentsInChildren<TMP_Text>().Any(t => t.text == "NEXT"));
                for (var i = 1; i < panels.Length; i++)
                    Assert.Less(panels[i - 1].position.x, panels[i].position.x, $"Turn order in a {count}-player game.");
                if (count == 2)
                    Assert.AreEqual(((RectTransform)panels[0].parent).rect.width,
                        panels[0].anchoredPosition.x + panels[0].rect.width, 0.1f, "The single panel keeps its right-edge position.");
            }
        }

        [UnityTest]
        public IEnumerator DiscardPile_ShowsOnlyItsTopCard_AndClickingItOpensEveryCard()
        {
            var warp = DeckFactory.CreateDeck().First(d => d.Id == "action.warp-jump");
            var money = DeckFactory.CreateDeck().First(d => d.Id == "money.1");
            var deck = Enumerable.Repeat(money, 40).ToArray();
            deck[0] = deck[2] = warp;
            var player = new PlayerId(0);
            Func<Game, Command> playWarp = game => new PlayAction(player,
                game.ViewFor(player).Hand.First(c => c.Definition.Id == warp.Id).InstanceId);
            GameLaunch.Setup = new GameSetup(new Scenario("Two discards", "Two Warp Jumps played.", 2,
                deck, new[] { playWarp, playWarp }));
            yield return Open();

            var pile = Object.FindFirstObjectByType<ScreenRenderer>().DiscardPile;
            var pointers = pile.GetComponentsInChildren<CardPointer>();
            Assert.AreEqual(1, pointers.Length, "Only the top card is on the pile.");
            Assert.IsTrue(pile.GetComponentsInChildren<TMP_Text>().Any(t => t.text == "Warp Jump"));
            Assert.IsTrue(pile.GetComponentsInChildren<TMP_Text>().Any(t => t.text.Contains("Draw 2 cards")));

            yield return Click((RectTransform)pointers[0].transform);

            var overlay = Object.FindObjectsByType<Image>(FindObjectsSortMode.None)
                .Single(i => i.isActiveAndEnabled && i.name == "Discard pile" && i.transform.parent.name == "Overlay");
            Assert.AreEqual(2, overlay.GetComponentsInChildren<CardView>().Length, "The whole discard pile still opens.");
        }

        [UnityTest]
        public IEnumerator EmptyDiscardPile_ShowsEmpty_AndOpensAnEmptyPile()
        {
            GameLaunch.Setup = new GameSetup(2, seed: 7UL);
            yield return Open();
            var pile = Object.FindFirstObjectByType<ScreenRenderer>().DiscardPile;
            Assert.IsEmpty(pile.GetComponentsInChildren<CardPointer>());
            Assert.IsTrue(pile.GetComponentsInChildren<TMP_Text>().Any(t => t.text == "EMPTY"));
            yield return Click(pile);
            Assert.IsTrue(Object.FindObjectsByType<TMP_Text>(FindObjectsSortMode.None)
                .Any(t => t.isActiveAndEnabled && t.text == "DISCARD PILE  EMPTY"));
        }

        private IEnumerator Open()
        {
            SceneManager.LoadScene(GameLaunch.GameScene);
            yield return null;
            yield return null;
            _mouse = InputSystem.AddDevice<Mouse>();
            var module = Object.FindFirstObjectByType<InputSystemUIInputModule>();
            module.enabled = false;
            module.enabled = true;
            var playback = Object.FindFirstObjectByType<EventPlayer>();
            for (var waited = 0f; playback.IsPlaying && waited < 30f; waited += Time.unscaledDeltaTime) yield return null;
            Assert.IsFalse(playback.IsPlaying);
            yield return null;
        }

        private IEnumerator Click(RectTransform target)
        {
            Set(_mouse.position, RectTransformUtility.WorldToScreenPoint(null, target.TransformPoint(target.rect.center)));
            yield return null;
            Press(_mouse.leftButton);
            yield return null;
            Release(_mouse.leftButton);
            yield return null;
            yield return null;
        }
    }
}
