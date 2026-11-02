using System.Collections;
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
    /// the Unassigned Rogue Planets last), every card they can pay with carries a value badge, the hand sinks away and the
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
        public IEnumerator EveryCardThatCanPayCarriesItsValueBadge_AndRoguePlanetsAreGreyedWithCantPay([Values(false, true)] bool portrait)
        {
            yield return Open(portrait);
            var session = Paying();
            yield return Draw(session);

            var draco = _renderer.FloorColumns.Single(c => c.name == "Column Draco");
            var vault = _renderer.PaymentVaultColumn;
            Assert.AreEqual(Crystals.Format(4), BadgeText(draco, CardOf(draco, "planet.draco"), "Value badge text"));
            var vaultCard = vault.GetComponentsInChildren<CardView>().First();
            var vaultValue = session.Screen.Vault.First(c => vaultCard.name.StartsWith(c.Definition.Id)).Definition.CashValue;
            Assert.AreEqual(Crystals.Format(vaultValue), BadgeText(vault, vaultCard, "Value badge text"));

            var rogue = CardOf(draco, "rogue.planet");
            Assert.IsNull(BadgeText(draco, rogue, "Value badge text"), "A Rogue Planet carries no badge.");
            Assert.AreEqual("CAN'T PAY", BadgeText(draco, rogue, "Cant pay text"));
            var pill = Bounds((RectTransform)draco.Find($"Cant pay {Id(rogue)}"));
            var own = Bounds((RectTransform)rogue.transform);
            Assert.GreaterOrEqual(pill.xMin, own.xMin - 0.5f, "The pill lies within its own card, not over the column beside it.");
            Assert.LessOrEqual(pill.xMax, own.xMax + 0.5f);
            Assert.LessOrEqual(pill.yMax, own.yMax + 0.5f, "It does not reach up into the card above, picked and lifted or not.");
            Assert.Less(rogue.GetComponentInChildren<CanvasGroup>().alpha, 1f, "A Rogue Planet is greyed.");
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
                .Any(t => t.text == $"Paid {Crystals.Format(value)} / {Crystals.Format(5)}"), "Its value counts into Paid.");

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

            quiet.DropCard(quiet.Screen.Hand.First(c => c.Definition.Id == "tax.regional.draco-andromeda").InstanceId, DropZone.DiscardPile);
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
