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
        private const float PortraitPileBottom = 400f;
        private const float PortraitPileWidth = 116f;
        private const float PortraitPileHeight = 162f;
        private const float PortraitPileMargin = 24f;
        private const float PortraitPileGap = 14f;

        /// <summary>The Vault sits right of the middle, leaving the gap between the discard pile and the Vault for the Auto-sort control.</summary>
        private const float PortraitVaultCentreShift = 56f;

        /// <summary>The room at the right end of the hand's place the Vault crystal takes while the viewer pays in portrait.</summary>
        private const float PortraitPaymentVaultWidth = 184f;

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
            BannerRow(prompt, middle.Find("Systems count") as RectTransform, portrait ? 300f : 450f, 160f, 56f, 30f);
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

        /// <summary>The share of the hand's place the Holo Floor takes, on the left, while the viewer pays in landscape.</summary>
        private const float LandscapePaymentFloorShare = 0.42f;

        /// <summary>
        /// While the viewer pays in landscape the hand lowers until only this much of it shows at the foot of the screen, and
        /// the Holo Floor rises above that edge.
        /// </summary>
        private const float LandscapeLoweredHandPeek = 44f;

        private const float LandscapePaymentFloorBottom = 56f;
        private const float LandscapePaymentFloorHeight = 270f;
        private const float LandscapeHandLeft = 24f;
        private const float LandscapeHandRight = 220f;
        private const float HandHeight = 316f;
        private const float PaymentShelfGap = 16f;

        /// <summary>The Vault Shelf in portrait lies in the hand's place; its height, and the Holo Floor and the crystal above it.</summary>
        private const float PortraitShelfHeight = 284f;
        private const float PortraitPaymentFloorBottom = PortraitShelfHeight + 14f;
        private const float PortraitPaymentFloorHeight = 262f;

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
                    BottomStretch(table, 16f, PortraitPaymentFloorBottom, 16f + PortraitPaymentVaultWidth, PortraitPaymentFloorHeight);
                    Bottom(vault, new Vector2(1f, 0f), new Vector2(-16f, PortraitPaymentFloorBottom + 40f), new Vector2(168f, 156f));
                    BottomStretch(hand, 16f, -340f, 16f, HandHeight);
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
            var floor = LandscapePaymentFloorWidth();
            BottomStretch(table, LandscapeHandLeft, LandscapePaymentFloorBottom, 0f, LandscapePaymentFloorHeight);
            table.anchorMax = Vector2.zero;
            table.offsetMax = new Vector2(LandscapeHandLeft + floor, LandscapePaymentFloorBottom + LandscapePaymentFloorHeight);
            BottomStretch(hand, LandscapeHandLeft, LandscapeLoweredHandPeek - HandHeight, LandscapeHandRight, HandHeight);
        }

        private float LandscapePaymentFloorWidth() =>
            (((RectTransform)hand.parent).rect.width - LandscapeHandLeft - LandscapeHandRight) * LandscapePaymentFloorShare;

        /// <summary>
        /// Places the Vault Shelf of <paramref name="shelf"/> where the viewer's Vault cards lie while they pay. Landscape:
        /// the right of the hand's place, beside the Holo Floor and level with it, above the peek of the lowered hand so its
        /// caption and rail never lie over the hand. Portrait: the whole hand's place, under the floor.
        /// </summary>
        public void PlaceShelf(RectTransform shelf, ScreenLayout layout)
        {
            if (layout == ScreenLayout.Portrait)
            {
                BottomStretch(shelf, 16f, 6f, 16f, PortraitShelfHeight);
                return;
            }
            BottomStretch(shelf, LandscapeHandLeft + LandscapePaymentFloorWidth() + PaymentShelfGap, LandscapePaymentFloorBottom, LandscapeHandRight, LandscapePaymentFloorHeight);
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
