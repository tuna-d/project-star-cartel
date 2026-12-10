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
    /// While the viewer pays, the Payment Sheet shows their Table: the Vault as Value Stacks and each Planet Group (the Unassigned
    /// Rogue Planets last) in a column under its Group Header. Non-Crystal cards with positive Cash Value keep their pill; Crystal values
    /// stay in their chip; a card that cannot pay says so; a picked card counts into the meter. The hand sinks away and the Vault door stays
    /// shut. When the payment ends everything returns; another player's payment leaves the Holo Floor be.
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

        private RectTransform DracoColumn => _renderer.Sheet.Groups.Single(g => g.Column.name == "Column Draco").Column;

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
        public IEnumerator WhileTheViewerPays_TheSheetShowsTheVaultStacksAndThePlanetGroupsUnderTheirHeaders([Values(false, true)] bool portrait)
        {
            yield return Open(portrait);
            var session = Paying();
            yield return Draw(session);

            var sheet = _renderer.Sheet;
            Assert.IsNotNull(sheet, "The viewer pays on the Payment Sheet.");
            var vault = sheet.VaultColumn;
            Assert.IsNotNull(vault, "The Vault is a part of the sheet.");
            Assert.AreEqual(session.Screen.Vault.Count, vault.GetComponentsInChildren<CardView>().Length, "Every Vault card lies in its stacks.");
            var root = Bounds(sheet.Root);
            var draco = sheet.Groups.Single(g => g.Column.name == "Column Draco");
            foreach (var part in new[] { vault, draco.Column })
            {
                var bounds = Bounds(part);
                Assert.GreaterOrEqual(bounds.yMin, root.yMin - 1f, part.name + " lies on the sheet.");
                Assert.LessOrEqual(bounds.yMax, root.yMax + 1f, part.name + " lies on the sheet.");
                Assert.GreaterOrEqual(bounds.yMin, CanvasRect.rect.yMin - 1f, part.name + " is on screen.");
            }
            Assert.IsNotNull(draco.Header, "Each Planet Group lies under its Group Header.");
            Assert.IsNull(sheet.PlanetGrid.GetComponentInChildren<Scrollbar>(), "A table that fits has no scroll bar.");
            Assert.GreaterOrEqual(Bounds(draco.Header).yMin, Bounds((RectTransform)draco.Column.GetComponentInChildren<CardView>().transform).yMax - 1f,
                "The header lies over the group's cards.");
            Assert.IsNull(_renderer.Ledger, "The compact paying Ledger is gone: the sheet is where the viewer pays.");
        }

        [UnityTest]
        public IEnumerator OnlyNonCrystalPaymentCardsShowTheirValueUnderTheNameBand([Values(false, true)] bool portrait)
        {
            yield return Open(portrait);
            yield return Draw(Paying());
            foreach (var card in _renderer.Sheet.Root.GetComponentsInChildren<CardView>())
            {
                var badge = card.GetComponentsInChildren<Transform>(true).Single(t => t.name == "CashBadge");
                Assert.AreEqual(card.Definition.Kind != CardKind.Money && card.Definition.CashValue > 0, badge.gameObject.activeInHierarchy,
                    card.name + " keeps Crystal values in the chip and other positive values in the pill.");
                if (card.Definition.Kind == CardKind.Money || card.Definition.CashValue == 0) continue;
                var own = Bounds((RectTransform)card.transform);
                var pill = Bounds((RectTransform)badge);
                var scale = own.width / 200f;
                Assert.AreEqual(own.xMin + CardView.BadgeInset * scale, pill.xMin, 1f, card.name);
                Assert.LessOrEqual(pill.yMax, own.yMax - CardView.PlateHeight * scale, card.name + " pill stays below the name band.");
            }
        }

        [UnityTest]
        public IEnumerator NoCardCarriesAValueBadge_AndRoguePlanetsAreGreyedWithCantPay([Values(false, true)] bool portrait)
        {
            yield return Open(portrait);
            var session = Paying();
            yield return Draw(session);

            var draco = DracoColumn;
            var vault = _renderer.Sheet.VaultColumn;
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

        [UnityTest]
        public IEnumerator CantPayPill_CentresItsGlyphs([Values(TextSize.Percent100, TextSize.Percent130)] TextSize textSize)
        {
            var previous = GameLaunch.Settings.TextSize;
            try
            {
                GameLaunch.Settings.TextSize = textSize;
                GameLaunch.ApplyTextSettings();
                yield return Open(portrait: false);
                yield return Draw(Paying());
                var draco = DracoColumn;
                var rogue = CardOf(draco, "rogue.planet");
                var pill = (RectTransform)draco.Find($"Cant pay {Id(rogue)}");
                AssertPillTextCentred(pill, 1080f, pill.GetComponentInChildren<TMP_Text>());
            }
            finally
            {
                GameLaunch.Settings.TextSize = previous;
                GameLaunch.ApplyTextSettings();
            }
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

        [UnityTest]
        public IEnumerator PickingACard_CountsItsValueIntoTheMeter_AndFillsTheBar([Values(false, true)] bool portrait)
        {
            yield return Open(portrait);
            var session = Paying();
            _renderer.CardClicked += session.ClickCard;
            yield return Draw(session);

            var vaultCard = _renderer.Sheet.VaultColumn.GetComponentsInChildren<CardView>().First();
            var value = session.Screen.Vault.First(c => vaultCard.name.StartsWith(c.Definition.Id)).Definition.CashValue;
            Assert.AreEqual($"{0} / {Crystals.Format(5)}", _renderer.Sheet.Meter.text);
            Assert.AreEqual(0f, _renderer.Sheet.MeterFill.rect.width, 0.01f, "The bar is empty with nothing picked.");
            yield return TapAndDraw(session, vaultCard);

            var sheet = _renderer.Sheet;
            Assert.AreEqual($"{value} / {Crystals.Format(5)}", sheet.Meter.text, "The picked card's value counts into the meter, with no hover needed (touch).");
            Assert.IsNull(OnScreenText.WhyUnreadable(sheet.Meter, CanvasRect), "The meter is readable.");
            Assert.AreEqual(sheet.MeterTrack.rect.width * value / 5f, sheet.MeterFill.rect.width, 0.6f, "The bar fills by the share picked.");
            _renderer.CardClicked -= session.ClickCard;
        }

        [UnityTest]
        public IEnumerator PickingMoreThanIsOwed_ShowsAnOverpayNoteBesideTheMeter([Values(false, true)] bool portrait)
        {
            yield return Open(portrait);
            var session = Paying();
            _renderer.CardClicked += session.ClickCard;
            yield return Draw(session);
            Assert.IsNull(_renderer.Sheet.OverpayNote, "No note while nothing is overpaid.");
            Assert.IsEmpty(_renderer.Sheet.Root.GetComponentsInChildren<TMP_Text>().Where(t => t.name == "Overpay note"));

            // Every payable card, so the picks exceed the debt of 5.
            foreach (var id in session.Screen.SelectableCards.ToArray()) session.ClickCard(id);
            Assert.Greater(session.Screen.Ledger.RowOf(session.Screen.Viewer).ChosenTotal, 5, "The picks exceed the debt.");
            yield return Draw(session);

            var sheet = _renderer.Sheet;
            var note = sheet.OverpayNote;
            Assert.IsNotNull(note, "The meter has an overpay note.");
            StringAssert.StartsWith("overpaid ", note.text);
            StringAssert.EndsWith(", no change", note.text);
            Assert.IsNull(OnScreenText.WhyUnreadable(note, CanvasRect), "The note is readable.");
            Assert.GreaterOrEqual(Bounds(note.rectTransform).xMin, GlyphBounds(sheet.Meter).xMax - 0.5f, "It stands after the meter.");
            _renderer.CardClicked -= session.ClickCard;
        }

        /// <summary>Where the glyphs of <paramref name="text"/> are drawn, in the canvas.</summary>
        private Rect GlyphBounds(TMP_Text text)
        {
            text.ForceMeshUpdate();
            var box = text.textBounds;
            var low = (Vector2)CanvasRect.InverseTransformPoint(text.transform.TransformPoint(box.min));
            var high = (Vector2)CanvasRect.InverseTransformPoint(text.transform.TransformPoint(box.max));
            return Rect.MinMaxRect(Mathf.Min(low.x, high.x), Mathf.Min(low.y, high.y), Mathf.Max(low.x, high.x), Mathf.Max(low.y, high.y));
        }

        [UnityTest]
        public IEnumerator TappingACardOnTheSheet_PicksItAndCountsItIntoTheMeter_TappingAgainTakesItBack([Values(false, true)] bool portrait)
        {
            yield return Open(portrait);
            var session = Paying();
            _renderer.CardClicked += session.ClickCard;
            yield return Draw(session);

            var vaultCard = _renderer.Sheet.VaultColumn.GetComponentsInChildren<CardView>().First();
            var vaultName = vaultCard.name;
            var value = session.Screen.Vault.First(c => vaultCard.name.StartsWith(c.Definition.Id)).Definition.CashValue;
            Assert.IsNull(vaultCard.transform.Find("Chosen check"));
            Assert.IsNull(vaultCard.GetComponent<Outline>(), "A card that is not picked does not glow.");
            Tap(vaultCard);
            Assert.AreEqual(1, session.Screen.ChosenCards.Count);
            yield return Draw(session);

            var picked = _renderer.Sheet.VaultColumn.GetComponentsInChildren<CardView>().Single(c => c.name == vaultName);
            Assert.IsNotNull(picked.transform.Find("Chosen check"), "A picked card shows its check where it lies.");
            Assert.IsNotNull(picked.GetComponent<Outline>(), "A picked card glows.");
            Assert.AreEqual($"{value} / {Crystals.Format(5)}", _renderer.Sheet.Meter.text, "Its value counts into the meter.");

            Tap(picked);
            Assert.IsEmpty(session.Screen.ChosenCards);
            yield return Draw(session);
            Assert.IsNull(_renderer.Sheet.VaultColumn.GetComponentsInChildren<CardView>().Single(c => c.name == vaultName).transform.Find("Chosen check"));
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
            Assert.IsNull(_renderer.Sheet, "The sheet is gone.");
        }

        [UnityTest]
        public IEnumerator TheVaultDoesNotOpenForAPayment_ButStillOpensOutsideOne()
        {
            yield return Open(false);
            var session = Paying();
            yield return Draw(session);
            _renderer.SetVaultOpen(true);
            Assert.IsFalse(_renderer.IsVaultOpen, "The Vault does not open over the sheet while paying.");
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
            Assert.IsNull(_renderer.Sheet, "No sheet: the creditor pays nothing.");
            Assert.AreEqual(before, Bounds(_renderer.HoloFloor), "The Holo Floor stays in place.");
            Assert.AreEqual(handBefore, Bounds(_renderer.HandOf(quiet.Screen.Viewer)), "So does the hand.");
        }
    }
}
