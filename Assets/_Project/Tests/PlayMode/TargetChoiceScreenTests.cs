using System.Collections;
using System.Linq;
using NUnit.Framework;
using StarCartel.Interaction;
using StarCartel.Presentation;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace StarCartel.Tests
{
    /// <summary>Choosing the target of a play on the Game scene, with a simulated mouse.</summary>
    public class TargetChoiceScreenTests : PlayModeInputFixture
    {
        private Mouse _mouse;

        [TearDown]
        public void ForgetSetup() => GameLaunch.Setup = null;

        [UnityTest]
        public IEnumerator ClickingASmallPlanetInAnOpponentsPanel_ChoosesItForASpySatellite()
        {
            // Player 2 has an Andromeda Planet to take; Player 3's Draco is complete, so Player 2's Table opens enlarged.
            GameLaunch.Setup = new GameSetup(Scenarios.Find(Scenarios.PlanetsToTake));
            yield return Open(GameLaunch.GameScene);

            yield return OpenMenuOf("action.spy-satellite", "Steal a Planet");
            yield return Click("Steal a Planet");
            Assert.IsTrue(Shows("Choose a Planet to take"));

            yield return Click("CLOSE");
            Assert.IsTrue(Shows("Choose a Planet to take"), "Closing the enlarged Table leaves the Spy Satellite choosing.");

            var andromeda = SmallCard("planet.andromeda");
            var outline = andromeda.GetComponent<Outline>();
            Assert.IsTrue(outline != null && outline.effectColor == CardPalette.Accent, "The Planet to take is outlined in the accent colour.");
            Assert.IsTrue(andromeda.GetComponentsInParent<CanvasGroup>().All(g => g.alpha == 1f), "The Planet to take is not dimmed.");

            yield return ClickTop(andromeda);

            Assert.IsTrue(ShowsContaining("Andromeda Planet?"), "Clicking the small Planet asks to confirm stealing it.");
        }

        [UnityTest]
        public IEnumerator ClickingAPlanetThatCannotBeChosen_LeavesThePlayWaiting_UntilCancel()
        {
            GameLaunch.Setup = new GameSetup(Scenarios.Find(Scenarios.PlanetsToTake));
            yield return Open(GameLaunch.GameScene);

            yield return OpenMenuOf("action.planet-swap", "Swap Planets");
            yield return Click("Swap Planets");
            yield return Click("CLOSE");

            yield return ClickTop(SmallCard("planet.draco"));
            Assert.IsTrue(Shows("Choose a Planet to take"), "A Planet of a Complete System cannot be taken, and clicking it cancels nothing.");

            yield return Click("CANCEL");
            Assert.IsFalse(Shows("Choose a Planet to take"), "Cancel still cancels the Planet Swap.");
        }

        private IEnumerator Open(string scene)
        {
            SceneManager.LoadScene(scene);
            yield return null;
            yield return null;
            _mouse = InputSystem.AddDevice<Mouse>();
            // The input module picks up the mouse added after it was enabled.
            var module = Object.FindFirstObjectByType<InputSystemUIInputModule>();
            module.enabled = false;
            module.enabled = true;
            yield return null;
        }

        /// <summary>Clicks the hand card of <paramref name="definitionId"/> until its menu offers <paramref name="option"/>, once the deal and draws have played.</summary>
        private IEnumerator OpenMenuOf(string definitionId, string option)
        {
            for (var attempt = 0; attempt < 60 && !Shows(option); attempt++)
            {
                var card = Object.FindObjectsByType<CardView>(FindObjectsSortMode.None)
                    .FirstOrDefault(c => c.isActiveAndEnabled && c.name.StartsWith(definitionId + "#") && c.GetComponent<CardPointer>() != null);
                if (card != null) yield return Click((RectTransform)card.transform);
                yield return new WaitForSecondsRealtime(0.25f);
            }
            Assert.IsTrue(Shows(option), $"The {definitionId} menu offers \"{option}\".");
        }

        /// <summary>The small card of <paramref name="definitionId"/> in an opponent's panel.</summary>
        private static RectTransform SmallCard(string definitionId) =>
            (RectTransform)Object.FindObjectsByType<CardPointer>(FindObjectsSortMode.None)
                .First(p => p.isActiveAndEnabled && p.GetComponent<CardView>() == null && p.name.StartsWith(definitionId + "#")).transform;

        private static bool Shows(string text) =>
            Object.FindObjectsByType<TMP_Text>(FindObjectsSortMode.None).Any(label => label.isActiveAndEnabled && label.text == text);

        private static bool ShowsContaining(string text) =>
            Object.FindObjectsByType<TMP_Text>(FindObjectsSortMode.None).Any(label => label.isActiveAndEnabled && label.text.Contains(text));

        private IEnumerator Click(string label)
        {
            var button = Object.FindObjectsByType<Button>(FindObjectsSortMode.None)
                .First(b => b.isActiveAndEnabled && b.GetComponentInChildren<TMP_Text>()?.text == label);
            yield return Click((RectTransform)button.transform);
        }

        private IEnumerator Click(RectTransform target) => Click(target, target.rect.center);

        /// <summary>Clicks a small card just under its top edge, which the cards fanned below it leave in view.</summary>
        private IEnumerator ClickTop(RectTransform card) => Click(card, new Vector2(card.rect.center.x, card.rect.yMax - 10f));

        private IEnumerator Click(RectTransform target, Vector2 local)
        {
            Set(_mouse.position, RectTransformUtility.WorldToScreenPoint(null, target.TransformPoint(local)));
            yield return null;
            Press(_mouse.leftButton);
            yield return null;
            Release(_mouse.leftButton);
            yield return null;
            yield return null;
        }
    }
}
