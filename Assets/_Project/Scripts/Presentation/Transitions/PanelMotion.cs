using PrimeTween;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StarCartel.Presentation
{
    /// <summary>
    /// The short open and close transitions of the panels laid over a screen (Settings, How to Play, the pause menu). A page is
    /// a stretched rectangle holding a dimmed <c>Backdrop</c> and the panel(s) over it. Opening fades the page in while the
    /// panel grows from <see cref="Tokens.Motion.PanelScaleFrom"/>; closing turns the page into a lifeless "ghost" (no clicks,
    /// no text) that fades out and removes itself, while the screen underneath is already back in charge. Timed on the
    /// unscaled clock: the pause menu opens while game time is stopped.
    /// </summary>
    public static class PanelMotion
    {
        public const float OpenDuration = Tokens.Motion.PanelOpenDuration;
        public const float CloseDuration = Tokens.Motion.PanelCloseDuration;

        /// <summary>The name of a page that is fading out.</summary>
        public const string ClosingName = "Closing";

        private const string BackdropName = "Backdrop";

        /// <summary>Fades <paramref name="page"/> in, its panel growing to full size.</summary>
        public static void Open(RectTransform page, bool fade = true)
        {
            var group = Group(page);
            CentrePivots(page);
            if (fade)
            {
                group.alpha = 0f;
                Tween.Alpha(group, 0f, 1f, OpenDuration, Ease.OutCubic, useUnscaledTime: true);
            }
            foreach (var panel in Panels(page))
                Tween.Scale(panel, Vector3.one * Tokens.Motion.PanelScaleFrom, Vector3.one, OpenDuration, Ease.OutCubic, useUnscaledTime: true);
        }

        /// <summary>
        /// Turns <paramref name="page"/> into a ghost fading out over its siblings, and returns it so the screen can keep it when it
        /// clears and rebuilds what it shows (see <see cref="Ui.Clear"/>). Call <see cref="Ui.Clear"/> with it as
        /// <c>keep</c>, then put it on top with <c>SetAsLastSibling</c>.
        /// </summary>
        public static RectTransform Close(RectTransform page)
        {
            page.name = ClosingName;
            var group = Group(page);
            group.blocksRaycasts = false;
            group.interactable = false;
            // Nothing in a closing page can be used or read as the screen's own: no clicks, no text.
            foreach (var selectable in page.GetComponentsInChildren<Selectable>(true)) Object.Destroy(selectable);
            foreach (var graphic in page.GetComponentsInChildren<Graphic>(true))
            {
                graphic.raycastTarget = false;
                if (graphic is TMP_Text) graphic.enabled = false;
            }

            CentrePivots(page);
            var ghost = page.gameObject.AddComponent<PanelGhost>();
            ghost.Begin(group, Panels(page));
            return page;
        }

        private static CanvasGroup Group(RectTransform page) =>
            page.TryGetComponent<CanvasGroup>(out var group) ? group : page.gameObject.AddComponent<CanvasGroup>();

        /// <summary>The panels over the backdrop.</summary>
        private static System.Collections.Generic.IEnumerable<RectTransform> Panels(RectTransform page)
        {
            foreach (RectTransform child in page)
                if (child.name != BackdropName) yield return child;
        }

        /// <summary>
        /// Panels are placed from their top-left corner; scaling them would pull them towards it. Moves each pivot to the middle
        /// without moving the panel.
        /// </summary>
        private static void CentrePivots(RectTransform page)
        {
            foreach (var panel in Panels(page))
            {
                if (panel.pivot == new Vector2(0.5f, 0.5f)) continue;
                var shift = Vector2.Scale(panel.rect.size, new Vector2(0.5f, 0.5f) - panel.pivot);
                panel.pivot = new Vector2(0.5f, 0.5f);
                panel.anchoredPosition += shift;
            }
        }

        /// <summary>A closing page: fades out, then removes itself. Stops its tweens if it is destroyed first (a scene change).</summary>
        private sealed class PanelGhost : MonoBehaviour
        {
            private Sequence _sequence;

            public void Begin(CanvasGroup group, System.Collections.Generic.IEnumerable<RectTransform> panels)
            {
                _sequence = Sequence.Create(useUnscaledTime: true)
                    .Group(Tween.Alpha(group, group.alpha, 0f, CloseDuration, Ease.InCubic, useUnscaledTime: true));
                foreach (var panel in panels)
                    _sequence.Group(Tween.Scale(panel, Vector3.one, Vector3.one * Tokens.Motion.PanelScaleFrom, CloseDuration, Ease.InCubic, useUnscaledTime: true));
                _sequence.OnComplete(() => Destroy(gameObject), warnIfTargetDestroyed: false);
            }

            private void OnDestroy()
            {
                if (_sequence.isAlive) _sequence.Stop();
            }
        }
    }
}
