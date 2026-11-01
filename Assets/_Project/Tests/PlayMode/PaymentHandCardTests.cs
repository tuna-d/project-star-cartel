using System.Collections;
using System.Collections.Generic;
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
using Object = UnityEngine.Object;

namespace StarCartel.Tests
{
    /// <summary>
    /// While a payment is not covered, PAY looks and is disabled: cards are chosen by dropping them on the Ledger's row (from the Vault or the Table)
    /// and taken back by a tap; the hand has sunk out of the way.
    /// </summary>
    public class PaymentHandCardTests : PlayModeInputFixture
    {
        private Mouse _mouse;

        [TearDown]
        public void ForgetSetup() => GameLaunch.Setup = null;

        [UnityTest]
        public IEnumerator VaultAndTableDrops_ChoosePayment_OutsideUnchooses_AndPayCommits()
        {
            yield return OpenUncoveredPayment();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            Assert.IsNotNull(renderer.Ledger?.ViewerRow, "The viewer pays in their row of the Payment Ledger.");
            yield return null;
            var money = Asset("money.3");
            var moneyName = money.name;
            Assert.IsNotNull(Asset("planet.draco"), "The Draco Planet can be chosen on the Holo Floor.");
            var area = renderer.DropAreaOf(DropZone.PaymentArea);
            Assert.IsNotNull(area);

            yield return DragPayment(money, Centre(area));
            AssertPayDisabled("after choosing only 3 Cr");
            Assert.IsNotNull(Asset("money.3").Find("Chosen check"), "The chosen card lies lifted and ticked in the Table.");
            Assert.AreEqual(moneyName, Asset("money.3").name, "The chosen card stays in the Table's Vault column.");

            yield return DragPayment(Asset("planet.draco"), Centre(renderer.DropAreaOf(DropZone.PaymentArea)));
            Assert.IsTrue(PayButton().interactable, "The dropped cards now cover the Bounty.");
            Set(_mouse.position, ClickablePoint(Asset("money.3")));
            yield return null;
            Press(_mouse.leftButton);
            yield return null;
            Release(_mouse.leftButton);
            yield return null;
            AssertPayDisabled("after taking the card back by a tap");
            Assert.IsNull(Asset("money.3").Find("Chosen check"), "The unchosen card loses its check.");

            yield return DragPayment(Asset("money.3"), Centre(renderer.DropAreaOf(DropZone.PaymentArea)));
            Set(_mouse.position, Centre((RectTransform)PayButton().transform));
            yield return null;
            Press(_mouse.leftButton);
            yield return null;
            Release(_mouse.leftButton);
            yield return null;
            var playback = Object.FindFirstObjectByType<EventPlayer>();
            for (var waited = 0f; playback.IsPlaying && waited < 30f; waited += Time.unscaledDeltaTime) yield return null;
            yield return null;
            Assert.IsFalse(Object.FindObjectsByType<HoloButton>(FindObjectsSortMode.None)
                .Any(b => b.isActiveAndEnabled && b.GetComponentInChildren<TMP_Text>()?.text == "PAY"));
            renderer.VaultOf(new PlayerId(0)).GetComponent<VaultBubble>()?.SetOpen(true);
            Assert.IsTrue(renderer.VaultOf(new PlayerId(0)).GetComponentsInChildren<CardView>().Any(c => c.name == moneyName));
            // The creditor is at the screen now: the Planet joined their Holo Floor as a column of its own.
            Assert.AreEqual(0, renderer.Viewer.Index);
            Assert.IsTrue(renderer.FloorColumns.Any(n => n.name == "Column Draco"), "The Draco Planet lies on the creditor's Holo Floor.");
        }

        private IEnumerator DragPayment(RectTransform card, Vector2 to, bool lights = true)
        {
            var from = ClickablePoint(card);
            Set(_mouse.position, from);
            yield return null;
            Press(_mouse.leftButton);
            yield return null;
            for (var step = 1; step <= 10; step++)
            {
                Set(_mouse.position, Vector2.Lerp(from, to, step / 10f));
                yield return null;
            }
            Assert.AreEqual(lights, Object.FindObjectsByType<UnityEngine.UI.Image>(FindObjectsSortMode.None)
                .Any(i => i.isActiveAndEnabled && i.name == "DropHighlight"));
            Release(_mouse.leftButton);
            yield return null;
            yield return null;
        }

        private static RectTransform Asset(string definition)
        {
            var overlay =Object.FindFirstObjectByType<ScreenRenderer>().OverlayArea;
            var cards = Object.FindObjectsByType<CardView>(FindObjectsSortMode.None)
                .Where(c => c.isActiveAndEnabled && c.name.StartsWith(definition + "#") && c.GetComponent<CardDrag>() != null).ToArray();
            return (RectTransform)(cards.FirstOrDefault(c => c.transform.IsChildOf(overlay)) ?? cards.Single()).transform;
        }

        private static Vector2 Centre(RectTransform area) => RectTransformUtility.WorldToScreenPoint(null, area.TransformPoint(area.rect.center));

        private IEnumerator OpenUncoveredPayment()
        {
            var seats = new[] { SeatKind.HumanPlayer, SeatKind.HumanPlayer };
            GameLaunch.Setup = new GameSetup(Scenarios.Find(Scenarios.PaymentDue), openHands: true, seats: seats);
            SceneManager.LoadScene(GameLaunch.GameScene);
            yield return null;
            yield return null;
            _mouse = InputSystem.AddDevice<Mouse>();
            var module = Object.FindFirstObjectByType<InputSystemUIInputModule>();
            module.enabled = false;
            module.enabled = true;
            var playback = Object.FindFirstObjectByType<EventPlayer>();
            for (var waited = 0f; playback.IsPlaying && waited < 30f; waited += Time.unscaledDeltaTime) yield return null;
            Assert.IsFalse(playback.IsPlaying);
            yield return null;
            // The pointer has to be over the window once before the canvas raycasts.
            Set(_mouse.position, new Vector2(Screen.width / 2f, Screen.height / 2f));
            yield return null;
            yield return null;
        }

        private static HoloButton PayButton() => Object.FindObjectsByType<HoloButton>(FindObjectsSortMode.None)
            .Single(b => b.isActiveAndEnabled && b.GetComponentInChildren<TMP_Text>()?.text == "PAY");

        private static void AssertPayDisabled(string when)
        {
            var pay = PayButton();
            Assert.IsFalse(pay.interactable, $"PAY is not interactable {when}.");
            Assert.AreEqual(pay.LookFor(ButtonState.Disabled).Fill, pay.targetGraphic.color, $"PAY is drawn disabled {when}.");
        }

        private static Vector2 ClickablePoint(RectTransform card)
        {
            var hits = new List<RaycastResult>();
            var trace = new List<string>();
            foreach (var y in new[] { 0.5f, 0.75f, 0.9f, 0.25f, 0.1f })
            {
                var local = new Vector2(card.rect.center.x, card.rect.yMin + card.rect.height * y);
                var point = RectTransformUtility.WorldToScreenPoint(null, card.TransformPoint(local));
                hits.Clear();
                EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = point }, hits);
                if (hits.Count > 0 && hits[0].gameObject.transform.IsChildOf(card)) return point;
                trace.Add($"y{y}@{point}: " + (hits.Count == 0 ? "nothing" : hits[0].gameObject.name + " < " + hits[0].gameObject.transform.parent?.name));
            }
            var probe = new List<RaycastResult>(); var probes = new List<string>();
            foreach (var p in new[] { new Vector2(320f, 240f), new Vector2(320f, 400f), new Vector2(100f, 100f), new Vector2(500f, 300f) })
            {
                probe.Clear(); EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = p }, probe);
                probes.Add($"{p}: " + string.Join(">", probe.Take(3).Select(r => r.gameObject.name)));
            }
            var canvas = card.GetComponentInParent<Canvas>().rootCanvas; var corners = new Vector3[4]; card.GetWorldCorners(corners);
            Assert.Fail($"No part of {card.name} can be reached by the pointer: {string.Join("; ", trace)} | probes {string.Join(" / ", probes)} | canvas {((RectTransform)canvas.transform).rect} mode {canvas.renderMode} corners {corners[0]} {corners[2]} active {card.gameObject.activeInHierarchy}");
            return default;
        }
    }
}
