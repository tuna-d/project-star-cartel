using UnityEngine;

namespace StarCartel.Presentation
{
    /// <summary>The orbit map's core breathes: its glow swells and shrinks. Reduce Motion keeps it still, at its resting size.</summary>
    public sealed class OrbitCorePulse : MonoBehaviour
    {
        private RectTransform _glow;
        private float _grow;
        private float _period = 3f;
        private float _elapsed;
        private ScreenRenderer _renderer;

        public void Configure(RectTransform glow, float grow, float periodSeconds)
        {
            _glow = glow;
            _grow = grow;
            _period = Mathf.Max(0.1f, periodSeconds);
            _renderer = GetComponentInParent<ScreenRenderer>();
        }

        private void Update()
        {
            if (_glow == null) return;
            if (_renderer != null && _renderer.ReduceMotion)
            {
                _glow.localScale = Vector3.one;
                return;
            }
            _elapsed += Time.unscaledDeltaTime;
            var scale = 1f + _grow * 0.5f * (1f + Mathf.Sin(_elapsed * Mathf.PI * 2f / _period));
            _glow.localScale = new Vector3(scale, scale, 1f);
        }
    }
}
