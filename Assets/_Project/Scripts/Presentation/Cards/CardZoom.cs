using StarCartel.GameCore;
using UnityEngine;

namespace StarCartel.Presentation
{
    /// <summary>
    /// Shows one card enlarged, with its full rule text and Tax tables, on the side of the screen away from the pointer:
    /// while a card is hovered, or pinned by a right click until the card is right-clicked again. Lies over the whole
    /// canvas and never catches the pointer. Built by Star Cartel → Build Game Scene.
    /// </summary>
    public sealed class CardZoom : MonoBehaviour
    {
        private const float Margin = 40f;

        [SerializeField] private CardView zoomedCardPrefab;
        [SerializeField] private CardVisualLibrary library;

        private CardView _zoomed;
        private CardView _hovered;

        /// <summary>The pinned card's definition, kept rather than its view, which a redraw replaces.</summary>
        private CardDefinition _pinned;

        public void Hover(CardView card, Vector2 pointer)
        {
            _hovered = card;
            if (_pinned == null) Show(card, pointer);
        }

        public void Unhover(CardView card)
        {
            if (_hovered != card) return;
            _hovered = null;
            if (_pinned == null) Hide();
        }

        /// <summary>Pins <paramref name="card"/>, or unpins it when a card like it is the pinned one.</summary>
        public void TogglePin(CardView card, Vector2 pointer)
        {
            if (_pinned == card.Definition)
            {
                Unpin();
                return;
            }
            _pinned = card.Definition;
            Show(card, pointer);
        }

        public void Unpin()
        {
            _pinned = null;
            Hide();
        }

        /// <summary>Forgets the hovered card, whose view is about to be redrawn; a pinned card stays.</summary>
        public void EndHover()
        {
            _hovered = null;
            if (_pinned == null) Hide();
        }

        /// <summary>Shows <paramref name="card"/> enlarged, lying as it does, e.g. as a captured Rogue Planet.</summary>
        private void Show(CardView card, Vector2 pointer)
        {
            var definition = card.Definition;
            if (_zoomed == null)
            {
                _zoomed = Instantiate(zoomedCardPrefab, transform, false);
                _zoomed.name = "Zoomed";
                var group = _zoomed.gameObject.AddComponent<CanvasGroup>();
                group.blocksRaycasts = false;
                group.interactable = false;
            }

            _zoomed.gameObject.SetActive(true);
            _zoomed.Show(definition, library != null ? library.Find(definition.Id) : null, card.Placement);

            // Opposite the pointer, so the zoomed card never covers the one it shows.
            var area = ((RectTransform)transform).rect;
            var rect = (RectTransform)_zoomed.transform;
            var size = rect.sizeDelta;
            var onLeft = pointer.x > Screen.width / 2f;
            Ui.Place(rect, onLeft ? Margin : area.width - size.x - Margin, (area.height - size.y) / 2f, size.x, size.y);
            rect.SetAsLastSibling();
        }

        private void Hide()
        {
            if (_zoomed != null) _zoomed.gameObject.SetActive(false);
        }
    }
}
