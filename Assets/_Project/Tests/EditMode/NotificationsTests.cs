using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    /// <summary>The English line the notification strip shows for each event.</summary>
    public class NotificationsTests
    {
        private static readonly string[] Names = { "Ada", "Grace", "Linus" };
        private static int _nextId;

        private static Card C(CardDefinition definition) => new Card(++_nextId, definition);

        private static string Describe(GameEvent e) => Notifications.Describe(e, Names);

        [Test]
        public void TheDeal_CountsTheCards_EvenWhenTheyAreHidden()
        {
            Assert.AreEqual("Ada was dealt 5 cards.", Describe(new CardsDealt(P0, new[] { C(Money1), C(Money1), C(Money1), C(Money1), C(Money1) })));
            Assert.AreEqual("Grace was dealt 5 cards.", Describe(new CardsDealt(P1, new[] { C(Money1), C(Money1), C(Money1), C(Money1), C(Money1) }).SeenBy(P0)));
        }

        [Test]
        public void Draws_CountTheCards()
        {
            Assert.AreEqual("Grace drew 2 cards.", Describe(new CardsDrawn(P1, new[] { C(Money1), C(Money2) }).SeenBy(P0)));
            Assert.AreEqual("Ada drew 1 card.", Describe(new CardsDrawn(P0, new[] { C(Money1) })));
        }

        [Test]
        public void TurnChanges_NameThePlayer()
        {
            Assert.AreEqual("Ada ended their turn.", Describe(new TurnEnded(P0)));
            Assert.AreEqual("Grace's turn.", Describe(new TurnStarted(P1)));
        }

        [Test]
        public void PlaysToTheVault_NameTheCardAndItsCashValue()
        {
            Assert.AreEqual("Ada put 3<sprite=\"CutGem\" name=\"cut-gem\" tint=1> in their Vault.", Describe(new CardPlayedToVault(P0, C(Money3))));
            Assert.AreEqual("Ada put Bounty in their Vault as 3<sprite=\"CutGem\" name=\"cut-gem\" tint=1>.", Describe(new CardPlayedToVault(P0, C(Bounty))));
        }

        [Test]
        public void PlanetPlacements_NameThePlanetAndTheStarSystem()
        {
            Assert.AreEqual("Ada placed a Draco Planet in Draco.", Describe(new PlanetPlaced(P0, C(Draco), StarSystemId.Draco)));
            Assert.AreEqual("Ada placed a Phoenix / Orion Dual Planet in Orion.", Describe(new PlanetPlaced(P0, C(PhoenixOrion), StarSystemId.Orion)));
            Assert.AreEqual("Ada placed a Rogue Planet in Lyra.", Describe(new PlanetPlaced(P0, C(Rogue), StarSystemId.Lyra)));
            Assert.AreEqual("Ada placed a Rogue Planet unassigned.", Describe(new PlanetPlaced(P0, C(Rogue), null)));
        }

        [Test]
        public void AReceivedDualPlanet_NamesTheStarSystemItJoined()
        {
            Assert.AreEqual("Ada's new Phoenix / Orion Dual Planet joined Orion.",
                Describe(new DualPlanetJoined(P0, C(PhoenixOrion), StarSystemId.Orion)));
        }

        [Test]
        public void PlanetMoves_NameBothStarSystems_OrUnassigned()
        {
            Assert.AreEqual("Ada moved a Phoenix / Orion Dual Planet from Phoenix to Orion.",
                Describe(new PlanetMoved(P0, C(PhoenixOrion), StarSystemId.Phoenix, StarSystemId.Orion)));
            Assert.AreEqual("Ada moved a Rogue Planet from Draco to unassigned.",
                Describe(new PlanetMoved(P0, C(Rogue), StarSystemId.Draco, null)));
            Assert.AreEqual("Ada moved a Rogue Planet from unassigned to Draco.",
                Describe(new PlanetMoved(P0, C(Rogue), null, StarSystemId.Draco)));
        }

        [Test]
        public void RoguePlanetAssignedOrUnassigned_NameTheStarSystem()
        {
            Assert.AreEqual("Ada's Unassigned Rogue Planet joined Orion.",
                Describe(new RoguePlanetAssigned(P0, StarSystemId.Orion, C(Rogue))));
            Assert.AreEqual("Ada's Rogue Planet in Draco is unassigned again.",
                Describe(new RoguePlanetsUnassigned(P0, StarSystemId.Draco, new[] { C(Rogue) })));
            Assert.AreEqual("Ada's 2 Rogue Planets in Draco are unassigned again.",
                Describe(new RoguePlanetsUnassigned(P0, StarSystemId.Draco, new[] { C(Rogue), C(Rogue) })));
        }

        [Test]
        public void Discards_ListTheCards()
        {
            Assert.AreEqual("Ada discarded Bounty.", Describe(new CardsDiscarded(P0, new[] { C(Bounty) })));
            Assert.AreEqual("Ada discarded Bounty and 3<sprite=\"CutGem\" name=\"cut-gem\" tint=1>.", Describe(new CardsDiscarded(P0, new[] { C(Bounty), C(Money3) })));
            Assert.AreEqual("Ada discarded Warp Jump, a Lyra Planet and 1<sprite=\"CutGem\" name=\"cut-gem\" tint=1>.",
                Describe(new CardsDiscarded(P0, new[] { C(WarpJump), C(Lyra), C(Money1) })));
            Assert.AreEqual("Ada must discard 2 cards.", Describe(new DiscardRequired(P0, 2)));
        }

        [Test]
        public void ActionsAndTaxLevies_NameTheCardAndTheAmount()
        {
            Assert.AreEqual("Ada played Warp Jump.", Describe(new ActionPlayed(P0, C(WarpJump))));
            Assert.AreEqual("Ada levied 8<sprite=\"CutGem\" name=\"cut-gem\" tint=1> of Draco Tax with Regional Tax Levy.",
                Describe(new TaxLevied(P0, C(Regional), new Card[0], StarSystemId.Draco, 8)));
            Assert.AreEqual("Ada levied 16<sprite=\"CutGem\" name=\"cut-gem\" tint=1> of Draco Tax with Universal Tax Levy and 1 Double Tax.",
                Describe(new TaxLevied(P0, C(Universal), new[] { C(DoubleTax) }, StarSystemId.Draco, 16)));
            Assert.AreEqual("Ada levied 32<sprite=\"CutGem\" name=\"cut-gem\" tint=1> of Draco Tax with Universal Tax Levy and 2 Double Taxes.",
                Describe(new TaxLevied(P0, C(Universal), new[] { C(DoubleTax), C(DoubleTax) }, StarSystemId.Draco, 32)));
        }

        [Test]
        public void Payments_NameBothPlayersAndTheTotal()
        {
            Assert.AreEqual("Grace owes Ada 5<sprite=\"CutGem\" name=\"cut-gem\" tint=1>.", Describe(new PaymentRequired(P1, P0, 5)));
            Assert.AreEqual("Grace paid Ada 5<sprite=\"CutGem\" name=\"cut-gem\" tint=1> with 3<sprite=\"CutGem\" name=\"cut-gem\" tint=1> and a Phoenix Planet.",
                Describe(new PaymentMade(P1, P0, new[] { C(Money3), C(Phoenix) })));
            Assert.AreEqual("Grace had nothing to pay Ada with.", Describe(new PaymentMade(P1, P0, new Card[0])));
        }

        [Test]
        public void APaymentOfNothing_ByAPlayerHoldingOnlyRoguePlanets_SaysWhy()
        {
            Assert.AreEqual("Grace had nothing to pay Ada with: Rogue Planets can't be used to pay.",
                Describe(new PaymentMade(P1, P0, new Card[0], heldOnlyRoguePlanets: true)));
        }

        [Test]
        public void ShieldChains_TellWhoIsRaisingShieldsAgainstWhat()
        {
            var bounty = TargetedAction.Demand(P0, P1, C(Bounty), 5);

            Assert.AreEqual("Grace may raise shields against Ada's Bounty.", Describe(new ShieldDecisionRequired(P1, bounty)));
            Assert.AreEqual("Grace raised shields against Ada's Bounty.", Describe(new ShieldsRaised(P1, C(RaiseShields), bounty)));
            Assert.AreEqual("Ada may raise shields to restore their Bounty.", Describe(new ShieldDecisionRequired(P0, bounty)));
            Assert.AreEqual("Ada raised shields to restore their Bounty.", Describe(new ShieldsRaised(P0, C(RaiseShields), bounty)));
            Assert.AreEqual("Ada's Bounty against Grace goes through.", Describe(new ActionAccepted(bounty, new Card[0])));
            Assert.AreEqual("Ada's Bounty against Grace was cancelled.", Describe(new ActionCancelled(bounty, new[] { C(RaiseShields) })));
        }

        [Test]
        public void PlanetThefts_NameThePlanetAndBothPlayers()
        {
            Assert.AreEqual("Ada stole a Lyra Planet from Grace's Lyra.",
                Describe(new PlanetStolen(P0, P1, C(Lyra), StarSystemId.Lyra)));
            Assert.AreEqual("Ada swapped their Lyra Planet for Linus's Draco Planet.",
                Describe(new PlanetsSwapped(P0, P2, C(Lyra), StarSystemId.Lyra, C(Draco), StarSystemId.Draco)));
            Assert.AreEqual("Ada invaded Grace's Complete System Lyra.",
                Describe(new SystemInvaded(P0, P1, new PlanetGroup(StarSystemId.Lyra, new[] { C(Lyra), C(Lyra) }))));
        }

        [Test]
        public void AddOns_NameTheStarSystem()
        {
            Assert.AreEqual("Ada placed Space Station on Draco.", Describe(new AddOnPlaced(P0, C(SpaceStation), StarSystemId.Draco)));
            Assert.AreEqual("Ada's Space Station and Orbital Colony on Draco moved to their Vault.",
                Describe(new AddOnsMovedToVault(P0, StarSystemId.Draco, new[] { C(SpaceStation), C(OrbitalColony) })));
        }

        [Test]
        public void TheReshuffleAndTheWin_AreAnnounced()
        {
            Assert.AreEqual("The discard pile was shuffled into a new draw pile of 12 cards.", Describe(new DrawPileReshuffled(12)));
            Assert.AreEqual("Linus wins!", Describe(new GameEnded(new GameOutcome(new[] { P2 }, GameEnding.ThreeCompleteSystems))));
        }

        [Test]
        public void ADeckExhaustion_SaysTheCardsRanOut_AndNamesEveryWinnerOfATie()
        {
            Assert.AreEqual("The cards ran out. Grace wins!", Describe(new GameEnded(new GameOutcome(new[] { P1 }, GameEnding.DeckExhaustion))));
            Assert.AreEqual("The cards ran out. Ada and Linus tie!", Describe(new GameEnded(new GameOutcome(new[] { P0, P2 }, GameEnding.DeckExhaustion))));
            Assert.AreEqual("The cards ran out. Ada, Grace and Linus tie!",
                Describe(new GameEnded(new GameOutcome(new[] { P0, P1, P2 }, GameEnding.DeckExhaustion))));
        }

        // Payment panel text

        private static PaymentRow RowOf(int? owedBy, params Card[] given)
        {
            var events = new System.Collections.Generic.List<GameEvent>();
            if (owedBy != null)
            {
                events.Add(new TaxLevied(P0, C(Universal), new Card[0], StarSystemId.Lyra, owedBy.Value));
                events.Add(new PaymentRequired(P1, P0, owedBy.Value));
            }
            events.Add(new PaymentMade(P1, P0, given));
            return PaymentBreakdown.Of(events).Single().Rows.Single();
        }

        [Test]
        public void ThePaymentPanel_SaysWhatWasOwed_OnlyWhenItIsKnown()
        {
            Assert.AreEqual("owes " + Crystals.Format(5), Notifications.PaymentOwes(RowOf(5, C(Money5))));
            Assert.IsNull(Notifications.PaymentOwes(RowOf(null, C(Money5))));
        }

        [Test]
        public void ThePaymentPanelNotes_NameOverpaymentPlanetsAndNothingToPayWith()
        {
            StringAssert.Contains("Overpaid by " + Crystals.Format(2), Notifications.PaymentNotes(RowOf(3, C(Money5))));
            StringAssert.Contains("Paid with a Planet", Notifications.PaymentNotes(RowOf(3, C(Money5), C(Draco))));
            Assert.AreEqual("Nothing to pay with", Notifications.PaymentNotes(RowOf(3)));
        }
    }
}
