using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    /// <summary>Choosing the cards to pay with, and payments answered during another player's turn, through the <see cref="HotSeatSession"/>.</summary>
    public class PaymentSessionTests
    {
        /// <summary>
        /// A game on P0's second turn in which P1 put <paramref name="p1Vault"/> in their Vault and placed a Draco Planet
        /// and a Rogue Planet in Draco on their first turn; P0 holds <paramref name="p0Cards"/>.
        /// </summary>
        private static Game GameWhereP1HasAVaultAndATable(CardDefinition[] p0Cards, params CardDefinition[] p1Vault)
        {
            var game = GameWhere(p0Cards, p1Vault.Concat(new[] { Draco, Rogue }).ToArray());
            GameAssert.Accepted(game, new EndTurn(P0));
            foreach (var money in p1Vault) GameAssert.Accepted(game, new PlayToVault(P1, InHand(game, P1, money).InstanceId));
            GameAssert.Accepted(game, new PlacePlanet(P1, InHand(game, P1, Draco).InstanceId, StarSystemId.Draco));
            GameAssert.Accepted(game, new PlacePlanet(P1, InHand(game, P1, Rogue).InstanceId, StarSystemId.Draco));
            GameAssert.Accepted(game, new EndTurn(P1));
            return game;
        }

        /// <summary>A session in which P1, with 3 Cr in their Vault and a Draco Planet (4 Cr) and a Rogue Planet on their Table, must pay P0 a Bounty.</summary>
        private static HotSeatSession SessionWhereP1MustPayABounty()
        {
            var game = GameWhereP1HasAVaultAndATable(new[] { Bounty }, Money3);
            GameAssert.AcceptedUnshielded(game, new PlayAction(P0, InHand(game, P0, Bounty).InstanceId, P1));
            var session = HotSeatSession.Start(game, openHands: true);
            Assert.AreEqual(DecisionPanel.Payment, session.Screen.Panel);
            return session;
        }

        private static int InVault(HotSeatSession session, CardDefinition definition) =>
            session.Screen.View.Vaults[session.Screen.Viewer].First(c => c.Definition == definition).InstanceId;

        private static int OnTable(HotSeatSession session, CardDefinition definition) =>
            session.Screen.View.Tables[session.Screen.Viewer].SelectMany(g => g.Cards).First(c => c.Definition == definition).InstanceId;

        [Test]
        public void PaymentDrops_MixWithClicks_AndOnlyConfirmTransfersTheCards()
        {
            var session = SessionWhereP1MustPayABounty();
            var money = InVault(session, Money3);
            var planet = OnTable(session, Draco);

            session.DropCard(money, DropZone.PaymentArea);
            Assert.IsFalse(session.Screen.CanConfirm);
            Assert.IsFalse(session.Screen.DropZones.ContainsKey(money));
            session.ClickCard(planet);
            Assert.IsTrue(session.Screen.CanConfirm);
            Assert.IsEmpty(session.Screen.EventsToPlay);
            Assert.AreEqual(money, InVault(session, Money3), "Choosing does not transfer assets.");
            session.DropCard(planet, null);
            Assert.IsFalse(session.Screen.CanConfirm);
            CollectionAssert.AreEqual(new[] { money }, session.Screen.ChosenCards);
            session.DropCard(money, DropZone.PaymentArea);
            CollectionAssert.AreEqual(new[] { money }, session.Screen.ChosenCards, "Dropping inside keeps a selected card chosen.");
            session.DropCard(planet, DropZone.PaymentArea);
            session.Confirm();

            CollectionAssert.AreEquivalent(new[] { money, planet }, session.Screen.EventsToPlay.OfType<PaymentMade>()
                .Single().Cards.Select(c => c.InstanceId));
        }

        [Test]
        public void InvalidPaymentDrops_LeaveTheChoiceUnchanged()
        {
            var session = SessionWhereP1MustPayABounty();
            var money = InVault(session, Money3);
            session.DropCard(money, DropZone.Table);
            session.DropCard(OnTable(session, Rogue), DropZone.PaymentArea);
            session.DropCard(session.Screen.Hand[0].InstanceId, DropZone.PaymentArea);
            Assert.IsEmpty(session.Screen.ChosenCards);

            session.ClickCard(money);
            session.DropCard(money, DropZone.Vault);
            Assert.IsEmpty(session.Screen.ChosenCards, "Every drop outside the payment area unchooses.");
            Assert.AreEqual(DropZone.PaymentArea, session.Screen.DropZones[money].Single().Zone);
        }

        [Test]
        public void PayableVaultAndTableCards_ListThePaymentArea_WhileHandAndRoguePlanetsDoNot()
        {
            var session = SessionWhereP1MustPayABounty();
            var payable = new[] { InVault(session, Money3), OnTable(session, Draco) };

            CollectionAssert.AreEquivalent(payable, session.Screen.DropZones.Keys);
            foreach (var id in payable)
                Assert.AreEqual(DropZone.PaymentArea, session.Screen.DropZones[id].Single().Zone);
        }

        [Test]
        public void TheLedger_OpensWithNothingChosen_AndTheVaultAndTableSelectable()
        {
            var session = SessionWhereP1MustPayABounty();

            var screen = session.Screen;
            Assert.AreEqual(P1, screen.Viewer);
            CollectionAssert.AreEquivalent(new[] { InVault(session, Money3), OnTable(session, Draco) }, screen.SelectableCards);
            Assert.IsEmpty(screen.ChosenCards);
            Assert.IsFalse(screen.CanConfirm);
            Assert.IsFalse(screen.CanCancel);
            Assert.IsFalse(screen.CanEndTurn);
            Assert.AreEqual("Pay Player 1 5<sprite=\"CutGem\" name=\"cut-gem\" tint=1> (0<sprite=\"CutGem\" name=\"cut-gem\" tint=1> chosen)", screen.PanelText);
        }

        [Test]
        public void RoguePlanets_AndCardsInHand_CannotBeChosen()
        {
            var session = SessionWhereP1MustPayABounty();

            session.ClickCard(OnTable(session, Rogue));
            session.ClickCard(session.Screen.View.Hand[0].InstanceId);

            Assert.IsEmpty(session.Screen.ChosenCards);
            Assert.IsFalse(session.Screen.SelectableCards.Contains(OnTable(session, Rogue)));
        }

        [Test]
        public void ClickCard_ChoosesAndUnchoosesACard_ShowingTheRunningTotal()
        {
            var session = SessionWhereP1MustPayABounty();
            var money = InVault(session, Money3);

            session.ClickCard(money);
            CollectionAssert.AreEqual(new[] { money }, session.Screen.ChosenCards);
            Assert.AreEqual("Pay Player 1 5<sprite=\"CutGem\" name=\"cut-gem\" tint=1> (3<sprite=\"CutGem\" name=\"cut-gem\" tint=1> chosen)", session.Screen.PanelText);

            session.ClickCard(OnTable(session, Draco));
            Assert.AreEqual("Pay Player 1 5<sprite=\"CutGem\" name=\"cut-gem\" tint=1> (7<sprite=\"CutGem\" name=\"cut-gem\" tint=1> chosen)", session.Screen.PanelText);

            session.ClickCard(money);
            CollectionAssert.AreEqual(new[] { OnTable(session, Draco) }, session.Screen.ChosenCards);
        }

        [Test]
        public void ADroppedVaultCard_IsChosenExactlyAsAClickChoosesIt_AndTakingItBackReturnsItToTheShelf()
        {
            var clicked = SessionWhereP1MustPayABounty();
            var dropped = SessionWhereP1MustPayABounty();
            var money = InVault(dropped, Money3);

            clicked.ClickCard(InVault(clicked, Money3));
            dropped.DropCard(money, DropZone.PaymentArea);

            CollectionAssert.AreEqual(clicked.Screen.ChosenCards, dropped.Screen.ChosenCards, "Drop and click choose the same card.");
            Assert.AreEqual(clicked.Screen.PanelText, dropped.Screen.PanelText, "\"Selected x / owes y\" follows a drop as it follows a click.");
            Assert.AreEqual(clicked.Screen.CanConfirm, dropped.Screen.CanConfirm);

            dropped.ClickCard(money);
            Assert.IsEmpty(dropped.Screen.ChosenCards, "Clicking the card in the row, or its trace, takes it back.");
            Assert.AreEqual(DropZone.PaymentArea, dropped.Screen.DropZones[money].Single().Zone, "It is back on the shelf, free to be dragged again.");
        }

        [Test]
        public void ADroppedVaultCard_IsUnchosen_ByLettingItGoOutsideTheRowAgain()
        {
            var session = SessionWhereP1MustPayABounty();
            var money = InVault(session, Money3);
            session.DropCard(money, DropZone.PaymentArea);
            CollectionAssert.AreEqual(new[] { money }, session.Screen.ChosenCards);

            session.DropCard(money, null);

            Assert.IsEmpty(session.Screen.ChosenCards, "A chosen card let go on no zone is taken back.");
            Assert.AreEqual(DropZone.PaymentArea, session.Screen.DropZones[money].Single().Zone, "It is back on the shelf.");
        }

        [Test]
        public void AVaultCardLetGoOutsideTheRow_StaysUnchosen()
        {
            var session = SessionWhereP1MustPayABounty();
            var money = InVault(session, Money3);

            session.DropCard(money, null);
            session.DropCard(money, DropZone.Table);

            Assert.IsEmpty(session.Screen.ChosenCards);
        }

        [Test]
        public void Pay_IsEnabledOnlyOnceTheChosenCardsCoverTheAmount()
        {
            var session = SessionWhereP1MustPayABounty();

            session.ToggleCard(InVault(session, Money3));
            Assert.IsFalse(session.Screen.CanConfirm);
            session.ToggleCard(InVault(session, Money3));
            session.ToggleCard(OnTable(session, Draco));
            Assert.IsFalse(session.Screen.CanConfirm);
            session.ToggleCard(InVault(session, Money3));
            Assert.IsTrue(session.Screen.CanConfirm);
        }

        [Test]
        public void APayerWhoCannotCoverTheAmount_MustChooseEverythingTheyCanPayWith()
        {
            var game = GameWhere(new[] { Bounty }, new[] { Money1, Money2 });
            GameAssert.Accepted(game, new EndTurn(P0));
            GameAssert.Accepted(game, new PlayToVault(P1, InHand(game, P1, Money1).InstanceId));
            GameAssert.Accepted(game, new PlayToVault(P1, InHand(game, P1, Money2).InstanceId));
            GameAssert.Accepted(game, new EndTurn(P1));
            GameAssert.AcceptedUnshielded(game, new PlayAction(P0, InHand(game, P0, Bounty).InstanceId, P1));
            var session = HotSeatSession.Start(game, openHands: true);
            Assert.AreEqual("Pay Player 1 5<sprite=\"CutGem\" name=\"cut-gem\" tint=1>: you only have 3<sprite=\"CutGem\" name=\"cut-gem\" tint=1>, pay all of it (0<sprite=\"CutGem\" name=\"cut-gem\" tint=1> chosen)", session.Screen.PanelText);

            session.ToggleCard(InVault(session, Money2));
            Assert.IsFalse(session.Screen.CanConfirm);
            session.ToggleCard(InVault(session, Money1));
            Assert.IsTrue(session.Screen.CanConfirm);
        }

        [Test]
        public void ConfirmingTooLittle_IsIgnored()
        {
            var session = SessionWhereP1MustPayABounty();
            session.ToggleCard(InVault(session, Money3));

            session.Confirm();

            Assert.AreEqual(DecisionPanel.Payment, session.Screen.Panel);
            Assert.IsNull(session.Screen.Rejection);
        }

        [Test]
        public void ConfirmingThePayment_HandsTheChosenCardsToTheCreditor()
        {
            var session = SessionWhereP1MustPayABounty();
            var chosen = new[] { InVault(session, Money3), OnTable(session, Draco) };
            foreach (var card in chosen) session.ClickCard(card);

            session.Confirm();

            var screen = session.Screen;
            Assert.IsNull(screen.Rejection);
            Assert.AreEqual(P0, screen.Viewer);
            Assert.AreEqual(DecisionPanel.None, screen.Panel);
            Assert.IsEmpty(screen.ChosenCards);
            var payment = screen.EventsToPlay.OfType<PaymentMade>().Single();
            Assert.AreEqual(P1, payment.Payer);
            CollectionAssert.AreEquivalent(chosen, payment.Cards.Select(c => c.InstanceId));
            Assert.IsTrue(screen.View.Vaults[P0].Any(c => c.InstanceId == chosen[0]));
            Assert.IsTrue(screen.View.Tables[P0].SelectMany(g => g.Cards).Any(c => c.InstanceId == chosen[1]));
        }

        [Test]
        public void APayerWithNothingPayable_IsOnlyAskedToLetItThrough_AndTheTurnCarriesOn()
        {
            var session = HotSeatSession.Start(GameWhereP0Holds(Bounty, Money3), openHands: true);
            session.SelectCard(session.Screen.View.Hand.First(c => c.Definition == Bounty).InstanceId);
            session.ChoosePlay(session.Screen.PlayOptions.Select(o => o.Label).ToList().IndexOf("Charge a player 5<sprite=\"CutGem\" name=\"cut-gem\" tint=1>"));

            session.Confirm();
            session.PlaybackFinished();
            Assert.AreEqual(P1, session.Screen.Viewer);
            Assert.AreEqual(DecisionPanel.Shields, session.Screen.Panel);
            session.AcceptAction();

            var screen = session.Screen;
            Assert.IsEmpty(screen.EventsToPlay.OfType<PaymentMade>().Single().Cards);
            session.PlaybackFinished();
            Assert.AreEqual(P0, screen.Viewer);
            Assert.AreEqual(DecisionPanel.None, session.Screen.Panel);
            session.PlaybackFinished();
            Assert.IsTrue(session.Screen.CanEndTurn);
            Assert.IsNotEmpty(session.Screen.SelectableCards);
        }

        [Test]
        public void ABountyInHotSeat_GoesThroughTheHandoffScreenToThePayerAndBack()
        {
            var game = GameWhereP1HasAVaultAndATable(new[] { Bounty }, Money5);
            var session = HotSeatSession.Start(game);
            session.ConfirmHandoff();
            session.SelectCard(session.Screen.View.Hand.First(c => c.Definition == Bounty).InstanceId);
            session.ChoosePlay(session.Screen.PlayOptions.Select(o => o.Label).ToList().IndexOf("Charge a player 5<sprite=\"CutGem\" name=\"cut-gem\" tint=1>"));
            session.Confirm();

            Assert.IsTrue(session.Screen.ShowsHandoffScreen);
            Assert.AreEqual(P1, session.Screen.Viewer);
            session.ConfirmHandoff();
            session.PlaybackFinished();

            Assert.AreEqual(DecisionPanel.Payment, session.Screen.Panel);
            session.ClickCard(InVault(session, Money5));
            session.Confirm();

            Assert.IsTrue(session.Screen.ShowsHandoffScreen);
            Assert.AreEqual(P0, session.Screen.Viewer);
            session.ConfirmHandoff();
            var payment = session.Screen.EventsToPlay.OfType<PaymentMade>().Single();
            Assert.AreEqual(5, payment.Cards.Sum(c => c.Definition.CashValue));
        }

        [Test]
        public void AGalacticGalaInHotSeat_AsksEachOpponentInTurn_ThroughTheHandoffScreen()
        {
            var game = GameWhere(new[] { GalacticGala }, new[] { Money3 }, new CardDefinition[0]);
            GameAssert.Accepted(game, new EndTurn(P0));
            GameAssert.Accepted(game, new PlayToVault(P1, InHand(game, P1, Money3).InstanceId));
            GameAssert.Accepted(game, new EndTurn(P1));
            GameAssert.Accepted(game, new EndTurn(P2));
            var session = HotSeatSession.Start(game);
            session.ConfirmHandoff();
            session.SelectCard(session.Screen.View.Hand.First(c => c.Definition == GalacticGala).InstanceId);
            session.ChoosePlay(session.Screen.PlayOptions.Select(o => o.Label).ToList().IndexOf("Charge every opponent 2<sprite=\"CutGem\" name=\"cut-gem\" tint=1>"));

            // Player 2 pays with their 3 Cr.
            Assert.AreEqual(P1, session.Screen.Viewer);
            Assert.IsTrue(session.Screen.ShowsHandoffScreen);
            session.ConfirmHandoff();
            session.PlaybackFinished();
            session.ClickCard(InVault(session, Money3));
            session.Confirm();

            // Player 3 has nothing to pay with and no Raise Shields, but is asked to let the levy through all the same.
            Assert.AreEqual(P2, session.Screen.Viewer);
            Assert.IsTrue(session.Screen.ShowsHandoffScreen);
            session.ConfirmHandoff();
            session.PlaybackFinished();
            Assert.AreEqual(DecisionPanel.Shields, session.Screen.Panel);
            session.AcceptAction();
            Assert.AreEqual(P0, session.Screen.Viewer);
            Assert.IsTrue(session.Screen.ShowsHandoffScreen);
            session.ConfirmHandoff();
            var payments = session.Screen.EventsToPlay.OfType<PaymentMade>().ToList();
            CollectionAssert.AreEqual(new[] { P1, P2 }, payments.Select(p => p.Payer));
            Assert.AreEqual(3, session.Screen.View.VaultValue(P0));
        }

        [Test]
        public void TheLedger_StatesThePaymentOfTheBountyItAnswered_WithTheCardsGivenAndTheOverpayment()
        {
            var session = HotSeatSession.Start(GameWhereP1HasAVaultAndATable(new[] { Bounty }, Money3), openHands: true);
            session.SelectCard(session.Screen.View.Hand.First(c => c.Definition == Bounty).InstanceId);
            session.ChoosePlay(session.Screen.PlayOptions.Select(o => o.Label).ToList().IndexOf("Charge a player 5<sprite=\"CutGem\" name=\"cut-gem\" tint=1>"));
            session.Confirm();
            session.PlaybackFinished();
            session.AcceptAction();
            session.PlaybackFinished();
            Assert.AreEqual(DecisionPanel.Payment, session.Screen.Panel);
            var chosen = new[] { InVault(session, Money3), OnTable(session, Draco) };
            foreach (var card in chosen) session.ClickCard(card);

            session.Confirm();

            var scene = session.Screen.LedgersToPlay.Single();
            Assert.AreEqual(PaymentKind.Bounty, scene.Kind);
            Assert.AreEqual(P0, scene.Creditor);
            Assert.AreEqual(Bounty, scene.PlayedCard.Definition, "The Bounty was played in an earlier batch of events.");
            var row = scene.Rows.Single();
            Assert.AreEqual(P1, row.Payer);
            Assert.AreEqual(CoreInfo.BountyAmount, row.Owed);
            CollectionAssert.AreEquivalent(chosen, row.Given.Select(c => c.InstanceId));
            Assert.AreEqual(3 + 4, row.Total);
            Assert.AreEqual(2, row.Overpaid);
            Assert.IsTrue(row.PaidWithPlanets);
        }

        [Test]
        public void TheLedger_KnowsWhatWasOwed_EvenWhenTheSessionStartedAtThePayment()
        {
            var session = SessionWhereP1MustPayABounty();
            session.ClickCard(InVault(session, Money3));
            session.ClickCard(OnTable(session, Draco));

            session.Confirm();

            var scene = session.Screen.LedgersToPlay.Single();
            Assert.AreEqual(PaymentKind.Unknown, scene.Kind, "The Bounty was played before the session began.");
            Assert.IsNull(scene.PlayedCard);
            Assert.AreEqual(CoreInfo.BountyAmount, scene.Rows.Single().Owed);
            Assert.AreEqual(2, scene.Rows.Single().Overpaid);
        }

        [Test]
        public void TheLedger_HasNoScene_WhenNothingIsPaid()
        {
            var session = SessionWhereP1MustPayABounty();

            Assert.IsEmpty(session.Screen.LedgersToPlay);
        }

        [Test]
        public void TheLedger_StaysOpenForTheDemand_WhileTheNextPayerIsStillToBeAsked()
        {
            var game = GameWhere(new[] { GalacticGala }, new[] { Money3 }, new[] { Money2 });
            GameAssert.Accepted(game, new EndTurn(P0));
            GameAssert.Accepted(game, new PlayToVault(P1, InHand(game, P1, Money3).InstanceId));
            GameAssert.Accepted(game, new EndTurn(P1));
            GameAssert.Accepted(game, new PlayToVault(P2, InHand(game, P2, Money2).InstanceId));
            GameAssert.Accepted(game, new EndTurn(P2));
            var session = HotSeatSession.Start(game);
            session.ConfirmHandoff();
            session.SelectCard(session.Screen.View.Hand.First(c => c.Definition == GalacticGala).InstanceId);
            session.ChoosePlay(session.Screen.PlayOptions.Select(o => o.Label).ToList().IndexOf("Charge every opponent 2<sprite=\"CutGem\" name=\"cut-gem\" tint=1>"));
            session.ConfirmHandoff();
            session.PlaybackFinished();
            session.ClickCard(InVault(session, Money3));
            session.Confirm();
            session.ConfirmHandoff();

            var scene = session.Screen.LedgersToPlay.Single();

            CollectionAssert.AreEqual(new[] { P1, P2 }, scene.Rows.Select(r => r.Payer));
            CollectionAssert.AreEqual(new[] { PayerState.Paid, PayerState.Paying }, scene.Rows.Select(r => r.State));
            Assert.IsTrue(scene.IsOpen, "P2 is still to be asked about shields.");
            Assert.AreEqual(scene.DemandId, session.Screen.Ledger.DemandId);
        }

        [Test]
        public void TheLedger_ShowsEveryPayerOfAGalacticGala_IncludingOneWithNothing()
        {
            var game = GameWhere(new[] { GalacticGala }, new[] { Money3 }, new CardDefinition[0]);
            GameAssert.Accepted(game, new EndTurn(P0));
            GameAssert.Accepted(game, new PlayToVault(P1, InHand(game, P1, Money3).InstanceId));
            GameAssert.Accepted(game, new EndTurn(P1));
            GameAssert.Accepted(game, new EndTurn(P2));
            var session = HotSeatSession.Start(game);
            session.ConfirmHandoff();
            session.SelectCard(session.Screen.View.Hand.First(c => c.Definition == GalacticGala).InstanceId);
            session.ChoosePlay(session.Screen.PlayOptions.Select(o => o.Label).ToList().IndexOf("Charge every opponent 2<sprite=\"CutGem\" name=\"cut-gem\" tint=1>"));
            session.ConfirmHandoff();
            session.PlaybackFinished();
            session.ClickCard(InVault(session, Money3));
            session.Confirm();
            session.ConfirmHandoff();
            session.PlaybackFinished();
            session.AcceptAction();
            session.ConfirmHandoff();

            var scene = session.Screen.LedgersToPlay.Single();

            Assert.AreEqual(PaymentKind.GalacticGala, scene.Kind);
            CollectionAssert.AreEqual(new[] { P1, P2 }, scene.Rows.Select(r => r.Payer));
            Assert.AreEqual(1, scene.Rows[0].Overpaid);
            Assert.IsTrue(scene.Rows[1].GaveNothing);
            Assert.AreEqual(CoreInfo.GalacticGalaAmount, scene.Rows[1].Owed);
        }

        // --- "Selected x / owes y" and the outcome line (v0.7.8, ticket 473) ---

        [Test]
        public void BeforeAnythingIsSelected_TheRowReadsSelectedZeroOwes_AndThereIsNoOutcomeLine()
        {
            var session = SessionWhereP1MustPayABounty();

            Assert.AreEqual("Selected 0 / owes " + Crystals.Format(5), Notifications.LedgerSelected(session.Screen.Ledger.RowOf(P1)));
            Assert.IsNull(session.Screen.PaymentOutcome);
        }

        [Test]
        public void SelectingAPlanetAndMoney_SaysWhichPlanetsGoToWhomAndWhatIsOverpaid()
        {
            var session = SessionWhereP1MustPayABounty();
            var creditor = session.Screen.NameOf(P0);

            session.ClickCard(InVault(session, Money3));
            Assert.AreEqual($"{Crystals.Format(3)} goes to {creditor}", session.Screen.PaymentOutcome,
                "Money alone that does not overpay names who receives it.");

            session.ClickCard(OnTable(session, Draco));
            Assert.AreEqual("Selected 7 / owes " + Crystals.Format(5), Notifications.LedgerSelected(session.Screen.Ledger.RowOf(P1)));
            Assert.AreEqual($"1 Planet goes to {creditor} · overpaid {Crystals.Format(2)}, no change", session.Screen.PaymentOutcome);
        }

        [Test]
        public void SelectingOnlyMoneyThatOverpays_SaysSoWithoutAPlanetPart()
        {
            var game = GameWhere(new[] { Bounty }, new[] { Money5, Money3 });
            GameAssert.Accepted(game, new EndTurn(P0));
            foreach (var money in new[] { Money5, Money3 }) GameAssert.Accepted(game, new PlayToVault(P1, InHand(game, P1, money).InstanceId));
            GameAssert.Accepted(game, new EndTurn(P1));
            GameAssert.AcceptedUnshielded(game, new PlayAction(P0, InHand(game, P0, Bounty).InstanceId, P1));
            var session = HotSeatSession.Start(game, openHands: true);

            session.ClickCard(InVault(session, Money5));
            session.ClickCard(InVault(session, Money3));

            Assert.AreEqual($"{Crystals.Format(8)} goes to {session.Screen.NameOf(P0)} · overpaid {Crystals.Format(3)}, no change",
                session.Screen.PaymentOutcome);
        }

        [Test]
        public void TheOutcomeLine_CountsPlanetsInThePlural()
        {
            var game = GameWhere(new[] { Bounty }, new[] { Draco, DracoAndromeda });
            GameAssert.Accepted(game, new EndTurn(P0));
            GameAssert.Accepted(game, new PlacePlanet(P1, InHand(game, P1, Draco).InstanceId, StarSystemId.Draco));
            GameAssert.Accepted(game, new PlacePlanet(P1, InHand(game, P1, DracoAndromeda).InstanceId, StarSystemId.Andromeda));
            GameAssert.Accepted(game, new EndTurn(P1));
            GameAssert.AcceptedUnshielded(game, new PlayAction(P0, InHand(game, P0, Bounty).InstanceId, P1));
            var session = HotSeatSession.Start(game, openHands: true);

            foreach (var planet in session.Screen.View.Tables[P1].SelectMany(g => g.Cards).ToArray()) session.ClickCard(planet.InstanceId);

            StringAssert.StartsWith($"2 Planets go to {session.Screen.NameOf(P0)}", session.Screen.PaymentOutcome);
        }

        [Test]
        public void ThePaymentOutcome_IsGoneOnceThePaymentIsMade_AndNoRowSaysPaidBefore()
        {
            var session = SessionWhereP1MustPayABounty();
            session.ClickCard(InVault(session, Money3));
            session.ClickCard(OnTable(session, Draco));
            StringAssert.DoesNotContain("Paid", Notifications.LedgerSelected(session.Screen.Ledger.RowOf(P1)), "\"Paid\" appears only after the payment is made.");
            Assert.AreNotEqual(PayerState.Paid, session.Screen.Ledger.RowOf(P1).State);

            session.Confirm();

            Assert.IsNull(session.Screen.PaymentOutcome);
            Assert.AreEqual(PayerState.Paid, session.Screen.LedgersToPlay.Single().RowOf(P1).State);
        }
    }
}
