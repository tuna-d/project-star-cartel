using UnityEngine;
using UnityEngine.UI;

namespace StarCartel.Presentation
{
    /// <summary>The shared smooth padlock: the sign of a control that cannot be used now.</summary>
    public static class LockGlyph
    {
        /// <summary>A padlock <paramref name="size"/> wide in <paramref name="colour"/> under <paramref name="parent"/>, centred on the left of it.</summary>
        public static RectTransform Create(Transform parent, Color colour, float size)
        {
            var root = Ui.Rect("Lock", parent);
            root.anchorMin = root.anchorMax = new Vector2(0f, 0.5f);
            root.pivot = new Vector2(0f, 0.5f);
            root.sizeDelta = new Vector2(size, size);
            var image = root.gameObject.AddComponent<Image>();
            image.sprite = Surfaces.Padlock;
            image.color = colour;
            image.raycastTarget = false;
            return root;
        }

    }
}
