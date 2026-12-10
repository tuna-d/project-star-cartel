using System;

namespace StarCartel.Interaction
{
    /// <summary>
    /// How a crowded hand is laid out on the game screen: from <see cref="CrowdedFrom"/> cards it is shown in two rows, a back row
    /// and a front row, instead of one arc. The rows split as evenly as possible and an odd extra card goes to the front row (9 cards:
    /// 4 in the back row and 5 in the front row). The Hand order reads left to right along the back row and then along the front row.
    /// Only the screen uses this; the Hand order itself is a plain list.
    /// </summary>
    public static class HandRows
    {
        /// <summary>The row that lies higher and further back.</summary>
        public const int Back = 0;

        /// <summary>The row that lies lower and in front.</summary>
        public const int Front = 1;

        /// <summary>The hand size from which a landscape screen shows two rows.</summary>
        public const int LandscapeCrowdedFrom = 8;

        /// <summary>The hand size from which a portrait or narrow landscape screen shows two rows.</summary>
        public const int PortraitCrowdedFrom = 6;

        /// <summary>The hand size from which the hand is shown in two rows on <paramref name="layout"/>.</summary>
        public static int CrowdedFrom(ScreenLayout layout, bool narrowLandscape = false) =>
            layout == ScreenLayout.Portrait || narrowLandscape ? PortraitCrowdedFrom : LandscapeCrowdedFrom;

        /// <summary>Whether a hand of <paramref name="count"/> cards is shown in two rows on <paramref name="layout"/>.</summary>
        public static bool IsTwoRows(int count, ScreenLayout layout, bool narrowLandscape = false) =>
            count >= CrowdedFrom(layout, narrowLandscape);

        /// <summary>
        /// Whether a hand of <paramref name="count"/> cards is shown in two rows on <paramref name="layout"/>, when its largest size this
        /// turn was <paramref name="largestThisTurn"/>: a hand that has been two rows stays two rows until the turn ends, so the cards
        /// do not jump into an arc under the player's hand as they play them.
        /// </summary>
        public static bool IsTwoRows(int count, int largestThisTurn, ScreenLayout layout, bool narrowLandscape = false) =>
            IsTwoRows(Math.Max(count, largestThisTurn), layout, narrowLandscape);

        /// <summary>How many cards the back row holds: half, rounded down.</summary>
        public static int BackCount(int count) => count / 2;

        /// <summary>How many cards the front row holds: half, rounded up.</summary>
        public static int FrontCount(int count) => count - BackCount(count);

        /// <summary>The row and the place from the left of card number <paramref name="index"/> of the Hand order, in a hand of <paramref name="count"/> cards in two rows.</summary>
        public static (int Row, int Column) SlotOf(int count, int index)
        {
            var back = BackCount(count);
            return index < back ? (Back, index) : (Front, index - back);
        }

        /// <summary>The place in the Hand order of the card that stands at <paramref name="column"/> from the left of <paramref name="row"/>, in a hand of <paramref name="count"/> cards in two rows.</summary>
        public static int IndexOf(int count, int row, int column) => row == Back ? column : BackCount(count) + column;
    }
}
