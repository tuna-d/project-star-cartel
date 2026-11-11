using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;
using StarCartel.Presentation;
using TMPro;
using UnityEngine;
using UnityEngine.Accessibility;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace StarCartel.Tests
{
    public class HandAutoSortScreenTests : PlayModeInputFixture
    {
        [TearDown]
        public void ForgetSetup() => GameLaunch.Setup = null;

        [UnityTest]
        public IEnumerator HoverAutoSort_ShowsItsCurrentState_AndExitHidesIt([Values(false, true)] bool on)
        {
            yield return Open();
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var session = HotSeatSession.Start(2, 7UL, openHands: true);
            session.PlaybackFinished();
            session.SetAutoSort(on);
            renderer.Render(session.Screen, false);
            yield return PlayModeWait.Until(() => renderer.HandOf(renderer.Viewer).Find("AutoSort").gameObject.activeInHierarchy,
                "the current Auto-sort control");
            var toggle = renderer.HandOf(renderer.Viewer).Find("AutoSort");
            Assert.IsFalse(toggle.GetComponentsInChildren<TMP_Text>().Any(t => t.text.StartsWith("Auto-sort hand")));
            var pointer = new PointerEventData(EventSystem.current);
            ExecuteEvents.Execute(toggle.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
            var tip = toggle.GetComponentsInChildren<TMP_Text>().SingleOrDefault(t => t.text.StartsWith("Auto-sort hand"));
            Assert.IsNotNull(tip, "Hover explains the Auto-sort icon and state.");
            Assert.AreEqual("Auto-sort hand · " + (on ? "ON" : "OFF"), tip.text);
            ExecuteEvents.Execute(toggle.gameObject, pointer, ExecuteEvents.pointerExitHandler);
            Assert.IsFalse(tip.gameObject.activeInHierarchy, "The tooltip leaves when the pointer leaves.");
        }

        [UnityTest]
        public IEnumerator AutoSort_ReenabledRetainsOneAccessibleNodeAndItsAction()
        {
            yield return Open();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var hierarchy = AssistiveSupport.activeHierarchy;
            var toggle = renderer.HandOf(new PlayerId(0)).Find("AutoSort").gameObject;
            toggle.GetComponent<HoloButton>().onClick.Invoke();
            yield return null;
            toggle = renderer.HandOf(new PlayerId(0)).Find("AutoSort").gameObject;
            for (var cycle = 0; cycle < 3; cycle++)
            {
                toggle.SetActive(false);
                Assert.IsEmpty(hierarchy.rootNodes.Where(n => n.label == "Auto-sort"));
                toggle.SetActive(true);
                var nodes = hierarchy.rootNodes.Where(n => n.label == "Auto-sort").ToArray();
                Assert.AreEqual(1, nodes.Length, "Reopening exposes exactly one Auto-sort control.");
                Assert.AreEqual("On", nodes[0].value);
                Assert.That(nodes[0].state.HasFlag(AccessibilityState.Selected));
            }
            var node = hierarchy.rootNodes.Single(n => n.label == "Auto-sort");
            // Unity has no public screen-reader activation simulator. Deliver the native invocation event.
            var invoked = typeof(AccessibilityNode).GetField("invoked", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(invoked);
            Assert.IsTrue(((System.Func<bool>)invoked.GetValue(node))());
            yield return null;
            Assert.AreEqual("Off", hierarchy.rootNodes.Single(n => n.label == "Auto-sort").value);
            Assert.IsFalse(renderer.HandOf(new PlayerId(0)).Find("AutoSort").GetComponent<HoloButton>().Chosen);
        }

        [UnityTest]
        public IEnumerator AutoSort_DoesNotOverlapEndTurn_InEitherLayout()
        {
            yield return Open();
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var layout = Object.FindFirstObjectByType<DeviceLayout>();
            foreach (var size in new[] { new Vector2Int(1920, 1080), new Vector2Int(1080, 2340) })
            {
                layout.Simulate(DevicePlatform.Web, 720f, size, new Rect(0, 0, size.x, size.y));
                layout.Refresh();
                // Simulating a portrait device also needs a portrait canvas, independent of the batchmode Game view.
                var canvas = layout.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.WorldSpace;
                var scaler = canvas.GetComponent<UnityEngine.UI.CanvasScaler>();
                var reference = scaler.referenceResolution;
                var scale = Mathf.Exp(Mathf.Lerp(Mathf.Log(size.x / reference.x), Mathf.Log(size.y / reference.y), scaler.matchWidthOrHeight));
                ((RectTransform)canvas.transform).sizeDelta = new Vector2(size.x, size.y) / scale;
                Canvas.ForceUpdateCanvases();
                var session = HotSeatSession.Start(Game.Create(2, DeckFactory.CreateDeck(), new Pcg32(7)), openHands: true);
                renderer.Render(session.Screen, false);
                yield return PlayModeWait.Until(() => renderer.HandOf(renderer.Viewer).Find("AutoSort").gameObject.activeInHierarchy,
                    "the current Auto-sort layout");
                Canvas.ForceUpdateCanvases();
                var toggle = (RectTransform)renderer.HandOf(session.Screen.Viewer).Find("AutoSort");
                var endTurn = (RectTransform)renderer.GetComponentsInChildren<UnityEngine.UI.Button>().Single(b => b.name == "EndTurn").transform;
                var iconBounds = BoundsInSafeArea(toggle, layout.SafeArea);
                Assert.IsFalse(iconBounds.Overlaps(BoundsInSafeArea(endTurn, layout.SafeArea)),
                    $"Auto-sort must leave End Turn visible and touchable at {size}.");
                Assert.IsFalse(iconBounds.Overlaps(BoundsInSafeArea(renderer.DrawPile, layout.SafeArea)),
                    $"Auto-sort must leave the Draw portal clear at {size}.");
                Assert.IsTrue(layout.SafeArea.rect.Contains(iconBounds.min), $"Auto-sort foot {iconBounds} stays inside {layout.SafeArea.rect} at {size}.");
                Assert.IsTrue(layout.SafeArea.rect.Contains(iconBounds.max), $"Auto-sort head {iconBounds} stays inside {layout.SafeArea.rect} at {size}.");
                Assert.GreaterOrEqual(toggle.rect.width, 48f);
                Assert.GreaterOrEqual(toggle.rect.height, 48f);
            }
        }

        private static Rect BoundsInSafeArea(RectTransform target, RectTransform safeArea)
        {
            var corners = new Vector3[4];
            target.GetWorldCorners(corners);
            var min = (Vector2)safeArea.InverseTransformPoint(corners[0]);
            var max = (Vector2)safeArea.InverseTransformPoint(corners[2]);
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }
        [UnityTest]
        public IEnumerator ClickingAutoSort_DuringPlayback_AndOnAnAITurn_SortsTheHand([Values(true, false)] bool duringPlayback)
        {
            GameLaunch.Setup = new GameSetup(2, seed: 7UL, openHands: true, seats: new[] { SeatKind.HumanPlayer, SeatKind.AIPlayer });
            yield return PlayModeWait.OpenGameScene();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var screen = Object.FindFirstObjectByType<GameScreen>();
            var session = (HotSeatSession)typeof(GameScreen).GetField("_session", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(screen);
            var endTurn = renderer.GetComponentsInChildren<UnityEngine.UI.Button>().Single(b => b.name == "EndTurn");
            yield return PlayModeWait.Until(() => endTurn.interactable, "End Turn");
            endTurn.onClick.Invoke();
            yield return PlayModeWait.Until(
                () => duringPlayback ? session.Screen.EventsToPlay.Count > 0 : session.Screen.WaitingOnAI != null && session.Screen.EventsToPlay.Count == 0,
                duringPlayback ? "events playing" : "the AI Player deciding");

            var toggle = renderer.HandOf(new PlayerId(0)).Find("AutoSort").GetComponent<HoloButton>();
            Assert.IsTrue(toggle.interactable, "The button is clickable whenever it is shown.");
            toggle.onClick.Invoke();
            yield return null;

            Assert.IsTrue(session.Screen.AutoSort);
            Assert.IsTrue(renderer.HandOf(new PlayerId(0)).Find("AutoSort").GetComponent<HoloButton>().Chosen);
        }

        [UnityTest]
        public IEnumerator ADragAlongTheHand_ReordersItWhileEventsPlay_ButDroppingItOnAZoneDoesNotPlayIt()
        {
            yield return Open();
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var session = HotSeatSession.Start(2, 7UL, openHands: true);
            Assert.Greater(session.Screen.EventsToPlay.Count, 0, "Control: events are still to play on this screen.");
            // The scene's own game screen answers these events with its own game; only this test listens.
            foreach (var name in new[] { "HandCardMoved", "CardDropped" })
                typeof(ScreenRenderer).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(renderer, null);
            renderer.Render(session.Screen, false);
            var moves = new System.Collections.Generic.List<(int Card, int Index)>();
            var drops = new System.Collections.Generic.List<int>();
            renderer.HandCardMoved += (card, index) => moves.Add((card, index));
            renderer.CardDropped += (card, zone) => drops.Add(card);

            var hand = renderer.HandOf(renderer.Viewer);
            var cards = hand.GetComponentsInChildren<CardDrag>().OrderBy(d => ((RectTransform)d.transform).anchoredPosition.x).ToArray();
            Assert.GreaterOrEqual(cards.Length, 2, "Every hand card can be dragged while events play.");
            var from = cards[0];
            var last = (RectTransform)cards[cards.Length - 1].transform;
            Vector2 Centre(RectTransform rect) => RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center));

            var pointer = new PointerEventData(EventSystem.current) { position = Centre((RectTransform)from.transform), button = PointerEventData.InputButton.Left };
            ExecuteEvents.Execute(from.gameObject, pointer, ExecuteEvents.beginDragHandler);
            pointer.position = Centre(last);
            ExecuteEvents.Execute(from.gameObject, pointer, ExecuteEvents.dragHandler);
            ExecuteEvents.Execute(from.gameObject, pointer, ExecuteEvents.endDragHandler);
            Assert.AreEqual(1, moves.Count, "A drag along the hand moves the card while events play.");
            Assert.AreEqual(cards.Length - 1, moves[0].Index, "It lands at the place nearest where it was let go.");

            yield return null;
            var again = hand.GetComponentsInChildren<CardDrag>().First();
            pointer = new PointerEventData(EventSystem.current) { position = Centre((RectTransform)again.transform), button = PointerEventData.InputButton.Left };
            ExecuteEvents.Execute(again.gameObject, pointer, ExecuteEvents.beginDragHandler);
            pointer.position = Centre(renderer.DropAreaOf(DropZone.PlayedPile));
            ExecuteEvents.Execute(again.gameObject, pointer, ExecuteEvents.dragHandler);
            ExecuteEvents.Execute(again.gameObject, pointer, ExecuteEvents.endDragHandler);
            Assert.IsEmpty(drops, "Dropping a card on a zone plays nothing while events play.");
            Assert.AreEqual(1, moves.Count, "Nor does it move the card in the hand.");
        }

        [UnityTest]
        public IEnumerator AutoSortButton_IsTheSameObject_AfterTheHandIsDrawnAgain()
        {
            yield return Open();
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var session = HotSeatSession.Start(2, 7UL, openHands: true);
            session.PlaybackFinished();
            renderer.Render(session.Screen, false);
            var before = renderer.HandOf(renderer.Viewer).Find("AutoSort").gameObject;

            session.SetAutoSort(true);
            renderer.Render(session.Screen, false);

            var after = renderer.HandOf(renderer.Viewer).Find("AutoSort").gameObject;
            Assert.AreSame(before, after, "A click begun on the button still lands after a redraw.");
            Assert.IsTrue(after.GetComponent<HoloButton>().Chosen);
        }

        private static IEnumerator Open()
        {
            GameLaunch.Setup = new GameSetup(2, seed: 7UL);
            yield return PlayModeWait.OpenGameScene();
        }
    }
}
