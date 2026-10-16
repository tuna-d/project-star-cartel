using PrimeTween;
using UnityEngine;

namespace StarCartel.Presentation
{
    /// <summary>The portal spins without moving its count, and pauses decorative motion for Reduce Motion.</summary>
    public sealed class PortalMotion : MonoBehaviour
    {
        private Tween _spin;
        private ScreenRenderer _renderer;
        private bool _moving;
        private void Awake() => _renderer = GetComponentInParent<ScreenRenderer>();
        private void Update()
        {
            var moving = _renderer != null && !_renderer.ReduceMotion;
            if (moving == _moving) return;
            _moving = moving;
            _spin.Stop();
            if (moving) _spin = Tween.LocalEulerAngles(transform, Vector3.zero, new Vector3(0f, 0f, -360f), 18f, Ease.Linear, cycles: -1);
        }
        private void OnDestroy() => _spin.Stop();
    }
}
