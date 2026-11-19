using UnityEngine;
using UnityEngine.UI;

namespace StarCartel.Presentation
{
    /// <summary>
    /// The soft dark band behind the HUD text (turn heading, PLAYS LEFT, status line and SYSTEMS): about 78 % opaque with feathered
    /// edges, only as wide as the text. Sky Traffic flies behind it, so a passing ship never breaks up the text.
    /// </summary>
    public static class HudBand
    {
        public const string Name = "HUD band";

        /// <summary>How opaque the band is at its middle.</summary>
        public const float Opacity = 0.78f;

        /// <summary>How far the band reaches past the text on each side, edge feather included.</summary>
        public const float HorizontalMargin = 28f;
        public const float VerticalMargin = 12f;

        private const int Size = 64;
        private const int Border = 24;
        private static Sprite _sprite;

        /// <summary>A square that clears from solid to transparent over its border, to be drawn sliced.</summary>
        public static Sprite Sprite()
        {
            if (_sprite != null) return _sprite;
            var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            for (var y = 0; y < Size; y++)
                for (var x = 0; x < Size; x++)
                {
                    var edge = Mathf.Min(Mathf.Min(x, Size - 1 - x), Mathf.Min(y, Size - 1 - y)) + 0.5f;
                    var alpha = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(edge / Border));
                    texture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            texture.Apply();
            _sprite = UnityEngine.Sprite.Create(texture, new Rect(0f, 0f, Size, Size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect,
                new Vector4(Border, Border, Border, Border));
            _sprite.hideFlags = HideFlags.HideAndDontSave;
            return _sprite;
        }

        /// <summary>The band under <paramref name="parent"/>, behind its other children; created on first use.</summary>
        public static Image In(RectTransform parent)
        {
            var existing = parent.Find(Name);
            if (existing != null) return existing.GetComponent<Image>();
            var image = Ui.Panel(Name, parent, new Color(0.039f, 0.055f, 0.102f, Opacity), Sprite());
            image.transform.SetAsFirstSibling();
            var rect = image.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 1f);
            return image;
        }

        /// <summary>Spreads the band over <paramref name="texts"/>, those of them that are showing, plus the margins.</summary>
        public static void Fit(Image band, params RectTransform[] texts)
        {
            var parent = (RectTransform)band.rectTransform.parent;
            var min = new Vector2(float.MaxValue, float.MaxValue);
            var max = new Vector2(float.MinValue, float.MinValue);
            var corners = new Vector3[4];
            foreach (var text in texts)
            {
                if (text == null || !text.gameObject.activeInHierarchy) continue;
                text.GetWorldCorners(corners);
                foreach (var corner in corners)
                {
                    var local = (Vector2)parent.InverseTransformPoint(corner);
                    min = Vector2.Min(min, local);
                    max = Vector2.Max(max, local);
                }
            }
            band.enabled = min.x <= max.x;
            if (!band.enabled) return;
            var rect = band.rectTransform;
            var top = new Vector2(parent.rect.center.x, parent.rect.yMax);
            rect.sizeDelta = new Vector2(max.x - min.x + 2f * HorizontalMargin, max.y - min.y + 2f * VerticalMargin);
            rect.anchoredPosition = new Vector2((min.x + max.x) / 2f - top.x, max.y + VerticalMargin - top.y);
        }
    }
}
