using System.Collections.Generic;
using PrimeTween;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StarCartel.Presentation
{
    /// <summary>
    /// Every entry the viewer may see, oldest first. Follows new entries only while at the bottom.
    /// Built by Star Cartel → Build Game Scene.
    /// </summary>
    public sealed class MoveLogView : MonoBehaviour
    {
        private const float MinimumEntryHeight = 30f;
        private const int MaxEntryLines = 2;
        private const float FadeDuration = 0.15f;

        [SerializeField] private ScrollRect scroll;
        [SerializeField] private TMP_Text hint;
        [SerializeField] private TMP_FontAsset newestFont;
        [SerializeField] private TMP_FontAsset olderFont;
        [SerializeField] private Button bubble;
        [SerializeField] private RectTransform window;

        private readonly List<string> _entries = new List<string>();
        private readonly List<TMP_Text> _lines = new List<TMP_Text>();
        private Tween _fade;
        private Tween _opening;
        private bool _isOpen;
        private TMP_Text _marked;
        private Color _markedColour;
        private int _laidOutEntries;
        private float _layoutWidth;

        public bool IsOpen => _isOpen;

        /// <summary>Raised when the window opens, by the LOG pill or by VIEW IN LOG on a panel.</summary>
        public event System.Action Opened;

        private void Awake()
        {
            bubble.onClick.AddListener(Toggle);
            window.GetComponent<Image>().sprite = Surfaces.OpaqueGlass;
            window.gameObject.SetActive(false);
        }

        public void Toggle()
        {
            _opening.Stop();
            _isOpen = !IsOpen;
            var opening = _isOpen;
            var group = window.GetComponent<CanvasGroup>();
            group.blocksRaycasts = opening;
            group.interactable = opening;
            PositionWindow();
            if (!opening)
            {
                UnmarkEntry();
                if (GameLaunch.Settings.ReduceMotion) window.gameObject.SetActive(false);
                else _opening = Tween.Scale(window, window.localScale, Vector3.one * 0.92f, FadeDuration)
                    .OnComplete(() => window.gameObject.SetActive(false));
                return;
            }
            window.gameObject.SetActive(true);
            Layout(AtBottom);
            window.localScale = Vector3.one;
            if (!GameLaunch.Settings.ReduceMotion)
                _opening = Tween.Scale(window, Vector3.one * 0.92f, Vector3.one, FadeDuration);
            Opened?.Invoke();
        }

        /// <summary>
        /// Opens the window scrolled to the entry at <paramref name="index"/>, centred in the view, and marks it in the accent colour
        /// until the window closes. An index past the last entry opens the log at the bottom.
        /// </summary>
        public void OpenAt(int index)
        {
            if (!IsOpen) Toggle();
            UnmarkEntry();
            Layout(false);
            if (index < 0 || index >= _lines.Count)
            {
                Layout(true);
                return;
            }
            var maxScroll = Mathf.Max(0f, scroll.content.rect.height - scroll.viewport.rect.height);
            var entry = _lines[index].rectTransform;
            var centred = -entry.anchoredPosition.y + (entry.rect.height - scroll.viewport.rect.height) / 2f;
            scroll.StopMovement();
            scroll.content.anchoredPosition = new Vector2(0f, Mathf.Clamp(centred, 0f, maxScroll));
            _marked = _lines[index];
            _markedColour = _marked.color;
            _marked.color = Tokens.Colors.Accent;
        }

        /// <summary>The entry <see cref="OpenAt"/> marked, which is drawn in the accent colour; null when none is.</summary>
        public string MarkedEntry => _marked != null ? _marked.text : null;

        private void UnmarkEntry()
        {
            if (_marked != null) _marked.color = _markedColour;
            _marked = null;
        }

        /// <summary>Dismisses the window when the player clicks or taps another part of the game screen (GameScreen leaves out drags).</summary>
        public void CloseOutside(Vector2 position)
        {
            if (!IsOpen || RectTransformUtility.RectangleContainsScreenPoint(window, position) ||
                RectTransformUtility.RectangleContainsScreenPoint((RectTransform)bubble.transform, position)) return;
            Toggle();
        }

        private readonly List<Transform> _stayAbove = new List<Transform>();

        /// <summary>
        /// Keeps the open window in front of <paramref name="panel"/>, one of the panels that open beside the LOG pill and draw themselves
        /// to the front when they do (the Turn Recap, the Action Summary). The decision overlays stay above the window.
        /// </summary>
        public void StayAbove(Transform panel) => _stayAbove.Add(panel);

        private void LateUpdate()
        {
            if (!IsOpen) return;
            var front = -1;
            foreach (var panel in _stayAbove)
                if (panel != null && panel.parent == transform.parent) front = Mathf.Max(front, panel.GetSiblingIndex());
            if (front > transform.GetSiblingIndex()) transform.SetSiblingIndex(front);
        }

        private void Update()
        {
            var size = window.sizeDelta;
            var follow = IsOpen && AtBottom;
            PositionWindow();
            if (IsOpen && size != window.sizeDelta) Layout(follow);
        }

        private void PositionWindow()
        {
            // Keep the window centred in the safe area, including after a device resize.
            var parent = (RectTransform)transform.parent;
            window.anchorMin = window.anchorMax = window.pivot = new Vector2(0.5f, 0.5f);
            window.sizeDelta = new Vector2(Mathf.Max(1f, Mathf.Min(540f, parent.rect.width - 16f)),
                Mathf.Max(1f, Mathf.Min(300f, parent.rect.height - 16f)));
            window.position = parent.TransformPoint(parent.rect.center);
        }

        /// <summary>Closes the reading window before Esc cancels a game decision or opens Pause.</summary>
        public bool Close()
        {
            if (!IsOpen) return false;
            Toggle();
            return true;
        }

        /// <summary>Reconciles the played history without moving a viewer who has scrolled back.</summary>
        public void Show(IReadOnlyList<string> entries)
        {
            var prefix = entries.Count >= _entries.Count;
            for (var i = 0; prefix && i < _entries.Count; i++) prefix = entries[i] == _entries[i];
            if (prefix && entries.Count == _entries.Count) return;
            _fade.Stop();
            var follow = AtBottom;
            if (!prefix)
            {
                Ui.Clear(scroll.content);
                _marked = null;
                _entries.Clear();
                _lines.Clear();
                _laidOutEntries = 0;
                ScrollToBottom();
                follow = true;
            }
            for (var i = _entries.Count; i < entries.Count; i++) Append(entries[i]);
            if (_lines.Count > 0) _lines[_lines.Count - 1].alpha = 1f;
            Layout(follow);
            if (entries.Count == 0)
            {
                _opening.Stop();
                _isOpen = false;
                window.gameObject.SetActive(false);
            }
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
                _laidOutEntries = Mathf.Min(_laidOutEntries, _lines.Count - 1);
                var older = _lines[_lines.Count - 1];
                older.font = olderFont;
                older.color = Tokens.Colors.TextMuted;
                older.alpha = 1f;
            }
            _entries.Add(entry);
            var line = Ui.Text("Entry", scroll.content, newestFont, Tokens.Type.Scaled(Tokens.Type.Caption), Tokens.Colors.Text,
                TextAlignmentOptions.TopLeft, entry, scaled: false);
            line.textWrappingMode = TextWrappingModes.Normal;
            line.overflowMode = TextOverflowModes.Overflow;
            line.maxVisibleLines = MaxEntryLines;
            var rect = line.rectTransform;
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = rect.pivot = new Vector2(1f, 1f);
            rect.sizeDelta = Vector2.zero;
            _lines.Add(line);
        }

        private void Layout(bool follow)
        {
            // TMP can measure the rendered lines once the window is active.
            if (!IsOpen) return;
            var width = scroll.viewport.rect.width;
            if (!Mathf.Approximately(width, _layoutWidth))
            {
                _layoutWidth = width;
                _laidOutEntries = 0;
            }
            var nextTop = _laidOutEntries == 0 ? 0f : -_lines[_laidOutEntries - 1].rectTransform.offsetMin.y;
            for (; _laidOutEntries < _lines.Count; _laidOutEntries++)
            {
                var entry = _lines[_laidOutEntries];
                entry.ForceMeshUpdate();
                var info = entry.textInfo;
                var lastLine = Mathf.Min(info.lineCount, MaxEntryLines) - 1;
                var textHeight = lastLine < 0 ? 0f : info.lineInfo[0].ascender - info.lineInfo[lastLine].descender;
                var height = Mathf.Max(MinimumEntryHeight, Mathf.Ceil(textHeight));
                entry.rectTransform.offsetMin = new Vector2(0f, -nextTop - height);
                entry.rectTransform.offsetMax = new Vector2(0f, -nextTop);
                nextTop += height;
            }
            scroll.content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,
                Mathf.Max(scroll.viewport.rect.height, nextTop));
            if (follow) ScrollToBottom();
        }

        private void ScrollToBottom()
        {
            scroll.StopMovement();
            scroll.content.anchoredPosition = new Vector2(0f,
                Mathf.Max(0f, scroll.content.rect.height - scroll.viewport.rect.height));
        }

        private void OnDisable()
        {
            _fade.Stop();
            _opening.Stop();
        }
    }
}
