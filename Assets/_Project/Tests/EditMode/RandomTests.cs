using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;

namespace StarCartel.Tests
{
    public class RandomTests
    {
        [Test]
        public void Pcg32_KnownSeedAndStream_ProducesPinnedSequence()
        {
            // Reference values from the official pcg32-demo (seed 42, stream 54).
            var rng = new Pcg32(42UL, 54UL);
            uint[] expected = { 0xa15c02b7, 0x7b47f409, 0xba1d3330, 0x83d2f293, 0xbfa4784b, 0xcbed606e };
            foreach (var value in expected)
                Assert.AreEqual(value, rng.NextUInt());
        }

        [Test]
        public void Pcg32_SameSeed_ProducesSameSequence()
        {
            var a = new Pcg32(1234);
            var b = new Pcg32(1234);
            for (var i = 0; i < 100; i++)
                Assert.AreEqual(a.NextUInt(), b.NextUInt());
        }

        [Test]
        public void Pcg32_DifferentSeeds_ProduceDifferentSequences()
        {
            var a = new Pcg32(1);
            var b = new Pcg32(2);
            var same = Enumerable.Range(0, 20).Count(_ => a.NextUInt() == b.NextUInt());
            Assert.Less(same, 20);
        }

        [Test]
        public void NextInt_StaysWithinBounds()
        {
            var rng = new Pcg32(7);
            for (var i = 0; i < 1000; i++)
                Assert.That(rng.NextInt(6), Is.InRange(0, 5));
        }

        [Test]
        public void NextInt_NonPositiveBound_Throws()
        {
            var rng = new Pcg32(7);
            Assert.Throws<System.ArgumentOutOfRangeException>(() => rng.NextInt(0));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => rng.NextInt(-3));
        }

        [Test]
        public void Shuffle_SameSeed_IsReproducible()
        {
            var a = Enumerable.Range(0, 106).ToList();
            var b = Enumerable.Range(0, 106).ToList();
            a.Shuffle(new Pcg32(99));
            b.Shuffle(new Pcg32(99));
            CollectionAssert.AreEqual(a, b);
        }

        [Test]
        public void Shuffle_DifferentSeeds_ProduceDifferentOrders()
        {
            var a = Enumerable.Range(0, 106).ToList();
            var b = Enumerable.Range(0, 106).ToList();
            a.Shuffle(new Pcg32(1));
            b.Shuffle(new Pcg32(2));
            CollectionAssert.AreNotEqual(a, b);
        }

        [Test]
        public void Shuffle_KeepsAllElements()
        {
            var list = Enumerable.Range(0, 106).ToList();
            list.Shuffle(new Pcg32(5));
            CollectionAssert.AreEquivalent(Enumerable.Range(0, 106), list);
        }

        [Test]
        public void Shuffle_ActuallyReorders()
        {
            var list = Enumerable.Range(0, 106).ToList();
            list.Shuffle(new Pcg32(5));
            CollectionAssert.AreNotEqual(Enumerable.Range(0, 106), list);
        }
    }
}
