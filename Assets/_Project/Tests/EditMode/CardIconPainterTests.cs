using System;
using System.Linq;
using NUnit.Framework;
using StarCartel.EditorTools;
using StarCartel.Presentation;

namespace StarCartel.Tests
{
    /// <summary><see cref="CardIconPainter"/>: distinct card symbols, with filled emblems on the full-colour cards.</summary>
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
        public void LineIcons_AreDrawnInLines_WithNoFilledArea()
        {
            // A line is a few pixels wide at this size, so every covered pixel has an uncovered one close by.
            const int reach = 4;
            foreach (var icon in Icons)
            {
                if (icon == CardIcon.RaiseShields || icon == CardIcon.SystemInvasion) continue;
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
        public void RaiseShields_HasAFilledInset_ASeparateOutline_AndNoEnergyArcs()
        {
            var alpha = CardIconPainter.Paint(CardIcon.RaiseShields, 100);
            Assert.Greater(At(alpha, 50, 50), 0.9f, "Filled inset");
            Assert.Less(At(alpha, 24, 40), 0.1f, "Gap between shields");
            Assert.Greater(At(alpha, 18, 40), 0.9f, "Outer shield");
            Assert.Less(At(alpha, 10, 25), 0.1f, "No energy arcs");
        }

        private static float At(float[] alpha, int x, int y) => alpha[(99 - y) * 100 + x];

        [Test]
        public void FacetedCrystal_HasTheM3OutlineGirdleAndCrown_AndAnEmptyLowerPart()
        {
            var alpha = CardIconPainter.Paint(CardIcon.FacetedCrystal, 140);
            float AtCrystal(int x, int y) => alpha[(139 - y) * 140 + x + 15];
            Assert.Greater(AtCrystal(55, 8), 0.9f, "Top point");
            Assert.Greater(AtCrystal(102, 52), 0.9f, "Right point");
            Assert.Greater(AtCrystal(55, 132), 0.9f, "Bottom point");
            Assert.Greater(AtCrystal(8, 52), 0.9f, "Left point");
            Assert.Greater(AtCrystal(55, 52), 0.9f, "Girdle");
            Assert.Greater(AtCrystal(44, 30), 0.9f, "Left crown facet");
            Assert.Greater(AtCrystal(66, 30), 0.9f, "Right crown facet");
            Assert.Less(AtCrystal(55, 98), 0.1f, "Clear space for the value");
            Assert.Less(AtCrystal(55, 30), 0.1f, "Unfilled crown");
        }

        [Test]
        public void SystemInvasion_HasThreeFilledShips_APlanetOutline_AndAFilledCrater()
        {
            var alpha = CardIconPainter.Paint(CardIcon.SystemInvasion, 100);
            Assert.Greater(At(alpha, 36, 36), 0.9f, "Lead ship");
            Assert.Greater(At(alpha, 27, 58), 0.9f, "Lower wing");
            Assert.Greater(At(alpha, 58, 27), 0.9f, "Upper wing");
            Assert.Greater(At(alpha, 86, 66), 0.9f, "Planet outline");
            Assert.Less(At(alpha, 66, 66), 0.1f, "Planet interior");
            Assert.Greater(At(alpha, 73, 72), 0.9f, "Filled crater");
        }

        [Test]
        public void SmallSystemInvasion_KeepsOnlyTheSolidLeadTrail()
        {
            var full = CardIconPainter.Paint(CardIcon.SystemInvasion, 100);
            var small = CardIconPainter.Paint(CardIcon.SystemInvasion, Size);
            Assert.Greater(At(full, 18, 56), 0.5f, "Full icon has wing trails");
            Assert.Less(At(small, Size, 18, 56), 0.1f, "Small icon has no wing trails");
            Assert.Less(At(full, 25, 25), 0.1f, "Full lead trail is dashed");
            Assert.Greater(At(small, Size, 25, 25), 0.5f, "Small lead trail is solid");
        }

        private static float At(float[] alpha, int size, int x, int y) =>
            alpha[(size - 1 - y * size / 100) * size + x * size / 100];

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
