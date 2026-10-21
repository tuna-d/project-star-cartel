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

        /// <summary>The portrait stack, top to bottom: the Comm Pods, the band for the Orbit Rail, the row of deck, discard pile, Vault and End Turn, and the hand.</summary>
        private const float PortraitCommPodsTop = 160f;
        private const float PortraitCommPodsHeight = 210f;

        /// <summary>The row above the hand: where the cards of the deck and the discard pile start from the bottom, and their size.</summary>
        private const float PortraitPileBottom = 400f;
        private const float PortraitPileWidth = 116f;
        private const float PortraitPileHeight = 162f;
        private const float PortraitPileMargin = 24f;
        private const float PortraitPileGap = 14f;

        /// <summary>The Vault sits right of the middle, leaving the gap between the discard pile and the Vault for the Auto-sort control.</summary>
        private const float PortraitVaultCentreShift = 56f;

        /// <summary>The air between the Rail's band and the Comm Pods above it and the row below it.</summary>
        private const float PortraitBandGap = 10f;

        /// <summary>The deck and the discard pile in landscape: on the left above the rim, their captions under them.</summary>
        private const float LandscapePileBottom = 402f;
        private const float LandscapePileWidth = 124f;
        private const float LandscapePileHeight = 174f;
        private const float LandscapePileMargin = 40f;
        private const float LandscapePileGap = 16f;

        public RectTransform[] All => new[]
        {
            opponents, middle, pause, turn, prompt, rejection, endTurn, piles, moveLog, table, vault, hand,
        };

        public void Apply(ScreenLayout layout)
        {
            var portrait = layout == ScreenLayout.Portrait;
            Ui.Stretch(piles);
            Top(opponents, 16f, portrait ? PortraitCommPodsTop : 16f, 16f, PortraitCommPodsHeight);
            Top(middle, 16f, portrait ? 8f : 240f, 16f, 140f);
            Ui.Place(pause, 0f, 12f, 48f, 48f);
            Ui.Place(turn, 64f, 12f, portrait ? 400f : 620f, 40f);
            Top(prompt, 64f, 54f, 12f, 30f);
            Top(rejection, 64f, 84f, 12f, 26f);
            var progress = middle.Find("Complete Systems") as RectTransform;
            if (progress != null) Ui.Place(progress, 64f, 112f, 156f, 28f);

            if (portrait)
            {
                // The band between the bottom of the Comm Pods and the top of the row; the rail centres itself in it.
                var rowTop = PortraitPileBottom + PortraitPileHeight;
                table.anchorMin = Vector2.zero;
                table.anchorMax = Vector2.one;
                table.pivot = new Vector2(0.5f, 0.5f);
                table.offsetMin = new Vector2(16f, rowTop + PortraitBandGap);
                table.offsetMax = new Vector2(-16f, -(PortraitCommPodsTop + PortraitCommPodsHeight + PortraitBandGap));
                var pileSize = new Vector2(PortraitPileWidth, PortraitPileHeight);
                Bottom(drawPile, Vector2.zero, new Vector2(PortraitPileMargin, PortraitPileBottom), pileSize);
                Bottom(discardPile, Vector2.zero, new Vector2(PortraitPileMargin + PortraitPileWidth + PortraitPileGap, PortraitPileBottom), pileSize);
                Bottom(vault, new Vector2(0.5f, 0f), new Vector2(PortraitVaultCentreShift, PortraitPileBottom + 30f), new Vector2(112f, 104f));
                Bottom(endTurn, new Vector2(1f, 0f), new Vector2(-16f, PortraitPileBottom + 4f), new Vector2(152f, 120f));
                TopRight(moveLog, 16f, 350f, 360f, 42f);
                BottomStretch(hand, 16f, 6f, 16f, 316f);
            }
            else
            {
                // The orbit map: from under the Comm Pods to above the hand, between the piles on the left and the Vault on the right.
                Top(table, 320f, 240f, 320f, 510f);
                var pileSize = new Vector2(LandscapePileWidth, LandscapePileHeight);
                Bottom(drawPile, Vector2.zero, new Vector2(LandscapePileMargin, LandscapePileBottom), pileSize);
                Bottom(discardPile, Vector2.zero, new Vector2(LandscapePileMargin + LandscapePileWidth + LandscapePileGap, LandscapePileBottom), pileSize);
                Bottom(vault, new Vector2(1f, 0f), new Vector2(-36f, 544f), new Vector2(140f, 104f));
                Bottom(endTurn, new Vector2(1f, 0f), new Vector2(-24f, 40f), new Vector2(176f, 150f));
                TopRight(moveLog, 16f, 360f, 360f, 42f);
                BottomStretch(hand, 24f, 6f, 220f, 316f);
            }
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
