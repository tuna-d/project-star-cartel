using UnityEngine;
using UnityEngine.UI;

namespace StarCartel.Presentation
{
    /// <summary>
    /// The slow life of the Holo Floor's nebula: it drifts a few percent of the floor over about 40 seconds and shifts its
    /// tint between purple, teal and pink over about 24 seconds (the "colour tide"). Reduce Motion stops the clock, so the
    /// image stays as it is. The clock lives on the <see cref="ScreenRenderer"/>, because the floor is redrawn (and this
    /// component with it) whenever the screen changes.
    /// </summary>
    public sealed class HoloFloorTide : MonoBehaviour
    {
        public const float DriftSeconds = 40f, HueSeconds = 24f;
        private const float DriftShare = 0.03f;

        /// <summary>The tints the nebula is multiplied by, in the order the tide runs through them. Soft, so the art keeps its own colours.</summary>
        private static readonly Color[] Tints =
        {
            new Color(0.85f, 0.75f, 1f, 0.9f),
            new Color(0.7f, 1f, 0.95f, 0.9f),
            new Color(1f, 0.75f, 0.92f, 0.9f),
        };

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
            if (!_renderer.ReduceMotion) _renderer.FloorTide += Time.deltaTime;
            Apply();
        }

        private void Apply()
        {
            var t = _renderer != null ? _renderer.FloorTide : 0f;
            var phase = Mathf.Repeat(t / DriftSeconds, 1f) * 2f * Mathf.PI;
            var size = _parent.rect.size;
            _rect.anchoredPosition = new Vector2(Mathf.Sin(phase) * DriftShare * size.x, Mathf.Cos(phase) * DriftShare * 0.5f * size.y);

            var along = Mathf.Repeat(t / HueSeconds, 1f) * Tints.Length;
            var from = Mathf.FloorToInt(along) % Tints.Length;
            _nebula.color = Color.Lerp(Tints[from], Tints[(from + 1) % Tints.Length], Mathf.SmoothStep(0f, 1f, along - Mathf.Floor(along)));
        }
    }
}
