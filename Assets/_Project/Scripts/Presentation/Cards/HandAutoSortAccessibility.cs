using UnityEngine;
using UnityEngine.Accessibility;
using UnityEngine.UI;

namespace StarCartel.Presentation
{
    /// <summary>Exposes the icon's name, state and action to Unity's screen reader hierarchy.</summary>
    public sealed class HandAutoSortAccessibility : MonoBehaviour
    {
        private AccessibilityHierarchy _hierarchy;
        private AccessibilityNode _node;
        private bool _initialized;
        private bool _autoSort;

        private void OnEnable()
        {
            if (_initialized) Register();
        }

        public void Init(bool enabled)
        {
            _autoSort = enabled;
            _initialized = true;
            Unregister();
            if (isActiveAndEnabled) Register();
        }

        private void Register()
        {
            Unregister();
            _hierarchy = AssistiveSupport.activeHierarchy ?? new AccessibilityHierarchy();
            _node = _hierarchy.AddNode("Auto-sort");
            _node.role = AccessibilityRole.Button;
            _node.value = _autoSort ? "On" : "Off";
            _node.state = _autoSort ? AccessibilityState.Selected : AccessibilityState.None;
            _node.frameGetter = () =>
            {
                var corners = new Vector3[4];
                ((RectTransform)transform).GetWorldCorners(corners);
                var bottom = RectTransformUtility.WorldToScreenPoint(null, corners[0]);
                var top = RectTransformUtility.WorldToScreenPoint(null, corners[2]);
                return Rect.MinMaxRect(bottom.x, bottom.y, top.x, top.y);
            };
            _node.invoked += () =>
            {
                var button = GetComponent<Button>();
                if (!button.IsInteractable()) return false;
                button.onClick.Invoke();
                return true;
            };
            if (!GetComponent<Button>().IsInteractable()) _node.state |= AccessibilityState.Disabled;
            AssistiveSupport.activeHierarchy = _hierarchy;
        }

        private void OnDisable() => Unregister();

        /// <summary>Removes the node from the hierarchy it was added to, even if another hierarchy has become active since.</summary>
        private void Unregister()
        {
            if (_node != null) _hierarchy.RemoveNode(_node);
            _node = null;
            _hierarchy = null;
        }
    }
}
