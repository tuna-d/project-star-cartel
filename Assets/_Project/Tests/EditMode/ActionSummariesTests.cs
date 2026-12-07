using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    /// <summary>
    /// The one-line summaries of what an action against the viewer did, built from the same events the Move Log uses:
    /// who did it, what it cost or took, which cards changed hands, and which Move Log entry it belongs to.
    /// </summary>
    public class ActionSummariesTests
    {
        private static readonly string[] Names = { "Ada", "Vex", "Nyra" };
        private static int _nextId;

        private static Card C(CardDefinition definition) => new Card(++_nextId, definition);

        /// <summary>Plain "5 Cr" amounts as the game shows them, with the Cut Gem sprite.</summary>
        private static string Tmp(string text) => Crystals.ToTmp(text);

        private static IReadOnlyList<ActionSummary> Of(PlayerId viewer, params GameEvent[] events)
        {
            var payments = new PaymentBreakdown();
            payments.Record(events);
            return ActionSummaries.Of(events, viewer, Names, payments, 0);
        }

        private static ActionSummary Single(PlayerId viewer, params GameEvent[] events) => Of(viewer, events).Single();

        private static GameEvent[] BountyPaidWith(PlayerId creditor, PlayerId payer, params Card[] cards) => new GameEvent[]
        {
            new ActionPlayed(creditor, C(Bounty)),
            new PaymentRequired(payer, creditor, 5),
            new PaymentMade(payer, creditor, cards),
        };

        // --- a payment the viewer made ---

        [Test]
        public void ABountyPaidInMoney_NamesTheChargerTheAmountTheCardAndWhatWasPaid()
        {
            var summary = Single(P1, BountyPaidWith(P0, P1, C(Money3), C(Money2)));

            Assert.AreEqual(Tmp("Ada charged you 5 Cr (Bounty) · you paid 3 Cr and 2 Cr."), summary.Text);
            Assert.AreEqual(P0, summary.Actor);
            CollectionAssert.AreEqual(new[] { Money3, Money2 }, summary.Cards.Select(c => c.Definition));
        }

        [Test]
        public void ABountyPaidShortInPlanets_NamesThePlanets()
        {
            var summary = Single(P1, BountyPaidWith(P0, P1, C(CygnusLyra), C(Lyra)));

            Assert.AreEqual(Tmp("Ada charged you 5 Cr (Bounty) · you gave Cygnus / Lyra and Lyra."), summary.Text);
            CollectionAssert.AreEqual(new[] { CygnusLyra, Lyra }, summary.Cards.Select(c => c.Definition));
        }

        [Test]
        public void ABountyPaidWithPlanetsThatCoverIt_SaysWhatWasGiven_NotThatTheVaultWasEmpty()
        {
            var summary = Single(P1, BountyPaidWith(P0, P1, C(Phoenix), C(Andromeda)));

            Assert.AreEqual(Tmp("Ada charged you 5 Cr (Bounty) · you gave Phoenix and Andromeda."), summary.Text);
        }

        [Test]
        public void APaymentOfMoneyAndPlanets_SaysWhatWasPaidAndWhatWasGiven()
        {
            var summary = Single(P1, BountyPaidWith(P0, P1, C(Money3), C(Lyra), C(Money3)));

            Assert.AreEqual(Tmp("Ada charged you 5 Cr (Bounty) · you paid 3 Cr and 3 Cr and gave Lyra, overpaid by 2 Cr, no change."), summary.Text);
        }

        [Test]
        public void AnOverpayment_SaysNoChangeIsGiven()
        {
            var summary = Single(P1, BountyPaidWith(P0, P1, C(Money5), C(Money1)));

            Assert.AreEqual(Tmp("Ada charged you 5 Cr (Bounty) · you paid 5 Cr and 1 Cr, overpaid by 1 Cr, no change."), summary.Text);
        }

        [Test]
        public void ANothingToPay_SaysThereWasNothingToPayWith_AndShowsNoCards()
        {
            var summary = Single(P1, BountyPaidWith(P0, P1));

            Assert.AreEqual(Tmp("Ada charged you 5 Cr (Bounty) · you had nothing to pay with."), summary.Text);
            CollectionAssert.IsEmpty(summary.Cards);
        }

        [Test]
        public void OnlyRoguePlanets_SaysTheyCannotPay()
        {
            var events = new GameEvent[]
            {
                new ActionPlayed(P0, C(Bounty)),
                new PaymentRequired(P1, P0, 5),
                new PaymentMade(P1, P0, new Card[0], heldOnlyRoguePlanets: true),
            };

            Assert.AreEqual(Tmp("Ada charged you 5 Cr (Bounty) · you only had Rogue Planets, which can't pay."), Single(P1, events).Text);
        }

        [Test]
        public void ATaxLevy_NamesTheStarSystemTax_AndADoubleTax()
        {
            var levy = C(Regional);
            var events = new GameEvent[]
            {
                new TaxLevied(P0, levy, new[] { C(DoubleTax) }, StarSystemId.Draco, 12),
                new PaymentRequired(P1, P0, 12),
                new PaymentMade(P1, P0, new[] { C(Money5), C(Money5), C(Money2) }),
            };

            Assert.AreEqual(Tmp("Ada charged you 12 Cr (Draco Tax + Double Tax) · you paid 5 Cr, 5 Cr and 2 Cr."), Single(P1, events).Text);
        }

        [Test]
        public void APaymentBuiltWithoutItsVaultCards_CountsABankedActionCardAsPaidFromTheVault_NotAsGiven()
        {
            var banked = C(Bounty);
            var planet = C(Draco);
            var payment = new PaymentMade(P1, P0, new[] { banked, planet });

            CollectionAssert.AreEqual(new[] { banked }, payment.VaultCards);
        }

        [Test]
        public void AGalacticGala_NamesTheGala()
        {
            var events = new GameEvent[]
            {
                new ActionPlayed(P0, C(GalacticGala)),
                new PaymentRequired(P1, P0, 2),
                new PaymentMade(P1, P0, new[] { C(Money2) }),
            };

            Assert.AreEqual(Tmp("Ada charged you 2 Cr (Galactic Gala) · you paid 2 Cr."), Single(P1, events).Text);
        }

        [Test]
        public void APaymentOfAnotherPlayer_IsNotAboutTheViewer()
        {
            CollectionAssert.IsEmpty(Of(P2, BountyPaidWith(P0, P1, C(Money5))));
            CollectionAssert.IsEmpty(Of(P0, BountyPaidWith(P0, P1, C(Money5))), "A payment the viewer received is not one they made.");
        }

        // --- Planets moved ---

        [Test]
        public void AStolenPlanet_NamesTheThiefAndThePlanet_AndShowsIt()
        {
            var planet = C(Lyra);

            var summary = Single(P1, new PlanetStolen(P0, P1, planet, StarSystemId.Lyra));

            Assert.AreEqual("Ada stole your Lyra Planet.", summary.Text);
            Assert.AreEqual(P0, summary.Actor);
            CollectionAssert.AreEqual(new[] { planet }, summary.Cards);
        }

        [Test]
        public void APlanetStolenFromAnotherPlayer_IsNotAboutTheViewer()
        {
            CollectionAssert.IsEmpty(Of(P2, new PlanetStolen(P0, P1, C(Lyra), StarSystemId.Lyra)));
        }

        [Test]
        public void ASwap_NamesTheTwoPlanets_AndShowsBoth()
        {
            var given = C(Lyra);
            var taken = C(PhoenixOrion);

            var summary = Single(P1, new PlanetsSwapped(P0, P1, given, StarSystemId.Lyra, taken, StarSystemId.Phoenix));

            Assert.AreEqual("Ada swapped your Phoenix / Orion Dual Planet for their Lyra Planet.", summary.Text);
            Assert.AreEqual(P0, summary.Actor);
            CollectionAssert.AreEqual(new[] { taken, given }, summary.Cards);
        }

        [Test]
        public void ASwapTheViewerStarted_IsNotAboutThem()
        {
            CollectionAssert.IsEmpty(Of(P0, new PlanetsSwapped(P0, P1, C(Lyra), StarSystemId.Lyra, C(Draco), StarSystemId.Draco)));
        }

        [Test]
        public void AnInvadedCompleteSystem_NamesTheSystem_AndShowsItsCardsAndAddOns()
        {
            var cards = new[] { C(Lyra), C(Lyra) };
            var station = C(SpaceStation);

            var summary = Single(P1, new SystemInvaded(P0, P1, new PlanetGroup(StarSystemId.Lyra, cards, station)));

            Assert.AreEqual("Ada invaded your Complete System Lyra.", summary.Text);
            CollectionAssert.AreEqual(cards.Append(station), summary.Cards);
        }

        // --- an action the viewer shielded ---

        [Test]
        public void ACancelledAction_SaysTheViewersShieldsStoppedIt_AndShowsTheShields()
        {
            var shield = C(RaiseShields);
            var bounty = TargetedAction.Demand(P0, P1, C(Bounty), 5);

            var summary = Single(P1, new ActionCancelled(bounty, new[] { shield }));

            Assert.AreEqual("Your shields stopped Ada's Bounty.", summary.Text);
            Assert.AreEqual(P0, summary.Actor);
            CollectionAssert.AreEqual(new[] { shield }, summary.Cards);
        }

        [Test]
        public void ACancelledAction_AgainstAnotherPlayer_IsNotAboutTheViewer()
        {
            var bounty = TargetedAction.Demand(P0, P1, C(Bounty), 5);

            CollectionAssert.IsEmpty(Of(P2, new ActionCancelled(bounty, new[] { C(RaiseShields) })));
            CollectionAssert.IsEmpty(Of(P0, new ActionCancelled(bounty, new[] { C(RaiseShields) })));
        }

        // --- order and Move Log entries ---

        [Test]
        public void EachSummary_PointsAtItsMoveLogEntry_CountingFromTheFirstOfTheEvents()
        {
            var events = new GameEvent[]
            {
                new TurnStarted(P0),
                new PlanetStolen(P0, P1, C(Lyra), StarSystemId.Lyra),
                new CardsDrawn(P0, new[] { C(Money1) }).SeenBy(P1),
                new PlanetStolen(P0, P1, C(Draco), StarSystemId.Draco),
            };

            var summaries = ActionSummaries.Of(events, P1, Names, new PaymentBreakdown(), 40);

            CollectionAssert.AreEqual(new[] { 41, 43 }, summaries.Select(s => s.LogIndex));
            CollectionAssert.AreEqual(new[] { events[1], events[3] }, summaries.Select(s => s.Event));
        }
    }
}
