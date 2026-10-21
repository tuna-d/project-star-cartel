using System.Collections.Generic;
using PrimeTween;
using TMPro;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;

namespace StarCartel.Presentation
{
    /// <summary>
    /// Every entry the viewer may see, oldest first. Follows new entries only while at the bottom.
    /// Built by Star Cartel → Build Game Scene.
    /// </summary>
    public sealed class MoveLogView : MonoBehaviour
    {
        private const float LineHeight = 30f;
        private const float FadeDuration = 0.15f;

        [SerializeField] private ScrollRect scroll;
        [SerializeField] private TMP_Text hint;
        [SerializeField] private TMP_FontAsset newestFont;
        [SerializeField] private TMP_FontAsset olderFont;
        [SerializeField] private Button bubble;
        [SerializeField] private RectTransform drawer;
        [FormerlySerializedAs("toast")] [SerializeField] private TMP_Text newestEntry;
        [SerializeField] private TMP_Text unread;

        private readonly List<string> _entries = new List<string>();
        private readonly List<TMP_Text> _lines = new List<TMP_Text>();
        private Tween _fade;
        private Tween _opening;
        private int _unread;
        private bool _isOpen;

        public bool IsOpen => _isOpen;

        private void Awake()
        {
            bubble.onClick.AddListener(Toggle);
            drawer.gameObject.SetActive(false);
            UpdatePill();
        }

        public void Toggle()
        {
            _opening.Stop();
            _isOpen = !IsOpen;
            var opening = _isOpen;
            var group = drawer.GetComponent<CanvasGroup>();
            group.blocksRaycasts = opening;
            group.interactable = opening;
            PositionPopovers();
            if (!opening)
            {
                if (GameLaunch.Settings.ReduceMotion) drawer.gameObject.SetActive(false);
                else _opening = Tween.Scale(drawer, drawer.localScale, Vector3.one * 0.92f, FadeDuration)
                    .OnComplete(() => drawer.gameObject.SetActive(false));
                return;
            }
            drawer.gameObject.SetActive(true);
            _unread = 0;
            UpdatePill();
            Layout(AtBottom);
            drawer.localScale = Vector3.one;
            if (!GameLaunch.Settings.ReduceMotion)
                _opening = Tween.Scale(drawer, Vector3.one * 0.92f, Vector3.one, FadeDuration);
        }

        /// <summary>Dismisses the drawer when the player clicks or taps another part of the game screen (GameScreen leaves out drags).</summary>
        public void CloseOutside(Vector2 position)
        {
            if (!IsOpen || RectTransformUtility.RectangleContainsScreenPoint(drawer, position) ||
                RectTransformUtility.RectangleContainsScreenPoint((RectTransform)bubble.transform, position)) return;
            Toggle();
        }

        private void Update()
        {
            PositionPopovers();
        }

        private void PositionPopovers()
        {
            // The pill opens down over the Table, including after a portrait/landscape resize.
            var parent = (RectTransform)transform.parent;
            var width = Mathf.Max(1f, Mathf.Min(540f, parent.rect.width - 16f));
            PlacePopover(drawer, parent, width, Mathf.Min(300f, parent.rect.height - 16f));
        }

        private void PlacePopover(RectTransform popover, RectTransform parent, float width, float height)
        {
            height = Mathf.Max(1f, height);
            var root = (RectTransform)transform;
            var corner = (Vector2)parent.InverseTransformPoint(root.TransformPoint(new Vector2(root.rect.xMin, root.rect.yMax)));
            var desiredLeft = corner.x + root.rect.width - width;
            var left = Mathf.Clamp(desiredLeft, parent.rect.xMin + 8f, parent.rect.xMax - width - 8f);
            var top = Mathf.Clamp(corner.y - root.rect.height - 8f, parent.rect.yMin + height + 8f, parent.rect.yMax - 8f);
            Ui.Place(popover, left - corner.x, corner.y - top, width, height);
        }

        private void UpdatePill(int arrived = 0)
        {
            if (!IsOpen) _unread += arrived;
            newestEntry.text = _entries.Count == 0 ? "No moves yet" : _entries[_entries.Count - 1];
            newestEntry.gameObject.SetActive(true);
            unread.text = _unread.ToString();
            unread.gameObject.SetActive(_unread > 0);
        }

        /// <summary>Reconciles the played history without moving a viewer who has scrolled back.</summary>
        public void Show(IReadOnlyList<string> entries)
        {
            var prefix = entries.Count >= _entries.Count;
            for (var i = 0; prefix && i < _entries.Count; i++) prefix = entries[i] == _entries[i];
            if (prefix && entries.Count == _entries.Count) return;
            _fade.Stop();
            var follow = AtBottom;
            // A rebuilt history (another viewer's in hot-seat) brings no unread entries.
            var arrived = prefix;
            var previousCount = _entries.Count;
            if (!prefix)
            {
                Ui.Clear(scroll.content);
                _entries.Clear();
                _lines.Clear();
                _unread = 0;
                scroll.StopMovement();
                follow = true;
            }
            for (var i = _entries.Count; i < entries.Count; i++) Append(entries[i]);
            if (_lines.Count > 0) _lines[_lines.Count - 1].alpha = 1f;
            Layout(follow);
            if (entries.Count == 0)
            {
                _opening.Stop();
                _isOpen = false;
                drawer.gameObject.SetActive(false);
                _unread = 0;
            }
            UpdatePill(arrived ? entries.Count - previousCount : 0);
        }

        /// <summary>Adds the next played event, fading it in and following it if the viewer is at the bottom.</summary>
        public void Add(string entry)
        {
            var follow = AtBottom;
            _fade.Stop();
            Append(entry);
            var line = _lines[_lines.Count - 1];
            line.alpha = 1f;
            if (IsOpen && !GameLaunch.Settings.ReduceMotion)
                _fade = Tween.Alpha(line, 0f, 1f, FadeDuration, Ease.Linear);
            Layout(follow);
            UpdatePill(1);
        }

        /// <summary>Names the speed-up key during playback; otherwise the hint is empty.</summary>
        public void ShowHint(string key) =>
            hint.text = string.IsNullOrEmpty(key) ? "" : $"{key.ToUpperInvariant()}: FASTER";

        private bool AtBottom => scroll.content.anchoredPosition.y >=
            Mathf.Max(0f, scroll.content.rect.height - scroll.viewport.rect.height) - 0.5f;

        private void Append(string entry)
        {
            if (_lines.Count > 0)
            {
                var older = _lines[_lines.Count - 1];
                older.font = olderFont;
                older.color = Tokens.Colors.TextMuted;
                older.alpha = 1f;
            }
            _entries.Add(entry);
            var line = Ui.Text("Entry", scroll.content, newestFont, Tokens.Type.Caption, Tokens.Colors.Text,
                TextAlignmentOptions.Left, entry);
            var rect = line.rectTransform;
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = rect.pivot = new Vector2(1f, 1f);
            rect.offsetMin = new Vector2(0f, -_entries.Count * LineHeight);
            rect.offsetMax = new Vector2(0f, -(_entries.Count - 1) * LineHeight);
            _lines.Add(line);
        }

        private void Layout(bool follow)
        {
            scroll.content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,
                Mathf.Max(scroll.viewport.rect.height, _entries.Count * LineHeight));
            if (follow)
            {
                scroll.StopMovement();
                scroll.content.anchoredPosition = new Vector2(0f,
                    Mathf.Max(0f, scroll.content.rect.height - scroll.viewport.rect.height));
            }
        }

        private void OnDisable()
        {
            _fade.Stop();
            _opening.Stop();
        }
    }
}
