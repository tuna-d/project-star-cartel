using UnityEngine;

namespace StarCartel.Presentation
{
    /// <summary>A crystal bubble placeholder; a serialized sprite replaces it without changing the renderer.</summary>
    public static class VaultCrystal
    {
        private static Sprite _placeholder;
        public static Sprite Placeholder => _placeholder != null ? _placeholder : _placeholder = Build();

        private static Sprite Build()
        {
            const int size = 128;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            { hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Bilinear };
            var pixels = new Color[size * size];
            for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                var point = new Vector2((x + 0.5f) / size * 2f - 1f, (y + 0.5f) / size * 2f - 1f);
                var radius = point.magnitude;
                var rim = Mathf.Clamp01((radius - 0.80f) * 10f);
                var colour = Color.Lerp(new Color(0.08f, 0.13f, 0.20f), Color.white, rim * 0.85f);
                colour.a = Mathf.Clamp01((1f - radius) * size);
                pixels[y * size + x] = colour;
            }
            texture.SetPixels(pixels);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0f, 0f, size, size), Vector2.one * 0.5f);
        }
    }
}
