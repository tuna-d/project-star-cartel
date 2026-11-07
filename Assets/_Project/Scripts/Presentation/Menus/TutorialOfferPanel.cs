using System;
using TMPro;
using UnityEngine;

namespace StarCartel.Presentation
{
    /// <summary>
    /// The first-launch offer of the Tutorial Game over the main menu: a short invitation with the way into the Tutorial Game
    /// and the way to skip it. The menu shows it once.
    /// </summary>
    public sealed class TutorialOfferPanel
    {
        public const string Title = "NEW HERE?";
        public const string Words = "Learn the game by playing a short, guided match against Vex. A coach asks for one move at a time. It takes a few minutes.";

        private readonly UiStyle _style;
        private readonly Action _play;
        private readonly Action _skip;

        public TutorialOfferPanel(UiStyle style, Action play, Action skip)
        {
            _style = style;
            _play = play;
            _skip = skip;
        }

        public void Build(RectTransform parent)
        {
            Ui.Backdrop(parent);
            var width = Mathf.Min(760f, parent.rect.width - 64f);
            const float pad = 36f;
            var inner = width - 2f * pad;
            var top = pad;
            // Heights come from the text, so the panel grows with the interface type.
            var heading = _style.Heading("Heading", parent, Title, Tokens.Type.Heading, TextAlignmentOptions.Center);
            var words = _style.Body("Words", parent, Words, alignment: TextAlignmentOptions.Center);
            words.textWrappingMode = TextWrappingModes.Normal;
            var headingHeight = Mathf.Ceil(heading.GetPreferredValues(heading.text, inner, float.PositiveInfinity).y);
            var wordsHeight = Mathf.Ceil(words.GetPreferredValues(words.text, inner, float.PositiveInfinity).y);
            const float buttonHeight = 64f;
            var height = pad + headingHeight + 16f + wordsHeight + 28f + buttonHeight + 12f + buttonHeight + pad;
            var panel = _style.CentredPanel("Tutorial offer", parent, width, height);
            heading.transform.SetParent(panel, false);
            words.transform.SetParent(panel, false);
            Ui.Place(heading.rectTransform, pad, top, inner, headingHeight);
            top += headingHeight + 16f;
            Ui.Place(words.rectTransform, pad, top, inner, wordsHeight);
            top += wordsHeight + 28f;
            var play = _style.PrimaryButton(panel, "PLAY THE TUTORIAL GAME", () => _play(), size: Tokens.Type.Label);
            play.name = "PlayTutorial";
            Ui.Place((RectTransform)play.transform, pad, top, inner, buttonHeight);
            top += buttonHeight + 12f;
            var skip = _style.SecondaryButton(panel, "NOT NOW", () => _skip(), size: Tokens.Type.Label);
            skip.name = "SkipTutorial";
            Ui.Place((RectTransform)skip.transform, pad, top, inner, buttonHeight);
        }
    }
}
