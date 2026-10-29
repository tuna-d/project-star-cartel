using PrimeTween;
using UnityEngine;
using UnityEngine.UI;

namespace StarCartel.Presentation
{
    /// <summary>The viewer's Vault door, with a persistent open state and a scrollable drawer inside the safe area.</summary>
    public sealed class VaultBubble : MonoBehaviour
    {
        /// <summary>The established Vault button anchor, used by flights and shelf feedback.</summary>
        public const string CrystalName = "Vault crystal";

        private RectTransform _drawer;
        private CanvasGroup _group;
        private Sequence _motion;
        private RectTransform _dial;
        private Tween _dialMotion;
        private float _dialAngle;
        private int _viewer = -1;
        private bool _shelf;
        private bool _reduceMotion;
        private int _homeIndex = -1;
        public bool IsOpen { get; private set; }

        /// <summary>
        /// Draws the door and the drawer, and returns where the drawer's cards go. While the viewer pays
        /// (<paramref name="shelf"/>) the Vault Shelf replaces the drawer: it stays closed and cannot be opened.
        /// </summary>
        public RectTransform Build(UiStyle style, int viewer, bool shelf, bool reduceMotion)
        {
            _motion.Stop();
            _dialMotion.Stop();
            if (_viewer != viewer) _dialAngle = 0f;
            if (_viewer != viewer || shelf) IsOpen = false;
            _viewer = viewer;
            _shelf = shelf;
            _reduceMotion = reduceMotion;
            Ui.Clear(transform);
            var button = Ui.Button(CrystalName, transform, style.BodyFont, Tokens.Type.Label, "",
                Color.clear, Tokens.Colors.Text, null, Toggle);
            Ui.Stretch((RectTransform)button.transform);
            var door = Ui.Rect("Door", button.transform, typeof(VaultDoorGraphic)).GetComponent<VaultDoorGraphic>();
            Ui.Stretch(door.rectTransform);
            door.raycastTarget = false;
            button.targetGraphic = door;
            var dial = Ui.Rect("Dial", button.transform, typeof(VaultDoorGraphic)).GetComponent<VaultDoorGraphic>();
            Ui.Stretch(dial.rectTransform);
            dial.raycastTarget = false;
            dial.DrawDial();
            _dial = dial.rectTransform;
            _dial.localEulerAngles = Vector3.forward * _dialAngle;
            var panel = style.Panel("Vault cards", transform, catchesClicks: true);
            _drawer = panel.rectTransform;
            var safe = (RectTransform)transform.parent;
            var icon = GameAreas.LocalRect(safe, (RectTransform)transform);
            var placed = GameAreas.ShelfUnder(icon, new Vector2(Mathf.Min(360f, safe.rect.width - 32f), Mathf.Min(460f, safe.rect.height - 32f)),
                safe.rect, GameAreas.ShelfIconGap, GameAreas.ShelfEdgeMargin);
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
            var from = _dialAngle + Mathf.DeltaAngle(_dialAngle, _dial.localEulerAngles.z);
            _dialAngle += 15f;
            _dialMotion = Tween.Custom(from, _dialAngle, 0.32f,
                angle => _dial.localEulerAngles = Vector3.forward * angle, Ease.OutCubic, useUnscaledTime: true);
        }

        public void SetOpen(bool open)
        {
            if (_drawer == null || IsOpen == open || (_shelf && open)) return;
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
        }
    }
}
