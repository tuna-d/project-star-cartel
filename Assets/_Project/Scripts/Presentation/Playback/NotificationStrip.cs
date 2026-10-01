using TMPro;
using UnityEngine;

namespace StarCartel.Presentation
{
    /// <summary>
    /// One line in the middle of the screen that says what just happened, such as "Grace paid Ada 5 Cr with Bounty.";
    /// the newest line fades in and stays until the next. While events play it also says which key speeds them up.
    /// Built by Star Cartel → Build Game Scene.
    /// </summary>
    public sealed class NotificationStrip : MonoBehaviour
    {
        private const float FadeDuration = 0.15f;

        [SerializeField] private TMP_Text line;
        [SerializeField] private TMP_Text hint;

        private float _fade = 1f;

        public void Show(string text)
        {
            line.text = text;
            _fade = 0f;
        }

        /// <summary>Shows or hides the hint for the speed-up key, <paramref name="key"/>.</summary>
        public void ShowHint(string key)
        {
            hint.text = string.IsNullOrEmpty(key) ? "" : $"{key.ToUpperInvariant()}: FASTER";
        }

        /// <summary>Shows <paramref name="text"/> at once, without fading in.</summary>
        public void ShowNow(string text)
        {
            line.text = text;
            _fade = 1f;
            line.alpha = 1f;
        }

        private void Update()
        {
            if (_fade >= 1f) return;
            _fade = Mathf.Min(1f, _fade + Time.deltaTime / FadeDuration);
            line.alpha = _fade;
        }
    }
}
