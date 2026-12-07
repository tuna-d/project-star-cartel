using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    /// <summary>The cheapest covering payment and the Vault-first Auto-Pick payment.</summary>
    public class CheapestPaymentTests
    {
        /// <summary>A card of each definition, numbered from 1 in order.</summary>
        private static Card[] Cards(params CardDefinition[] definitions) =>
            definitions.Select((d, i) => new Card(i + 1, d)).ToArray();

        private static int[] Cheapest(int amount, params CardDefinition[] definitions) =>
            new PaymentChoice(Cards(definitions), amount).Cheapest().Select(c => c.InstanceId).OrderBy(id => id).ToArray();

        [Test]
        public void PaysTheSmallestTotalThatCoversTheDebt_OverFewerCards()
        {
            // Draco + 2 is 6, 3 + 2 is 5.
            CollectionAssert.AreEqual(new[] { 2, 3 }, Cheapest(5, Draco, Money3, Money2));
        }

        [Test]
        public void AtTheSameTotal_KeepsPlanetsOnTheTable()
        {
            CollectionAssert.AreEqual(new[] { 2 }, Cheapest(2, Orion, Money2));
            // 3 + Lyra is 4 as well.
            CollectionAssert.AreEqual(new[] { 2, 3 }, Cheapest(4, Andromeda, Money3, Money1, Lyra));
        }

        [Test]
        public void AtTheSameTotal_PaysWithFewerCards()
        {
            CollectionAssert.AreEqual(new[] { 1 }, Cheapest(5, Money5, Money3, Money2));
        }

        [Test]
        public void WhenTheCardsAreWorthLessThanTheDebt_PaysWithAllOfThem()
        {
            CollectionAssert.AreEqual(new[] { 1, 2, 3 }, Cheapest(10, Money2, Orion, Rogue));
        }

        [Test]
        public void TheCheapestPayment_IsAccepted()
        {
            var payment = new PaymentChoice(Cards(Money1, Lyra, Phoenix, Money3, Draco), 6);

            var cheapest = payment.Cheapest();

            Assert.IsTrue(payment.Accepts(cheapest));
            Assert.AreEqual(6, cheapest.Sum(c => c.Definition.CashValue));
        }

        [Test]
        public void AutoPick_UsesTheVaultEvenWhenAPlanetWouldBeCheaper()
        {
            AssertAutoPick(2, 1, new[] { 1 }, Money5, Orion);
        }

        [Test]
        public void AutoPick_UsesTheSmallestCoveringVaultTotal_ThenTheFewestCards()
        {
            AssertAutoPick(5, 3, new[] { 2, 3 }, OrbitalColony, Money3, Money2);
            AssertAutoPick(5, 3, new[] { 3 }, Money3, Money2, Money5);
        }

        [Test]
        public void AutoPick_UsesTheWholeShortVault_ThenTheSmallestCoveringTableTotal()
        {
            AssertAutoPick(5, 2, new[] { 1, 2, 4, 5 }, Money1, Money1, Draco, Orion, Lyra);
        }

        [Test]
        public void AutoPick_AtTheSameTableTotal_KeepsPlanets_ThenUsesFewerCards()
        {
            AssertAutoPick(5, 1, new[] { 1, 3 }, Money1, Draco, OrbitalColony);
            AssertAutoPick(5, 1, new[] { 1, 4 }, Money1, Orion, Phoenix, Draco);
        }

        [Test]
        public void AutoPick_UsesEverythingWhenShort()
        {
            AssertAutoPick(10, 1, new[] { 1, 2, 3 }, Money2, Orion, SpaceStation);
            AssertAutoPick(10, 0, new int[0]);
        }

        [Test]
        public void AutoPick_WhenTheVaultIsShort_KeepsPlanetsOfCompleteSystems_WhenOthersCover()
        {
            // Vault 1, owes 2: Lyra (1, in a Complete System) would be the cheapest, but Phoenix (2) is outside one.
            AssertAutoPick(2, 1, new[] { 1, 3 }, completeSystemCards: new[] { 2 }, Money1, Lyra, Phoenix);
        }

        [Test]
        public void AutoPick_WhenTheVaultCoversTheDebt_IgnoresCompleteSystems()
        {
            AssertAutoPick(2, 1, new[] { 1 }, completeSystemCards: new[] { 2 }, Money5, Lyra);
        }

        [Test]
        public void AutoPick_WhenPlanetsOutsideCompleteSystemsFallShort_TakesFromACompleteSystem_EvenIfItOverpays()
        {
            // Vault 1, owes 4: Phoenix (2) outside falls short of the 3 left; Draco (4) of a Complete System covers it.
            AssertAutoPick(4, 1, new[] { 1, 2 }, completeSystemCards: new[] { 2 }, Money1, Draco, Phoenix);
            AssertAutoPick(3, 0, new[] { 1 }, completeSystemCards: new[] { 1 }, Draco);
        }

        [Test]
        public void AutoPick_WhenTheTableIsWorthLessThanTheDebt_UsesEverythingEvenFromCompleteSystems()
        {
            AssertAutoPick(10, 1, new[] { 1, 2, 3 }, completeSystemCards: new[] { 2 }, Money2, Lyra, Orion);
        }

        [Test]
        public void AutoPick_ProtectsAddOnsOfCompleteSystemsToo()
        {
            // Vault 1, owes 4: the Space Station (3) is an add-on of a Complete System; Phoenix + Orion (4) is outside.
            AssertAutoPick(4, 1, new[] { 1, 3, 4 }, completeSystemCards: new[] { 2 }, Money1, SpaceStation, Phoenix, Orion);
        }

        private static void AssertAutoPick(int amount, int vaultCount, int[] expected, int[] completeSystemCards, params CardDefinition[] definitions)
        {
            var cards = Cards(definitions);
            var payment = new PaymentChoice(cards, amount, cards.Where(c => completeSystemCards.Contains(c.InstanceId)).ToArray());

            var selected = payment.AutoPick(cards.Take(vaultCount).ToArray());

            CollectionAssert.AreEquivalent(expected, selected.Select(c => c.InstanceId));
            Assert.IsTrue(payment.Accepts(selected));
        }

        private static void AssertAutoPick(int amount, int vaultCount, int[] expected, params CardDefinition[] definitions)
        {
            var cards = Cards(definitions);
            var payment = new PaymentChoice(cards, amount);

            var selected = payment.AutoPick(cards.Take(vaultCount).ToArray());

            CollectionAssert.AreEquivalent(expected, selected.Select(c => c.InstanceId));
            Assert.IsTrue(payment.Accepts(selected));
        }
    }
}
