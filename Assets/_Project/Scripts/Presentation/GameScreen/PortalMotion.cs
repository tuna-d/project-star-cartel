using UnityEngine;
using UnityEngine.UI;

namespace StarCartel.Presentation
{
    /// <summary>The portal spins without moving its count; Reduce Motion keeps the spin but leaves its glow steady.</summary>
    public sealed class PortalMotion : MonoBehaviour
    {
        private const float SpinDegreesPerSecond = -20f;
        private const float GlowMin = 0.84f;
        private const float GlowRange = 0.16f;
        private const float GlowPeriodSeconds = 3f;

        private ScreenRenderer _renderer;
        private Image _image;
        private float _elapsed;
        private void Awake()
        {
            _renderer = GetComponentInParent<ScreenRenderer>();
            _image = GetComponent<Image>();
        }
        private void Update()
        {
            _elapsed += Time.unscaledDeltaTime;
            transform.Rotate(0f, 0f, SpinDegreesPerSecond * Time.unscaledDeltaTime);
            if (_image == null) return;
            var colour = _image.color;
            colour.a = _renderer != null && _renderer.ReduceMotion ? 1f : GlowMin + GlowRange * Mathf.Sin(_elapsed * Mathf.PI * 2f / GlowPeriodSeconds);
            _image.color = colour;
        }
    }
}
