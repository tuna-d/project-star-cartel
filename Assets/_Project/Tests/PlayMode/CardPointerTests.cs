using System.Collections;
using System.Linq;
using NUnit.Framework;
using StarCartel.Presentation;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace StarCartel.Tests
{
    /// <summary>Card gestures through their pointer events and the Game scene's real CardZoom.</summary>
    public class CardPointerTests : PlayModeInputFixture
    {
        private CardPointer _pointer;
        private CardZoom _zoom;
        private int _clicks;
        private Mouse _mouse;

        private IEnumerator Ready()
        {
            SceneManager.LoadScene(GameLaunch.GameScene);
            yield return null;
            yield return null;
            var screen = Object.FindFirstObjectByType<GameScreen>();
            screen.enabled = false;
            var handoff = Object.FindObjectsByType<Button>(FindObjectsSortMode.None)
                .FirstOrDefault(button => button.name == "Confirm" && button.transform.parent.name == "Handoff");
            if (handoff != null) handoff.onClick.Invoke();
            var playback = Object.FindFirstObjectByType<EventPlayer>();
            var deadline = Time.realtimeSinceStartup + 20f;
            while (playback.IsPlaying && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsFalse(playback.IsPlaying, "Opening events must finish before testing card gestures.");
            _pointer = Object.FindObjectsByType<CardPointer>(FindObjectsSortMode.None)
                .First(p => p.GetComponent<CardView>() != null);
            _zoom = Object.FindFirstObjectByType<CardZoom>();
            _zoom.Close();
            _clicks = 0;
            _mouse = InputSystem.AddDevice<Mouse>();
            var module = Object.FindFirstObjectByType<InputSystemUIInputModule>();
            module.enabled = false;
            module.enabled = true;
            yield return null;
        }

        private static ExtendedPointerEventData PointerData(UIPointerType type) =>
            new ExtendedPointerEventData(EventSystem.current) { pointerType = type, button = PointerEventData.InputButton.Left };

        [UnityTest]
        public IEnumerator ClickingEmptyTableSpace_CancelsThePlayMenu()
        {
            yield return Ready();
            _pointer.OnPointerClick(PointerData(UIPointerType.MouseOrPen));
            Assert.IsTrue(ShowsPlayMenu());

            Set(_mouse.position, Vector2.zero);
            yield return null;
            Press(_mouse.leftButton);
            yield return null;
            Release(_mouse.leftButton);
            yield return null;

            Assert.IsFalse(ShowsPlayMenu());
            Assert.IsFalse(_zoom.IsOpen);
        }

        private static bool ShowsPlayMenu() => Object.FindObjectsByType<Image>(FindObjectsSortMode.None)
            .Any(image => image.name == "PlayMenu" && image.isActiveAndEnabled);

        [UnityTest]
        public IEnumerator ClickingOutsideOnAnOpponentPanel_OnlyCancelsWithoutOpeningTheTable()
        {
            yield return Ready();
            _pointer.OnPointerClick(PointerData(UIPointerType.MouseOrPen));
            Assert.IsTrue(ShowsPlayMenu());
            var panel = Object.FindObjectsByType<Button>(FindObjectsSortMode.None)
                .First(button => button.transform.parent.name == "Opponents");
            var rect = (RectTransform)panel.transform;
            Set(_mouse.position, RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center)));
            yield return null;
            Press(_mouse.leftButton);
            yield return null;
            Release(_mouse.leftButton);
            yield return null;

            Assert.IsFalse(ShowsPlayMenu());
            Assert.IsFalse(Object.FindObjectsByType<Image>(FindObjectsSortMode.None)
                .Any(image => image.name == "Inspected table" && image.isActiveAndEnabled));
        }

        [UnityTest]
        public IEnumerator LeftClick_OnlyCallsTheClickAction_AndRightClickEnlarges()
        {
            yield return Ready();
            var data = PointerData(UIPointerType.MouseOrPen);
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
            yield return Ready();
            var data = PointerData(UIPointerType.MouseOrPen);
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
            yield return Ready();
            var data = PointerData(UIPointerType.Touch);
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
            yield return Ready();
            var data = PointerData(UIPointerType.Touch);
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
