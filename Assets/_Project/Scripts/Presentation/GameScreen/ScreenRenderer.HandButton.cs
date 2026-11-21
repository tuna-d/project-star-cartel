using StarCartel.Interaction;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StarCartel.Presentation
{
    /// <summary>
    /// The HAND button while the viewer pays: the hand stays below the screen so the Table tray keeps its room, and the button at the
    /// bottom raises the whole hand over the tray, dimming the tray and the Payment Ledger behind it. The button again, Esc, a click on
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
        private const float HandScrimAlpha = 0.6f;

        /// <summary>The Payment Ledger demand the viewer raised the hand for; another demand (a new payment) finds it lowered.</summary>
        private int? _raisedHandDemand;

        private HoloButton _handButton;
        private Image _handButtonGlow;

        /// <summary>Whether <paramref name="screen"/>'s hand is raised: the viewer pays and pressed the HAND button for this payment.</summary>
        private bool HandRaisedFor(ScreenModel screen) =>
            screen != null && screen.View != null && !screen.ShowsHandoffScreen && screen.ViewerPays && _raisedHandDemand == screen.Ledger.DemandId;

        /// <summary>Whether the viewer's hand is raised over the Table while they pay.</summary>
        public bool IsHandRaised => HandRaisedFor(_screen);

        /// <summary>The HAND button; null while the viewer does not pay.</summary>
        public HoloButton HandButton => _handButton != null && _handButton.gameObject.activeSelf ? _handButton : null;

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
            if (_handButton == null)
            {
                _handButton = _style.OutlinedButton(handArea.parent, "", Tokens.Colors.Accent, ToggleHand, true, Tokens.Type.Caption);
                _handButton.name = HandButtonName;
                // The glow lies behind the button (a sibling just under it), a ring round it rather than a fill, so the button's own label stays readable.
                var glow = Ui.Panel(HandButtonGlowName, handArea.parent, CardPalette.WithAlpha(Tokens.Colors.Accent, HandButtonGlowAlpha), Surfaces.StampFrame);
                glow.raycastTarget = false;
                glow.gameObject.AddComponent<HintPulse>().Configure(HandButtonGlowLowAlpha);
                _handButtonGlow = glow;
            }
            _handButton.gameObject.SetActive(true);
            _handButtonGlow.transform.SetSiblingIndex(handArea.GetSiblingIndex() + 1);
            _handButton.transform.SetSiblingIndex(_handButtonGlow.transform.GetSiblingIndex() + 1);
            var label = _handButton.GetComponentInChildren<TMP_Text>();
            label.text = $"HAND {screen.HandCount}";
            _handButtonGlow.gameObject.SetActive(screen.ShieldsPlayableFromHand);
            var rect = (RectTransform)_handButton.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0f);
            rect.sizeDelta = new Vector2(Mathf.Max(HandButtonMinWidth, label.GetPreferredValues(label.text).x + 2f * ButtonPadding), GameAreas.HandButtonHeight);
            rect.anchoredPosition = new Vector2(0f, GameAreas.HandButtonBottom);
            var glowRect = _handButtonGlow.rectTransform;
            glowRect.anchorMin = glowRect.anchorMax = glowRect.pivot = new Vector2(0.5f, 0f);
            glowRect.sizeDelta = rect.sizeDelta + 2f * HandButtonGlowReach * Vector2.one;
            glowRect.anchoredPosition = new Vector2(0f, GameAreas.HandButtonBottom - HandButtonGlowReach);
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
