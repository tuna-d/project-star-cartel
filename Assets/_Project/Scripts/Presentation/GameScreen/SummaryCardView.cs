using System;
using System.Collections.Generic;
using PrimeTween;
using StarCartel.GameCore;
using StarCartel.Interaction;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StarCartel.Presentation
{
    /// <summary>
    /// What just happened: a glass card that slides in from the right under the LOG pill when an action against the viewer
    /// has resolved, holds its summary for <see cref="SummaryQueue.HoldSeconds"/>, and slides out. It shows the player's
    /// avatar, the summary and before/after lines, thumbnails of the cards that changed hands and VIEW IN LOG, which opens the Move Log at
    /// the entry. It draws what the <see cref="SummaryQueue"/> says and decides nothing; Reduce Motion fades it instead.
    /// </summary>
    public sealed class SummaryCardView : MonoBehaviour
    {
        public const float Width = 440f;
        public const float Height = 176f;

        private const float Margin = 16f;
        private const float AvatarSize = 52f;
        private const float Padding = 16f;
        private const float LineGap = 4f;
        private const float RowGap = 10f;
        private const float ButtonHeight = 34f;
        private const float ThumbScale = 0.2f;
        private const float ThumbGap = 6f;
        private const int MaxThumbs = 5;
        private const float SlideInTime = 0.25f;
        private const float SlideOutTime = 0.2f;
        private const float FadeTime = 0.2f;

        /// <summary>The words on the button that opens the Move Log at the entry.</summary>
        public const string ViewInLogLabel = "VIEW IN LOG";

        private readonly SummaryQueue _queue = new SummaryQueue();
        private RectTransform _rect;
        private CanvasGroup _group;
        private RectTransform _moveLog;
        private TMP_FontAsset _headingFont;
        private TMP_FontAsset _bodyFont;
        private TMP_FontAsset _boldFont;
        private Sprite _roundedSprite;
        private Func<PlayerId, Color> _colourOf;
        private Func<Card, Transform, RectTransform> _ghostOf;
        private Action<int> _viewInLog;
        private Func<bool> _reduceMotion;
        private IReadOnlyList<string> _names;

        private ActionSummary _shown;
        private Tween _transition;
        private float _slide;

        /// <summary>The summary on the card now; null when none shows.</summary>
        public ActionSummary Shown => _shown;

        /// <summary>The summary that shows, or is about to, once the one leaving has gone; null when the card has nothing left to show.</summary>
        public ActionSummary Current => _queue.Current;

        /// <summary>How many summaries wait behind <see cref="Current"/>.</summary>
        public int Waiting => _queue.Waiting;

        /// <summary>The Vault's area: in landscape the card stands left of it and the LOG pill (see <see cref="LogPillSide"/>).</summary>
        public RectTransform VaultColumn { get; set; }

        /// <summary>
        /// Whether the card stays until it is tapped instead of leaving after <see cref="SummaryQueue.HoldSeconds"/>: in hot-seat the
        /// next player's Handoff Screen waits for it (<see cref="ScreenModel.HoldsForActionSummary"/>), so it must not leave unread.
        /// </summary>
        public bool HoldUntilTapped { get; set; }

        /// <summary>Whether the card has nothing on screen or waiting: no summary shows, is leaving or is queued.</summary>
        public bool IsIdle => _shown == null && _queue.Current == null;

        /// <summary>The card's own rectangle, under the LOG pill.</summary>
        public RectTransform Rect => _rect;

        /// <summary>A card under the LOG pill <paramref name="moveLog"/>, in its parent, drawn with the fonts and callbacks given.</summary>
        public static SummaryCardView Build(RectTransform moveLog, TMP_FontAsset headingFont, TMP_FontAsset bodyFont,
            TMP_FontAsset boldFont, Sprite roundedSprite, Func<PlayerId, Color> colourOf, Func<Card, Transform, RectTransform> ghostOf,
            Action<int> viewInLog, Func<bool> reduceMotion)
        {
            var rect = Ui.Rect("Summary card", moveLog.parent, typeof(CanvasGroup), typeof(SummaryCardView));
            var view = rect.GetComponent<SummaryCardView>();
            view._rect = rect;
            view._group = rect.GetComponent<CanvasGroup>();
            view._moveLog = moveLog;
            view._headingFont = headingFont;
            view._bodyFont = bodyFont;
            view._boldFont = boldFont;
            view._roundedSprite = roundedSprite;
            view._colourOf = colourOf;
            view._ghostOf = ghostOf;
            view._viewInLog = viewInLog;
            view._reduceMotion = reduceMotion;
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one;
            rect.sizeDelta = new Vector2(Width, Height);
            view.Hide();
            return view;
        }

        /// <summary>Names the players, in seat order, for the avatar's initial.</summary>
        public void SetNames(IReadOnlyList<string> names) => _names = names;

        /// <summary>Adds <paramref name="summaries"/> behind those waiting; the first shows at once when the card is empty.</summary>
        public void Offer(IEnumerable<ActionSummary> summaries) => _queue.Enqueue(summaries);

        /// <summary>Drops every summary, shown or waiting, and hides the card at once.</summary>
        public void Clear()
        {
            _queue.Clear();
            _transition.Stop();
            _shown = null;
            Hide();
        }

        /// <summary>Whether the card is on screen: it has a summary, and takes clicks.</summary>
        public bool IsOpen => _group != null && _group.blocksRaycasts;

        /// <summary>Takes the card off the screen, leaving the object active so it goes on counting the queue's time.</summary>
        private void Hide()
        {
            _group.alpha = 0f;
            _group.blocksRaycasts = false;
            _group.interactable = false;
            _slide = Width + Margin;
            Ui.Clear(_rect);
        }

        private void Update()
        {
            if (!HoldUntilTapped) _queue.Advance(Time.unscaledDeltaTime);
            Sync();
        }

        private void LateUpdate() => Place();

        /// <summary>Puts the card right under the LOG pill, wherever the layout has put the pill, pushed off to the right by the slide.</summary>
        private void Place()
        {
            if (_rect == null || _moveLog == null) return;
            var place = LogPillSide.Position(_moveLog, VaultColumn, Margin);
            _rect.anchoredPosition = new Vector2(place.x + _slide, place.y);
        }

        /// <summary>Brings what shows in line with <see cref="Current"/>: the old one leaves, then the new one comes in; never two at once.</summary>
        private void Sync()
        {
            if (_transition.isAlive || ReferenceEquals(_shown, _queue.Current)) return;
            if (_shown != null)
            {
                Leave();
                return;
            }
            Enter(_queue.Current);
        }

        private void Enter(ActionSummary summary)
        {
            _shown = summary;
            Ui.Clear(_rect);
            Fill(summary);
            _group.blocksRaycasts = true;
            _group.interactable = true;
            _rect.SetAsLastSibling();
            if (_reduceMotion())
            {
                _slide = 0f;
                _group.alpha = 0f;
                _transition = Tween.Alpha(_group, 1f, FadeTime, useUnscaledTime: true);
            }
            else
            {
                _group.alpha = 1f;
                _slide = Width + Margin;
                _transition = Tween.Custom(this, Width + Margin, 0f, SlideInTime, (card, value) => card._slide = value, Ease.OutCubic,
                    useUnscaledTime: true);
            }
            Place();
        }

        private void Leave()
        {
            var gone = _shown;
            void Done()
            {
                if (_shown == gone) _shown = null;
                if (_shown == null) Hide();
            }
            if (_reduceMotion()) _transition = Tween.Alpha(_group, 0f, FadeTime, useUnscaledTime: true).OnComplete(Done);
            else _transition = Tween.Custom(this, _slide, Width + Margin, SlideOutTime, (card, value) => card._slide = value, Ease.InCubic,
                useUnscaledTime: true).OnComplete(Done);
        }

        private void OnDisable()
        {
            _transition.Stop();
            _queue.Clear();
            _shown = null;
            if (_rect != null) Hide();
        }

        private void Fill(ActionSummary summary)
        {
            var colour = _colourOf(summary.Actor);
            ModalGlass.Add(_rect, colour);

            var name = _names != null && summary.Actor.Index < _names.Count ? _names[summary.Actor.Index] : "?";
            var avatar = PlayerAvatar.Create("Avatar", _rect, _headingFont, colour, PlayerAvatar.InitialOf(name), AvatarSize);
            Ui.Place(avatar.rectTransform, Padding, Padding, AvatarSize, AvatarSize);

            var textLeft = Padding + AvatarSize + 12f;
            var textWidth = Width - textLeft - Padding;
            float PlaceLine(string label, string value, Color textColour, float top)
            {
                var text = Ui.Text(label, _rect, _bodyFont, Tokens.Type.Caption, textColour, TextAlignmentOptions.TopLeft, value);
                text.textWrappingMode = TextWrappingModes.Normal;
                text.enableAutoSizing = false;
                var height = Mathf.Ceil(text.GetPreferredValues(value, textWidth, 0f).y);
                Ui.Place(text.rectTransform, textLeft, top, textWidth, height);
                return top + height;
            }

            var textBottom = PlaceLine("Summary", summary.Text, Tokens.Colors.Text, Padding);
            if (!string.IsNullOrEmpty(summary.BeforeAfter))
                textBottom = PlaceLine("Before and after", KeepChangesWhole(summary.BeforeAfter), Tokens.Colors.Accent, textBottom + LineGap);

            var contentBottom = Mathf.Max(Padding + AvatarSize, textBottom);
            var thumbTop = contentBottom + RowGap;
            var shown = Mathf.Min(summary.Cards.Count, MaxThumbs);
            var thumbWidth = 200f * ThumbScale;
            var thumbHeight = 280f * ThumbScale;
            for (var i = 0; i < shown; i++)
            {
                var ghost = _ghostOf(summary.Cards[i], _rect);
                ghost.anchorMin = ghost.anchorMax = new Vector2(0f, 1f);
                ghost.localScale = new Vector3(ThumbScale, ThumbScale, 1f);
                ghost.anchoredPosition = new Vector2(Padding + i * (thumbWidth + ThumbGap) + thumbWidth / 2f, -(thumbTop + thumbHeight / 2f));
            }
            if (summary.Cards.Count > shown)
            {
                var more = Ui.Text("More", _rect, _boldFont, Tokens.Type.Caption, Tokens.Colors.TextMuted, TextAlignmentOptions.Left,
                    $"+{summary.Cards.Count - shown}");
                Ui.Place(more.rectTransform, Padding + shown * (thumbWidth + ThumbGap), thumbTop + 14f, 48f, 28f);
            }

            var index = summary.LogIndex;
            var button = Ui.Button("View in log", _rect, _boldFont, Tokens.Type.Caption * 0.85f, ViewInLogLabel,
                CardPalette.WithAlpha(Tokens.Colors.Accent, 0.16f), Tokens.Colors.Accent, _roundedSprite, () =>
                {
                    _viewInLog(index);
                    _queue.Dismiss();
                });
            if (shown > 0) contentBottom = thumbTop + thumbHeight;
            var height = Mathf.Max(Height, contentBottom + RowGap + ButtonHeight + Padding);
            _rect.sizeDelta = new Vector2(Width, height);
            Ui.Place((RectTransform)button.transform, Width - Padding - 150f, height - Padding - ButtonHeight, 150f, ButtonHeight);

            // A tap anywhere on the card closes it, as on the Turn Recap; VIEW IN LOG has its own click.
            if (!_rect.TryGetComponent<Button>(out var card)) card = _rect.gameObject.AddComponent<Button>();
            card.transition = Selectable.Transition.None;
            card.onClick.RemoveAllListeners();
            card.onClick.AddListener(_queue.Dismiss);
            button.transform.SetAsLastSibling();
        }

        /// <summary>
        /// Glues each arrow to the figures on both sides, so a wrapped before/after line never leaves "2/2 →" at the end of
        /// one line and "0/2" on the next. Only the spaces around the arrow change: those inside the gem's TMP tag stay.
        /// </summary>
        private static string KeepChangesWhole(string line) => line.Replace(" → ", "\u00A0→\u00A0");
    }
}
