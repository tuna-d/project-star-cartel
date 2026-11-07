using UnityEngine;
using UnityEngine.UI;

namespace StarCartel.Presentation
{
    /// <summary>A small padlock drawn from a few rects, as the fonts have none: the sign of a control that cannot be used now.</summary>
    public static class LockGlyph
    {
        /// <summary>A padlock <paramref name="size"/> wide in <paramref name="colour"/> under <paramref name="parent"/>, centred on the left of it.</summary>
        public static RectTransform Create(Transform parent, Color colour, float size)
        {
            var root = Ui.Rect("Lock", parent);
            root.anchorMin = root.anchorMax = new Vector2(0f, 0.5f);
            root.pivot = new Vector2(0f, 0.5f);
            root.sizeDelta = new Vector2(size, size);
            Part(root, colour, 0.1f, 0.05f, 0.9f, 0.55f);   // body
            Part(root, colour, 0.22f, 0.55f, 0.36f, 0.95f); // shackle, left side
            Part(root, colour, 0.64f, 0.55f, 0.78f, 0.95f); // shackle, right side
            Part(root, colour, 0.22f, 0.83f, 0.78f, 0.95f); // shackle, top
            return root;
        }

        private static void Part(RectTransform root, Color colour, float left, float bottom, float right, float top)
        {
            var part = Ui.Panel("Part", root, colour).rectTransform;
            part.anchorMin = new Vector2(left, bottom);
            part.anchorMax = new Vector2(right, top);
            part.offsetMin = part.offsetMax = Vector2.zero;
        }
    }
}
