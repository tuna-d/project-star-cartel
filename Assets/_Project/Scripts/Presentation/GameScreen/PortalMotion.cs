using UnityEngine;
using UnityEngine.UI;

namespace StarCartel.Presentation
{
    /// <summary>The portal spins without moving its count; Reduce Motion keeps the spin but leaves its glow steady.</summary>
    public sealed class PortalMotion : MonoBehaviour
    {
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
            transform.Rotate(0f, 0f, -20f * Time.unscaledDeltaTime);
            if (_image == null) return;
            var colour = _image.color;
            colour.a = _renderer != null && _renderer.ReduceMotion ? 1f : 0.84f + 0.16f * Mathf.Sin(_elapsed * Mathf.PI * 2f / 3f);
            _image.color = colour;
        }
    }
}
