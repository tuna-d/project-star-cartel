using PrimeTween;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;

namespace StarCartel.Presentation
{
    /// <summary>
    /// The life of a card in the Human Player's hand: it sways gently, and a hovered card lifts, tilts and grows slightly
    /// with a springy curve. A pointer that rests on the card for <see cref="EnlargeDwell"/> seconds enlarges it to
    /// <see cref="EnlargeScale"/> above the fan, upright, its bottom edge staying where it was; a finger never does (a long
    /// press zooms). Sway is skipped while the hand is told to stay still (Reduce Motion); the hover stays, and the enlarge
    /// snaps. A card being dragged takes none of it: it follows the pointer. The hand is drawn again at every step and a card
    /// gets a new juice each time, so a pointer resting on a card is carried over by card with <see cref="Capture"/> and
    /// <see cref="Resume"/>. Decides nothing about the game.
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

        /// <summary>How large a card the pointer rests on grows, as a multiple of its size in the fan, after how many seconds of resting, and over how long.</summary>
        public const float EnlargeScale = 1.7f;
        public const float EnlargeDwell = 0.6f;
        public const float EnlargeDuration = 0.22f;

        /// <summary>A usable special card hops once every this many seconds; several usable cards take turns within it.</summary>
        public const float HopPeriod = 5f;

        /// <summary>Seconds one hop lasts, and how high, in canvas units, it reaches.</summary>
        public const float HopDuration = 0.5f;
        public const float HopHeight = 26f;

        /// <summary>The clock the hop rhythm follows; tests replace it to step through the rhythm.</summary>
        internal static System.Func<float> Clock = () => Time.unscaledTime;

        private System.Func<bool> _handSways = () => true;
        private float _phase;
        private Quaternion _fanRotation;

        /// <summary>The size the card has in the hand, as a multiple of a full-size card: a card of a crowded hand's two rows is drawn smaller, and hovers and enlarges from that size.</summary>
        private float _baseScale = 1f;
        private int _restSibling;
        private bool _hovering;
        private bool _pointerInside;
        private float _hover;
        private Vector2 _appliedOffset;
        private bool _dragging;
        private Tween _hoverTween;
        private Tween _enlargeTween;
        private bool _touched;
        private float _dwell;

        /// <summary>The enlarge amount, from 0 (as in the fan) to 1 (at <see cref="EnlargeScale"/>).</summary>
        public float Enlarged { get; private set; }

        /// <summary>The hover amount, from 0 (resting) to 1 (fully lifted); it overshoots a little while it springs.</summary>
        public float Hover => _hover;

        /// <summary>The tip the card has now from swaying, in degrees.</summary>
        public float Sway { get; private set; }

        /// <summary>How far, in canvas units, the card is off its place from hopping now; 0 unless it is a usable special card mid-hop.</summary>
        public float Hop { get; private set; }

        private int _hopSlot = -1;
        private int _hopCount;

        /// <summary>
        /// Makes this card a usable special card that hops: it is number <paramref name="slot"/> of <paramref name="count"/>
        /// usable cards in the hand, which take turns <see cref="HopPeriod"/> / count seconds apart. Not called, it never hops.
        /// </summary>
        public void HopInTurn(int slot, int count)
        {
            _hopSlot = slot;
            _hopCount = count;
        }

        /// <summary>
        /// The height of the hop of usable card <paramref name="slot"/> of <paramref name="count"/> at <paramref name="seconds"/>:
        /// an arc lasting <see cref="HopDuration"/> that starts every <see cref="HopPeriod"/> seconds, the cards' starts
        /// spread evenly across the period (2.5 s apart for two).
        /// </summary>
        public static float HopAt(float seconds, int slot, int count)
        {
            var into = Mathf.Repeat(seconds - slot * HopPeriod / Mathf.Max(1, count), HopPeriod);
            return into < HopDuration ? HopHeight * Mathf.Sin(Mathf.PI * into / HopDuration) : 0f;
        }

        /// <summary>What a pointer has done to a card so far: carried from one juice to the next when the hand is drawn again.</summary>
        public readonly struct PointerState
        {
            public readonly bool Touched;
            public readonly float Hover, Dwell, Enlarged;

            public PointerState(bool touched, float hover, float dwell, float enlarged)
            {
                Touched = touched;
                Hover = hover;
                Dwell = dwell;
                Enlarged = enlarged;
            }
        }

        /// <summary>The pointer's state on this card, or null when no pointer is on it.</summary>
        public PointerState? Capture() => _hovering && _pointerInside ? new PointerState(_touched, _hover, _dwell, Enlarged) : null;

        /// <summary>
        /// Carries on from <paramref name="state"/>, taken from this card's earlier juice: the pointer is on the card, which
        /// is lifted and enlarged as it was, with no new rest. The pointer leaving ends it as usual. Call it once the card
        /// has its place among its siblings: a hovered card draws above them.
        /// </summary>
        public void Resume(PointerState state)
        {
            _pointerInside = true;
            _touched = state.Touched;
            _hover = state.Hover;
            _dwell = state.Dwell;
            Enlarged = state.Enlarged;
            SetHovered(true);
        }

        /// <param name="handSways">Whether the hand sways right now.</param>
        /// <param name="phase">Offsets this card's sway from its neighbours', in turns.</param>
        public void Init(System.Func<bool> handSways, float phase)
        {
            _handSways = handSways;
            _phase = phase;
            _fanRotation = transform.localRotation;
            _baseScale = transform.localScale.x;
        }

        /// <summary>The tip of a card in degrees <paramref name="seconds"/> into the sway, offset by <paramref name="phase"/> turns.</summary>
        public static float SwayAt(float seconds, float phase) => SwayDegrees * Mathf.Sin(2f * Mathf.PI * (seconds / SwayPeriod + phase));

        public void OnPointerEnter(PointerEventData eventData)
        {
            _pointerInside = true;
            _touched = eventData is ExtendedPointerEventData { pointerType: UIPointerType.Touch };
            _dwell = 0f;
            // A held card uses its own Canvas, so raycasts can reach the hand underneath it.
            // Do not let those cards rise above the card that is about to return.
            if (CardDrag.AnyHeld) return;
            SetHovered(true);
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (eventData is ExtendedPointerEventData { pointerType: UIPointerType.Touch }) _touched = true;
            SetHovered(true);
        }

        public void OnPointerUp(PointerEventData eventData) => SetHovered(_pointerInside && eventData is not ExtendedPointerEventData { pointerType: UIPointerType.Touch });

        public void OnPointerExit(PointerEventData eventData)
        {
            _pointerInside = false;
            _touched = false;
            SetHovered(false);
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (TryGetComponent<CardPointer>(out var pointer) && pointer.ConsumesPress) return;
            _dragging = true;
            Rest();
            transform.localRotation = Quaternion.identity;
        }

        public void OnEndDrag(PointerEventData eventData) => _dragging = false;

        private void SetHovered(bool hovered)
        {
            if (_dragging) return;
            if (!hovered) StopEnlarging(true);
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

        /// <summary>Whether the hand is told to stay still (Reduce Motion): the enlarge then snaps.</summary>
        private bool Still => !_handSways();

        private void StartEnlarging()
        {
            if (_enlargeTween.isAlive) _enlargeTween.Stop();
            if (Still)
            {
                Enlarged = 1f;
                return;
            }
            _enlargeTween = Tween.Custom(this, Enlarged, 1f, EnlargeDuration, (juice, value) => juice.Enlarged = value,
                Ease.OutCubic, useUnscaledTime: true);
        }

        private void StopEnlarging(bool animated)
        {
            _dwell = 0f;
            if (_enlargeTween.isAlive) _enlargeTween.Stop();
            if (!animated || Still || Enlarged <= 0f)
            {
                Enlarged = 0f;
                return;
            }
            _enlargeTween = Tween.Custom(this, Enlarged, 0f, HoverReleaseDuration, (juice, value) => juice.Enlarged = value,
                Ease.OutCubic, useUnscaledTime: true);
        }

        /// <summary>Counts how long a mouse has rested on the card, and enlarges it once that is <see cref="EnlargeDwell"/>.</summary>
        private void RestOnTheCard()
        {
            if (!(_hovering && _pointerInside && !_touched && !CardDrag.AnyHeld))
            {
                _dwell = 0f;
                return;
            }
            if (_dwell >= EnlargeDwell) return;
            _dwell += Time.unscaledDeltaTime;
            if (_dwell >= EnlargeDwell) StartEnlarging();
        }

        /// <summary>Puts the card back where it rests: no hover, no sway, and the lift taken off its position.</summary>
        private void Rest()
        {
            StopEnlarging(false);
            if (_hoverTween.isAlive) _hoverTween.Stop();
            if (_hovering) transform.SetSiblingIndex(_restSibling);
            _hovering = false;
            _pointerInside = false;
            _hover = 0f;
            Hop = 0f;
            Apply(0f, 0f);
        }

        private void LateUpdate()
        {
            if (_dragging) return;
            var motion = _handSways();
            Sway = motion ? SwayAt(Time.unscaledTime, _phase) : 0f;
            // A usable card glows always but hops only while the hand is allowed to move (not under Reduce Motion).
            Hop = motion && _hopSlot >= 0 ? HopAt(Clock(), _hopSlot, _hopCount) : 0f;
            RestOnTheCard();
            Apply(Sway, _hover);
        }

        private void OnDisable()
        {
            if (_hoverTween.isAlive) _hoverTween.Stop();
            if (_enlargeTween.isAlive) _enlargeTween.Stop();
        }

        private void Apply(float sway, float hover)
        {
            var rect = (RectTransform)transform;
            var fan = _fanRotation * Quaternion.Euler(0f, 0f, sway + HoverTilt * hover);
            rect.localRotation = Quaternion.Slerp(fan, Quaternion.identity, Enlarged);
            var scale = Mathf.Lerp(1f + (HoverScale - 1f) * hover, EnlargeScale, Enlarged) * _baseScale;
            rect.localScale = new Vector3(scale, scale, 1f);
            var offset = Vector2.Lerp(new Vector2(0f, HoverLift * hover + Hop), EnlargedOffset(rect), Enlarged);
            if ((offset - _appliedOffset).sqrMagnitude > 1e-6f)
            {
                rect.anchoredPosition += offset - _appliedOffset;
                _appliedOffset = offset;
            }
        }

        /// <summary>
        /// How far the card's pivot moves from its place in the fan so that, enlarged to <see cref="EnlargeScale"/> and
        /// upright, its bottom-centre sits where it sat in the fan: the card grows upwards.
        /// </summary>
        private Vector2 EnlargedOffset(RectTransform rect)
        {
            var size = rect.rect.size;
            var bottom = new Vector3((0.5f - rect.pivot.x) * size.x, -rect.pivot.y * size.y, 0f);
            return _baseScale * ((Vector2)(_fanRotation * bottom) - EnlargeScale * (Vector2)bottom);
        }
    }
}
