using System.Collections;
using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;
using StarCartel.Presentation;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace StarCartel.Tests
{
    /// <summary>
    /// What an AI Player pays the viewer on the real game screen: while the Payment Ledger is open no card the viewer receives, nor any
    /// column part it brings, shows on their Holo Floor or in their Vault; once the Ledger closes the cards arrive and the column
    /// parts appear as they land (with Reduce Motion the cards fade in at their places).
    /// </summary>
    public class ReceivedCardsScreenTests : PlayModeInputFixture
    {
        private bool _reduceMotionBefore;

        [SetUp]
        public void RememberSettings() => _reduceMotionBefore = GameLaunch.Settings.ReduceMotion;

        [TearDown]
        public void ForgetSetup()
        {
            GameLaunch.Setup = null;
            GameLaunch.Settings.ReduceMotion = _reduceMotionBefore;
        }

        /// <summary>What the screen showed from the Ledger holding the AI Player's cards until the payment had played out.</summary>
        private sealed class Watched
        {
            public Card Planet;
            public Card Money;

            /// <summary>Frames with the Ledger holding both cards, in which the Floor had no Draco column and neither card was drawn.</summary>
            public int HeldFramesClean;

            /// <summary>Frames with the Ledger holding both cards, in which a column or a card showed anyway.</summary>
            public int HeldFramesLeaking;

            public bool SawColumn;
            public float PartsAlphaWhenColumnAppeared = -1f;
            public float TaxAlphaWhenColumnAppeared = -1f;
            public float PlanetAlphaWhenColumnAppeared = -1f;
            public bool SawPartsHiddenAfterColumn;
            public bool SawMoneyDrawnWhileVaultHidden;
            public bool SawPlanetFlying;

            /// <summary>The highest Vault total the viewer's Vault showed in a frame in which the 3 Cr had not landed in it.</summary>
            public int HighestTotalWhileMoneyUnlanded;

            /// <summary>Whether an amount popped up over a Vault in a frame in which the 3 Cr had not landed.</summary>
            public bool SawPopUpWhileMoneyUnlanded;
        }

        private static int VaultTotalShown(ScreenRenderer renderer)
        {
            var label = renderer.VaultOf(renderer.Viewer).Find("Vault total");
            return label != null && int.TryParse(label.GetComponent<TMP_Text>().text, out var total) ? total : 0;
        }

        private IEnumerator Open(bool reduceMotion)
        {
            GameLaunch.Settings.ReduceMotion = reduceMotion;
            GameLaunch.Setup = new GameSetup(Scenarios.Find(Scenarios.PaymentDue), openHands: true,
                seats: new[] { SeatKind.HumanPlayer, SeatKind.AIPlayer });
            // The AI Player's payment plays as part of the scene's first playback, which the test watches from its start.
            yield return PlayModeWait.LoadGameScene();
        }

        /// <summary>Watches the AI Player's Bounty payment (a Draco Planet and a 3 Cr) reach the viewer, frame by frame.</summary>
        private static IEnumerator WatchThePayment(Watched watched)
        {
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();
            var playback = Object.FindFirstObjectByType<EventPlayer>();
            var sawLedger = false;
            for (var waited = 0f; waited < 90f; waited += Time.unscaledDeltaTime)
            {
                var ledger = playback.Ledger;
                if (ledger != null)
                {
                    sawLedger = true;
                    var given = ledger.Ledger.Rows.SelectMany(r => r.Given).ToArray();
                    watched.Planet ??= given.FirstOrDefault(c => c.Definition.IsPlanet);
                    watched.Money ??= given.FirstOrDefault(c => !c.Definition.IsPlanet);
                }

                if (watched.Planet != null && watched.Money != null)
                {
                    var column = renderer.FloorColumns.FirstOrDefault(c => c != null && c.name == "Column Draco");
                    var drawnPlanet = renderer.FindCard(watched.Planet.InstanceId);
                    var drawnMoney = renderer.FindCard(watched.Money.InstanceId);
                    var holding = ledger != null && ledger.HoldsCards;
                    // A received card is drawn hidden (clear) in its place and shown the moment it lands.
                    var moneyLanded = drawnMoney != null && AlphaOf(drawnMoney) > 0f;
                    var total = VaultTotalShown(renderer);
                    if (!moneyLanded) watched.HighestTotalWhileMoneyUnlanded = Mathf.Max(watched.HighestTotalWhileMoneyUnlanded, total);
                    if (!moneyLanded && GameObject.Find("Pop-up") != null) watched.SawPopUpWhileMoneyUnlanded = true;
                    if (column == null && holding)
                    {
                        if (drawnPlanet == null && drawnMoney == null) watched.HeldFramesClean++;
                        else watched.HeldFramesLeaking++;
                    }
                    if (column != null && !watched.SawColumn)
                    {
                        watched.SawColumn = true;
                        watched.PartsAlphaWhenColumnAppeared = PartsAlpha(column);
                        var tax = TaxOf(column);
                        Assert.IsNotNull(tax, "The arriving column brings its live Tax.");
                        watched.TaxAlphaWhenColumnAppeared = tax.GetComponentsInParent<CanvasGroup>()
                            .Aggregate(1f, (alpha, group) => alpha * group.alpha);
                        watched.PlanetAlphaWhenColumnAppeared = AlphaOf(drawnPlanet);
                    }
                    if (column != null && watched.SawColumn && drawnPlanet != null && AlphaOf(drawnPlanet) < 1f) watched.SawPlanetFlying = true;
                    if (column != null && watched.SawColumn && PartsAlpha(column) < 1f && AlphaOf(drawnPlanet) >= 1f) watched.SawPartsHiddenAfterColumn = true;
                    if (column == null && holding && drawnMoney != null && drawnMoney.gameObject.activeInHierarchy && AlphaOf(drawnMoney) > 0f)
                        watched.SawMoneyDrawnWhileVaultHidden = true;
                }

                if (sawLedger && ledger == null && !playback.IsPlaying) break;
                yield return null;
            }
            Assert.IsTrue(sawLedger, "The AI Player's payment opened the Ledger.");
            Assert.IsFalse(playback.IsPlaying, "The payment played to its end.");
            // The screen is drawn again as it stands: the cards the Ledger held are in their places.
            yield return PlayModeWait.Until(() => watched.Money != null && AlphaOf(renderer.FindCard(watched.Money.InstanceId)) >= 1f
                && watched.Planet != null && AlphaOf(renderer.FindCard(watched.Planet.InstanceId)) >= 1f,
                "the received cards to show in their places");
        }

        private static float AlphaOf(CardView card)
        {
            if (card == null) return 0f;
            return card.TryGetComponent<CanvasGroup>(out var group) ? group.alpha : 1f;
        }

        /// <summary>The alpha of the group holding back a column's parts: 1 when they are not held back.</summary>
        private static float PartsAlpha(RectTransform column)
        {
            var parts = column.Find("Column parts");
            return parts != null && parts.TryGetComponent<CanvasGroup>(out var group) ? group.alpha : 1f;
        }

        private static TMP_Text TaxOf(RectTransform column) => column.GetComponentsInChildren<TMP_Text>()
            .SingleOrDefault(t => t.name == "Amount" && t.text.StartsWith("TAX "));

        [UnityTest]
        public IEnumerator APlanetPaidIntoANewGroup_ShowsNoColumnWhileTheLedgerIsOpen_AndLandsWithItsColumnAfterwards([Values(false, true)] bool reduceMotion)
        {
            yield return Open(reduceMotion);
            var watched = new Watched();
            yield return WatchThePayment(watched);
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();

            Assert.Greater(watched.HeldFramesClean, 0, "While the Ledger held the cards, the Floor had no empty Draco column.");
            Assert.AreEqual(0, watched.HeldFramesLeaking, "No card or column part showed while the Ledger held them.");
            Assert.IsTrue(watched.SawColumn, "The column came once the Ledger closed.");
            Assert.AreEqual(0f, watched.PartsAlphaWhenColumnAppeared, "The Group Header and outlines wait for the Planet to land.");
            Assert.AreEqual(0f, watched.TaxAlphaWhenColumnAppeared, "The Tax chip waits for the received Planet to land.");
            Assert.AreEqual(0f, watched.PlanetAlphaWhenColumnAppeared, "The Planet was not shown in its place before it landed.");

            var column = renderer.FloorColumns.Single(c => c.name == "Column Draco");
            yield return PlayModeWait.Until(() => PartsAlpha(column) >= 1f, "the column parts to appear");
            Assert.AreEqual(1f, PartsAlpha(column), 0.001f, "The column parts appeared with the Planet.");
            var landedTax = TaxOf(column);
            Assert.IsNotNull(landedTax, "The live Tax arrives with the received Planet.");
            Assert.AreEqual("TAX " + Crystals.Format(3), landedTax.text, "The single Draco Planet demands 3 Cr.");
            Assert.IsTrue(landedTax.GetComponentsInParent<CanvasGroup>().All(g => g.alpha >= 1f), "The landed Tax is visible.");
            var planet = renderer.FindCard(watched.Planet.InstanceId);
            Assert.IsNotNull(planet);
            Assert.IsTrue(planet.transform.IsChildOf(column), "The Planet lies in its column.");
            Assert.AreEqual(1f, AlphaOf(planet), 0.001f, "The Planet shows.");
            Assert.IsNotNull(landedTax.transform.parent.parent.Find("Pips"), "The pip row came with the Tax pill.");
        }

        [UnityTest]
        public IEnumerator MoneyPaidToTheViewer_IsNotInTheirVaultWhileTheLedgerIsOpen_AndFliesInAfterwards([Values(false, true)] bool reduceMotion)
        {
            yield return Open(reduceMotion);
            var watched = new Watched();
            yield return WatchThePayment(watched);
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();

            Assert.Greater(watched.HeldFramesClean, 0, "While the Ledger held the cards, the 3 Cr was not drawn in the Vault.");
            Assert.IsFalse(watched.SawMoneyDrawnWhileVaultHidden);
            var money = renderer.FindCard(watched.Money.InstanceId);
            Assert.IsNotNull(money, "The 3 Cr is in the Vault once the Ledger has closed.");
            Assert.AreEqual(1f, AlphaOf(money), 0.001f);
            Assert.AreEqual(3, renderer.DrawnVaultTotal(renderer.Viewer), "The Vault total includes it.");
        }

        [UnityTest]
        public IEnumerator TheViewersVaultTotal_CountsUpOnlyWhenTheReceivedMoneyLands([Values(false, true)] bool reduceMotion)
        {
            yield return Open(reduceMotion);
            var watched = new Watched();
            yield return WatchThePayment(watched);
            var renderer = Object.FindFirstObjectByType<ScreenRenderer>();

            Assert.AreEqual(0, watched.HighestTotalWhileMoneyUnlanded, "The Vault total did not count the 3 Cr before it landed.");
            Assert.IsFalse(watched.SawPopUpWhileMoneyUnlanded, "No amount popped up over the Vault before the 3 Cr landed.");
            yield return PlayModeWait.Until(() => VaultTotalShown(renderer) == 3, "the Vault total to count up to 3");
            Assert.AreEqual(3, VaultTotalShown(renderer), "Once the payment has played out the total counted up to 3.");
        }
    }
}
