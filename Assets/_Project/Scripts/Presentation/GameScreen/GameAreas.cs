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
        [SerializeField] private RectTransform playedPile;
        [SerializeField] private RectTransform moveLog;
        [SerializeField] private RectTransform table;
        [SerializeField] private RectTransform vault;
        [SerializeField] private RectTransform hand;

        /// <summary>The portrait stack, top to bottom: the Comm Pods, the band for the Holo Floor, the row of deck, Played Pile, Vault and End Turn, and the hand.</summary>
        public const float PortraitCommPodsTop = 16f;
        private const float PortraitCommPodsHeight = 226f;

        /// <summary>The foot of the Comm Pod row in portrait, from the top of the screen.</summary>
        public const float PortraitCommPodsBottom = PortraitCommPodsTop + PortraitCommPodsHeight;

        /// <summary>The Pause button's top in portrait, from the top of the screen; the Move Log pill shares its row.</summary>
        private const float PortraitPauseTop = 350f;
        private const float PauseSize = 48f;

        /// <summary>The Pause button's and the Move Log pill's distance from the screen's sides, and the pill's width.</summary>
        private const float ControlsMargin = 16f;
        private const float MoveLogWidth = 88f;

        /// <summary>The gap between an overlay and the Pause button or the Move Log pill beside it.</summary>
        private const float ControlsClearance = 8f;

        /// <summary>The first clear position to the right of the Pause button.</summary>
        public const float PauseSideInset = ControlsMargin + PauseSize + ControlsClearance;

        /// <summary>
        /// How far in from each side of the screen a sheet in the landscape layout stays, so it never lies over the Pause button on the
        /// left or the Move Log pill on the right (they share the sheet's rows when the window is narrow, as a tall desktop window is).
        /// </summary>
        public const float SideControlsInset = ControlsMargin + MoveLogWidth + ControlsClearance;

        /// <summary>The foot of the row of the Pause button and the Move Log pill in portrait, from the top of the screen: the first free place under the Comm Pods.</summary>
        public const float PortraitPauseRowBottom = PortraitPauseTop + PauseSize;

        /// <summary>
        /// Where a portrait hand area's top lies: <see cref="PortraitHandTopShare"/> of the screen's height plus <see cref="PortraitHandTopOffset"/>
        /// (the offset is negative). That is about the bottom 40 % of a tall phone (38 % of 720 × 1560) and less of the shortest
        /// one (30 % of 720 × 1280), where the Holo Floor of two rows of columns, which lies between the Comm Pods and the row of piles
        /// above the hand, would shrink its columns to a few pixels and its labels with them. The hand area has room for the HAND readout
        /// and two rows of cards, or a larger arc.
        /// </summary>
        public const float PortraitHandTopShare = 0.75f, PortraitHandTopOffset = -572f;

        /// <summary>
        /// The share the hand area takes while the viewer has raised it with the HAND button.
        /// </summary>
        private const float PortraitRaisedHandShare = 0.36f;

        /// <summary>The row above the hand: how far its foot lies over the hand area's top, and its size.</summary>
        private const float PortraitPileRise = 40f;
        private const float PortraitPileWidth = 92f;
        private const float PortraitPileHeight = 128f;
        private const float PortraitPileMargin = 24f;
        private const float PortraitPileGap = 34f;

        /// <summary>The Vault sits right of the middle, leaving the gap between the Played Pile and the Vault for the Auto-sort control.</summary>
        private const float PortraitVaultCentreShift = 56f;

        /// <summary>The air between the Holo Floor's band and the Comm Pods above it and the row below it.</summary>
        private const float PortraitBandGap = 10f;

        /// <summary>The deck and the Played Pile in landscape: on the left above the rim, their captions under them.</summary>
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
        private const float LandscapeVaultWidth = 210f;
        private const float LandscapeVaultMargin = 36f;

        /// <summary>The widest panel that opens under the LOG pill: the Turn Recap and the Action Summary card, which share a width.</summary>
        private const float PanelColumnWidth = TurnRecapView.Width > SummaryCardView.Width ? TurnRecapView.Width : SummaryCardView.Width;

        /// <summary>The air between the Holo Floor and the column of panels that opens right of it.</summary>
        private const float FloorPanelClearance = 16f;

        /// <summary>
        /// How far in from the screen's right edge the landscape Holo Floor stops, so its Planet Groups never lie under the Turn Recap and
        /// the Action Summary: they open left of the Vault and the LOG pill (see <see cref="LogPillSide"/>), top level with the pill, over
        /// the rows of a floor that reached further. The room is kept whether or not one is open, so the floor never moves when they
        /// come and go. The left side keeps its own margin, clear of the piles.
        /// </summary>
        public const float LandscapeFloorRightInset =
            LandscapeVaultMargin + LandscapeVaultWidth + LogPillSide.GapLeftOfColumn + PanelColumnWidth + FloorPanelClearance;

        /// <summary>The middle band (turn heading, status line, SYSTEMS) from the top of the screen.</summary>
        private const float LandscapeMiddleTop = 256f, PortraitMiddleTop = 250f;

        /// <summary>Where the status line starts inside the middle band, from the band's top.</summary>
        public const float StatusLineTop = 56f;

        /// <summary>The Holo Floor's top from the top of the screen at rest: its headers start <see cref="Tokens.Space.S"/> below it.</summary>
        private const float LandscapeTableTop = 352f;
        private const float PortraitTableTop = PortraitCommPodsTop + PortraitCommPodsHeight + PortraitBandGap + 160f;

        /// <summary>
        /// How far the Holo Floor's headers must move down so a status line of <paramref name="statusLineHeight"/> (one line or
        /// more, from the top of its place in the middle band) leaves them clear: the part of the line that reaches under
        /// them, nothing while the line is above them.
        /// </summary>
        public static float StatusLineDrop(ScreenLayout layout, float statusLineHeight)
        {
            var portrait = layout == ScreenLayout.Portrait;
            var statusBottom = (portrait ? PortraitMiddleTop : LandscapeMiddleTop) + StatusLineTop + statusLineHeight;
            var headersTop = (portrait ? PortraitTableTop : LandscapeTableTop) + Tokens.Space.S;
            return Mathf.Max(0f, statusBottom - headersTop);
        }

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
            Top(middle, 16f, portrait ? PortraitMiddleTop : LandscapeMiddleTop, 16f, 140f);
            Ui.Place(pause, ControlsMargin, portrait ? PortraitPauseTop : 252f, PauseSize, PauseSize);
            BannerRow(turn, middle.Find("Plays") as RectTransform, portrait ? 420f : 620f, 66f, 12f, 40f);
            BannerRow(prompt, middle.Find("Systems count") as RectTransform, portrait ? 300f : 450f, 200f, StatusLineTop, 34f);
            Top(rejection, 64f, 108f, 64f, 26f);

            if (portrait)
            {
                var pileSize = new Vector2(PortraitPileWidth, PortraitPileHeight);
                AboveHand(drawPile, 0f, PortraitPileMargin, PortraitPileRise, pileSize);
                AboveHand(playedPile, 0f, PortraitPileMargin + PortraitPileWidth + PortraitPileGap, PortraitPileRise, pileSize);
                AboveHand(endTurn, 1f, -16f, PortraitPileRise + 4f, new Vector2(152f, 120f));
                TopRight(moveLog, ControlsMargin, PortraitPauseTop, MoveLogWidth, MoveLogHeight);
            }
            else
            {
                var pileSize = new Vector2(LandscapePileWidth, LandscapePileHeight);
                Bottom(drawPile, Vector2.zero, new Vector2(LandscapePileMargin, LandscapePileBottom), pileSize);
                Bottom(playedPile, Vector2.zero, new Vector2(LandscapePileMargin + LandscapePileWidth + LandscapePileGap, LandscapePileBottom), pileSize);
                Bottom(endTurn, new Vector2(1f, 0f), new Vector2(-24f, 40f), new Vector2(176f, 150f));
                TopRight(moveLog, ControlsMargin, LandscapeMoveLogTop, MoveLogWidth, MoveLogHeight);
            }
            PlaceForPayment(layout, false);
        }

        /// <summary>
        /// While the viewer pays the hand lies this far below the screen's foot, off the screen (its cards fan up to a little over the
        /// top of its place).
        /// </summary>
        private const float SunkHandClearance = 64f;
        private const float SunkHandBottom = HandHeight + SunkHandClearance;

        /// <summary>The hand area's foot above the screen's foot at home.</summary>
        private const float HandHome = 6f;

        /// <summary>How far the hand travels between its place and where it lies while the viewer pays (its bottom is 6 px above the screen's foot at home).</summary>
        public float HandTravel => hand.rect.height + SunkHandClearance + HandHome;

        /// <summary>The Table in landscape while the viewer pays: right of the piles, left of the Vault icon, from under the Ledger to near the screen's foot.</summary>
        private const float LandscapePaymentTableLeft = 330f;
        private const float LandscapePaymentTableRight = 270f;
        private const float LandscapePaymentTableTop = 566f;

        /// <summary>
        /// How far higher than <see cref="LandscapePaymentTableTop"/> the tray starts when the Table holds Planets, so the Planet row gets the
        /// room. The paying viewer's compact Ledger (ScreenRenderer's <c>LedgerCompactHeader</c>) draws about 247 px tall at 130 % Text Size with
        /// a Raise Shields reason line, and the tray starts under it: the Ledger shrinks to the room it is given, as far as 0.89 (its buttons
        /// stay at least 38 px tall). The Value Stacks row keeps its size; the whole gain is the Planet row's.
        /// </summary>
        internal const float LandscapePaymentPlanetRoom = 90f;

        /// <summary>The foot margin of the HAND button that raises the hand while the viewer pays, at the screen's bottom centre.</summary>
        public const float HandButtonBottom = 12f;

        /// <summary>The HAND button's height at the default Text Size; it grows with the player's Text Size like its label.</summary>
        private const float HandButtonBaseHeight = 40f;

        /// <summary>The HAND button's height: its label's type size grown by the player's Text Size, so the label always fits.</summary>
        public static float HandButtonHeight => Tokens.Type.Scaled(HandButtonBaseHeight);

        /// <summary>The air between the HAND button's top and the Table tray above it (and the raised hand above the button).</summary>
        private const float HandButtonGap = 8f;

        /// <summary>How far the raised hand's foot lies above the screen's: over the HAND button, which stays on top of it.</summary>
        private static float RaisedHandBottom => HandButtonBottom + HandButtonHeight + HandButtonGap;

        /// <summary>The Table tray keeps clear of the HAND button under it.</summary>
        private static float LandscapePaymentTableHeight =>
            DeviceLayout.LandscapeReference.y - LandscapePaymentTableTop - (HandButtonBottom + HandButtonHeight + HandButtonGap);

        /// <summary>The paying viewer's Ledger starts below the top row of controls, in the space normally used by the Comm Pods.</summary>
        internal const float PortraitPayingLedgerTop = 80f;

        /// <summary>
        /// The room the paying viewer's Ledger has in portrait, and the air under it. The Ledger draws at its natural size and shrinks
        /// to fit this room when its rows and the Text Size need more (<c>ScreenRenderer.BuildLedger</c>), so the Table tray under it never moves.
        /// </summary>
        private const float PortraitPayingLedgerRoom = 380f, PortraitPayingLedgerGap = 16f;

        /// <summary>The Table in portrait while the viewer pays: from under the Ledger down to the bottom controls.</summary>
        private const float PortraitPaymentTableTop = PortraitPayingLedgerTop + PortraitPayingLedgerRoom + PortraitPayingLedgerGap;
        private static readonly Vector2 PortraitPaymentVaultSize = new Vector2(112f, 104f);
        private static float PortraitPaymentTableBottom => HandButtonBottom + HandButtonHeight + HandButtonGap;

        // Reserve END TURN's room on both sides so a wide fan narrows around the screen centre.
        private const float LandscapeHandSide = 220f;
        private const float HandHeight = 316f;

        /// <summary>The top of the Payment Ledger's sheet in portrait: under the Pause button and the Move Log pill.</summary>
        public const float PortraitLedgerTop = 404f;

        /// <summary>
        /// Places the Holo Floor, the hand, the Vault and the rest of the screen's lower half, as usual or while the viewer
        /// pays (<paramref name="viewerPays"/>), when the Payment Ledger takes the top and the Table lies in one row (a grid in
        /// portrait) under it. The hand sinks off the screen; in portrait the row of deck, Played Pile and End Turn gives way and
        /// the Vault icon shrinks into the corner. While paying, <paramref name="handRaised"/> lifts the hand back to its place over the Table
        /// (the viewer pressed the HAND button). A status line of <paramref name="statusLineHeight"/> that wraps down to the
        /// Holo Floor's headers pushes them down (see <see cref="StatusLineDrop"/>): in landscape the Floor moves down whole, in
        /// portrait, which has no room under it, it loses that height from its top.
        /// </summary>
        public void PlaceForPayment(ScreenLayout layout, bool viewerPays, bool timed = false, float statusLineHeight = 0f,
            bool handRaised = false, bool paymentHasPlanets = false)
        {
            // While the viewer pays, the Floor lies below the Ledger, so no status line drop applies there.
            var portraitPayment = layout == ScreenLayout.Portrait && viewerPays;
            piles.gameObject.SetActive(!portraitPayment);
            opponents.gameObject.SetActive(!portraitPayment);
            middle.gameObject.SetActive(!portraitPayment);
            vault.gameObject.SetActive(!portraitPayment);
            if (layout == ScreenLayout.Portrait)
            {
                var controlsTop = portraitPayment ? PortraitCommPodsTop : PortraitPauseTop;
                Ui.Place(pause, ControlsMargin, controlsTop, PauseSize, PauseSize);
                TopRight(moveLog, ControlsMargin, controlsTop, MoveLogWidth, MoveLogHeight);
            }
            endTurn.gameObject.SetActive(!portraitPayment || timed);
            if (portraitPayment && timed)
                Bottom(endTurn, new Vector2(1f, 0f), new Vector2(-16f, 140f), new Vector2(152f, 120f));
            else if (layout == ScreenLayout.Portrait)
                AboveHand(endTurn, 1f, -16f, PortraitPileRise + 4f, new Vector2(152f, 120f));
            if (layout == ScreenLayout.Portrait)
            {
                if (viewerPays)
                {
                    // The Table lies between the Ledger and the bottom controls; the hand sinks off the screen.
                    table.anchorMin = Vector2.zero;
                    table.anchorMax = Vector2.one;
                    table.pivot = new Vector2(0.5f, 0.5f);
                    // A timed payment reserves a row above the Vault for END TURN and its ring.
                    table.offsetMin = new Vector2(16f, timed ? 260f : PortraitPaymentTableBottom);
                    table.offsetMax = new Vector2(-16f, -PortraitPaymentTableTop);
                    Bottom(vault, new Vector2(1f, 0f), new Vector2(-16f, 24f), PortraitPaymentVaultSize);
                    PortraitHand(handRaised ? RaisedHandBottom : HandHome, !handRaised, handRaised);
                    return;
                }
                // The band between the bottom of the Comm Pods and the top of the row of piles; the Holo Floor fills it. The row, the
                // Holo Floor and everything above sit on the hand area's top, so the hand keeps its share of the screen.
                var rowTop = PortraitPileRise + PortraitPileHeight;
                table.anchorMin = new Vector2(0f, PortraitHandTopShare);
                table.anchorMax = Vector2.one;
                table.pivot = new Vector2(0.5f, 0.5f);
                table.offsetMin = new Vector2(16f, rowTop + PortraitBandGap + PortraitHandTopOffset);
                table.offsetMax = new Vector2(-16f, -(PortraitTableTop + StatusLineDrop(layout, statusLineHeight)));
                AboveHand(vault, 0.5f, PortraitVaultCentreShift, rowTop - 132f, new Vector2(168f, 156f));
                PortraitHand(HandHome, false);
                return;
            }

            Bottom(vault, new Vector2(1f, 0f), new Vector2(-LandscapeVaultMargin, LandscapeVaultBottom), new Vector2(LandscapeVaultWidth, LandscapeVaultHeight));
            if (!viewerPays)
            {
                // Move the Holo Floor up under the banner, then trim its lower room so even the
                // tallest column's reflection clears the HAND strip. FloorGeometry fits the columns.
                Top(table, 380f, LandscapeTableTop + StatusLineDrop(layout, statusLineHeight), LandscapeFloorRightInset, 336f);
                BottomStretch(hand, LandscapeHandSide, 6f, LandscapeHandSide, HandHeight);
                return;
            }
            // Grow the tray upward to give the Planet Groups more room while keeping its foot above HAND.
            var extra = paymentHasPlanets ? LandscapePaymentPlanetRoom : 0f;
            Top(table, LandscapePaymentTableLeft, LandscapePaymentTableTop - extra, LandscapePaymentTableRight, LandscapePaymentTableHeight + extra);
            BottomStretch(hand, LandscapeHandSide, handRaised ? RaisedHandBottom : -SunkHandBottom, LandscapeHandSide, HandHeight);
        }

        /// <summary>The air between the Vault icon's foot and the drawer under it, and the least air between a drawer and the screen edge.</summary>
        private const float ShelfIconGap = 12f;
        private const float ShelfEdgeMargin = 16f;

        /// <summary>
        /// Where a Vault drawer of <paramref name="size"/> lies for a Vault icon at <paramref name="icon"/>, inside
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

        /// <summary>
        /// The portrait hand area: from <paramref name="bottom"/> above the screen's foot up to where <see cref="PortraitHandTopShare"/> puts its
        /// top (a raised hand, lifted by the HAND button, is capped at <see cref="PortraitRaisedHandShare"/> of the height), or,
        /// <paramref name="sunk"/>, lying right under the screen's foot as tall as at home, off the screen. <paramref name="raised"/>: the viewer lifted it with the HAND button.
        /// </summary>
        private void PortraitHand(float bottom, bool sunk, bool raised = false)
        {
            hand.pivot = new Vector2(0.5f, 0f);
            hand.anchorMin = new Vector2(0f, sunk ? -PortraitHandTopShare : 0f);
            hand.anchorMax = new Vector2(1f, sunk ? 0f : raised ? PortraitRaisedHandShare : PortraitHandTopShare);
            // Sunk, the area keeps its height at home (its top share less the offset and the foot gap) but hangs right under the foot.
            hand.offsetMin = new Vector2(16f, sunk ? HandHome - PortraitHandTopOffset - SunkHandClearance : bottom);
            hand.offsetMax = new Vector2(-16f, sunk ? -SunkHandClearance : raised ? 0f : PortraitHandTopOffset);
        }

        /// <summary>
        /// Places <paramref name="rect"/> of <paramref name="size"/> in the portrait stack above the hand area: <paramref name="rise"/> over the
        /// hand area's top, <paramref name="x"/> from the side of the screen it is anchored to (<paramref name="anchorX"/>: 0 left, 0.5 middle, 1 right).
        /// </summary>
        private static void AboveHand(RectTransform rect, float anchorX, float x, float rise, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(anchorX, PortraitHandTopShare);
            rect.pivot = new Vector2(anchorX, 0f);
            rect.anchoredPosition = new Vector2(x, rise + PortraitHandTopOffset);
            rect.sizeDelta = size;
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
