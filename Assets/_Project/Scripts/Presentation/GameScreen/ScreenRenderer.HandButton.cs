using StarCartel.Interaction;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StarCartel.Presentation
{
    /// <summary>
    /// The HAND button while the viewer pays: the hand stays below the screen so the Payment Sheet keeps its room, and the button in the
    /// sheet's footer raises the whole hand over the sheet, dimming it. The button again, Esc, a click on
    /// the dimmed area or playing Raise Shields lowers it; choosing a Table card to pay with needs it lowered. The hand starts lowered at
    /// every new payment. Whether the hand is raised is this screen's own state (like a Comm Pod's drawer): the session knows nothing
    /// of it, only which hand cards can be played right then and whether one is in hand (the button glows with it).
    /// </summary>
    public sealed partial class ScreenRenderer
    {
        /// <summary>The name of the button that raises the hand while the viewer pays.</summary>
        public const string HandButtonName = "Hand button";

        /// <summary>The name of the accent glow round the HAND button, present only while the hand holds a card the viewer can play.</summary>
        public const string HandButtonGlowName = "Hand button glow";

        /// <summary>The name of the dimmed area behind a raised hand, which lowers it when clicked.</summary>
        public const string HandScrimName = "Hand scrim";

        private const float HandButtonMinWidth = 200f;
        private const float HandButtonGlowReach = 8f;
        private const float HandButtonGlowAlpha = 0.45f, HandButtonGlowLowAlpha = 0.3f;
        private const float HandScrimAlpha = 0.82f;
        private static readonly Color HandButtonPlainBorder = new Color32(58, 72, 112, 255);
        private const string HandButtonFrameName = "Frame", HandButtonLabelName = "Label";

        /// <summary>The Payment Ledger demand the viewer raised the hand for; another demand (a new payment) finds it lowered.</summary>
        private int? _raisedHandDemand;

        private Button _handButton;
        private Image _handButtonGlow;

        /// <summary>Whether <paramref name="screen"/>'s hand is raised: the viewer pays and pressed the HAND button for this payment.</summary>
        private bool HandRaisedFor(ScreenModel screen) =>
            screen != null && screen.View != null && !screen.ShowsHandoffScreen && screen.ViewerPays && _raisedHandDemand == screen.Ledger.DemandId;

        /// <summary>Whether the viewer's hand is raised over the Table while they pay.</summary>
        public bool IsHandRaised => HandRaisedFor(_screen);

        /// <summary>The HAND button; null while the viewer does not pay.</summary>
        public Button HandButton => _handButton != null && _handButton.gameObject.activeSelf ? _handButton : null;

        /// <summary>Raises the hand if it is lowered and lowers it if it is raised, while the viewer pays; otherwise does nothing.</summary>
        public void ToggleHand()
        {
            if (_screen == null || !_screen.ViewerPays) return;
            _raisedHandDemand = IsHandRaised ? (int?)null : _screen.Ledger.DemandId;
            ShowHandRaised();
        }

        /// <summary>Lowers a raised hand, as the back action does before anything else; false when the hand was not raised.</summary>
        public bool LowerRaisedHand()
        {
            if (!IsHandRaised) return false;
            _raisedHandDemand = null;
            ShowHandRaised();
            return true;
        }

        /// <summary>Places and draws the hand again for the state it is in now, nothing else.</summary>
        private void ShowHandRaised()
        {
            PlaceForPayment(_screen);
            Canvas.ForceUpdateCanvases();
            ShowHand(_screen);
        }

        /// <summary>
        /// The HAND button for the screen drawn: shown while the viewer pays, with their hand size,
        /// glowing in the accent colour while the hand holds a card playable right then. It outlives redraws, so a press already
        /// begun on it still lands. Hidden otherwise.
        /// </summary>
        private void ShowHandButton(ScreenModel screen)
        {
            var shows = !screen.IsSpectatorView && screen.ViewerPays;
            if (!shows)
            {
                HideHandButton();
                return;
            }
            if (_handButton == null) CreateHandButton();
            _handButton.gameObject.SetActive(true);
            _handButtonGlow.transform.SetSiblingIndex(handArea.GetSiblingIndex() + 1);
            _handButton.transform.SetSiblingIndex(_handButtonGlow.transform.GetSiblingIndex() + 1);
            var label = _handButton.transform.Find(HandButtonLabelName).GetComponent<TMP_Text>();
            label.text = $"HAND {screen.HandCount}";
            // Lit (the hand holds a Raise Shields that can answer): an accent border, label and glow ring. Otherwise a plain border.
            var lit = screen.ShieldsPlayableFromHand;
            _handButtonGlow.gameObject.SetActive(lit);
            _handButton.transform.Find(HandButtonFrameName).GetComponent<Image>().color = lit ? Tokens.Colors.Accent : HandButtonPlainBorder;
            label.color = lit ? Tokens.Colors.Accent : Tokens.Colors.Text;
            var rect = (RectTransform)_handButton.transform;
            var glowRect = _handButtonGlow.rectTransform;
            // It lies in its slot of the Payment Sheet's footer; without a sheet (a test's bare screen) at the screen's bottom centre.
            if (PlaceHandButtonInSheet(rect, glowRect)) return;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0f);
            rect.sizeDelta = new Vector2(Mathf.Max(HandButtonMinWidth, label.GetPreferredValues(label.text).x + 2f * ButtonPadding), GameAreas.HandButtonHeight);
            rect.anchoredPosition = new Vector2(0f, GameAreas.HandButtonBottom);
            glowRect.anchorMin = glowRect.anchorMax = glowRect.pivot = new Vector2(0.5f, 0f);
            glowRect.sizeDelta = rect.sizeDelta + 2f * HandButtonGlowReach * Vector2.one;
            glowRect.anchoredPosition = new Vector2(0f, GameAreas.HandButtonBottom - HandButtonGlowReach);
        }

        /// <summary>
        /// Makes the HAND button once: a solid surface backplate (so its label reads on any background, like the HUD's pills), a border and
        /// the label, with the glow ring lying behind it as a sibling.
        /// </summary>
        private void CreateHandButton()
        {
            var glow = Ui.Panel(HandButtonGlowName, handArea.parent, CardPalette.WithAlpha(Tokens.Colors.Accent, HandButtonGlowAlpha), Surfaces.StampFrame);
            glow.raycastTarget = false;
            glow.gameObject.AddComponent<HintPulse>().Configure(HandButtonGlowLowAlpha);
            _handButtonGlow = glow;

            var plate = Ui.Panel(HandButtonName, handArea.parent, Tokens.Colors.Surface, roundedSprite);
            plate.pixelsPerUnitMultiplier = Tokens.Radius.Control;
            plate.raycastTarget = true;
            var button = plate.gameObject.AddComponent<Button>();
            button.targetGraphic = plate;
            var colours = button.colors;
            colours.highlightedColor = new Color(1.3f, 1.3f, 1.3f, 1f);
            colours.pressedColor = new Color(0.75f, 0.75f, 0.75f, 1f);
            colours.selectedColor = Color.white;
            button.colors = colours;
            button.onClick.AddListener(ToggleHand);
            var frame = Ui.Panel(HandButtonFrameName, plate.transform, HandButtonPlainBorder, Surfaces.StampFrame);
            frame.raycastTarget = false;
            Ui.Stretch(frame.rectTransform);
            var text = Ui.Text(HandButtonLabelName, plate.transform, _style.HeadingFont, Tokens.Type.Caption, Tokens.Colors.Text, TextAlignmentOptions.Center, "");
            text.raycastTarget = false;
            Ui.Stretch(text.rectTransform, Tokens.Space.S, 0f, Tokens.Space.S, 0f);
            _handButton = button;
        }

        private void HideHandButton()
        {
            if (_handButton != null) _handButton.gameObject.SetActive(false);
            if (_handButtonGlow != null) _handButtonGlow.gameObject.SetActive(false);
        }

        /// <summary>
        /// The dimmed area behind a raised hand, over the Table tray, the Payment Ledger and the rest of the screen: it takes the clicks
        /// meant for them and lowers the hand instead. Lies first in the hand's area, under its cards.
        /// </summary>
        private void ShowHandScrim()
        {
            var scrim = Ui.Panel(HandScrimName, handArea, CardPalette.WithAlpha(Tokens.Colors.Background, HandScrimAlpha));
            scrim.raycastTarget = true;
            Ui.StretchOverScreen(scrim.rectTransform);
            var button = scrim.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(() => LowerRaisedHand());
            scrim.rectTransform.SetAsFirstSibling();
        }
    }
}
