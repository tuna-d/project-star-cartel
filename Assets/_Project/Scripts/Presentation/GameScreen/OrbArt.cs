using UnityEngine;

namespace StarCartel.Presentation
{
    /// <summary>
    /// The images of the Player Orbs, as placeholders drawn in code. Final art drops in without a code change: a sprite
    /// named like the placeholder (<see cref="PlayerOrb"/>, <see cref="OrbitRing"/>, <see cref="PlanetDot"/>) in a Resources folder
    /// under <c>GameScreen/</c> replaces it. The list of images, sizes and formats is in <c>docs/art-list.md</c>.
    /// </summary>
    public static class OrbArt
    {
        public const string PlayerOrb = "PlayerOrb";
        public const string OrbitRing = "OrbitRing";
        public const string PlanetDot = "PlanetDot";

        private const string ResourceFolder = "GameScreen/";

        private static Sprite _orb;
        private static Sprite _ring;
        private static Sprite _dot;

        /// <summary>The body of a Player Orb, white so it can be tinted per seat; also the soft glow behind the active player's orb.</summary>
        public static Sprite Orb => _orb != null ? _orb : _orb = Override(PlayerOrb) ?? BuildOrb();

        /// <summary>The small orbit of a Planet Group: a thin ring, white so it can be tinted by its Star System.</summary>
        public static Sprite Ring => _ring != null ? _ring : _ring = Override(OrbitRing) ?? BuildRing();

        /// <summary>One Planet on an orbit, white so it can be tinted by its Star System.</summary>
        public static Sprite Dot => _dot != null ? _dot : _dot = Override(PlanetDot) ?? BuildDot();

        private static Sprite Override(string name) => Resources.Load<Sprite>(ResourceFolder + name);

        private static Sprite BuildOrb()
        {
            const int size = 128;
            var light = new Vector2(-0.35f, 0.4f);
            return Build(size, (x, y) =>
            {
                var r = Mathf.Sqrt(x * x + y * y);
                var edge = Mathf.Clamp01((0.96f - r) * size * 0.5f);
                var shade = Mathf.Clamp01(0.7f + 0.3f * (1f - Vector2.Distance(new Vector2(x, y), light) / 1.4f));
                return new Color(shade, shade, shade, edge);
            });
        }

        private static Sprite BuildRing()
        {
            const int size = 128;
            return Build(size, (x, y) =>
            {
                var r = Mathf.Sqrt(x * x + y * y);
                var outer = Mathf.Clamp01((0.97f - r) * size * 0.5f);
                var inner = Mathf.Clamp01((r - 0.9f) * size * 0.5f);
                return new Color(1f, 1f, 1f, Mathf.Min(outer, inner));
            });
        }

        private static Sprite BuildDot()
        {
            const int size = 32;
            return Build(size, (x, y) =>
            {
                var r = Mathf.Sqrt(x * x + y * y);
                return new Color(1f, 1f, 1f, Mathf.Clamp01((0.96f - r) * size * 0.5f));
            });
        }

        /// <summary>A square sprite whose pixels come from <paramref name="pixel"/>, given x and y from -1 to 1 across it.</summary>
        private static Sprite Build(int size, System.Func<float, float, Color> pixel)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave,
            };
            var colours = new Color[size * size];
            for (var j = 0; j < size; j++)
            for (var i = 0; i < size; i++)
                colours[j * size + i] = pixel((i + 0.5f) / size * 2f - 1f, (j + 0.5f) / size * 2f - 1f);
            texture.SetPixels(colours);
            texture.Apply();
            var sprite = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), size);
            sprite.hideFlags = HideFlags.HideAndDontSave;
            return sprite;
        }
    }
}
