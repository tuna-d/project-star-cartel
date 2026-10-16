using StarCartel.Interaction;
using UnityEngine;

namespace StarCartel.Presentation
{
    /// <summary>
    /// The places of the game screen's areas in each <see cref="ScreenLayout"/>: the scene holds one set of areas, and
    /// this puts them where the layout wants them. The Game scene builder lists the areas here and starts the scene in
    /// the landscape layout; <see cref="DeviceLayout"/> applies the layout for the device. All numbers are in the
    /// layout's canvas units (see <see cref="DeviceLayout.ReferenceResolution"/>), inside the safe area.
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

        private const float Margin = 24f;
        private const float VaultWidth = 180f;
        private const float PortraitMargin = 16f;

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
            TopStretch(opponents, Margin, 16f, Margin, 210f);
            TopStretch(middle, Margin, 238f, Margin, 96f);
            Place(pause, 24f, 24f, 48f, 48f);
            Place(turn, 88f, 12f, 602f, 40f);
            TopStretch(prompt, 88f, 54f, 300f, 30f);
            TopStretch(rejection, 1000f, 56f, 300f, 30f);
            Set(endTurn, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), Vector2.zero, Vector2.zero);
            endTurn.anchoredPosition = new Vector2(-24f, 0f);
            endTurn.sizeDelta = new Vector2(240f, 64f);

            Set(piles, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, Vector2.zero);
            piles.anchoredPosition = new Vector2(Margin, -346f);
            piles.sizeDelta = new Vector2(400f, 312f);
            Place(drawLabel, 0f, 0f, 110f, 28f);
            Place(drawPile, 23f, 32f, 64f, 90f);
            Place(discardLabel, 110f, 0f, 280f, 28f);
            Place(discardPile, 110f, 32f, 280f, 280f);

            Set(moveLog, new Vector2(0.5f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-10f, -346f - 128f), new Vector2(-Margin - VaultWidth - 16f - 24f, -346f));
            TopStretch(table, 440f, 486f, Margin + VaultWidth + 16f, 264f);
            Set(vault, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-Margin - VaultWidth, 12f), new Vector2(-Margin, -346f));
            Set(hand, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(Margin, 6f), new Vector2(-Margin - VaultWidth - 16f, 6f + 316f));
        }

        /// <summary>
        /// A phone held upright: the status bar on top with End Turn at its right, the opponents under it, the piles and
        /// the Move Log side by side, the Table with the Vault at its right taking the height that is left, and the hand
        /// along the bottom across the whole width.
        /// </summary>
        private void ApplyPortrait()
        {
            TopStretch(middle, PortraitMargin, 8f, PortraitMargin, 190f);
            Place(pause, 12f, 12f, 48f, 48f);
            Place(turn, 72f, 12f, 604f, 40f);
            TopStretch(prompt, 72f, 64f, 220f, 30f);
            TopStretch(rejection, 12f, 100f, 220f, 30f);
            Set(endTurn, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), Vector2.zero, Vector2.zero);
            endTurn.anchoredPosition = new Vector2(-12f, 16f);
            endTurn.sizeDelta = new Vector2(200f, 64f);

            TopStretch(opponents, PortraitMargin, 206f, PortraitMargin, 200f);

            Set(piles, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, Vector2.zero);
            piles.anchoredPosition = new Vector2(PortraitMargin, -414f);
            piles.sizeDelta = new Vector2(300f, 262f);
            Place(drawLabel, 0f, 0f, 110f, 28f);
            Place(drawPile, 23f, 32f, 64f, 90f);
            Place(discardLabel, 110f, 0f, 190f, 28f);
            Place(discardPile, 110f, 32f, 190f, 230f);
            TopStretch(moveLog, 332f, 414f, PortraitMargin, 262f);

            const float below = 684f;
            const float aboveHand = 332f;
            Set(table, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(PortraitMargin, aboveHand), new Vector2(-PortraitMargin - VaultWidth - 16f, -below));
            Set(vault, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-PortraitMargin - VaultWidth, aboveHand), new Vector2(-PortraitMargin, -below));
            Set(hand, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(PortraitMargin, 6f), new Vector2(-PortraitMargin, 6f + 316f));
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
