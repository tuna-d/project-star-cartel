using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    /// <summary>
    /// When a payment or a discard leaves its player no real choice (<see cref="PaymentChoice.IsForced"/>,
    /// <see cref="DiscardChoice.IsForced"/>): an AI Player's answer then needs no pause.
    /// </summary>
    public class SingleOptionChoiceTests
    {
        private static Card[] Cards(params CardDefinition[] definitions) =>
            definitions.Select((d, i) => new Card(i + 1, d)).ToArray();

        [Test]
        public void APaymentOfEverythingThePayerHas_IsForced()
        {
            Assert.IsTrue(new PaymentChoice(Cards(Money2, Money1), 10).IsForced, "worth less than the debt");
            Assert.IsTrue(new PaymentChoice(Cards(Money2, Money3), 5).IsForced, "worth exactly the debt");
        }

        [Test]
        public void APaymentWithASingleCardThatCoversIt_IsForced()
        {
            Assert.IsTrue(new PaymentChoice(Cards(Money5), 3).IsForced);
        }

        [Test]
        public void APaymentWithSeveralWaysToCoverIt_IsNotForced()
        {
            Assert.IsFalse(new PaymentChoice(Cards(Money5, Money3, Money2), 4).IsForced);
            Assert.IsFalse(new PaymentChoice(Cards(Money1, Money1, Money1), 1).IsForced, "any one of three alike cards would do");
        }

        [Test]
        public void ACardWorthNothing_IsNotAChoice()
        {
            Assert.IsTrue(new PaymentChoice(Cards(Money5, Rogue), 3).IsForced);
        }

        [Test]
        public void ADiscardOfTheWholeHand_IsForced()
        {
            Assert.IsTrue(new DiscardChoice(Cards(Money1, Money2), 2).IsForced);
        }

        [Test]
        public void ADiscardOfSomeOfTheHand_IsNotForced()
        {
            Assert.IsFalse(new DiscardChoice(Cards(Money1, Money2, Money3), 1).IsForced);
        }
    }
}
