using System;
using StarCartel.GameCore;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StarCartel.Presentation
{
    /// <summary>
    /// Shows a card enlarged, with its full rule text and Tax tables: the card the player clicked to look at, in the
    /// middle of the screen over a dimmed backdrop until they click or tap it, and the zoomed card the
    /// <see cref="ScreenRenderer"/> draws beside the selected card's play menu. Lies over the whole canvas; only the
    /// backdrop and the HOW IT WORKS button catch the pointer. Built by Star Cartel → Build Game Scene.
    /// </summary>
    public sealed class CardZoom : MonoBehaviour
    {
        [SerializeField] private CardView zoomedCardPrefab;
        [SerializeField] private CardVisualLibrary library;
        [SerializeField] private TMP_FontAsset headingFont;
        [SerializeField] private Sprite roundedSprite;

        private const float ButtonGap = 8f;
        private const float ButtonHeight = 44f;

        /// <summary>How far the HOW IT WORKS button reaches below a zoomed card, at the card's own scale.</summary>
        public const float ButtonSpace = ButtonGap + ButtonHeight;

        /// <summary>
        /// The player wants the How to Play page explaining an enlarged card; the flag says whether it was the card beside
        /// the selected card's play menu rather than the one in the middle of the screen.
        /// </summary>
        public event Action<CardDefinition, bool> HowItWorksChosen;

        private Image _backdrop;
        private CardView _zoomed;

        /// <summary>Whether a card is shown enlarged in the middle of the screen.</summary>
        public bool IsOpen => _backdrop != null && _backdrop.gameObject.activeSelf;

        /// <summary>The size of a zoomed card.</summary>
        public Vector2 CardSize => ((RectTransform)zoomedCardPrefab.transform).sizeDelta;

        /// <summary>
        /// Shows <paramref name="card"/> enlarged in the middle of the screen, lying as it does, e.g. as a captured Rogue
        /// Planet.
        /// </summary>
        public void Open(CardView card) => Open(card.Definition, card.Placement);

        /// <summary>Shows <paramref name="definition"/> enlarged in the middle of the screen, lying at <paramref name="placement"/>.</summary>
        public void Open(CardDefinition definition, CardPlacement placement)
        {
            if (_backdrop == null)
            {
                _backdrop = Ui.Panel("Backdrop", transform, CardPalette.WithAlpha(CardPalette.Background, 0.7f));
                Ui.Stretch(_backdrop.rectTransform);
                _backdrop.raycastTarget = true;
                // The zoomed card catches no clicks, so a click on it closes it too.
                var close = _backdrop.gameObject.AddComponent<Button>();
                close.targetGraphic = _backdrop;
                close.transition = Selectable.Transition.None;
                close.onClick.AddListener(Close);
                _zoomed = Create(_backdrop.transform, definition, placement);
            }

            _backdrop.gameObject.SetActive(true);
            _backdrop.transform.SetAsLastSibling();
            _zoomed.Show(definition, Visual(definition), placement);
            var rect = (RectTransform)_zoomed.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
        }

        /// <summary>Closes the card shown enlarged in the middle of the screen, if any.</summary>
        public void Close()
        {
            if (_backdrop != null) _backdrop.gameObject.SetActive(false);
        }

        /// <summary>
        /// A zoomed card showing <paramref name="definition"/> lying at <paramref name="placement"/> under
        /// <paramref name="parent"/>, with a HOW IT WORKS button at its bottom right. The card itself catches no clicks.
        /// </summary>
        public CardView Create(Transform parent, CardDefinition definition, CardPlacement placement = default)
        {
            var card = Instantiate(zoomedCardPrefab, parent, false);
            card.name = $"Zoomed {definition.Id}";
            var group = card.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;
            card.Show(definition, Visual(definition), placement);
            var button = new UiStyle(headingFont, null, null, roundedSprite).PrimaryButton(card.transform, "HOW IT WORKS", () =>
                {
                    var shown = card.Definition;
                    var besidePlayMenu = card != _zoomed;
                    Close();
                    HowItWorksChosen?.Invoke(shown, besidePlayMenu);
                }, size: Tokens.Type.Caption);
            button.name = "How it works";
            // Only this button catches clicks; the enlarged card remains a picture.
            var buttonGroup = button.gameObject.AddComponent<CanvasGroup>();
            buttonGroup.ignoreParentGroups = true;
            var size = ((RectTransform)card.transform).sizeDelta;
            Ui.Place((RectTransform)button.transform, size.x - 220f, size.y + ButtonGap, 220f, ButtonHeight);
            return card;
        }

        private CardVisual Visual(CardDefinition definition) => library != null ? library.Find(definition.Id) : null;
    }
}
