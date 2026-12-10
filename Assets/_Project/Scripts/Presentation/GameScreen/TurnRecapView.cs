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
        private const float Padding = 16f;
        private const float AvatarSize = 28f;
        private const float RowGap = 8f;
        private const float CloseSize = 28f;

        /// <summary>The margin <see cref="Ui.Button"/> keeps between its label and its edges.</summary>
        private const float ButtonMargin = 8f;

        private RectTransform _rect;
        private CanvasGroup _group;
        private RectTransform _moveLog;
        private UiStyle _style;
        private Func<PlayerId, Color> _colourOf;
        private Action _viewInLog;
        private Func<bool> _blocked;

        private TurnRecap _recap;
        private TurnRecap _drawn;
        private TurnRecap _closed;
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
        /// A panel under the LOG pill <paramref name="moveLog"/>, in its parent, drawn in <paramref name="style"/>. <paramref name="blocked"/>
        /// says whether the Action Summary card has something to show, which the panel waits for; <paramref name="viewInLog"/>
        /// opens the Move Log.
        /// </summary>
        public static TurnRecapView Build(RectTransform moveLog, UiStyle style, Func<PlayerId, Color> colourOf, Action viewInLog,
            Func<bool> blocked)
        {
            var rect = Ui.Rect("Turn recap", moveLog.parent, typeof(CanvasGroup), typeof(TurnRecapView));
            var view = rect.GetComponent<TurnRecapView>();
            view._rect = rect;
            view._group = rect.GetComponent<CanvasGroup>();
            view._moveLog = moveLog;
            view._style = style;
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
            _names = names;
            // A recap the viewer closed stays closed when the screen is drawn again (a resize, a Settings round trip).
            if (recap != null && ReferenceEquals(recap, _closed)) recap = null;
            _recap = recap;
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
            if (_recap == null) return;
            _closed = _recap;
            _recap = null;
            Hide();
            Dismissed?.Invoke();
        }

        /// <summary>Puts the panel right under the LOG pill, wherever the layout has put the pill.</summary>
        private void Place()
        {
            if (_rect == null || _moveLog == null) return;
            _rect.anchoredPosition = LogPillSide.Position(_moveLog, VaultColumn, Margin);
        }

        /// <summary>The Vault's area: in landscape the panel stands left of it and the LOG pill.</summary>
        public RectTransform VaultColumn { get; set; }

        /// <summary>Closes the panel when it is open, as the player's click would: the Move Log opened on top of it. <see cref="Dismissed"/> is told.</summary>
        public void DismissForMoveLog()
        {
            if (IsOpen) Dismiss();
        }

        /// <summary>Closes the panel now, as when a hand card is picked up; <see cref="Dismissed"/> is not told.</summary>
        public void Close()
        {
            _closed = _recap;
            _recap = null;
            Hide();
        }

        /// <summary>The height <paramref name="text"/> needs at <paramref name="width"/>, wrapped; measured once by the caller.</summary>
        private static float PreferredHeight(TMP_Text text, float width) => text.GetPreferredValues(text.text, width, 0f).y;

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

            // The close mark and the title row grow with the type.
            var close = Ui.Button("Close", _rect, _style.BoldFont, Tokens.Type.Caption, CloseLabel, Color.clear, Tokens.Colors.TextMuted,
                _style.RoundedSprite, Dismiss);
            var closeSize = Mathf.Max(CloseSize, Mathf.Ceil(PreferredHeight(close.GetComponentInChildren<TMP_Text>(), CloseSize)));
            var title = Ui.Text("Title", _rect, _style.BoldFont, Tokens.Type.Caption, Tokens.Colors.Accent, TextAlignmentOptions.Left, TurnRecap.Title);
            title.raycastTarget = false;
            var titleWidth = Width - 2f * Padding - closeSize;
            var titleHeight = Mathf.Ceil(PreferredHeight(title, titleWidth));
            var titleRow = Mathf.Max(closeSize, titleHeight);
            Ui.Place(title.rectTransform, Padding, top + (titleRow - titleHeight) / 2f, titleWidth, titleHeight);
            Ui.Place((RectTransform)close.transform, Width - Padding - closeSize, top + (titleRow - closeSize) / 2f, closeSize, closeSize);
            top += titleRow + RowGap;

            for (var i = 0; i < recap.Lines.Count; i++)
            {
                var text = Ui.Text("Line", _rect, _style.BodyFont, Tokens.Type.Caption, Tokens.Colors.Text, TextAlignmentOptions.TopLeft,
                    Crystals.ToTmp(recap.Lines[i]));
                text.textWrappingMode = TextWrappingModes.Normal;
                text.enableAutoSizing = false;
                text.raycastTarget = false;
                var textHeight = Mathf.Ceil(PreferredHeight(text, textWidth));
                var height = Mathf.Max(AvatarSize, textHeight);
                if (recap.Players[i] is PlayerId player)
                {
                    var name = _names != null && player.Index < _names.Count ? _names[player.Index] : "?";
                    var avatar = PlayerAvatar.Create("Avatar", _rect, _style.HeadingFont, _colourOf(player), PlayerAvatar.InitialOf(name), AvatarSize);
                    avatar.raycastTarget = false;
                    Ui.Place(avatar.rectTransform, Padding, top, AvatarSize, AvatarSize);
                }
                Ui.Place(text.rectTransform, textLeft, top + (height - textHeight) / 2f, textWidth, textHeight);
                top += height + RowGap;
            }

            if (recap.MoreText != null)
            {
                var more = Ui.Button("View in log", _rect, _style.BoldFont, Tokens.Type.Caption, recap.MoreText,
                    CardPalette.WithAlpha(Tokens.Colors.Accent, 0.16f), Tokens.Colors.Accent, _style.RoundedSprite, () =>
                    {
                        _viewInLog();
                        Dismiss();
                    });
                // The label has the button's width less its own margins; the button is as tall as the label and a gap above and below.
                var moreHeight = Mathf.Ceil(PreferredHeight(more.GetComponentInChildren<TMP_Text>(), Width - 2f * Padding - 2f * ButtonMargin)) + 2f * RowGap;
                Ui.Place((RectTransform)more.transform, Padding, top, Width - 2f * Padding, moreHeight);
                top += moreHeight + RowGap;
            }

            _rect.sizeDelta = new Vector2(Width, top - RowGap + Padding);
            close.transform.SetAsLastSibling();
            if (!_rect.TryGetComponent<Button>(out var panel)) panel = _rect.gameObject.AddComponent<Button>();
            panel.transition = Selectable.Transition.None;
            panel.onClick.RemoveAllListeners();
            panel.onClick.AddListener(Dismiss);
        }
    }
}
