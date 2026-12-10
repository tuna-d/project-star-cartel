using StarCartel.Interaction;
using UnityEngine;

namespace StarCartel.Presentation
{
    /// <summary>
    /// Where the Action Summary card and the Turn Recap panel, which share a place, hang from the LOG pill. Portrait: right under
    /// the pill. Landscape: left of the pill and the Vault column, top level with the pill, since the Vault starts a little below
    /// the pill and a panel under it would cover the Vault dial; it may cover the right end of the Holo Floor instead.
    /// </summary>
    public static class LogPillSide
    {
        private const float GapBelowLogPill = 8f;

        /// <summary>The air between a panel and the right-hand column (the Vault and the LOG pill) it stands left of in landscape.</summary>
        public const float GapLeftOfColumn = 16f;

        /// <summary>
        /// The anchored position of a panel (anchor, pivot and corner at the top right of the pill's parent) under or beside the
        /// LOG pill <paramref name="moveLog"/>, given the right-hand column's <paramref name="vault"/> area (null for none) and
        /// the <paramref name="margin"/> kept from the screen's right edge.
        /// </summary>
        public static Vector2 Position(RectTransform moveLog, RectTransform vault, float margin)
        {
            var parent = (RectTransform)moveLog.parent;
            var landscape = DeviceLayout.LayoutOf(moveLog, parent.rect.width, parent.rect.height) == ScreenLayout.Landscape;
            if (!landscape) return new Vector2(-margin, moveLog.anchoredPosition.y - moveLog.rect.height - GapBelowLogPill);

            var left = LeftEdgeIn(parent, moveLog);
            if (vault != null && vault.gameObject.activeInHierarchy) left = Mathf.Min(left, LeftEdgeIn(parent, vault));
            return new Vector2(left - parent.rect.xMax - GapLeftOfColumn, moveLog.anchoredPosition.y);
        }

        private static float LeftEdgeIn(RectTransform space, RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            return space.InverseTransformPoint(corners[0]).x;
        }
    }
}
