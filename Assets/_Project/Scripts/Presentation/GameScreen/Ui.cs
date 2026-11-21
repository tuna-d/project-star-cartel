using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StarCartel.Presentation
{
    /// <summary>Small helpers for building uGUI elements in code, placed in top-left based coordinates.</summary>
    public static class Ui
    {
        public static RectTransform Rect(string name, Transform parent, params System.Type[] components)
        {
            var go = new GameObject(name, typeof(RectTransform));
            foreach (var component in components) go.AddComponent(component);
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        private static readonly Vector3[] WorldCorners = new Vector3[4];

        /// <summary>The box that <paramref name="rect"/> covers, in the local coordinates of <paramref name="space"/> (y grows upward).</summary>
        public static UnityEngine.Rect BoundsIn(RectTransform space, RectTransform rect)
        {
            rect.GetWorldCorners(WorldCorners);
            var min = new Vector2(float.MaxValue, float.MaxValue);
            var max = new Vector2(float.MinValue, float.MinValue);
            foreach (var corner in WorldCorners)
            {
                var local = (Vector2)space.InverseTransformPoint(corner);
                min = Vector2.Min(min, local);
                max = Vector2.Max(max, local);
            }
            return UnityEngine.Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        /// <summary>
        /// Anchors <paramref name="rect"/> to its parent's top-left corner at (<paramref name="x"/>, <paramref name="y"/>) going right and down.
        /// A text is never made shorter than its line: <see cref="Text"/> ends a line that is cut off with an ellipsis, so a
        /// rect even slightly lower than the line (the Crystal sprite makes the line taller than the font alone) hides the whole text.
        /// An auto-sized text is left alone: it already fits its rect, and its preferred line is measured at its largest size.
        /// </summary>
        public static RectTransform Place(RectTransform rect, float x, float y, float width, float height)
        {
            if (rect.TryGetComponent<TMP_Text>(out var text) && text.textWrappingMode == TextWrappingModes.NoWrap
                && (!text.enableAutoSizing || rect.TryGetComponent<ScaledText>(out _)))
                height = Mathf.Max(height, Mathf.Ceil(text.GetPreferredValues(text.text, width, 0f).y));
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
            return rect;
        }

        /// <summary>Marks a text <see cref="Text"/> sized between its normal and its scaled size to fit its rect (Text Size above 100 %).</summary>
        private sealed class ScaledText : MonoBehaviour
        {
        }

        /// <summary>Stretches <paramref name="rect"/> over its parent, inset by the given margins.</summary>
        public static RectTransform Stretch(RectTransform rect, float left = 0f, float top = 0f, float right = 0f, float bottom = 0f)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(left, bottom);
            rect.offsetMax = new Vector2(-right, -top);
            return rect;
        }

        /// <summary>Anchors <paramref name="rect"/> to the middle of its parent, <paramref name="share"/> of its width and height, no offsets.</summary>
        public static RectTransform CentreShare(RectTransform rect, float share)
        {
            rect.anchorMin = new Vector2(0.5f - share / 2f, 0.5f - share / 2f);
            rect.anchorMax = new Vector2(0.5f + share / 2f, 0.5f + share / 2f);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        /// <summary>A plain or rounded (with <paramref name="sprite"/>, sliced) coloured panel that does not catch clicks.</summary>
        public static Image Panel(string name, Transform parent, Color colour, Sprite sprite = null)
        {
            var image = Rect(name, parent, typeof(Image)).GetComponent<Image>();
            image.color = colour;
            image.raycastTarget = false;
            if (sprite != null)
            {
                image.sprite = sprite;
                image.type = Image.Type.Sliced;
            }
            return image;
        }

        /// <summary>
        /// A text of an interface element: <paramref name="size"/> is drawn at the player's Text Size (see
        /// <see cref="Tokens.Type.Scaled"/>) unless <paramref name="scaled"/> is false, which is for text that belongs to a card face.
        /// </summary>
        public static TextMeshProUGUI Text(string name, Transform parent, TMP_FontAsset font, float size, Color colour,
            TextAlignmentOptions alignment, string text = "", bool scaled = true)
        {
            var tmp = Rect(name, parent, typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            tmp.font = font;
            tmp.fontSize = scaled ? Tokens.Type.Scaled(size) : size;
            // At a larger Text Size the text takes the largest size up to its scaled one that its rect holds, and never less
            // than its normal size: layouts made for 100 % keep their room.
            if (scaled && Tokens.Type.UserScale > 1f)
            {
                tmp.enableAutoSizing = true;
                tmp.fontSizeMin = size;
                tmp.fontSizeMax = tmp.fontSize;
                tmp.gameObject.AddComponent<ScaledText>();
            }
            tmp.color = colour;
            tmp.alignment = alignment;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.overflowMode = TextOverflowModes.Ellipsis;
            tmp.raycastTarget = false;
            tmp.text = text;
            return tmp;
        }

        /// <summary>Centres the glyphs vertically on the pill after their layout boxes have been placed.</summary>
        public static void CentrePillText(TMP_Text text, RectTransform pill)
        {
            var rect = text.rectTransform;
            var centre = rect.InverseTransformPoint(pill.TransformPoint(pill.rect.center)).y;
            var offset = centre - rect.rect.center.y;
            var margin = text.margin;
            // Equal and opposite margins move the midline without changing the height available to auto-sizing.
            text.margin = new Vector4(margin.x, -offset, margin.z, offset);
            text.verticalAlignment = VerticalAlignmentOptions.Geometry;
        }

        /// <summary>A rounded button with a centred label; <paramref name="clicked"/> runs on click while it is interactable.</summary>
        public static Button Button(string name, Transform parent, TMP_FontAsset font, float fontSize, string label,
            Color colour, Color labelColour, Sprite sprite, UnityEngine.Events.UnityAction clicked, bool interactable = true)
        {
            var image = Panel(name, parent, colour, sprite);
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.interactable = interactable;
            if (clicked != null) button.onClick.AddListener(clicked);

            var text = Text("Label", image.transform, font, fontSize, labelColour, TextAlignmentOptions.Center, label);
            Stretch(text.rectTransform, 8f, 0f, 8f, 0f);
            return button;
        }

        /// <summary>
        /// Stretches <paramref name="rect"/> over the whole screen (its root canvas), even when its parent covers only the safe
        /// area: a backdrop reaches under the notch while the controls on it stay inside the safe area.
        /// </summary>
        public static RectTransform StretchOverScreen(RectTransform rect)
        {
            Stretch(rect);
            var parent = (RectTransform)rect.parent;
            var canvas = (RectTransform)parent.GetComponentInParent<Canvas>().rootCanvas.transform;
            var min = (Vector2)parent.InverseTransformPoint(canvas.TransformPoint(canvas.rect.min));
            var max = (Vector2)parent.InverseTransformPoint(canvas.TransformPoint(canvas.rect.max));
            rect.offsetMin = min - parent.rect.min;
            rect.offsetMax = max - parent.rect.max;
            return rect;
        }

        /// <summary>A dimmed layer over the whole screen that keeps clicks from what lies behind, for a menu over a screen.</summary>
        public static Image Backdrop(Transform parent)
        {
            var backdrop = Panel("Backdrop", parent, Tokens.Colors.Overlay);
            backdrop.raycastTarget = true;
            StretchOverScreen(backdrop.rectTransform);
            return backdrop;
        }

        /// <summary>A rounded panel of the given size in the middle of <paramref name="parent"/>, catching clicks.</summary>
        public static RectTransform Centred(string name, RectTransform parent, Color colour, Sprite sprite, float width, float height)
        {
            var panel = Panel(name, parent, colour, sprite);
            panel.raycastTarget = true;
            return Place(panel.rectTransform, (parent.rect.width - width) / 2f, (parent.rect.height - height) / 2f, width, height);
        }

        /// <summary>
        /// Gives <paramref name="target"/> a Canvas of its own that sorts at <paramref name="sortingOrder"/> among the screen's
        /// Canvases (the screen's own is 0), so what changes inside it rebuilds only that Canvas. It has no raycaster: add a
        /// <see cref="UnityEngine.UI.GraphicRaycaster"/> only if something in it must catch clicks.
        /// </summary>
        public static Canvas OwnCanvas(GameObject target, int sortingOrder)
        {
            var canvas = target.GetComponent<Canvas>();
            if (canvas == null) canvas = target.AddComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = sortingOrder;
            return canvas;
        }

        /// <summary>Destroys every child of <paramref name="parent"/>.</summary>
        public static void Clear(Transform parent, Transform keep = null)
        {
            for (var i = parent.childCount - 1; i >= 0; i--)
            {
                if (parent.GetChild(i) == keep) continue;
                var child = parent.GetChild(i).gameObject;
                child.SetActive(false);
                if (Application.isPlaying) Object.Destroy(child);
                else Object.DestroyImmediate(child);
            }
        }
    }
}
