using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StarCartel.Presentation
{
    /// <summary>
    /// A landing ghost: the hologram of a card that stands where a held card can land on the Holo Floor (see
    /// <c>docs/art/v0774-polish</c>, tab 7, C1). A thin solid frame in the colour of what it lands on, a light rising from
    /// its bottom, fine scan lines, a "+", and a soft glow beneath. It breathes slowly; Reduce Motion keeps it still, at the
    /// middle of the breath.
    /// </summary>
    public sealed class LandingGhost : MonoBehaviour
    {
        /// <summary>Seconds one breath takes.</summary>
        public const float PeriodSeconds = 2.2f;

        /// <summary>The faintest and the strongest opacity of a breath.</summary>
        public const float LowAlpha = 0.35f, HighAlpha = 0.8f;

        /// <summary>The opacity while still: the middle of the breath.</summary>
        public const float StillAlpha = (LowAlpha + HighAlpha) / 2f;

        private CanvasGroup _group;
        private ScreenRenderer _renderer;
        private float _elapsed;

        /// <summary>
        /// Draws a ghost card of the given size at (<paramref name="x"/>, <paramref name="y"/>) in <paramref name="parent"/>,
        /// top-left based, with <paramref name="label"/> under it when given.
        /// </summary>
        public static RectTransform Build(Transform parent, float x, float y, float width, float height, Color colour, string label,
            TMP_FontAsset font, Sprite rounded)
        {
            var root = Ui.Rect("Landing ghost", parent);
            Ui.Place(root, x, y, width, height);

            // Standing on a soft glow.
            var glow = Ui.Panel("Glow", root, CardPalette.WithAlpha(colour, 0.6f), Surfaces.SoftGlow);
            Ui.Place(glow.rectTransform, -0.14f * width, height - 0.06f * width, 1.28f * width, 0.3f * width);

            var body = Ui.Panel("Body", root, CardPalette.WithAlpha(colour, 0.04f), rounded);
            Ui.Stretch(body.rectTransform);

            // A light that rises from the bottom.
            var light = Ui.Panel("Light", root, CardPalette.WithAlpha(colour, 0.18f), Surfaces.Reflection);
            light.type = Image.Type.Simple;
            Ui.Stretch(light.rectTransform, 1f, 1f, 1f, 1f);
            light.rectTransform.localScale = new Vector3(1f, -1f, 1f);

            var lines = Ui.Panel("Scanlines", root, CardPalette.WithAlpha(colour, 0.1f), Surfaces.Scanlines);
            lines.type = Image.Type.Tiled;
            Ui.Stretch(lines.rectTransform, 2f, 2f, 2f, 2f);

            var plus = Ui.Text("Plus", root, font, height * 0.22f, colour, TextAlignmentOptions.Center, "+");
            plus.overflowMode = TextOverflowModes.Overflow;
            Ui.Place(plus.rectTransform, 0f, height * 0.31f, width, height * 0.22f);

            var frame = Ui.Panel("Frame", root, colour, Surfaces.StampFrame);
            Ui.Stretch(frame.rectTransform);

            if (label != null)
            {
                var text = Ui.Text("Label", root, font, Tokens.Type.Caption, colour, TextAlignmentOptions.Center, label.ToUpperInvariant());
                text.overflowMode = TextOverflowModes.Overflow;
                text.characterSpacing = 6f;
                Ui.Place(text.rectTransform, -0.4f * width, height + 0.04f * width, 1.8f * width, 0.2f * width);
            }

            root.gameObject.AddComponent<LandingGhost>().Begin();
            return root;
        }

        private void Begin()
        {
            _group = gameObject.AddComponent<CanvasGroup>();
            _group.interactable = false;
            _group.blocksRaycasts = false;
            _renderer = GetComponentInParent<ScreenRenderer>();
            Apply();
        }

        private void Update()
        {
            if (_group == null) return;
            if (_renderer == null || !_renderer.ReduceMotion) _elapsed += Time.unscaledDeltaTime;
            Apply();
        }

        private void Apply()
        {
            if (_renderer != null && _renderer.ReduceMotion)
            {
                _group.alpha = StillAlpha;
                return;
            }
            // Starts at the middle of the breath, so the first frame already matches the still one.
            var wave = 0.5f * (1f + Mathf.Sin(_elapsed * Mathf.PI * 2f / PeriodSeconds));
            _group.alpha = Mathf.Lerp(LowAlpha, HighAlpha, wave);
        }
    }
}
