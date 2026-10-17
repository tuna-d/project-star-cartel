using System;
using System.Collections.Generic;
using System.Linq;
using StarCartel.GameCore;
using StarCartel.Interaction;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace StarCartel.Presentation
{
    /// <summary>
    /// The viewer's Orbit Rail: their Table as one node per Planet Group in the middle of the screen, with the popover of
    /// the node that is open. Draws what <see cref="ScreenModel.Rail"/> states.
    /// </summary>
    public sealed partial class ScreenRenderer
    {
        private const float RailNodeWidth = 152f;
        private const float RailNodeHeight = 184f;
        private const float RailGap = Tokens.Space.M;
        private const float RailPadding = Tokens.Space.L;
        private const float RailRingSize = 96f;
        private const float RailRingTop = 6f;
        private const float RailDotSize = 16f;
        private const float RailMarkSize = 28f;
        private const float RailPillWidth = 104f;
        private const float RailPillHeight = 30f;
        private const float RailMaxDots = 8;

        private const float PopoverCardColumn = CardWidth * TableCardScale;
        private const float PopoverLadderWidth = 190f;
        private const float PopoverPadding = Tokens.Space.M;
        private const float PopoverMaxCardsHeight = 330f;
        private const float PopoverRow = 26f;
        private const float PopoverGap = Tokens.Space.S;

        [Header("Orbit Rail and Player Orb art (placeholders in Art/Placeholders, see docs/art-list.md)")]
        [SerializeField] private Sprite orbitRingSprite;
        [SerializeField] private Sprite planetDotSprite;
        [SerializeField] private Sprite nodeStarSprite;
        [SerializeField] private Sprite addOnMarkSprite;
        [SerializeField] private Sprite playerOrbSprite;

        /// <summary>The node whose popover is open: its Star System (-1 for the Unassigned Rogue Planets) and its Drop Zone index.</summary>
        private (int System, int Zone)? _openNode;

        /// <summary>How far the rail is scrolled, as its contents' anchored x (zero or negative).</summary>
        private float _railScroll;

        private readonly List<RectTransform> _railNodes = new List<RectTransform>();
        private ScrollRect _railScrollRect;
        private RectTransform _railHint;
        private RectTransform _railPopover;
        private RectTransform _railFree;
        private int _railCount;
        private RectTransform _railContent;

        /// <summary>The nodes of the Orbit Rail as last drawn, in order.</summary>
        public IReadOnlyList<RectTransform> RailNodes => _railNodes;

        /// <summary>The scrolling rail, or null while it is empty.</summary>
        public ScrollRect RailScroll => _railScrollRect;

        /// <summary>The hint on an empty rail, or null while it has nodes.</summary>
        public RectTransform RailHint => _railHint;

        /// <summary>The open node's popover, or null while none is open.</summary>
        public RectTransform RailPopover => _railPopover;

        private static Sprite Or(Sprite sprite, Sprite fallback) => sprite != null ? sprite : fallback;

        private static (int, int) KeyOf(RailNode node) => (node.System.HasValue ? (int)node.System.Value : -1, node.ZoneIndex);

        /// <summary>Opens the popover of node <paramref name="index"/>, or closes it when it is the open one.</summary>
        private void ToggleNode(RailNode node)
        {
            var key = KeyOf(node);
            _openNode = _openNode.HasValue && _openNode.Value == key ? null : ((int, int)?)key;
            if (_screen != null && _screen.View != null) ShowRail(_screen);
        }

        /// <summary>
        /// Closes the open popover when a click lands anywhere but on it or on a node (a node's own touch opens or closes
        /// its popover). Only the popover is taken down, so the click goes on to whatever lies under it.
        /// </summary>
        public void CloseRailPopoverOutside(Vector2 position)
        {
            if (_railPopover == null || zoom.IsOpen || EventSystem.current == null) return;
            _pointerHits.Clear();
            EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = position }, _pointerHits);
            if (_pointerHits.Count > 0)
            {
                var hit = _pointerHits[0].gameObject.transform;
                if (hit.IsChildOf(_railPopover) || _railNodes.Any(node => node != null && hit.IsChildOf(node))) return;
            }
            _openNode = null;
            foreach (var card in _railPopover.GetComponentsInChildren<CardView>(true))
                foreach (var id in _cards.Where(c => c.Value == card).Select(c => c.Key).ToList()) _cards.Remove(id);
            _railPopover.gameObject.SetActive(false);
            Destroy(_railPopover.gameObject);
            _railPopover = null;
            foreach (var node in _railNodes)
                if (node != null && node.TryGetComponent<Image>(out var image)) image.color = Color.clear;
        }

        private void ShowRail(ScreenModel screen)
        {
            if (_railScrollRect != null) _railScroll = _railScrollRect.content.anchoredPosition.x;
            // The cards of the popover about to go are no longer on screen.
            if (_railPopover != null)
                foreach (var gone in _railPopover.GetComponentsInChildren<CardView>(true))
                    foreach (var id in _cards.Where(c => c.Value == gone).Select(c => c.Key).ToList()) _cards.Remove(id);
            Ui.Clear(tableArea);
            _railNodes.Clear();
            _railScrollRect = null;
            _railHint = null;
            _railPopover = null;
            _railFree = null;
            _railContent = null;
            _railCount = 0;

            var nodes = screen.Rail.ToList();
            var choosing = screen.SelectableSystems.Count > 0 || screen.CanSelectUnassigned;
            var emptyUnassigned = screen.CanSelectUnassigned && !nodes.Any(n => n.IsUnassigned);
            var count = nodes.Count + (emptyUnassigned ? 1 : 0);
            if (count == 0)
            {
                _openNode = null;
                ShowRailHint();
                return;
            }

            var width = tableArea.rect.width;
            var height = tableArea.rect.height;
            // The rail scrolls when its nodes do not fit; then it also scrolls to the free cell after the last node, where a
            // new Planet Group starts when a card is dragged onto it. When they fit, the free cell is what room is left.
            var contentWidth = 2f * RailPadding + count * RailNodeWidth + (count - 1) * RailGap;
            if (contentWidth > width) contentWidth += RailGap + RailNodeWidth;
            var viewportImage = Ui.Panel("Rail", tableArea, Color.clear);
            viewportImage.raycastTarget = true;
            var viewport = viewportImage.rectTransform;
            viewport.gameObject.AddComponent<RectMask2D>();
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            var viewportHeight = Mathf.Min(height, RailNodeHeight + 2f * Tokens.Space.S);
            Ui.Place(viewport, 0f, height - viewportHeight, width, viewportHeight);
            var content = Ui.Rect("Nodes", viewport);
            Ui.Place(content, 0f, 0f, Mathf.Max(width, contentWidth), viewportHeight);
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = contentWidth > width;
            scroll.vertical = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 40f;
            var maxScroll = Mathf.Max(0f, contentWidth - width);
            content.anchoredPosition = new Vector2(-Mathf.Min(-_railScroll, maxScroll), 0f);
            _railScrollRect = scroll;
            _railContent = content;
            _railFree = Ui.Rect("Free part", tableArea);
            _railCount = count;
            scroll.onValueChanged.AddListener(_ =>
            {
                _railScroll = content.anchoredPosition.x;
                PlaceRailFree(count);
            });

            var top = (viewportHeight - RailNodeHeight) / 2f;
            var open = (RailNode)null;
            RectTransform openRect = null;
            for (var i = 0; i < count; i++)
            {
                var node = i < nodes.Count ? nodes[i] : null;
                var rect = ShowNode(screen, content, node, RailPadding + i * (RailNodeWidth + RailGap), top, choosing);
                _railNodes.Add(rect);
                if (node != null && _openNode.HasValue && KeyOf(node) == _openNode.Value)
                {
                    open = node;
                    openRect = rect;
                }
            }

            PlaceRailFree(count);
            if (open == null)
            {
                _openNode = null;
                return;
            }
            ShowPopover(screen, open, openRect, viewport);
        }

        /// <summary>
        /// Puts the free part of the rail, the cell after the last node, where it shows, cut to the rail's view. Out of view
        /// it has no area at all, so it is neither lit nor hit.
        /// </summary>
        private void PlaceRailFree(int nodes)
        {
            if (_railFree == null || _railContent == null) return;
            var width = tableArea.rect.width;
            var left = Mathf.Max(0f, _railContent.anchoredPosition.x + RailPadding + nodes * (RailNodeWidth + RailGap));
            var right = Mathf.Min(width, _railContent.anchoredPosition.x + RailPadding + nodes * (RailNodeWidth + RailGap) + RailNodeWidth);
            var visible = right > left;
            _railFree.gameObject.SetActive(visible);
            if (!visible) return;
            var viewport = _railContent.parent as RectTransform;
            var top = viewport != null ? tableArea.rect.height - viewport.rect.height : 0f;
            Ui.Place(_railFree, left, top, right - left, viewport != null ? viewport.rect.height : tableArea.rect.height);
        }

        /// <summary>
        /// When a card is picked up and the free part of the rail shows narrower than a fingertip (<see cref="DropLights.MinHitSize"/>)
        /// because the rail is scrolled, scrolls the rail so the whole free cell is in view.
        /// </summary>
        public void RevealRailFree()
        {
            if (_railFree == null || _railContent == null || _railScrollRect == null || !_railFree.gameObject.activeSelf) return;
            if (_railFree.rect.width >= DropLights.MinHitSize) return;
            var width = tableArea.rect.width;
            var cell = RailPadding + _railCount * (RailNodeWidth + RailGap);
            var x = _railContent.anchoredPosition.x;
            if (x + cell < 0f) x = -cell;
            else if (x + cell + RailNodeWidth > width) x = width - cell - RailNodeWidth;
            x = Mathf.Clamp(x, Mathf.Min(0f, width - _railContent.rect.width), 0f);
            _railScrollRect.velocity = Vector2.zero;
            _railContent.anchoredPosition = new Vector2(x, _railContent.anchoredPosition.y);
            _railScroll = x;
            PlaceRailFree(_railCount);
        }

        private void ShowRailHint()
        {
            var hint = Ui.Text("Hint", tableArea, bodyFont, Tokens.Type.Body, Tokens.Colors.TextMuted, TextAlignmentOptions.Center,
                "Drop a Planet here to found a system");
            Ui.Stretch(hint.rectTransform);
            _railHint = hint.rectTransform;
        }

        /// <summary>
        /// One node: the orbit with a dot per Planet the Star System needs, filled for each held, the count in its middle, a
        /// star when complete and a mark when it carries add-ons, the Star System's name in its colour and the Tax pill. A
        /// node of <c>null</c> is an empty Unassigned Rogue Planet node, offered while a Rogue Planet may be left unassigned.
        /// </summary>
        private RectTransform ShowNode(ScreenModel screen, RectTransform content, RailNode node, float x, float y, bool choosing)
        {
            var unassigned = node == null || node.IsUnassigned;
            var system = node?.System;
            var colour = unassigned ? Tokens.Colors.TextMuted : CardPalette.SystemColour(system.Value);
            var complete = node != null && node.IsComplete;
            var planets = node?.Planets ?? 0;
            var size = unassigned ? Mathf.Min(planets, (int)RailMaxDots) : node.Size;
            var isOpen = node != null && _openNode.HasValue && KeyOf(node) == _openNode.Value;

            var root = Ui.Panel(unassigned ? "Node Unassigned" : $"Node {system}", content,
                isOpen ? CardPalette.WithAlpha(Tokens.Colors.SurfaceRaised, 0.55f) : Color.clear, roundedSprite);
            root.raycastTarget = true;
            var rect = Ui.Place(root.rectTransform, x, y, RailNodeWidth, RailNodeHeight);

            // The orbit.
            var ringLeft = (RailNodeWidth - RailRingSize) / 2f;
            if (!unassigned || planets > 0 || orbitRingSprite != null)
            {
                var ring = Ui.Panel("Orbit", root.transform, complete ? Tokens.Colors.Accent : CardPalette.WithAlpha(colour, 0.55f), orbitRingSprite);
                ring.type = Image.Type.Simple;
                if (orbitRingSprite == null) ring.enabled = false;
                Ui.Place(ring.rectTransform, ringLeft, RailRingTop, RailRingSize, RailRingSize);
                if (complete) Glow(ring.gameObject);
            }
            var radius = (RailRingSize - RailDotSize) / 2f;
            for (var d = 0; d < size; d++)
            {
                var angle = (-90f + d * 360f / size) * Mathf.Deg2Rad;
                var filled = d < planets;
                var dot = Ui.Panel(filled ? "Planet" : "Empty", root.transform,
                    filled ? colour : CardPalette.WithAlpha(Tokens.Colors.TextMuted, 0.35f), Or(planetDotSprite, roundedSprite));
                if (planetDotSprite == null) dot.pixelsPerUnitMultiplier = 8f;
                Ui.Place(dot.rectTransform, ringLeft + RailRingSize / 2f - RailDotSize / 2f + radius * Mathf.Cos(angle),
                    RailRingTop + RailRingSize / 2f - RailDotSize / 2f + radius * Mathf.Sin(angle), RailDotSize, RailDotSize);
            }
            var held = Ui.Text("Held", root.transform, headingFont, Tokens.Type.Label, complete ? Tokens.Colors.Accent : Tokens.Colors.Text,
                TextAlignmentOptions.Center, unassigned ? planets.ToString() : $"{planets}/{node.Size}");
            Ui.Place(held.rectTransform, ringLeft + 12f, RailRingTop + (RailRingSize - 32f) / 2f, RailRingSize - 24f, 32f);

            if (complete)
            {
                var star = Ui.Panel("Star", root.transform, Tokens.Colors.Accent, Or(nodeStarSprite, roundedSprite));
                if (nodeStarSprite == null) star.pixelsPerUnitMultiplier = 8f;
                Ui.Place(star.rectTransform, ringLeft + RailRingSize - RailMarkSize + 6f, RailRingTop - 4f, RailMarkSize, RailMarkSize);
            }
            if (node != null && node.HasAddOns)
            {
                var mark = Ui.Panel("Add-ons", root.transform, CardPalette.Action, Or(addOnMarkSprite, roundedSprite));
                if (addOnMarkSprite == null) mark.pixelsPerUnitMultiplier = 8f;
                Ui.Place(mark.rectTransform, ringLeft + RailRingSize - RailMarkSize + 6f, RailRingTop + RailRingSize - RailMarkSize + 4f, RailMarkSize, RailMarkSize);
            }

            // The name, and the Tax pill (or, for the Unassigned Rogue Planets, that they demand none).
            var label = unassigned ? "Unassigned" : system.ToString();
            if (node?.Number != null) label += $" #{node.Number}";
            var name = Ui.Text("System", root.transform, boldFont, Tokens.Type.Caption + 2f, colour, TextAlignmentOptions.Center, label);
            name.fontStyle = FontStyles.UpperCase;
            Ui.Place(name.rectTransform, 0f, RailRingTop + RailRingSize + 8f, RailNodeWidth, 26f);
            if (unassigned)
            {
                var note = Ui.Text("Detail", root.transform, bodyFont, Tokens.Type.Caption, Tokens.Colors.TextMuted, TextAlignmentOptions.Center,
                    planets == 1 ? "1 Rogue Planet" : $"{planets} Rogue Planets");
                Ui.Place(note.rectTransform, 0f, RailRingTop + RailRingSize + 40f, RailNodeWidth, RailPillHeight);
            }
            else
            {
                var pill = Ui.Panel("Tax", root.transform, CardPalette.WithAlpha(Tokens.Colors.Background, 0.7f), roundedSprite);
                pill.pixelsPerUnitMultiplier = Tokens.Radius.Control;
                Ui.Place(pill.rectTransform, (RailNodeWidth - RailPillWidth) / 2f, RailRingTop + RailRingSize + 40f, RailPillWidth, RailPillHeight);
                var tax = Ui.Text("Amount", pill.transform, boldFont, Tokens.Type.Caption + 2f, complete ? Tokens.Colors.Accent : Tokens.Colors.Text,
                    TextAlignmentOptions.Center, Crystals.Format(node.Tax));
                Ui.Stretch(tax.rectTransform);
                RememberTaxLabel(screen.Viewer, system.Value, node.ZoneIndex, tax, tax.text);
            }

            // What touching it does: choose its Star System while one is asked for, else open its popover.
            Action chosen = null;
            if (!unassigned && screen.SelectableSystems.Contains(system.Value)) chosen = () => SystemChosen?.Invoke(system.Value);
            else if (unassigned && screen.CanSelectUnassigned) chosen = () => UnassignedChosen?.Invoke();
            var holdsChoices = node != null && node.Cards.Concat(node.AddOns)
                .Any(c => screen.SelectableCards.Contains(c.InstanceId) || IsTarget(screen, c.InstanceId));
            if (chosen != null)
            {
                _playControls.Add(rect);
                Highlight(root.gameObject, 3f, Tokens.Colors.Accent);
                Clickable(root, chosen);
            }
            else
            {
                if (choosing || (ChoosingCards(screen) && !holdsChoices)) Dim(root.gameObject);
                if (holdsChoices) Highlight(root.gameObject, 3f, Tokens.Colors.Accent);
                if (node != null) Clickable(root, () => ToggleNode(node));
            }

            // The Drop Zones of the node, for dragging a card onto it.
            if (unassigned)
            {
                _unassignedDropArea = rect;
                RememberPlanetGroup(screen.Viewer, null, 0, rect);
            }
            else
            {
                RememberGroupArea(screen.Viewer, node.Group, rect);
                RememberPlanetGroup(screen.Viewer, system.Value, node.ZoneIndex, rect, node.Group.Cards);
                _groupDropAreas[DropZone.OfPlanetGroup(system.Value, node.ZoneIndex)] = rect;
            }
            return rect;
        }

        /// <summary>
        /// The open node's popover above it: its cards and its Tax ladder, the Tax for each number of Planets with the
        /// current one highlighted, its add-ons and the Tax now. A touch anywhere else closes it.
        /// </summary>
        private void ShowPopover(ScreenModel screen, RailNode node, RectTransform nodeRect, RectTransform viewport)
        {
            var cards = node.Cards.Concat(node.AddOns).ToList();
            var cardWidth = CardWidth * TableCardScale;
            var cardHeight = CardHeight * TableCardScale;
            var step = OverlapStep(TableCardStep, PopoverMaxCardsHeight - cardHeight, cards.Count, TableCardScale);
            var cardsHeight = cardHeight + Mathf.Max(0, cards.Count - 1) * step;

            var ladderRows = node.TaxLadder.Count + (node.HasAddOns ? node.AddOns.Count : 0) + 2;
            var ladderHeight = ladderRows * PopoverRow;
            var width = PopoverPadding * 2f + PopoverCardColumn + PopoverGap + PopoverLadderWidth;
            var height = PopoverPadding * 2f + Mathf.Max(cardsHeight, ladderHeight);

            var panel = _style.Panel("Popover", tableArea, raised: true, catchesClicks: true);
            Glow(panel.gameObject);
            // Above the node, centred on it and kept inside the rail's area.
            var local = tableArea.InverseTransformPoint(nodeRect.TransformPoint(new Vector3(nodeRect.rect.center.x, nodeRect.rect.yMax, 0f)));
            var areaWidth = tableArea.rect.width;
            var left = Mathf.Clamp(local.x - tableArea.rect.xMin - width / 2f, 0f, Mathf.Max(0f, areaWidth - width));
            var topY = tableArea.rect.yMax - local.y - Tokens.Space.S - height;
            Ui.Place(panel.rectTransform, left, topY, width, height);
            _railPopover = panel.rectTransform;

            for (var c = 0; c < cards.Count; c++)
            {
                var card = cards[c];
                var id = card.InstanceId;
                var view = AddCard(panel.rectTransform, card, PopoverPadding, PopoverPadding + c * step, TableCardScale,
                    ClickFor(screen, card), node.IsUnassigned ? CardPlacement.Unassigned : CardPlacement.In(node.Group, card));
                view.PlateOnTop = true;
                if (screen.TargetedCards.Contains(id))
                {
                    Highlight(view.gameObject, 8f, CardPalette.Action);
                    Tag(view.transform, "GIVE");
                }
                else if (screen.SelectedCard == id || screen.HighlightedCards.Contains(id)) Highlight(view.gameObject, 8f, Tokens.Colors.Accent);
                else if (ChoosingCards(screen)) Dim(view.gameObject);
                else MarkForPayment(screen, view, card);
                if (screen.Panel != DecisionPanel.Payment && screen.DropZones.ContainsKey(id)) EnableAssetDrag(screen, view, card);
            }

            ShowLadder(panel.rectTransform, node, PopoverPadding + PopoverCardColumn + PopoverGap, PopoverPadding);
        }

        /// <summary>The Tax ladder of <paramref name="node"/> with the step it is on highlighted, then its add-ons and the Tax now.</summary>
        private void ShowLadder(RectTransform panel, RailNode node, float x, float y)
        {
            var title = Ui.Text("Title", panel, boldFont, Tokens.Type.Caption, node.IsUnassigned ? Tokens.Colors.TextMuted : CardPalette.SystemColour(node.System.Value),
                TextAlignmentOptions.Left, node.IsUnassigned ? "UNASSIGNED ROGUE PLANETS" : $"{node.System.ToString().ToUpperInvariant()} TAX");
            Ui.Place(title.rectTransform, x, y, PopoverLadderWidth, PopoverRow);
            if (node.IsUnassigned)
            {
                var none = Ui.Text("None", panel, bodyFont, Tokens.Type.Caption, Tokens.Colors.TextMuted, TextAlignmentOptions.Left, "No Tax");
                Ui.Place(none.rectTransform, x, y + PopoverRow, PopoverLadderWidth, PopoverRow);
                return;
            }

            var row = 1;
            for (var step = 0; step < node.TaxLadder.Count; step++)
            {
                var current = step == node.LadderStep;
                var line = Ui.Panel(current ? "Current" : "Step", panel, current ? CardPalette.WithAlpha(Tokens.Colors.Accent, 0.28f) : Color.clear, roundedSprite);
                Ui.Place(line.rectTransform, x, y + row * PopoverRow, PopoverLadderWidth, PopoverRow - 2f);
                var text = Ui.Text("Amount", line.transform, bodyFont, Tokens.Type.Caption, current ? Tokens.Colors.Accent : Tokens.Colors.Text,
                    TextAlignmentOptions.Left, $"{step + 1} {(step == 0 ? "Planet" : "Planets")}  {Crystals.Format(node.TaxLadder[step])}");
                Ui.Stretch(text.rectTransform, 8f, 0f, 4f, 0f);
                row++;
            }
            foreach (var addOn in node.AddOns)
            {
                var amount = addOn.Definition.ActionType == ActionType.SpaceStation ? CoreInfo.SpaceStationTax : CoreInfo.OrbitalColonyTax;
                var text = Ui.Text("Add-on", panel, bodyFont, Tokens.Type.Caption, CardPalette.Action, TextAlignmentOptions.Left,
                    $"+ {(addOn.Definition.ActionType == ActionType.SpaceStation ? "Space Station" : "Orbital Colony")}  {Crystals.Format(amount)}");
                Ui.Place(text.rectTransform, x + 8f, y + row * PopoverRow, PopoverLadderWidth - 8f, PopoverRow);
                row++;
            }
            var now = Ui.Text("Now", panel, boldFont, Tokens.Type.Caption + 2f, Tokens.Colors.Text, TextAlignmentOptions.Left,
                $"Tax now  {Crystals.Format(node.Tax)}");
            Ui.Place(now.rectTransform, x + 8f, y + row * PopoverRow + 4f, PopoverLadderWidth - 8f, PopoverRow);
        }
    }
}
