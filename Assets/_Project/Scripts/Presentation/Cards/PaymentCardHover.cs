using StarCartel.Interaction;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace StarCartel.Presentation
{
    /// <summary>
    /// A card of the Table that can pay, while the viewer pays: the pointer resting on it lifts and grows it the way a hand
    /// card lifts, and a "+N◆" rises above it. Picking the card sends that value to the row total (see
    /// <see cref="ScreenRenderer"/>); a touch has no resting pointer, so it only sees the value on pick. A card being
    /// dragged takes none of it. Decides nothing about the payment.
    /// </summary>
    public sealed class PaymentCardHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IBeginDragHandler, IEndDragHandler
    {
        /// <summary>The hand's lift and growth, in card pixels at the card's own scale, so a hovered card moves as a hand card does.</summary>
        public const float Lift = CardJuice.HoverLift;
        public const float Growth = CardJuice.HoverScale - 1f;

        /// <summary>Seconds the card takes to lift, and to settle back.</summary>
        public const float RiseSeconds = 0.2f, FallSeconds = 0.15f;

        /// <summary>The name of the value over a hovered card.</summary>
        public const string ValueName = "Hover value";

        private const float ValueSize = 44f, ValueGap = 6f;

        private string _value;
        private TMP_FontAsset _font;
        private Color _colour;
        private float _cardWidth;
        private RectTransform _rect;
        private TMP_Text _label;
        private CanvasGroup _labelGroup;
        private bool _hovering;
        private bool _dragging;
        private float _hover;
        private int _restSibling;
        private Vector2 _restPosition;
        private Vector3 _restScale;

        /// <param name="cardWidth">The card's width in its own pixels, which the value is centred over.</param>
        /// <param name="value">What the card is worth, as shown over it, such as "+3◆".</param>
        public void Init(string value, TMP_FontAsset font, Color colour, float cardWidth)
        {
            _value = value;
            _font = font;
            _colour = colour;
            _cardWidth = cardWidth;
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (_dragging || CardDrag.AnyHeld) return;
            SetHovered(true);
        }

        public void OnPointerExit(PointerEventData eventData) => SetHovered(false);

        public void OnBeginDrag(PointerEventData eventData)
        {
            _dragging = true;
            SetHovered(false);
            Settle();
        }

        public void OnEndDrag(PointerEventData eventData) => _dragging = false;

        private void SetHovered(bool hovered)
        {
            if (hovered == _hovering) return;
            _hovering = hovered;
            if (hovered) Begin();
            else if (_hover <= 0f) Settle();
        }

        private void Begin()
        {
            _rect = (RectTransform)transform;
            if (_hover <= 0f)
            {
                _restPosition = _rect.anchoredPosition;
                _restScale = _rect.localScale;
                _restSibling = transform.GetSiblingIndex();
                transform.SetAsLastSibling();
            }
            if (_label == null) CreateLabel();
        }

        private void CreateLabel()
        {
            var text = Ui.Text(ValueName, transform, _font, ValueSize, _colour, TextAlignmentOptions.Center, _value);
            text.raycastTarget = false;
            text.overflowMode = TextOverflowModes.Overflow;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            var height = ValueSize * 1.25f;
            Ui.Place(text.rectTransform, 0f, -(height + ValueGap), _cardWidth, height);
            _labelGroup = text.gameObject.AddComponent<CanvasGroup>();
            _labelGroup.blocksRaycasts = false;
            _labelGroup.alpha = 0f;
            _label = text;
        }

        private void Update()
        {
            if (_dragging || _rect == null) return;
            var target = _hovering ? 1f : 0f;
            if (Mathf.Approximately(_hover, target)) return;
            _hover = Mathf.MoveTowards(_hover, target, Time.unscaledDeltaTime / (_hovering ? RiseSeconds : FallSeconds));
            Apply();
            if (!_hovering && _hover <= 0f) Settle();
        }

        private void Apply()
        {
            var eased = 1f - (1f - _hover) * (1f - _hover);
            _rect.anchoredPosition = _restPosition + new Vector2(0f, Lift * _restScale.y * eased);
            var grown = 1f + Growth * eased;
            _rect.localScale = new Vector3(_restScale.x * grown, _restScale.y * grown, 1f);
            if (_labelGroup != null) _labelGroup.alpha = eased;
        }

        /// <summary>Puts the card back where it rests and takes the value away.</summary>
        private void Settle()
        {
            if (_rect == null) return;
            if (_hover > 0f || _label != null)
            {
                _hover = 0f;
                _rect.anchoredPosition = _restPosition;
                _rect.localScale = _restScale;
                transform.SetSiblingIndex(_restSibling);
            }
            if (_label != null)
            {
                Destroy(_label.gameObject);
                _label = null;
                _labelGroup = null;
            }
        }
    }
}
