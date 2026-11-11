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
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace StarCartel.Tests
{
    /// <summary>
    /// While the viewer pays, their Table lies in one row under the Payment Ledger (Vault first, then each Planet Group,
    /// the Unassigned Rogue Planets last), non-Crystal cards with positive Cash Value keep their pill; Crystal values stay in their chip, the hand sinks away and the
    /// Vault door stays shut. When the payment ends everything returns; another player's payment leaves the Holo Floor be.
    /// </summary>
    public class PaymentTableScreenTests : PlayModeInputFixture
    {
        private DeviceLayout _layout;
        private ScreenRenderer _renderer;
        private bool _reduceMotionBefore;

        [SetUp]
        public void RememberMotion() => _reduceMotionBefore = GameLaunch.Settings.ReduceMotion;

        [TearDown]
        public void Cleanup()
        {
            GameLaunch.Setup = null;
            GameLaunch.Settings.ReduceMotion = _reduceMotionBefore;
            GameLaunch.ApplyMotionSettings();
            if (_layout != null) _layout.StopSimulating();
        }

        private IEnumerator Open(bool portrait)
        {
            GameLaunch.Settings.ReduceMotion = true;
            GameLaunch.Setup = new GameSetup(2, seed: 7UL);
            SceneManager.LoadScene(GameLaunch.GameScene);
            yield return null;
            yield return null;
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            _layout = Object.FindFirstObjectByType<DeviceLayout>();
            _renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var canvas = _layout.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var width = portrait ? 720 : 1920;
            var height = portrait ? 1280 : 1080;
            _layout.Simulate(portrait ? DevicePlatform.Mobile : DevicePlatform.Desktop, portrait ? 360f : 800f,
                new Vector2Int(width, height), new Rect(0f, 0f, width, height));
            var scaler = _layout.GetComponent<CanvasScaler>();
            var reference = scaler.referenceResolution;
            var scale = Mathf.Exp(Mathf.Lerp(Mathf.Log(width / reference.x), Mathf.Log(height / reference.y), scaler.matchWidthOrHeight));
            var rect = (RectTransform)canvas.transform;
            rect.sizeDelta = new Vector2(width, height) / scale;
            rect.localScale = Vector3.one;
            rect.position = Vector3.zero;
            yield return null;
            yield return null;
            var playback = Object.FindFirstObjectByType<EventPlayer>();
            for (var waited = 0f; playback.IsPlaying && waited < 30f; waited += Time.unscaledDeltaTime) yield return null;
            Canvas.ForceUpdateCanvases();
        }

        private IEnumerator Draw(HotSeatSession session)
        {
            _renderer.Render(session.Screen, false);
            yield return null;
            Canvas.ForceUpdateCanvases();
        }

        private static HotSeatSession Paying() =>
            HotSeatSession.Start(Scenarios.Find(Scenarios.PaymentDue).CreateGame(), openHands: true);

        private RectTransform CanvasRect => (RectTransform)_layout.transform;

        private Rect Bounds(RectTransform rect) => GameAreas.LocalRect(CanvasRect, rect);

        private static CardView CardOf(RectTransform column, string definitionId) =>
            column.GetComponentsInChildren<CardView>().Single(c => c.name.StartsWith(definitionId));

        /// <summary>The text of the badge (<paramref name="textName"/>) lying in <paramref name="column"/> over <paramref name="card"/>, or null when it has none.</summary>
        private static string BadgeText(RectTransform column, CardView card, string textName)
        {
            var text = column.GetComponentsInChildren<TMP_Text>().SingleOrDefault(t => t.name == textName
                && (t.transform.parent.name == $"Badge {Id(card)}" || t.transform.parent.name == $"Cant pay {Id(card)}"));
            return text != null ? text.text : null;
        }

        private static string Id(CardView card) => card.name.Substring(card.name.IndexOf('#') + 1);

        private static void Tap(CardView card) =>
            card.GetComponent<CardPointer>().OnPointerClick(new PointerEventData(EventSystem.current));

        [UnityTest]
        public IEnumerator WhileTheViewerPays_TheVaultThenThePlanetGroupsLieInOneRowUnderTheLedger([Values(false, true)] bool portrait)
        {
            yield return Open(portrait);
            var session = Paying();
            yield return Draw(session);

            var vault = _renderer.PaymentVaultColumn;
            Assert.IsNotNull(vault, "The Vault is the first column of the laid-out Table.");
            Assert.AreEqual(session.Screen.Vault.Count, vault.GetComponentsInChildren<CardView>().Length, "Every Vault card lies in it.");
            var draco = _renderer.FloorColumns.Single(c => c.name == "Column Draco");
            var ledger = Bounds(_renderer.Ledger.Root);
            foreach (var column in new[] { vault, draco })
            {
                var bounds = Bounds(column);
                Assert.LessOrEqual(bounds.yMax, ledger.yMin + 1f, column.name + " lies under the Ledger, not over the Table.");
                Assert.GreaterOrEqual(bounds.yMin, CanvasRect.rect.yMin - 1f, column.name + " is on screen.");
            }
            Assert.Less(Bounds(vault).xMax, Bounds(draco).xMin + 1f, "The Vault comes first, left of the Planet Groups.");
            Assert.AreEqual(Bounds(vault).yMax, Bounds(draco).yMax, 1f, "They share one row.");
        }

        [UnityTest]
        public IEnumerator OnlyNonCrystalPaymentCardsShowTheirValueOverTheTopLeftNameBand([Values(false, true)] bool portrait)
        {
            yield return Open(portrait);
            yield return Draw(Paying());
            var columns = _renderer.FloorColumns.Concat(new[] { _renderer.PaymentVaultColumn });
            foreach (var column in columns)
            foreach (var card in column.GetComponentsInChildren<CardView>())
            {
                var badge = card.GetComponentsInChildren<Transform>(true).Single(t => t.name == "CashBadge");
                Assert.AreEqual(card.Definition.Kind != CardKind.Money && card.Definition.CashValue > 0, badge.gameObject.activeInHierarchy,
                    card.name + " keeps Crystal values in the chip and other positive values in the pill.");
                if (card.Definition.Kind == CardKind.Money || card.Definition.CashValue == 0) continue;
                var own = Bounds((RectTransform)card.transform);
                var pill = Bounds((RectTransform)badge);
                var scale = own.width / 200f;
                Assert.AreEqual(own.xMin + CardView.BadgeInset * scale, pill.xMin, 1f, card.name);
                Assert.AreEqual(own.yMax - CardView.BadgeInset * scale, pill.yMax, 1f, card.name);
                var below = column.GetComponentsInChildren<CardView>().Where(c => c != card)
                    .Select(c => Bounds((RectTransform)c.transform)).Where(b => b.yMax < own.yMax - 1f);
                foreach (var coveredBy in below)
                    Assert.GreaterOrEqual(pill.yMin, coveredBy.yMax - 1f, "Covered cards keep their value visible.");
            }
        }

        [UnityTest]
        public IEnumerator NoCardCarriesAValueBadge_AndRoguePlanetsAreGreyedWithCantPay([Values(false, true)] bool portrait)
        {
            yield return Open(portrait);
            var session = Paying();
            yield return Draw(session);

            var draco = _renderer.FloorColumns.Single(c => c.name == "Column Draco");
            var vault = _renderer.PaymentVaultColumn;
            foreach (var column in new[] { draco, vault })
            {
                Assert.IsEmpty(column.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("Badge ") || t.name == "Value badge text"),
                    "A payable card carries no gold value badge.");
            }

            var rogue = CardOf(draco, "rogue.planet");
            Assert.AreEqual("CAN'T PAY", BadgeText(draco, rogue, "Cant pay text"));
            var pill = Bounds((RectTransform)draco.Find($"Cant pay {Id(rogue)}"));
            var own = Bounds((RectTransform)rogue.transform);
            Assert.GreaterOrEqual(pill.xMin, own.xMin - 0.5f, "The pill lies within its own card, not over the column beside it.");
            Assert.LessOrEqual(pill.xMax, own.xMax + 0.5f);
            Assert.LessOrEqual(pill.yMax, own.yMax + 0.5f, "It does not reach up into the card above, picked and lifted or not.");
            Assert.Less(rogue.GetComponentInChildren<CanvasGroup>().alpha, 1f, "A Rogue Planet is greyed.");
        }

        private static void Hover(CardView card, bool on)
        {
            var data = new PointerEventData(EventSystem.current);
            if (on) ExecuteEvents.Execute(card.gameObject, data, ExecuteEvents.pointerEnterHandler);
            else ExecuteEvents.Execute(card.gameObject, data, ExecuteEvents.pointerExitHandler);
        }

        private static TMP_Text ValueAbove(CardView card) =>
            card.GetComponentsInChildren<TMP_Text>().SingleOrDefault(t => t.name == "Hover value");

        [UnityTest]
        public IEnumerator HoveringAPayableCard_LiftsItAndShowsItsValueAbove_AndLettingGoPutsItBack([Values(false, true)] bool portrait)
        {
            yield return Open(portrait);
            var session = Paying();
            yield return Draw(session);

            var vaultCard = _renderer.PaymentVaultColumn.GetComponentsInChildren<CardView>().First();
            var value = session.Screen.Vault.First(c => vaultCard.name.StartsWith(c.Definition.Id)).Definition.CashValue;
            var rect = (RectTransform)vaultCard.transform;
            var restY = rect.anchoredPosition.y;
            var restTop = Bounds(rect).yMax;
            Assert.IsNull(ValueAbove(vaultCard), "At rest a card shows no value over it.");

            Hover(vaultCard, true);
            yield return new WaitForSecondsRealtime(0.45f);
            Assert.Greater(rect.anchoredPosition.y, restY, "A hovered payable card lifts like a hand card.");
            var label = ValueAbove(vaultCard);
            Assert.IsNotNull(label, "A hovered payable card shows its value.");
            Assert.AreEqual("+" + Crystals.Format(value), label.text);
            Assert.GreaterOrEqual(Bounds(label.rectTransform).yMin, Bounds(rect).yMax - 1f, "The value lies above the card.");
            Assert.Greater(Bounds(rect).yMax, restTop, "The card is lifted.");

            Hover(vaultCard, false);
            yield return new WaitForSecondsRealtime(0.4f);
            Assert.AreEqual(restY, rect.anchoredPosition.y, 0.5f, "Letting go puts the card back.");
            Assert.IsNull(ValueAbove(vaultCard), "The value goes with the hover.");
        }

        private static IEnumerable<RectTransform> InFrontOf(RectTransform column, CardView card)
        {
            var behind = card.transform.GetSiblingIndex();
            for (var i = behind + 1; i < column.childCount; i++)
            {
                var child = column.GetChild(i);
                if (child.GetComponent<CardView>() != null || (child.name.StartsWith("Cant pay") && !child.name.EndsWith(Id(card))))
                    yield return (RectTransform)child;
            }
        }

        private static IEnumerable<RectTransform> StackedColumns(ScreenRenderer renderer) =>
            new[] { renderer.PaymentVaultColumn }.Concat(renderer.FloorColumns).Where(c => c != null && c.GetComponentsInChildren<CardView>().Length > 1);

        [UnityTest]
        public IEnumerator HoveringACoveredCard_SlidesTheCardsInFrontOfItDown_SoItShowsWhole_AndTheOrderIsKept([Values(false, true)] bool portrait)
        {
            yield return Open(portrait);
            var session = Paying();
            yield return Draw(session);

            var checkedColumns = 0;
            foreach (var column in StackedColumns(_renderer).ToArray())
            {
                var cards = column.GetComponentsInChildren<CardView>();
                var orderBefore = Enumerable.Range(0, column.childCount).Select(i => column.GetChild(i).name).ToArray();
                var restBottoms = cards.Select(c => Mathf.RoundToInt(Bounds((RectTransform)c.transform).yMin)).ToArray();
                var hovered = cards[0];
                Hover(hovered, true);
                yield return new WaitForSecondsRealtime(0.45f);

                var whole = Bounds((RectTransform)hovered.transform);
                foreach (var over in InFrontOf(column, hovered))
                    Assert.LessOrEqual(Bounds(over).yMax, whole.yMin + 1f, $"{column.name}: {over.name} no longer covers the hovered card.");
                CollectionAssert.AreEqual(orderBefore, Enumerable.Range(0, column.childCount).Select(i => column.GetChild(i).name).ToArray(),
                    "Nothing changes sibling order.");

                Hover(hovered, false);
                yield return new WaitForSecondsRealtime(0.45f);
                CollectionAssert.AreEqual(restBottoms, cards.Select(c => Mathf.RoundToInt(Bounds((RectTransform)c.transform).yMin)).ToArray(),
                    $"{column.name}: leaving slides them back.");
                checkedColumns++;
            }
            Assert.Greater(checkedColumns, 0, "At least one stacked column was checked.");
        }

        [UnityTest]
        public IEnumerator DuringTheSlide_NoCardLeavesTheScreen([Values(false, true)] bool portrait)
        {
            yield return Open(portrait);
            var session = Paying();
            yield return Draw(session);
            var screen = CanvasRect.rect;

            foreach (var column in StackedColumns(_renderer).ToArray())
            {
                var first = column.GetComponentsInChildren<CardView>()[0];
                Hover(first, true);
                yield return new WaitForSecondsRealtime(0.45f);
                foreach (var card in column.GetComponentsInChildren<CardView>())
                {
                    var bounds = Bounds((RectTransform)card.transform);
                    Assert.GreaterOrEqual(bounds.yMin, screen.yMin - 1f, $"{column.name}: {card.name} stays on screen.");
                    Assert.LessOrEqual(bounds.yMax, screen.yMax + 1f);
                }
                Hover(first, false);
                yield return new WaitForSecondsRealtime(0.3f);
            }
        }

        [UnityTest]
        public IEnumerator TheCantPayPill_SlidesWithItsCard()
        {
            yield return Open(false);
            var session = Paying();
            yield return Draw(session);
            var draco = _renderer.FloorColumns.Single(c => c.name == "Column Draco");
            var rogue = CardOf(draco, "rogue.planet");
            var first = draco.GetComponentsInChildren<CardView>()[0];
            Assume.That(first != rogue, "The Rogue Planet is not the first card.");
            Hover(first, true);
            yield return new WaitForSecondsRealtime(0.45f);
            var own = Bounds((RectTransform)rogue.transform);
            var pill = Bounds((RectTransform)draco.Find($"Cant pay {Id(rogue)}"));
            Assert.GreaterOrEqual(pill.xMin, own.xMin - 0.5f);
            Assert.GreaterOrEqual(pill.yMin, own.yMin - 0.5f, "The pill went down with its card.");
            Assert.LessOrEqual(pill.yMax, own.yMax + 0.5f);
        }

        [Test]
        public void ReduceMotion_MovesWithoutEasing()
        {
            Assert.AreEqual(0.5f, CardReveal.Shape(0.5f, reduceMotion: true), 1e-5f, "Evenly.");
            Assert.Greater(CardReveal.Shape(0.5f, reduceMotion: false), 0.5f, "Otherwise eased out.");
            Assert.AreEqual(0f, CardReveal.Shape(0f, true));
            Assert.AreEqual(1f, CardReveal.Shape(1f, false));
        }

        [UnityTest]
        public IEnumerator HoveringACardThatCannotPay_DoesNothing()
        {
            yield return Open(false);
            var session = Paying();
            yield return Draw(session);

            var rogue = CardOf(_renderer.FloorColumns.Single(c => c.name == "Column Draco"), "rogue.planet");
            var rect = (RectTransform)rogue.transform;
            var restY = rect.anchoredPosition.y;
            Hover(rogue, true);
            yield return new WaitForSecondsRealtime(0.45f);
            Assert.AreEqual(restY, rect.anchoredPosition.y, 0.01f, "A Rogue Planet does not lift.");
            Assert.IsNull(ValueAbove(rogue));
        }

        /// <summary>
        /// Taps <paramref name="card"/> and draws the session as the game screen would, the screen drawn before the tap being the
        /// last one drawn (the scene's own game screen answers the same click with a screen of its own game, which is put right).
        /// </summary>
        private IEnumerator TapAndDraw(HotSeatSession session, CardView card)
        {
            var before = session.Screen;
            Tap(card);
            _renderer.Render(before, false);
            yield return Draw(session);
        }

        private static IEnumerable<TMP_Text> PickFlights() =>
            Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(t => t.name == "Pick value");

        private static TMP_Text TextIn(RectTransform root, string name) => root.GetComponentsInChildren<TMP_Text>().First(t => t.name == name);

        [UnityTest]
        public IEnumerator PickingACard_SendsItsValueToTheRowTotal_WithNoHoverNeeded_AsOnTouch([Values(false, true)] bool portrait)
        {
            yield return Open(portrait);
            var session = Paying();
            _renderer.CardClicked += session.ClickCard;
            yield return Draw(session);

            var vaultCard = _renderer.PaymentVaultColumn.GetComponentsInChildren<CardView>().First();
            var value = session.Screen.Vault.First(c => vaultCard.name.StartsWith(c.Definition.Id)).Definition.CashValue;
            Assert.IsEmpty(PickFlights());
            yield return TapAndDraw(session, vaultCard);

            var flight = PickFlights().Single();
            Assert.AreEqual("+" + Crystals.Format(value), flight.text, "The picked card's value shows even without a hover (touch).");
            var total = TextIn(_renderer.Ledger.ViewerRow, "Selected");
            Assert.IsTrue(Bounds(total.rectTransform).Contains(Bounds(flight.rectTransform).center),
                "With Reduce Motion the value shows at the row total.");
            yield return new WaitForSecondsRealtime(1.2f);
            Assert.IsEmpty(PickFlights(), "The value is gone once it has landed.");
            _renderer.CardClicked -= session.ClickCard;
        }

        [UnityTest]
        public IEnumerator PickingACard_RisesItsValueBesideTheRowTotal_InsideTheViewersLedgerRow([Values(false, true)] bool portrait)
        {
            yield return Open(portrait);
            GameLaunch.Settings.ReduceMotion = false;
            GameLaunch.ApplyMotionSettings();
            var session = Paying();
            _renderer.CardClicked += session.ClickCard;
            yield return Draw(session);
            yield return new WaitForSecondsRealtime(2f);

            // The first card of a column lies right under its heading: the value must not come up over it.
            yield return TapAndDraw(session, _renderer.PaymentVaultColumn.GetComponentsInChildren<CardView>().First());
            var row = Bounds(_renderer.Ledger.ViewerRow);
            var heading = Bounds((RectTransform)_renderer.PaymentVaultColumn.Find("Label"));
            var seen = 0;
            for (var look = 0; look < 4; look++)
            {
                var flight = PickFlights().SingleOrDefault();
                if (flight == null) break;
                seen++;
                var at = Bounds(flight.rectTransform).center;
                Assert.IsTrue(row.Contains(at), "The value stays inside the viewer's Ledger row while it rises.");
                Assert.IsFalse(heading.Contains(at), "It never lies over a column heading.");
                yield return new WaitForSecondsRealtime(0.15f);
            }
            Assert.Greater(seen, 0, "The value showed.");
            _renderer.CardClicked -= session.ClickCard;
        }

        [UnityTest]
        public IEnumerator SelectingCards_ShowsTheOutcomeLineUnderSelected_AndNoPaidUntilPaid([Values(false, true)] bool portrait)
        {
            yield return Open(portrait);
            var session = Paying();
            _renderer.CardClicked += session.ClickCard;
            yield return Draw(session);
            var row = _renderer.Ledger.ViewerRow;
            Assert.IsEmpty(row.GetComponentsInChildren<TMP_Text>().Where(t => t.name == "Outcome"), "No outcome line before anything is selected.");
            Assert.IsEmpty(row.GetComponentsInChildren<TMP_Text>().Where(t => t.text.StartsWith("Paid")), "\"Paid\" is only shown after paying.");

            Tap(_renderer.PaymentVaultColumn.GetComponentsInChildren<CardView>().First());
            yield return Draw(session);
            row = _renderer.Ledger.ViewerRow;
            var outcome = TextIn(row, "Outcome");
            Assert.AreEqual(session.Screen.PaymentOutcome, outcome.text);
            Assert.IsNull(OnScreenText.WhyUnreadable(outcome, CanvasRect), "The outcome line is readable.");
            Assert.LessOrEqual(Bounds(outcome.rectTransform).yMax, Bounds(TextIn(row, "Selected").rectTransform).yMin + 1f, "It lies under Selected.");
            foreach (var button in row.GetComponentsInChildren<HoloButton>())
                Assert.LessOrEqual(Bounds((RectTransform)button.transform).yMax, Bounds(outcome.rectTransform).yMin + 1f, "The buttons lie below it.");
            _renderer.CardClicked -= session.ClickCard;
        }

        [UnityTest]
        public IEnumerator TappingACardInTheTable_PicksItAndCountsItIntoPaid_TappingAgainTakesItBack([Values(false, true)] bool portrait)
        {
            yield return Open(portrait);
            var session = Paying();
            _renderer.CardClicked += session.ClickCard;
            yield return Draw(session);

            var vaultCard = _renderer.PaymentVaultColumn.GetComponentsInChildren<CardView>().First();
            var vaultName = vaultCard.name;
            var value = session.Screen.Vault.First(c => vaultCard.name.StartsWith(c.Definition.Id)).Definition.CashValue;
            var restY = ((RectTransform)vaultCard.transform).anchoredPosition.y;
            Tap(vaultCard);
            Assert.AreEqual(1, session.Screen.ChosenCards.Count);
            yield return Draw(session);

            var picked = _renderer.PaymentVaultColumn.GetComponentsInChildren<CardView>().Single(c => c.name == vaultName);
            Assert.Greater(((RectTransform)picked.transform).anchoredPosition.y, restY, "A picked card lifts.");
            Assert.IsNotNull(picked.transform.Find("Chosen check"), "A picked card turns teal and shows its check.");
            Assert.LessOrEqual(Bounds((RectTransform)picked.transform).yMax, Bounds((RectTransform)_renderer.PaymentVaultColumn.Find("Label")).yMin + 1f,
                "The lifted card leaves its column header readable.");
            Assert.IsTrue(_renderer.Ledger.ViewerRow.GetComponentsInChildren<TMP_Text>()
                .Any(t => t.text == $"Selected {value} / owes {Crystals.Format(5)}"), "Its value counts into Selected.");

            Tap(picked);
            Assert.IsEmpty(session.Screen.ChosenCards);
            yield return Draw(session);
            Assert.IsNull(_renderer.PaymentVaultColumn.GetComponentsInChildren<CardView>().First().transform.Find("Chosen check"));
            _renderer.CardClicked -= session.ClickCard;
        }

        [UnityTest]
        public IEnumerator TheHandSinksBelowTheScreenEdge_WhileThePlayerPays_AndComesBackAfterwards([Values(false, true)] bool portrait)
        {
            yield return Open(portrait);
            var session = Paying();
            yield return Draw(session);
            var hand = _renderer.HandOf(session.Screen.Viewer);
            Assert.LessOrEqual(Bounds(hand).yMax, CanvasRect.rect.yMin + 1f, "The hand is below the screen edge.");

            foreach (var id in session.Screen.SelectableCards.ToArray())
            {
                session.ClickCard(id);
                if (session.Screen.CanConfirm) break;
            }
            session.Confirm();
            session.PlaybackFinished();
            yield return Draw(session);
            Assert.Greater(Bounds(hand).yMax, CanvasRect.rect.yMin + 100f, "The hand is back on screen.");
            Assert.IsNull(_renderer.PaymentVaultColumn, "The Table row is gone.");
        }

        [UnityTest]
        public IEnumerator TheVaultDoesNotOpenForAPayment_ButStillOpensOutsideOne()
        {
            yield return Open(false);
            var session = Paying();
            yield return Draw(session);
            _renderer.SetVaultOpen(true);
            Assert.IsFalse(_renderer.IsVaultOpen, "The Vault does not open over the Table while paying.");
            Assert.IsFalse(_renderer.VaultOf(session.Screen.Viewer).GetComponentsInChildren<CardView>(true).Any(),
                "The same cards never show in two places.");

            var quiet = HotSeatSession.Start(2, 7UL, openHands: true);
            yield return Draw(quiet);
            _renderer.SetVaultOpen(true);
            Assert.IsTrue(_renderer.IsVaultOpen, "Outside a payment the Vault opens to look at.");
        }

        [UnityTest]
        public IEnumerator AnotherPlayersPayment_LeavesTheHoloFloorWhereItIs()
        {
            yield return Open(false);
            var quiet = HotSeatSession.Start(Scenarios.Find(Scenarios.TaxesToLevy).CreateGame(), openHands: true,
                seats: new[] { SeatKind.HumanPlayer, SeatKind.AIPlayer, SeatKind.AIPlayer });
            yield return Draw(quiet);
            var before = Bounds(_renderer.HoloFloor);
            var handBefore = Bounds(_renderer.HandOf(quiet.Screen.Viewer));

            quiet.DropCard(quiet.Screen.Hand.First(c => c.Definition.Id == "tax.regional.draco-andromeda").InstanceId, DropZone.PlayedPile);
            if (quiet.Screen.SelectableSystems.Count > 0) quiet.SelectSystem(StarSystemId.Draco);
            quiet.Confirm();
            quiet.PlaybackFinished();
            Assert.IsFalse(quiet.Screen.ViewerPays, "The creditor watches the others pay.");
            yield return Draw(quiet);

            Assert.IsNotNull(_renderer.Ledger, "The Ledger shows their progress.");
            Assert.IsNull(_renderer.PaymentVaultColumn);
            Assert.AreEqual(before, Bounds(_renderer.HoloFloor), "The Holo Floor stays in place.");
            Assert.AreEqual(handBefore, Bounds(_renderer.HandOf(quiet.Screen.Viewer)), "So does the hand.");
        }

        [Test]
        public void ThePortraitTable_IsAFourColumnGrid_AndTheLandscapeTableOneRow()
        {
            var portrait = Enumerable.Range(0, 6).Select(i => PaymentTableGrid.CellOf(i, 6, ScreenLayout.Portrait)).ToArray();
            Assert.AreEqual(new[] { 0, 0, 0, 0, 1, 1 }, portrait.Select(c => c.Row).ToArray());
            Assert.AreEqual(new[] { 0, 1, 2, 3, 0, 1 }, portrait.Select(c => c.Column).ToArray());
            Assert.IsTrue(portrait.All(c => c.Rows == 2 && c.Columns == 4), "Rows line up on four columns even when the last is short.");
            var landscape = Enumerable.Range(0, 6).Select(i => PaymentTableGrid.CellOf(i, 6, ScreenLayout.Landscape)).ToArray();
            Assert.IsTrue(landscape.All(c => c.Row == 0 && c.Rows == 1 && c.Columns == 6));
            Assert.AreEqual(new[] { 0, 1, 2, 3, 4, 5 }, landscape.Select(c => c.Column).ToArray());
            var few = PaymentTableGrid.CellOf(1, 2, ScreenLayout.Portrait);
            Assert.AreEqual(2, few.Columns, "Two columns share a single row without padding to four.");
        }
    }
}
