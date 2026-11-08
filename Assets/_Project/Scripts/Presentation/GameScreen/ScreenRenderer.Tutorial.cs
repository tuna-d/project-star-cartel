using System;
using StarCartel.Interaction;
using TMPro;
using UnityEngine;

namespace StarCartel.Presentation
{
    /// <summary>
    /// The Tutorial Game in <see cref="ScreenRenderer"/>: the coach note that asks for one move at a time, and the "Tutorial
    /// complete" panel with the two ways on once the first Complete System is made.
    /// </summary>
    public sealed partial class ScreenRenderer
    {
        private const string CoachName = "Coach";
        private const string TutorialCompleteName = "Tutorial complete";
        private const float TutorialCompleteWidth = 760f;
        private const float RealMatchButtonWidth = 400f;
        private const float MainMenuButtonWidth = 260f;
        private const float TutorialCompletePad = 32f;

        /// <summary>The player chose to play a real match from the Tutorial complete panel.</summary>
        public event Action RealMatchChosen;

        /// <summary>Whether the coach note is drawn.</summary>
        public bool ShowsCoach => overlayArea != null && overlayArea.Find(CoachName) != null;

        /// <summary>Whether the Tutorial complete panel is drawn.</summary>
        public bool ShowsTutorialComplete => overlayArea != null && overlayArea.Find(TutorialCompleteName) != null;

        /// <summary>The coach's message of the step the Tutorial Game is on, with the step's place in the list.</summary>
        private void ShowCoach(ScreenModel screen)
        {
            var coach = screen.Coach;
            if (coach == null) return;
            // While the viewer pays, the Ledger and the Table to pay from fill the middle: the note stands clear of both.
            var place = !screen.ViewerPays ? NotePlace.Low
                : GetComponent<DeviceLayout>() is DeviceLayout device && device.Layout == ScreenLayout.Portrait ? NotePlace.BelowLedger : NotePlace.TopLeft;
            ShowNote(CoachName, $"TUTORIAL GAME · STEP {coach.Number} OF {coach.Count}", coach.Message, null, place);
        }

        /// <summary>The panel over the table that ends the Tutorial Game: a real match, or the main menu.</summary>
        private void ShowTutorialComplete(ScreenModel screen)
        {
            if (!screen.TutorialComplete) return;
            var area = overlayArea.rect;
            var backdrop = Ui.Panel(TutorialCompleteName, overlayArea, Tokens.Colors.Overlay);
            Ui.Stretch(backdrop.rectTransform);
            backdrop.raycastTarget = true;
            var panel = Ui.Rect("Tutorial complete panel", backdrop.transform);
            var width = Mathf.Min(TutorialCompleteWidth, area.width - 32f);
            var inner = width - 2f * TutorialCompletePad;
            var top = TutorialCompletePad;

            var heading = _style.SectionLabel("Heading", panel, "TUTORIAL GAME");
            heading.alignment = TextAlignmentOptions.Center;
            top = PlaceLine(heading, top) + 8f;
            var title = _style.Heading("Title", panel, "TUTORIAL COMPLETE", Tokens.Type.Heading, TextAlignmentOptions.Center);
            title.textWrappingMode = TextWrappingModes.Normal;
            top = PlaceLine(title, top) + 12f;
            var note = _style.Body("Note", panel,
                "You placed a Planet, banked money, charged a Tax, paid one, raised shields and completed a Star System. A real match is won with three.",
                alignment: TextAlignmentOptions.Center);
            note.textWrappingMode = TextWrappingModes.Normal;
            top = PlaceLine(note, top) + 24f;

            var real = _style.PrimaryButton(panel, "PLAY A REAL MATCH", () => RealMatchChosen?.Invoke(), size: Tokens.Type.Label);
            real.name = "PlayRealMatch";
            var menu = _style.SecondaryButton(panel, "MAIN MENU", () => MainMenuChosen?.Invoke(), size: Tokens.Type.Label);
            menu.name = "MainMenu";
            var sideBySide = inner >= RealMatchButtonWidth + MainMenuButtonWidth + Gap;
            var realWidth = sideBySide ? RealMatchButtonWidth : inner;
            var menuWidth = sideBySide ? MainMenuButtonWidth : inner;
            var left = (width - (sideBySide ? realWidth + Gap + menuWidth : inner)) / 2f;
            Ui.Place((RectTransform)real.transform, left, top, realWidth, BigButtonHeight);
            if (sideBySide) Ui.Place((RectTransform)menu.transform, left + realWidth + Gap, top, menuWidth, BigButtonHeight);
            else
            {
                top += BigButtonHeight + Gap;
                Ui.Place((RectTransform)menu.transform, left, top, menuWidth, BigButtonHeight);
            }
            var height = top + BigButtonHeight + TutorialCompletePad;
            Ui.Place(panel, (area.width - width) / 2f, (area.height - height) / 2f, width, height);
            // The glass goes behind the words and buttons, cut to the panel's final size.
            var content = panel.childCount;
            ModalGlass.Add(panel);
            for (var i = 0; i < panel.childCount - content; i++) panel.GetChild(content + i).SetSiblingIndex(i);

            float PlaceLine(TMP_Text text, float y)
            {
                var lineHeight = Mathf.Ceil(text.GetPreferredValues(text.text, inner, float.PositiveInfinity).y);
                Ui.Place(text.rectTransform, TutorialCompletePad, y, inner, lineHeight);
                return y + lineHeight;
            }
        }
    }
}
