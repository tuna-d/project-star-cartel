using UnityEngine;

namespace StarCartel.Presentation
{
    /// <summary>
    /// The Holo Arcade surfaces, generated in code so no image assets are needed and the web build stays light: the table
    /// backdrop with a layer of stars, the Star Cartel card back, the glass panel and the plain white shapes (disc, rings
    /// and star) the screen tints. Each is built once, in a few thousand pixels, and cached.
    /// </summary>
    public static class Surfaces
    {
        private const int StarSize = 256;
        private const int BackWidth = 150;
        private const int BackHeight = 210;
        private const int GlassSize = 96;
        private const int GlassRadius = 32;

        /// <summary>Pixels of the glass texture per canvas pixel of its corner: the sprite's pixels per unit is 100 times this.</summary>
        private const float GlassDensity = 3.2f;

        private static Sprite _table;
        private static Texture2D _stars;
        private static Sprite _cardBack;
        private static Sprite _glass;
        private static Sprite _opaqueGlass;
        private static Sprite _reflection;
        private static Sprite _dashedCardOutline;
        private static Sprite _padlock;
        private static Sprite _disc;
        private static Sprite _softGlow;
        private static Sprite _ring;
        private static Sprite _thickRing;
        private static Sprite _star;
        private static Sprite _holoSheet;
        private static Sprite _holoRim;
        private static Sprite _scanlines;
        private static Sprite _dots;
        private static Sprite _stampFrame;
        private static Sprite _ledgerGlass;
        private static Sprite _edgeFade;
        private static Sprite _glassSheen;
        private static Sprite _glassShadow;
        private static Sprite _rimGlow;

        /// <summary>The table's backdrop: deep space, lighter in the middle, with a faint teal and violet haze.</summary>
        public static Sprite Table => _table != null ? _table : _table = BuildTable();

        /// <summary>A tile of stars on a transparent ground, set to repeat; drawn at two scales for depth.</summary>
        public static Texture2D Stars => _stars != null ? _stars : _stars = BuildStars();

        /// <summary>The back of every card: a lattice, a double rim and an orbit emblem in the accent colour.</summary>
        public static Sprite CardBack => _cardBack != null ? _cardBack : _cardBack = BuildCardBack();

        /// <summary>A white, dashed outline of a card's shape on a transparent ground, tinted by its colour: the place of an empty pile.</summary>
        public static Sprite DashedCardOutline => _dashedCardOutline != null ? _dashedCardOutline : _dashedCardOutline = BuildDashedCardOutline();

        /// <summary>L1 Classic: a rounded body and round shackle with a transparent keyhole, shared by every locked control.</summary>
        public static Sprite Padlock => _padlock != null ? _padlock : _padlock = BuildShape(64, PadlockCover);

        // Coordinates follow the approved 16 x 16 mockup (y down). Signed distances keep all edges antialiased.
        private static float PadlockCover(float x, float y, System.Func<float, float> edge)
        {
            var p = new Vector2((x + 1f) * 8f, (1f - y) * 8f);
            float Box(Vector2 centre, Vector2 half, float radius)
            {
                var q = new Vector2(Mathf.Abs(p.x - centre.x), Mathf.Abs(p.y - centre.y)) - half + Vector2.one * radius;
                return new Vector2(Mathf.Max(q.x, 0f), Mathf.Max(q.y, 0f)).magnitude
                    + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - radius;
            }
            var body = Box(new Vector2(8f, 11.2f), new Vector2(5.8f, 4.2f), 2f);
            var shackle = p.y < 5.2f
                ? Mathf.Abs((p - new Vector2(8f, 5.2f)).magnitude - 3.4f) - 0.95f
                : new Vector2(Mathf.Abs(p.x - 8f) - 3.4f, p.y - Mathf.Clamp(p.y, 5.2f, 7.4f)).magnitude - 0.95f;
            var hole = Mathf.Min((p - new Vector2(8f, 10.4f)).magnitude - 1.35f,
                Box(new Vector2(8f, 11.7f), new Vector2(0.65f, 1.3f), 0.5f));
            return edge(-Mathf.Max(Mathf.Min(body, shackle), -hole) / 8f);
        }

        /// <summary>A white disc on a transparent ground, tinted by its colour: a Planet, an avatar badge, a spark.</summary>
        public static Sprite Disc => _disc != null ? _disc : _disc = BuildShape(64, (x, y, edge) => edge(DiscFill - Mathf.Sqrt(x * x + y * y)));

        /// <summary>How much of its rect the <see cref="Disc"/> fills across: a disc drawn at a wanted size needs a rect this much larger.</summary>
        public const float DiscFill = 0.9f;

        /// <summary>The rect side a <see cref="Disc"/> needs to be drawn <paramref name="drawnSize"/> across.</summary>
        public static float DiscRect(float drawnSize) => drawnSize / DiscFill;

        /// <summary>A white disc that fades smoothly to nothing at its edge, tinted by its colour: a soft glow; stretched it is an ellipse of light.</summary>
        public static Sprite SoftGlow => _softGlow != null ? _softGlow : _softGlow = BuildShape(64, (x, y, edge) =>
            Mathf.Pow(Mathf.Clamp01(1f - Mathf.Sqrt(x * x + y * y)), 2f));

        /// <summary>A thin white ring on a transparent ground, tinted by its colour: an orbit, the arcs around an avatar.</summary>
        public static Sprite Ring => _ring != null ? _ring : _ring = BuildShape(256, (x, y, edge) => RingCover(x, y, 0.93f, 0.05f, edge));

        /// <summary>A thick white ring with a transparent middle, tinted by its colour: a Planet a Star System still needs.</summary>
        public static Sprite ThickRing => _thickRing != null ? _thickRing : _thickRing = BuildShape(64, (x, y, edge) => RingCover(x, y, 0.9f, 0.3f, edge));

        /// <summary>A white five-pointed star on a transparent ground, tinted by its colour: the mark of a Complete System.</summary>
        public static Sprite Star => _star != null ? _star : _star = BuildShape(128, StarCover);

        /// <summary>White that is strongest at the top and fades to nothing toward the bottom and the sides: a column's reflection in the glass.</summary>
        public static Sprite Reflection => _reflection != null ? _reflection : _reflection = BuildShape(64, (x, y, edge) =>
            Mathf.Pow(Mathf.Clamp01((y + 1f) / 2f), 1.6f) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.6f, 1f, Mathf.Abs(x)))));

        /// <summary>A sliced, white-based panel sprite with a bright rim and a see-through body, tinted by the surface colour.</summary>
        public static Sprite Glass => _glass != null ? _glass : _glass = BuildGlass(0.9f);

        /// <summary>The same rounded rim and shading as <see cref="Glass"/>, with a solid body.</summary>
        public static Sprite OpaqueGlass => _opaqueGlass != null ? _opaqueGlass : _opaqueGlass = BuildGlass(1f);

        /// <summary>Pixels on each side of <see cref="HoloSheet"/> that stay as drawn when it is stretched: its cut corner and rim.</summary>
        public const float HoloSheetBorder = 24f;

        /// <summary>
        /// A sliced, white hologram sheet: a rectangle with its corners cut at 45 degrees. Tinted by its colour; the ledger
        /// lies on it with <see cref="HoloRim"/> over it (see <c>docs/art/v0772-polish</c>).
        /// </summary>
        public static Sprite HoloSheet => _holoSheet != null ? _holoSheet : _holoSheet = BuildHoloSheet(false);

        /// <summary>The thin rim of <see cref="HoloSheet"/> alone, with the same cut corners.</summary>
        public static Sprite HoloRim => _holoRim != null ? _holoRim : _holoRim = BuildHoloSheet(true);

        /// <summary>A 4 pixel tile with one bright line: tiled over a sheet it makes scanlines.</summary>
        public static Sprite Scanlines => _scanlines != null ? _scanlines : _scanlines = BuildTile(1, 4, (x, y) => y == 0);

        /// <summary>An 8 by 4 pixel tile of one round dot: tiled along a line it makes a dotted leader.</summary>
        public static Sprite Dots => _dots != null ? _dots : _dots = BuildTile(8, 4, (x, y) => (x == 2 || x == 3) && (y == 1 || y == 2));

        /// <summary>A sliced thin square frame, for a rubber stamp.</summary>
        public static Sprite StampFrame => _stampFrame != null ? _stampFrame : _stampFrame = BuildStampFrame();

        /// <summary>Pixels of a ledger-glass corner, as drawn on the canvas.</summary>
        public const float LedgerGlassRadius = 16f;

        /// <summary>
        /// The shared in-game modal glass (docs/art/v0775-clarity, tab 7), drawn without blur: a sliced rounded panel,
        /// 81 to 87 % opaque, lit at the top (a vertical gradient from a pale blue to dark navy). Its colours are in the
        /// pixels, so it is used untinted.
        /// </summary>
        public static Sprite LedgerGlass => _ledgerGlass != null ? _ledgerGlass : _ledgerGlass = BuildLedgerGlass();

        /// <summary>A horizontal white line fading to nothing at both ends: the bright top edge of the glass.</summary>
        public static Sprite EdgeFade => _edgeFade != null ? _edgeFade : _edgeFade = BuildEdgeFade();

        /// <summary>A faint white diagonal band on a transparent ground, stretched over a panel: its one sheen.</summary>
        public static Sprite GlassSheen => _glassSheen != null ? _glassSheen : _glassSheen = BuildGlassSheen();

        /// <summary>Pixels the <see cref="GlassShadow"/> reaches beyond the panel it lies behind.</summary>
        public const float GlassShadowReach = 40f;

        /// <summary>
        /// A soft black shadow that lies only outside a rounded panel (its middle is empty), so a see-through panel in front
        /// of it stays clear. Place it <see cref="GlassShadowReach"/> pixels larger than the panel on every side.
        /// </summary>
        public static Sprite GlassShadow => _glassShadow != null ? _glassShadow : _glassShadow = BuildGlassShadow();

        /// <summary>Pixels of the <see cref="RimGlow"/> texture on each side of its frame: set the image's pixelsPerUnitMultiplier to this over the wanted reach.</summary>
        public const float RimGlowTextureReach = 32f;

        /// <summary>How opaque the <see cref="RimGlow"/> band is at the frame's edge, before the glow's own breath scales it.</summary>
        private const float RimGlowEdgeStrength = 0.76f;

        /// <summary>
        /// A soft white band that lies only just outside a thin rectangular frame (its middle is empty), brightest at the
        /// frame line and fading to nothing outward: the breathing glow of a Complete System. Sliced; place it the wanted
        /// reach larger than the frame on every side and set <c>pixelsPerUnitMultiplier = RimGlowTextureReach / reach</c>.
        /// </summary>
        public static Sprite RimGlow => _rimGlow != null ? _rimGlow : _rimGlow = BuildRimGlow();

        private static Sprite BuildRimGlow()
        {
            const int reach = (int)RimGlowTextureReach;
            const int core = 16;
            const int s = core + 2 * reach;
            var pixels = FillSquare(s, (x, y) =>
            {
                var px = Mathf.Abs(x + 0.5f - s / 2f) - core / 2f;
                var py = Mathf.Abs(y + 0.5f - s / 2f) - core / 2f;
                var outside = new Vector2(Mathf.Max(px, 0f), Mathf.Max(py, 0f)).magnitude + Mathf.Min(Mathf.Max(px, py), 0f);
                // Mockup falloff: about three quarters strong at the edge (as a blurred, slightly spread shadow is), easing out
                // smoothly so the band ends exactly at its reach, where a neighbour's room begins.
                var t = Mathf.Clamp01(outside / reach);
                var fade = 1f - t * t * (3f - 2f * t);
                return RimGlowEdgeStrength * fade * Mathf.Clamp01(outside + 0.5f);
            });
            return WholeSprite(NewTexture(s, s, TextureWrapMode.Clamp, pixels), 100f, reach);
        }

        private static Sprite BuildLedgerGlass()
        {
            const int s = 64;
            const float r = LedgerGlassRadius;
            var top = Tokens.Colors.GlassTop;
            var middle = Tokens.Colors.GlassMiddle;
            var bottom = Tokens.Colors.GlassBottom;
            var pixels = new Color32[s * s];
            for (var y = 0; y < s; y++)
            for (var x = 0; x < s; x++)
            {
                var cover = Coverage(RoundedBox(x, y, s, s, r));
                if (cover <= 0f) continue;
                // y = 0 is the bottom row: the band between the corners carries the gradient.
                var t = Mathf.Clamp01(1f - (y - r) / (s - 2f * r));
                var colour = t < 0.6f ? Color.Lerp(top, middle, t / 0.6f) : Color.Lerp(middle, bottom, (t - 0.6f) / 0.4f);
                // Keep the fill solid so even bright HUD text cannot show through.
                colour.a = cover;
                pixels[y * s + x] = colour;
            }
            return WholeSprite(NewTexture(s, s, TextureWrapMode.Clamp, pixels), 100f, r);
        }

        private static Sprite BuildEdgeFade()
        {
            const int w = 64;
            var pixels = new Color32[w * 2];
            for (var x = 0; x < w; x++)
            {
                var u = Mathf.Abs((x + 0.5f) / w * 2f - 1f);
                var t = Mathf.Clamp01((u - 0.05f) / 0.9f);
                var a = 1f - t * t * (3f - 2f * t);
                for (var y = 0; y < 2; y++) pixels[y * w + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
            return WholeSprite(NewTexture(w, 2, TextureWrapMode.Clamp, pixels));
        }

        private static Sprite BuildGlassSheen()
        {
            const int s = 64;
            var pixels = new Color32[s * s];
            for (var y = 0; y < s; y++)
            for (var x = 0; x < s; x++)
            {
                // A band running from the top right down to the lower left, soft on both sides.
                var u = (x + 0.5f) / s + (y + 0.5f) / s * 0.35f;
                var a = Mathf.Clamp01(1f - Mathf.Abs(u - 0.62f) / 0.1f);
                pixels[y * s + x] = new Color32(255, 255, 255, (byte)(a * a * 255f));
            }
            return WholeSprite(NewTexture(s, s, TextureWrapMode.Clamp, pixels));
        }

        private static Sprite BuildGlassShadow()
        {
            const int reach = (int)GlassShadowReach;
            const int core = 48;
            const int s = core + 2 * reach;
            var pixels = new Color32[s * s];
            for (var y = 0; y < s; y++)
            for (var x = 0; x < s; x++)
            {
                // Distance outside the panel's rounded rectangle, which sits in the middle of the texture.
                var px = Mathf.Abs(x + 0.5f - s / 2f) - (core / 2f - LedgerGlassRadius);
                var py = Mathf.Abs(y + 0.5f - s / 2f) - (core / 2f - LedgerGlassRadius);
                var outside = new Vector2(Mathf.Max(px, 0f), Mathf.Max(py, 0f)).magnitude + Mathf.Min(Mathf.Max(px, py), 0f) - LedgerGlassRadius;
                var t = Mathf.Clamp01(outside / reach);
                var fade = 1f - t * t * (3f - 2f * t);
                var a = 0.45f * fade * fade * Mathf.Clamp01(outside + 0.5f);
                pixels[y * s + x] = new Color32(0, 0, 0, (byte)(a * 255f));
            }
            return WholeSprite(NewTexture(s, s, TextureWrapMode.Clamp, pixels), 100f, reach);
        }

        private static Sprite BuildHoloSheet(bool rimOnly)
        {
            const int s = 64;
            const float cut = 20f;
            var pixels = FillSquare(s, (x, y) =>
            {
                // Distance to the nearest cut corner's diagonal: the corner is cut where px + py < cut.
                var px = Mathf.Min(x + 0.5f, s - x - 0.5f);
                var py = Mathf.Min(y + 0.5f, s - y - 0.5f);
                var d = Mathf.Min(Mathf.Min(px, py), (px + py - cut) / Mathf.Sqrt(2f));
                var inside = Mathf.Clamp01(d + 0.5f);
                if (inside <= 0f) return 0f;
                var rim = Mathf.Clamp01(1.5f - Mathf.Abs(d - 1.5f));
                return rimOnly ? rim : inside;
            });
            return WholeSprite(NewTexture(s, s, TextureWrapMode.Clamp, pixels), 100f, HoloSheetBorder);
        }

        /// <summary>White pixels of a square texture, each with the alpha (0 to 1) that <paramref name="alphaAt"/> gives for its x and y.</summary>
        private static Color32[] FillSquare(int size, System.Func<int, int, float> alphaAt)
        {
            var pixels = new Color32[size * size];
            for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                var alpha = alphaAt(x, y);
                if (alpha > 0f) pixels[y * size + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(alpha) * 255f));
            }
            return pixels;
        }

        private static Sprite BuildTile(int width, int height, System.Func<int, int, bool> lit)
        {
            var pixels = new Color32[width * height];
            for (var y = 0; y < height; y++)
            for (var x = 0; x < width; x++)
                pixels[y * width + x] = new Color32(255, 255, 255, (byte)(lit(x, y) ? 255 : 0));
            return WholeSprite(NewTexture(width, height, TextureWrapMode.Repeat, pixels));
        }

        private static Sprite BuildStampFrame()
        {
            const int s = 32;
            var pixels = FillSquare(s, (x, y) => Mathf.Clamp01(1.5f - Mathf.Abs(RoundedBox(x, y, s, s, 3f) + 1.5f)));
            return WholeSprite(NewTexture(s, s, TextureWrapMode.Clamp, pixels), 100f, 6f);
        }

        private static Texture2D NewTexture(int width, int height, TextureWrapMode wrap, Color32[] pixels)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                wrapMode = wrap,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave,
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            return texture;
        }

        /// <summary>A sprite of the whole <paramref name="texture"/>, pivoted in the middle; with a <paramref name="border"/> (pixels on every side) it is sliceable.</summary>
        private static Sprite WholeSprite(Texture2D texture, float pixelsPerUnit = 100f, float border = 0f) =>
            Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), new Vector2(0.5f, 0.5f), pixelsPerUnit, 0,
                SpriteMeshType.FullRect, new Vector4(border, border, border, border));

        /// <summary>Distance inside (negative) or outside (positive) a rounded rectangle, in pixels, at the pixel's centre.</summary>
        private static float RoundedBox(int x, int y, int width, int height, float radius)
        {
            var px = Mathf.Abs(x + 0.5f - width / 2f) - (width / 2f - radius);
            var py = Mathf.Abs(y + 0.5f - height / 2f) - (height / 2f - radius);
            var outside = new Vector2(Mathf.Max(px, 0f), Mathf.Max(py, 0f)).magnitude;
            return outside + Mathf.Min(Mathf.Max(px, py), 0f) - radius;
        }

        private static float Coverage(float distance) => Mathf.Clamp01(0.5f - distance);

        private static Color Over(Color under, Color over, float alpha) => Color.Lerp(under, over, Mathf.Clamp01(alpha));

        /// <summary>
        /// A square white shape of <paramref name="size"/> pixels whose opacity <paramref name="cover"/> gives for each
        /// pixel centre in -1..1 (y up); its third argument turns a distance inside the shape's edge, in those units, into
        /// an antialiased coverage.
        /// </summary>
        private static Sprite BuildShape(int size, System.Func<float, float, System.Func<float, float>, float> cover)
        {
            var half = size / 2f;
            float Edge(float distance) => Mathf.Clamp01(distance * half + 0.5f);
            var pixels = new Color32[size * size];
            for (var py = 0; py < size; py++)
            for (var px = 0; px < size; px++)
            {
                var x = (px + 0.5f) / size * 2f - 1f;
                var y = (py + 0.5f) / size * 2f - 1f;
                pixels[py * size + px] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(cover(x, y, Edge)) * 255f));
            }
            return WholeSprite(NewTexture(size, size, TextureWrapMode.Clamp, pixels));
        }

        private static float RingCover(float x, float y, float outer, float thickness, System.Func<float, float> edge)
        {
            var radius = Mathf.Sqrt(x * x + y * y);
            return Mathf.Min(edge(outer - radius), edge(radius - (outer - thickness)));
        }

        /// <summary>Inside when within the radius that alternates between the five points and the notches.</summary>
        private static float StarCover(float x, float y, System.Func<float, float> edge)
        {
            var sector = Mathf.PI / 5f;
            var t = Mathf.Abs(Mathf.Repeat(Mathf.Atan2(x, y) + sector, 2f * sector) - sector) / sector;
            return edge(Mathf.Lerp(0.95f, 0.4f, t) - Mathf.Sqrt(x * x + y * y));
        }

        private static Sprite BuildTable()
        {
            const int w = 160, h = 90;
            var pixels = new Color32[w * h];
            var edge = CardPalette.Hex("#04060D");
            var middle = CardPalette.Hex("#142142");
            var teal = CardPalette.Accent;
            var violet = CardPalette.Hex("#6C3BFF");
            for (var y = 0; y < h; y++)
            for (var x = 0; x < w; x++)
            {
                var u = (x + 0.5f) / w;
                var v = (y + 0.5f) / h;
                var dx = (u - 0.5f) * 1.2f;
                var dy = (v - 0.55f) * 1.5f;
                var glow = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Sqrt(dx * dx + dy * dy) * 1.35f);
                var colour = Color.Lerp(edge, middle, glow);
                colour = Color.Lerp(colour, teal, 0.07f * Haze(u, v, 0.22f, 0.7f, 0.32f));
                colour = Color.Lerp(colour, violet, 0.09f * Haze(u, v, 0.8f, 0.28f, 0.3f));
                colour.a = 1f;
                pixels[y * w + x] = colour;
            }
            var texture = NewTexture(w, h, TextureWrapMode.Clamp, pixels);
            return WholeSprite(texture);
        }

        private static float Haze(float u, float v, float cx, float cy, float radius)
        {
            var d = new Vector2((u - cx) * 16f / 9f, v - cy).magnitude / radius;
            return 1f - Mathf.SmoothStep(0f, 1f, d);
        }

        private static Texture2D BuildStars()
        {
            var pixels = new Color32[StarSize * StarSize];
            var random = new System.Random(2626);
            var tints = new[] { Color.white, CardPalette.Text, CardPalette.Accent, CardPalette.Hex("#9FB4FF") };
            for (var i = 0; i < 70; i++)
            {
                var x = random.Next(StarSize);
                var y = random.Next(StarSize);
                var strength = 0.25f + 0.75f * (float)random.NextDouble() * (float)random.NextDouble();
                var tint = tints[random.Next(tints.Length)];
                Plot(pixels, x, y, tint, strength);
                if (strength > 0.4f)
                {
                    Plot(pixels, x + 1, y, tint, strength * 0.4f);
                    Plot(pixels, x - 1, y, tint, strength * 0.4f);
                    Plot(pixels, x, y + 1, tint, strength * 0.4f);
                    Plot(pixels, x, y - 1, tint, strength * 0.4f);
                }
            }
            return NewTexture(StarSize, StarSize, TextureWrapMode.Repeat, pixels);
        }

        private static void Plot(Color32[] pixels, int x, int y, Color tint, float alpha)
        {
            x = (x % StarSize + StarSize) % StarSize;
            y = (y % StarSize + StarSize) % StarSize;
            var existing = pixels[y * StarSize + x].a / 255f;
            var a = Mathf.Max(existing, alpha);
            pixels[y * StarSize + x] = new Color32((byte)(tint.r * 255f), (byte)(tint.g * 255f), (byte)(tint.b * 255f), (byte)(a * 255f));
        }

        private static Sprite BuildCardBack()
        {
            const int w = BackWidth, h = BackHeight;
            var pixels = new Color32[w * h];
            var accent = CardPalette.Accent;
            var top = CardPalette.Hex("#1D2A52");
            var bottom = CardPalette.Hex("#0C1228");
            const float radius = 12f;
            var centre = new Vector2(w / 2f, h / 2f);
            for (var y = 0; y < h; y++)
            for (var x = 0; x < w; x++)
            {
                var d = RoundedBox(x, y, w, h, radius);
                var cover = Coverage(d);
                if (cover <= 0f) continue;

                var t = x / (float)w * 0.35f + y / (float)h * 0.65f;
                var colour = Color.Lerp(bottom, top, t);

                // A diamond lattice.
                var lattice = Mathf.Min(Mathf.Abs(Mathf.Repeat(x + y, 20f) - 10f), Mathf.Abs(Mathf.Repeat(x - y, 20f) - 10f));
                colour = Over(colour, accent, 0.10f * Mathf.Clamp01(1.4f - lattice));

                // The emblem: an orbit with a four-pointed star at its heart.
                var p = new Vector2(x + 0.5f, y + 0.5f) - centre;
                colour = Over(colour, accent, 0.85f * Mathf.Clamp01(1.5f - Mathf.Abs(p.magnitude - 34f)));
                colour = Over(colour, accent, 0.35f * Mathf.Clamp01(1.2f - Mathf.Abs(p.magnitude - 42f)));
                var star = Mathf.Sqrt(Mathf.Abs(p.x) / 20f) + Mathf.Sqrt(Mathf.Abs(p.y) / 20f);
                colour = Over(colour, accent, 0.30f * (1f - Mathf.SmoothStep(0.85f, 1.05f, star)));
                colour = Over(colour, Color.white, Mathf.Clamp01(4f - (p - new Vector2(24f, 24f)).magnitude));

                // The double rim.
                colour = Over(colour, accent, 0.95f * Mathf.Clamp01(1.5f - Mathf.Abs(d + 2f)));
                colour = Over(colour, accent, 0.40f * Mathf.Clamp01(1.2f - Mathf.Abs(d + 8f)));

                colour.a = cover;
                pixels[y * w + x] = colour;
            }
            var texture = NewTexture(w, h, TextureWrapMode.Clamp, pixels);
            return WholeSprite(texture);
        }

        private static Sprite BuildDashedCardOutline()
        {
            const int w = BackWidth, h = BackHeight;
            const float dash = 18f, on = 10f;
            var pixels = new Color32[w * h];
            for (var y = 0; y < h; y++)
            for (var x = 0; x < w; x++)
            {
                var d = RoundedBox(x, y, w, h, 12f);
                var stroke = Mathf.Clamp01(1.5f - Mathf.Abs(d + 3f));
                if (stroke <= 0f) continue;
                // Dashes run along the perimeter: by x along the long horizontal edges, by y along the vertical ones.
                var nearHorizontalEdge = Mathf.Min(y, h - 1 - y) < Mathf.Min(x, w - 1 - x);
                if (Mathf.Repeat(nearHorizontalEdge ? x : y, dash) > on) continue;
                pixels[y * w + x] = new Color32(255, 255, 255, (byte)(stroke * 255f));
            }
            return WholeSprite(NewTexture(w, h, TextureWrapMode.Clamp, pixels));
        }

        private static Sprite BuildGlass(float bodyAlpha)
        {
            const int s = GlassSize;
            var pixels = new Color32[s * s];
            for (var y = 0; y < s; y++)
            for (var x = 0; x < s; x++)
            {
                var d = RoundedBox(x, y, s, s, GlassRadius);
                var cover = Coverage(d);
                if (cover <= 0f) continue;
                var depth = -d;
                var rim = Mathf.Clamp01(1f - Mathf.Abs(depth - 2f) / 2f);
                var edgeGlow = 1f - Mathf.SmoothStep(2f, 12f, depth);
                var lift = Mathf.Max(rim, edgeGlow * 0.5f);
                var brightness = Mathf.Lerp(0.9f, 1f, lift);
                var alpha = Mathf.Lerp(bodyAlpha, 1f, Mathf.Max(rim, edgeGlow * 0.6f)) * cover;
                var b = (byte)(brightness * 255f);
                pixels[y * s + x] = new Color32(b, b, b, (byte)(alpha * 255f));
            }
            var texture = NewTexture(s, s, TextureWrapMode.Clamp, pixels);
            return WholeSprite(texture, 100f * GlassDensity, GlassRadius);
        }
    }
}
