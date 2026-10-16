using System;
using PrimeTween;
using StarCartel.GameCore;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StarCartel.Presentation
{
    /// <summary>A public card lifts from its drawing into a dimmed zoom and returns on dismissal.</summary>
    public sealed class CardZoom : MonoBehaviour
    {
        [SerializeField] private CardView zoomedCardPrefab;
        [SerializeField] private CardVisualLibrary library;
        [SerializeField] private TMP_FontAsset headingFont;
        [SerializeField] private Sprite roundedSprite;

        private const float ButtonGap = 8f;
        private const float ButtonHeight = 44f;
        private const float LiftDuration = 0.24f;
        private const float ReturnDuration = 0.18f;
        public const float ButtonSpace = ButtonGap + ButtonHeight;

        public event Action<CardDefinition, bool> HowItWorksChosen;

        private Image _backdrop;
        private CardView _zoomed;
        private RectTransform _source;
        private CanvasGroup _sourceGroup;
        private bool _hasOrigin;
        private Button _explanationButton;
        private Image _shine;
        private float _sourceAlpha;
        private Vector3 _originPosition;
        private Vector3 _originScale;
        private Quaternion _originRotation;
        private Sequence _motion;
        private bool _open;

        public bool IsOpen => _open;
        public Vector2 CardSize => ((RectTransform)zoomedCardPrefab.transform).sizeDelta;

        public void Open(CardView card) => Open(card.Definition, card.Placement, (RectTransform)card.transform);
        public void Open(CardDefinition definition, CardPlacement placement) => Open(definition, placement, null);

        /// <summary>The source can be a full card or a miniature; its displayed bounds determine the lift and return.</summary>
        public void Open(CardDefinition definition, CardPlacement placement, RectTransform source)
        {
            CloseImmediately();
            if (_backdrop == null)
            {
                _backdrop = Ui.Panel("Backdrop", transform, CardPalette.WithAlpha(CardPalette.Background, 0.7f));
                Ui.Stretch(_backdrop.rectTransform);
                var close = _backdrop.gameObject.AddComponent<Button>();
                close.targetGraphic = _backdrop;
                close.transition = Selectable.Transition.None;
                close.onClick.AddListener(Close);
                _zoomed = Create(_backdrop.transform, definition, placement);
            }

            _open = true;
            _backdrop.gameObject.SetActive(true);
            _backdrop.raycastTarget = true;
            _backdrop.transform.SetAsLastSibling();
            _zoomed.Show(definition, Visual(definition), placement);
            var rect = (RectTransform)_zoomed.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.localScale = Vector3.one;
            rect.localRotation = Quaternion.identity;

            // The explanation remains available at its destination while the card itself is in flight.
            var button = _zoomed.transform.Find("How it works") as RectTransform;
            if (button != null)
            {
                button.SetParent(_backdrop.transform, false);
                button.anchorMin = button.anchorMax = button.pivot = new Vector2(0.5f, 0.5f);
                button.sizeDelta = new Vector2(220f, ButtonHeight);
                button.anchoredPosition = new Vector2(CardSize.x / 2f - 110f, -CardSize.y / 2f - ButtonGap - ButtonHeight / 2f);
            }

            if (_explanationButton == null) _explanationButton = _backdrop.transform.Find("How it works").GetComponent<Button>();
            _explanationButton.gameObject.SetActive(true);
            _backdrop.color = CardPalette.WithAlpha(CardPalette.Background, 0.7f);
            _source = source;
            _hasOrigin = source != null;
            if (source == null) return;
            CaptureOrigin(source);
            _sourceGroup = source.GetComponent<CanvasGroup>();
            if (_sourceGroup == null) _sourceGroup = source.gameObject.AddComponent<CanvasGroup>();
            _sourceAlpha = _sourceGroup.alpha;
            _sourceGroup.alpha = 0f;
            rect.localPosition = _originPosition;
            rect.localScale = _originScale;
            var reduced = GetComponentInParent<ScreenRenderer>()?.ReduceMotion ?? GameLaunch.Settings.ReduceMotion;
            rect.localRotation = reduced ? _originRotation : _originRotation * Quaternion.Euler(0f, 0f, -5f);
            if (_shine == null)
            {
                _shine = Ui.Panel("Zoom shine", _zoomed.transform, Color.white);
                Ui.Stretch(_shine.rectTransform);
            }
            _shine.gameObject.SetActive(!reduced);
            _motion = Sequence.Create(useUnscaledTime: true)
                .Group(Tween.LocalPosition(rect, _originPosition, Vector3.zero, LiftDuration, Ease.OutCubic, useUnscaledTime: true))
                .Group(Tween.Scale(rect, _originScale, Vector3.one, LiftDuration, reduced ? Ease.OutCubic : Ease.OutBack, useUnscaledTime: true))
                .Group(Tween.LocalRotation(rect, rect.localRotation, Quaternion.identity, LiftDuration, Ease.OutCubic, useUnscaledTime: true));
            if (!reduced) _motion.Group(Tween.Alpha(_shine, 0.16f, 0f, LiftDuration, Ease.OutCubic, useUnscaledTime: true));
        }

        private void CaptureOrigin(RectTransform source)
        {
            var parent = _backdrop.rectTransform;
            _originPosition = parent.InverseTransformPoint(source.TransformPoint(source.rect.center));
            var relative = new Vector3(source.lossyScale.x / parent.lossyScale.x, source.lossyScale.y / parent.lossyScale.y, 1f);
            _originScale = Vector3.Scale(relative, new Vector3(source.rect.width / CardSize.x, source.rect.height / CardSize.y, 1f));
            _originRotation = Quaternion.Inverse(parent.rotation) * source.rotation;
        }

        /// <summary>Dismisses input immediately while the card's picture returns to its source.</summary>
        public void Close()
        {
            if (!_open) return;
            _open = false;
            _motion.Stop();
            _backdrop.raycastTarget = false;
            if (_explanationButton != null) _explanationButton.gameObject.SetActive(false);
            if (!_hasOrigin) { CloseImmediately(); return; }
            if (_source != null && _source.gameObject.activeInHierarchy) CaptureOrigin(_source);
            var rect = (RectTransform)_zoomed.transform;
            _motion = Sequence.Create(useUnscaledTime: true)
                .Group(Tween.LocalPosition(rect, rect.localPosition, _originPosition, ReturnDuration, Ease.InOutCubic, useUnscaledTime: true))
                .Group(Tween.Scale(rect, rect.localScale, _originScale, ReturnDuration, Ease.InOutCubic, useUnscaledTime: true))
                .Group(Tween.LocalRotation(rect, rect.localRotation, _originRotation, ReturnDuration, Ease.InOutCubic, useUnscaledTime: true))
                .ChainCallback(CloseImmediately);
        }

        /// <summary>Privacy covers and scene teardown discard the picture and restore any source at once.</summary>
        public void CloseImmediately()
        {
            _motion.Stop();
            _open = false;
            if (_sourceGroup != null)
            {
                _sourceGroup.alpha = _sourceAlpha;

            }
            _hasOrigin = false;
            _sourceGroup = null;
            _source = null;
            if (_backdrop != null) _backdrop.gameObject.SetActive(false);
        }

        private void OnDisable() => CloseImmediately();

        /// <summary>A full card with its How to Play link; also used beside a play menu.</summary>
        public CardView Create(Transform parent, CardDefinition definition, CardPlacement placement = default)
        {
            var card = Instantiate(zoomedCardPrefab, parent, false);
            card.name = $"Zoomed {definition.Id}";
            var group = card.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;
            card.Show(definition, Visual(definition), placement);
            var button = new UiStyle(headingFont, null, null, roundedSprite).PrimaryButton(card.transform, "HOW IT WORKS", () =>
                {
                    var shown = card.Definition;
                    var besidePlayMenu = card != _zoomed;
                    CloseImmediately();
                    HowItWorksChosen?.Invoke(shown, besidePlayMenu);
                }, size: Tokens.Type.Caption);
            button.name = "How it works";
            button.gameObject.AddComponent<CanvasGroup>().ignoreParentGroups = true;
            var size = ((RectTransform)card.transform).sizeDelta;
            Ui.Place((RectTransform)button.transform, size.x - 220f, size.y + ButtonGap, 220f, ButtonHeight);
            return card;
        }

        private CardVisual Visual(CardDefinition definition) => library != null ? library.Find(definition.Id) : null;
    }
}
