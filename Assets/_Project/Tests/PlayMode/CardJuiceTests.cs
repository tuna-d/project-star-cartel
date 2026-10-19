using System.Collections;
using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;
using StarCartel.Presentation;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace StarCartel.Tests
{
    /// <summary>The Human Player's hand sways, a hovered card lifts, and Reduce Motion stops the sway but not the hover.</summary>
    public class CardJuiceTests : PlayModeInputFixture
    {
        private bool _reduceMotionBefore;

        [SetUp]
        public void RememberSetting() => _reduceMotionBefore = GameLaunch.Settings.ReduceMotion;

        [TearDown]
        public void RestoreSetting()
        {
            GameLaunch.Settings.ReduceMotion = _reduceMotionBefore;
            GameLaunch.ApplyMotionSettings();
            GameLaunch.Setup = null;
        }

        [UnityTest]
        public IEnumerator CardsInTheHand_Sway()
        {
            GameLaunch.Settings.ReduceMotion = false;
            yield return Open();

            var cards = Object.FindObjectsByType<CardJuice>(FindObjectsSortMode.None);
            Assert.IsNotEmpty(cards, "Every card in the Human Player's hand has its juice.");
            var swayed = false;
            for (var frame = 0; frame < 30 && !swayed; frame++)
            {
                swayed = cards.Any(card => Mathf.Abs(card.Sway) > 0.01f);
                yield return null;
            }
            Assert.IsTrue(swayed, "At least one card is tipped by its sway.");
        }

        [Test]
        public void Sway_PeaksAtOneDegree_AndRepeatsEverySixSeconds()
        {
            Assert.AreEqual(1.0f, CardJuice.SwayDegrees, 0.0001f);
            Assert.AreEqual(6.0f, CardJuice.SwayPeriod, 0.0001f);
            Assert.AreEqual(1.0f, CardJuice.SwayAt(1.5f, 0f), 0.0001f, "A quarter of the period in, the tip is at its peak.");
            Assert.AreEqual(-1.0f, CardJuice.SwayAt(4.5f, 0f), 0.0001f, "Three quarters in, it is at the other peak.");
            Assert.AreEqual(CardJuice.SwayAt(0.7f, 0.37f), CardJuice.SwayAt(6.7f, 0.37f), 0.0001f, "It repeats every 6 seconds.");
            Assert.AreEqual(-3f, CardJuice.HoverTilt, "Hover tilt is unchanged.");
        }

        [UnityTest]
        public IEnumerator ReduceMotion_StopsTheSway_ButAHoveredCardStillLifts()
        {
            GameLaunch.Settings.ReduceMotion = true;
            yield return Open();
            yield return null;

            var cards = Object.FindObjectsByType<CardJuice>(FindObjectsSortMode.None);
            Assert.IsNotEmpty(cards);
            foreach (var card in cards) Assert.AreEqual(0f, card.Sway, "Cards hold still with Reduce Motion on.");
            Assert.IsFalse(CardIllustration.MotionEnabled, "The card illustrations hold still too.");

            var hovered = cards[0];
            var rest = ((RectTransform)hovered.transform).anchoredPosition;
            hovered.OnPointerEnter(new PointerEventData(EventSystem.current));
            for (var waited = 0f; waited < 0.6f; waited += Time.unscaledDeltaTime) yield return null;

            Assert.Greater(hovered.Hover, 0.9f);
            Assert.Greater(hovered.transform.localScale.x, 1f, "A hovered card grows.");
            Assert.Greater(((RectTransform)hovered.transform).anchoredPosition.y, rest.y, "A hovered card lifts.");

            hovered.OnPointerExit(new PointerEventData(EventSystem.current));
            for (var waited = 0f; waited < 0.6f; waited += Time.unscaledDeltaTime) yield return null;
            Assert.AreEqual(rest.y, ((RectTransform)hovered.transform).anchoredPosition.y, 0.01f, "It settles back where it was.");
            Assert.AreEqual(1f, hovered.transform.localScale.x, 0.001f);
        }

        [UnityTest]
        public IEnumerator ADraggedCard_TakesNeitherSwayNorHover()
        {
            GameLaunch.Settings.ReduceMotion = false;
            yield return Open();

            var card = Object.FindObjectsByType<CardJuice>(FindObjectsSortMode.None).First();
            var rest = ((RectTransform)card.transform).anchoredPosition;
            card.OnPointerEnter(new PointerEventData(EventSystem.current));
            for (var waited = 0f; waited < 0.4f; waited += Time.unscaledDeltaTime) yield return null;

            card.OnBeginDrag(new PointerEventData(EventSystem.current));
            yield return null;

            Assert.AreEqual(0f, card.Hover);
            Assert.AreEqual(1f, card.transform.localScale.x, 0.001f);
            Assert.AreEqual(rest.y, ((RectTransform)card.transform).anchoredPosition.y, 0.01f, "The lift is taken off, so the card follows the pointer from its slot.");
            Assert.AreEqual(Quaternion.identity, card.transform.localRotation);
            card.OnEndDrag(new PointerEventData(EventSystem.current));
        }

        [UnityTest]
        public IEnumerator TouchingAFanCard_LiftsItAboveItsNeighbours_AndSettlesOnRelease()
        {
            GameLaunch.Settings.ReduceMotion = true;
            yield return Open();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var card = renderer.HandOf(new PlayerId(0)).GetComponentsInChildren<CardJuice>().First();
            var rect = (RectTransform)card.transform;
            var rest = rect.anchoredPosition;
            var rotation = rect.localRotation;
            var touch = new UnityEngine.InputSystem.UI.ExtendedPointerEventData(EventSystem.current)
            {
                pointerType = UnityEngine.InputSystem.UI.UIPointerType.Touch,
                pointerId = 42
            };
            ExecuteEvents.Execute(card.gameObject, touch, ExecuteEvents.pointerDownHandler);
            yield return new WaitForSecondsRealtime(0.4f);
            Assert.Greater(rect.anchoredPosition.y, rest.y + 15f);
            Assert.AreEqual(card.transform.parent.childCount - 1, card.transform.GetSiblingIndex(), "The lifted card draws above the overlapping fan.");
            ExecuteEvents.Execute(card.gameObject, touch, ExecuteEvents.pointerUpHandler);
            yield return new WaitForSecondsRealtime(0.3f);
            Assert.AreEqual(rest.y, rect.anchoredPosition.y, 0.01f);
            Assert.Less(Quaternion.Angle(rotation, rect.localRotation), 0.1f, "Release returns to the same fan angle.");
        }

        [UnityTest]
        public IEnumerator ReleasingTheMouseWhileStillOverTheCard_KeepsTheHoverLift()
        {
            GameLaunch.Settings.ReduceMotion = true;
            yield return Open();
            var card = Object.FindFirstObjectByType<ScreenRenderer>().HandOf(new PlayerId(0)).GetComponentsInChildren<CardJuice>().First();
            var data = new PointerEventData(EventSystem.current);
            card.OnPointerEnter(data);
            card.OnPointerDown(data);
            card.OnPointerUp(data);
            yield return new WaitForSecondsRealtime(0.4f);
            Assert.Greater(card.Hover, 0.9f, "A mouse release still hovering over the card keeps it lifted.");
            card.OnPointerExit(data);
            yield return new WaitForSecondsRealtime(0.3f);
            Assert.AreEqual(0f, card.Hover, 0.001f);
        }

        [UnityTest]
        public IEnumerator AutoSortIcon_TogglesAndReportsItsAccessibleNameAndState()
        {
            yield return Open();
            var hierarchy = UnityEngine.Accessibility.AssistiveSupport.activeHierarchy;
            var node = hierarchy.rootNodes.Single(n => n.label == "Auto-sort");
            Assert.AreEqual("Off", node.value);
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var toggle = renderer.HandOf(new PlayerId(0)).Find("AutoSort").GetComponent<HoloButton>();
            Assert.IsFalse(toggle.Chosen);
            toggle.onClick.Invoke();
            yield return null;
            node = hierarchy.rootNodes.Single(n => n.label == "Auto-sort");
            Assert.AreEqual("On", node.value);
            toggle = renderer.HandOf(new PlayerId(0)).Find("AutoSort").GetComponent<HoloButton>();
            Assert.IsTrue(toggle.Chosen);
            toggle.onClick.Invoke();
            yield return null;
            Assert.AreEqual("Off", hierarchy.rootNodes.Single(n => n.label == "Auto-sort").value);
        }

        private static IEnumerator Open()
        {
            GameLaunch.Setup = new GameSetup(2, seed: 7UL);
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
