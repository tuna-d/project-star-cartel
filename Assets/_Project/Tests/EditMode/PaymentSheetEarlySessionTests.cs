using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    /// <summary>
    /// The Payment Sheet opens as soon as a charge is played against the viewer, before the payers ahead of them have paid. GameCore
    /// still asks one payer at a time, so the session holds what the viewer chose on the sheet (a locked payment, a Raise Shields)
    /// and makes it when GameCore asks them. The Turn Timer's payment time runs from when the sheet opens.
    /// </summary>
    public class PaymentSheetEarlySessionTests
    {
        private const SeatKind Human = SeatKind.HumanPlayer;
        private const SeatKind AI = SeatKind.AIPlayer;
        private static readonly PlayerId P3 = new PlayerId(3);
        private static readonly CardDefinition[] Nothing = new CardDefinition[0];
        private const int Minute = 60;
        private const string Note = "time ran out, Auto-Pick paid";

        /// <summary>A text written with "◆" as the screen draws it, with the Cut Gem sprite after each amount.</summary>
        private static string G(string text) => Crystals.ToTmp(text);

        /// <summary>
        /// P0 placed a Draco and played its Regional Tax Levy on its second turn against every other player (3◆ each); every other
        /// player banked <paramref name="vaults"/>[i] and holds <paramref name="hands"/>[i] besides. The session opens on the first
        /// payer being asked, with nothing to play: the charge has been played already.
        /// </summary>
        private static HotSeatSession Charged(SeatKind[] seats, CardDefinition[][] vaults, CardDefinition[][] hands = null,
            bool openHands = true, int turnTimerSeconds = 0) =>
            HotSeatSession.Start(ChargedGame(vaults, hands), openHands: openHands, seats: seats, turnTimerSeconds: turnTimerSeconds);

        private static Game ChargedGame(CardDefinition[][] vaults, CardDefinition[][] hands = null)
        {
            var others = vaults.Select((vault, i) => vault.Concat(hands?[i] ?? Nothing).ToArray());
            var game = GameWhere(new[] { new[] { Draco, Regional } }.Concat(others).ToArray());
            GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, Draco).InstanceId, StarSystemId.Draco));
            GameAssert.Accepted(game, new EndTurn(P0));
            for (var p = 1; p <= vaults.Length; p++)
            {
                var player = new PlayerId(p);
                foreach (var money in vaults[p - 1])
                    GameAssert.Accepted(game, new PlayToVault(player, InHand(game, player, money).InstanceId));
                GameAssert.Accepted(game, new EndTurn(player));
            }
            GameAssert.Accepted(game, new PlayTaxLevy(P0, InHand(game, P0, Regional).InstanceId, StarSystemId.Draco));
            return game;
        }

        /// <summary>
        /// Four players: Player 1 (AI) charges, Player 2 and Player 3 (AI) are asked to pay before Player 4 (the Human Player at the
        /// screen), who holds 5◆, 3◆ and 1◆ in their Vault.
        /// </summary>
        private static HotSeatSession TwoAIPayersAheadOfTheViewer(CardDefinition[] viewerHand = null, int turnTimerSeconds = 0) =>
            Charged(new[] { AI, AI, AI, Human }, new[] { new[] { Money5 }, new[] { Money5 }, new[] { Money5, Money3, Money1 } },
                viewerHand == null ? null : new[] { Nothing, Nothing, viewerHand }, turnTimerSeconds: turnTimerSeconds);

        /// <summary>Lets the AI Players ahead answer, with every event played, until the Human Player is asked or nothing is left to do.</summary>
        private static void UntilTheViewerIsAsked(HotSeatSession session)
        {
            for (var i = 0; i < 60; i++)
            {
                if (session.Screen.EventsToPlay.Count > 0) session.PlaybackFinished();
                else if (session.Screen.WaitingOnAI != null) session.StepAI();
                else return;
            }
            Assert.Fail("The AI Players ahead were expected to answer, so the Human Player is asked.");
        }

        /// <summary>Lets the AI Players ahead answer, until an event <paramref name="match"/>es is about to play; null when none comes.</summary>
        private static T UntilEvent<T>(HotSeatSession session, System.Func<T, bool> match) where T : GameEvent
        {
            for (var i = 0; i < 60; i++)
            {
                var found = session.Screen.EventsToPlay.OfType<T>().FirstOrDefault(match);
                if (found != null) return found;
                if (session.Screen.EventsToPlay.Count > 0) session.PlaybackFinished();
                else if (session.Screen.WaitingOnAI != null) session.StepAI();
                else return null;
            }
            return null;
        }

        private static PaymentMade UntilTheViewerPays(HotSeatSession session) => UntilEvent<PaymentMade>(session, p => p.Payer == P3);

        private static void Pick(HotSeatSession session, params CardDefinition[] cards)
        {
            foreach (var card in cards)
                session.ClickCard(session.Screen.Vault.First(c => c.Definition == card && !session.Screen.ChosenCards.Contains(c.InstanceId)).InstanceId);
        }

        // --- the sheet opens at once ---

        [Test]
        public void WithTwoAIPayersAhead_TheSheetIsOpenAtOnce_AndNoOneIsAskedOfTheViewerYet()
        {
            var session = TwoAIPayersAheadOfTheViewer();

            Assert.AreEqual(P3, session.Screen.Viewer);
            Assert.AreEqual(P1, session.Screen.WaitingOnAI, "GameCore still asks one payer at a time.");
            var sheet = session.Screen.PaymentSheet;
            Assert.IsNotNull(sheet, "The viewer need not wait for the payers ahead.");
            Assert.AreEqual(G("PLAYER 1 CHARGES YOU 3◆"), sheet.Headline);
            Assert.AreEqual(G("0 / 3◆"), sheet.Meter);
            Assert.IsTrue(sheet.Payable.Count > 0, "Every card of the Vault can be picked at once.");
        }

        [Test]
        public void TheSheet_StaysClosed_WhileTheChargeIsStillPlaying_AndOpensOnceItHasPlayed()
        {
            var game = ChargedGame(new[] { new[] { Money5 }, new[] { Money5 }, new[] { Money5, Money3, Money1 } });
            var session = HotSeatSession.Start(game, openHands: true, seats: new[] { AI, AI, AI, Human }, playOpeningEvents: true);
            Assert.Greater(session.Screen.EventsToPlay.Count, 0);
            Assert.IsNull(session.Screen.PaymentSheet, "The events of the charge play first.");

            session.PlaybackFinished();

            Assert.IsNotNull(session.Screen.PaymentSheet);
        }

        [Test]
        public void ThePicks_CanBeMadeBeforeTheViewersTurn_AndTheMeterFollowsThem()
        {
            var session = TwoAIPayersAheadOfTheViewer();

            Pick(session, Money5);

            var sheet = session.Screen.PaymentSheet;
            Assert.AreEqual(G("5 / 3◆"), sheet.Meter);
            Assert.AreEqual(G("overpaid 2◆, no change"), sheet.OverpayNote);
            Assert.IsTrue(sheet.CanPay);
            Assert.IsTrue(sheet.CanUndo);
        }

        [Test]
        public void ThePicks_SurviveEachPaymentOfThePayersAhead_AndAreStillThereWhenTheViewerIsAsked()
        {
            var session = TwoAIPayersAheadOfTheViewer();
            Pick(session, Money3);

            UntilTheViewerIsAsked(session);

            Assert.IsNull(session.Screen.WaitingOnAI);
            Assert.AreEqual(P3, session.Screen.Viewer);
            Assert.AreEqual(G("3 / 3◆"), session.Screen.PaymentSheet.Meter, "What was picked stays picked; Pay is theirs to press.");
            Assert.IsTrue(session.Screen.PaymentSheet.CanPay);
        }

        [Test]
        public void TheOthersLine_FollowsEachPayerAsTheyPay()
        {
            var session = TwoAIPayersAheadOfTheViewer();
            Assert.AreEqual("Player 2 deciding… · Player 3 waiting…", session.Screen.PaymentSheet.OthersLine);

            // Player 2 answers (declines to raise shields), then pays.
            session.StepAI();
            session.PlaybackFinished();
            session.StepAI();
            session.PlaybackFinished();

            Assert.AreEqual(G("Player 2 ✓ paid 5◆ · Player 3 deciding…"), session.Screen.PaymentSheet.OthersLine);

            UntilTheViewerIsAsked(session);
            Assert.AreEqual(G("Player 2 ✓ paid 5◆ · Player 3 ✓ paid 5◆ · you are the last"), session.Screen.PaymentSheet.OthersLine);
        }

        // --- the sheet stays while the payers ahead have their payments played ---

        [Test]
        public void TheSheet_StaysOpenAndUsable_WhileAPayerAheadsPaymentPlays()
        {
            var session = TwoAIPayersAheadOfTheViewer();
            Pick(session, Money3);

            Assert.IsNotNull(UntilEvent<PaymentMade>(session, p => p.Payer == P1), "Player 2's payment is about to play.");

            var sheet = session.Screen.PaymentSheet;
            Assert.IsNotNull(sheet, "The viewer's sheet does not close while the payments ahead play.");
            Assert.AreEqual(G("3 / 3◆"), sheet.Meter, "The picks survive.");
            Assert.IsTrue(sheet.CanPay);
            Assert.IsTrue(sheet.Payable.Count > 0);
            Pick(session, Money1);
            Assert.AreEqual(G("4 / 3◆"), session.Screen.PaymentSheet.Meter, "A card can be picked while the payment plays.");
        }

        [Test]
        public void TheOthersLine_UpdatesWhileEachPaymentPlays()
        {
            var session = TwoAIPayersAheadOfTheViewer();

            UntilEvent<PaymentMade>(session, p => p.Payer == P1);
            Assert.AreEqual(G("Player 2 ✓ paid 5◆ · Player 3 deciding…"), session.Screen.PaymentSheet.OthersLine);
            session.PlaybackFinished();

            UntilEvent<PaymentMade>(session, p => p.Payer == P2);
            Assert.AreEqual(G("Player 2 ✓ paid 5◆ · Player 3 ✓ paid 5◆ · you are the last"), session.Screen.PaymentSheet.OthersLine,
                "The payment ahead of the viewer plays, and the sheet shows it.");
        }

        [Test]
        public void TheSheet_StaysUpWithThePicks_WhileThePaymentRightAheadOfTheViewerPlays_AndIsTheViewersOwnWhenItEnds()
        {
            var session = TwoAIPayersAheadOfTheViewer();
            Pick(session, Money3);
            UntilEvent<PaymentMade>(session, p => p.Payer == P1);
            session.PlaybackFinished();

            UntilEvent<PaymentMade>(session, p => p.Payer == P2);

            Assert.IsNotNull(session.Screen.PaymentSheet);
            Assert.AreEqual(G("3 / 3◆"), session.Screen.PaymentSheet.Meter);
            Assert.IsNotNull(session.Screen.EarlyPayment, "GameCore asks the viewer already, but the payment ahead is still on screen.");

            session.PlaybackFinished();

            Assert.IsNull(session.Screen.EarlyPayment, "Now it is the viewer's turn to pay.");
            Assert.AreEqual(G("3 / 3◆"), session.Screen.PaymentSheet.Meter);
            Assert.IsTrue(session.Screen.PaymentSheet.CanPay);
        }

        [Test]
        public void ALockedPayment_SurvivesThePlaybackOfThePaymentsAhead_AndIsMadeWhenTheViewerIsAsked()
        {
            var session = TwoAIPayersAheadOfTheViewer();
            Pick(session, Money5);
            session.Confirm();

            UntilEvent<PaymentMade>(session, p => p.Payer == P1);
            Assert.IsTrue(session.Screen.PaymentSheet.Locked, "The lock stands while the payment ahead plays.");
            Assert.AreEqual("Ready · waiting for Player 3", session.Screen.PaymentSheet.ReadyLine);
            session.PlaybackFinished();

            var paid = UntilTheViewerPays(session);

            CollectionAssert.AreEqual(new[] { Money5 }, paid.Cards.Select(c => c.Definition));
        }

        [Test]
        public void ThePaymentTime_GoesOnWhileAPaymentAheadPlays_AndRunningOutLocksTheAutoPickPayment()
        {
            var session = TwoAIPayersAheadOfTheViewer(turnTimerSeconds: Minute);
            session.TimePassed(10);

            UntilEvent<PaymentMade>(session, p => p.Payer == P1);
            Assert.AreEqual(Minute / 2 - 10, session.Screen.TurnTimeLeft);
            session.TimePassed(5);
            Assert.AreEqual(Minute / 2 - 15, session.Screen.TurnTimeLeft, "The time counts from when the sheet opened, playback or not.");

            session.TimePassed(Minute);

            Assert.IsTrue(session.Screen.PaymentSheet.Locked);
        }

        [Test]
        public void TheOpenSheet_ClosesAnActionSummary_AsAnyPaymentDoes()
        {
            var session = TwoAIPayersAheadOfTheViewer();

            Assert.IsNotNull(session.Screen.EarlyPayment);
            Assert.IsTrue(session.Screen.ClosesActionSummary, "A summary would stay over the sheet.");
            UntilTheViewerIsAsked(session);
            Assert.IsTrue(session.Screen.ClosesActionSummary, "The viewer's own turn to pay closes it as well.");
        }

        // --- Pay before the viewer's turn locks the payment ---

        [Test]
        public void PayBeforeTheViewersTurn_LocksThePaymentIn_AndTheFooterSaysWhoItWaitsFor()
        {
            var session = TwoAIPayersAheadOfTheViewer();
            Pick(session, Money5);

            session.Confirm();

            var sheet = session.Screen.PaymentSheet;
            Assert.IsNotNull(sheet);
            Assert.IsTrue(sheet.Locked);
            Assert.AreEqual("Ready · waiting for Player 2", sheet.ReadyLine);
            Assert.IsFalse(sheet.CanPay, "Pay is pressed already.");
            Assert.IsTrue(sheet.CanUndo);
            Assert.AreEqual(G("5 / 3◆"), sheet.Meter, "The sheet goes on showing what is locked in.");
            Assert.IsNull(session.Screen.EventsToPlay.OfType<PaymentMade>().FirstOrDefault(p => p.Payer == P3), "Nothing is paid before GameCore asks.");
        }

        [Test]
        public void ALockedPayment_CannotBeChangedByPickingCards()
        {
            var session = TwoAIPayersAheadOfTheViewer();
            Pick(session, Money5);
            session.Confirm();

            Pick(session, Money3);

            Assert.AreEqual(G("5 / 3◆"), session.Screen.PaymentSheet.Meter);
            Assert.AreEqual(0, session.Screen.PaymentSheet.Payable.Count);
        }

        [Test]
        public void TheReadyLine_NamesTheNextPayerWhoIsAsked_AsThePayersAheadAnswer()
        {
            var session = TwoAIPayersAheadOfTheViewer();
            Pick(session, Money5);
            session.Confirm();

            UntilEvent<PaymentMade>(session, p => p.Payer == P1);
            session.PlaybackFinished();
            session.StepAI();
            session.PlaybackFinished();

            Assert.AreEqual("Ready · waiting for Player 3", session.Screen.PaymentSheet.ReadyLine);
        }

        [Test]
        public void TheLockedPayment_IsMadeUnchanged_WhenGameCoreAsksTheViewer()
        {
            var session = TwoAIPayersAheadOfTheViewer();
            Pick(session, Money5, Money1);
            var picked = session.Screen.ChosenCards.ToArray();
            session.Confirm();

            var paid = UntilTheViewerPays(session);

            Assert.IsNotNull(paid, "GameCore asked the viewer and the locked payment was made.");
            CollectionAssert.AreEqual(picked, paid.Cards.Select(c => c.InstanceId), "The same cards, in the order picked.");
            Assert.IsNull(session.Screen.PaymentSheet, "The viewer paid: their sheet is gone.");
        }

        [Test]
        public void TheLockedPayment_ClosesTheLedger_OnceTheLastPayerHasPaid()
        {
            var session = TwoAIPayersAheadOfTheViewer();
            Pick(session, Money5);
            session.Confirm();
            UntilTheViewerPays(session);
            session.PlaybackFinished();

            Assert.IsNull(session.Screen.Ledger);
            Assert.IsNull(session.Screen.PaymentSheet);
            Assert.AreEqual(P0, session.Screen.View.ActivePlayer);
        }

        // --- Undo unlocks ---

        [Test]
        public void UndoBeforeTheViewersTurn_UnlocksThePayment_AndKeepsThePicks()
        {
            var session = TwoAIPayersAheadOfTheViewer();
            Pick(session, Money5);
            session.Confirm();

            session.UnchooseAll();

            var sheet = session.Screen.PaymentSheet;
            Assert.IsFalse(sheet.Locked);
            Assert.IsNull(sheet.ReadyLine);
            Assert.IsTrue(sheet.CanPay);
            Assert.AreEqual(G("5 / 3◆"), sheet.Meter);
            session.UnchooseAll();
            Assert.AreEqual(G("0 / 3◆"), session.Screen.PaymentSheet.Meter, "The next Undo takes the picks back.");
        }

        [Test]
        public void AnUnlockedPayment_IsNotMadeWhenGameCoreAsksTheViewer_ButWaitsOnTheirPay()
        {
            var session = TwoAIPayersAheadOfTheViewer();
            Pick(session, Money5);
            session.Confirm();
            session.UnchooseAll();

            UntilTheViewerIsAsked(session);

            Assert.IsNull(session.Screen.EventsToPlay.OfType<PaymentMade>().FirstOrDefault(p => p.Payer == P3));
            Assert.IsTrue(session.Screen.PaymentSheet.CanPay);
            session.Confirm();
            Assert.IsNotNull(session.Screen.EventsToPlay.OfType<PaymentMade>().FirstOrDefault(p => p.Payer == P3));
        }

        // --- Raise Shields chosen early ---

        [Test]
        public void RaiseShields_IsOfferedFromTheStart_DimmedWhenNotInHand_AndLiveWhenInHand()
        {
            var without = TwoAIPayersAheadOfTheViewer().Screen.PaymentSheet;
            Assert.IsTrue(without.ShowsRaiseShields);
            Assert.IsFalse(without.CanRaiseShields);
            Assert.AreEqual("Not in hand", without.RaiseShieldsReason);

            var with = TwoAIPayersAheadOfTheViewer(new[] { RaiseShields }).Screen.PaymentSheet;
            Assert.IsTrue(with.ShowsRaiseShields);
            Assert.IsTrue(with.CanRaiseShields);
            Assert.IsNull(with.RaiseShieldsReason);
        }

        [Test]
        public void RaiseShieldsChosenEarly_IsHeld_AndPlayedWhenTheViewersTurnToPayComes()
        {
            var session = TwoAIPayersAheadOfTheViewer(new[] { RaiseShields });

            session.RaiseShields();

            var sheet = session.Screen.PaymentSheet;
            Assert.IsTrue(sheet.ShieldsHeld);
            Assert.AreEqual("Ready · waiting for Player 2", sheet.ReadyLine);
            Assert.IsNull(UntilEvent<ShieldsRaised>(session, _ => false) , "Nothing is played before GameCore asks.");
        }

        [Test]
        public void RaiseShieldsChosenEarly_IsPlayedByTheViewer_WhenGameCoreAsksThem()
        {
            var session = TwoAIPayersAheadOfTheViewer(new[] { RaiseShields });
            session.RaiseShields();

            var raised = UntilEvent<ShieldsRaised>(session, e => e.Player == P3);

            Assert.IsNotNull(raised, "The Raise Shields was played when it was the viewer's turn.");
            Assert.AreEqual(RaiseShields, raised.Card.Definition);
            Assert.IsNull(session.Screen.EventsToPlay.OfType<PaymentMade>().FirstOrDefault(p => p.Payer == P3), "The shields took the demand: nothing is paid.");
        }

        [Test]
        public void ARaiseShieldsInHand_CanBeChosenFromTheRaisedHandToo()
        {
            var session = TwoAIPayersAheadOfTheViewer(new[] { RaiseShields });
            Assert.IsTrue(session.Screen.ShieldsPlayableFromHand);

            session.ClickCard(session.Screen.Hand.Single(c => c.Definition == RaiseShields).InstanceId);

            Assert.IsTrue(session.Screen.PaymentSheet.ShieldsHeld);
        }

        [Test]
        public void ARaiseShieldsTakenBackWithUndo_IsNotPlayed()
        {
            var session = TwoAIPayersAheadOfTheViewer(new[] { RaiseShields });
            session.RaiseShields();

            session.UnchooseAll();

            Assert.IsFalse(session.Screen.PaymentSheet.ShieldsHeld);
            UntilTheViewerIsAsked(session);
            Assert.IsNull(session.Screen.EventsToPlay.OfType<ShieldsRaised>().FirstOrDefault());
            Assert.AreEqual(P3, session.Screen.Viewer);
            Assert.IsNotNull(session.Screen.PaymentSheet);
        }

        [Test]
        public void ChoosingRaiseShieldsAfterPay_ReplacesTheLockedPayment()
        {
            var session = TwoAIPayersAheadOfTheViewer(new[] { RaiseShields });
            Pick(session, Money5);
            session.Confirm();

            session.RaiseShields();

            var sheet = session.Screen.PaymentSheet;
            Assert.IsTrue(sheet.ShieldsHeld);
            Assert.IsFalse(sheet.Locked);
        }

        // --- hot-seat ---

        /// <summary>Four Human Players behind Handoff Screens: Player 1 charges, Player 2 holds 5◆ and Player 3 two 3◆, Player 4 5◆.</summary>
        private static HotSeatSession HotSeatWithTwoHumanPayers() =>
            Charged(new[] { Human, Human, Human, Human }, new[] { new[] { Money5 }, new[] { Money3, Money3 }, new[] { Money5 } }, openHands: false);

        [Test]
        public void InHotSeat_EachHumanPayerGetsTheirSheetInTurn_AfterTheirHandoffScreen()
        {
            var session = HotSeatWithTwoHumanPayers();
            Assert.IsTrue(session.Screen.ShowsHandoffScreen);
            Assert.IsNull(session.Screen.PaymentSheet, "Nothing of the sheet shows behind the Handoff Screen.");

            session.ConfirmHandoff();
            var first = session.Screen.PaymentSheet;
            Assert.AreEqual(P1, session.Screen.Viewer);
            Assert.AreEqual(G("5◆ ×1"), first.Stacks.Single().Label);
            Assert.IsNull(session.Screen.EarlyPayment, "It is their turn to pay already.");
            Pick(session, Money5);
            session.Confirm();
            session.PlaybackFinished();

            Assert.IsTrue(session.Screen.ShowsHandoffScreen, "The next payer's Handoff Screen comes before their sheet.");
            Assert.AreEqual(P2, session.Screen.Viewer);
            Assert.IsNull(session.Screen.PaymentSheet);
            session.ConfirmHandoff();
            session.PlaybackFinished();
            var second = session.Screen.PaymentSheet;
            Assert.AreEqual(G("3◆ ×2"), second.Stacks.Single().Label, "Player 3 sees their own Vault, not Player 2's.");
        }

        [Test]
        public void InHotSeat_APayerBehindNeverSeesTheSheetWhileAnotherIsAsked()
        {
            var session = HotSeatWithTwoHumanPayers();
            session.ConfirmHandoff();

            Assert.AreEqual(P1, session.Screen.Viewer);
            CollectionAssert.IsEmpty(session.Screen.PaymentSheet.Payable.Intersect(session.Screen.View.Vaults[P2].Select(c => c.InstanceId)),
                "The other payers' cards are not on this sheet.");
            Assert.IsNull(session.Screen.EarlyPayment);
        }

        [Test]
        public void InHotSeat_AHumanPayerBehindAnAIPayerGetsTheirSheetAfterTheirHandoff_AndTheNextHumanGetsTheirOwnAfterThem()
        {
            // Player 1 (AI) charges, Player 2 (AI) pays first; Player 3 and Player 4, the Human Players, pay after them.
            var session = Charged(new[] { AI, AI, Human, Human }, new[] { new[] { Money5 }, new[] { Money3, Money3 }, new[] { Money5 } }, openHands: false);
            Assert.IsTrue(session.Screen.ShowsHandoffScreen, "Player 3 is the first Human Player to be shown the screen.");
            Assert.AreEqual(P2, session.Screen.Viewer);
            Assert.IsNull(session.Screen.PaymentSheet);

            session.ConfirmHandoff();
            var sheet = session.Screen.PaymentSheet;
            Assert.IsNotNull(sheet, "Their sheet is open while the AI Player ahead is asked.");
            Assert.AreEqual(P1, session.Screen.WaitingOnAI);
            Assert.AreEqual(G("3◆ ×2"), sheet.Stacks.Single().Label);
            Pick(session, Money3);
            session.Confirm();
            Assert.IsTrue(session.Screen.PaymentSheet.Locked);

            for (var i = 0; i < 60 && !session.Screen.ShowsHandoffScreen; i++)
            {
                if (session.Screen.EventsToPlay.Count > 0) session.PlaybackFinished();
                else if (session.Screen.WaitingOnAI != null) session.StepAI();
                else break;
            }

            Assert.IsTrue(session.Screen.ShowsHandoffScreen, "The locked payment was made; the next Human Player's Handoff Screen comes.");
            Assert.AreEqual(P3, session.Screen.Viewer);
            Assert.IsNull(session.Screen.PaymentSheet, "Nothing of the sheet shows behind the Handoff Screen.");
            Assert.AreEqual(PayerState.Paid, session.Screen.Ledger.RowOf(P2).State);
            Assert.AreEqual(3, session.Screen.Ledger.RowOf(P2).Total);
            session.ConfirmHandoff();
            session.PlaybackFinished();
            Assert.AreEqual(G("5◆ ×1"), session.Screen.PaymentSheet.Stacks.Single().Label, "Player 4 sees their own Vault.");
            Assert.IsNull(session.Screen.EarlyPayment, "It is Player 4's turn to pay.");
        }

        // --- the Turn Timer ---

        [Test]
        public void ThePaymentTime_IsHalfTheTurnTimer_FromWhenTheSheetOpens_AndGoesOnWhileOthersPay()
        {
            var session = TwoAIPayersAheadOfTheViewer(turnTimerSeconds: Minute);
            Assert.AreEqual(Minute / 2, session.Screen.TurnTimeLeft);

            session.TimePassed(10);
            Assert.AreEqual(Minute / 2 - 10, session.Screen.TurnTimeLeft);

            UntilTheViewerIsAsked(session);

            Assert.AreEqual(Minute / 2 - 10, session.Screen.TurnTimeLeft, "The payers ahead paying did not give the viewer their time back.");
        }

        [Test]
        public void ThePaymentTime_StopsWhenPayLocksThePayment()
        {
            var session = TwoAIPayersAheadOfTheViewer(turnTimerSeconds: Minute);
            Pick(session, Money5);
            session.TimePassed(5);

            session.Confirm();
            session.TimePassed(Minute);

            Assert.IsNull(session.Screen.TurnTimeLeft);
            Assert.IsTrue(session.Screen.PaymentSheet.Locked);
            var paid = UntilTheViewerPays(session);
            CollectionAssert.AreEqual(new[] { Money5 }, paid.Cards.Select(c => c.Definition));
            session.PlaybackFinished();
            CollectionAssert.IsEmpty(session.Screen.MoveLog.Where(l => l.EndsWith(Note + ".")), "Pay was pressed in time.");
        }

        [Test]
        public void ThePaymentTime_RunsFromTheUnlock_WhenUndoTakesTheLockBack()
        {
            var session = TwoAIPayersAheadOfTheViewer(turnTimerSeconds: Minute);
            session.TimePassed(10);
            Pick(session, Money5);
            session.Confirm();
            session.UnchooseAll();

            Assert.AreEqual(Minute / 2 - 10, session.Screen.TurnTimeLeft, "The time used before the lock is not given back.");
        }

        [Test]
        public void WhenThePaymentTimeRunsOutEarly_TheAutoPickPaymentIsLockedIn_AndMadeWithItsNoteWhenGameCoreAsks()
        {
            var session = TwoAIPayersAheadOfTheViewer(turnTimerSeconds: Minute);
            Pick(session, Money5);

            session.TimePassed(Minute / 2);

            var sheet = session.Screen.PaymentSheet;
            Assert.IsTrue(sheet.Locked);
            Assert.AreEqual(G("3 / 3◆"), sheet.Meter, "Auto-Pick took the cheapest cards that settle it, not the pick.");
            Assert.IsFalse(sheet.CanUndo, "A payment the Turn Timer made cannot be taken back.");
            session.UnchooseAll();
            Assert.IsTrue(session.Screen.PaymentSheet.Locked);

            var paid = UntilTheViewerPays(session);
            CollectionAssert.AreEqual(new[] { Money3 }, paid.Cards.Select(c => c.Definition));
            session.PlaybackFinished();
            Assert.IsTrue(session.Screen.MoveLog.Any(l => l.EndsWith(Note + ".")), "The Move Log says the time ran out.");
        }

        [Test]
        public void WhenThePaymentTimeRunsOutAtTheViewersTurn_TheAutoPickPaymentIsMadeAsToday()
        {
            var session = TwoAIPayersAheadOfTheViewer(turnTimerSeconds: Minute);
            session.TimePassed(Minute / 2 - 5);
            UntilTheViewerIsAsked(session);
            Assert.AreEqual(5, session.Screen.TurnTimeLeft);

            session.TimePassed(5);

            var paid = session.Screen.EventsToPlay.OfType<PaymentMade>().Single(p => p.Payer == P3);
            CollectionAssert.AreEqual(new[] { Money3 }, paid.Cards.Select(c => c.Definition));
            session.PlaybackFinished();
            Assert.IsTrue(session.Screen.MoveLog.Any(l => l.EndsWith(Note + ".")));
        }

        [Test]
        public void WithoutATurnTimer_NoTimeCounts_AndTheSheetShowsNone()
        {
            var session = TwoAIPayersAheadOfTheViewer();

            session.TimePassed(1000);

            Assert.IsNull(session.Screen.TurnTimeLeft);
            Assert.IsFalse(session.Screen.PaymentSheet.Locked);
        }
    }
}
