using System.Collections;
using NUnit.Framework;
using StarCartel.Presentation;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace StarCartel.Tests
{
    /// <summary>A covered card of a Vault row or the Vault Shelf lifts in front of its neighbours while hovered or held, and the row is as before afterwards.</summary>
    public class CoveredCardLiftTests
    {
        private GameObject _root;
        private RectTransform[] _cards;

        [SetUp]
        public void Build()
        {
            _root = new GameObject("Row", typeof(RectTransform));
            _cards = new RectTransform[3];
            for (var i = 0; i < 3; i++)
            {
                var card = new GameObject("Card " + i, typeof(RectTransform), typeof(Image));
                card.transform.SetParent(_root.transform, false);
                _cards[i] = (RectTransform)card.transform;
                _cards[i].anchoredPosition = new Vector2(i * 40f, 0f);
                _cards[i].sizeDelta = new Vector2(100f, 140f);
                card.AddComponent<CoveredCardLift>().Init(6f, () => false);
            }
        }

        [TearDown]
        public void Clean() => Object.Destroy(_root);

        private static PointerEventData Pointer(int id = -1) =>
            new PointerEventData(EventSystem.current) { pointerId = id, position = new Vector2(-9999f, -9999f) };

        [UnityTest]
        public IEnumerator Hovering_LiftsTheCardInFrontOfItsNeighbours_AndLeavingPutsItBackWhereItWas()
        {
            ExecuteEvents.Execute(_cards[0].gameObject, Pointer(), ExecuteEvents.pointerEnterHandler);
            yield return PlayModeWait.Until(() => Mathf.Abs(_cards[0].anchoredPosition.y - 6f) < 0.01f, "the hovered card to rise");
            Assert.AreEqual(6f, _cards[0].anchoredPosition.y, 0.01f, "It rises.");
            Assert.AreEqual(2, _cards[0].GetSiblingIndex(), "It lies in front of the cards that covered it.");

            ExecuteEvents.Execute(_cards[0].gameObject, Pointer(), ExecuteEvents.pointerExitHandler);
            yield return PlayModeWait.Until(() => _cards[0].GetSiblingIndex() == 0 && Mathf.Abs(_cards[0].anchoredPosition.y) < 0.01f, "the card to be put back");
            Assert.AreEqual(0f, _cards[0].anchoredPosition.y, 0.01f);
            for (var i = 0; i < 3; i++)
            {
                Assert.AreEqual(i, _cards[i].GetSiblingIndex(), "The row's order is as before.");
                Assert.AreEqual(i * 40f, _cards[i].anchoredPosition.x, 0.01f, "So is its spacing.");
            }
        }

        [UnityTest]
        public IEnumerator TheLift_TakesTheSharedRevealTime_OnTheSharedCurve()
        {
            ExecuteEvents.Execute(_cards[0].gameObject, Pointer(), ExecuteEvents.pointerEnterHandler);
            var began = Time.unscaledTime;
            var early = -1f;
            while (_cards[0].anchoredPosition.y < 5.999f && Time.unscaledTime - began < 2f)
            {
                yield return null;
                if (early < 0f && Time.unscaledTime - began >= 0.05f) early = _cards[0].anchoredPosition.y / 6f;
            }
            var took = Time.unscaledTime - began;
            Assert.AreEqual(CardReveal.Seconds, took, 0.07f, "It arrives in the shared time.");
            Assert.Greater(early, 0.5f, "A quarter of the way through the time it is well past halfway: it starts fast.");
        }

        [UnityTest]
        public IEnumerator ALiftLetGoOfMidWay_GoesBackFromWhereItIs_AndNeverRestartsFromRest()
        {
            ExecuteEvents.Execute(_cards[0].gameObject, Pointer(), ExecuteEvents.pointerEnterHandler);
            yield return PlayModeWait.Until(() => _cards[0].anchoredPosition.y > 2f, "the card to be part-way up");
            var before = _cards[0].anchoredPosition.y;

            ExecuteEvents.Execute(_cards[0].gameObject, Pointer(), ExecuteEvents.pointerExitHandler);
            var last = before;
            var until = Time.unscaledTime + 2f;
            while (_cards[0].anchoredPosition.y > 0.01f && Time.unscaledTime < until)
            {
                yield return null;
                var y = _cards[0].anchoredPosition.y;
                Assert.LessOrEqual(y, last + 1e-3f, "It only goes back: no jump up, no restart from rest.");
                last = y;
            }
            Assert.AreEqual(0f, _cards[0].anchoredPosition.y, 0.01f, "And it gets back.");
        }

        [UnityTest]
        public IEnumerator ScrollingAMiniatureRowCancelsTheTouchLift()
        {
            _cards[0].localScale = Vector3.one * 0.28f;
            var rest = _cards[0].anchoredPosition;
            ExecuteEvents.Execute(_cards[0].gameObject, Pointer(0), ExecuteEvents.pointerDownHandler);
            yield return PlayModeWait.Until(() => _cards[0].anchoredPosition.y > rest.y + 5f, "the held miniature to lift");
            ExecuteEvents.Execute(_cards[0].gameObject, Pointer(0), ExecuteEvents.beginDragHandler);
            yield return PlayModeWait.Until(() => _cards[0].GetSiblingIndex() == 0 && _cards[0].anchoredPosition == rest, "scrolling to restore the miniature");
            Assert.IsFalse(_cards[0].GetComponent<CoveredCardLift>().IsLifted);
        }

        [UnityTest]
        public IEnumerator HoldingATouch_DoesTheSame_ButAQuickTapDoesNot()
        {
            ExecuteEvents.Execute(_cards[1].gameObject, Pointer(0), ExecuteEvents.pointerDownHandler);
            // Shorter than HoldSeconds: the wait is the point, a tap that is not held long enough lifts nothing.
            yield return new WaitForSecondsRealtime(0.1f);
            Assert.AreEqual(1, _cards[1].GetSiblingIndex(), "A quick tap lifts nothing.");
            yield return PlayModeWait.Until(() => _cards[1].GetSiblingIndex() == 2 && _cards[1].anchoredPosition.y > 5f, "the held card to lie in front and rise");
            Assert.AreEqual(2, _cards[1].GetSiblingIndex(), "Held, it lies in front.");
            Assert.Greater(_cards[1].anchoredPosition.y, 5f);

            ExecuteEvents.Execute(_cards[1].gameObject, Pointer(0), ExecuteEvents.pointerUpHandler);
            yield return PlayModeWait.Until(() => _cards[1].GetSiblingIndex() == 1 && Mathf.Abs(_cards[1].anchoredPosition.y) < 0.01f, "the released card to be put back");
            Assert.AreEqual(1, _cards[1].GetSiblingIndex(), "Letting go puts it back.");
            Assert.AreEqual(0f, _cards[1].anchoredPosition.y, 0.01f);
        }
    }
}
