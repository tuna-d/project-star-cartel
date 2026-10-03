using System;
using System.Linq;
using NUnit.Framework;
using StarCartel.EditorTools;
using StarCartel.Presentation;

namespace StarCartel.Tests
{
    /// <summary><see cref="CardIconPainter"/>: every card icon is drawn, and no two look the same.</summary>
    public class CardIconPainterTests
    {
        private const int Size = 64;

        private static CardIcon[] Icons => Enum.GetValues(typeof(CardIcon)).Cast<CardIcon>().Where(i => i != CardIcon.None).ToArray();

        [Test]
        public void EveryIcon_CoversPartOfItsSquare()
        {
            foreach (var icon in Icons)
            {
                var alpha = CardIconPainter.Paint(icon, Size);
                Assert.AreEqual(Size * Size, alpha.Length, icon.ToString());
                var covered = alpha.Count(a => a > 0.5f) / (float)alpha.Length;
                Assert.That(covered, Is.InRange(0.05f, 0.7f), icon.ToString());
            }
        }

        [Test]
        public void NoTwoIcons_LookAlike()
        {
            var painted = Icons.Select(i => CardIconPainter.Paint(i, Size)).ToArray();

            for (var a = 0; a < painted.Length; a++)
            for (var b = a + 1; b < painted.Length; b++)
            {
                var differing = painted[a].Zip(painted[b], (x, y) => Math.Abs(x - y) > 0.5f).Count(d => d);
                Assert.Greater(differing, Size * Size / 20, $"{Icons[a]} and {Icons[b]}");
            }
        }

        [Test]
        public void NoIcon_PaintsNothing()
        {
            Assert.IsTrue(CardIconPainter.Paint(CardIcon.None, Size).All(a => a == 0f));
        }
    }
}
