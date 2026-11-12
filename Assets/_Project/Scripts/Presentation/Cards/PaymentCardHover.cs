using StarCartel.Interaction;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace StarCartel.Presentation
{
    /// <summary>
    /// A card of the Table that can pay, while the viewer pays: the pointer resting on it grows it the way a hand card grows
    /// (its lift and the cards in front making way belong to the column's <see cref="PaymentAccordion"/>), and a "+N◆" rises above it. Picking the card sends that value to the row total (see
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
        private float _cardWidth, _cardHeight, _roomAbove;
        private RectTransform _rect;
        private TMP_Text _label;
        private GameObject _box;
        private CanvasGroup _labelGroup;
        private bool _hovering;
        private bool _dragging;
        private PaymentAccordion _accordion;
        private int _accordionIndex;
        private float _hover;
        private Vector3 _restScale;

        /// <param name="cardWidth">The card's width in its own pixels, which the value is centred over.</param>
        /// <param name="cardHeight">The card's height in its own pixels.</param>
        /// <param name="roomAbove">The room, in card pixels, between the card's rest top and the bottom of its column heading. The value rises above the card when it fits there, so it never covers the heading; otherwise it lies on the card's face.</param>
        /// <param name="value">What the card is worth, as shown over it, such as "+3◆".</param>
        public void Init(string value, TMP_FontAsset font, Color colour, float cardWidth, float cardHeight, float roomAbove)
        {
            _value = value;
            _font = font;
            _colour = colour;
            _cardWidth = cardWidth;
            _cardHeight = cardHeight;
            _roomAbove = roomAbove;
        }

        /// <summary>
        /// Hands the decision of which card the pointer rests on to the column's <paramref name="accordion"/>, so a card sliding past
        /// a resting pointer does not take the hover from this one. Without it the card follows the pointer's own enter and exit.
        /// </summary>
        public void Follow(PaymentAccordion accordion, int index)
        {
            _accordion = accordion;
            _accordionIndex = index;
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (_accordion != null || _dragging || CardDrag.AnyHeld) return;
            SetHovered(true);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (_accordion == null) SetHovered(false);
        }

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
                _restScale = _rect.localScale;
            }
            if (_label == null) CreateLabel();
        }

        /// <summary>
        /// The value rises above the card; where the heading of its column is too near for that (the first card of a column, or a
        /// tight stack) it lies on the card's face instead, on a plate, so it never covers the heading.
        /// </summary>
        private void CreateLabel()
        {
            var height = ValueSize * 1.25f;
            var needed = height + ValueGap + Lift + _cardHeight * Growth / 2f;
            var above = _roomAbove >= needed;
            var box = Ui.Rect("Hover value box", transform, typeof(CanvasGroup));
            Ui.Place(box, 0f, above ? -(height + ValueGap) : (_cardHeight - height) / 2f, _cardWidth, height);
            _box = box.gameObject;
            _labelGroup = box.GetComponent<CanvasGroup>();
            _labelGroup.blocksRaycasts = false;
            _labelGroup.alpha = 0f;
            if (!above) Ui.Stretch(Ui.Panel("Hover value plate", box, CardPalette.WithAlpha(Tokens.Colors.Background, 0.8f)).rectTransform);
            var text = Ui.Text(ValueName, box, _font, ValueSize, _colour, TextAlignmentOptions.Center, _value);
            text.raycastTarget = false;
            text.overflowMode = TextOverflowModes.Overflow;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            Ui.Stretch(text.rectTransform);
            _label = text;
        }

        private void Update()
        {
            if (_accordion != null) SetHovered(_accordion.Hovered == _accordionIndex && !_dragging && !CardDrag.AnyHeld);
            if (_dragging || _rect == null) return;
            var target = _hovering ? 1f : 0f;
            if (Mathf.Approximately(_hover, target)) return;
            _hover = Mathf.MoveTowards(_hover, target, Time.unscaledDeltaTime / (_hovering ? RiseSeconds : FallSeconds));
            Apply();
            if (!_hovering && _hover <= 0f) Settle();
        }

        private void Apply()
        {
            var eased = CardReveal.Shape(_hover, reduceMotion: false);
            var grown = 1f + Growth * eased;
            _rect.localScale = new Vector3(_restScale.x * grown, _restScale.y * grown, 1f);
            if (_labelGroup != null) _labelGroup.alpha = eased;
        }

        /// <summary>Puts the card back to its size and takes the value away.</summary>
        private void Settle()
        {
            if (_rect == null) return;
            if (_hover > 0f || _label != null)
            {
                _hover = 0f;
                _rect.localScale = _restScale;
            }
            if (_label != null)
            {
                Destroy(_box);
                _box = null;
                _label = null;
                _labelGroup = null;
            }
        }
    }
}
