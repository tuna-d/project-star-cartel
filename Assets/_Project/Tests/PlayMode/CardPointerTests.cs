using System.Collections;
using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;
using StarCartel.Presentation;
using TMPro;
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

        /// <summary>Money and action cards can go to the Vault; Planets carry a value but never can.</summary>
        private static bool IsVaultable(CardDefinition definition) =>
            definition.Kind == CardKind.Money || definition.Kind == CardKind.Action
            || definition.Kind == CardKind.RegionalTaxLevy || definition.Kind == CardKind.UniversalTaxLevy;

        private static bool ShowsPlayMenu() => Object.FindObjectsByType<Image>(FindObjectsSortMode.None)
            .Any(image => image.name == "PlayMenu" && image.isActiveAndEnabled);

        [UnityTest]
        public IEnumerator LeftClick_ShowsTheSelectedCard_ThenItsPlayButtonsStillPlayIt()
        {
            yield return Ready();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            renderer.ReduceMotion = false;
            _pointer = renderer.HandOf(renderer.Viewer).GetComponentsInChildren<CardPointer>()
                .First(pointer => IsVaultable(pointer.GetComponent<CardView>().Definition));
            var definition = _pointer.GetComponent<CardView>().Definition;
            _pointer.OnPointerClick(PointerData(UIPointerType.MouseOrPen));
            var picture = renderer.OverlayArea.GetComponentsInChildren<CardView>().Single();
            Assert.AreEqual(definition, picture.Definition);
            var source = renderer.HandOf(renderer.Viewer).GetComponentsInChildren<CardView>()
                .First(view => view.Definition == definition);
            Assert.IsFalse(source.GetComponent<CardDrag>().enabled, "The lifted source cannot start an invisible drag.");
            Assert.IsTrue(source.GetComponent<CardPointer>().enabled, "Right-click preview remains available.");
            var menu = renderer.OverlayArea.Find("PlayMenu");
            Assert.IsFalse(menu.GetComponent<CanvasGroup>().interactable,
                "Play choices become available when the selected card has landed.");
            yield return new WaitForSecondsRealtime(0.35f);
            Assert.IsTrue(menu.GetComponent<CanvasGroup>().interactable);
            var handCount = renderer.HandOf(renderer.Viewer).GetComponentsInChildren<CardView>().Length;
            menu.GetComponentsInChildren<Button>().Single(button =>
                button.GetComponentInChildren<TMP_Text>().text.StartsWith("Put in Vault")).onClick.Invoke();
            Assert.Less(renderer.HandOf(renderer.Viewer).GetComponentsInChildren<CardView>().Length, handCount,
                "Putting the selected card in the Vault still works after the lift.");
        }

        [UnityTest]
        public IEnumerator LeftClick_WithReduceMotion_ShowsPlayChoicesImmediately_AndCancelKeepsTheCard()
        {
            var reduceMotionBefore = GameLaunch.Settings.ReduceMotion;
            try
            {
                GameLaunch.Settings.ReduceMotion = true;
                yield return Ready();
                var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
                var before = renderer.HandOf(renderer.Viewer).GetComponentsInChildren<CardView>().Length;
                _pointer.OnPointerClick(PointerData(UIPointerType.Touch));
                var menu = renderer.OverlayArea.Find("PlayMenu");
                Assert.IsTrue(menu.GetComponent<CanvasGroup>().interactable);
                menu.GetComponentsInChildren<Button>().Last().onClick.Invoke();
                Assert.IsFalse(ShowsPlayMenu());
                Assert.AreEqual(before, renderer.HandOf(renderer.Viewer).GetComponentsInChildren<CardView>().Length);
            }
            finally
            {
                GameLaunch.Settings.ReduceMotion = reduceMotionBefore;
            }
        }

        [UnityTest]
        public IEnumerator ClickingOutsideOnACommPod_OnlyCancelsWithoutOpeningIt()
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
            Assert.IsFalse(Object.FindFirstObjectByType<ScreenRenderer>().IsCommPodOpen(new PlayerId(1)), "The commPod stays closed.");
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
        public IEnumerator RightClick_LiftsFromTheCard_AndDismissalMovesBackBeforeRestoringIt()
        {
            yield return Ready();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            renderer.ReduceMotion = true;
            renderer.HandSways = false;
            yield return null;
            var source = (RectTransform)_pointer.transform;
            var start = source.TransformPoint(source.rect.center);
            var fanRotation = source.localRotation;
            var eventData = PointerData(UIPointerType.MouseOrPen);
            eventData.button = PointerEventData.InputButton.Right;
            _pointer.OnPointerClick(eventData);
            Assert.IsTrue(_zoom.IsOpen);
            var enlarged = _zoom.GetComponentsInChildren<CardView>().Single();
            var rect = (RectTransform)enlarged.transform;
            Assert.Less(Vector3.Distance(start, rect.TransformPoint(rect.rect.center)), 1f,
                "The enlarged card begins its lift where the source was drawn.");
            yield return new WaitForSecondsRealtime(0.45f);
            Assert.Greater(Vector3.Distance(start, rect.TransformPoint(rect.rect.center)), 20f);
            var centre = rect.TransformPoint(rect.rect.center);
            _zoom.Close();
            Assert.IsFalse(_zoom.IsOpen, "Dismissal stops consuming game input at once.");
            Assert.IsTrue(enlarged.gameObject.activeInHierarchy, "The card remains visible during its return.");
            Assert.Less(Vector3.Distance(centre, rect.TransformPoint(rect.rect.center)), 1f);
            yield return new WaitForSecondsRealtime(0.45f);
            Assert.IsFalse(enlarged.gameObject.activeInHierarchy);
            Assert.Less(Vector3.Distance(start, source.TransformPoint(source.rect.center)), 1f);
            Assert.AreEqual(fanRotation, rect.localRotation, "Reduce Motion returns to the hand fan without decorative tilt.");
        }
        [UnityTest]
        public IEnumerator ASourceRedrawnWhileZoomed_StillReturnsToItsCapturedOrigin()
        {
            yield return Ready();
            var data = PointerData(UIPointerType.MouseOrPen);
            data.button = PointerEventData.InputButton.Right;
            _pointer.OnPointerClick(data);
            yield return new WaitForSecondsRealtime(0.35f);
            var picture = _zoom.GetComponentsInChildren<CardView>().Single();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            renderer.Render(HotSeatSession.Start(Game.Create(2, 7UL), openHands: true).Screen, false);
            yield return null;
            Assert.IsTrue(_pointer == null, "Redrawing retired the original card.");
            Assert.IsTrue(_zoom.IsOpen);
            _zoom.Close();
            Assert.IsTrue(picture.gameObject.activeInHierarchy, "Even a retired source has a return journey.");
            yield return new WaitForSecondsRealtime(0.3f);
            Assert.IsFalse(picture.gameObject.activeInHierarchy);
        }
        [UnityTest]
        public IEnumerator ChangingTheViewer_ClosesThePreviousPlayersZoomImmediately()
        {
            yield return Ready();
            var game = Game.Create(2, 7UL);
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            renderer.Render(HotSeatSession.Start(game, openHands: true).Screen, false);
            yield return null;
            var source = renderer.HandOf(new PlayerId(0)).GetComponentsInChildren<CardPointer>().First();
            var data = PointerData(UIPointerType.MouseOrPen);
            data.button = PointerEventData.InputButton.Right;
            source.OnPointerClick(data);
            Assert.IsTrue(_zoom.IsOpen);
            Assert.IsTrue(game.Execute(new EndTurn(new PlayerId(0))).Accepted);
            renderer.Render(HotSeatSession.Start(game, openHands: true).Screen, false);
            Assert.IsFalse(_zoom.IsOpen, "A new viewer cannot retain the previous viewer's card preview.");
            Assert.IsEmpty(_zoom.GetComponentsInChildren<CardView>(), "Privacy changes leave no returning picture behind.");
        }
        [UnityTest]
        public IEnumerator EveryVisibleCardLocation_CanLiftAndReturn_IncludingMiniatures()
        {
            yield return Ready();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            renderer.ReduceMotion = true;
            renderer.HandSways = false;
            var session = HotSeatSession.Start(Scenarios.Find(Scenarios.TablesInPlay).CreateGame(), openHands: true);
            renderer.Render(session.Screen, false);
            yield return null;
            yield return ZoomAndReturn(renderer.HandOf(session.Screen.Viewer).GetComponentsInChildren<CardPointer>().First());
            renderer.FloorColumns.First().GetComponent<Button>().onClick.Invoke();
            yield return null;
            yield return ZoomAndReturn(renderer.FloorPopover.GetComponentsInChildren<CardPointer>().First());
            renderer.ToggleCommPod(new PlayerId(1));
            yield return new WaitForSecondsRealtime(0.2f);
            var miniature = renderer.CommPodDrawerOf(new PlayerId(1)).GetComponentsInChildren<CardPointer>()
                .First(p => p.GetComponent<CardView>() == null && p.name.StartsWith("planet.lyra#"));
            yield return ZoomAndReturn(miniature, "planet.lyra");
            var vault = renderer.VaultOf(session.Screen.Viewer);
            vault.GetComponent<VaultBubble>().SetOpen(true);
            yield return new WaitForSecondsRealtime(0.2f);
            yield return ZoomAndReturn(vault.GetComponentsInChildren<CardPointer>().First());
            var game = Scenarios.Find(Scenarios.OverTheHandLimit).CreateGame();
            var player = new PlayerId(0);
            Assert.IsTrue(game.Execute(new DiscardCards(player, game.ViewFor(player).Hand.Take(2).Select(c => c.InstanceId).ToArray())).Accepted);
            session = HotSeatSession.Start(game, openHands: true);
            session.InspectDiscardPile();
            renderer.Render(session.Screen, false);
            yield return null;
            yield return ZoomAndReturn(renderer.OverlayArea.GetComponentsInChildren<CardPointer>().First());
            // A privacy cover removes a zoom immediately, without a returning glimpse of the old hand.
            renderer.Render(HotSeatSession.Start(Game.Create(2, 8UL), openHands: true).Screen, false);
            yield return null;
            var handCard = renderer.HandOf(new PlayerId(0)).GetComponentsInChildren<CardPointer>().First();
            var right = PointerData(UIPointerType.MouseOrPen);
            right.button = PointerEventData.InputButton.Right;
            handCard.OnPointerClick(right);
            Assert.IsTrue(_zoom.IsOpen);
            var hidden = HotSeatSession.Start(Game.Create(2, 9UL)).Screen;
            Assert.IsTrue(hidden.ShowsHandoffScreen);
            renderer.Render(hidden, false);
            Assert.IsFalse(_zoom.IsOpen);
            Assert.IsEmpty(_zoom.GetComponentsInChildren<CardView>());
        }

        private IEnumerator ZoomAndReturn(CardPointer pointer, string expected = null)
        {
            var source = (RectTransform)pointer.transform;
            var centre = source.TransformPoint(source.rect.center);
            var data = PointerData(UIPointerType.MouseOrPen);
            data.button = PointerEventData.InputButton.Right;
            pointer.OnPointerClick(data);
            Assert.IsTrue(_zoom.IsOpen, pointer.name);
            var picture = _zoom.GetComponentsInChildren<CardView>().Single();
            Assert.AreEqual(expected ?? pointer.GetComponent<CardView>().Definition.Id, picture.Definition.Id);
            var rect = (RectTransform)picture.transform;
            Assert.Less(Vector3.Distance(centre, rect.TransformPoint(rect.rect.center)), 1f, pointer.name);
            yield return new WaitForSecondsRealtime(0.3f);
            _zoom.Close();
            yield return new WaitForSecondsRealtime(0.25f);
            Assert.IsFalse(_zoom.IsOpen);
            Assert.IsFalse(picture.gameObject.activeInHierarchy);
            Assert.Greater(source.GetComponent<CanvasGroup>().alpha, 0f, "The original drawing is restored.");
        }
        [UnityTest]
        public IEnumerator HowToPlayLink_OfALiftedCard_StillWorks_AndClosesTheZoom()
        {
            yield return Ready();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            renderer.ReduceMotion = true;
            renderer.HandSways = false;
            var session = HotSeatSession.Start(Scenarios.Find(Scenarios.TablesInPlay).CreateGame(), openHands: true);
            renderer.Render(session.Screen, false);
            yield return null;
            var card = renderer.HandOf(session.Screen.Viewer).GetComponentsInChildren<CardPointer>().First();
            CardDefinition chosen = null;
            _zoom.HowItWorksChosen += (definition, _) => chosen = definition;
            var right = PointerData(UIPointerType.MouseOrPen);
            right.button = PointerEventData.InputButton.Right;
            card.OnPointerClick(right);
            yield return new WaitForSecondsRealtime(0.4f);
            Assert.IsTrue(_zoom.IsOpen);
            var link = _zoom.GetComponentsInChildren<Button>(true).First(b => b.name == "How it works");
            Assert.IsTrue(link.gameObject.activeInHierarchy);
            link.onClick.Invoke();
            Assert.IsFalse(_zoom.IsOpen);
            Assert.AreSame(card.GetComponent<CardView>().Definition, chosen);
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
        public IEnumerator TouchLongPress_EnlargesAroundPointFourSeconds_ConsumesTheDrag_AndReturnsOnRelease()
        {
            yield return Ready();
            var data = PointerData(UIPointerType.Touch);
            var rect = (RectTransform)_pointer.transform;
            data.position = data.pressPosition = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center));
            _pointer.Init(_zoom, () => _clicks++);
            _pointer.OnPointerDown(data);
            yield return new WaitForSecondsRealtime(0.44f);
            Assert.IsTrue(_zoom.IsOpen, "A touch held for about 0.4 seconds enlarges the card.");
            var drag = _pointer.GetComponent<CardDrag>();
            Assert.IsNotNull(drag, "The real hand card supports dragging.");
            data.position += Vector2.right * 80f;
            data.dragging = true;
            ExecuteEvents.Execute(_pointer.gameObject, data, ExecuteEvents.beginDragHandler);
            ExecuteEvents.Execute(_pointer.gameObject, data, ExecuteEvents.dragHandler);
            Assert.IsFalse(drag.IsHeld, "Moving after a long press cannot take the card out of the hand.");
            _pointer.OnPointerUp(data);
            _pointer.OnPointerClick(data);
            Assert.IsFalse(_zoom.IsOpen, "Releasing the touch dismisses its preview.");
            Assert.AreEqual(0, _clicks);
            yield return new WaitForSecondsRealtime(0.3f);
            Assert.IsEmpty(_zoom.GetComponentsInChildren<CardView>(), "The preview has returned.");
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
