using System.Collections;
using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;
using StarCartel.Presentation;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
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
            var restScale = hovered.transform.localScale.x;
            hovered.OnPointerEnter(new PointerEventData(EventSystem.current));
            for (var waited = 0f; waited < 0.6f; waited += Time.unscaledDeltaTime) yield return null;

            Assert.Greater(hovered.Hover, 0.9f);
            Assert.Greater(hovered.transform.localScale.x, restScale, "A hovered card grows.");
            Assert.Greater(((RectTransform)hovered.transform).anchoredPosition.y, rest.y, "A hovered card lifts.");

            hovered.OnPointerExit(new PointerEventData(EventSystem.current));
            for (var waited = 0f; waited < 0.6f; waited += Time.unscaledDeltaTime) yield return null;
            Assert.AreEqual(rest.y, ((RectTransform)hovered.transform).anchoredPosition.y, 0.01f, "It settles back where it was.");
            Assert.AreEqual(restScale, hovered.transform.localScale.x, 0.001f);
        }

        [UnityTest]
        public IEnumerator ADraggedCard_TakesNeitherSwayNorHover()
        {
            GameLaunch.Settings.ReduceMotion = false;
            yield return Open();

            var card = Object.FindObjectsByType<CardJuice>(FindObjectsSortMode.None).First();
            var rest = ((RectTransform)card.transform).anchoredPosition;
            var restScale = card.transform.localScale.x;
            card.OnPointerEnter(new PointerEventData(EventSystem.current));
            for (var waited = 0f; waited < 0.4f; waited += Time.unscaledDeltaTime) yield return null;

            card.OnBeginDrag(new PointerEventData(EventSystem.current));
            yield return null;

            Assert.AreEqual(0f, card.Hover);
            Assert.AreEqual(restScale, card.transform.localScale.x, 0.001f);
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
            yield return PlayModeWait.Until(() => rect.anchoredPosition.y > rest.y + 15f, "the touched card to lift");
            Assert.Greater(rect.anchoredPosition.y, rest.y + 15f);
            Assert.AreEqual(card.transform.parent.childCount - 1, card.transform.GetSiblingIndex(), "The lifted card draws above the overlapping fan.");
            ExecuteEvents.Execute(card.gameObject, touch, ExecuteEvents.pointerUpHandler);
            yield return PlayModeWait.Until(() => Mathf.Abs(rect.anchoredPosition.y - rest.y) < 0.01f, "the released card to settle");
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
            yield return PlayModeWait.Until(() => card.Hover > 0.9f, "the hovered card to lift");
            Assert.Greater(card.Hover, 0.9f, "A mouse release still hovering over the card keeps it lifted.");
            card.OnPointerExit(data);
            yield return PlayModeWait.Until(() => card.Hover <= 0.001f, "the card to settle after the pointer left");
            Assert.AreEqual(0f, card.Hover, 0.001f);
        }

        private static Rect WorldBounds(RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            return Rect.MinMaxRect(corners.Min(c => c.x), corners.Min(c => c.y), corners.Max(c => c.x), corners.Max(c => c.y));
        }

        /// <summary>The card in the hand's middle, whose centre no neighbour covers.</summary>
        private static CardJuice MiddleHandCard()
        {
            var cards = Object.FindFirstObjectByType<ScreenRenderer>().HandOf(new PlayerId(0)).GetComponentsInChildren<CardJuice>();
            return cards[cards.Length / 2];
        }

        private static IEnumerator Rest(float seconds)
        {
            for (var waited = 0f; waited < seconds; waited += Time.unscaledDeltaTime) yield return null;
        }

        [UnityTest]
        public IEnumerator ARestingMouse_EnlargesTheCardTo1_7AfterAThirdOfASecond_KeepingItsBottomAndTheOtherCards()
        {
            GameLaunch.Settings.ReduceMotion = false;
            yield return Open();
            var card = MiddleHandCard();
            var rect = (RectTransform)card.transform;
            var others = Object.FindFirstObjectByType<ScreenRenderer>().HandOf(new PlayerId(0)).GetComponentsInChildren<CardJuice>()
                .Where(c => c != card).ToDictionary(c => c, c => ((RectTransform)c.transform).anchoredPosition);
            var restBottom = WorldBounds(rect).yMin;
            var restScale = rect.localScale.x;

            card.OnPointerEnter(new PointerEventData(EventSystem.current));
            yield return Rest(0.2f);
            Assert.Less(rect.localScale.x, 1.2f * restScale, "Before the third of a second only today's small hover shows.");
            yield return PlayModeWait.Until(() => card.Enlarged >= 1f, "the card to finish enlarging");

            Assert.AreEqual(CardJuice.EnlargeScale * restScale, rect.localScale.x, 0.01f);
            Assert.AreEqual(restBottom, WorldBounds(rect).yMin, 8f, "The bottom edge stays in the fan.");
            Assert.Greater(WorldBounds(rect).height, WorldBounds(rect).width, "It stands upright.");
            var areas = Object.FindFirstObjectByType<GameAreas>().All;
            foreach (var banner in new[] { areas[3], areas[4] })
                Assert.IsFalse(WorldBounds(rect).Overlaps(WorldBounds(banner)), $"{banner.name} stays uncovered.");
            foreach (var other in others)
                Assert.AreEqual(other.Value, ((RectTransform)other.Key.transform).anchoredPosition, "The other cards stay where they are.");

            card.OnPointerExit(new PointerEventData(EventSystem.current));
            yield return PlayModeWait.Until(() => card.Enlarged <= 0f && card.Hover <= 0.001f, "the card to return");
            Assert.AreEqual(restScale, rect.localScale.x, 0.001f, "Leaving the card returns it.");
        }

        [UnityTest]
        public IEnumerator ReduceMotion_SnapsTheEnlargedCardWithoutAnimation()
        {
            GameLaunch.Settings.ReduceMotion = true;
            yield return Open();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            renderer.HandSways = false;
            var card = MiddleHandCard();
            var restScale = card.transform.localScale.x;
            card.OnPointerEnter(new PointerEventData(EventSystem.current));
            var deadline = Time.unscaledTime + 2f;
            while (card.Enlarged <= 0f && Time.unscaledTime < deadline) yield return null;
            Assert.AreEqual(1f, card.Enlarged, "It is fully enlarged the moment it starts.");
            yield return null;
            Assert.AreEqual(CardJuice.EnlargeScale * restScale, card.transform.localScale.x, 0.001f);
        }

        [UnityTest]
        public IEnumerator ADraggedCard_IsNotEnlarged_AndAPointerGoneOrATouchNeverEnlarges()
        {
            GameLaunch.Settings.ReduceMotion = false;
            yield return Open();
            var card = MiddleHandCard();
            var restScale = card.transform.localScale.x;
            card.OnPointerEnter(new PointerEventData(EventSystem.current));
            card.OnBeginDrag(new PointerEventData(EventSystem.current));
            yield return Rest(1f);
            Assert.AreEqual(0f, card.Enlarged, "No enlarge while dragging.");
            Assert.AreEqual(restScale, card.transform.localScale.x, 0.001f);
            card.OnEndDrag(new PointerEventData(EventSystem.current));

            var other = Object.FindFirstObjectByType<ScreenRenderer>().HandOf(new PlayerId(0)).GetComponentsInChildren<CardJuice>().First();
            var touch = new ExtendedPointerEventData(EventSystem.current) { pointerType = UIPointerType.Touch, pointerId = 7 };
            other.OnPointerEnter(touch);
            other.OnPointerDown(touch);
            yield return Rest(1f);
            Assert.AreEqual(0f, other.Enlarged, "A finger lifts the card but never enlarges it; long press zooms.");
            other.OnPointerUp(touch);
            other.OnPointerExit(touch);

            var third = Object.FindFirstObjectByType<ScreenRenderer>().HandOf(new PlayerId(0)).GetComponentsInChildren<CardJuice>().Last();
            third.OnPointerEnter(new PointerEventData(EventSystem.current));
            yield return Rest(0.2f);
            third.OnPointerExit(new PointerEventData(EventSystem.current));
            yield return Rest(0.5f);
            Assert.AreEqual(0f, third.Enlarged, "Leaving before the third of a second enlarges nothing.");
        }

        [UnityTest]
        public IEnumerator ASimulatedMouse_RestingOnAHandCard_EnlargesIt_AndMovingAwayReturnsIt()
        {
            GameLaunch.Settings.ReduceMotion = false;
            yield return Open();
            var mouse = UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Mouse>();
            var module = Object.FindFirstObjectByType<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
            module.enabled = false;
            module.enabled = true;
            var card = MiddleHandCard();
            var rect = (RectTransform)card.transform;
            var restScale = rect.localScale.x;
            Set(mouse.position, GrabPoint(rect));
            yield return PlayModeWait.Until(() => card.Enlarged >= 1f, "the mouse resting on the card to enlarge it");
            Assert.AreEqual(CardJuice.EnlargeScale * restScale, rect.localScale.x, 0.01f);

            Set(mouse.position, new Vector2(5f, Screen.height - 5f));
            yield return PlayModeWait.Until(() => card.Enlarged <= 0f && card.Hover <= 0.001f, "the card to return");
            Assert.AreEqual(restScale, rect.localScale.x, 0.001f);
        }

        [UnityTest]
        public IEnumerator ARestingMouse_EnlargesTheCardOnlyAfterSixTenthsOfASecond()
        {
            GameLaunch.Settings.ReduceMotion = false;
            yield return Open();
            Assert.AreEqual(0.6f, CardJuice.EnlargeDwell, 0.0001f);
            var card = MiddleHandCard();
            card.OnPointerEnter(new PointerEventData(EventSystem.current));
            yield return Rest(0.5f);
            Assert.AreEqual(0f, card.Enlarged, "Half a second of rest enlarges nothing yet.");
            yield return PlayModeWait.Until(() => card.Enlarged >= 1f, "the card to enlarge after the rest");
        }

        [UnityTest]
        public IEnumerator AnEnlargedCard_StaysEnlargedWhenTheHandIsDrawnAgainUnderTheMouse_AndShrinksWhenTheMouseLeaves()
        {
            GameLaunch.Settings.ReduceMotion = false;
            yield return Open();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var session = HotSeatSession.Start(2, 7UL, openHands: true);
            session.PlaybackFinished();
            renderer.Render(session.Screen, false);
            yield return null;
            var mouse = UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Mouse>();
            var module = Object.FindFirstObjectByType<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
            module.enabled = false;
            module.enabled = true;
            var card = MiddleHandCard();
            var id = session.Screen.Hand[session.Screen.Hand.Count / 2].InstanceId;
            var rect = (RectTransform)card.transform;
            var restScale = rect.localScale.x;
            Set(mouse.position, GrabPoint(rect));
            yield return PlayModeWait.Until(() => card.Enlarged >= 1f, "the mouse resting on the card to enlarge it");

            renderer.Render(session.Screen, false);
            var again = renderer.FindCard(id).GetComponent<CardJuice>();
            Assert.AreNotSame(card, again, "The hand was built again.");
            Assert.AreEqual(1f, again.Enlarged, "The card shows enlarged at once, without a new rest.");
            yield return Rest(0.3f);
            Assert.AreEqual(1f, again.Enlarged, "It stays enlarged while the pointer is on it.");
            Assert.AreEqual(CardJuice.EnlargeScale * restScale, again.transform.localScale.x, 0.01f);

            Set(mouse.position, new Vector2(5f, Screen.height - 5f));
            yield return PlayModeWait.Until(() => again.Enlarged <= 0f && again.Hover <= 0.001f, "the card to shrink when the pointer leaves");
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
