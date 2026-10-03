using System.Collections;
using System.Linq;
using NUnit.Framework;
using StarCartel.Presentation;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace StarCartel.Tests
{
    /// <summary>Card gestures through their pointer events and the Game scene's real CardZoom.</summary>
    public class CardPointerTests
    {
        private CardPointer _pointer;
        private CardZoom _zoom;
        private int _clicks;

        [UnitySetUp]
        public IEnumerator Ready()
        {
            SceneManager.LoadScene("Game");
            yield return null;
            yield return null;
            var screen = Object.FindFirstObjectByType<GameScreen>();
            screen.enabled = false;
            var playback = Object.FindFirstObjectByType<EventPlayer>();
            var deadline = Time.realtimeSinceStartup + 20f;
            while (playback.IsPlaying && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsFalse(playback.IsPlaying, "Opening events must finish before testing card gestures.");
            _pointer = Object.FindObjectsByType<CardPointer>(FindObjectsSortMode.None)
                .First(p => p.GetComponent<CardView>() != null);
            _zoom = Object.FindFirstObjectByType<CardZoom>();
            _zoom.Close();
            _clicks = 0;
        }

        private static ExtendedPointerEventData Press(UIPointerType type) =>
            new ExtendedPointerEventData(EventSystem.current) { pointerType = type, button = PointerEventData.InputButton.Left };

        [Test]
        public void LeftClick_OnlyCallsTheClickAction_AndRightClickEnlarges()
        {
            var data = Press(UIPointerType.MouseOrPen);
            _pointer.Init(_zoom, null);
            _pointer.OnPointerClick(data);
            Assert.IsFalse(_zoom.IsOpen);

            _pointer.Init(_zoom, () => _clicks++);
            _pointer.OnPointerClick(data);
            Assert.AreEqual(1, _clicks);
            Assert.IsFalse(_zoom.IsOpen);

            data.button = PointerEventData.InputButton.Right;
            _pointer.OnPointerClick(data);
            Assert.IsTrue(_zoom.IsOpen);
            Assert.AreEqual(1, _clicks);
        }

        [UnityTest]
        public IEnumerator LongMousePress_DoesNotEnlarge_AndStillClicks()
        {
            var data = Press(UIPointerType.MouseOrPen);
            _pointer.Init(_zoom, () => _clicks++);
            _pointer.OnPointerDown(data);
            yield return new WaitForSecondsRealtime(0.6f);
            Assert.IsFalse(_zoom.IsOpen);
            _pointer.OnPointerUp(data);
            _pointer.OnPointerClick(data);
            Assert.AreEqual(1, _clicks);
        }

        [UnityTest]
        public IEnumerator LongTouchPress_EnlargesWithoutClicking()
        {
            var data = Press(UIPointerType.Touch);
            _pointer.Init(_zoom, () => _clicks++);
            _pointer.OnPointerDown(data);
            yield return new WaitForSecondsRealtime(0.6f);
            Assert.IsTrue(_zoom.IsOpen);
            _pointer.OnPointerUp(data);
            _pointer.OnPointerClick(data);
            Assert.AreEqual(0, _clicks);
        }

        [UnityTest]
        public IEnumerator TouchMovingPastTheDragThreshold_DoesNotEnlargeOrClick()
        {
            var data = Press(UIPointerType.Touch);
            _pointer.Init(_zoom, () => _clicks++);
            _pointer.OnPointerDown(data);
            data.position = Vector2.one * (EventSystem.current.pixelDragThreshold + 1);
            data.dragging = true;
            yield return new WaitForSecondsRealtime(0.6f);
            Assert.IsFalse(_zoom.IsOpen);
            _pointer.OnPointerUp(data);
            _pointer.OnPointerClick(data);
            Assert.AreEqual(0, _clicks);
        }
    }
}
