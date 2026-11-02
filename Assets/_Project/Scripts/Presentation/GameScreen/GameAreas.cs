using StarCartel.Interaction;
using UnityEngine;

namespace StarCartel.Presentation
{
    /// <summary>Places the shared Planet Horizon elements inside the device safe area.</summary>
    public sealed class GameAreas : MonoBehaviour
    {
        [SerializeField] private RectTransform opponents;
        [SerializeField] private RectTransform middle;
        [SerializeField] private RectTransform pause;
        [SerializeField] private RectTransform turn;
        [SerializeField] private RectTransform prompt;
        [SerializeField] private RectTransform rejection;
        [SerializeField] private RectTransform endTurn;
        [SerializeField] private RectTransform piles;
        [SerializeField] private RectTransform drawPile;
        [SerializeField] private RectTransform discardPile;
        [SerializeField] private RectTransform moveLog;
        [SerializeField] private RectTransform table;
        [SerializeField] private RectTransform vault;
        [SerializeField] private RectTransform hand;

        /// <summary>The portrait stack, top to bottom: the Comm Pods, the band for the Holo Floor, the row of deck, discard pile, Vault and End Turn, and the hand.</summary>
        private const float PortraitCommPodsTop = 16f;
        private const float PortraitCommPodsHeight = 226f;

        /// <summary>The row above the hand: where the cards of the deck and the discard pile start from the bottom, and their size.</summary>
        private const float PortraitPileBottom = 480f;
        private const float PortraitPileWidth = 116f;
        private const float PortraitPileHeight = 162f;
        private const float PortraitPileMargin = 24f;
        private const float PortraitPileGap = 14f;

        /// <summary>The Vault sits right of the middle, leaving the gap between the discard pile and the Vault for the Auto-sort control.</summary>
        private const float PortraitVaultCentreShift = 56f;

        /// <summary>The air between the Holo Floor's band and the Comm Pods above it and the row below it.</summary>
        private const float PortraitBandGap = 10f;

        /// <summary>The deck and the discard pile in landscape: on the left above the rim, their captions under them.</summary>
        private const float LandscapePileBottom = 402f;
        private const float LandscapePileWidth = 124f;
        private const float LandscapePileHeight = 174f;
        private const float LandscapePileMargin = 40f;
        private const float LandscapePileGap = 16f;

        /// <summary>The Move Log pill in landscape: its top below the screen top, and its height (see <see cref="Apply"/>).</summary>
        private const float LandscapeMoveLogTop = 360f;
        private const float MoveLogHeight = 42f;

        /// <summary>The air between the Move Log pill's foot and the top of the Vault crystal below it; the layout test asks for at least 12 px, which this keeps clear of rounding.</summary>
        private const float VaultClearance = 16f;

        private const float LandscapeVaultHeight = 156f;

        /// <summary>The Vault crystal in landscape: its foot above the screen bottom, which leaves <see cref="VaultClearance"/> between its top and the Move Log pill above it.</summary>
        private static readonly float LandscapeVaultBottom =
            DeviceLayout.LandscapeReference.y - (LandscapeMoveLogTop + MoveLogHeight) - LandscapeVaultHeight - VaultClearance;

        public RectTransform[] All => new[]
        {
            opponents, middle, pause, turn, prompt, rejection, endTurn, piles, moveLog, table, vault, hand,
        };

        public void Apply(ScreenLayout layout)
        {
            var portrait = layout == ScreenLayout.Portrait;
            Ui.Stretch(piles);
            Top(opponents, 16f, portrait ? PortraitCommPodsTop : 16f, 16f, PortraitCommPodsHeight);
            Top(middle, 16f, portrait ? 250f : 256f, 16f, 140f);
            Ui.Place(pause, 16f, portrait ? 350f : 252f, 48f, 48f);
            BannerRow(turn, middle.Find("Plays") as RectTransform, portrait ? 420f : 620f, 66f, 12f, 40f);
            BannerRow(prompt, middle.Find("Systems count") as RectTransform, portrait ? 300f : 450f, 200f, 56f, 34f);
            Top(rejection, 64f, 108f, 64f, 26f);

            if (portrait)
            {
                var pileSize = new Vector2(PortraitPileWidth, PortraitPileHeight);
                Bottom(drawPile, Vector2.zero, new Vector2(PortraitPileMargin, PortraitPileBottom), pileSize);
                Bottom(discardPile, Vector2.zero, new Vector2(PortraitPileMargin + PortraitPileWidth + PortraitPileGap, PortraitPileBottom), pileSize);
                Bottom(endTurn, new Vector2(1f, 0f), new Vector2(-16f, PortraitPileBottom + 4f), new Vector2(152f, 120f));
                TopRight(moveLog, 16f, 350f, 360f, MoveLogHeight);
            }
            else
            {
                var pileSize = new Vector2(LandscapePileWidth, LandscapePileHeight);
                Bottom(drawPile, Vector2.zero, new Vector2(LandscapePileMargin, LandscapePileBottom), pileSize);
                Bottom(discardPile, Vector2.zero, new Vector2(LandscapePileMargin + LandscapePileWidth + LandscapePileGap, LandscapePileBottom), pileSize);
                Bottom(endTurn, new Vector2(1f, 0f), new Vector2(-24f, 40f), new Vector2(176f, 150f));
                TopRight(moveLog, 16f, LandscapeMoveLogTop, 360f, MoveLogHeight);
            }
            PlaceForPayment(layout, false);
        }

        /// <summary>
        /// While the viewer pays the hand lies this far below its place, off the screen (its cards fan up to a little over the
        /// top of its place).
        /// </summary>
        private const float SunkHandBottom = HandHeight + 64f;

        /// <summary>How far the hand travels between its place and where it lies while the viewer pays (its bottom is 6 px above the screen's foot at home).</summary>
        public const float HandTravel = SunkHandBottom + 6f;

        /// <summary>The Table in landscape while the viewer pays: right of the piles, left of the Vault icon, from under the Ledger to near the screen's foot.</summary>
        private const float LandscapePaymentTableLeft = 330f;
        private const float LandscapePaymentTableRight = 270f;
        private const float LandscapePaymentTableTop = 520f;
        private const float LandscapePaymentTableHeight = 510f;

        /// <summary>The Table in portrait while the viewer pays: from under the Ledger down to above the Vault icon in the corner.</summary>
        private const float PortraitPaymentTableTop = PortraitLedgerTop + 380f + 16f;
        private static readonly Vector2 PortraitPaymentVaultSize = new Vector2(112f, 104f);
        private const float PortraitPaymentTableBottom = 24f;

        /// <summary>The share of the hand's place the Holo Floor took, on the left, while the viewer paid in landscape (the Vault Shelf lies in the rest).</summary>
        private const float LandscapePaymentFloorShare = 0.42f;


        private const float LandscapePaymentFloorBottom = 56f;
        private const float LandscapePaymentFloorHeight = 270f;
        private const float LandscapeHandLeft = 24f;
        private const float LandscapeHandRight = 220f;
        private const float HandHeight = 316f;
        private const float PaymentShelfGap = 16f;

        /// <summary>The Vault Shelf in portrait lies in the hand's place; its height, and the Holo Floor and the crystal above it.</summary>
        private const float PortraitShelfHeight = 266f;
        private const float PortraitShelfFloorGap = 32f;
        private const float PortraitPaymentFloorBottom = PortraitShelfHeight + PortraitShelfFloorGap;

        /// <summary>The top of the Payment Ledger's sheet in portrait: under the Pause button and the Move Log pill.</summary>
        public const float PortraitLedgerTop = 404f;

        /// <summary>
        /// Places the Holo Floor, the hand, the Vault and the rest of the screen's lower half, as usual or while the viewer
        /// pays (<paramref name="viewerPays"/>), when the Payment Ledger takes the middle and the Vault Shelf opens (see
        /// <see cref="PlaceShelf"/>). Landscape: the hand dims and lowers, the Holo Floor moves to the left of the hand's
        /// place and the shelf takes the right. Portrait: the Holo Floor shrinks into the middle, above the shelf in the hand's
        /// place, with the Vault crystal beside it; the hand lowers out of the way and the row of deck, discard pile and End
        /// Turn gives way to the floor.
        /// </summary>
        public void PlaceForPayment(ScreenLayout layout, bool viewerPays)
        {
            var portraitPayment = layout == ScreenLayout.Portrait && viewerPays;
            piles.gameObject.SetActive(!portraitPayment);
            endTurn.gameObject.SetActive(!portraitPayment);
            if (layout == ScreenLayout.Portrait)
            {
                if (viewerPays)
                {
                    // The Table lies under the Ledger down to the foot of the screen, the Vault icon small in its corner (a
                    // last row of four columns would be the only one to meet it); the hand sinks off the screen.
                    table.anchorMin = Vector2.zero;
                    table.anchorMax = Vector2.one;
                    table.pivot = new Vector2(0.5f, 0.5f);
                    table.offsetMin = new Vector2(16f, PortraitPaymentTableBottom);
                    table.offsetMax = new Vector2(-16f, -PortraitPaymentTableTop);
                    Bottom(vault, new Vector2(1f, 0f), new Vector2(-16f, 24f), PortraitPaymentVaultSize);
                    BottomStretch(hand, 16f, -SunkHandBottom, 16f, HandHeight);
                    return;
                }
                // The band between the bottom of the Comm Pods and the top of the row; the Holo Floor fills it.
                var rowTop = PortraitPileBottom + PortraitPileHeight;
                table.anchorMin = Vector2.zero;
                table.anchorMax = Vector2.one;
                table.pivot = new Vector2(0.5f, 0.5f);
                table.offsetMin = new Vector2(16f, rowTop + PortraitBandGap);
                table.offsetMax = new Vector2(-16f, -(PortraitCommPodsTop + PortraitCommPodsHeight + PortraitBandGap + 160f));
                Bottom(vault, new Vector2(0.5f, 0f), new Vector2(PortraitVaultCentreShift, PortraitPileBottom + 30f), new Vector2(168f, 156f));
                BottomStretch(hand, 16f, 6f, 16f, HandHeight);
                return;
            }

            Bottom(vault, new Vector2(1f, 0f), new Vector2(-36f, LandscapeVaultBottom), new Vector2(210f, LandscapeVaultHeight));
            if (!viewerPays)
            {
                // The Holo Floor: from under the banner to above the hand, between the piles on the left and the Vault on the right.
                Top(table, 380f, 384f, 380f, 370f);
                BottomStretch(hand, LandscapeHandLeft, 6f, LandscapeHandRight, HandHeight);
                return;
            }
            // The Table lies in one row under the Ledger, between the piles on the left and the Vault icon on the right.
            Top(table, LandscapePaymentTableLeft, LandscapePaymentTableTop, LandscapePaymentTableRight, LandscapePaymentTableHeight);
            BottomStretch(hand, LandscapeHandLeft, -SunkHandBottom, LandscapeHandRight, HandHeight);
        }

        private float LandscapePaymentFloorWidth() =>
            (((RectTransform)hand.parent).rect.width - LandscapeHandLeft - LandscapeHandRight) * LandscapePaymentFloorShare;

        /// <summary>
        /// Places the Vault Shelf of <paramref name="shelf"/> under the Vault icon while the viewer pays, in landscape and
        /// portrait alike (see <see cref="ShelfUnder"/>). It is as wide and as high as the room beside the Holo Floor in
        /// landscape (the whole width of the hand's place in portrait) and lies in the Vault's parent.
        /// </summary>
        public void PlaceShelf(RectTransform shelf, ScreenLayout layout)
        {
            var parent = (RectTransform)vault.parent;
            // The shelf stays under the Payment Ledger and, in portrait, the Holo Floor above it, so its top never rises above their feet.
            var portrait = layout == ScreenLayout.Portrait;
            var size = portrait
                ? new Vector2(parent.rect.width - 32f, PortraitShelfHeight)
                : new Vector2(parent.rect.width - LandscapeHandLeft - LandscapePaymentFloorWidth() - PaymentShelfGap - LandscapeHandRight,
                    LandscapePaymentFloorHeight);
            PlaceUnderVault(shelf, size, parent.rect.yMin + (portrait ? PortraitPaymentFloorBottom - PaymentShelfGap
                : LandscapePaymentFloorBottom + LandscapePaymentFloorHeight));
        }

        /// <summary>Lies <paramref name="target"/> (a child of the Vault's parent) of about <paramref name="size"/> under the Vault icon, its top no higher than <paramref name="ceiling"/> (in the parent's coordinates); see <see cref="ShelfUnder"/>.</summary>
        private void PlaceUnderVault(RectTransform target, Vector2 size, float ceiling)
        {
            var parent = (RectTransform)vault.parent;
            var icon = LocalRect(parent, vault);
            var placed = ShelfUnder(icon, size, parent.rect, ceiling);
            target.anchorMin = target.anchorMax = new Vector2(0.5f, 0.5f);
            target.pivot = new Vector2(0f, 0f);
            target.anchoredPosition = placed.position - parent.rect.center;
            target.sizeDelta = placed.size;
        }

        /// <summary>The air between the Vault icon's foot and the shelf under it, and the least air between a shelf and the screen edge.</summary>
        private const float ShelfIconGap = 12f;
        private const float ShelfEdgeMargin = 16f;

        /// <summary>
        /// Where a Vault Shelf of <paramref name="size"/> lies for a Vault icon at <paramref name="icon"/>, inside
        /// <paramref name="bounds"/> (all in one coordinate system, y up), its top never above <paramref name="ceiling"/>. Under the icon, centred
        /// on it and kept inside the bounds. Too near the bottom edge it slides up to stay on screen; if it would then cover the icon it moves to the
        /// side of the icon instead, and only when neither side has room does it get shorter. It never covers the icon.
        /// </summary>
        public static Rect ShelfUnder(Rect icon, Vector2 size, Rect bounds, float ceiling = float.MaxValue)
        {
            const float gap = ShelfIconGap;
            const float margin = ShelfEdgeMargin;
            var width = Mathf.Min(size.x, bounds.width - 2f * margin);
            var left = Mathf.Clamp(icon.center.x - width / 2f, bounds.xMin + margin, bounds.xMax - margin - width);
            var top = Mathf.Min(icon.yMin - gap, ceiling);
            var floor = bounds.yMin + margin;
            var height = Mathf.Min(size.y, bounds.height - 2f * margin, Mathf.Max(0f, ceiling - floor));
            if (top - height >= floor) return new Rect(left, top - height, width, height);
            var slidTop = floor + height;
            var covered = new Rect(icon.xMin - gap, icon.yMin - gap, icon.width + 2f * gap, icon.height + 2f * gap);
            if (slidTop <= covered.yMin || left + width <= covered.xMin || left >= covered.xMax)
                return new Rect(left, floor, width, height);
            var leftX = covered.xMin - width;
            if (leftX >= bounds.xMin + margin) return new Rect(leftX, floor, width, height);
            var rightX = covered.xMax;
            if (rightX + width <= bounds.xMax - margin) return new Rect(rightX, floor, width, height);
            return new Rect(left, floor, width, Mathf.Max(0f, top - floor));
        }

        /// <summary>Where <paramref name="rect"/> lies in <paramref name="space"/>'s coordinates.</summary>
        public static Rect LocalRect(RectTransform space, RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            var low = space.InverseTransformPoint(corners[0]);
            var high = space.InverseTransformPoint(corners[2]);
            return Rect.MinMaxRect(Mathf.Min(low.x, high.x), Mathf.Min(low.y, high.y), Mathf.Max(low.x, high.x), Mathf.Max(low.y, high.y));
        }

        /// <summary>Two pieces of a banner line, centred together in their parent.</summary>
        public static void BannerRow(RectTransform left, RectTransform right, float leftWidth, float rightWidth, float top, float height)
        {
            const float gap = 12f;
            var start = -(leftWidth + gap + rightWidth) / 2f;
            left.anchorMin = left.anchorMax = right.anchorMin = right.anchorMax = new Vector2(0.5f, 1f);
            left.pivot = right.pivot = new Vector2(0f, 1f);
            left.anchoredPosition = new Vector2(start, -top);
            left.sizeDelta = new Vector2(leftWidth, height);
            right.anchoredPosition = new Vector2(start + leftWidth + gap, -top + (height - right.sizeDelta.y) / 2f);
            right.sizeDelta = new Vector2(rightWidth, right.sizeDelta.y);
        }

        private static void Top(RectTransform rect, float left, float top, float right, float height)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.offsetMin = new Vector2(left, -top - height);
            rect.offsetMax = new Vector2(-right, -top);
        }

        private static void BottomStretch(RectTransform rect, float left, float bottom, float right, float height)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = new Vector2(1f, 0f);
            rect.pivot = new Vector2(0.5f, 0f);
            rect.offsetMin = new Vector2(left, bottom);
            rect.offsetMax = new Vector2(-right, bottom + height);
        }

        private static void Bottom(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        private static void TopRight(RectTransform rect, float right, float top, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one;
            rect.anchoredPosition = new Vector2(-right, -top);
            rect.sizeDelta = new Vector2(width, height);
        }
    }
}
