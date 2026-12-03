using System.Collections.Generic;
using System.Linq;
using StarCartel.Presentation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StarCartel.Tests
{
    /// <summary>
    /// Whether a text of the game screen can be read by a player, not only whether it was written: drawn, opaque enough, big
    /// enough, inside the screen and with nothing drawn over it.
    /// </summary>
    public static class OnScreenText
    {
        /// <summary>The smallest font size, in canvas units, a player can read on a phone.</summary>
        public const float MinimumSize = 12f;

        /// <summary>Why <paramref name="text"/> cannot be read, or null when it can.</summary>
        public static string WhyUnreadable(TMP_Text text, RectTransform screen)
        {
            if (text == null) return "there is no text";
            if (!text.isActiveAndEnabled) return "it is inactive or disabled";
            if (text.color.a < 0.5f || text.alpha < 0.5f) return $"it is nearly transparent (alpha {text.color.a:0.00}/{text.alpha:0.00})";
            if (text.fontSize < MinimumSize) return $"its font size is {text.fontSize}";
            if (string.IsNullOrWhiteSpace(text.text)) return "it is empty";
            text.ForceMeshUpdate();
            if (text.textInfo.characterCount == 0) return $"it has no glyphs (font {(text.font != null ? text.font.name : "null")}, text \"{text.text}\", sprite asset {(text.spriteAsset != null ? text.spriteAsset.name : "null")}, rect {text.rectTransform.rect})";
            var visible = text.textInfo.characterInfo.Take(text.textInfo.characterCount).Count(c => c.isVisible);
            if (visible == 0) return "none of its characters is drawn (missing glyphs?)";

            var corners = new Vector3[4];
            text.rectTransform.GetWorldCorners(corners);
            var local = corners.Select(c => (Vector2)screen.InverseTransformPoint(c)).ToArray();
            var rect = Rect.MinMaxRect(local.Min(c => c.x), local.Min(c => c.y), local.Max(c => c.x), local.Max(c => c.y));
            if (rect.width < 1f || rect.height < 1f) return $"its rect is {rect.width}x{rect.height}";
            if (rect.xMin < screen.rect.xMin - 1f || rect.xMax > screen.rect.xMax + 1f
                || rect.yMin < screen.rect.yMin - 1f || rect.yMax > screen.rect.yMax + 1f)
                return $"it lies outside the screen: {rect} within {screen.rect}";

            var cover = Coverer(text);
            return cover == null ? null : $"it is covered by {cover}";
        }

        /// <summary>The first graphic drawn over the middle of <paramref name="text"/>, or null.</summary>
        private static string Coverer(TMP_Text text)
        {
            var canvas = text.canvas.rootCanvas;
            // The middle of the glyphs, not of the rect: a text that fills only the start of a wide box is read where it is drawn.
            var centre = text.transform.TransformPoint(text.textBounds.center);
            var seen = false;
            foreach (var graphic in canvas.GetComponentsInChildren<Graphic>(false))
            {
                if (graphic == text) { seen = true; continue; }
                // A card's edge mesh draws only a thin band along the outline: its rect says nothing about the card's middle.
                if (!seen || !graphic.isActiveAndEnabled || graphic is TMP_SubMeshUI || graphic is CardEdge) continue;
                if (graphic.canvasRenderer.cull || graphic.canvasRenderer.GetInheritedAlpha() * graphic.color.a < 0.2f) continue;
                if (graphic.transform.IsChildOf(text.transform)) continue;
                // A rim's soft glow and the sheen band are haze with a large rect, not a surface laid over the text.
                if (graphic.name is ScreenRenderer.RimGlowName or "Sheen band") continue;
                var local = graphic.rectTransform.InverseTransformPoint(centre);
                if (!graphic.rectTransform.rect.Contains(local)) continue;
                return $"{PathOf(graphic.transform)} (alpha {graphic.color.a:0.00})";
            }
            return null;
        }

        private static string PathOf(Transform t)
        {
            var names = new List<string>();
            for (; t != null; t = t.parent) names.Add(t.name);
            names.Reverse();
            return string.Join("/", names.Skip(Mathf.Max(0, names.Count - 5)));
        }
    }
}
