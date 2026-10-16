using PrimeTween;
using UnityEngine;
using UnityEngine.EventSystems;

namespace StarCartel.Presentation
{
    /// <summary>
    /// The life of a card in the Human Player's hand: it sways gently, and a hovered card lifts, tilts and grows slightly
    /// with a springy curve. Sway is skipped while the hand is told to stay still (Reduce Motion); the hover stays. A
    /// card being dragged takes neither: it follows the pointer. Decides nothing about the game.
    /// </summary>
    public sealed class CardJuice : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IBeginDragHandler, IEndDragHandler
    {
        /// <summary>How far, in degrees, a swaying card tips either way.</summary>
        public const float SwayDegrees = 1.0f;

        /// <summary>Seconds a sway takes to go there and back.</summary>
        public const float SwayPeriod = 6f;

        public const float HoverLift = 22f;
        public const float HoverTilt = -3f;
        public const float HoverScale = 1.07f;
        public const float HoverDuration = 0.28f;
        public const float HoverReleaseDuration = 0.18f;

        private System.Func<bool> _handSways = () => true;
        private float _phase;
        private float _hover;
        private float _appliedLift;
        private bool _dragging;
        private Tween _hoverTween;

        /// <summary>The hover amount, from 0 (resting) to 1 (fully lifted); it overshoots a little while it springs.</summary>
        public float Hover => _hover;

        /// <summary>The tip the card has now from swaying, in degrees.</summary>
        public float Sway { get; private set; }

        /// <param name="handSways">Whether the hand sways right now.</param>
        /// <param name="phase">Offsets this card's sway from its neighbours', in turns.</param>
        public void Init(System.Func<bool> handSways, float phase)
        {
            _handSways = handSways;
            _phase = phase;
        }

        /// <summary>The tip of a card in degrees <paramref name="seconds"/> into the sway, offset by <paramref name="phase"/> turns.</summary>
        public static float SwayAt(float seconds, float phase) => SwayDegrees * Mathf.Sin(2f * Mathf.PI * (seconds / SwayPeriod + phase));

        public void OnPointerEnter(PointerEventData eventData) => SetHovered(true);

        public void OnPointerExit(PointerEventData eventData) => SetHovered(false);

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (GetComponent<CardPointer>()?.ConsumesPress == true) return;
            _dragging = true;
            Rest();
        }

        public void OnEndDrag(PointerEventData eventData) => _dragging = false;

        private void SetHovered(bool hovered)
        {
            if (_dragging) return;
            if (_hoverTween.isAlive) _hoverTween.Stop();
            var duration = hovered ? HoverDuration : HoverReleaseDuration;
            _hoverTween = Tween.Custom(this, _hover, hovered ? 1f : 0f, duration, (juice, value) => juice._hover = value,
                hovered ? Ease.OutBack : Ease.OutCubic, useUnscaledTime: true);
        }

        /// <summary>Puts the card back where it rests: no hover, no sway, and the lift taken off its position.</summary>
        private void Rest()
        {
            if (_hoverTween.isAlive) _hoverTween.Stop();
            _hover = 0f;
            Apply(0f, 0f);
        }

        private void LateUpdate()
        {
            if (_dragging) return;
            Sway = _handSways() ? SwayAt(Time.unscaledTime, _phase) : 0f;
            Apply(Sway, _hover);
        }

        private void OnDisable()
        {
            if (_hoverTween.isAlive) _hoverTween.Stop();
        }

        private void Apply(float sway, float hover)
        {
            var rect = (RectTransform)transform;
            rect.localRotation = Quaternion.Euler(0f, 0f, sway + HoverTilt * hover);
            var scale = 1f + (HoverScale - 1f) * hover;
            rect.localScale = new Vector3(scale, scale, 1f);
            var lift = HoverLift * hover;
            if (!Mathf.Approximately(lift, _appliedLift))
            {
                var position = rect.anchoredPosition;
                position.y += lift - _appliedLift;
                rect.anchoredPosition = position;
                _appliedLift = lift;
            }
        }
    }
}
