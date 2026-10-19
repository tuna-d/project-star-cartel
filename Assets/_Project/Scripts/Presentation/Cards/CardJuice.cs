using PrimeTween;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;

namespace StarCartel.Presentation
{
    /// <summary>
    /// The life of a card in the Human Player's hand: it sways gently, and a hovered card lifts, tilts and grows slightly
    /// with a springy curve. Sway is skipped while the hand is told to stay still (Reduce Motion); the hover stays. A
    /// card being dragged takes neither: it follows the pointer. Decides nothing about the game.
    /// </summary>
    public sealed class CardJuice : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IBeginDragHandler, IEndDragHandler, IPointerDownHandler, IPointerUpHandler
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
        private Quaternion _fanRotation;
        private int _restSibling;
        private bool _hovering;
        private bool _pointerInside;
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
            _fanRotation = transform.localRotation;
        }

        /// <summary>The tip of a card in degrees <paramref name="seconds"/> into the sway, offset by <paramref name="phase"/> turns.</summary>
        public static float SwayAt(float seconds, float phase) => SwayDegrees * Mathf.Sin(2f * Mathf.PI * (seconds / SwayPeriod + phase));

        public void OnPointerEnter(PointerEventData eventData)
        {
            _pointerInside = true;
            // A held card uses its own Canvas, so raycasts can reach the hand underneath it.
            // Do not let those cards rise above the card that is about to return.
            foreach (var drag in transform.parent.GetComponentsInChildren<CardDrag>())
                if (drag.IsHeld) return;
            SetHovered(true);
        }

        public void OnPointerDown(PointerEventData eventData) => SetHovered(true);

        public void OnPointerUp(PointerEventData eventData) => SetHovered(_pointerInside && eventData is not ExtendedPointerEventData { pointerType: UIPointerType.Touch });

        public void OnPointerExit(PointerEventData eventData)
        {
            _pointerInside = false;
            SetHovered(false);
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (GetComponent<CardPointer>()?.ConsumesPress == true) return;
            _dragging = true;
            Rest();
            transform.localRotation = Quaternion.identity;
        }

        public void OnEndDrag(PointerEventData eventData) => _dragging = false;

        private void SetHovered(bool hovered)
        {
            if (_dragging) return;
            if (hovered && !_hovering)
            {
                _restSibling = transform.GetSiblingIndex();
                transform.SetAsLastSibling();
            }
            else if (!hovered && _hovering) transform.SetSiblingIndex(_restSibling);
            _hovering = hovered;
            if (_hoverTween.isAlive) _hoverTween.Stop();
            var duration = hovered ? HoverDuration : HoverReleaseDuration;
            _hoverTween = Tween.Custom(this, _hover, hovered ? 1f : 0f, duration, (juice, value) => juice._hover = value,
                hovered ? Ease.OutBack : Ease.OutCubic, useUnscaledTime: true);
        }

        /// <summary>Puts the card back where it rests: no hover, no sway, and the lift taken off its position.</summary>
        private void Rest()
        {
            if (_hoverTween.isAlive) _hoverTween.Stop();
            if (_hovering) transform.SetSiblingIndex(_restSibling);
            _hovering = false;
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
            rect.localRotation = _fanRotation * Quaternion.Euler(0f, 0f, sway + HoverTilt * hover);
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
