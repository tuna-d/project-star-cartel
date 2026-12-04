using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    /// <summary>
    /// The Payment Ledger through the <see cref="HotSeatSession"/>: one ledger per Tax Levy, Bounty or Galactic Gala, a row
    /// per payer in turn order with their state, the cards they gave, their total and notes, the viewer's chosen cards and
    /// "paid / owed" while they pay, and a lifetime that ends only once every payer has paid.
    /// </summary>
    public class PaymentLedgerSessionTests
    {
        private static readonly CardDefinition[] Nothing = new CardDefinition[0];

        /// <summary>
        /// An open-hands session on P0's second turn: P0 placed <paramref name="p0Planets"/> and holds
        /// <paramref name="p0Cards"/>; every other player put <paramref name="vaults"/>[i] in their Vault and holds
        /// <paramref name="hands"/>[i] besides.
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
        private static void Charge(HotSeatSession session, CardDefinition card, PlayerId? target = null, bool doubleTax = false, bool finishPlayback = true)
        {
            session.SelectCard(InHandId(session, card));
            session.ChoosePlay(session.Screen.PlayOptions.Select(o => o.Label).ToList().FindIndex(l => l.StartsWith("Charge")));
            if (session.Screen.SelectableSystems.Count > 0) session.SelectSystem(session.Screen.SelectableSystems.First());
            if (target != null && session.Screen.SelectablePlayers.Count > 0) session.SelectPlayer(target.Value);
            if (doubleTax) session.ClickCard(InHandId(session, DoubleTax));
            session.Confirm();
            if (finishPlayback) session.PlaybackFinished();
        }

        /// <summary>The viewer chooses the Vault cards of <paramref name="cards"/> and pays with them.</summary>
        private static void Pay(HotSeatSession session, params CardDefinition[] cards)
        {
            foreach (var card in cards)
                session.ClickCard(session.Screen.Vault.First(c => c.Definition == card && !session.Screen.ChosenCards.Contains(c.InstanceId)).InstanceId);
            session.Confirm();
        }

        private static void Accept(HotSeatSession session)
        {
            session.AcceptAction();
            session.PlaybackFinished();
        }

        // --- rows for each kind of payment ---

        [Test]
        public void PaymentTitle_SaysEachOnlyForSeveralPayers()
        {
            var regionalMany = Session(new[] { Draco }, new[] { Regional }, new[] { new[] { Money5 }, new[] { Money3 } });
            Charge(regionalMany, Regional);
            StringAssert.EndsWith(" each", Notifications.PaymentTitle(regionalMany.Screen.Ledger));

            var regionalOne = Session(new[] { Draco }, new[] { Regional }, new[] { new[] { Money5 } });
            Charge(regionalOne, Regional);
            StringAssert.DoesNotContain(" each", Notifications.PaymentTitle(regionalOne.Screen.Ledger));

            var universal = Session(new[] { Draco }, new[] { Universal, DoubleTax }, new[] { new[] { Money5 }, new[] { Money3 } });
            Charge(universal, Universal, P2, doubleTax: true);
            StringAssert.DoesNotContain(" each", Notifications.PaymentTitle(universal.Screen.Ledger));
            StringAssert.EndsWith("  DOUBLE TAX x1", Notifications.PaymentTitle(universal.Screen.Ledger));

            var bounty = Session(Nothing, new[] { Bounty }, new[] { new[] { Money5 } });
            Charge(bounty, Bounty, P1);
            StringAssert.DoesNotContain(" each", Notifications.PaymentTitle(bounty.Screen.Ledger));

            var galaOne = Session(Nothing, new[] { GalacticGala }, new[] { new[] { Money5 } });
            Charge(galaOne, GalacticGala);
            StringAssert.DoesNotContain(" each", Notifications.PaymentTitle(galaOne.Screen.Ledger));

            var galaMany = Session(Nothing, new[] { GalacticGala }, new[] { new[] { Money5 }, new[] { Money3 } });
            Charge(galaMany, GalacticGala);
            StringAssert.EndsWith(" each", Notifications.PaymentTitle(galaMany.Screen.Ledger));
        }

        [Test]
        public void ARegionalTaxLevy_OpensALedger_WithEveryOpponentInTurnOrder_TheFirstPayingAndTheRestWaiting()
        {
            var session = Session(new[] { Draco }, new[] { Regional }, new[] { new[] { Money5 }, new[] { Money3 }, new[] { Money2 } });

            Charge(session, Regional);

            var ledger = session.Screen.Ledger;
            Assert.IsNotNull(ledger, "The ledger opens as soon as the levy is played.");
            Assert.AreEqual(PaymentKind.TaxLevy, ledger.Kind);
            Assert.AreEqual(Regional, ledger.PlayedCard.Definition);
            Assert.AreEqual(P0, ledger.Creditor);
            Assert.AreEqual(StarSystemId.Draco, ledger.ChargedSystem);
            Assert.AreEqual(3, ledger.Amount, "Draco's Tax with one Planet.");
            CollectionAssert.AreEqual(new[] { P1, P2, new PlayerId(3) }, ledger.Rows.Select(r => r.Payer));
            CollectionAssert.AreEqual(new[] { PayerState.Paying, PayerState.Waiting, PayerState.Waiting }, ledger.Rows.Select(r => r.State));
            Assert.IsTrue(ledger.Rows.All(r => r.Owed == 3 && r.Given.Count == 0 && r.Total == 0));
            Assert.IsTrue(ledger.IsOpen);
        }

        [Test]
        public void AUniversalTaxLevyWithDoubleTax_HasOneRow_ForTheChosenPlayer_OwingTheDoubledTax()
        {
            var session = Session(new[] { Draco }, new[] { Universal, DoubleTax }, new[] { new[] { Money5 }, new[] { Money5, Money3 } });

            Charge(session, Universal, P2, doubleTax: true);

            var ledger = session.Screen.Ledger;
            Assert.AreEqual(PaymentKind.TaxLevy, ledger.Kind);
            Assert.AreEqual(1, ledger.DoubleTaxes.Count);
            Assert.AreEqual(6, ledger.Amount, "Draco's Tax 3, doubled.");
            Assert.AreEqual(P2, ledger.Rows.Single().Payer);
            Assert.AreEqual(PayerState.Paying, ledger.Rows.Single().State);
            Assert.AreEqual(6, ledger.Rows.Single().Owed);
        }

        [Test]
        public void ABounty_HasOneRow_OwingTheBountyAmount()
        {
            var session = Session(Nothing, new[] { Bounty }, new[] { new[] { Money3 } });

            Charge(session, Bounty, P1);

            var ledger = session.Screen.Ledger;
            Assert.AreEqual(PaymentKind.Bounty, ledger.Kind);
            Assert.AreEqual(Bounty, ledger.PlayedCard.Definition);
            Assert.AreEqual(P1, ledger.Rows.Single().Payer);
            Assert.AreEqual(CoreInfo.BountyAmount, ledger.Rows.Single().Owed);
        }

        [Test]
        public void AGalacticGala_HasARowPerOpponent_AndAPayerWithNothingIsPaidWithANote()
        {
            var session = Session(Nothing, new[] { GalacticGala }, new[] { new[] { Money3 }, Nothing });
            Charge(session, GalacticGala);
            Assert.AreEqual(PaymentKind.GalacticGala, session.Screen.Ledger.Kind);
            CollectionAssert.AreEqual(new[] { P1, P2 }, session.Screen.Ledger.Rows.Select(r => r.Payer));

            Pay(session, Money3);

            // Nothing to Pay: P2 is asked nothing, so the ledger is complete as soon as P1 has paid.
            var ledger = session.Screen.LedgersToPlay.Single();
            session.PlaybackFinished();
            Assert.IsNull(session.Screen.Ledger, "Every payer has paid.");
            Assert.AreEqual(DecisionPanel.None, session.Screen.Panel);
            var nothing = ledger.Rows[1];
            Assert.AreEqual(PayerState.Paid, nothing.State);
            Assert.IsTrue(nothing.GaveNothing);
            Assert.AreEqual(CoreInfo.GalacticGalaAmount, nothing.Owed);
            Assert.AreEqual("Nothing to pay with", Notifications.PaymentNotes(nothing));
        }

        [Test]
        public void ABounty_AgainstAPayerWithNothingToPay_OpensNoShieldsWindow_AndTheirRowIsPaidWithNothing()
        {
            var session = Session(Nothing, new[] { Bounty }, new[] { Nothing });

            Charge(session, Bounty, P1, finishPlayback: false);

            var row = session.Screen.LedgersToPlay.Single().Rows.Single();
            Assert.AreEqual(PayerState.Paid, row.State);
            Assert.IsTrue(row.GaveNothing, "Their row reads NOTHING TO PAY.");
            session.PlaybackFinished();
            Assert.AreEqual(DecisionPanel.None, session.Screen.Panel);
            Assert.AreEqual(P0, session.Screen.Viewer);
            Assert.IsNull(session.Screen.Ledger, "Nobody is left to pay.");
            Assert.IsNull(session.Screen.View.PendingDecision);
            Assert.IsFalse(session.Screen.CanAutoPickPayment);
            session.AutoPickPayment();
            Assert.IsEmpty(session.Screen.ChosenCards);
        }

        // --- states, totals and notes ---

        [Test]
        public void APayerWhoPaid_ShowsTheCardsGiven_TheTotal_AndTheOverpaidNote_WhileTheNextPays()
        {
            var session = Session(new[] { Draco }, new[] { Regional }, new[] { new[] { Money5 }, new[] { Money3 } });
            Charge(session, Regional);

            Pay(session, Money5);

            var playing = session.Screen.LedgersToPlay.Single();
            Assert.AreEqual(0, playing.FirstNewRow, "P1's row fills as the payment plays.");
            session.PlaybackFinished();
            var ledger = session.Screen.Ledger;
            var paid = ledger.Rows[0];
            Assert.AreEqual(PayerState.Paid, paid.State);
            CollectionAssert.AreEqual(new[] { Money5 }, paid.Given.Select(c => c.Definition));
            Assert.AreEqual(5, paid.Total);
            Assert.AreEqual(2, paid.Overpaid);
            StringAssert.Contains("Overpaid by 2", Notifications.PaymentNotes(paid));
            Assert.AreEqual(PayerState.Paying, ledger.Rows[1].State);
            Assert.AreEqual(playing.DemandId, ledger.DemandId, "The same ledger stays open.");
        }

        [Test]
        public void ATaxLevyPaidByTheViewer_ThroughTheSessionsLedgers_ShakesAndBursts()
        {
            var session = Session(new[] { Draco }, new[] { Regional }, new[] { new[] { Money5 }, new[] { Money3 } });
            Charge(session, Regional);
            Pay(session, Money5);

            var screen = session.Screen;
            // The payment plays on the payer's own screen, whoever the session then shows.
            var context = new FeedbackContext(P1, false, AISpeed.Normal, new PlayerId[0]);
            var cues = Feedback.Plan(screen.EventsToPlay, screen.View, context, screen.LedgersToPlay).SelectMany(c => c).ToList();
            var events = string.Join(",", screen.EventsToPlay.Select(e => e.GetType().Name));
            var rows = string.Join(",", screen.LedgersToPlay.SelectMany(l => l.Rows).Select(r => r.Payer + "/" + (r.Event != null)));
            var diag = $"viewer {screen.Viewer}, events {events}, rows {rows}";

            Assert.AreEqual(1, cues.Count(c => c.IsMotion && c.Motion == MotionCueKind.Shake), "The payment event matches the ledger's row by reference. " + diag);
            Assert.AreEqual(1, cues.Count(c => c.IsMotion && c.Motion == MotionCueKind.Burst));
        }

        [Test]
        public void ARowPaidWithAPlanet_SaysSo()
        {
            var game = GameWhere(new[] { Bounty }, new[] { Draco });
            GameAssert.Accepted(game, new EndTurn(P0));
            GameAssert.Accepted(game, new PlacePlanet(P1, InHand(game, P1, Draco).InstanceId, StarSystemId.Draco));
            GameAssert.Accepted(game, new EndTurn(P1));
            var session = HotSeatSession.Start(game, openHands: true);
            Charge(session, Bounty, P1);
            if (session.Screen.Panel == DecisionPanel.Shields) Accept(session);

            session.ClickCard(session.Screen.View.Tables[P1].SelectMany(g => g.Cards).Single().InstanceId);
            session.Confirm();

            var row = session.Screen.LedgersToPlay.Single().Rows.Single();
            Assert.IsTrue(row.PaidWithPlanets);
            Assert.AreEqual("Paid with a Planet", Notifications.PaymentNotes(row));
        }

        [Test]
        public void TheViewersRow_HoldsTheChosenCards_AndSelectedOfOwes_WhileTheyPay()
        {
            var session = Session(Nothing, new[] { Bounty }, new[] { new[] { Money3, Money1 } });
            Charge(session, Bounty, P1);
            Assert.AreEqual(P1, session.Screen.Viewer);
            Assert.AreEqual("Selected 0 / owes " + Crystals.Format(5), Notifications.LedgerSelected(session.Screen.Ledger.Rows.Single()));

            var money = session.Screen.Vault.First(c => c.Definition == Money3);
            session.ClickCard(money.InstanceId);

            var row = session.Screen.Ledger.Rows.Single();
            CollectionAssert.AreEqual(new[] { money }, row.Chosen);
            Assert.AreEqual(3, row.ChosenTotal);
            Assert.AreEqual("Selected 3 / owes " + Crystals.Format(5), Notifications.LedgerSelected(row));
            Assert.IsEmpty(row.Given, "Choosing gives nothing yet.");

            session.ClickCard(money.InstanceId);
            Assert.IsEmpty(session.Screen.Ledger.Rows.Single().Chosen, "Tapping again unchooses.");
        }

        [Test]
        public void AutoPick_ReplacesTheSelection_AndLeavesItEditableUntilPay()
        {
            var session = Session(Nothing, new[] { Bounty }, new[] { new[] { Money3, Money5 } });
            Charge(session, Bounty, P1);
            var three = session.Screen.Vault.Single(c => c.Definition == Money3);
            var five = session.Screen.Vault.Single(c => c.Definition == Money5);
            session.ClickCard(three.InstanceId);
            Assert.IsTrue(session.Screen.CanAutoPickPayment);

            session.AutoPickPayment();

            Assert.IsTrue(session.Screen.CanConfirm);
            Assert.IsEmpty(session.Screen.EventsToPlay, "Auto-Pick only chooses cards.");
            CollectionAssert.AreEqual(new[] { five }, session.Screen.Ledger.Rows.Single().Chosen);
            session.ClickCard(five.InstanceId);
            Assert.IsEmpty(session.Screen.Ledger.Rows.Single().Chosen);
            Assert.IsFalse(session.Screen.CanConfirm);
        }

        // --- the Vault as Value Stacks ---

        private static HotSeatSession PayingFromACrowdedVault()
        {
            // A turn allows three plays, so three Vault cards: two of one value, one of another.
            var vault = new[] { Money1, Money5, Money1 };
            var session = Session(Nothing, new[] { Bounty }, new[] { vault });
            Charge(session, Bounty, P1);
            return session;
        }

        [Test]
        public void VaultStacks_GroupTheVaultByCashValue_HighestFirst()
        {
            var session = PayingFromACrowdedVault();

            var stacks = session.Screen.VaultStacks;

            CollectionAssert.AreEqual(new[] { 5, 1 }, stacks.Select(s => s.CashValue));
            CollectionAssert.AreEqual(new[] { 1, 2 }, stacks.Select(s => s.Count));
            CollectionAssert.AreEqual(new[] { 0, 0 }, stacks.Select(s => s.Picked));
            Assert.AreEqual(session.Screen.Vault.Count, stacks.Sum(s => s.Cards.Count), "Every Vault card is in exactly one stack.");
            foreach (var stack in stacks) Assert.IsTrue(stack.Cards.All(c => c.Definition.CashValue == stack.CashValue));
        }

        [Test]
        public void VaultStacks_CountPickedCards_AsTheyArePickedAndPutBack()
        {
            var session = PayingFromACrowdedVault();
            var ones = session.Screen.VaultStacks.Single(s => s.CashValue == 1);
            var first = ones.TopUnpicked;
            Assert.IsNotNull(first);

            session.ClickCard(first.InstanceId);
            var picked = session.Screen.VaultStacks.Single(s => s.CashValue == 1);
            Assert.AreEqual(1, picked.Picked);
            Assert.AreEqual(2, picked.Count, "Picking leaves the card in its stack.");
            Assert.AreNotEqual(first.InstanceId, picked.TopUnpicked.InstanceId, "The next click takes the next card.");
            Assert.AreEqual(first.InstanceId, picked.TopPicked.InstanceId);

            session.ClickCard(picked.TopUnpicked.InstanceId);
            Assert.AreEqual(2, session.Screen.VaultStacks.Single(s => s.CashValue == 1).Picked);
            Assert.IsNull(session.Screen.VaultStacks.Single(s => s.CashValue == 1).TopUnpicked, "Every card of the stack is picked.");
            Assert.AreEqual(0, session.Screen.VaultStacks.Single(s => s.CashValue == 5).Picked, "Other stacks are untouched.");

            session.ClickCard(session.Screen.VaultStacks.Single(s => s.CashValue == 1).TopPicked.InstanceId);
            Assert.AreEqual(1, session.Screen.VaultStacks.Single(s => s.CashValue == 1).Picked, "A click on a picked card puts it back.");
        }

        [Test]
        public void VaultStacks_AllPicked_HaveNoTopUnpicked_AndFollowAutoPick()
        {
            var session = PayingFromACrowdedVault();
            session.AutoPickPayment();

            var stacks = session.Screen.VaultStacks;
            Assert.AreEqual(session.Screen.ChosenCards.Count, stacks.Sum(s => s.Picked), "The picked counts follow whatever selected the cards.");
            var five = stacks.Single(s => s.CashValue == 5);
            Assert.AreEqual(1, five.Picked);
            Assert.IsNull(five.TopUnpicked);
        }

        [Test]
        public void VaultStacks_AreEmptyWithoutAVault()
        {
            var session = Session(Nothing, new[] { Bounty }, new[] { new[] { Money1 } });
            Assert.IsEmpty(session.Screen.VaultStacks, "Nobody pays yet; the viewer's Vault is empty.");
        }

        [Test]
        public void OnlyTheViewersOwnPayingRow_HoldsChosenCards()
        {
            var session = Session(new[] { Draco }, new[] { Regional }, new[] { new[] { Money5 }, new[] { Money3 } });
            Charge(session, Regional);
            session.ClickCard(session.Screen.Vault.First().InstanceId);

            var ledger = session.Screen.Ledger;
            Assert.AreEqual(1, ledger.Rows[0].Chosen.Count);
            Assert.IsEmpty(ledger.Rows[1].Chosen);
        }

        // --- the viewer's turn to pay ---

        [Test]
        public void WhileTheViewerPays_TheyPayNowWithTheirVaultCards()
        {
            var session = Session(Nothing, new[] { Bounty }, new[] { new[] { Money3, Money1 } });
            Charge(session, Bounty, P1);

            Assert.IsTrue(session.Screen.ViewerPays);
            CollectionAssert.AreEquivalent(new[] { Money3, Money1 }, session.Screen.Vault.Select(c => c.Definition), "The Vault cards are there to pay with.");
        }

        [Test]
        public void TheViewerPaysOnlyBetweenTheDemandAndThePayment()
        {
            var session = Session(Nothing, new[] { Bounty }, new[] { new[] { Money3, Money1 } });
            Assert.IsFalse(session.Screen.ViewerPays);

            Charge(session, Bounty, P1);
            Pay(session, Money3, Money1);
            session.PlaybackFinished();

            Assert.IsFalse(session.Screen.ViewerPays);
        }

        [Test]
        public void AViewerWithAnEmptyVault_HasNothingToPayWith()
        {
            var session = Session(Nothing, new[] { Bounty }, new[] { Nothing });
            Charge(session, Bounty, P1);

            if (session.Screen.Panel != DecisionPanel.Payment) Assert.Pass("Nothing to pay with: the payment is settled without asking.");
            Assert.IsEmpty(session.Screen.Vault);

        }

        // --- lifetime ---

        [Test]
        public void TheLedger_StaysOpenBetweenPayers_AndClosesOnlyAfterTheLast()
        {
            var session = Session(new[] { Draco }, new[] { Regional }, new[] { new[] { Money5 }, new[] { Money3 } });
            Charge(session, Regional);

            Pay(session, Money5);
            Assert.IsTrue(session.Screen.LedgersToPlay.Single().IsOpen, "P2 is still to pay.");
            Assert.IsNotNull(session.Screen.Ledger);
            session.PlaybackFinished();
            Assert.IsNotNull(session.Screen.Ledger, "Open while P2 pays.");

            Pay(session, Money3);

            var last = session.Screen.LedgersToPlay.Single();
            Assert.IsFalse(last.IsOpen);
            Assert.AreEqual(1, last.FirstNewRow);
            CollectionAssert.AreEqual(new[] { PayerState.Paid, PayerState.Paid }, last.Rows.Select(r => r.State));
            Assert.IsNull(session.Screen.Ledger, "Closed once the last payer paid.");
            session.PlaybackFinished();
            Assert.IsNull(session.Screen.Ledger);
            Assert.IsEmpty(session.Screen.LedgersToPlay);
        }

        [Test]
        public void RaisingShields_LeavesARowWithNothingPaid()
        {
            var session = Session(Nothing, new[] { GalacticGala }, new[] { new[] { Money3 }, new[] { Money2 } },
                new[] { new[] { RaiseShields }, Nothing });
            Charge(session, GalacticGala);
            Assert.IsTrue(session.Screen.CanRaiseShields);

            session.RaiseShields();
            session.PlaybackFinished();
            if (session.Screen.Viewer == P0) Accept(session);

            var ledger = session.Screen.Ledger;
            Assert.IsNotNull(ledger, "P2 is still to pay.");
            var shielded = ledger.Rows[0];
            Assert.AreEqual(P1, shielded.Payer);
            Assert.AreEqual(PayerState.Shielded, shielded.State);
            Assert.IsEmpty(shielded.Given);
            Assert.AreEqual(0, shielded.Total);
            Assert.AreEqual(PayerState.Paying, ledger.Rows[1].State);
        }

        [Test]
        public void TheLedger_ShowsItsPublicFormToTheNextPayer_WhileTheHandoffScreenHidesTheGame()
        {
            var game = GameWhere(new[] { GalacticGala }, new[] { Money3 }, new[] { Money1 });
            GameAssert.Accepted(game, new EndTurn(P0));
            GameAssert.Accepted(game, new PlayToVault(P1, InHand(game, P1, Money3).InstanceId));
            GameAssert.Accepted(game, new EndTurn(P1));
            GameAssert.Accepted(game, new PlayToVault(P2, InHand(game, P2, Money1).InstanceId));
            GameAssert.Accepted(game, new EndTurn(P2));
            var session = HotSeatSession.Start(game);
            session.ConfirmHandoff();
            session.SelectCard(InHandId(session, GalacticGala));
            session.ChoosePlay(session.Screen.PlayOptions.Select(o => o.Label).ToList().FindIndex(l => l.StartsWith("Charge")));
            session.Confirm();
            session.PlaybackFinished();

            Assert.IsTrue(session.Screen.ShowsHandoffScreen);
            var ledger = session.Screen.Ledger;
            Assert.IsNotNull(ledger, "The Handoff Screen shows the ledger.");
            CollectionAssert.AreEqual(new[] { P1, P2 }, ledger.Rows.Select(r => r.Payer));
            Assert.AreEqual(PayerState.Paying, ledger.Rows[0].State);
            Assert.AreEqual(PayerState.Waiting, ledger.Rows[1].State);
            Assert.IsEmpty(session.Screen.LedgersToPlay);
            Assert.IsEmpty(session.Screen.Hand, "No hand shows on the Handoff Screen.");

            session.ConfirmHandoff();
            if (session.Screen.Panel == DecisionPanel.Shields) Accept(session);
            session.ClickCard(session.Screen.Vault.First().InstanceId);
            Assert.AreEqual(1, session.Screen.Ledger.Rows[0].Chosen.Count);
            session.Confirm();
            session.PlaybackFinished();

            Assert.IsTrue(session.Screen.ShowsHandoffScreen);
            ledger = session.Screen.Ledger;
            Assert.AreEqual(PayerState.Paid, ledger.Rows[0].State);
            Assert.AreEqual(3, ledger.Rows[0].Total, "Cards already paid are public.");
            Assert.AreEqual(PayerState.Paying, ledger.Rows[1].State);
            Assert.IsEmpty(ledger.Rows[1].Chosen, "Nobody's chosen cards show on the Handoff Screen.");
            session.ConfirmHandoff();
            Assert.IsNotNull(session.Screen.Ledger, "P2 sees the ledger once at the screen.");
        }

        [Test]
        public void TheSpectatorView_CarriesTheLedger_OfAPaymentDue()
        {
            var session = HotSeatSession.Start(Scenarios.Find(Scenarios.PaymentDue).CreateGame(), openHands: true,
                seats: new[] { SeatKind.AIPlayer, SeatKind.AIPlayer });

            Assert.IsTrue(session.Screen.IsSpectatorView);
            var ledger = session.Screen.Ledger;
            Assert.IsNotNull(ledger, "The Spectator View shows the ledger.");
            Assert.AreEqual(PayerState.Paying, ledger.Rows.Single().State);
            Assert.IsEmpty(ledger.Rows.Single().Chosen, "A spectator never sees chosen cards.");
        }

        [Test]
        public void Unchoosing_ReturnsEveryChosenCard_AtOnce()
        {
            var session = Session(Nothing, new[] { Bounty }, new[] { new[] { Money3, Money1 } });
            Charge(session, Bounty, P1);
            foreach (var card in session.Screen.Vault) session.ClickCard(card.InstanceId);
            Assert.AreEqual(2, session.Screen.Ledger.Rows.Single().Chosen.Count);

            session.UnchooseAll();

            Assert.IsEmpty(session.Screen.ChosenCards);
            Assert.IsEmpty(session.Screen.Ledger.Rows.Single().Chosen);
            Assert.IsFalse(session.Screen.CanConfirm, "Nothing is chosen to pay with.");
        }

        [Test]
        public void AGameStartedAtAPayment_ShowsALedgerForIt_WithoutAPlayedCard()
        {
            var session = HotSeatSession.Start(Scenarios.Find(Scenarios.PaymentDue).CreateGame(), openHands: true);

            var ledger = session.Screen.Ledger;
            Assert.IsNotNull(ledger);
            Assert.AreEqual(PaymentKind.Unknown, ledger.Kind);
            Assert.IsNull(ledger.PlayedCard);
            Assert.AreEqual(new PlayerId(1), ledger.Rows.Single().Payer);
            Assert.AreEqual(PayerState.Paying, ledger.Rows.Single().State);
            Assert.AreEqual(5, ledger.Rows.Single().Owed);
        }
    }
}
