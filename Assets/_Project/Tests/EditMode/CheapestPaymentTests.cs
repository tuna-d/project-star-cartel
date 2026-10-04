using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    /// <summary>The cheapest payment that covers a debt (<see cref="PaymentChoice.Cheapest"/>), which a Turn Timer that runs out makes.</summary>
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
    }
}
