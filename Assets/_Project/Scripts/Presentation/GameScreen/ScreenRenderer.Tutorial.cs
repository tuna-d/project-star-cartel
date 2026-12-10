using System;
using StarCartel.Interaction;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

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

        /// <summary>The player chose "Every card: How to Play → Reference" on the Tutorial complete panel.</summary>
        public event Action ReferenceChosen;

        private const float ReferenceLinkHeight = 44f;

        /// <summary>Whether the coach note is drawn.</summary>
        public bool ShowsCoach => overlayArea != null && overlayArea.Find(CoachName) != null;

        /// <summary>Whether the Tutorial complete panel is drawn.</summary>
        public bool ShowsTutorialComplete => overlayArea != null && overlayArea.Find(TutorialCompleteName) != null;

        /// <summary>
        /// The coach's message of the step the Tutorial Game is on, with the step's place in the list. In landscape it stands low
        /// in the middle until something to press opens (a play menu, a target choice, a confirm bar, the Shields Window) or the viewer
        /// pays; then it moves to where nothing is pressed: top left beside Pause. In portrait it is the strip at the top over the
        /// Comm Pods at every step, so it never covers the own Holo Floor: "STEP n OF 12" and the instruction. Its glass never takes a click. A refused move
        /// (<see cref="ScreenModel.CoachRefusals"/>) shakes it and flashes its instruction once (<see cref="CoachNudge"/>).
        /// </summary>
        private void ShowCoach(ScreenModel screen)
        {
            var coach = screen.Coach;
            if (coach == null) return;
            var portrait = IsPortrait;
            var controls = ControlsOpen(screen);
            NotePlace place;
            Func<float, float> topFor = null;
            var stripLeft = NoteGutter;
            var stripRight = NoteGutter;
            if (!portrait)
            {
                place = screen.ViewerPays || controls ? NotePlace.TopLeft : NotePlace.Low;
                // Low in the middle ends above the HAND counter (a tall note at a large Text Size would reach it).
                var counter = handArea.Find("Hand pip strip") as RectTransform;
                if (place == NotePlace.Low && counter != null)
                    topFor = height => Mathf.Min(overlayArea.rect.height * TipTopShare,
                        overlayArea.rect.yMax - Ui.BoundsIn(overlayArea, counter).yMax - CoachGap - height);
            }
            else
            {
                // At every step the coach is a strip at the top over the Comm Pods, clear of the own Holo Floor, the Table, the Ledger and every button.
                place = NotePlace.Strip;
                topFor = _ => GameAreas.PortraitCommPodsTop;
                // While the viewer pays, Pause and the Move Log pill sit in this row: the strip stands between them.
                if (screen.ViewerPays)
                {
                    stripLeft = GameAreas.PauseSideInset;
                    stripRight = GameAreas.SideControlsInset;
                }
            }
            var heading = place == NotePlace.Strip ? $"STEP {coach.Number} OF {coach.Count}" : $"TUTORIAL GAME · STEP {coach.Number} OF {coach.Count}";
            var note = ShowNote(CoachName, heading, coach.Message, place, topFor, stripLeft: stripLeft, stripRight: stripRight);
            foreach (var graphic in note.GetComponentsInChildren<Graphic>(true)) graphic.raycastTarget = false;
            // A refused move since the last drawing: shake and flash. A coach drawn for the first time only adopts the count.
            // A coach drawn again while the nudge lasts (the screen can draw twice for one answer) carries it on.
            if (_coachRefusalsSeen >= 0 && screen.CoachRefusals > _coachRefusalsSeen) _coachNudgeStart = Time.unscaledTime;
            _coachRefusalsSeen = screen.CoachRefusals;
            var nudged = Time.unscaledTime - _coachNudgeStart;
            if (nudged < CoachNudge.Seconds)
                note.gameObject.AddComponent<CoachNudge>().Play(note, note.Find("Body").GetComponent<TMP_Text>(), Tokens.Colors.Accent, !ReduceMotion, nudged);
        }

        /// <summary>How many refused moves the coach has already answered; -1 until the first coach is drawn.</summary>
        private int _coachRefusalsSeen = -1;

        /// <summary>When the last refusal the coach answered happened (unscaled time); never, until one is.</summary>
        private float _coachNudgeStart = float.NegativeInfinity;

        private const float CoachGap = 8f;

        /// <summary>Whether a play menu, a target choice, a confirm bar or a window with buttons is open over the table (what <see cref="ShowOverlay"/> draws).</summary>
        private static bool ControlsOpen(ScreenModel screen) => MenuOpen(screen) || ChoiceOpen(screen);

        /// <summary>Whether a play menu is open for the selected card.</summary>
        private static bool MenuOpen(ScreenModel screen) => screen.PlayOptions.Count > 0 && screen.SelectedCard != null;

        /// <summary>Whether a choice other than the play menu is open: a target, a Star System, a confirm bar, a discard, the Shields Window.</summary>
        private static bool ChoiceOpen(ScreenModel screen) =>
            screen.Confirmation != null
            || screen.HighlightedCards.Count > 0
            || screen.SelectableSystems.Count > 0 || screen.CanSelectUnassigned
            || screen.SelectablePlayers.Count > 0
            || screen.Panel == DecisionPanel.Discard || screen.Panel == DecisionPanel.RoguePlanet
            || (screen.Panel == DecisionPanel.Shields && screen.CanAcceptAction);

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
                "You placed Planets, banked money, charged a Tax, paid one, raised shields, placed a Dual Planet, stole a Planet and completed a Star System. A real match is won with three.",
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
            // The way to the cards the lesson did not show: How to Play's Reference tab.
            top += BigButtonHeight + Gap;
            var reference = _style.QuietButton(panel, "Every card: How to Play → Reference", () => ReferenceChosen?.Invoke(), size: Tokens.Type.Label);
            reference.name = "ReferenceLink";
            Ui.Place((RectTransform)reference.transform, TutorialCompletePad, top, inner, ReferenceLinkHeight);
            var height = top + ReferenceLinkHeight + TutorialCompletePad;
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
