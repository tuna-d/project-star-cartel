using TMPro;
using UnityEngine;

namespace StarCartel.Presentation
{
    /// <summary>
    /// The sign that a move was refused in the Tutorial Game: the coach shakes sideways and its instruction flashes once. No new text.
    /// With Reduce Motion the coach stays still and only the instruction flashes.
    /// </summary>
    public sealed class CoachNudge : MonoBehaviour
    {
        /// <summary>Seconds the flash lasts, and the shake with it.</summary>
        public const float Seconds = 0.5f;

        private const float ShakeReach = 10f;
        private const float ShakeWaves = 3f;

        private RectTransform _rect;
        private TMP_Text _instruction;
        private Vector2 _rest;
        private Color _restColour;
        private Color _flashColour;
        private bool _shake;
        private float _elapsed;

        /// <summary>Whether the instruction is still flashing.</summary>
        public bool Flashing { get; private set; }

        /// <summary>Whether the coach is still shaking.</summary>
        public bool Shaking { get; private set; }

        /// <summary>
        /// Starts the nudge on <paramref name="rect"/> (the coach, at rest where it is now) and its <paramref name="instruction"/>,
        /// <paramref name="elapsed"/> seconds into it: a coach drawn again mid-nudge carries on rather than losing it.
        /// </summary>
        public void Play(RectTransform rect, TMP_Text instruction, Color flashColour, bool shake, float elapsed = 0f)
        {
            _rect = rect;
            _instruction = instruction;
            _rest = rect.anchoredPosition;
            _restColour = instruction.color;
            _flashColour = flashColour;
            _shake = shake;
            _elapsed = elapsed;
            Flashing = true;
            Shaking = shake;
            Apply();
        }

        private void Update()
        {
            if (!Flashing && !Shaking) return;
            _elapsed += Time.unscaledDeltaTime;
            Apply();
        }

        private void Apply()
        {
            var done = _elapsed >= Seconds;
            var progress = Mathf.Clamp01(_elapsed / Seconds);
            if (_shake) _rect.anchoredPosition = _rest + (done ? Vector2.zero : new Vector2(Mathf.Sin(progress * ShakeWaves * 2f * Mathf.PI) * ShakeReach * (1f - progress), 0f));
            _instruction.color = done ? _restColour : Color.Lerp(_flashColour, _restColour, progress);
            if (done) Flashing = Shaking = false;
        }
    }
}
