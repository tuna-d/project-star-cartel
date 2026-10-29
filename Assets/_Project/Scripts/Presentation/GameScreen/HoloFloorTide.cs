using UnityEngine;
using UnityEngine.UI;

namespace StarCartel.Presentation
{
    /// <summary>
    /// The slow life of the Holo Floor's nebula: it drifts a few percent of the floor over about 40 seconds and shifts its
    /// hue through purple, teal and pink over about 24 seconds (the "colour tide"). Reduce Motion stops the clock, so the
    /// image stays as it is. The clock lives on the <see cref="ScreenRenderer"/>, because the floor is redrawn (and this
    /// component with it) whenever the screen changes, and runs on unscaled time like the other animations. The nebula
    /// image is laid larger than the floor surface by the drift, so its own edges never come into view.
    /// </summary>
    public sealed class HoloFloorTide : MonoBehaviour
    {
        public const float DriftSeconds = 40f, HueSeconds = 24f;
        private const float DriftShare = 0.03f;

        /// <summary>The room the nebula keeps beyond the drift on every side, in pixels, so rounding never shows an edge.</summary>
        private const float EdgeMargin = 4f;

        /// <summary>
        /// The hues the nebula's tint runs through, in order: purple, teal and pink. The tint is a real colour (saturation
        /// <see cref="Saturation"/>) and dimmer than a card's face (value at most <see cref="Value"/>), and the glass over the
        /// nebula is dimmer still, so the floor never outshines a card.
        /// </summary>
        private static readonly float[] Hues = { 0.74f, 0.47f, 0.90f };

        private const float Saturation = 0.7f;
        private const float Value = 0.9f;
        private const float TintOpacity = 0.2f;

        private Image _nebula;
        private RectTransform _rect;
        private RectTransform _parent;
        private ScreenRenderer _renderer;

        public void Configure(Image nebula, ScreenRenderer renderer)
        {
            _nebula = nebula;
            _rect = nebula.rectTransform;
            _parent = (RectTransform)_rect.parent;
            _renderer = renderer;
            Apply();
        }

        private void Update()
        {
            if (_renderer == null) return;
            if (!_renderer.ReduceMotion) _renderer.FloorTide += Time.unscaledDeltaTime;
            Apply();
        }

        private void Apply()
        {
            var t = _renderer != null ? _renderer.FloorTide : 0f;
            var phase = Mathf.Repeat(t / DriftSeconds, 1f) * 2f * Mathf.PI;
            var size = _parent.rect.size;
            var driftX = DriftShare * size.x;
            var driftY = DriftShare * 0.5f * size.y;

            // Larger than the surface by the drift in each direction, centred on it, then moved by the drift.
            _rect.anchorMin = _rect.anchorMax = _rect.pivot = new Vector2(0.5f, 0.5f);
            _rect.sizeDelta = size + 2f * new Vector2(driftX + EdgeMargin, driftY + EdgeMargin);
            _rect.anchoredPosition = new Vector2(Mathf.Sin(phase) * driftX, Mathf.Cos(phase) * driftY);

            var along = Mathf.Repeat(t / HueSeconds, 1f) * Hues.Length;
            var from = Mathf.FloorToInt(along) % Hues.Length;
            var to = (from + 1) % Hues.Length;
            var mix = Mathf.SmoothStep(0f, 1f, along - Mathf.Floor(along));
            // The hue turns the short way round between two tints, so the colour stays a colour on the way instead of greying.
            var gap = Mathf.Repeat(Hues[to] - Hues[from] + 0.5f, 1f) - 0.5f;
            var colour = Color.HSVToRGB(Mathf.Repeat(Hues[from] + gap * mix, 1f), Saturation, Value);
            colour.a = TintOpacity;
            _nebula.color = colour;
        }
    }
}
