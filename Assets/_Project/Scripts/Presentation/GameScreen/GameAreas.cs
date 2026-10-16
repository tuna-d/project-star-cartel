using StarCartel.Interaction;
using UnityEngine;

namespace StarCartel.Presentation
{
    /// <summary>
    /// The only place that says where the game screen's areas lie in each <see cref="ScreenLayout"/>: the Game scene
    /// builder creates the areas and lists them here, and this puts them where the layout wants them. The scene is saved
    /// in the landscape layout; <see cref="DeviceLayout"/> applies the layout for the device. All numbers are in the
    /// layout's canvas units (see <see cref="DeviceLayout.LandscapeReference"/> and <see cref="DeviceLayout.PortraitReference"/>),
    /// inside the safe area.
    /// </summary>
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
        [SerializeField] private RectTransform drawLabel;
        [SerializeField] private RectTransform drawPile;
        [SerializeField] private RectTransform discardLabel;
        [SerializeField] private RectTransform discardPile;
        [SerializeField] private RectTransform moveLog;
        [SerializeField] private RectTransform table;
        [SerializeField] private RectTransform vault;
        [SerializeField] private RectTransform hand;

        // Shared by both layouts.
        private const float VaultWidth = 180f;
        private const float VaultGap = 16f;          // Between the Vault and the Table and hand beside it.
        private const float HandBottom = 6f;
        private const float HandHeight = 316f;       // Tall enough for a full-size card under the hand's label (36 + 280).
        private const float PauseSize = 48f;
        private const float TurnHeight = 40f;
        private const float PromptHeight = 30f;
        private const float DrawLabelWidth = 110f;
        private const float PileLabelHeight = 28f;
        private const float DrawPileX = 23f;         // Centres the draw pile (64 wide) under its label.
        private const float DrawPileWidth = 64f;
        private const float DrawPileHeight = 90f;
        private const float PileTop = 32f;           // Under the labels.

        // Landscape.
        private const float Margin = 24f;
        private const float OpponentsTop = 16f;
        private const float OpponentsHeight = 210f;
        private const float MiddleTop = 238f;
        private const float MiddleHeight = 96f;
        private const float BelowMiddle = 346f;      // Top of the piles, the Move Log and the Vault: under the status bar.
        private const float PauseX = 24f;
        private const float PauseY = 24f;
        private const float TurnX = 88f;
        private const float TurnY = 12f;
        private const float TurnWidth = 602f;
        private const float PromptY = 54f;
        private const float PromptRight = 300f;      // Leaves the right of the row to a rejection and End Turn.
        private const float RejectionLeft = 1000f;
        private const float RejectionY = 56f;
        private const float EndTurnWidth = 240f;
        private const float EndTurnHeight = 64f;
        private const float PilesSize = 400f;
        private const float PilesHeight = 312f;
        private const float DiscardPileSize = 280f;
        private const float MoveLogLeftFromMiddle = -10f;
        private const float MoveLogHeight = 128f;
        private const float MoveLogRightGap = 24f;
        private const float TableLeft = 440f;        // Right of the piles and the Move Log.
        private const float TableTop = 486f;
        private const float TableHeight = 264f;
        private const float VaultBottom = 12f;

        // Portrait.
        private const float PortraitMargin = 16f;
        private const float PortraitMiddleTop = 8f;
        private const float PortraitMiddleHeight = 190f;
        private const float PortraitPauseX = 12f;
        private const float PortraitPauseY = 12f;
        private const float PortraitTurnX = 72f;
        private const float PortraitTurnY = 12f;
        private const float PortraitTurnWidth = 604f;
        private const float PortraitPromptY = 64f;
        private const float PortraitPromptRight = 220f;
        private const float PortraitRejectionX = 12f;
        private const float PortraitRejectionY = 100f;
        private const float PortraitEndTurnWidth = 200f;
        private const float PortraitEndTurnInset = 12f;
        private const float PortraitEndTurnBottom = 16f;
        private const float PortraitOpponentsTop = 206f;
        private const float PortraitOpponentsHeight = 200f;
        private const float PortraitPilesTop = 414f;
        private const float PortraitPilesWidth = 300f;
        private const float PortraitPilesHeight = 262f;
        private const float PortraitDiscardWidth = 190f;
        private const float PortraitDiscardHeight = 230f;
        private const float PortraitMoveLogLeft = 332f;
        private const float PortraitBelowPiles = 684f;   // Top of the Table and the Vault: under the piles.
        private const float PortraitAboveHand = 332f;    // Bottom of the Table and the Vault: over the hand.

        /// <summary>Every area the layouts place: all of them are controls or hold controls, so all must lie inside the safe area.</summary>
        public RectTransform[] All => new[]
        {
            opponents, middle, pause, turn, prompt, rejection, endTurn, piles, moveLog, table, vault, hand,
        };

        public void Apply(ScreenLayout layout)
        {
            if (layout == ScreenLayout.Portrait) ApplyPortrait();
            else ApplyLandscape();
        }

        /// <summary>
        /// Opponents across the top, then the status bar, the piles and the Move Log on the left, the Table in the middle,
        /// the Vault down the right edge and the hand along the bottom.
        /// </summary>
        private void ApplyLandscape()
        {
            TopStretch(opponents, Margin, OpponentsTop, Margin, OpponentsHeight);
            TopStretch(middle, Margin, MiddleTop, Margin, MiddleHeight);
            Place(pause, PauseX, PauseY, PauseSize, PauseSize);
            Place(turn, TurnX, TurnY, TurnWidth, TurnHeight);
            TopStretch(prompt, TurnX, PromptY, PromptRight, PromptHeight);
            TopStretch(rejection, RejectionLeft, RejectionY, PromptRight, PromptHeight);
            PlaceEndTurn(new Vector2(1f, 0.5f), new Vector2(-Margin, 0f), EndTurnWidth);

            PlacePiles(Margin, BelowMiddle, PilesSize, PilesHeight, DiscardPileSize, DiscardPileSize);

            var vaultSide = Margin + VaultWidth;
            Set(moveLog, new Vector2(0.5f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(MoveLogLeftFromMiddle, -BelowMiddle - MoveLogHeight), new Vector2(-vaultSide - VaultGap - MoveLogRightGap, -BelowMiddle));
            TopStretch(table, TableLeft, TableTop, vaultSide + VaultGap, TableHeight);
            Set(vault, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-vaultSide, VaultBottom), new Vector2(-Margin, -BelowMiddle));
            Set(hand, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(Margin, HandBottom), new Vector2(-vaultSide - VaultGap, HandBottom + HandHeight));
        }

        /// <summary>
        /// A phone held upright: the status bar on top with End Turn at its right, the opponents under it, the piles and
        /// the Move Log side by side, the Table with the Vault at its right taking the height that is left, and the hand
        /// along the bottom across the whole width.
        /// </summary>
        private void ApplyPortrait()
        {
            TopStretch(middle, PortraitMargin, PortraitMiddleTop, PortraitMargin, PortraitMiddleHeight);
            Place(pause, PortraitPauseX, PortraitPauseY, PauseSize, PauseSize);
            Place(turn, PortraitTurnX, PortraitTurnY, PortraitTurnWidth, TurnHeight);
            TopStretch(prompt, PortraitTurnX, PortraitPromptY, PortraitPromptRight, PromptHeight);
            TopStretch(rejection, PortraitRejectionX, PortraitRejectionY, PortraitPromptRight, PromptHeight);
            PlaceEndTurn(new Vector2(1f, 0f), new Vector2(-PortraitEndTurnInset, PortraitEndTurnBottom), PortraitEndTurnWidth);

            TopStretch(opponents, PortraitMargin, PortraitOpponentsTop, PortraitMargin, PortraitOpponentsHeight);

            PlacePiles(PortraitMargin, PortraitPilesTop, PortraitPilesWidth, PortraitPilesHeight, PortraitDiscardWidth, PortraitDiscardHeight);
            TopStretch(moveLog, PortraitMoveLogLeft, PortraitPilesTop, PortraitMargin, PortraitPilesHeight);

            var vaultSide = PortraitMargin + VaultWidth;
            Set(table, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(PortraitMargin, PortraitAboveHand), new Vector2(-vaultSide - VaultGap, -PortraitBelowPiles));
            Set(vault, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-vaultSide, PortraitAboveHand), new Vector2(-PortraitMargin, -PortraitBelowPiles));
            Set(hand, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(PortraitMargin, HandBottom), new Vector2(-PortraitMargin, HandBottom + HandHeight));
        }

        /// <summary>The piles' column at (<paramref name="x"/>, <paramref name="y"/>): the draw pile at the left and the discard fan beside it.</summary>
        private void PlacePiles(float x, float y, float width, float height, float discardWidth, float discardHeight)
        {
            Set(piles, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, Vector2.zero);
            piles.anchoredPosition = new Vector2(x, -y);
            piles.sizeDelta = new Vector2(width, height);
            Place(drawLabel, 0f, 0f, DrawLabelWidth, PileLabelHeight);
            Place(drawPile, DrawPileX, PileTop, DrawPileWidth, DrawPileHeight);
            Place(discardLabel, DrawLabelWidth, 0f, discardWidth, PileLabelHeight);
            Place(discardPile, DrawLabelWidth, PileTop, discardWidth, discardHeight);
        }

        private void PlaceEndTurn(Vector2 anchor, Vector2 position, float width)
        {
            Set(endTurn, anchor, anchor, anchor, Vector2.zero, Vector2.zero);
            endTurn.anchoredPosition = position;
            endTurn.sizeDelta = new Vector2(width, EndTurnHeight);
        }

        private static void Set(RectTransform rect, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 offsetMin, Vector2 offsetMax)
        {
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = pivot;
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
        }

        private static void Place(RectTransform rect, float x, float y, float width, float height) => Ui.Place(rect, x, y, width, height);

        private static void TopStretch(RectTransform rect, float left, float top, float right, float height)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.offsetMin = new Vector2(left, -top - height);
            rect.offsetMax = new Vector2(-right, -top);
        }
    }
}
