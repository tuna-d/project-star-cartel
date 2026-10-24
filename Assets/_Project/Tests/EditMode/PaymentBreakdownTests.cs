using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    /// <summary>
    /// What the Payment Ledger shows for a Tax Levy, Bounty or Galactic Gala being paid: per payer what they owed, the cards
    /// they handed over in order, the running total, whether they overpaid and the Planets they gave, stated by
    /// <see cref="PaymentBreakdown"/> from the payment events alone.
    /// </summary>
    public class PaymentBreakdownTests
    {
        private static int _nextId = 2000;

        private static Card C(CardDefinition definition) => new Card(++_nextId, definition);

        private static IReadOnlyList<PaymentLedger> Scenes(params GameEvent[] events) => PaymentBreakdown.Of(events);

        private static GameEvent Levy(PlayerId player, int amount, CardDefinition levy = null, params CardDefinition[] doubles) =>
            new TaxLevied(player, C(levy ?? Universal), doubles.Select(C).ToArray(), StarSystemId.Lyra, amount);

        // Cards and totals

        [Test]
        public void ARow_ListsTheCardsGivenInTheOrderGiven_WithARunningTotal_AndTheTotal()
        {
            var scenes = Scenes(
                Levy(P0, 5),
                new PaymentRequired(P1, P0, 5),
                new PaymentMade(P1, P0, new[] { C(Money3), C(Money1), C(Money2) }));

            var row = scenes.Single().Rows.Single();

            Assert.AreEqual(P1, row.Payer);
            Assert.AreEqual(5, row.Owed);
            CollectionAssert.AreEqual(new[] { 3, 1, 2 }, row.Given.Select(c => c.Definition.CashValue));
            CollectionAssert.AreEqual(new[] { 3, 4, 6 }, row.RunningTotals);
            Assert.AreEqual(6, row.Total);
        }

        [Test]
        public void ARow_ThatPaidExactlyOrLess_HasNoOverpayment()
        {
            var exact = Scenes(Levy(P0, 3), new PaymentRequired(P1, P0, 3), new PaymentMade(P1, P0, new[] { C(Money3) }));
            var short1 = Scenes(Levy(P0, 5), new PaymentRequired(P1, P0, 5), new PaymentMade(P1, P0, new[] { C(Money2) }));

            Assert.AreEqual(0, exact.Single().Rows.Single().Overpaid);
            Assert.AreEqual(0, short1.Single().Rows.Single().Overpaid, "Paying everything one has still owes the rest; nothing is overpaid.");
            Assert.AreEqual(5, short1.Single().Rows.Single().Owed);
        }

        [Test]
        public void ARow_ThatPaidMoreThanOwed_StatesByHowMuch_BecauseNoChangeIsGiven()
        {
            var row = Scenes(Levy(P0, 3), new PaymentRequired(P1, P0, 3), new PaymentMade(P1, P0, new[] { C(Money5) }))
                .Single().Rows.Single();

            Assert.AreEqual(5, row.Total);
            Assert.AreEqual(2, row.Overpaid);
        }

        // Planets

        [Test]
        public void ARow_ThatPaidWithPlanets_StatesThem_InTheOrderGiven()
        {
            var lyra = C(Lyra);
            var draco = C(Draco);
            var row = Scenes(Levy(P0, 5), new PaymentRequired(P1, P0, 5), new PaymentMade(P1, P0, new[] { C(Money1), draco, lyra }))
                .Single().Rows.Single();

            Assert.IsTrue(row.PaidWithPlanets);
            CollectionAssert.AreEqual(new[] { draco, lyra }, row.Planets);
            Assert.AreEqual(1 + 4 + 1, row.Total, "A Planet counts for its Cash Value.");
            Assert.AreEqual(3, row.Given.Count);
        }

        [Test]
        public void ARow_ThatPaidOnlyMoney_HasNoPlanetNote()
        {
            var row = Scenes(Levy(P0, 3), new PaymentRequired(P1, P0, 3), new PaymentMade(P1, P0, new[] { C(Money3) }))
                .Single().Rows.Single();

            Assert.IsFalse(row.PaidWithPlanets);
            Assert.IsEmpty(row.Planets);
        }

        // A payer with nothing to pay

        [Test]
        public void APayerWithNothingToPay_HasARowOwingTheDemandedAmount_AndGivingNothing()
        {
            var row = Scenes(Levy(P0, 6), new PaymentMade(P1, P0, new Card[0])).Single().Rows.Single();

            Assert.AreEqual(P1, row.Payer);
            Assert.AreEqual(6, row.Owed, "No payment was asked for, but the demand is what they owed.");
            Assert.IsEmpty(row.Given);
            Assert.AreEqual(0, row.Total);
            Assert.AreEqual(0, row.Overpaid);
            Assert.IsTrue(row.GaveNothing);
            Assert.IsFalse(row.HeldOnlyRoguePlanets);
        }

        [Test]
        public void APayerHoldingOnlyRoguePlanets_SaysSo()
        {
            var row = Scenes(Levy(P0, 6), new PaymentMade(P1, P0, new Card[0], heldOnlyRoguePlanets: true)).Single().Rows.Single();

            Assert.IsTrue(row.GaveNothing);
            Assert.IsTrue(row.HeldOnlyRoguePlanets);
        }

        [Test]
        public void ABountyOrGalaToAPayerWithNothing_OwesTheFixedAmountOfTheCard()
        {
            var bounty = Scenes(new ActionPlayed(P0, C(Bounty)), new PaymentMade(P1, P0, new Card[0])).Single();
            var gala = Scenes(new ActionPlayed(P0, C(GalacticGala)), new PaymentMade(P1, P0, new Card[0])).Single();

            Assert.AreEqual(CoreInfo.BountyAmount, bounty.Rows.Single().Owed);
            Assert.AreEqual(CoreInfo.GalacticGalaAmount, gala.Rows.Single().Owed);
        }

        // Double Tax and the played card

        [Test]
        public void ATaxLevy_StatesItsCard_ItsChargedPlanetGroup_AndTheAmount()
        {
            var levy = C(Regional);
            var scene = Scenes(
                new TaxLevied(P0, levy, new Card[0], StarSystemId.Draco, 4),
                new PaymentRequired(P1, P0, 4),
                new PaymentMade(P1, P0, new[] { C(Money5) })).Single();

            Assert.AreEqual(PaymentKind.TaxLevy, scene.Kind);
            Assert.AreEqual(P0, scene.Creditor);
            Assert.AreSame(levy, scene.PlayedCard);
            Assert.AreEqual(StarSystemId.Draco, scene.ChargedSystem);
            Assert.AreEqual(4, scene.Amount);
            Assert.IsEmpty(scene.DoubleTaxes);
        }

        [Test]
        public void ADoubleTax_IsListedWithTheLevy_AndOwesTheDoubledAmount()
        {
            var doubles = new[] { C(DoubleTax), C(DoubleTax) };
            var scene = Scenes(
                new TaxLevied(P0, C(Universal), doubles, StarSystemId.Lyra, 8),
                new PaymentRequired(P1, P0, 8),
                new PaymentMade(P1, P0, new[] { C(Money5), C(Money3) })).Single();

            CollectionAssert.AreEqual(doubles, scene.DoubleTaxes);
            Assert.AreEqual(8, scene.Amount);
            Assert.AreEqual(2, scene.ChargedTax, "The Planet Group's node is marked with its own Tax, before the doubling.");
            Assert.AreEqual(8, scene.Rows.Single().Owed);
            Assert.AreEqual(0, scene.Rows.Single().Overpaid);
        }

        [Test]
        public void ABountyAndAGala_StateTheirKindAndCard_WithNoChargedPlanetGroup()
        {
            var bountyCard = C(Bounty);
            var bounty = Scenes(new ActionPlayed(P0, bountyCard), new PaymentRequired(P1, P0, 5), new PaymentMade(P1, P0, new[] { C(Money5) })).Single();
            var gala = Scenes(new ActionPlayed(P0, C(GalacticGala)), new PaymentRequired(P1, P0, 2), new PaymentMade(P1, P0, new[] { C(Money2) })).Single();

            Assert.AreEqual(PaymentKind.Bounty, bounty.Kind);
            Assert.AreSame(bountyCard, bounty.PlayedCard);
            Assert.IsNull(bounty.ChargedSystem);
            Assert.AreEqual(5, bounty.Amount);
            Assert.AreEqual(PaymentKind.GalacticGala, gala.Kind);
            Assert.AreEqual(2, gala.Amount);
        }

        // Several payers

        [Test]
        public void AGala_HasOneRowPerPayer_InTheOrderTheyAnswered_AndAPayerWhoRaisedShieldsPaysNothing()
        {
            var gala = C(GalacticGala);
            var scene = Scenes(
                new ActionPlayed(P0, gala),
                new PaymentRequired(P1, P0, 2),
                new PaymentMade(P1, P0, new[] { C(Money2) }),
                new ShieldsRaised(P2, C(RaiseShields), TargetedAction.Demand(P0, P2, gala, 2)),
                new ActionCancelled(TargetedAction.Demand(P0, P2, gala, 2), new Card[0]),
                new PaymentRequired(new PlayerId(3), P0, 2),
                new PaymentMade(new PlayerId(3), P0, new[] { C(Money3) })).Single();

            CollectionAssert.AreEqual(new[] { P1, P2, new PlayerId(3) }, scene.Rows.Select(r => r.Payer));
            CollectionAssert.AreEqual(new[] { PayerState.Paid, PayerState.Shielded, PayerState.Paid }, scene.Rows.Select(r => r.State));
            CollectionAssert.AreEqual(new[] { 0, 0, 1 }, scene.Rows.Select(r => r.Overpaid));
            Assert.IsEmpty(scene.Rows[1].Given);
            Assert.IsFalse(scene.Rows[1].GaveNothing, "Raising shields is not having nothing to pay with.");
        }

        [Test]
        public void ADemandWhoseEveryTargetRaisedShields_HasNoScene()
        {
            var bounty = C(Bounty);
            Assert.IsEmpty(Scenes(new ActionPlayed(P0, bounty),
                new ShieldsRaised(P1, C(RaiseShields), TargetedAction.Demand(P0, P1, bounty, 5)),
                new ActionCancelled(TargetedAction.Demand(P0, P1, bounty, 5), new Card[0])));
        }

        [Test]
        public void TwoDemandsInOneBatch_ArePlayedAsTwoScenes_EachWithItsOwnRows()
        {
            var scenes = Scenes(
                new ActionPlayed(P0, C(Bounty)),
                new PaymentRequired(P1, P0, 5),
                new PaymentMade(P1, P0, new[] { C(Money5) }),
                Levy(P2, 3),
                new PaymentRequired(P1, P2, 3),
                new PaymentMade(P1, P2, new[] { C(Money3) }));

            CollectionAssert.AreEqual(new[] { PaymentKind.Bounty, PaymentKind.TaxLevy }, scenes.Select(s => s.Kind));
            CollectionAssert.AreEqual(new[] { P0, P2 }, scenes.Select(s => s.Creditor));
            Assert.IsTrue(scenes.All(s => s.Rows.Count == 1));
        }

        [Test]
        public void EventsThatPayNothingOrAreNotPayments_MakeNoScene()
        {
            Assert.IsEmpty(Scenes(new ActionPlayed(P0, C(SystemInvasion)), new CardsDrawn(P0, new[] { C(Money1) })));
        }

        // Timing and Reduce Motion

        private static PaymentLedger ScenePaidBy(int payers, PlayerId creditor)
        {
            var events = new List<GameEvent> { new ActionPlayed(creditor, C(GalacticGala)) };
            for (var i = 0; i < payers; i++) events.Add(new PaymentMade(new PlayerId(i + 1), creditor, new[] { C(Money2) }));
            return PaymentBreakdown.Of(events).Single();
        }

        private static FeedbackContext Context(bool reduceMotion = false, params PlayerId[] aiPlayers) =>
            new FeedbackContext(P0, reduceMotion, AISpeed.Normal, aiPlayers);

        [Test]
        public void ThePanelHoldsLongerForMorePayers()
        {
            var one = LedgerTiming.HoldSeconds(ScenePaidBy(1, P0), Context(), 1.2f);
            var three = LedgerTiming.HoldSeconds(ScenePaidBy(3, P0), Context(), 1.2f);

            Assert.Greater(one, 0f);
            Assert.Greater(three, one);
        }

        [Test]
        public void TheHoldOfAnAIPlayersPayment_FollowsTheAISpeed()
        {
            var scene = ScenePaidBy(1, P1);
            var context = Context(false, P1);

            var slow = LedgerTiming.HoldSeconds(scene, context, 2f);
            var normal = LedgerTiming.HoldSeconds(scene, context, 1.2f);
            var fast = LedgerTiming.HoldSeconds(scene, context, 0.5f);

            Assert.Less(fast, normal);
            Assert.Less(normal, slow);
            Assert.AreEqual(LedgerTiming.BaseHold, normal, 1e-4f);
        }

        [Test]
        public void TheHoldOfAnAIPlayerPaying_AlsoFollowsTheAISpeed()
        {
            var scene = ScenePaidBy(1, P0);

            Assert.Less(LedgerTiming.HoldSeconds(scene, Context(false, new PlayerId(1)), 0.5f),
                LedgerTiming.HoldSeconds(scene, Context(false, new PlayerId(1)), 1.2f));
        }

        [Test]
        public void ThePaymentOfHumanPlayers_IsHeldTheSameAtEveryAISpeed()
        {
            var scene = ScenePaidBy(2, P0);

            Assert.AreEqual(LedgerTiming.HoldSeconds(scene, Context(), 2f), LedgerTiming.HoldSeconds(scene, Context(), 0.5f));
        }

        [Test]
        public void ReduceMotion_DropsTheTrailsAndBursts()
        {
            Assert.IsTrue(LedgerTiming.ShowsTrailsAndBursts(Context(false)));
            Assert.IsFalse(LedgerTiming.ShowsTrailsAndBursts(Context(true)));
        }

        // Across batches

        [Test]
        public void ADecisionPaidInALaterBatch_StillKnowsWhatWasOwedAndWhatWasPlayed()
        {
            var breakdown = new PaymentBreakdown();
            var levy = C(Universal);
            breakdown.Record(new GameEvent[] { new TaxLevied(P0, levy, new Card[0], StarSystemId.Lyra, 3), new PaymentRequired(P1, P0, 3) });
            var paid = new PaymentMade(P1, P0, new[] { C(Money5) });
            breakdown.Record(new GameEvent[] { paid });

            var scene = breakdown.LedgersOf(new GameEvent[] { paid }).Single();

            Assert.AreSame(levy, scene.PlayedCard);
            Assert.AreEqual(3, scene.Rows.Single().Owed);
            Assert.AreEqual(2, scene.Rows.Single().Overpaid);
        }

        [Test]
        public void APaymentWithNoKnownDemand_StillShowsWhatWasGiven_WithNoPlayedCard_AndNoOverpayment()
        {
            var scene = Scenes(new PaymentMade(P1, P0, new[] { C(Money5) })).Single();

            Assert.IsNull(scene.PlayedCard);
            Assert.IsNull(scene.Rows.Single().Owed, "What was owed is not known, so no figure is stated.");
            Assert.AreEqual(5, scene.Rows.Single().Total);
            Assert.AreEqual(0, scene.Rows.Single().Overpaid);
        }

        // One panel per demand

        private static PendingDecision ShieldsAsked(PlayerId creditor, PlayerId target, Card card) =>
            new ShieldDecision(TargetedAction.Demand(creditor, target, card, 2), new Card[0]);

        private static GameEvent[] FirstPayerOfAGala(Card gala) =>
            new GameEvent[] { new ActionPlayed(P0, gala), new PaymentRequired(P1, P0, 2), new PaymentMade(P1, P0, new[] { C(Money3) }) };

        [Test]
        public void APayerOfALaterBatch_JoinsTheSceneOfTheSameDemand_WithTheRowsBeforeItAlreadyThere()
        {
            var breakdown = new PaymentBreakdown();
            var gala = C(GalacticGala);
            var first = FirstPayerOfAGala(gala);
            breakdown.Record(first, ShieldsAsked(P0, P2, gala));
            var firstScene = breakdown.LedgersOf(first).Single();

            var second = new GameEvent[] { new PaymentRequired(P2, P0, 2), new PaymentMade(P2, P0, new[] { C(Money2) }) };
            breakdown.Record(second);
            var secondScene = breakdown.LedgersOf(second).Single();

            Assert.AreEqual(firstScene.DemandId, secondScene.DemandId);
            Assert.AreSame(gala, secondScene.PlayedCard);
            CollectionAssert.AreEqual(new[] { P1, P2 }, secondScene.Rows.Select(r => r.Payer));
            Assert.AreEqual(1, secondScene.FirstNewRow, "P1 had paid before.");
            Assert.AreEqual(0, firstScene.FirstNewRow);
        }

        [Test]
        public void ASceneContinues_WhileAnotherPayerOfTheDemandIsStillToBeAskedOrToPay()
        {
            var breakdown = new PaymentBreakdown();
            var gala = C(GalacticGala);
            var first = FirstPayerOfAGala(gala);
            breakdown.Record(first, ShieldsAsked(P0, P2, gala));
            var id = breakdown.LedgersOf(first).Single().DemandId;
            Assert.IsTrue(breakdown.LedgersOf(first).Single().IsOpen, "The next payer is asked about shields.");
            Assert.AreEqual(id, breakdown.OpenDemand);

            breakdown.Record(new GameEvent[] { new PaymentRequired(P2, P0, 2) }, new PaymentDecision(P2, P0, 2));
            Assert.AreEqual(id, breakdown.OpenDemand, "P2 is deciding what to pay.");

            var third = new GameEvent[] { new PaymentMade(P2, P0, new[] { C(Money2) }) };
            breakdown.Record(third);
            Assert.IsFalse(breakdown.LedgersOf(third).Single().IsOpen, "P2 was the last payer.");
            Assert.IsNull(breakdown.OpenDemand);
        }

        [Test]
        public void ADemandEndsWithoutAnotherRow_WhenTheNextPayerRaisesShields()
        {
            var breakdown = new PaymentBreakdown();
            var gala = C(GalacticGala);
            breakdown.Record(FirstPayerOfAGala(gala), ShieldsAsked(P0, P2, gala));

            var shielded = new GameEvent[] { new ShieldsRaised(P2, C(Universal), TargetedAction.Demand(P0, P2, gala, 2)) };
            breakdown.Record(shielded);

            Assert.IsNull(breakdown.OpenDemand, "Nothing is left of the demand to pay.");
            Assert.IsEmpty(breakdown.LedgersOf(shielded), "Nothing was paid in these events, so no ledger plays them.");
        }

        [Test]
        public void TwoDemandsInARow_AreTwoScenes_WithTheirOwnIds()
        {
            var breakdown = new PaymentBreakdown();
            var events = new GameEvent[]
            {
                new ActionPlayed(P0, C(Bounty)), new PaymentRequired(P1, P0, 5), new PaymentMade(P1, P0, new[] { C(Money5) }),
                new ActionPlayed(P0, C(GalacticGala)), new PaymentRequired(P1, P0, 2), new PaymentMade(P1, P0, new[] { C(Money2) }),
            };
            breakdown.Record(events);

            var scenes = breakdown.LedgersOf(events);

            Assert.AreEqual(2, scenes.Count);
            Assert.AreNotEqual(scenes[0].DemandId, scenes[1].DemandId);
        }
    }
}
