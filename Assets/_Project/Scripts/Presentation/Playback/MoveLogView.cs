using System.Collections.Generic;
using PrimeTween;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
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
        [SerializeField] private TMP_Text toast;

        private readonly List<string> _entries = new List<string>();
        private readonly List<TMP_Text> _lines = new List<TMP_Text>();
        private Tween _fade;
        private Tween _opening;
        private float _toastLeft;

        public bool IsOpen => drawer.gameObject.activeSelf;

        private void Awake()
        {
            bubble.onClick.AddListener(Toggle);
            drawer.gameObject.SetActive(false);
            toast.gameObject.SetActive(false);
        }

        public void Toggle()
        {
            _opening.Stop();
            var opening = !IsOpen;
            drawer.gameObject.SetActive(opening);
            toast.gameObject.SetActive(false);
            PositionPopovers();
            if (!opening) return;
            transform.SetAsLastSibling();
            Layout(AtBottom);
            drawer.localScale = Vector3.one;
            if (!GameLaunch.Settings.ReduceMotion)
                _opening = Tween.Scale(drawer, Vector3.one * 0.92f, Vector3.one, FadeDuration);
        }

        /// <summary>Dismisses the drawer when the player touches another part of the game screen.</summary>
        public void CloseOutside(Vector2 position)
        {
            if (!IsOpen || RectTransformUtility.RectangleContainsScreenPoint(drawer, position) ||
                RectTransformUtility.RectangleContainsScreenPoint((RectTransform)bubble.transform, position)) return;
            Toggle();
        }

        private void Update()
        {
            PositionPopovers();
            if (Pointer.current != null && Pointer.current.press.wasReleasedThisFrame)
                CloseOutside(Pointer.current.position.ReadValue());
            if (_toastLeft <= 0f) return;
            _toastLeft -= Time.deltaTime;
            if (_toastLeft <= 0f) toast.gameObject.SetActive(false);
        }

        private void PositionPopovers()
        {
            // Open inward from either edge, including after a portrait/landscape resize.
            var parent = (RectTransform)transform.parent;
            var right = parent.InverseTransformPoint(transform.position).x > parent.rect.center.x;
            var width = Mathf.Min(540f, parent.rect.width - 96f);
            Ui.Place(drawer, right ? -width - 8f : ((RectTransform)transform).rect.width + 8f,
                0f, width, 300f);
            Ui.Place(toast.rectTransform, right ? -width - 8f : ((RectTransform)transform).rect.width + 8f,
                0f, width, 64f);
        }

        private void NotifyNewest()
        {
            if (IsOpen || _entries.Count == 0) return;
            toast.text = _entries[_entries.Count - 1];
            toast.gameObject.SetActive(true);
            _toastLeft = 2f;
            // The signal is static, including with Reduce Motion enabled.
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
                _entries.Clear();
                _lines.Clear();
                scroll.StopMovement();
                follow = true;
            }
            for (var i = _entries.Count; i < entries.Count; i++) Append(entries[i]);
            if (_lines.Count > 0) _lines[_lines.Count - 1].alpha = 1f;
            Layout(follow);
            if (entries.Count == 0)
            {
                drawer.gameObject.SetActive(false);
                toast.gameObject.SetActive(false);
                _toastLeft = 0f;
            }
            else NotifyNewest();
        }

        /// <summary>Adds the next played event, fading it in and following it if the viewer is at the bottom.</summary>
        public void Add(string entry)
        {
            var follow = AtBottom;
            _fade.Stop();
            Append(entry);
            var line = _lines[_lines.Count - 1];
            line.alpha = 1f;
            if (!GameLaunch.Settings.ReduceMotion)
                _fade = Tween.Alpha(line, 0f, 1f, FadeDuration, Ease.Linear);
            Layout(follow);
            NotifyNewest();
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
