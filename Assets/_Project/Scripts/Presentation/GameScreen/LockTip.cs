using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace StarCartel.Presentation
{
    /// <summary>
    /// The lock of a control that cannot be used now and the tooltip that says why ("Why can't I", decision 21). Put on the
    /// locked control: the tooltip shows while the pointer is over it, and a tap on a touch screen keeps it open until the
    /// next tap. The tooltip is a sibling-drawn panel the screen builds with <see cref="Create"/> and places itself.
    /// </summary>
    public sealed class LockTip : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
    {
        private const float PaddingX = 8f;
        private const float PaddingY = 5f;
        private const float FontSize = Tokens.Type.Caption;
        private RectTransform _tip;
        private bool _hover;
        private bool _pinned;

        /// <summary>The tooltip this lock opens; null before <see cref="Attach"/>.</summary>
        public RectTransform Tip => _tip;

        /// <summary>Whether the tooltip is showing.</summary>
        public bool IsShown => _tip != null && _tip.gameObject.activeSelf;

        /// <summary>Makes <paramref name="target"/> open <paramref name="tip"/> (hidden for now) when hovered or tapped.</summary>
        public static LockTip Attach(GameObject target, RectTransform tip)
        {
            var lockTip = target.GetComponent<LockTip>();
            if (lockTip == null) lockTip = target.AddComponent<LockTip>();
            lockTip._tip = tip;
            tip.gameObject.SetActive(false);
            return lockTip;
        }

        /// <summary>
        /// A tooltip panel under <paramref name="parent"/> reading <paramref name="reason"/>, <paramref name="width"/> wide
        /// and as tall as the text needs; the caller places it. Draws over its siblings and never catches the pointer.
        /// </summary>
        public static RectTransform Create(Transform parent, TMP_FontAsset font, string reason, float width)
        {
            // The shared modal glass behind the words; a CanvasGroup keeps the whole tip off the pointer, glass included.
            var rect = Ui.Rect("LockTip", parent, typeof(CanvasGroup));
            rect.GetComponent<CanvasGroup>().blocksRaycasts = false;
            var label = Ui.Text("Reason", rect, font, FontSize, Tokens.Colors.Text, TextAlignmentOptions.Left, reason);
            label.textWrappingMode = TextWrappingModes.Normal;
            label.raycastTarget = false;
            Ui.Stretch(label.rectTransform, PaddingX, PaddingY, PaddingX, PaddingY);
            var height = Mathf.Ceil(label.GetPreferredValues(reason, width - 2f * PaddingX, float.PositiveInfinity).y) + 2f * PaddingY;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(width, height);
            // Sized before the glass goes in, so its rim is cut to the tip; the glass goes behind the words.
            ModalGlass.Add(rect, Tokens.Colors.Accent);
            for (var i = 0; i < rect.childCount - 1; i++) rect.GetChild(1 + i).SetSiblingIndex(i);
            rect.SetAsLastSibling();
            return rect;
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            _hover = true;
            Show(true);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            _hover = false;
            if (!_pinned) Show(false);
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (!(eventData is ExtendedPointerEventData extended) || extended.pointerType != UIPointerType.Touch) return;
            _pinned = !_pinned;
            Show(_pinned || _hover);
        }

        private void Show(bool shown)
        {
            if (_tip == null) return;
            if (shown) _tip.SetAsLastSibling();
            _tip.gameObject.SetActive(shown);
        }

        private void OnDisable()
        {
            _hover = _pinned = false;
            if (_tip != null) _tip.gameObject.SetActive(false);
        }
    }
}
