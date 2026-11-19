using System;
using StarCartel.Interaction;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StarCartel.Presentation
{
    /// <summary>
    /// The Tip in <see cref="ScreenRenderer"/>: a small note on the shared modal glass, low in the middle of the table, over the empty part of the Holo Floor, with a
    /// title, its words and "Tap to close". Clicking it anywhere reports <see cref="TipDismissed"/>; the session closes it by
    /// itself after <see cref="HotSeatSession.TipSeconds"/>. The Tutorial Game's coach note is the same note without the close.
    /// </summary>
    public sealed partial class ScreenRenderer
    {
        private const string TipName = "Tip";
        private const float TipWidth = 640f;
        private const float TipPad = 20f;

        /// <summary>The gutter a full width note keeps from the screen's sides (the Comm Pods' own margin).</summary>
        private const float NoteGutter = 16f;

        /// <summary>Where a note stands: low in the middle, top left, clear of the Payment Ledger and the Table the viewer pays from, or at the width of the screen less its gutters.</summary>
        private enum NotePlace { Low, TopLeft, BelowLedger, FullWidth }

        /// <summary>Where the note's top edge lies, as a share of the overlay's height: the band between the Holo Floor's columns and the hand, which holds only outlines of missing Planets.</summary>
        private const float TipTopShare = 0.5f;

        /// <summary>The player clicked the Tip showing.</summary>
        public event Action TipDismissed;

        /// <summary>Whether a Tip is drawn.</summary>
        public bool ShowsTip => overlayArea != null && overlayArea.Find(TipName) != null;

        private void ShowTip(ScreenModel screen)
        {
            if (screen.Tip == null) return;
            var tip = screen.Tip.Value;
            var root = ShowNote(TipName, "TIP · " + TipText.TitleOf(tip).ToUpperInvariant(), TipText.BodyOf(tip), "Tap to close");
            var button = root.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(() => TipDismissed?.Invoke());
        }

        /// <summary>
        /// A note low in the middle of the table: a heading in the accent colour, <paramref name="body"/> (Crystal amounts in the
        /// game's own gem) and, when <paramref name="footer"/> is given, a muted line at its foot.
        /// </summary>
        private RectTransform ShowNote(string name, string headingText, string body, string footer, NotePlace place = NotePlace.Low, Func<float, float> topFor = null)
        {
            var area = overlayArea.rect;
            // Beside the opponent's Comm Pod in the top left corner, the note leaves the table below free for the payment.
            var width = Mathf.Min(TipWidth, place == NotePlace.TopLeft ? area.width / 2f - 200f : area.width - 32f);
            if (place == NotePlace.FullWidth) width = area.width - 2f * NoteGutter;
            var textWidth = width - 2f * TipPad;

            var root = Ui.Rect(name, overlayArea);
            var heading = Ui.Text("Title", root, boldFont, Tokens.Type.Caption, Tokens.Colors.Accent, TextAlignmentOptions.Left, headingText);
            heading.raycastTarget = false;
            var headingHeight = Mathf.Ceil(heading.GetPreferredValues(heading.text, textWidth, float.PositiveInfinity).y);
            Ui.Place(heading.rectTransform, TipPad, 14f, textWidth, headingHeight);
            var bodyTop = 14f + headingHeight + 6f;

            var text = Ui.Text("Body", root, bodyFont, Tokens.Type.Body, Tokens.Colors.Text, TextAlignmentOptions.Left, Crystals.ToTmp(body));
            text.textWrappingMode = TextWrappingModes.Normal;
            text.raycastTarget = false;
            var bodyHeight = Mathf.Ceil(text.GetPreferredValues(text.text, textWidth, float.PositiveInfinity).y);
            Ui.Place(text.rectTransform, TipPad, bodyTop, textWidth, bodyHeight);

            var height = bodyTop + bodyHeight + 14f;
            if (footer != null)
            {
                var close = Ui.Text("Close", root, bodyFont, Tokens.Type.Caption, Tokens.Colors.TextMuted, TextAlignmentOptions.Right, footer);
                close.raycastTarget = false;
                var closeHeight = Mathf.Ceil(close.GetPreferredValues(close.text, textWidth, float.PositiveInfinity).y);
                Ui.Place(close.rectTransform, TipPad, bodyTop + bodyHeight + 8f, textWidth, closeHeight);
                height = bodyTop + bodyHeight + 8f + closeHeight + 14f;
            }

            // The size is set before the glass is added, so its rim is cut to the note; the glass goes behind the words.
            if (place == NotePlace.TopLeft) Ui.Place(root, 24f, 24f, width, height);
            else Ui.Place(root, (area.width - width) / 2f,
                topFor != null ? topFor(height) : area.height * (place == NotePlace.BelowLedger ? 0.433f : TipTopShare), width, height);
            var words = root.childCount;
            ModalGlass.Add(root, Tokens.Colors.Accent);
            for (var i = 0; i < root.childCount - words; i++) root.GetChild(words + i).SetSiblingIndex(i);
            return root;
        }
    }
}
