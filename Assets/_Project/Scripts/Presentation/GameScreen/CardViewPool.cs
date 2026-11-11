using System;
using System.Collections.Generic;
using StarCartel.GameCore;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace StarCartel.Presentation
{
    /// <summary>
    /// The card views the game screen draws with. The screen is drawn again at every step, and building a card (the prefab,
    /// its Tax tables, its text meshes) is what costs most of it, so a view is not destroyed when its area is cleared:
    /// it is parked, stripped of everything the screen put on it, and handed out again. A card that is still on the screen
    /// gets the view it had; a view that has to change card is shown again only when what it draws differs. A view that
    /// comes back is indistinguishable from a new one. Holds no rules.
    /// </summary>
    internal sealed class CardViewPool
    {
        /// <summary>How many parked views are kept after a screen is drawn; the others are destroyed.</summary>
        private const int KeptParked = 48;

        private sealed class Slot
        {
            public CardView View;
            public bool InUse;
            public int Id = -1;
            public CardDefinition Definition;
            public CardVisual Visual;
            public CardPlacement Placement;
            public bool Shown;
            public readonly HashSet<Component> Components = new HashSet<Component>();
            public readonly HashSet<Transform> Children = new HashSet<Transform>();
            public List<Graphic> Suppressed;
            public CardPointer Pointer;
        }

        private readonly CardView _prefab;
        private readonly RectTransform _parking;
        private readonly Action<CardView> _prepare;
        private readonly Dictionary<CardView, Slot> _slots = new Dictionary<CardView, Slot>();
        private readonly List<Slot> _parked = new List<Slot>();
        private readonly List<Slot> _inUse = new List<Slot>();
        private readonly List<Component> _buffer = new List<Component>();

        /// <param name="prefab">The card prefab views are made of.</param>
        /// <param name="parking">An inactive object parked views wait under.</param>
        /// <param name="prepare">Adds what every view of the screen has (a click handler); run once, on a new view.</param>
        public CardViewPool(CardView prefab, RectTransform parking, Action<CardView> prepare)
        {
            _prefab = prefab;
            _parking = parking;
            _prepare = prepare;
        }

        /// <summary>How many views exist, in use or parked.</summary>
        public int Count => _slots.Count;

        /// <summary>Whether <paramref name="view"/> is one of the pool's.</summary>
        public bool Owns(CardView view) => view != null && _slots.ContainsKey(view);

        /// <summary>
        /// A view for card <paramref name="id"/> lying as <paramref name="placement"/> under <paramref name="parent"/>, at the
        /// card's size and the origin of the parent, upright and at its full scale: the view the card had if it is parked, else
        /// one that already shows the same card, else any parked one, else a new one.
        /// </summary>
        public CardView Acquire(int id, CardDefinition definition, CardVisual visual, CardPlacement placement, RectTransform parent)
        {
            var slot = Take(id, definition, visual, placement) ?? Create();
            slot.InUse = true;
            slot.Id = id;
            _inUse.Add(slot);
            var rect = (RectTransform)slot.View.transform;
            rect.SetParent(parent, false);
            slot.View.gameObject.SetActive(true);
            rect.localRotation = Quaternion.identity;
            rect.localScale = Vector3.one;
            return slot.View;
        }

        /// <summary>Shows <paramref name="definition"/> on <paramref name="view"/>, unless it already draws exactly that.</summary>
        public void Show(CardView view, CardDefinition definition, CardVisual visual, CardPlacement placement)
        {
            var slot = _slots[view];
            if (slot.Shown && ReferenceEquals(slot.Definition, definition) && ReferenceEquals(slot.Visual, visual)
                && slot.Placement.Equals(placement)) return;
            view.Show(definition, visual, placement);
            slot.Shown = true;
            slot.Definition = definition;
            slot.Visual = visual;
            slot.Placement = placement;
        }

        /// <summary>
        /// Stops every graphic of <paramref name="view"/> that catches the pointer from doing so (a miniature belongs to the
        /// button it lies on); they catch it again when the view is parked.
        /// </summary>
        public void IgnorePointer(CardView view)
        {
            var slot = _slots[view];
            slot.Suppressed ??= new List<Graphic>();
            foreach (var graphic in view.GetComponentsInChildren<Graphic>(true))
            {
                if (!graphic.raycastTarget) continue;
                graphic.raycastTarget = false;
                slot.Suppressed.Add(graphic);
            }
        }

        /// <summary>
        /// Parks every view in use under <paramref name="area"/> (but <paramref name="keep"/> and what lies under it), calling
        /// <paramref name="parked"/> with each view's card id; to be called before the area is cleared.
        /// </summary>
        public void ParkWithin(Transform area, Transform keep, Action<int, CardView> parked)
        {
            for (var i = _inUse.Count - 1; i >= 0; i--)
            {
                var slot = _inUse[i];
                if (slot.View == null)
                {
                    // Destroyed with the object it lay under.
                    _inUse.RemoveAt(i);
                    _slots.Remove(slot.View);
                    continue;
                }
                var transform = slot.View.transform;
                if (!transform.IsChildOf(area) || keep != null && transform.IsChildOf(keep)) continue;
                _inUse.RemoveAt(i);
                var id = slot.Id;
                Park(slot);
                parked?.Invoke(id, slot.View);
            }
        }

        /// <summary>Destroys the parked views beyond the few that are kept, to be called once a screen is drawn.</summary>
        public void Trim()
        {
            _parked.RemoveAll(s => s.View == null);
            while (_parked.Count > KeptParked)
            {
                var slot = _parked[0];
                _parked.RemoveAt(0);
                _slots.Remove(slot.View);
                Object.Destroy(slot.View.gameObject);
            }
        }

        private Slot Take(int id, CardDefinition definition, CardVisual visual, CardPlacement placement)
        {
            var best = -1;
            var bestScore = -1;
            for (var i = 0; i < _parked.Count; i++)
            {
                var slot = _parked[i];
                if (slot.View == null) continue;
                var sameCard = ReferenceEquals(slot.Definition, definition) && slot.Shown;
                var score = (sameCard && ReferenceEquals(slot.Visual, visual) && slot.Placement.Equals(placement) ? 4 : sameCard ? 2 : 0)
                    + (slot.Id == id ? 1 : 0);
                if (score <= bestScore) continue;
                best = i;
                bestScore = score;
                if (score == 5) break;
            }
            // A parked view that shows another card is taken only after the ones that show the card itself (the scoring above).
            if (best < 0)
            {
                _parked.RemoveAll(s => s.View == null);
                return null;
            }
            var found = _parked[best];
            _parked.RemoveAt(best);
            return found;
        }

        private Slot Create()
        {
            var view = Object.Instantiate(_prefab, _parking, false);
            var slot = new Slot { View = view };
            _slots[view] = slot;
            _prepare?.Invoke(view);
            slot.Pointer = view.GetComponent<CardPointer>();
            foreach (Transform child in view.transform) slot.Children.Add(child);
            foreach (var component in view.GetComponents<Component>()) slot.Components.Add(component);
            return slot;
        }

        /// <summary>Takes the view out of the screen and strips it of everything the screen added to it.</summary>
        private void Park(Slot slot)
        {
            var view = slot.View;
            slot.InUse = false;
            view.PaymentValueOnTop = false;
            var rect = (RectTransform)view.transform;
            rect.SetParent(_parking, false);

            if (slot.Suppressed != null)
            {
                foreach (var graphic in slot.Suppressed)
                    if (graphic != null) graphic.raycastTarget = true;
                slot.Suppressed.Clear();
            }

            // The outlines, tags, glows and check marks the screen put on the card.
            for (var i = rect.childCount - 1; i >= 0; i--)
            {
                var child = rect.GetChild(i);
                if (slot.Children.Contains(child)) continue;
                child.gameObject.SetActive(false);
                child.SetParent(null, false);
                Object.Destroy(child.gameObject);
            }

            // The drag, the sway, the dimming and the outline. Removed at once, so a view handed out again in this frame finds
            // none of them (a card hidden or dimmed by looking for its group must not find the old one).
            view.GetComponents(_buffer);
            for (var i = _buffer.Count - 1; i >= 0; i--)
                if (!slot.Components.Contains(_buffer[i])) Object.DestroyImmediate(_buffer[i]);
            _buffer.Clear();
            // Nothing it was drawn for clicks it or enlarges it any more.
            if (slot.Pointer != null) slot.Pointer.Init(null, null, null, default);
            _parked.Add(slot);
        }
    }
}
