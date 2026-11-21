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
    /// A Tax Levy at its confirm step on the real game screen (spec #386, ticket #387): the Double Taxes in hand can be
    /// reached and clicked with the pointer, and each click changes the confirm text.
    /// </summary>
    public class TaxLevyDoubleTaxScreenTests : PlayModeInputFixture
    {
        private Mouse _mouse;

        [TearDown]
        public void ForgetSetup() => GameLaunch.Setup = null;

        [UnityTest]
        public IEnumerator ARegionalTaxLevyAtTheConfirmStep_TakesDoubleTaxesFromTheHandByClicks()
        {
            GameLaunch.Setup = new GameSetup(Scenarios.Find(Scenarios.TaxesToLevy), openHands: true,
                seats: new[] { SeatKind.HumanPlayer, SeatKind.AIPlayer, SeatKind.AIPlayer });
            yield return LoadGame();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();

            yield return Drag(Asset("tax.regional.draco-andromeda"), Centre(renderer.DropAreaOf(DropZone.PlayedPile)));
            yield return ClickButton("DRACO");
            Assert.IsNotNull(Button("CONFIRM"), "The levy waits to be confirmed.");

            var first = Asset("action.double-tax");
            var firstId = IdOf(first);
            yield return Click(ClickablePoint(first));
            StringAssert.Contains("doubled", BarText(), "Clicking a Double Tax adds it.");

            var second = Asset("action.double-tax", except: firstId);
            yield return Click(ClickablePoint(second));
            StringAssert.Contains("doubled twice", BarText(), "A second Double Tax can be added.");

            yield return Click(ClickablePoint(Asset("action.double-tax", only: firstId)));
            Assert.IsFalse(BarText().Contains("doubled twice"), "Clicking a chosen Double Tax takes it off.");
        }

        [UnityTest]
        public IEnumerator AUniversalTaxLevyChosenFromThePlayMenu_TakesDoubleTaxesFromTheHandByClicks()
        {
            GameLaunch.Setup = new GameSetup(Scenarios.Find(Scenarios.TaxesToLevy), openHands: true,
                seats: new[] { SeatKind.HumanPlayer, SeatKind.AIPlayer, SeatKind.AIPlayer });
            yield return LoadGame();

            yield return Click(ClickablePoint(Asset("tax.universal")));
            for (var t = 0f; t < 1f; t += Time.unscaledDeltaTime) yield return null;
            yield return ClickButton("Charge a player Tax");
            yield return ClickButton("DRACO");
            yield return ClickButton("VEX");
            Assert.IsNotNull(Button("CONFIRM"), "The levy waits to be confirmed.");

            var firstId = IdOf(Asset("action.double-tax"));
            yield return Click(ClickablePoint(Asset("action.double-tax", only: firstId)));
            StringAssert.Contains("doubled", BarText(), "Clicking a Double Tax adds it.");
            yield return Click(ClickablePoint(Asset("action.double-tax", except: firstId)));
            StringAssert.Contains("doubled twice", BarText(), "A second Double Tax can be added.");
        }

        [UnityTest]
        public IEnumerator ARegionalTaxLevyWhoseStarSystemIsPickedOnTheHoloFloor_TakesDoubleTaxesFromTheHandByClicks()
        {
            GameLaunch.Setup = new GameSetup(Scenarios.Find(Scenarios.TaxesToLevy), openHands: true,
                seats: new[] { SeatKind.HumanPlayer, SeatKind.AIPlayer, SeatKind.AIPlayer });
            yield return LoadGame();

            yield return Click(ClickablePoint(Asset("tax.regional.draco-andromeda")));
            for (var t = 0f; t < 1f; t += Time.unscaledDeltaTime) yield return null;
            yield return ClickButton("Charge every opponent Tax");
            var column = Object.FindObjectsByType<RectTransform>(FindObjectsSortMode.None).First(r => r.gameObject.activeInHierarchy && r.name == "Column Draco");
            yield return Click(Centre(column));
            Assert.IsNotNull(Button("CONFIRM"), "The levy waits to be confirmed.");

            var firstId = IdOf(Asset("action.double-tax"));
            yield return Click(ClickablePoint(Asset("action.double-tax", only: firstId)));
            StringAssert.Contains("doubled", BarText(), "Clicking a Double Tax adds it.");
        }

        [UnityTest]
        public IEnumerator ARegionalTaxLevyOnTheSecondTurnAgainstAI_TakesDoubleTaxesFromTheHandByClicks()
        {
            GameLaunch.Setup = new GameSetup(Scenarios.Find(Scenarios.TaxesToLevy), openHands: false,
                seats: new[] { SeatKind.HumanPlayer, SeatKind.AIPlayer, SeatKind.AIPlayer });
            yield return LoadGame();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var screenComponent = Object.FindFirstObjectByType<GameScreen>();
            var endTurn = (UnityEngine.UI.Button)typeof(GameScreen).GetField("endTurnButton",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(screenComponent);
            var playback = Object.FindFirstObjectByType<EventPlayer>();

            // Player 1 ends the turn; the AI Players take theirs; Player 1's second turn begins with two drawn cards.
            endTurn.onClick.Invoke();
            var session0 = (HotSeatSession)typeof(GameScreen).GetField("_session", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(screenComponent);
            var sawOpponentTurn = false;
            for (var waited = 0f; waited < 120f; waited += Time.unscaledDeltaTime)
            {
                if (session0.Screen.InputLocked) sawOpponentTurn = true;
                else if (sawOpponentTurn) break;
                yield return null;
            }
            Assert.IsTrue(sawOpponentTurn && !playback.IsPlaying, "The AI Players took their turns.");
            yield return WaitSeconds(1f);

            yield return Click(ClickablePoint(Asset("tax.regional.draco-andromeda")));
            yield return WaitSeconds(1f);
            yield return ClickButton("Charge every opponent Tax");
            yield return ClickAnyButton("DRACO", "ANDROMEDA");
            Assert.IsNotNull(Button("CONFIRM"), "The levy waits to be confirmed.");

            var firstId = IdOf(Asset("action.double-tax"));
            yield return Click(ClickablePoint(Asset("action.double-tax", only: firstId)));
            StringAssert.Contains("doubled", BarText(), "Clicking a Double Tax adds it.");
        }

        [UnityTest]
        public IEnumerator ARegionalTaxLevysStarSystemButtons_ShowTheTaxEachChoiceWouldChargeEachOpponent()
        {
            GameLaunch.Setup = new GameSetup(Scenarios.Find(Scenarios.TaxesToLevy), openHands: true,
                seats: new[] { SeatKind.HumanPlayer, SeatKind.AIPlayer, SeatKind.AIPlayer });
            yield return LoadGame();

            yield return Click(ClickablePoint(Asset("tax.regional.draco-andromeda")));
            yield return WaitSeconds(1f);
            yield return ClickButton("Charge every opponent Tax");

            AssertEveryChoiceShowsItsTax(TaxPayers.EveryOpponent, "each");
        }

        [UnityTest]
        public IEnumerator AUniversalTaxLevysStarSystemButtons_ShowTheTaxEachChoiceWouldChargeFromOneOpponent()
        {
            GameLaunch.Setup = new GameSetup(Scenarios.Find(Scenarios.TaxesToLevy), openHands: true,
                seats: new[] { SeatKind.HumanPlayer, SeatKind.AIPlayer, SeatKind.AIPlayer });
            yield return LoadGame();

            yield return Click(ClickablePoint(Asset("tax.universal")));
            yield return WaitSeconds(1f);
            yield return ClickButton("Charge a player Tax");

            AssertEveryChoiceShowsItsTax(TaxPayers.OneOpponent, "from one opponent");
        }

        [UnityTest]
        public IEnumerator ADoubleTaxClickedWhileChoosingTheStarSystemOfAUniversalTaxLevy_DoublesTheAmountsOnTheButtons_AndCarriesToConfirming()
        {
            GameLaunch.Setup = new GameSetup(Scenarios.Find(Scenarios.TaxesToLevy), openHands: true,
                seats: new[] { SeatKind.HumanPlayer, SeatKind.AIPlayer, SeatKind.AIPlayer });
            yield return LoadGame();
            yield return Click(ClickablePoint(Asset("tax.universal")));
            yield return WaitSeconds(1f);
            yield return ClickButton("Charge a player Tax");
            var screenComponent = Object.FindFirstObjectByType<GameScreen>();
            var session = (HotSeatSession)typeof(GameScreen).GetField("_session", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(screenComponent);
            var singles = session.Screen.SystemTaxOffers.ToDictionary(o => o.System, o => o.Tax);

            var firstId = IdOf(Asset("action.double-tax"));
            yield return Click(ClickablePoint(Asset("action.double-tax", only: firstId)));

            Assert.IsNotNull(Button("DRACO"), "The Star System is still being chosen.");
            foreach (var offer in session.Screen.SystemTaxOffers)
            {
                Assert.AreEqual(singles[offer.System] * 2, offer.Tax);
                var tax = TaxLine(Button(StarSystems.Get(offer.System).Name.ToUpperInvariant()));
                StringAssert.StartsWith(Crystals.Format(offer.Tax), tax.text, "The button shows the doubled amount.");
                StringAssert.Contains("×2", tax.text);
            }
            yield return ClickButton("DRACO");
            yield return ClickButton("VEX");
            StringAssert.Contains("doubled", BarText(), "The Double Tax carried over to confirming.");
        }

        /// <summary>Each Star System button reads its name above the amount its choice charges and who pays it; CANCEL stays one line.</summary>
        private static void AssertEveryChoiceShowsItsTax(TaxPayers payers, string words)
        {
            var screenComponent = Object.FindFirstObjectByType<GameScreen>();
            var session = (HotSeatSession)typeof(GameScreen).GetField("_session", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(screenComponent);
            var offers = session.Screen.SystemTaxOffers;
            Assert.GreaterOrEqual(offers.Count, 2, "The levy names two Star Systems the viewer owns.");
            foreach (var offer in offers)
            {
                Assert.AreEqual(payers, offer.Payers);
                var name = StarSystems.Get(offer.System).Name.ToUpperInvariant();
                var button = Button(name);
                Assert.IsNotNull(button, $"{name} is shown.");
                var tax = TaxLine(button);
                Assert.IsNotNull(tax, $"{name} shows the Tax under its name.");
                StringAssert.StartsWith(Crystals.Format(offer.Tax), tax.text, $"{name} shows its Tax now.");
                StringAssert.Contains(words, tax.text);
                var nameText = button.GetComponentInChildren<TMP_Text>();
                Assert.Less(tax.rectTransform.position.y, nameText.rectTransform.position.y, "The amount is under the name.");
                Assert.Less(tax.fontSize, nameText.fontSize, "The amount is smaller than the name.");
            }
            Assert.IsNull(TaxLine(Button("CANCEL")), "CANCEL stays one line.");
        }

        private static TMP_Text TaxLine(HoloButton button) =>
            button.GetComponentsInChildren<TMP_Text>().FirstOrDefault(t => t.name == "Tax");

        private static readonly PlayerId Creditor = new PlayerId(0);

        private static IEnumerator WaitSeconds(float seconds)
        {
            for (var t = 0f; t < seconds; t += Time.unscaledDeltaTime) yield return null;
        }

        private IEnumerator ClickAnyButton(params string[] labels)
        {
            var label = labels.First(l => Button(l) != null);
            yield return ClickButton(label);
        }

        private static string BarText() => Object.FindObjectsByType<TMP_Text>(FindObjectsSortMode.None)
            .Where(t => t.isActiveAndEnabled && t.name == "Label" && t.text.StartsWith("Charge")).Select(t => t.text).FirstOrDefault() ?? "";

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

        private static HoloButton Button(string label) => Object.FindObjectsByType<HoloButton>(FindObjectsSortMode.None)
            .FirstOrDefault(b => b.isActiveAndEnabled && b.LabelText() == label);

        private IEnumerator ClickButton(string label)
        {
            var button = Button(label);
            Assert.IsNotNull(button, $"{label} is shown. Buttons: " + string.Join(" | ", Object.FindObjectsByType<HoloButton>(FindObjectsSortMode.None).Where(b => b.isActiveAndEnabled).Select(b => b.LabelText())));
            Assert.IsTrue(button.interactable, $"{label} can be pressed.");
            var at = Centre((RectTransform)button.transform);
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = at }, hits);
            Assert.IsTrue(hits.Count > 0 && hits[0].gameObject.transform.IsChildOf(button.transform),
                $"{label} can be reached; the pointer hits {(hits.Count > 0 ? hits[0].gameObject.name + " under " + hits[0].gameObject.transform.parent.name : "nothing")}.");
            yield return Click(at);
        }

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

        private IEnumerator Drag(RectTransform card, Vector2 to)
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
            Release(_mouse.leftButton);
            yield return null;
            yield return null;
        }

        /// <summary>A card of <paramref name="definition"/> in the hand: not the one with id <paramref name="except"/>, or only the one with id <paramref name="only"/>.</summary>
        private static RectTransform Asset(string definition, int except = -1, int only = -1)
        {
            var cards = Object.FindObjectsByType<CardView>(FindObjectsSortMode.None)
                .Where(c => c.isActiveAndEnabled && c.name.StartsWith(definition + "#") && c.GetComponent<CardDrag>() != null)
                .Select(c => (RectTransform)c.transform)
                .Where(c => IdOf(c) != except && (only < 0 || IdOf(c) == only)).ToArray();
            Assert.IsNotEmpty(cards, $"{definition} is on screen.");
            return cards.First();
        }

        private static int IdOf(RectTransform card) => int.Parse(card.name.Substring(card.name.IndexOf('#') + 1).Split(' ')[0]);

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
    }
}
