using NUnit.Framework;
using StarCartel.Interaction;

namespace StarCartel.Tests
{
    /// <summary>How a crowded hand splits into a back row and a front row, and where a card of the Hand order stands in them.</summary>
    public class HandRowsTests
    {
        [TestCase(ScreenLayout.Landscape, 7, false)]
        [TestCase(ScreenLayout.Landscape, 8, true)]
        [TestCase(ScreenLayout.Landscape, 10, true)]
        [TestCase(ScreenLayout.Portrait, 5, false)]
        [TestCase(ScreenLayout.Portrait, 6, true)]
        [TestCase(ScreenLayout.Portrait, 10, true)]
        public void ACrowdedHand_IsShownInTwoRows(ScreenLayout layout, int count, bool twoRows)
        {
            Assert.AreEqual(twoRows, HandRows.IsTwoRows(count, layout));
        }

        [TestCase(ScreenLayout.Landscape, 5, 8, true)]
        [TestCase(ScreenLayout.Landscape, 7, 8, true)]
        [TestCase(ScreenLayout.Landscape, 7, 7, false)]
        [TestCase(ScreenLayout.Landscape, 9, 5, true)]
        [TestCase(ScreenLayout.Portrait, 4, 6, true)]
        [TestCase(ScreenLayout.Portrait, 5, 5, false)]
        public void AHandThatWasTwoRowsThisTurn_StaysInTwoRowsWhateverItsCountNow(ScreenLayout layout, int count, int largestThisTurn, bool twoRows)
        {
            Assert.AreEqual(twoRows, HandRows.IsTwoRows(count, largestThisTurn, layout));
        }

        [TestCase(6, 3, 3)]
        [TestCase(8, 4, 4)]
        [TestCase(9, 4, 5)]
        [TestCase(10, 5, 5)]
        [TestCase(11, 5, 6)]
        public void TheRowsSplitAsEvenlyAsPossible_AndTheOddCardGoesToTheFrontRow(int count, int back, int front)
        {
            Assert.AreEqual(back, HandRows.BackCount(count));
            Assert.AreEqual(front, HandRows.FrontCount(count));
        }

        [Test]
        public void TheHandOrder_ReadsAlongTheBackRowAndThenTheFrontRow()
        {
            // 9 cards: back row 0..3, front row 4..8.
            Assert.AreEqual((HandRows.Back, 0), HandRows.SlotOf(9, 0));
            Assert.AreEqual((HandRows.Back, 3), HandRows.SlotOf(9, 3));
            Assert.AreEqual((HandRows.Front, 0), HandRows.SlotOf(9, 4));
            Assert.AreEqual((HandRows.Front, 4), HandRows.SlotOf(9, 8));
        }

        [Test]
        public void ASlot_FindsItsPlaceInTheHandOrder_AndBack()
        {
            for (var index = 0; index < 9; index++)
            {
                var (row, column) = HandRows.SlotOf(9, index);
                Assert.AreEqual(index, HandRows.IndexOf(9, row, column));
            }
        }
    }
}
