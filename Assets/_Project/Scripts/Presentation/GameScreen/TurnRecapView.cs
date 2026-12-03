using System;
using System.Collections.Generic;
using StarCartel.GameCore;
using StarCartel.Interaction;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StarCartel.Presentation
{
    /// <summary>
    /// The Turn Recap: a glass panel titled "SINCE YOUR TURN" that sits where the Action Summary sits, under the LOG pill. It
    /// lists what the opponents did since the viewer's last turn (one line per move with the mover's avatar) and, when more
    /// moves came than fit, ends with "+N more · VIEW IN LOG", which opens the Move Log. It draws the <see cref="TurnRecap"/> the
    /// screen model carries and decides nothing, except to stay down while the Action Summary card has something to show: it
    /// opens once those cards have played. A click on it or its × closes it (<see cref="Dismissed"/>); the viewer's first play
    /// closes it through the model.
    /// </summary>
    public sealed class TurnRecapView : MonoBehaviour
    {
        public const float Width = 440f;

        /// <summary>The mark of the close button.</summary>
        public const string CloseLabel = "×";

        private const float Margin = 16f;
        private const float GapBelowLogPill = 8f;
        private const float Padding = 16f;
        private const float AvatarSize = 28f;
        private const float RowGap = 8f;
        private const float CloseSize = 28f;

        private RectTransform _rect;
        private CanvasGroup _group;
        private RectTransform _moveLog;
        private TMP_FontAsset _headingFont;
        private TMP_FontAsset _bodyFont;
        private TMP_FontAsset _boldFont;
        private Sprite _roundedSprite;
        private Func<PlayerId, Color> _colourOf;
        private Action _viewInLog;
        private Func<bool> _blocked;

        private TurnRecap _recap;
        private TurnRecap _drawn;
        private IReadOnlyList<string> _names;

        /// <summary>Told when the player closes the panel by a click on it or its ×, or by VIEW IN LOG.</summary>
        public event Action Dismissed;

        /// <summary>The recap being offered, shown once the Action Summary card is idle; null when none.</summary>
        public TurnRecap Recap => _recap;

        /// <summary>Whether the panel is on screen and takes clicks.</summary>
        public bool IsOpen => _group != null && _group.blocksRaycasts;

        /// <summary>The panel's own rectangle, under the LOG pill.</summary>
        public RectTransform Rect => _rect;

        /// <summary>
        /// A panel under the LOG pill <paramref name="moveLog"/>, in its parent, drawn with the fonts given. <paramref name="blocked"/>
        /// says whether the Action Summary card has something to show, which the panel waits for; <paramref name="viewInLog"/>
        /// opens the Move Log.
        /// </summary>
        public static TurnRecapView Build(RectTransform moveLog, TMP_FontAsset headingFont, TMP_FontAsset bodyFont,
            TMP_FontAsset boldFont, Sprite roundedSprite, Func<PlayerId, Color> colourOf, Action viewInLog, Func<bool> blocked)
        {
            var rect = Ui.Rect("Turn recap", moveLog.parent, typeof(CanvasGroup), typeof(TurnRecapView));
            var view = rect.GetComponent<TurnRecapView>();
            view._rect = rect;
            view._group = rect.GetComponent<CanvasGroup>();
            view._moveLog = moveLog;
            view._headingFont = headingFont;
            view._bodyFont = bodyFont;
            view._boldFont = boldFont;
            view._roundedSprite = roundedSprite;
            view._colourOf = colourOf;
            view._viewInLog = viewInLog;
            view._blocked = blocked;
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one;
            view.Hide();
            return view;
        }

        /// <summary>Offers <paramref name="recap"/> (null for none), named by <paramref name="names"/> in seat order; the same recap again changes nothing.</summary>
        public void Set(TurnRecap recap, IReadOnlyList<string> names)
        {
            _recap = recap;
            _names = names;
            Sync();
        }

        private void Update() => Sync();

        private void LateUpdate() => Place();

        private void OnDisable()
        {
            _drawn = null;
            if (_rect != null) Hide();
        }

        private void Sync()
        {
            if (_rect == null) return;
            var show = _recap != null && !_blocked();
            if (!show)
            {
                if (_drawn != null) Hide();
                return;
            }
            if (!ReferenceEquals(_drawn, _recap)) Draw(_recap);
        }

        private void Hide()
        {
            _drawn = null;
            _group.alpha = 0f;
            _group.blocksRaycasts = false;
            _group.interactable = false;
            Ui.Clear(_rect);
        }

        private void Dismiss()
        {
            _recap = null;
            Hide();
            Dismissed?.Invoke();
        }

        /// <summary>Puts the panel right under the LOG pill, wherever the layout has put the pill.</summary>
        private void Place()
        {
            if (_rect == null || _moveLog == null) return;
            var y = _moveLog.anchoredPosition.y - _moveLog.rect.height - GapBelowLogPill;
            _rect.anchoredPosition = new Vector2(-Margin, y);
        }

        private void Draw(TurnRecap recap)
        {
            _drawn = recap;
            Ui.Clear(_rect);
            _group.alpha = 1f;
            _group.blocksRaycasts = true;
            _group.interactable = true;
            _rect.SetAsLastSibling();
            ModalGlass.Add(_rect, Tokens.Colors.Accent);

            var textLeft = Padding + AvatarSize + 10f;
            var textWidth = Width - textLeft - Padding;
            var top = Padding;

            var title = Ui.Text("Title", _rect, _boldFont, Tokens.Type.Caption, Tokens.Colors.Accent, TextAlignmentOptions.Left, TurnRecap.Title);
            title.raycastTarget = false;
            Ui.Place(title.rectTransform, Padding, top, Width - 2f * Padding - CloseSize, CloseSize);
            top += CloseSize + RowGap;

            for (var i = 0; i < recap.Lines.Count; i++)
            {
                var player = recap.Players[i];
                var name = _names != null && player.Index < _names.Count ? _names[player.Index] : "?";
                var colour = _colourOf(player);
                var text = Ui.Text("Line", _rect, _bodyFont, Tokens.Type.Caption, Tokens.Colors.Text, TextAlignmentOptions.TopLeft,
                    Crystals.ToTmp(recap.Lines[i]));
                text.textWrappingMode = TextWrappingModes.Normal;
                text.enableAutoSizing = false;
                text.raycastTarget = false;
                var height = Mathf.Max(AvatarSize, Mathf.Ceil(text.GetPreferredValues(text.text, textWidth, 0f).y));
                var avatar = PlayerAvatar.Create("Avatar", _rect, _headingFont, colour, PlayerAvatar.InitialOf(name), AvatarSize);
                avatar.raycastTarget = false;
                Ui.Place(avatar.rectTransform, Padding, top, AvatarSize, AvatarSize);
                var textHeight = Mathf.Ceil(text.GetPreferredValues(text.text, textWidth, 0f).y);
                Ui.Place(text.rectTransform, textLeft, top + (height - textHeight) / 2f, textWidth, textHeight);
                top += height + RowGap;
            }

            if (recap.MoreText != null)
            {
                var more = Ui.Button("View in log", _rect, _boldFont, Tokens.Type.Caption * 0.85f, recap.MoreText,
                    CardPalette.WithAlpha(Tokens.Colors.Accent, 0.16f), Tokens.Colors.Accent, _roundedSprite, () =>
                    {
                        _viewInLog();
                        Dismiss();
                    });
                Ui.Place((RectTransform)more.transform, Padding, top, Width - 2f * Padding, 34f);
                top += 34f + RowGap;
            }

            _rect.sizeDelta = new Vector2(Width, top - RowGap + Padding);
            var close = Ui.Button("Close", _rect, _boldFont, Tokens.Type.Caption, CloseLabel, Color.clear, Tokens.Colors.TextMuted,
                _roundedSprite, Dismiss);
            Ui.Place((RectTransform)close.transform, Width - Padding - CloseSize, Padding, CloseSize, CloseSize);
            if (!_rect.TryGetComponent<Button>(out var panel)) panel = _rect.gameObject.AddComponent<Button>();
            panel.transition = Selectable.Transition.None;
            panel.onClick.RemoveAllListeners();
            panel.onClick.AddListener(Dismiss);
        }
    }
}
