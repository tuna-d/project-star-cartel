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
        [SerializeField] private RectTransform drawLabel;
        [SerializeField] private RectTransform drawPile;
        [SerializeField] private RectTransform discardLabel;
        [SerializeField] private RectTransform discardPile;
        [SerializeField] private RectTransform moveLog;
        [SerializeField] private RectTransform table;
        [SerializeField] private RectTransform vault;
        [SerializeField] private RectTransform hand;

        /// <summary>The portrait stack, top to bottom: the Comm Pods, the band for the Orbit Rail, the portal / Vault / moon row, the End Turn control and the hand.</summary>
        private const float PortraitCommPodsTop = 16f;
        private const float PortraitCommPodsHeight = 210f;
        private const float PortraitPortalRowBottom = 456f;
        private const float PortraitPortalSize = 104f;
        private const float PortraitLabelGap = 4f;
        private const float PortraitLabelHeight = 28f;

        /// <summary>The air between the Rail's band and the Comm Pods above it and the portal row below it.</summary>
        private const float PortraitBandGap = 10f;

        public RectTransform[] All => new[]
        {
            opponents, middle, pause, turn, prompt, rejection, endTurn, piles, moveLog, table, vault, hand,
        };

        public void Apply(ScreenLayout layout)
        {
            var portrait = layout == ScreenLayout.Portrait;
            Ui.Stretch(piles);
            Top(opponents, 16f, portrait ? PortraitCommPodsTop : 16f, 16f, PortraitCommPodsHeight);
            Top(middle, 16f, portrait ? 234f : 240f, 16f, 140f);
            Ui.Place(pause, 16f, portrait ? 350f : 252f, 48f, 48f);
            BannerRow(turn, middle.Find("Plays") as RectTransform, portrait ? 420f : 620f, 66f, 12f, 40f);
            BannerRow(prompt, middle.Find("Systems count") as RectTransform, portrait ? 300f : 450f, 160f, 56f, 30f);
            Top(rejection, 64f, 108f, 64f, 26f);

            if (portrait)
            {
                // The band between the bottom of the Comm Pods and the top of the portal row; the rail centres itself in it.
                var portalRowTop = PortraitPortalRowBottom + PortraitPortalSize;
                var labelBottom = portalRowTop + PortraitLabelGap;
                table.anchorMin = Vector2.zero;
                table.anchorMax = Vector2.one;
                table.pivot = new Vector2(0.5f, 0.5f);
                table.offsetMin = new Vector2(16f, portalRowTop + PortraitBandGap);
                table.offsetMax = new Vector2(-16f, -(PortraitCommPodsTop + PortraitCommPodsHeight + PortraitBandGap + 160f));
                Bottom(drawPile, new Vector2(0f, 0f), new Vector2(32f, PortraitPortalRowBottom), new Vector2(PortraitPortalSize, PortraitPortalSize));
                Bottom(drawLabel, new Vector2(0f, 0f), new Vector2(20f, labelBottom), new Vector2(128f, PortraitLabelHeight));
                Bottom(discardPile, new Vector2(1f, 0f), new Vector2(-32f, PortraitPortalRowBottom), new Vector2(PortraitPortalSize, PortraitPortalSize));
                Bottom(discardLabel, new Vector2(1f, 0f), new Vector2(-20f, labelBottom), new Vector2(128f, PortraitLabelHeight));
                Bottom(vault, new Vector2(0.5f, 0f), new Vector2(0f, PortraitPortalRowBottom), new Vector2(112f, PortraitPortalSize));
                Bottom(endTurn, new Vector2(1f, 0f), new Vector2(-16f, 324f), new Vector2(152f, 120f));
                TopRight(moveLog, 16f, 16f, 64f, 64f);
                BottomStretch(hand, 16f, 6f, 16f, 316f);
            }
            else
            {
                Top(table, 220f, 422f, 220f, 260f);
                Bottom(drawPile, Vector2.zero, new Vector2(36f, 356f), new Vector2(140f, 140f));
                Bottom(drawLabel, Vector2.zero, new Vector2(36f, 500f), new Vector2(140f, 28f));
                Bottom(discardPile, new Vector2(1f, 0f), new Vector2(-36f, 356f), new Vector2(140f, 140f));
                Bottom(discardLabel, new Vector2(1f, 0f), new Vector2(-36f, 500f), new Vector2(140f, 28f));
                Bottom(vault, new Vector2(1f, 0f), new Vector2(-36f, 544f), new Vector2(140f, 104f));
                Bottom(endTurn, new Vector2(1f, 0f), new Vector2(-24f, 40f), new Vector2(176f, 150f));
                Ui.Place(moveLog, 32f, 400f, 64f, 64f);
                BottomStretch(hand, 24f, 6f, 220f, 316f);
            }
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
