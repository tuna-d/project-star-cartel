using PrimeTween;
using UnityEngine;
using UnityEngine.UI;

namespace StarCartel.Presentation
{
    /// <summary>The viewer's Vault door, with a persistent open state and a scrollable drawer inside the safe area.</summary>
    public sealed class VaultBubble : MonoBehaviour
    {
        /// <summary>The established Vault button anchor, used by flights and drawer feedback.</summary>
        public const string CrystalName = "Vault crystal";

        private RectTransform _drawer;
        private CanvasGroup _group;
        private Sequence _motion;
        private RectTransform _dial;
        private Tween _dialMotion;
        private float _dialAngle;
        private Image _door;
        private Tween _flash;
        private int _viewer = -1;
        private bool _paying;
        private bool _reduceMotion;
        private int _homeIndex = -1;
        public bool IsOpen { get; private set; }

        /// <summary>
        /// Draws the door and the drawer, and returns where the drawer's cards go. While the viewer pays
        /// (<paramref name="paying"/>) the Table's first column holds the Vault's cards instead: the drawer stays closed and cannot be opened.
        /// </summary>
        public RectTransform Build(UiStyle style, int viewer, bool paying, bool reduceMotion, Sprite doorSprite)
        {
            _motion.Stop();
            _dialMotion.Stop();
            _flash.Stop();
            if (_viewer != viewer) _dialAngle = 0f;
            if (_viewer != viewer || paying) IsOpen = false;
            _viewer = viewer;
            _paying = paying;
            _reduceMotion = reduceMotion;
            Ui.Clear(transform);
            var button = Ui.Button(CrystalName, transform, style.BodyFont, Tokens.Type.Label, "",
                Color.clear, Tokens.Colors.Text, null, Toggle);
            Ui.Stretch((RectTransform)button.transform);
            _dial = Ui.Stretch(Ui.Rect("Dial", button.transform));
            _dial.localEulerAngles = Vector3.forward * _dialAngle;
            // The artwork stays upright; only the separate outer ticks turn on a receipt.
            var diameter = Mathf.Min(((RectTransform)transform).rect.width, ((RectTransform)transform).rect.height);
            _dial.anchorMin = _dial.anchorMax = _dial.pivot = new Vector2(0.5f, 0.5f);
            _dial.sizeDelta = new Vector2(diameter, diameter);
            _dial.anchoredPosition = Vector2.zero;
            for (var tick = 0; tick < 24; tick++)
            {
                var angle = tick * 15f * Mathf.Deg2Rad;
                var mark = Ui.Panel("Tick", _dial, CardPalette.WithAlpha(Tokens.Colors.Accent, tick % 4 == 0 ? 0.9f : 0.55f));
                var rect = mark.rectTransform;
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
                rect.sizeDelta = new Vector2(2f, tick % 4 == 0 ? 7f : 4f);
                rect.anchoredPosition = new Vector2(Mathf.Sin(angle), Mathf.Cos(angle)) * (diameter / 2f - 3f);
                rect.localEulerAngles = Vector3.back * tick * 15f;
            }
            var door = Ui.Rect("Door", button.transform, typeof(Image)).GetComponent<Image>();
            _door = door;
            Ui.Stretch(door.rectTransform, 8f, 8f, 8f, 8f);
            door.sprite = doorSprite;
            door.preserveAspect = true;
            door.raycastTarget = false;
            button.targetGraphic = door;
            var panel = style.Panel("Vault cards", transform, catchesClicks: true);
            _drawer = panel.rectTransform;
            var safe = (RectTransform)transform.parent;
            var icon = GameAreas.LocalRect(safe, (RectTransform)transform);
            var placed = GameAreas.ShelfUnder(icon, new Vector2(360f, 460f), safe.rect);
            var width = placed.width;
            var height = placed.height;
            Ui.Place(_drawer, 0f, 0f, width, height);
            _drawer.position = safe.TransformPoint(new Vector3(placed.xMin, placed.yMax, 0f));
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
            Raise(IsOpen);
            return content;
        }

        /// <summary>
        /// An open drawer lies over the hand and the rest of the screen (it now opens under the icon, which in portrait is
        /// where the hand is); closed, the Vault goes back to its place in the drawing order.
        /// </summary>
        private void Raise(bool open)
        {
            if (open)
            {
                if (_homeIndex < 0) _homeIndex = transform.GetSiblingIndex();
                transform.SetAsLastSibling();
            }
            else if (_homeIndex >= 0)
            {
                transform.SetSiblingIndex(_homeIndex);
                _homeIndex = -1;
            }
        }

        private void Toggle() => SetOpen(!IsOpen);

        /// <summary>A receipt turns the 24-tick dial one notch; totals counting up do not each turn it again.</summary>
        public void TurnDial(bool reduceMotion)
        {
            if (reduceMotion || _dial == null) return;
            _dialMotion.Stop();
            _flash.Stop();
            _door.color = Tokens.Colors.Accent;
            _flash = Tween.Color(_door, Tokens.Colors.Accent, Color.white, 0.32f, Ease.OutCubic, useUnscaledTime: true);
            var from = _dialAngle + Mathf.DeltaAngle(_dialAngle, _dial.localEulerAngles.z);
            _dialAngle += 15f;
            _dialMotion = Tween.Custom(from, _dialAngle, 0.32f,
                angle => _dial.localEulerAngles = Vector3.forward * angle, Ease.OutCubic, useUnscaledTime: true);
        }

        public void SetOpen(bool open)
        {
            if (_drawer == null || IsOpen == open || (_paying && open)) return;
            IsOpen = open;
            Raise(open);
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

        /// <summary>Closes the drawer for a click or tap outside the bubble and the drawer (GameScreen leaves out drags).</summary>
        public void CloseOutside(Vector2 position)
        {
            if (!IsOpen || _drawer == null) return;
            if (RectTransformUtility.RectangleContainsScreenPoint((RectTransform)transform, position)
                || RectTransformUtility.RectangleContainsScreenPoint(_drawer, position)) return;
            SetOpen(false);
        }

        private void OnDisable()
        {
            _motion.Stop();
            _dialMotion.Stop();
            _flash.Stop();
        }
    }
}
