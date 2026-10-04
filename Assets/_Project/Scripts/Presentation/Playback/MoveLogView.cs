using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StarCartel.Presentation
{
    /// <summary>
    /// The last entries of the Move Log beside the piles, oldest at the top and the newest highlighted at the bottom.
    /// The screen sets them from the <see cref="Interaction.ScreenModel.RecentMoves"/>; while events play, each event's
    /// line joins at the bottom as it plays, fading in, and the header says which key speeds them up instead of offering
    /// the whole log. Clicking it asks to open the whole Move Log. Built by Star Cartel → Build Game Scene.
    /// </summary>
    public sealed class MoveLogView : MonoBehaviour
    {
        private const float FadeDuration = 0.15f;

        [Tooltip("The entry lines, top to bottom: the newest entry is on the last.")]
        [SerializeField] private TMP_Text[] lines;
        [SerializeField] private TMP_Text hint;
        [SerializeField] private Button openButton;
        [SerializeField] private TMP_FontAsset newestFont;
        [SerializeField] private TMP_FontAsset olderFont;

        private readonly List<string> _entries = new List<string>();
        private string _speedUpKey;
        private float _fade = 1f;

        /// <summary>The player asks to see the whole Move Log.</summary>
        public event Action Opened;

        private void Awake() => openButton.onClick.AddListener(() => Opened?.Invoke());

        /// <summary>Shows <paramref name="entries"/>, the newest last, at once.</summary>
        public void Show(IReadOnlyList<string> entries)
        {
            _entries.Clear();
            _entries.AddRange(entries);
            _fade = 1f;
            Draw();
        }

        /// <summary>Adds <paramref name="entry"/> as the newest, fading in, and drops the oldest past the lines there are.</summary>
        public void Add(string entry)
        {
            _entries.Add(entry);
            _fade = 0f;
            Draw();
        }

        /// <summary>Shows the hint for the speed-up key, <paramref name="key"/>, in the header; null offers the whole log again.</summary>
        public void ShowHint(string key)
        {
            _speedUpKey = string.IsNullOrEmpty(key) ? null : key.ToUpperInvariant();
            hint.text = _speedUpKey == null ? "SEE ALL" : $"{_speedUpKey}: FASTER";
        }

        private void Draw()
        {
            var first = Mathf.Max(0, _entries.Count - lines.Length);
            var shown = _entries.Count - first;
            for (var i = 0; i < lines.Length; i++)
            {
                // The entries fill the lines from the bottom, so the newest is always on the last line.
                var entry = i - (lines.Length - shown);
                var line = lines[i];
                line.text = entry >= 0 ? _entries[first + entry] : "";
                var newest = i == lines.Length - 1;
                line.font = newest ? newestFont : olderFont;
                line.color = newest ? CardPalette.Text : CardPalette.TextMuted;
            }
            lines[lines.Length - 1].alpha = _fade;
        }

        private void Update()
        {
            if (_fade >= 1f) return;
            _fade = Mathf.Min(1f, _fade + Time.deltaTime / FadeDuration);
            lines[lines.Length - 1].alpha = _fade;
        }
    }
}
