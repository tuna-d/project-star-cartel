using UnityEngine;

namespace StarCartel.Presentation
{
    /// <summary>
    /// The winning hint's pulse: the element fades between <c>low</c> and full opacity and swells a little. Reduce Motion
    /// keeps it still, at full opacity and its resting size, so the hint stays readable without moving.
    /// </summary>
    public sealed class HintPulse : MonoBehaviour
    {
        /// <summary>Seconds one fade-and-swell takes.</summary>
        public const float PeriodSeconds = 0.9f;

        private CanvasGroup _group;
        private float _low;
        private float _grow;
        private float _elapsed;
        private ScreenRenderer _renderer;

        /// <summary>Pulses between opacity <paramref name="low"/> and full, swelling by <paramref name="grow"/> (a share of its size) at full.</summary>
        public void Configure(float low, float grow = 0f)
        {
            _low = low;
            _grow = grow;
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
            var wave = 0.5f * (1f + Mathf.Sin(_elapsed * Mathf.PI * 2f / PeriodSeconds));
            _group.alpha = Mathf.Lerp(_low, 1f, wave);
            var scale = 1f + _grow * wave;
            transform.localScale = new Vector3(scale, scale, 1f);
        }
    }
}
