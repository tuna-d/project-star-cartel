using System;
using System.Linq;
using NUnit.Framework;
using StarCartel.EditorTools;
using StarCartel.Presentation;

namespace StarCartel.Tests
{
    /// <summary><see cref="CardIconPainter"/>: every card icon is drawn in thin lines, and no two look the same.</summary>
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
        public void EveryIcon_IsDrawnInLines_WithNoFilledArea()
        {
            // A line is a few pixels wide at this size, so every covered pixel has an uncovered one close by.
            const int reach = 4;
            foreach (var icon in Icons)
            {
                var alpha = CardIconPainter.Paint(icon, Size);
                for (var y = 0; y < Size; y++)
                for (var x = 0; x < Size; x++)
                {
                    if (alpha[y * Size + x] <= 0.5f) continue;
                    var nearEdge = false;
                    for (var dy = -reach; dy <= reach && !nearEdge; dy++)
                    for (var dx = -reach; dx <= reach && !nearEdge; dx++)
                    {
                        int nx = x + dx, ny = y + dy;
                        nearEdge = nx < 0 || ny < 0 || nx >= Size || ny >= Size || alpha[ny * Size + nx] <= 0.5f;
                    }
                    Assert.IsTrue(nearEdge, $"{icon} is filled around ({x}, {y})");
                }
            }
        }

        [Test]
        public void OrbitalColony_IsDrawnLargerThanSpaceStation()
        {
            var station = CardIconPainter.Paint(CardIcon.SpaceStation, Size);
            var colony = CardIconPainter.Paint(CardIcon.OrbitalColony, Size);

            Assert.Greater(CoveredHeight(colony), CoveredHeight(station));
            Assert.Greater(colony.Count(a => a > 0.5f), station.Count(a => a > 0.5f));
        }

        private static int CoveredHeight(float[] alpha)
        {
            var rows = Enumerable.Range(0, Size).Where(y => Enumerable.Range(0, Size).Any(x => alpha[y * Size + x] > 0.5f)).ToList();
            return rows.Max() - rows.Min() + 1;
        }

        [Test]
        public void NoIcon_PaintsNothing()
        {
            Assert.IsTrue(CardIconPainter.Paint(CardIcon.None, Size).All(a => a == 0f));
        }
    }
}
