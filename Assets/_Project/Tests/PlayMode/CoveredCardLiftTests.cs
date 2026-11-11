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
            yield return new WaitForSecondsRealtime(0.4f);
            Assert.AreEqual(6f, _cards[0].anchoredPosition.y, 0.01f, "It rises.");
            Assert.AreEqual(2, _cards[0].GetSiblingIndex(), "It lies in front of the cards that covered it.");

            ExecuteEvents.Execute(_cards[0].gameObject, Pointer(), ExecuteEvents.pointerExitHandler);
            yield return new WaitForSecondsRealtime(0.4f);
            Assert.AreEqual(0f, _cards[0].anchoredPosition.y, 0.01f);
            for (var i = 0; i < 3; i++)
            {
                Assert.AreEqual(i, _cards[i].GetSiblingIndex(), "The row's order is as before.");
                Assert.AreEqual(i * 40f, _cards[i].anchoredPosition.x, 0.01f, "So is its spacing.");
            }
        }

        [UnityTest]
        public IEnumerator HoldingATouch_DoesTheSame_ButAQuickTapDoesNot()
        {
            ExecuteEvents.Execute(_cards[1].gameObject, Pointer(0), ExecuteEvents.pointerDownHandler);
            yield return new WaitForSecondsRealtime(0.1f);
            Assert.AreEqual(1, _cards[1].GetSiblingIndex(), "A quick tap lifts nothing.");
            yield return new WaitForSecondsRealtime(0.5f);
            Assert.AreEqual(2, _cards[1].GetSiblingIndex(), "Held, it lies in front.");
            Assert.Greater(_cards[1].anchoredPosition.y, 5f);

            ExecuteEvents.Execute(_cards[1].gameObject, Pointer(0), ExecuteEvents.pointerUpHandler);
            yield return new WaitForSecondsRealtime(0.4f);
            Assert.AreEqual(1, _cards[1].GetSiblingIndex(), "Letting go puts it back.");
            Assert.AreEqual(0f, _cards[1].anchoredPosition.y, 0.01f);
        }
    }
}
