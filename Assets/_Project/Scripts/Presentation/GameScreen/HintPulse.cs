using UnityEngine;

namespace StarCartel.Presentation
{
    /// <summary>
    /// The winning hint's pulse: the element fades between <c>low</c> and full opacity and swells a little. Reduce Motion
    /// keeps it still, at full opacity and its resting size, so the hint stays readable without moving.
    /// </summary>
    public sealed class HintPulse : MonoBehaviour
    {
        private CanvasGroup _group;
        private float _low = 0.35f;
        private float _grow;
        private float _period = 0.9f;
        private float _elapsed;
        private ScreenRenderer _renderer;

        public void Configure(float low, float grow, float periodSeconds)
        {
            _low = low;
            _grow = grow;
            _period = Mathf.Max(0.1f, periodSeconds);
            if (!TryGetComponent(out _group)) _group = gameObject.AddComponent<CanvasGroup>();
            _renderer = GetComponentInParent<ScreenRenderer>();
        }

        private void Update()
        {
            if (_group == null) return;
            if (_renderer != null && _renderer.ReduceMotion)
            {
                _group.alpha = 1f;
                transform.localScale = Vector3.one;
                return;
            }
            _elapsed += Time.unscaledDeltaTime;
            var wave = 0.5f * (1f + Mathf.Sin(_elapsed * Mathf.PI * 2f / _period));
            _group.alpha = Mathf.Lerp(_low, 1f, wave);
            var scale = 1f + _grow * wave;
            transform.localScale = new Vector3(scale, scale, 1f);
        }
    }
}
