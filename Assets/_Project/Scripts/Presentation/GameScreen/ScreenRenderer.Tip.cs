using System;
using StarCartel.Interaction;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StarCartel.Presentation
{
    /// <summary>
    /// The Tip in <see cref="ScreenRenderer"/>: a small note on the shared modal glass, low in the middle of the table, over the empty part of the Holo Floor, with a
    /// title, its words and a corner X. Clicking it anywhere reports <see cref="TipDismissed"/>; the session closes it by
    /// itself after <see cref="HotSeatSession.TipSeconds"/>. The Tutorial Game's coach uses the same glass note.
    /// </summary>
    public sealed partial class ScreenRenderer
    {
        private const string TipName = "Tip";
        private const float TipWidth = 640f;
        private const float TipPad = 20f;

        /// <summary>The top and foot padding of a note that has little room (see <see cref="ShowNote"/>).</summary>
        private const float TightPad = 8f;

        /// <summary>The gutter a full width note keeps from the screen's sides (the Comm Pods' own margin).</summary>
        private const float NoteGutter = 16f;

        /// <summary>Where a note stands: low in the middle, top left, at the width of the screen less its gutters, or a strip of the same width whose heading and words share one line of text.</summary>
        private enum NotePlace { Low, TopLeft, Strip }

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
            var root = ShowNote(TipName, "TIP · " + TipText.TitleOf(tip).ToUpperInvariant(), TipText.BodyOf(tip), showClose: true);
            var button = root.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(() => TipDismissed?.Invoke());
        }

        /// <summary>The most lines a strip's words take, at the smallest size.</summary>
        private const int StripMostLines = 2;

        /// <summary>The smallest type size a strip's one line shrinks to before its words take a second line.</summary>
        private static float StripMinFontSize => Tokens.Type.Scaled(Tokens.Type.Interface(11f));

        /// <summary>
        /// A strip is one line: its text shrinks from the body size to the smallest readable size until it fits <paramref name="width"/>.
        /// Words still too long at that size take at most a second line (the heading stays on the first), never a third.
        /// </summary>
        private static void FitStripText(TMP_Text text, float width)
        {
            // At a larger Text Size the text was made to grow into its rect on its own (see Ui.Text); the strip sets its size itself.
            text.enableAutoSizing = false;
            var largest = text.fontSize;
            var needed = text.GetPreferredValues(text.text, float.PositiveInfinity, float.PositiveInfinity).x;
            var fitting = needed <= width ? largest : largest * width / needed;
            var smallest = Mathf.Min(largest, StripMinFontSize);
            if (fitting >= smallest)
            {
                text.fontSize = Mathf.Max(smallest, Mathf.Floor(fitting * 10f) / 10f);
                text.textWrappingMode = TextWrappingModes.NoWrap;
                return;
            }
            // Two lines at the smallest size; what still does not fit is cut with an ellipsis rather than made a third line.
            text.fontSize = smallest;
            text.overflowMode = TextOverflowModes.Ellipsis;
            text.maxVisibleLines = StripMostLines;
        }

        /// <summary>
        /// A glass note with an accent heading, <paramref name="body"/> (with Crystal gems), and an optional close mark.
        /// </summary>
        private RectTransform ShowNote(string name, string headingText, string body, NotePlace place = NotePlace.Low,
            Func<float, float> topFor = null, bool showClose = false, float roomFor = float.PositiveInfinity,
            float stripLeft = NoteGutter, float stripRight = NoteGutter)
        {
            var area = overlayArea.rect;
            // Beside the opponent's Comm Pod in the top left corner, the note leaves the table below free for the payment.
            var width = Mathf.Min(TipWidth, place == NotePlace.TopLeft ? area.width / 2f - 200f : area.width - 32f);
            if (place == NotePlace.Strip) width = area.width - stripLeft - stripRight;
            var textWidth = width - 2f * TipPad;

            var root = Ui.Rect(name, overlayArea);
            var headingWidth = textWidth;
            var closeHeight = 0f;
            RectTransform closeRect = null;
            float closeWidth = 0f;
            if (showClose)
            {
                var close = Ui.Text("Close", root, boldFont, Tokens.Type.Caption, Tokens.Colors.TextMuted, TextAlignmentOptions.Right, "X");
                var closeSize = close.GetPreferredValues();
                closeWidth = Mathf.Ceil(closeSize.x);
                closeHeight = Mathf.Ceil(closeSize.y);
                closeRect = close.rectTransform;
                headingWidth -= closeWidth + TipPad;
            }

            // A strip has no heading of its own: it leads its text, in the accent colour.
            var strip = place == NotePlace.Strip;
            var heading = Ui.Text("Title", root, boldFont, Tokens.Type.Caption, Tokens.Colors.Accent, TextAlignmentOptions.Left, strip ? "" : headingText);
            heading.raycastTarget = false;
            var headingHeight = strip ? 0f : Mathf.Ceil(heading.GetPreferredValues(heading.text, headingWidth, float.PositiveInfinity).y);

            var text = Ui.Text("Body", root, bodyFont, Tokens.Type.Body, Tokens.Colors.Text, TextAlignmentOptions.Left,
                strip ? $"<b><color=#{ColorUtility.ToHtmlStringRGB(Tokens.Colors.Accent)}>{headingText}</color></b>  {Crystals.ToTmp(body)}" : Crystals.ToTmp(body));
            text.textWrappingMode = TextWrappingModes.Normal;
            text.raycastTarget = false;
            if (strip) FitStripText(text, textWidth);
            var bodyHeight = Mathf.Ceil(text.GetPreferredValues(text.text, textWidth, float.PositiveInfinity).y);
            if (strip) bodyHeight = Mathf.Min(bodyHeight, Mathf.Ceil(StripMostLines * text.GetPreferredValues("X", float.PositiveInfinity, float.PositiveInfinity).y));

            // A note taller than the room it has to stand in (a long coach step in portrait, between the Pause row and the Vault) trims its padding.
            var headingTop = strip ? TightPad : 14f;
            var headingGap = strip ? 0f : 6f;
            var footPad = strip ? TightPad : 14f;
            var natural = headingTop + Mathf.Max(headingHeight, closeHeight) + headingGap + bodyHeight + footPad;
            if (natural > roomFor)
            {
                headingTop = TightPad;
                headingGap = strip ? 0f : 2f;
                footPad = TightPad;
            }
            if (closeRect != null) Ui.Place(closeRect, width - TipPad - closeWidth, headingTop, closeWidth, closeHeight);
            Ui.Place(heading.rectTransform, TipPad, headingTop, headingWidth, headingHeight);
            var bodyTop = headingTop + Mathf.Max(headingHeight, closeHeight) + headingGap;
            Ui.Place(text.rectTransform, TipPad, bodyTop, textWidth, bodyHeight);

            var height = bodyTop + bodyHeight + footPad;
            // The size is set before the glass is added, so its rim is cut to the note; the glass goes behind the words.
            if (place == NotePlace.TopLeft) Ui.Place(root, GameAreas.PauseSideInset, 24f, width, height);
            else Ui.Place(root, strip ? stripLeft : (area.width - width) / 2f,
                topFor != null ? topFor(height) : area.height * TipTopShare, width, height);
            var words = root.childCount;
            ModalGlass.Add(root, Tokens.Colors.Accent);
            for (var i = 0; i < root.childCount - words; i++) root.GetChild(words + i).SetSiblingIndex(i);
            return root;
        }
    }
}
