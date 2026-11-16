using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using StarCartel.Interaction;
using StarCartel.Presentation;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace StarCartel.Tests
{
    /// <summary>
    /// "Why can't I" (spec #451, ticket #463) on the real game screen with a simulated mouse: a locked entry of the card
    /// detail stays on screen, dimmed and unpressable, and hovering it shows the reason aligned with it; END TURN over the
    /// Hand limit shows its reason on hover before any click.
    /// </summary>
    public class LockedOptionsScreenTests : PlayModeInputFixture
    {
        private Mouse _mouse;

        [TearDown]
        public void ForgetSetup() => GameLaunch.Setup = null;

        [UnityTest]
        public IEnumerator ALockedPlayMenuEntry_IsDimmed_UnpressableAndShowsItsReasonAlignedOnHover()
        {
            GameLaunch.Setup = new GameSetup(Scenarios.Find(Scenarios.PlanetsToTake), openHands: true,
                seats: new[] { SeatKind.HumanPlayer, SeatKind.AIPlayer, SeatKind.AIPlayer });
            yield return LoadGame();

            yield return Click(ClickablePoint(HandCard("action.orbital-colony")));
            yield return Wait(1f);
            var locked = Button("Place on a Space Station");
            Assert.IsNotNull(locked, "The locked entry stays on screen. Buttons: " + Buttons());
            Assert.IsFalse(locked.interactable, "A locked entry cannot be pressed.");
            Assert.IsNotNull(Button("Put in Vault"), "The Vault entry is still there.");
            AssertPadlock(locked.transform, 16f, Tokens.Colors.DisabledButtonLabel);
            var lockTip = locked.GetComponent<LockTip>();
            Assert.IsNotNull(lockTip, "A locked entry carries a tooltip.");
            Assert.IsFalse(lockTip.IsShown, "The tooltip waits for the pointer.");

            Set(_mouse.position, Centre((RectTransform)locked.transform));
            yield return null;
            yield return null;

            Assert.IsTrue(lockTip.IsShown, "Hovering the locked entry shows its reason.");
            Assert.AreEqual("You have no Space Station yet.", lockTip.Tip.GetComponentInChildren<TMP_Text>().text);
            var button = Corners((RectTransform)locked.transform);
            var tip = Corners(lockTip.Tip);
            Assert.AreEqual(button[0].x, tip[0].x, 0.5f, "The tooltip has the button's left edge.");
            Assert.AreEqual(button[2].x - button[0].x, tip[2].x - tip[0].x, 0.5f, "The tooltip has the button's width.");
            Assert.AreEqual(button[0].y, tip[1].y, 6f, "The tooltip hangs right under the button.");

            Press(_mouse.leftButton);
            yield return null;
            Release(_mouse.leftButton);
            yield return null;
            Assert.IsNotNull(Button("Place on a Space Station"), "Pressing a locked entry leaves the menu open.");

            Set(_mouse.position, new Vector2(2f, 2f));
            yield return null;
            yield return null;
            Assert.IsFalse(lockTip.IsShown, "Moving off the entry hides the reason.");
        }

        [UnityTest]
        public IEnumerator EndTurnOverTheHandLimit_ShowsItsReasonOnHoverBeforeAnyClick()
        {
            var over = Scenarios.Find(Scenarios.OverTheHandLimit);
            var blocked = new Scenario("Blocked", "Over the Hand limit with plays left.", over.PlayerCount, over.Deck, over.Script.Take(2).ToArray());
            GameLaunch.Setup = new GameSetup(blocked, openHands: true, seats: new[] { SeatKind.HumanPlayer, SeatKind.AIPlayer });
            yield return LoadGame();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var key = renderer.GetComponentInChildren<ThrusterKey>(true);
            AssertPadlock(key.transform, 14f, Tokens.Colors.Warning);
            Assert.IsFalse(key.ShowsLockTip, "The reason waits for the pointer.");

            Set(_mouse.position, Centre((RectTransform)key.transform));
            yield return null;
            yield return null;

            Assert.IsTrue(key.ShowsLockTip, "Hovering END TURN over the Hand limit shows why before any click.");
            var tip = key.GetComponentsInChildren<TMP_Text>().Single(t => t.name == "Reason");
            Assert.AreEqual("Over the Hand limit: play 2 more cards", tip.text);
            var keyCorners = Corners((RectTransform)key.transform);
            var tipCorners = Corners((RectTransform)tip.transform.parent);
            Assert.AreEqual(keyCorners[0].x, tipCorners[0].x, 0.5f, "The tooltip has the key's left edge.");
            Assert.AreEqual(keyCorners[2].x - keyCorners[0].x, tipCorners[2].x - tipCorners[0].x, 0.5f, "The tooltip has the key's width.");

            Set(_mouse.position, new Vector2(2f, 2f));
            yield return null;
            yield return null;
            Assert.IsFalse(key.ShowsLockTip, "Moving off the key hides the reason.");
        }

        private static void AssertPadlock(Transform control, float size, Color colour)
        {
            var glyph = control.GetComponentsInChildren<UnityEngine.UI.Image>().SingleOrDefault(i => i.name == "Lock");
            Assert.IsNotNull(glyph, "The locked control shows a smooth padlock.");
            Assert.AreEqual(new Vector2(size, size), glyph.rectTransform.sizeDelta);
            Assert.AreEqual(colour, glyph.color);
            Assert.AreEqual(0f, glyph.sprite.texture.GetPixelBilinear(0.5f, 0.35f).a, 0.01f,
                "The keyhole is see-through.");
        }

        private IEnumerator LoadGame()
        {
            SceneManager.LoadScene(GameLaunch.GameScene);
            yield return null;
            yield return null;
            _mouse = InputSystem.AddDevice<Mouse>();
            var module = Object.FindFirstObjectByType<InputSystemUIInputModule>();
            module.enabled = false;
            module.enabled = true;
            var playback = Object.FindFirstObjectByType<EventPlayer>();
            yield return null;
            for (var waited = 0f; playback.IsPlaying && waited < 30f; waited += Time.unscaledDeltaTime) yield return null;
            yield return null;
        }

        private static IEnumerator Wait(float seconds)
        {
            for (var t = 0f; t < seconds; t += Time.unscaledDeltaTime) yield return null;
        }

        private static HoloButton Button(string label) => Object.FindObjectsByType<HoloButton>(FindObjectsSortMode.None)
            .FirstOrDefault(b => b.isActiveAndEnabled && b.LabelText().StartsWith(label));

        private static string Buttons() => string.Join(" | ", Object.FindObjectsByType<HoloButton>(FindObjectsSortMode.None)
            .Where(b => b.isActiveAndEnabled).Select(b => b.LabelText()));

        private IEnumerator Click(Vector2 at)
        {
            Set(_mouse.position, at);
            yield return null;
            Press(_mouse.leftButton);
            yield return null;
            Release(_mouse.leftButton);
            yield return null;
            yield return null;
        }

        private static RectTransform HandCard(string definition)
        {
            var cards = Object.FindObjectsByType<CardView>(FindObjectsSortMode.None)
                .Where(c => c.isActiveAndEnabled && c.name.StartsWith(definition + "#") && c.GetComponent<CardDrag>() != null)
                .Select(c => (RectTransform)c.transform).ToArray();
            Assert.IsNotEmpty(cards, $"{definition} is in the hand.");
            return cards.First();
        }

        private static Vector2 ClickablePoint(RectTransform card)
        {
            var hits = new List<RaycastResult>();
            foreach (var y in new[] { 0.5f, 0.75f, 0.9f, 0.25f, 0.1f })
            {
                var local = new Vector2(card.rect.center.x, card.rect.yMin + card.rect.height * y);
                var point = RectTransformUtility.WorldToScreenPoint(null, card.TransformPoint(local));
                hits.Clear();
                EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = point }, hits);
                if (hits.Count > 0 && hits[0].gameObject.transform.IsChildOf(card)) return point;
            }
            Assert.Fail("No part of the card can be reached by the pointer.");
            return default;
        }

        private static Vector2 Centre(RectTransform area) => RectTransformUtility.WorldToScreenPoint(null, area.TransformPoint(area.rect.center));

        /// <summary>The screen positions of the corners of <paramref name="rect"/>: bottom-left, top-left, top-right, bottom-right.</summary>
        private static Vector2[] Corners(RectTransform rect)
        {
            var world = new Vector3[4];
            rect.GetWorldCorners(world);
            return world.Select(c => RectTransformUtility.WorldToScreenPoint(null, c)).ToArray();
        }
    }
}
