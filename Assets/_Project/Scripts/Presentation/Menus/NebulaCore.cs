using UnityEngine;
using UnityEngine.UI;

namespace StarCartel.Presentation
{
    /// <summary>
    /// The nebula core of the main menu (mockup index21, main menu option D): a bright core on the right of the sky with a twin
    /// pair of stars in it, drawn as the mid layer of the key art in place of the old ringed planet. The core is a generated
    /// soft gradient and the stars are glow sprites, so there are no new image files. The stars breathe slowly; Reduce Motion
    /// holds them still.
    /// </summary>
    public sealed class NebulaCore : MonoBehaviour
    {
        public const string CoreSpriteName = "menu.core";

        private static readonly Vector2 CoreCentre = new Vector2(1630f, 570f);
        private const float CoreReach = 420f;
        private const float MockupWidth = 1920f;
        private const float MockupHeight = 1080f;

        /// <summary>The key art layer is wider than the view it was drawn for; the mockup's view lies in its middle.</summary>
        private static readonly float ViewShare = MenuKeyArt.ViewSize.x / MenuKeyArt.LayerSize.x;

        private struct Star
        {
            public RectTransform Halo;
            public float Phase;
        }

        // The generated pictures are made once and kept (the menu is built again whenever a page opens or the window resizes).
        private static Sprite _core, _glow;
        private Sprite _glowSprite;
        private readonly Star[] _stars = new Star[2];

        private static readonly (float, Color)[] Stops =
        {
            (0f, new Color(1f, 1f, 1f, 0.95f)),
            (0.03f / 0.66f, new Color(1f, 0.745f, 0.94f, 0.7f)),
            (0.14f / 0.66f, new Color(0.886f, 0.294f, 0.847f, 0.45f)),
            (0.30f / 0.66f, new Color(0.431f, 0.235f, 0.863f, 0.3f)),
            (0.46f / 0.66f, new Color(0.184f, 0.902f, 0.769f, 0.12f)),
            (1f, new Color(0.184f, 0.902f, 0.769f, 0f)),
        };

        /// <summary>The soft colour of the core at <paramref name="r"/> (0 at its centre, 1 where it fades out): white, pink, magenta, violet, teal, clear.</summary>
        public static Color CoreColour(float r)
        {
            r = Mathf.Clamp01(r);
            var stops = Stops;
            for (var i = 1; i < stops.Length; i++)
            {
                if (r > stops[i].Item1) continue;
                var t = Mathf.InverseLerp(stops[i - 1].Item1, stops[i].Item1, r);
                return Color.Lerp(stops[i - 1].Item2, stops[i].Item2, t);
            }
            return stops[stops.Length - 1].Item2;
        }

        /// <summary>The mid layer: the core glow on a transparent layer the shape of the key art, centred where the mockup has it.</summary>
        public static Sprite CoreSprite()
        {
            if (_core != null) return _core;
            const int width = 640, height = 360;
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false) { name = CoreSpriteName, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var centre = LayerShare(CoreCentre);
            var reach = CoreReach / MockupWidth * ViewShare * width;
            var pixels = new Color[width * height];
            for (var y = 0; y < height; y++)
                for (var x = 0; x < width; x++)
                {
                    var dx = x + 0.5f - centre.x * width;
                    var dy = y + 0.5f - centre.y * height;
                    pixels[y * width + x] = CoreColour(Mathf.Sqrt(dx * dx + dy * dy) / reach);
                }
            texture.SetPixels(pixels);
            texture.Apply(false, true);
            var sprite = Sprite.Create(texture, new Rect(0f, 0f, width, height), new Vector2(0.5f, 0.5f));
            sprite.name = CoreSpriteName;
            texture.hideFlags = sprite.hideFlags = HideFlags.DontUnloadUnusedAsset;
            return _core = sprite;
        }

        /// <summary>A mockup position (1920 x 1080, y down) as a share of the key art layer (0 to 1 from its bottom-left).</summary>
        private static Vector2 LayerShare(Vector2 mockup)
        {
            var margin = (1f - ViewShare) / 2f;
            return new Vector2(margin + mockup.x / MockupWidth * ViewShare, margin + (1f - mockup.y / MockupHeight) * ViewShare);
        }

        private static Sprite GlowSprite()
        {
            if (_glow != null) return _glow;
            var texture = new Texture2D(128, 128, TextureFormat.RGBA32, false) { name = "Star glow", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var pixels = new Color[128 * 128];
            for (var y = 0; y < 128; y++)
                for (var x = 0; x < 128; x++)
                {
                    var r = Mathf.Sqrt(Mathf.Pow((x + 0.5f - 64f) / 64f, 2f) + Mathf.Pow((y + 0.5f - 64f) / 64f, 2f));
                    pixels[y * 128 + x] = new Color(1f, 1f, 1f, Mathf.Pow(Mathf.Clamp01(1f - r), 2.2f));
                }
            texture.SetPixels(pixels);
            texture.Apply(false, true);
            var sprite = Sprite.Create(texture, new Rect(0f, 0f, 128f, 128f), new Vector2(0.5f, 0.5f));
            texture.hideFlags = sprite.hideFlags = HideFlags.DontUnloadUnusedAsset;
            return _glow = sprite;
        }

        /// <summary>Lays the twin stars over the mid layer this sits on.</summary>
        public void Build()
        {
            _glowSprite = GlowSprite();
            var layer = (RectTransform)transform;
            var unit = layer.rect.width * ViewShare / MockupWidth;
            _stars[0] = MakeStar("Twin star 1", layer, LayerShare(new Vector2(1595f, 505f)), 70f * unit, new Color(1f, 0.84f, 0.98f), 0f);
            _stars[1] = MakeStar("Twin star 2", layer, LayerShare(new Vector2(1720f, 580f)), 40f * unit, new Color(0.78f, 0.96f, 1f), 1.7f);
        }

        private Star MakeStar(string name, RectTransform layer, Vector2 share, float size, Color halo, float phase)
        {
            var star = Ui.Rect(name, layer);
            star.anchorMin = star.anchorMax = share;
            star.pivot = new Vector2(0.5f, 0.5f);
            star.anchoredPosition = Vector2.zero;
            star.sizeDelta = Vector2.zero;
            var glow = Piece("Halo", star, halo, size * 7f, 0.9f);
            Piece("Disc", star, Color.white, size * 1.6f, 1f);
            return new Star { Halo = glow, Phase = phase };
        }

        private RectTransform Piece(string name, RectTransform parent, Color colour, float size, float alpha)
        {
            colour.a = alpha;
            var image = Ui.Panel(name, parent, colour, _glowSprite);
            image.type = Image.Type.Simple;
            var rect = image.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(size, size);
            return rect;
        }

        private void Update()
        {
            var still = GameLaunch.Settings.ReduceMotion;
            foreach (var star in _stars)
            {
                if (star.Halo == null) continue;
                var pulse = still ? 1f : 1f + 0.07f * Mathf.Sin(Time.unscaledTime * 0.9f + star.Phase);
                star.Halo.localScale = new Vector3(pulse, pulse, 1f);
            }
        }
    }
}
