using PrimeTween;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace StarCartel.Presentation
{
    /// <summary>The viewer's crystal, with a persistent open state and a scrollable drawer inside the safe area.</summary>
    public sealed class VaultBubble : MonoBehaviour
    {
        private RectTransform _drawer;
        private CanvasGroup _group;
        private Sequence _motion;
        private int _viewer = -1;
        private bool _payment;
        private bool _reduceMotion;
        private Vector2? _pressedAt;
        private bool _pointerDragged;
        public bool IsOpen { get; private set; }

        public RectTransform Build(UiStyle style, Sprite crystal, int viewer, bool payment, bool reduceMotion)
        {
            _motion.Stop();
            if (_viewer != viewer) { IsOpen = false; _payment = false; }
            if (payment && !_payment) IsOpen = true;
            _viewer = viewer;
            _payment = payment;
            _reduceMotion = reduceMotion;
            Ui.Clear(transform);
            var button = Ui.Button("Vault crystal", transform, style.BodyFont, Tokens.Type.Label, "",
                CardPalette.Crystal, Tokens.Colors.Text, crystal != null ? crystal : Resources.Load<Sprite>("GameScreen/VaultCrystal") ?? VaultCrystal.Placeholder, Toggle);
            button.image.type = Image.Type.Simple;
            Ui.Stretch((RectTransform)button.transform);
            var panel = style.Panel("Vault cards", transform, catchesClicks: true);
            _drawer = panel.rectTransform;
            var safe = (RectTransform)transform.parent;
            var width = Mathf.Min(360f, safe.rect.width - 32f);
            var height = Mathf.Min(460f, safe.rect.height - 32f);
            Ui.Place(_drawer, 0f, 0f, width, height);
            var centre = safe.InverseTransformPoint(((RectTransform)transform).TransformPoint(((RectTransform)transform).rect.center));
            var x = Mathf.Clamp(centre.x - width / 2f, safe.rect.xMin + 16f, safe.rect.xMax - width - 16f);
            var y = Mathf.Clamp(centre.y + height + ((RectTransform)transform).rect.height / 2f + 12f,
                safe.rect.yMin + height + 16f, safe.rect.yMax - 16f);
            _drawer.position = safe.TransformPoint(new Vector3(x, y, 0f));
            _group = _drawer.gameObject.AddComponent<CanvasGroup>();
            var title = style.Heading("Vault title", _drawer, "VAULT", Tokens.Type.Label, colour: CardPalette.Crystal);
            Ui.Place(title.rectTransform, 16f, 8f, width - 32f, 28f);
            var viewport = Ui.Stretch(Ui.Rect("Viewport", _drawer, typeof(RectMask2D)), 8f, 44f, 8f, 8f);
            var content = Ui.Rect("Cards", viewport);
            Ui.Place(content, 0f, 0f, width - 16f, height - 52f);
            var scroll = _drawer.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            _drawer.gameObject.SetActive(IsOpen);
            return content;
        }

        private void Toggle() => SetOpen(!IsOpen);

        public void SetOpen(bool open)
        {
            if (_drawer == null || IsOpen == open) return;
            IsOpen = open;
            _motion.Stop();
            _drawer.gameObject.SetActive(true);
            _group.blocksRaycasts = open;
            _group.interactable = open;
            if (_reduceMotion)
            {
                _group.alpha = 1f;
                _drawer.localScale = Vector3.one;
                _drawer.gameObject.SetActive(open);
                return;
            }
            var target = open ? 1f : 0f;
            _motion = Sequence.Create(useUnscaledTime: true).Group(Tween.Alpha(_group, open ? 0f : _group.alpha, target, 0.16f, Ease.OutCubic, useUnscaledTime: true))
                .Group(Tween.Scale(_drawer, open ? Vector3.one * 0.94f : _drawer.localScale,
                    open ? Vector3.one : Vector3.one * 0.94f, 0.16f, Ease.OutCubic, useUnscaledTime: true));
            if (!open) _motion.ChainCallback(() => { if (_drawer != null) _drawer.gameObject.SetActive(false); });
        }

        public void CloseOutside(Vector2 position)
        {
            if (!IsOpen || _drawer == null) return;
            if (RectTransformUtility.RectangleContainsScreenPoint((RectTransform)transform, position)
                || RectTransformUtility.RectangleContainsScreenPoint(_drawer, position)) return;
            SetOpen(false);
        }

        private void Update()
        {
            var pointer = Pointer.current;
            if (pointer == null) return;
            var position = pointer.position.ReadValue();
            if (pointer.press.wasPressedThisFrame)
            {
                _pressedAt = position;
                _pointerDragged = false;
            }
            if (!_pressedAt.HasValue) return;
            var threshold = EventSystem.current != null ? EventSystem.current.pixelDragThreshold : 5;
            _pointerDragged |= (position - _pressedAt.Value).sqrMagnitude >= threshold * threshold;
            if (!pointer.press.wasReleasedThisFrame) return;
            _pressedAt = null;
            if (!_pointerDragged) CloseOutside(position);
        }

        private void OnDisable()
        {
            _motion.Stop();
            _pressedAt = null;
        }
    }
}
