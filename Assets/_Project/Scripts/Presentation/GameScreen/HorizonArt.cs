using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace StarCartel.Presentation
{
    /// <summary>Replaceable Planet Horizon placeholders. A Sprite at Resources/GameArt/{name} overrides each fallback.</summary>
    public static class HorizonArt
    {
        private static readonly Dictionary<string, Sprite> Fallbacks = new Dictionary<string, Sprite>();

        public static Sprite Sprite(string name)
        {
            var replacement = Resources.Load<Sprite>("GameArt/" + name);
            if (replacement != null) return replacement;
            if (Fallbacks.TryGetValue(name, out var cached)) return cached;
            const int size = 256;
            var pixels = new Color[size * size];
            var star = new Vector2[10];
            for (var i = 0; i < star.Length; i++)
            {
                var angle = i * Mathf.PI / 5f;
                star[i] = new Vector2(Mathf.Sin(angle), Mathf.Cos(angle)) * (i % 2 == 0 ? 0.9f : 0.4f);
            }
            for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                var point = new Vector2((x + 0.5f) / size * 2f - 1f, (y + 0.5f) / size * 2f - 1f);
                var radius = point.magnitude;
                var ring = Mathf.Clamp01(1f - Mathf.Abs(radius - 0.82f) / 0.055f);
                var glow = Mathf.Clamp01(1f - Mathf.Abs(radius - 0.82f) / 0.18f) * 0.35f;
                Color colour;
                if (name == "complete-system-star")
                {
                    var inside = false;
                    for (var i = 0; i < star.Length; i++)
                    {
                        var a = star[i];
                        var b = star[(i + 1) % star.Length];
                        if ((a.y > point.y) != (b.y > point.y)
                            && point.x < (b.x - a.x) * (point.y - a.y) / (b.y - a.y) + a.x) inside = !inside;
                    }
                    colour = new Color(1f, 1f, 1f, inside ? 1f : 0f);
                }
                else if (name == "moon")
                {
                    var noise = Mathf.PerlinNoise(x / 21f, y / 21f);
                    colour = Color.Lerp(new Color(0.12f, 0.16f, 0.24f), new Color(0.38f, 0.43f, 0.52f), noise);
                    colour.a = Mathf.Clamp01((0.88f - radius) * size);
                }
                else if (name == "planet-rim")
                {
                    var edge = 0.55f - point.x * point.x * 0.4f;
                    var inside = edge - point.y;
                    colour = Color.Lerp(new Color(0.025f, 0.055f, 0.12f), new Color(0.12f, 0.55f, 0.62f), Mathf.Exp(-Mathf.Abs(inside) * 38f));
                    colour.a = Mathf.Clamp01(inside * size + 0.8f);
                }
                else
                {
                    colour = name == "warp-ring" ? new Color(0.18f, 0.9f, 0.77f) : new Color(0.48f, 0.42f, 1f);
                    colour.a = Mathf.Max(ring, glow);
                }
                pixels[y * size + x] = colour;
            }
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = name, hideFlags = HideFlags.HideAndDontSave };
            texture.SetPixels(pixels);
            texture.Apply();
            var sprite = UnityEngine.Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
            sprite.name = name;
            sprite.hideFlags = HideFlags.HideAndDontSave;
            Fallbacks[name] = sprite;
            return sprite;
        }

        public static Image Image(string name, Transform parent, string asset)
        {
            var image = Ui.Panel(name, parent, Color.white);
            image.gameObject.AddComponent<HorizonImage>().AssetName = asset;
            if (Application.isPlaying) image.sprite = Sprite(asset);
            image.type = UnityEngine.UI.Image.Type.Simple;
            return image;
        }
    }
}
