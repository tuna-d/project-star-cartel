using System;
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
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace StarCartel.Tests
{
    /// <summary>
    /// The Payment Ledger on the real game screen: an opponent's Tax Levy opens it, the payers pay in their own row by drag
    /// and by tap, "Selected x / owes y" is readable, and it stays open until the last payer has paid, then sends the cards on to the
    /// receiver and closes. Also what a payer's row shows once their cards have landed.
    /// </summary>
    public class PaymentLedgerScreenTests : PlayModeInputFixture
    {
        private static readonly PlayerId Creditor = new PlayerId(0);
        private static readonly PlayerId Payer = new PlayerId(1);

        private Mouse _mouse;
        private bool _reduceMotionBefore;

        [SetUp]
        public void RememberSettings() => _reduceMotionBefore = GameLaunch.Settings.ReduceMotion;

        [TearDown]
        public void ForgetSetup()
        {
            GameLaunch.Setup = null;
            GameLaunch.Settings.ReduceMotion = _reduceMotionBefore;
        }

        /// <summary>What the ledger showed once the payer's row had filled, and what the screen did around it.</summary>
        private sealed class Watched
        {
            public LedgerView Panel;
            public PaymentLedger Scene;
            public int[] Landed;
            public string Total;
            public string Note;
            public string Title;
            public bool VaultOpenBefore;
            public bool SawVaultOpen;
            public bool SawSpark;
        }

        [UnityTest]
        public IEnumerator TheLedger_IsACompactTopStrip_WithTheViewerAboveOtherPayers([Values(false, true)] bool portrait)
        {
            GameLaunch.Settings.ReduceMotion = true;
            GameLaunch.Setup = new GameSetup(Scenarios.Find(Scenarios.TaxesToLevy), openHands: true);
            yield return LoadGame();
            if (portrait) yield return UsePhoneScreen();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var session = HotSeatSession.Start(Scenarios.Find(Scenarios.TaxesToLevy).CreateGame(), openHands: true);
            session.DropCard(session.Screen.Hand.First(c => c.Definition.Id == "tax.regional.draco-andromeda").InstanceId, DropZone.PlayedPile);
            if (session.Screen.SelectableSystems.Count > 0) session.SelectSystem(StarSystemId.Draco);
            session.Confirm();
            session.PlaybackFinished();
            // The second payer still gets the prominent pane, above the first payer's pill.
            session.ClickCard(session.Screen.Vault.First(c => c.Definition.Id == "money.5").InstanceId);
            session.Confirm();
            session.PlaybackFinished();
            renderer.Render(session.Screen, false);
            yield return null;
            Canvas.ForceUpdateCanvases();
            var ledger = renderer.Ledger;
            var root = ledger.Root;
            var avatars = root.GetComponentsInChildren<PlayerAvatar>();
            Assert.AreEqual(ledger.Ledger.Rows.Count, avatars.Length, "Every payer is shown as the shared Dial.");
            foreach (var row in ledger.Ledger.Rows)
            {
                var initial = PlayerAvatar.InitialOf(session.Screen.NameOf(row.Payer));
                var colour = Color.HSVToRGB((0.52f + 0.17f * row.Payer.Index) % 1f, 0.5f, 0.85f);
                var avatar = avatars.Single(a => a.Colour == colour);
                Assert.AreEqual(initial, avatar.Initial);
                Assert.IsTrue(Enumerable.Range(0, PlayerAvatar.SegmentCount).All(avatar.IsSegmentFull));
            }
            Assert.Less(ledger.ViewerRow.anchoredPosition.y * -1f,
                ((RectTransform)root.Find("Row 0")).anchoredPosition.y * -1f, "Your pane comes before the other payers.");
            var canvas = (RectTransform)root.GetComponentInParent<Canvas>().rootCanvas.transform;
            var bounds = GameAreas.LocalRect(canvas, root);
            var table = GameAreas.LocalRect(canvas, renderer.TableOf(session.Screen.Viewer));
            Assert.GreaterOrEqual(bounds.yMin, table.yMax - 0.5f, "The Ledger leaves the Table visible below it.");
            Assert.GreaterOrEqual(bounds.yMax, canvas.rect.yMax - (portrait ? 405f : 255f));
            foreach (var label in root.GetComponentsInChildren<TMP_Text>().Where(t => !string.IsNullOrWhiteSpace(t.text) && !t.transform.IsChildOf(root.Find("Played card"))))
                Assert.IsNull(OnScreenText.WhyUnreadable(label, canvas), label.name + " stays readable.");
            foreach (var button in ledger.ViewerRow.GetComponentsInChildren<HoloButton>())
            {
                var label = button.GetComponentInChildren<TMP_Text>();
                label.ForceMeshUpdate();
                Assert.IsFalse(label.isTextTruncated, button.name + " must show its whole action name.");
            }
            if (!portrait)
            {
                var log = (RectTransform)Object.FindFirstObjectByType<MoveLogView>().transform;
                foreach (var button in ledger.ViewerRow.GetComponentsInChildren<HoloButton>())
                    Assert.IsFalse(GameAreas.LocalRect(canvas, (RectTransform)button.transform).Overlaps(GameAreas.LocalRect(canvas, log)),
                        $"The Move Log {GameAreas.LocalRect(canvas, log)} must not cover payment control {button.name} {GameAreas.LocalRect(canvas, (RectTransform)button.transform)}.");
                var paid = GameAreas.LocalRect(root, Text(root, "Selected").rectTransform);
                foreach (var button in ledger.ViewerRow.GetComponentsInChildren<HoloButton>())
                    Assert.LessOrEqual(GameAreas.LocalRect(root, (RectTransform)button.transform).yMax, paid.yMin + 0.5f,
                        "Controls lie on their own line below the Selected line.");
            }
        }

        [UnityTest]
        public IEnumerator PaidAndSelectedCards_StartAtLeastTwelvePixelsAfterTheSharedNameColumn(
            [Values(false, true)] bool portrait, [Values("Nyra", "ZAELORIAN VANTAB")] string viewerName)
        {
            GameLaunch.Settings.ReduceMotion = true;
            var scenario = Scenarios.Find(Scenarios.TaxesToLevy);
            GameLaunch.Setup = new GameSetup(scenario, openHands: true);
            yield return LoadGame();
            yield return UseLedgerScreen(portrait);
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var names = new[] { "Admiral Starfall", "TUNA-D", viewerName };
            var session = HotSeatSession.Start(scenario, names, openHands: true);
            session.DropCard(session.Screen.Hand.First(c => c.Definition.Id == "tax.regional.draco-andromeda").InstanceId, DropZone.PlayedPile);
            if (session.Screen.SelectableSystems.Count > 0) session.SelectSystem(StarSystemId.Draco);
            session.Confirm();
            session.PlaybackFinished();
            session.ClickCard(session.Screen.Vault.First(c => c.Definition.Id == "money.3").InstanceId);
            session.Confirm();
            session.PlaybackFinished();
            renderer.Render(session.Screen, false);
            yield return PlayModeWait.Until(() => renderer.Ledger?.ViewerRow != null && !renderer.PaymentMotionPlaying, "the viewer's payment row");
            var before = NameWidth(renderer.Ledger.ViewerRow);

            session.ClickCard(session.Screen.Vault.First(c => c.Definition.Id == "money.4").InstanceId);
            renderer.Render(session.Screen, false);
            Canvas.ForceUpdateCanvases();
            var ledger = renderer.Ledger;
            var paid = (RectTransform)ledger.Root.Find("Row 0");
            var own = ledger.ViewerRow;
            Assert.AreEqual(before, NameWidth(own), 0.01f, "Adding a card leaves the name column in place.");
            Assert.AreEqual(NameWidth(own), NameWidth(paid), 0.01f, "Both payers use the same name column.");
            AssertGap(paid);
            AssertGap(own);
            var viewerLabel = Text(own, "Name");
            var paidLabel = Text(paid, "Name");
            viewerLabel.ForceMeshUpdate();
            paidLabel.ForceMeshUpdate();
            Assert.IsFalse(paidLabel.isTextTruncated, "TUNA-D fits in the column.");
            if (viewerName == "ZAELORIAN VANTAB")
                Assert.IsTrue(viewerLabel.textInfo.characterInfo.Take(viewerLabel.textInfo.characterCount)
                    .Any(c => c.isVisible && c.character == '\u2026'), "The long name ends with a visible ellipsis.");
            else
            {
                Assert.IsFalse(viewerLabel.isTextTruncated, "Nyra fits in the column.");
                Assert.AreEqual(Mathf.Ceil(paidLabel.GetPreferredValues().x), NameWidth(own), 0.01f,
                    "The shared column fits the widest payer name, TUNA-D.");
            }

            static float NameWidth(RectTransform row) => Text(row, "Name").rectTransform.rect.width;

            static void AssertGap(RectTransform row)
            {
                var name = GameAreas.LocalRect(row, Text(row, "Name").rectTransform);
                var cards = row.GetComponentsInChildren<CardView>();
                Assert.IsNotEmpty(cards);
                foreach (var card in cards)
                    Assert.GreaterOrEqual(GameAreas.LocalRect(row, (RectTransform)card.transform).xMin - name.xMax, 11.99f);
            }
        }

        [UnityTest]
        public IEnumerator ChargingATaxLevy_DoesNotCoverTheCreditorsHoloFloorGroup()
        {
            GameLaunch.Setup = new GameSetup(Scenarios.Find(Scenarios.TaxesToLevy), openHands: true,
                seats: new[] { SeatKind.HumanPlayer, SeatKind.AIPlayer, SeatKind.AIPlayer });
            yield return LoadGame();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var playback = Object.FindFirstObjectByType<EventPlayer>();

            yield return Drag(Asset("tax.regional.draco-andromeda"), Centre(renderer.DropAreaOf(DropZone.PlayedPile)));
            yield return ClickButton("DRACO");
            yield return ClickButtonIfShown("CONFIRM");

            var sawLedger = false;
            for (var waited = 0f; waited < 30f; waited += Time.unscaledDeltaTime)
            {
                if (renderer.Viewer == Creditor && renderer.Ledger != null && renderer.Ledger.Ledger.Kind == PaymentKind.TaxLevy)
                {
                    sawLedger = true;
                    var column = renderer.FloorColumns.Single(n => n.name == "Column Draco");
                    Assert.IsNull(column.Find("Charged"), "The charged Planet Group remains readable on the Holo Floor.");
                }
                if (sawLedger && !playback.IsPlaying && renderer.Ledger == null) break;
                yield return null;
            }
            Assert.IsTrue(sawLedger, "The creditor saw the Tax Levy Ledger during the real payment flow.");
        }

        [UnityTest]
        public IEnumerator AnOpponentsTaxLevy_OpensTheLedger_PayersPayByDragAndByTap_AndItClosesAfterTheLast()
        {
            GameLaunch.Setup = new GameSetup(Scenarios.Find(Scenarios.TaxesToLevy), openHands: true,
                seats: new[] { SeatKind.HumanPlayer, SeatKind.HumanPlayer, SeatKind.HumanPlayer });
            yield return LoadGame();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var playback = Object.FindFirstObjectByType<EventPlayer>();
            Assert.AreEqual(Creditor, renderer.Viewer);

            // Player 1 charges every opponent Draco's Tax.
            yield return Drag(Asset("tax.regional.draco-andromeda"), Centre(renderer.DropAreaOf(DropZone.PlayedPile)));
            yield return ClickButton("DRACO");
            yield return ClickButtonIfShown("CONFIRM");
            yield return WaitForPlayback(playback);

            Assert.AreEqual(Payer, renderer.Viewer, "Player 2 is asked first.");
            var ledger = renderer.Ledger;
            Assert.IsNotNull(ledger, "The opponent's Tax Levy opened the Payment Ledger.");
            Assert.AreEqual(PaymentKind.TaxLevy, ledger.Ledger.Kind);
            var chargedGroup = renderer.PlanetGroupOf(Creditor, StarSystemId.Draco, 0);
            Assert.IsNotNull(chargedGroup);
            Assert.IsNull(chargedGroup.Find("Charged"), "The charged Planet Group remains readable in the Comm Pod.");
            Assert.IsNotNull(ledger.Root.Find("Played card"), "The Tax Levy is shown large.");
            StringAssert.Contains("TAX LEVY", Text(ledger.Root, "Title").text);
            Assert.AreEqual(2, ledger.RowCount, "A row per payer.");
            Assert.IsNotNull(ledger.ViewerRow, "The payer's own row is where they pay.");
            StringAssert.Contains("waiting", ledger.StateText(1), "Player 3 waits.");
            Assert.AreEqual(Crystals.Format(3), ledger.TotalText(1));
            Assert.IsFalse(ledger.Root.GetComponentsInChildren<TMP_Text>().Any(t => t.text.Contains("owes") && t.name != "Selected"),
                "Neither the viewer nor another payer repeats the debt under their name.");
            var paid = Text(ledger.ViewerRow, "Selected");
            Assert.AreEqual($"Selected {0} / owes {Crystals.Format(3)}", paid.text);
            Assert.IsNull(OnScreenText.WhyUnreadable(paid, (RectTransform)Object.FindFirstObjectByType<DeviceLayout>().transform),
                "\"Selected x / owes y\" is readable.");

            // By drag: the 5 Cr dropped on the row.
            yield return Drag(Asset("money.5"), Centre(renderer.DropAreaOf(DropZone.PaymentArea)));
            Assert.AreEqual($"Selected {5} / owes {Crystals.Format(3)}", Text(renderer.Ledger.ViewerRow, "Selected").text);
            yield return ClickButton("PAY");
            yield return WaitForPlayback(playback);

            Assert.AreEqual(new PlayerId(2), renderer.Viewer, "Player 3 is asked next.");
            ledger = renderer.Ledger;
            Assert.IsNotNull(ledger, "The ledger stays open while a payer is still to pay.");
            Assert.AreEqual(1, ledger.LandedCards(0).Count, "Player 2's row holds the card they gave.");
            StringAssert.Contains("Overpaid", ledger.NoteText(0));
            Assert.IsNotNull(ledger.ViewerRow);

            // By tap: the 4 Cr in the Vault, then Pay.
            yield return Click(ClickablePoint(Asset("money.4")));
            yield return WaitSeconds(0.6f);
            Assert.AreEqual(1, renderer.Ledger.ViewerRow.GetComponentsInChildren<CardView>().Length, "The tapped card lies in the row.");
            Assert.IsNotNull(Asset("money.4").Find("Chosen check"), "The tapped card lies lifted and ticked in the Table.");
            yield return ClickButton("PAY");
            for (var waited = 0f; (playback.IsPlaying || renderer.Ledger != null) && waited < 30f; waited += Time.unscaledDeltaTime) yield return null;
            yield return null;

            Assert.IsNull(renderer.Ledger, "The ledger closed after the last payer.");
            Assert.AreEqual(Creditor, renderer.Viewer);
            Assert.AreEqual(9, renderer.DrawnVaultTotal(Creditor), "Both payments reached the receiver's Vault.");
        }

        [UnityTest]
        public IEnumerator AVaultCardChosenInTheTable_LandsInTheRow_LiftsInPlace_AndIsTakenBackFromEither_ByDragOrClick()
        {
            yield return Open(SeatKind.HumanPlayer, SeatKind.HumanPlayer);
            yield return null;
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();

            // A drag let go outside the row slides back unchosen.
            yield return Drag(Asset("money.3"), Centre(renderer.DropAreaOf(DropZone.PlayedPile)));
            yield return WaitSeconds(0.6f);
            Assert.AreEqual(0, renderer.Ledger.ViewerRow.GetComponentsInChildren<CardView>().Length, "Nothing landed in the row.");
            Assert.IsNull(Asset("money.3").Find("Chosen check"), "The card is still in the Table, unchosen.");
            StringAssert.StartsWith("Selected " + 0, Text(renderer.Ledger.ViewerRow, "Selected").text);

            // Dropped on the row: it lands there and lifts in the Table.
            yield return Drag(Asset("money.3"), Centre(renderer.DropAreaOf(DropZone.PaymentArea)));
            yield return WaitSeconds(0.6f);
            Assert.AreEqual(1, renderer.Ledger.ViewerRow.GetComponentsInChildren<CardView>().Length, "The dropped card lies in the row.");
            Assert.IsNotNull(Asset("money.3").Find("Chosen check"), "The card lifts and ticks in the Table.");
            StringAssert.StartsWith("Selected " + 3, Text(renderer.Ledger.ViewerRow, "Selected").text);

            // Tapping it in the Table takes it back.
            yield return Click(ClickablePoint(Asset("money.3")));
            Assert.AreEqual(0, renderer.Ledger.ViewerRow.GetComponentsInChildren<CardView>().Length, "The card left the row.");
            Assert.IsNull(Asset("money.3").Find("Chosen check"), "It is back unchosen.");
            StringAssert.StartsWith("Selected " + 0, Text(renderer.Ledger.ViewerRow, "Selected").text);

            // Clicked: same result; the card in the row takes it back.
            yield return Click(ClickablePoint(Asset("money.3")));
            yield return WaitSeconds(0.6f);
            Assert.AreEqual(1, renderer.Ledger.ViewerRow.GetComponentsInChildren<CardView>().Length);
            Assert.IsNotNull(Asset("money.3").Find("Chosen check"));
            var inRow = renderer.Ledger.ViewerRow.GetComponentsInChildren<CardView>().First();
            yield return Click(Centre((RectTransform)inRow.transform));
            Assert.AreEqual(0, renderer.Ledger.ViewerRow.GetComponentsInChildren<CardView>().Length, "Clicking the card in the row takes it back.");
            StringAssert.StartsWith("Selected " + 0, Text(renderer.Ledger.ViewerRow, "Selected").text);
        }

        [UnityTest]
        public IEnumerator TheLedger_UsesOneAndAHalfPadding_AndTheMediumGlassLook([Values(false, true)] bool portrait)
        {
            GameLaunch.Settings.ReduceMotion = true;
            GameLaunch.Setup = new GameSetup(Scenarios.Find(Scenarios.TaxesToLevy), openHands: true);
            yield return LoadGame();
            if (portrait) yield return UsePhoneScreen();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var session = HotSeatSession.Start(Scenarios.Find(Scenarios.TaxesToLevy).CreateGame(), openHands: true);
            session.DropCard(session.Screen.Hand.First(c => c.Definition.Id == "tax.regional.draco-andromeda").InstanceId, DropZone.PlayedPile);
            if (session.Screen.SelectableSystems.Count > 0) session.SelectSystem(StarSystemId.Draco);
            session.Confirm();
            session.PlaybackFinished();
            renderer.Render(session.Screen, false);
            session.ClickCard(session.Screen.Vault.First(c => c.Definition.Id == "money.5").InstanceId);
            session.Confirm();
            session.PlaybackFinished();
            renderer.Render(session.Screen, false);
            yield return PlayModeWait.Until(() => renderer.Ledger != null && !renderer.PaymentMotionPlaying, "the Ledger to be drawn in place");
            Canvas.ForceUpdateCanvases();
            var root = renderer.Ledger.Root;
            var viewer = renderer.Ledger.ViewerRow;
            var other = (RectTransform)root.Find("Row 0");
            Assert.AreEqual(18f, viewer.anchoredPosition.x, 0.01f, "Row inset is 18 px.");
            Assert.AreEqual(18f, other.anchoredPosition.x, 0.01f, "Row inset is 18 px.");
            var gap = -other.anchoredPosition.y - (-viewer.anchoredPosition.y + viewer.rect.height);
            Assert.AreEqual(12f, gap, 0.01f, "Row gap is 12 px.");

            var glass = root.Find("Glass").GetComponent<UnityEngine.UI.Image>();
            Assert.AreSame(Surfaces.LedgerGlass, glass.sprite, "The panel is the drawn glass sprite.");
            var texture = glass.sprite.texture;
            var top = texture.GetPixel(texture.width / 2, texture.height - 1);
            var bottom = texture.GetPixel(texture.width / 2, 0);
            Assert.AreEqual(1f, top.a * glass.canvasRenderer.GetInheritedAlpha(),
                "The glass behind the header blocks the bright PLAYS LEFT label.");
            Assert.AreEqual(1f, bottom.a);
            Assert.Greater(top.b, bottom.b, "The glass keeps its colour gradient.");
            Assert.AreEqual(Color.white, glass.color, "The texture is used untinted.");
            Assert.IsNotNull(root.Find("Glass top edge"), "A bright top edge.");
            Assert.IsNotNull(root.Find("Glass sheen"), "One faint diagonal sheen.");
            Assert.IsNull(root.GetComponent<UnityEngine.UI.Shadow>(), "A Shadow component would show through the glass.");
            Assert.IsNotNull(root.Find("Glass shadow"), "An outside-only shadow lies behind the glass.");
            Assert.IsNotNull(other.Find("Hairline"), "Rows carry a hairline.");
        }

        [UnityTest]
        public IEnumerator TheViewerRow_HasTwoTiers_AndTheControlsFollowWhatIsPicked()
        {
            yield return Open(SeatKind.HumanPlayer, SeatKind.HumanPlayer);
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            yield return PlayModeWait.Until(() => renderer.Ledger != null && renderer.Ledger.ViewerRow != null && !renderer.PaymentMotionPlaying,
                "the viewer's Ledger row to be drawn in place");
            var row = renderer.Ledger.ViewerRow;
            var canvas = (RectTransform)row.GetComponentInParent<Canvas>().rootCanvas.transform;
            Rect Bounds(Component c) => GameAreas.LocalRect(canvas, (RectTransform)c.transform);
            HoloButton Find(string label) => renderer.Ledger.ViewerRow.GetComponentsInChildren<HoloButton>().FirstOrDefault(b => b.LabelText() == label);

            // Nothing picked: no empty slots, UNDO greyed, PAY dimmed, the bar empty and gold.
            Assert.IsFalse(row.GetComponentsInChildren<UnityEngine.UI.Image>().Any(i => i.name == "Empty slot"), "No dashed empty slots.");
            Assert.AreEqual(ButtonKind.Quiet, Find("UNDO").Kind, "UNDO is a quiet text button.");
            Assert.IsFalse(Find("UNDO").interactable, "UNDO is not interactable with nothing picked.");
            Assert.IsFalse(Find("PAY").interactable, "PAY is dimmed until the picks cover the debt.");
            Assert.IsNull(Find("PAY").transform.Find("Amount"), "No amount on a dimmed PAY.");
            var bar = (RectTransform)row.Find("Payment progress").Find("Paid amount");
            Assert.AreEqual(0f, bar.rect.width, 0.01f);
            Assert.AreEqual(CardPalette.Crystal, Text(row, "Selected").color, "\"Selected\" is gold while the debt is open.");

            // Two tiers: name and "Selected" on top, the buttons below, right-aligned 16 px apart.
            Assert.LessOrEqual(Bounds(Find("UNDO")).yMax, Bounds(Text(row, "Selected")).yMin + 0.5f, "The buttons lie below the Selected line.");
            Assert.AreEqual(Bounds(row).xMax - 16f, Bounds(Find("PAY")).xMax, 0.6f, "PAY sits 16 px from the right edge.");
            Assert.GreaterOrEqual(Bounds(Find("PAY")).width, Bounds(Find("UNDO")).width, "PAY is the largest.");
            var inOrder = new[] { "UNDO", "AUTO-PICK", "RAISE SHIELDS", "PAY" }.Select(Find).Where(b => b != null).ToArray();
            Assert.GreaterOrEqual(inOrder.Length, 3, "UNDO, AUTO-PICK and PAY are always in the row.");
            for (var i = 1; i < inOrder.Length; i++)
                Assert.AreEqual(Bounds(inOrder[i - 1]).xMax + 16f, Bounds(inOrder[i]).xMin, 0.6f, $"16 px gap before {inOrder[i].LabelText()}.");

            // Partly paid: a small card with a ×, the bar partly filled and still gold, UNDO lit, PAY still dimmed.
            yield return Click(ClickablePoint(Asset("money.3")));
            yield return WaitForPickedCards(renderer, 1);
            row = renderer.Ledger.ViewerRow;
            Assert.AreEqual(1, row.GetComponentsInChildren<CardView>().Length);
            var take = row.GetComponentsInChildren<UnityEngine.UI.Button>().Where(b => b.name.StartsWith("Take back")).ToArray();
            Assert.AreEqual(1, take.Length, "The picked card has a ×.");
            Assert.IsTrue(Find("UNDO").interactable);
            Assert.IsFalse(Find("PAY").interactable);
            Assert.Greater(((RectTransform)row.Find("Payment progress").Find("Paid amount")).rect.width, 0f);
            Assert.AreEqual(CardPalette.Crystal, Text(row, "Selected").color);

            // The × takes that card back.
            yield return Click(Centre((RectTransform)take[0].transform));
            yield return WaitForPickedCards(renderer, 0);
            Assert.AreEqual(0, renderer.Ledger.ViewerRow.GetComponentsInChildren<CardView>().Length, "The × took the card back.");
            Assert.IsNull(Asset("money.3").Find("Chosen check"));

            // Covered: "Selected" turns green and PAY lights up with the amount.
            yield return Click(ClickablePoint(Asset("money.3")));
            yield return WaitForPickedCards(renderer, 1);
            yield return Click(ClickablePoint(Asset("planet.draco")));
            yield return WaitForPickedCards(renderer, 2);
            row = renderer.Ledger.ViewerRow;
            Assert.IsTrue(Find("PAY").interactable, "PAY lights up once the picks cover the debt.");
            var amount = Find("PAY").transform.Find("Amount");
            Assert.IsNotNull(amount, "PAY shows the amount.");
            Assert.AreEqual(Crystals.Format(7), amount.GetComponent<TMP_Text>().text);
            Assert.AreEqual(CardPalette.Hex("#5FD36A"), Text(row, "Selected").color, "\"Selected\" turns green.");

            // UNDO takes the picks back.
            yield return Click(Centre((RectTransform)Find("UNDO").transform));
            yield return WaitForPickedCards(renderer, 0);
            Assert.AreEqual(0, renderer.Ledger.ViewerRow.GetComponentsInChildren<CardView>().Length, "UNDO took the picks back.");
        }

        /// <summary>Waits until the viewer's Ledger row holds <paramref name="count"/> picked cards and the Ledger has settled.</summary>
        private static IEnumerator WaitForPickedCards(ScreenRenderer renderer, int count) => PlayModeWait.Until(() =>
            renderer.Ledger != null && renderer.Ledger.ViewerRow != null && !renderer.PaymentMotionPlaying
            && renderer.Ledger.ViewerRow.GetComponentsInChildren<CardView>().Length == count, $"{count} picked card(s) in the viewer's Ledger row");

        [Test]
        public void ShelfUnder_LiesUnderTheIcon_SlidesUpNearTheBottom_AndNeverCoversTheIcon()
        {
            var bounds = new Rect(0f, 0f, 1000f, 800f);
            // Room below: the shelf lies right under the icon, centred on it.
            var icon = new Rect(700f, 500f, 100f, 100f);
            var roomy = GameAreas.ShelfUnder(icon, new Vector2(300f, 300f), bounds);
            Assert.AreEqual(488f, roomy.yMax, 0.01f, "Its top is a gap under the icon's foot.");
            Assert.AreEqual(icon.center.x, roomy.center.x, 0.01f, "Centred under the icon.");
            // Near the bottom edge with a wide shelf: it slides up and moves beside the icon rather than cover it.
            var low = GameAreas.ShelfUnder(new Rect(700f, 150f, 100f, 100f), new Vector2(500f, 300f), bounds);
            Assert.GreaterOrEqual(low.yMin, 16f, "It stays on screen.");
            Assert.IsFalse(low.Overlaps(new Rect(700f, 150f, 100f, 100f)), "It does not cover the icon.");
            Assert.AreEqual(300f, low.height, 0.01f, "It slid up instead of shrinking.");
            // No room beside either: it shrinks to the room under the icon.
            var tight = GameAreas.ShelfUnder(new Rect(400f, 150f, 200f, 100f), new Vector2(980f, 300f), new Rect(0f, 0f, 1000f, 800f));
            Assert.IsFalse(tight.Overlaps(new Rect(400f, 150f, 200f, 100f)), "It never covers the icon.");
            Assert.GreaterOrEqual(tight.yMin, 16f);
        }

        [UnityTest]
        public IEnumerator ClickingTheVault_OpensTheDrawerUnderTheIcon_OnScreen_AndNeverOverTheIcon([Values(false, true)] bool portrait)
        {
            yield return OpenScenario(Scenarios.PlanetsToPlace);
            if (portrait) yield return UsePhoneScreen();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var icon = renderer.VaultOf(renderer.Viewer);
            icon.GetComponent<VaultBubble>().SetOpen(true);
            yield return null;
            Canvas.ForceUpdateCanvases();
            AssertUnderTheIcon((RectTransform)icon.Find("Vault cards"), icon, "The drawer");
        }


        /// <summary>The panel lies inside the canvas, does not cover the Vault icon, and is under it unless it slid up beside it.</summary>
        private static void AssertUnderTheIcon(RectTransform panel, RectTransform icon, string what)
        {
            var canvas = (RectTransform)panel.GetComponentInParent<Canvas>().rootCanvas.transform;
            var shelf = GameAreas.LocalRect(canvas, panel);
            var door = GameAreas.LocalRect(canvas, icon);
            var screen = canvas.rect;
            Assert.GreaterOrEqual(shelf.xMin, screen.xMin - 0.5f, what + " is inside the screen (left).");
            Assert.LessOrEqual(shelf.xMax, screen.xMax + 0.5f, what + " is inside the screen (right).");
            Assert.GreaterOrEqual(shelf.yMin, screen.yMin - 0.5f, what + " is inside the screen (bottom).");
            Assert.LessOrEqual(shelf.yMax, screen.yMax + 0.5f, what + " is inside the screen (top).");
            Assert.IsFalse(shelf.Overlaps(door), what + " never covers the Vault icon.");
            var under = shelf.yMax <= door.yMin + 0.5f && shelf.xMin < door.center.x && shelf.xMax > door.center.x;
            var beside = shelf.xMax <= door.xMin + 0.5f || shelf.xMin >= door.xMax - 0.5f;
            Assert.IsTrue(under || beside, what + " lies under the icon, or beside it when it had to slide up.");
        }

        private static IEnumerator UsePhoneScreen() => UseLedgerScreen(true);

        private static IEnumerator UseLedgerScreen(bool portrait)
        {
            var layout = Object.FindFirstObjectByType<DeviceLayout>();
            var canvas = layout.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var width = portrait ? 720 : 1920;
            var height = portrait ? 1280 : 1080;
            var versionBefore = layout.Version;
            var drawsBefore = Object.FindFirstObjectByType<ScreenRenderer>().DrawCount;
            layout.Simulate(portrait ? DevicePlatform.Mobile : DevicePlatform.Desktop, portrait ? 360f : 800f,
                new Vector2Int(width, height), new Rect(0f, 0f, width, height));
            var scaler = layout.GetComponent<UnityEngine.UI.CanvasScaler>();
            var reference = scaler.referenceResolution;
            var scale = Mathf.Exp(Mathf.Lerp(Mathf.Log(width / reference.x), Mathf.Log(height / reference.y), scaler.matchWidthOrHeight));
            var rect = (RectTransform)canvas.transform;
            rect.sizeDelta = new Vector2(width, height) / scale;
            var fit = Mathf.Min(1f, Mathf.Min(Screen.width / (float)width, Screen.height / (float)height));
            rect.localScale = new Vector3(fit, fit, 1f);
            rect.position = new Vector3(Screen.width / 2f, Screen.height / 2f, 0f);
            var camera = new GameObject("Phone screen camera", typeof(Camera)).GetComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = Screen.height / 2f;
            camera.transform.position = new Vector3(Screen.width / 2f, Screen.height / 2f, -100f);
            canvas.worldCamera = camera;
            yield return PlayModeWait.ForRedrawAfterSimulating(versionBefore, drawsBefore);
            Canvas.ForceUpdateCanvases();
        }

        [UnityTest]
        public IEnumerator WhenTheViewerReceives_TheLedgerShowsExactlyTheCardsGiven_AndTheMoneyArrivesInTheOpenedVault()
        {
            // This scenario verifies trails, independently of the player's saved motion setting.
            GameLaunch.Settings.ReduceMotion = false;
            yield return Open(SeatKind.HumanPlayer, SeatKind.HumanPlayer);
            var money = IdOf(Asset("money.3"));
            var planet = IdOf(Asset("planet.draco"));
            var chosen = new[] { money, planet };

            var watched = new Watched();
            yield return PayAndWatch(watched);

            Assert.IsNotNull(watched.Panel, "The Payment Ledger played the payment.");
            Assert.AreEqual(PaymentKind.Unknown, watched.Scene.Kind, "The scenario began at the payment, so the card played is not known.");
            Assert.AreEqual(Payer, watched.Scene.Rows.Single().Payer);
            Assert.AreEqual(Creditor, watched.Scene.Creditor);
            CollectionAssert.AreEqual(chosen, watched.Landed, "The row holds exactly the cards given, in the order given.");
            Assert.AreEqual(Crystals.Format(3 + 4), watched.Total);
            StringAssert.Contains("Overpaid by " + Crystals.Format(2), watched.Note);
            StringAssert.Contains("Paid with a Planet", watched.Note);
            StringAssert.DoesNotContain("Kr", watched.Title);
            Assert.IsFalse(watched.VaultOpenBefore);
            Assert.IsTrue(watched.SawVaultOpen, "The Vault bubble opened to show the money arrive.");
            Assert.IsTrue(watched.SawSpark, "Without Reduce Motion the cards leave a trail.");

            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            Assert.AreEqual(Creditor, renderer.Viewer);
            Assert.IsFalse(renderer.IsVaultOpen, "The Vault bubble closed again.");
            Assert.IsNull(Object.FindFirstObjectByType<EventPlayer>().Ledger, "The ledger closed after its only payer.");
            renderer.VaultOf(Creditor).GetComponent<VaultBubble>().SetOpen(true);
            Assert.IsTrue(renderer.VaultOf(Creditor).GetComponentsInChildren<CardView>().Any(c => IdOf((RectTransform)c.transform) == money),
                "The money card is in the receiver's Vault.");
            Assert.IsTrue(renderer.FloorColumns.Any(n => n.name == "Column Draco"), "The Planet lies on the receiver's Holo Floor.");
        }

        [UnityTest]
        public IEnumerator WhenTheViewerPays_TheLedgerShowsTheSameRow_AndTheCardsEndWithTheReceiver()
        {
            yield return Open(SeatKind.AIPlayer, SeatKind.HumanPlayer);
            var money = IdOf(Asset("money.3"));
            var planet = IdOf(Asset("planet.draco"));

            var watched = new Watched();
            yield return PayAndWatch(watched);

            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            Assert.AreEqual(Payer, renderer.Viewer, "The viewer is the one paying.");
            Assert.IsNotNull(watched.Panel);
            Assert.AreEqual(Payer, watched.Scene.Rows.Single().Payer);
            CollectionAssert.AreEqual(new[] { money, planet }, watched.Landed);
            Assert.AreEqual(Crystals.Format(7), watched.Total);
            Assert.IsFalse(watched.SawVaultOpen, "The viewer's Vault only opens when the viewer receives.");
            Assert.IsNotNull(renderer.CommPodOf(Creditor), "The receiver is a Comm Pod.");
            Assert.AreEqual(3, renderer.DrawnVaultTotal(Creditor), "The money reached the receiver's Vault.");
            Assert.AreNotEqual(renderer.TableOf(Creditor), renderer.GroupAreaOf(Creditor, StarSystemId.Draco),
                "The Planet joined a Planet Group of the receiver's Comm Pod.");
        }

        [UnityTest]
        public IEnumerator ReduceMotion_DropsTheTrailsAndBursts_ButTheCardsStillMove()
        {
            GameLaunch.Settings.ReduceMotion = true;
            yield return Open(SeatKind.HumanPlayer, SeatKind.HumanPlayer);
            var money = IdOf(Asset("money.3"));
            var planet = IdOf(Asset("planet.draco"));

            var watched = new Watched();
            yield return PayAndWatch(watched);

            CollectionAssert.AreEqual(new[] { money, planet }, watched.Landed, "Every card still flew into the ledger.");
            Assert.IsTrue(watched.SawVaultOpen, "And on to the Vault.");
            Assert.IsFalse(watched.SawSpark, "No trails or bursts.");
        }

        [UnityTest]
        public IEnumerator ATaxLevyLedger_ShowsTheLevyLarge_TheDoubleTax_WithoutCoveringTheChargedPlanetGroup()
        {
            yield return OpenScenario(Scenarios.TaxesToLevy);
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var viewer = renderer.Viewer;
            var deck = DeckFactory.CreateDeck();
            var levy = new Card(9001, deck.First(d => d.Kind == CardKind.UniversalTaxLevy));
            var doubleTax = new Card(9002, deck.First(d => d.ActionType == ActionType.DoubleTax));
            var opponent = new PlayerId((viewer.Index + 1) % 2);
            var scene = PaymentBreakdown.Of(new GameEvent[]
            {
                new TaxLevied(viewer, levy, new[] { doubleTax }, StarSystemId.Draco, 6),
                new PaymentRequired(opponent, viewer, 6),
                new PaymentMade(opponent, viewer, new Card[0]),
            }).Single();

            var view = renderer.LedgerFor(scene);
            yield return null;

            Assert.IsNotNull(view.Root.Find("Played card"), "The played Tax Levy is shown large.");
            StringAssert.Contains("TAX LEVY", Text(view.Root, "Title").text);
            StringAssert.Contains("DOUBLE TAX x1", Text(view.Root, "Title").text);
            var column = renderer.FloorColumns.Single(n => n.name == "Column Draco");
            Assert.IsNull(column.Find("Charged"), "The charged Planet Group remains readable on the Holo Floor.");
            renderer.CloseLedger();
            yield return null;
            Assert.IsNull(column.Find("Charged"));
            Assert.IsNull(renderer.Ledger);
        }

        [UnityTest]
        public IEnumerator AGalacticGalaLedger_ShowsTheGalaLarge_ARowPerPayer_AndNoChargedMark_AndFillsEachRowWithWhatWasGiven()
        {
            yield return OpenScenario(Scenarios.ActionsToPlay);
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var viewer = renderer.Viewer;
            var deck = DeckFactory.CreateDeck();
            var gala = new Card(9101, deck.First(d => d.ActionType == ActionType.GalacticGala));
            var money = new Card(9102, deck.First(d => d.Id == "money.3"));
            var payer1 = new PlayerId((viewer.Index + 1) % 3);
            var payer2 = new PlayerId((viewer.Index + 2) % 3);
            var scene = PaymentBreakdown.Of(new GameEvent[]
            {
                new ActionPlayed(viewer, gala),
                new PaymentRequired(payer1, viewer, CoreInfo.GalacticGalaAmount),
                new PaymentMade(payer1, viewer, new[] { money }),
                new PaymentMade(payer2, viewer, new Card[0]),
            }).Single();

            var view = renderer.LedgerFor(scene);
            yield return null;

            var texts = view.Root.GetComponentsInChildren<TMP_Text>();
            Assert.IsNotNull(view.Root.Find("Played card"), "The Galactic Gala is shown large.");
            StringAssert.Contains("GALACTIC GALA", texts.Single(t => t.name == "Title").text);
            Assert.AreEqual(2, view.RowCount, "A row per payer.");
            Assert.IsFalse(texts.Any(t => t.text.Contains("owes")), "Payer names do not repeat the debt.");
            Assert.AreEqual(Crystals.Format(2), view.TotalText(0), "The debt shows before the payment lands.");
            Assert.IsFalse(renderer.FloorColumns.Any(n => n.Find("Charged") != null), "A Galactic Gala charges no Planet Group.");

            view.Land(0, 0);
            view.ShowNotes(0);
            view.ShowNotes(1);
            CollectionAssert.AreEqual(new[] { 9102 }, view.LandedCards(0).ToArray());
            Assert.AreEqual(Crystals.Format(3), view.TotalText(0));
            StringAssert.Contains("Overpaid by " + Crystals.Format(1), view.NoteText(0));
            Assert.AreEqual("Nothing to pay with", view.NoteText(1));
            renderer.CloseLedger();
        }

        [UnityTest]
        public IEnumerator TheLedgerTitle_SaysEach_WithSeveralPayers_AndNotWithOne()
        {
            yield return OpenScenario(Scenarios.ActionsToPlay);
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var viewer = renderer.Viewer;
            var deck = DeckFactory.CreateDeck();
            var gala = new Card(9101, deck.First(d => d.ActionType == ActionType.GalacticGala));
            var first = new PlayerId((viewer.Index + 1) % 3);
            var second = new PlayerId((viewer.Index + 2) % 3);

            foreach (var payers in new[] { new[] { first, second }, new[] { first } })
            {
                var events = new List<GameEvent> { new ActionPlayed(viewer, gala) };
                events.AddRange(payers.Select(p => (GameEvent)new PaymentRequired(p, viewer, CoreInfo.GalacticGalaAmount)));
                events.AddRange(payers.Select(p => (GameEvent)new PaymentMade(p, viewer, new Card[0])));
                var view = renderer.LedgerFor(PaymentBreakdown.Of(events).Single());
                yield return null;

                var title = Text(view.Root, "Title").text;
                StringAssert.Contains("GALACTIC GALA", title);
                if (payers.Length > 1) StringAssert.EndsWith(" each", title, "Every payer owes the amount.");
                else StringAssert.DoesNotContain("each", title, "One payer: there is no one to share it with.");
                renderer.CloseLedger();
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator TheViewersLedger_GlidesBackUpOffTheScreen_WhileAnotherPayersFadesWhereItLies([Values(false, true)] bool viewersOwn)
        {
            GameLaunch.Settings.ReduceMotion = false;
            yield return OpenScenario(Scenarios.ActionsToPlay);
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var viewer = renderer.Viewer;
            var other = new PlayerId((viewer.Index + 1) % 3);
            var payer = viewersOwn ? viewer : other;
            var receiver = viewersOwn ? other : viewer;
            var gala = new Card(9101, DeckFactory.CreateDeck().First(d => d.ActionType == ActionType.GalacticGala));
            var scene = PaymentBreakdown.Of(new GameEvent[]
            {
                new ActionPlayed(receiver, gala),
                new PaymentRequired(payer, receiver, CoreInfo.GalacticGalaAmount),
                new PaymentMade(payer, receiver, new Card[0]),
            }).Single();
            var view = renderer.LedgerFor(scene);
            yield return null;
            Canvas.ForceUpdateCanvases();
            var canvas = (RectTransform)view.Root.GetComponentInParent<Canvas>().rootCanvas.transform;
            var group = view.Root.GetComponent<CanvasGroup>();
            var rest = view.Root.anchoredPosition;

            var close = view.Close(animate: true, glideUp: view.Ledger.RowOf(viewer) != null);
            yield return new WaitForSecondsRealtime(0.15f);

            if (viewersOwn)
            {
                Assert.Greater(view.Root.anchoredPosition.y, rest.y, "The ledger is on its way up.");
                Assert.AreEqual(1f, group.alpha, 0.001f, "It does not fade while it glides.");
            }
            else
            {
                Assert.AreEqual(rest.y, view.Root.anchoredPosition.y, 0.01f, "Another payer's ledger stays where it lies.");
                Assert.Less(group.alpha, 1f, "It fades instead.");
            }
            yield return new WaitForSecondsRealtime(0.6f);
            if (viewersOwn)
                Assert.GreaterOrEqual(GameAreas.LocalRect(canvas, view.Root).yMin, canvas.rect.yMax - 1f, "It ended off the top of the screen.");
            else Assert.AreEqual(0f, group.alpha, 0.001f);
            renderer.CloseLedger();
        }

        [UnityTest]
        public IEnumerator TheLedger_IsAGlassSlate_WithoutBrackets_APayableToHeader_AndAStampOnlyOnALineWithNothingToPay()
        {
            yield return OpenScenario(Scenarios.ActionsToPlay);
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var viewer = renderer.Viewer;
            var deck = DeckFactory.CreateDeck();
            var gala = new Card(9101, deck.First(d => d.ActionType == ActionType.GalacticGala));
            var money = new Card(9102, deck.First(d => d.Id == "money.3"));
            var payer1 = new PlayerId((viewer.Index + 1) % 3);
            var payer2 = new PlayerId((viewer.Index + 2) % 3);
            var scene = PaymentBreakdown.Of(new GameEvent[]
            {
                new ActionPlayed(viewer, gala),
                new PaymentRequired(payer1, viewer, CoreInfo.GalacticGalaAmount),
                new PaymentMade(payer1, viewer, new[] { money }),
                new PaymentMade(payer2, viewer, new Card[0], heldOnlyRoguePlanets: true),
            }).Single();

            var view = renderer.LedgerFor(scene);
            yield return null;

            Assert.IsNotNull(view.Root.Find("Glass rim"), "The ledger has a hairline glass rim.");
            Assert.IsNull(view.Root.Find("Scanlines"), "Glass has no hologram scanlines.");
            Assert.IsFalse(view.Root.Cast<Transform>().Any(t => t.name == "Bracket"), "Glass has no corner brackets.");
            Assert.AreEqual("PAYABLE TO", Text(view.Root, "Payable to").text);
            Assert.AreEqual(renderer.Ledger.Ledger.Creditor, scene.Creditor);
            Assert.IsFalse(view.Root.GetComponentsInChildren<Transform>(true).Any(t => t.name == "Leader"), "Compact pills have no invoice leaders.");
            Assert.IsEmpty(StampsShown(view), "No line has a stamp before its payer has handed anything over.");

            view.Fill(0);
            view.Fill(1);
            var stamped = StampsShown(view);
            Assert.AreEqual(1, stamped.Count, "Only the line with nothing to pay is stamped.");
            Assert.AreEqual("NOTHING TO PAY", stamped[0].text.ToUpperInvariant());
            Assert.IsFalse(stamped[0].transform.parent.GetComponentsInChildren<TMP_Text>()
                .Any(t => t.text.Contains("Only Rogue Planets")), "The stamp is shown without the explanation.");
            renderer.CloseLedger();
        }

        [UnityTest]
        public IEnumerator TheGlassSlate_RendersForATaxLevy_AndForABounty_WithTheirOwnTitles()
        {
            yield return OpenScenario(Scenarios.TaxesToLevy);
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var viewer = renderer.Viewer;
            var opponent = new PlayerId((viewer.Index + 1) % 2);
            var deck = DeckFactory.CreateDeck();
            var levy = new Card(9201, deck.First(d => d.Kind == CardKind.UniversalTaxLevy));
            var bounty = new Card(9202, deck.First(d => d.ActionType == ActionType.Bounty));
            var scenes = new[]
            {
                ("TAX LEVY", PaymentBreakdown.Of(new GameEvent[]
                {
                    new TaxLevied(viewer, levy, new Card[0], StarSystemId.Draco, 6),
                    new PaymentRequired(opponent, viewer, 6),
                    new PaymentMade(opponent, viewer, new Card[0]),
                }).Single()),
                ("BOUNTY", PaymentBreakdown.Of(new GameEvent[]
                {
                    new ActionPlayed(viewer, bounty),
                    new PaymentRequired(opponent, viewer, CoreInfo.BountyAmount),
                    new PaymentMade(opponent, viewer, new Card[0]),
                }).Single()),
            };

            foreach (var (title, scene) in scenes)
            {
                var view = renderer.LedgerFor(scene);
                yield return null;

                Assert.IsNotNull(view.Root.Find("Glass rim"), title + ": the ledger has a glass rim.");
                Assert.IsNull(view.Root.Find("Scanlines"), title + ": glass has no scanlines.");
                Assert.IsFalse(view.Root.Cast<Transform>().Any(t => t.name == "Bracket"), title + ": no corner brackets.");
                Assert.AreEqual("PAYABLE TO", Text(view.Root, "Payable to").text);
                StringAssert.Contains(title, Text(view.Root, "Title").text);
                renderer.CloseLedger();
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator ARowWhosePayerIsStillChoosing_ShowsDeciding_AndNoStamp()
        {
            yield return OpenScenario(Scenarios.ActionsToPlay);
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var viewer = renderer.Viewer;
            var deck = DeckFactory.CreateDeck();
            var bounty = new Card(9301, deck.First(d => d.ActionType == ActionType.Bounty));
            var payer = new PlayerId((viewer.Index + 1) % 3);
            var events = new GameEvent[]
            {
                new ActionPlayed(viewer, bounty),
                new PaymentRequired(payer, viewer, CoreInfo.BountyAmount),
            };
            var breakdown = new PaymentBreakdown();
            breakdown.Record(events, new PaymentDecision(payer, viewer, CoreInfo.BountyAmount));
            var scene = breakdown.Open(viewer, null);

            var view = renderer.LedgerFor(scene);
            yield return null;

            Assert.AreEqual(PayerState.Paying, scene.Rows.Single().State);
            Assert.AreEqual(Notifications.Deciding, view.StateText(0));
            Assert.IsEmpty(StampsShown(view));
            renderer.CloseLedger();
        }

        [UnityTest]
        public IEnumerator AShieldedPayer_ShowsATealFramedStamp_AndACounteredShieldLeavesPaymentUnstamped([Values(false, true)] bool portrait)
        {
            yield return OpenScenario(Scenarios.ActionsToPlay);
            if (portrait) yield return UsePhoneScreen();
            Object.FindFirstObjectByType<GameScreen>().enabled = false;
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var viewer = renderer.Viewer;
            var payer = new PlayerId((viewer.Index + 1) % 3);
            var next = new PlayerId((viewer.Index + 2) % 3);
            var deck = DeckFactory.CreateDeck();
            var gala = new Card(9401, deck.First(d => d.ActionType == ActionType.GalacticGala));
            var shield = new Card(9402, deck.First(d => d.ActionType == ActionType.RaiseShields));
            var counter = new Card(9403, shield.Definition);
            var action = TargetedAction.Demand(viewer, payer, gala, 2);
            var breakdown = new PaymentBreakdown();
            breakdown.Record(new GameEvent[]
            {
                new ActionPlayed(viewer, gala),
                new ShieldsRaised(payer, shield, action),
                new ActionCancelled(action, new[] { shield }),
            }, new PaymentDecision(next, viewer, 2));
            var view = renderer.LedgerFor(breakdown.Open(viewer, null));
            Canvas.ForceUpdateCanvases();

            var stamp = StampsShown(view).Single();
            Assert.AreEqual("SHIELDED", stamp.text);
            Assert.AreEqual(CardPalette.Shield, stamp.color);
            Assert.AreEqual(CardPalette.Shield, stamp.transform.Find("Stamp frame").GetComponent<Image>().color);
            Assert.AreEqual(8f, stamp.rectTransform.localEulerAngles.z, 0.01f);
            var icon = stamp.transform.Find("Shield icon").GetComponent<Image>();
            Assert.IsNotNull(icon.sprite);
            Assert.AreEqual(CardPalette.Shield, icon.color);
            Assert.Less(GameAreas.LocalRect(stamp.rectTransform, icon.rectTransform).xMax,
                stamp.textInfo.characterInfo[0].bottomLeft.x, "The shield precedes the word.");
            Assert.AreEqual(Crystals.Format(0), view.TotalText(0));
            Assert.IsEmpty(view.StateText(0));
            Assert.IsFalse(stamp.isTextOverflowing, "The stamp fits in either orientation.");

            // A counter Raise Shields restores the demand: the payer still owes the normal payment.
            var restored = new PaymentBreakdown();
            restored.Record(new GameEvent[]
            {
                new ActionPlayed(viewer, gala),
                new ShieldsRaised(payer, shield, action),
                new ShieldsRaised(viewer, counter, action),
                new PaymentRequired(payer, viewer, 2),
            }, new PaymentDecision(payer, viewer, 2));
            view = renderer.LedgerFor(restored.Open(viewer, null));
            Assert.IsEmpty(StampsShown(view));
            Assert.IsFalse(stamp.gameObject.activeInHierarchy, "The old shielded row leaves the screen.");
            Assert.AreEqual(Notifications.Deciding, view.StateText(0));
            Assert.AreEqual(Crystals.Format(2), view.TotalText(0));
            renderer.CloseLedger();
        }

        private static List<TMP_Text> StampsShown(LedgerView view) => view.Root.GetComponentsInChildren<TMP_Text>()
            .Where(t => t.name == "Stamp" && t.gameObject.activeInHierarchy && t.text.Length > 0).ToList();

        [UnityTest]
        public IEnumerator AGalacticGalaPaidByTwoAIPlayersInSeparateSteps_IsOneLedger_ThatStaysOpenBetweenThem_AndClosesAfterTheLastPayer()
        {
            // The scenario's third player has nothing to pay with, so they are settled with the second at once (Nothing to Pay).
            // Here they bank a card first, so both are asked, in separate steps.
            var actions = Scenarios.Find(Scenarios.ActionsToPlay);
            var third = new PlayerId(2);
            var script = actions.Script.Take(actions.Script.Count - 1).Concat(new Func<Game, Command>[]
            {
                game => new PlayToVault(third, game.ViewFor(third).Hand.First(c => c.Definition.Kind == CardKind.Money).InstanceId),
                game => new EndTurn(third),
            }).ToArray();
            var bothCanPay = new Scenario(actions.Name, actions.Description, actions.PlayerCount, actions.Deck, script);
            GameLaunch.Setup = new GameSetup(bothCanPay, openHands: true,
                seats: new[] { SeatKind.HumanPlayer, SeatKind.AIPlayer, SeatKind.AIPlayer });
            yield return LoadGame();
            var playback = Object.FindFirstObjectByType<EventPlayer>();
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();

            yield return Drag(Asset("action.galactic-gala"), Centre(renderer.DropAreaOf(DropZone.PlayedPile)));
            // Dropping the Galactic Gala charges every opponent at once; a Confirm is only there when the drop asks for one.
            yield return ClickButtonIfShown("CONFIRM");

            var demands = new HashSet<int>();
            var sawSecondAwaitedWhileFirstPaid = false;
            var everTwoRows = true;
            var drawnWhileOpen = 0;
            var shownWhileOpen = 0;
            var sampled = false;
            var sawLedger = false;
            for (var waited = 0f; waited < 90f; waited += Time.unscaledDeltaTime)
            {
                var ledger = playback.Ledger;
                if (ledger != null)
                {
                    sawLedger = true;
                    demands.Add(ledger.Ledger.DemandId);
                    if (ledger.RowCount != 2) everTwoRows = false;
                    var firstPaid = ledger.LandedCards(0).Count > 0;
                    var secondAwaited = ledger.Ledger.Rows[1].State != PayerState.Paid;
                    if (firstPaid && secondAwaited && !playback.IsPlaying)
                    {
                        sawSecondAwaitedWhileFirstPaid = true;
                        if (!sampled)
                        {
                            sampled = true;
                            foreach (var given in ledger.Ledger.Rows[0].Given)
                            {
                                var drawn = renderer.FindCard(given.InstanceId);
                                if (drawn == null) continue;
                                drawnWhileOpen++;
                                if (!drawn.TryGetComponent<CanvasGroup>(out var shown) || shown.alpha > 0f) shownWhileOpen++;
                            }
                        }
                    }
                }
                else if (sawSecondAwaitedWhileFirstPaid && !playback.IsPlaying) break;
                yield return null;
            }

            Assert.IsTrue(sawLedger);
            Assert.AreEqual(1, demands.Count, "Both payers answer the one Galactic Gala, in one ledger.");
            Assert.IsTrue(everTwoRows, "Every payer has a row from the start, the second waiting.");
            Assert.IsTrue(sawSecondAwaitedWhileFirstPaid, "After the first payer the ledger stayed open, full, while the next payer was asked.");
            Assert.AreEqual(0, drawnWhileOpen, "The cards the first payer gave are not drawn at the receiver while the ledger is open.");
            Assert.AreEqual(0, shownWhileOpen, "So nothing shows twice.");
            Assert.IsTrue(sampled, "The ledger was seen open between the payers.");
            Assert.IsNull(playback.Ledger, "The ledger closed after the last payer.");
            Assert.Greater(renderer.DrawnVaultTotal(renderer.Viewer), 0, "The money reached the receiver's Vault.");
        }

        private IEnumerator Open(params SeatKind[] seats)
        {
            GameLaunch.Setup = new GameSetup(Scenarios.Find(Scenarios.PaymentDue), openHands: true, seats: seats);
            yield return LoadGame();
        }

        private IEnumerator OpenScenario(string scenario)
        {
            GameLaunch.Setup = new GameSetup(Scenarios.Find(scenario), openHands: true);
            yield return LoadGame();
        }

        private IEnumerator LoadGame()
        {
            yield return PlayModeWait.LoadGameScene();
            _mouse = InputSystem.AddDevice<Mouse>();
            var module = Object.FindFirstObjectByType<InputSystemUIInputModule>();
            module.enabled = false;
            module.enabled = true;
            yield return WaitForPlayback(Object.FindFirstObjectByType<EventPlayer>());
        }

        private static IEnumerator WaitForPlayback(EventPlayer playback)
        {
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            // The Ledger can still be gliding into place after the events have finished.
            // Read its Drop Zone coordinates only once the payment layout has settled.
            yield return PlayModeWait.Until(() => !playback.IsPlaying && !renderer.PaymentMotionPlaying,
                "the playback to end and the payment layout to settle");
        }

        /// <summary>Drags the 3 Cr and the Draco Planet onto the viewer's ledger row, presses PAY and watches the playback to its end.</summary>
        private IEnumerator PayAndWatch(Watched watched)
        {
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            yield return null;
            yield return Drag(Asset("money.3"), Centre(renderer.DropAreaOf(DropZone.PaymentArea)));
            yield return Drag(Asset("planet.draco"), Centre(renderer.DropAreaOf(DropZone.PaymentArea)));
            Assert.IsTrue(PayButton().interactable, "The chosen cards cover the Bounty.");
            yield return ClickButton("PAY");

            var playback = Object.FindFirstObjectByType<EventPlayer>();
            var sampled = false;
            for (var waited = 0f; waited < 40f; waited += Time.unscaledDeltaTime)
            {
                var panel = playback.Ledger;
                if (panel != null && playback.IsPlaying && !sampled)
                {
                    sampled = true;
                    watched.VaultOpenBefore = renderer.IsVaultOpen;
                }
                if (panel != null && watched.Panel == null && panel.NoteText(0).Length > 0)
                {
                    watched.Panel = panel;
                    watched.Scene = panel.Ledger;
                    watched.Landed = panel.LandedCards(0).ToArray();
                    watched.Total = panel.TotalText(0);
                    watched.Note = panel.NoteText(0);
                    watched.Title = Text(panel.Root, "Title").text;
                }
                if (renderer.IsVaultOpen && watched.Panel != null) watched.SawVaultOpen = true;
                if (Object.FindObjectsByType<RectTransform>(FindObjectsSortMode.None).Any(r => r.name == "Spark")) watched.SawSpark = true;
                if (!playback.IsPlaying && watched.Panel != null) break;
                yield return null;
            }
            Assert.IsFalse(playback.IsPlaying, "The playback ended.");
            yield return null;
        }

        private static TMP_Text Text(Transform root, string name) => root.GetComponentsInChildren<TMP_Text>().First(t => t.name == name);

        private static HoloButton PayButton() => Button("PAY");

        private static HoloButton Button(string label) => Object.FindObjectsByType<HoloButton>(FindObjectsSortMode.None)
            .FirstOrDefault(b => b.isActiveAndEnabled && b.LabelText() == label);

        private IEnumerator ClickButton(string label)
        {
            var button = Button(label);
            Assert.IsNotNull(button, $"{label} is shown.");
            Assert.IsTrue(button.interactable, $"{label} can be pressed.");
            yield return Click(Centre((RectTransform)button.transform));
        }

        private IEnumerator ClickButtonIfShown(string label)
        {
            if (Button(label) != null) yield return ClickButton(label);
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

        /// <summary>The draggable card of <paramref name="definition"/>: in the hand, the Vault or on the Holo Floor.</summary>
        private static RectTransform Asset(string definition)
        {
            var cards = Object.FindObjectsByType<CardView>(FindObjectsSortMode.None)
                .Where(c => c.isActiveAndEnabled && c.name.StartsWith(definition + "#") && c.GetComponent<CardDrag>() != null).ToArray();
            Assert.IsNotEmpty(cards, $"{definition} is on screen.");
            return (RectTransform)cards.First().transform;
        }

        private static IEnumerator WaitSeconds(float seconds)
        {
            for (var t = 0f; t < seconds; t += Time.unscaledDeltaTime) yield return null;
        }

        /// <summary>The instance id of a drawn card, which its name ends with after the '#'.</summary>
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
