using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    /// <summary>
    /// The Payment Sheet through the <see cref="HotSeatSession"/>: the screen a viewer pays on. It stands while the viewer owes
    /// a payment and has something to pay with, says who charges what and for which card, how the other payers stand, and
    /// keeps the footer's meter, overpay note and controls in step with the viewer's picks.
    /// </summary>
    public class PaymentSheetSessionTests
    {
        private static readonly CardDefinition[] Nothing = new CardDefinition[0];

        /// <summary>A text written with "◆" as the screen draws it, with the Cut Gem sprite after each amount.</summary>
        private static string G(string text) => Crystals.ToTmp(text);

        /// <summary>
        /// An open-hands session on P0's second turn: P0 placed <paramref name="p0Planets"/> and holds <paramref name="p0Cards"/>;
        /// every other player put <paramref name="vaults"/>[i] in their Vault and holds <paramref name="hands"/>[i] besides.
        /// </summary>
        private static HotSeatSession Session(CardDefinition[] p0Planets, CardDefinition[] p0Cards, CardDefinition[][] vaults,
            CardDefinition[][] hands = null)
        {
            var others = vaults.Select((vault, i) => vault.Concat(hands?[i] ?? Nothing).ToArray());
            var game = GameWhere(new[] { p0Planets.Concat(p0Cards).ToArray() }.Concat(others).ToArray());
            foreach (var planet in p0Planets)
                GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, planet).InstanceId, planet.Systems[0]));
            GameAssert.Accepted(game, new EndTurn(P0));
            for (var p = 1; p <= vaults.Length; p++)
            {
                var player = new PlayerId(p);
                foreach (var money in vaults[p - 1])
                    GameAssert.Accepted(game, new PlayToVault(player, InHand(game, player, money).InstanceId));
                GameAssert.Accepted(game, new EndTurn(player));
            }
            return HotSeatSession.Start(game, openHands: true);
        }

        private static int InHandId(HotSeatSession session, CardDefinition definition) =>
            session.Screen.View.Hand.First(c => c.Definition == definition).InstanceId;

        /// <summary>P0 plays <paramref name="card"/> with its first "Charge" play, picking <paramref name="target"/> if asked, and confirms.</summary>
        private static void Charge(HotSeatSession session, CardDefinition card, PlayerId? target = null, bool doubleTax = false)
        {
            session.SelectCard(InHandId(session, card));
            session.ChoosePlay(session.Screen.PlayOptions.Select(o => o.Label).ToList().FindIndex(l => l.StartsWith("Charge")));
            if (session.Screen.SelectableSystems.Count > 0) session.SelectSystem(session.Screen.SelectableSystems.First());
            if (target != null && session.Screen.SelectablePlayers.Count > 0) session.SelectPlayer(target.Value);
            if (doubleTax) session.ClickCard(InHandId(session, DoubleTax));
            session.Confirm();
            session.PlaybackFinished();
        }

        private static void Pick(HotSeatSession session, params CardDefinition[] cards)
        {
            foreach (var card in cards)
                session.ClickCard(session.Screen.Vault.First(c => c.Definition == card && !session.Screen.ChosenCards.Contains(c.InstanceId)).InstanceId);
        }

        // --- when the sheet stands ---

        [Test]
        public void TheSheetOpens_WhenTheViewerOwesAPayment_AndNotBeforeTheChargeIsPlayed()
        {
            var session = Session(new[] { Draco }, new[] { Regional }, new[] { new[] { Money5 } });
            Assert.IsNull(session.Screen.PaymentSheet, "Nobody owes anything yet.");

            Charge(session, Regional);

            Assert.IsNotNull(session.Screen.PaymentSheet);
            Assert.AreEqual(P1, session.Screen.Viewer);
        }

        [Test]
        public void ThePlayerWhoPlayedTheCharge_GetsNoSheet()
        {
            var session = Session(new[] { Draco }, new[] { Regional }, new[] { new[] { Money5 } });
            session.SelectCard(InHandId(session, Regional));
            session.ChoosePlay(session.Screen.PlayOptions.Select(o => o.Label).ToList().FindIndex(l => l.StartsWith("Charge")));
            if (session.Screen.SelectableSystems.Count > 0) session.SelectSystem(session.Screen.SelectableSystems.First());

            Assert.IsNull(session.Screen.PaymentSheet, "P0 only confirms the levy; they owe nothing.");
        }

        [Test]
        public void APayerWithNothingToPay_GetsNoSheet_AndTheirRowStaysNothingToPay()
        {
            var session = Session(Nothing, new[] { Bounty }, new[] { Nothing });

            session.SelectCard(InHandId(session, Bounty));
            session.ChoosePlay(session.Screen.PlayOptions.Select(o => o.Label).ToList().FindIndex(l => l.StartsWith("Charge")));
            session.SelectPlayer(P1);
            session.Confirm();

            Assert.IsNull(session.Screen.PaymentSheet);
            Assert.IsTrue(session.Screen.LedgersToPlay.Single().Rows.Single().GaveNothing);
            session.PlaybackFinished();
            Assert.IsNull(session.Screen.PaymentSheet);
        }

        [Test]
        public void TheSheetCloses_OnceTheViewerHasPaid_AndTheNextPayerGetsTheirOwn()
        {
            var session = Session(new[] { Draco }, new[] { Regional }, new[] { new[] { Money5 }, new[] { Money3 } });
            Charge(session, Regional);
            Pick(session, Money5);

            session.Confirm();

            Assert.IsNull(session.Screen.PaymentSheet, "P1 has paid: their sheet is gone while the payment plays.");
            Assert.AreEqual(1, session.Screen.LedgersToPlay.Count);
            session.PlaybackFinished();
            Assert.AreEqual(P2, session.Screen.Viewer);
            Assert.AreEqual(P2, session.Screen.Ledger.Rows.Single(r => r.State == PayerState.Paying).Payer);
            Assert.IsNotNull(session.Screen.PaymentSheet, "P2 owes now and pays on a sheet of their own.");
        }

        // --- the header ---

        [Test]
        public void TheHeader_NamesWhoChargesYouHowMuch_AndWhichCardAgainstWhichSystem()
        {
            var session = Session(new[] { Draco }, new[] { Regional }, new[] { new[] { Money5 } });

            Charge(session, Regional);

            var sheet = session.Screen.PaymentSheet;
            Assert.AreEqual(P0, sheet.Creditor);
            Assert.AreEqual(G("PLAYER 1 CHARGES YOU 3◆"), sheet.Headline);
            Assert.AreEqual("Tax Levy · Draco", sheet.CardLine);
        }

        [Test]
        public void TheCardLine_NamesEachDoubleTax_AndTheBountyAndTheGalaByTheirNames()
        {
            var tax = Session(new[] { Draco }, new[] { Universal, DoubleTax }, new[] { new[] { Money5, Money3 } });
            Charge(tax, Universal, P1, doubleTax: true);
            Assert.AreEqual("Tax Levy · Draco · Double Tax", tax.Screen.PaymentSheet.CardLine);
            Assert.AreEqual(G("PLAYER 1 CHARGES YOU 6◆"), tax.Screen.PaymentSheet.Headline);

            var bounty = Session(Nothing, new[] { Bounty }, new[] { new[] { Money5 } });
            Charge(bounty, Bounty, P1);
            Assert.AreEqual("Bounty", bounty.Screen.PaymentSheet.CardLine);

            var gala = Session(Nothing, new[] { GalacticGala }, new[] { new[] { Money5 } });
            Charge(gala, GalacticGala);
            Assert.AreEqual("Galactic Gala", gala.Screen.PaymentSheet.CardLine);
        }

        // --- the other payers ---

        [Test]
        public void TheOthersLine_SaysWhoPaidWhatAndWhoWaits_AndWhenTheViewerIsTheLast()
        {
            var session = Session(new[] { Draco }, new[] { Regional }, new[] { new[] { Money5 }, new[] { Money3, Money3 } });
            Charge(session, Regional);
            Assert.AreEqual("Player 3 waiting…", session.Screen.PaymentSheet.OthersLine);

            Pick(session, Money5);
            session.Confirm();
            session.PlaybackFinished();

            Assert.AreEqual(G("Player 2 ✓ paid 5◆ · you are the last"), session.Screen.PaymentSheet.OthersLine);
        }

        [Test]
        public void TheOthersLine_SaysYouAreTheLast_WhenTheViewerIsTheOnlyPayer()
        {
            var session = Session(Nothing, new[] { Bounty }, new[] { new[] { Money5 } });
            Charge(session, Bounty, P1);

            Assert.AreEqual("you are the last", session.Screen.PaymentSheet.OthersLine, "No other payer remains.");
        }

        // --- the footer ---

        [Test]
        public void TheMeter_FollowsThePicks_UndoAndAutoPick_AndNotesAnOverpay()
        {
            var session = Session(new[] { Draco }, new[] { Regional }, new[] { new[] { Money5, Money3, Money1 } });
            Charge(session, Regional);
            var sheet = session.Screen.PaymentSheet;
            Assert.AreEqual(G("0 / 3◆"), sheet.Meter);
            Assert.IsNull(sheet.OverpayNote);
            Assert.IsFalse(sheet.CanUndo);
            Assert.IsFalse(sheet.CanPay);
            Assert.IsTrue(sheet.CanAutoPick);

            Pick(session, Money5);
            sheet = session.Screen.PaymentSheet;
            Assert.AreEqual(G("5 / 3◆"), sheet.Meter);
            Assert.AreEqual(G("overpaid 2◆, no change"), sheet.OverpayNote);
            Assert.IsTrue(sheet.CanUndo);
            Assert.IsTrue(sheet.CanPay);

            session.UnchooseAll();
            sheet = session.Screen.PaymentSheet;
            Assert.AreEqual(G("0 / 3◆"), sheet.Meter);
            Assert.IsFalse(sheet.CanPay);

            session.AutoPickPayment();
            sheet = session.Screen.PaymentSheet;
            Assert.AreEqual(G("3 / 3◆"), sheet.Meter, "Auto-Pick takes the cheapest cards that settle it.");
            Assert.IsNull(sheet.OverpayNote);
            Assert.IsTrue(sheet.CanPay);
            Assert.AreEqual(3, sheet.PickedTotal);
            Assert.AreEqual(3, sheet.Owed);
        }

        [Test]
        public void RaiseShields_IsOfferedDimmedWithItsReason_WhenTheCardIsNotInHand()
        {
            var session = Session(Nothing, new[] { Bounty }, new[] { new[] { Money5 } });
            Charge(session, Bounty, P1);

            var sheet = session.Screen.PaymentSheet;
            Assert.IsTrue(sheet.ShowsRaiseShields);
            Assert.IsFalse(sheet.CanRaiseShields);
            Assert.AreEqual("Not in hand", sheet.RaiseShieldsReason);
        }

        [Test]
        public void RaiseShields_IsEnabled_WhenTheCardIsInHand()
        {
            var session = Session(Nothing, new[] { Bounty }, new[] { new[] { Money5 } }, new[] { new[] { RaiseShields } });
            Charge(session, Bounty, P1);

            var sheet = session.Screen.PaymentSheet;
            Assert.IsTrue(sheet.ShowsRaiseShields);
            Assert.IsTrue(sheet.CanRaiseShields);
            Assert.IsNull(sheet.RaiseShieldsReason);
        }

        // --- the body ---

        [Test]
        public void TheVault_IsStackedHighestFirst_WithEachStacksLabel_AndThePlanetGroupsAreListed()
        {
            var session = Session(new[] { Draco }, new[] { Regional }, new[] { new[] { Money1, Money5, Money1 } });
            Charge(session, Regional);
            Pick(session, Money1);

            var sheet = session.Screen.PaymentSheet;
            CollectionAssert.AreEqual(new[] { G("5◆ ×1"), G("1◆ ×2") }, sheet.Stacks.Select(s => s.Label));
            Assert.AreEqual(1, sheet.Stacks[1].Picked);
            Assert.AreEqual(7, sheet.VaultTotal);
            Assert.IsNotNull(sheet.Groups);
        }
    }
}
