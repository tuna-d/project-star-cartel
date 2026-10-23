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
    /// The viewer's Orbit Rail as an orbit map in the middle of the screen: a pulsing core, concentric orbits, a faint
    /// radial grid and an asteroid belt, with one node per Planet Group on the middle orbit and the rest on an outer orbit,
    /// and the popover of the node that is open. Draws what <see cref="ScreenModel.Rail"/> and
    /// <see cref="ScreenModel.RailSlots"/> state.
    /// </summary>
    public sealed partial class ScreenRenderer
    {
        /// <summary>The scale an inner-orbit node is drawn at; a phone's smaller map needs smaller nodes.</summary>
        private const float InnerNodeScaleLandscape = 0.85f;
        private const float InnerNodeScalePortrait = 0.75f;

        // The orbits are ellipses, as shares of the map's width and height (the outer one in the room the small nodes leave).
        private const float InnerRadiusXLandscape = 0.25f;
        private const float InnerRadiusYLandscape = 0.28f;
        private const float InnerRadiusXPortrait = 0.30f;
        private const float InnerRadiusYPortrait = 0.26f;
        private const float OuterRadiusXShare = 0.40f;
        private const float OuterRadiusXSharePortrait = 0.44f;
        private const float OuterEdgeMargin = 4f;
        private const float OuterStartAngle = 15f;
        private const float OuterStartAnglePortrait = 90f;
        private const float CoreSize = 64f;
        private const float CoreGlowShare = 2.2f;
        private const float CorePulseGrow = 0.14f;
        private const float CorePulsePeriod = 3f;
        private const int GridSpokes = 12;
        private const int BeltAsteroids = 36;
        private const float BeltShare = 1.22f;

        /// <summary>The angles the inner orbit's slots sit at, in degrees counter-clockwise from the right: the first three make a triangle, so a young Table looks balanced.</summary>
        private static readonly float[] InnerAnglesLandscape = { 150f, 30f, 270f, 210f, 330f, 90f };
        private static readonly float[] InnerAnglesPortrait = { 135f, 45f, 225f, 315f };

        private const float PopoverCardColumn = CardWidth * TableCardScale;
        private const float PopoverLadderWidth = 190f;
        private const float PopoverPadding = Tokens.Space.M;
        private const float PopoverMaxCardsHeight = 330f;
        private const float PopoverRow = 26f;
        private const float PopoverGap = Tokens.Space.S;

        [Header("Orbit map and Comm Pod art (placeholders in Art/Placeholders, see docs/art-list.md)")]
        [SerializeField] private Sprite orbitRingSprite;
        [SerializeField] private Sprite planetDotSprite;
        [SerializeField] private Sprite planetRingSprite;
        [SerializeField] private Sprite nodeStarSprite;
        [SerializeField] private Sprite addOnMarkSprite;

        /// <summary>The node whose popover is open: its Star System (-1 for the Unassigned Rogue Planets) and its Drop Zone index.</summary>
        private (int System, int Zone)? _openNode;

        private readonly List<RectTransform> _railNodes = new List<RectTransform>();
        private RectTransform _railPopover;
        private RectTransform _railFree;
        private RectTransform _railMap;
        private RectTransform _railCore;

        /// <summary>The style the orbit map nodes are drawn with; the small nodes under the Comm Pods use the same one.</summary>
        public OrbitNodeStyle NodeStyle => new OrbitNodeStyle
        {
            Ring = orbitRingSprite, Dot = planetDotSprite, EmptyDot = planetRingSprite, Star = nodeStarSprite, AddOn = addOnMarkSprite, Rounded = roundedSprite,
            Heading = headingFont, Bold = boldFont, Body = bodyFont,
        };

        /// <summary>The orbit map (core, orbits, grid, belt and nodes), or null before the first draw.</summary>
        public RectTransform RailMap => _railMap;

        /// <summary>The map's pulsing core, or null before the first draw.</summary>
        public RectTransform RailCore => _railCore;

        /// <summary>The nodes of the orbit map as last drawn, in the order of <see cref="ScreenModel.Rail"/>.</summary>
        public IReadOnlyList<RectTransform> RailNodes => _railNodes;

        /// <summary>The open node's popover, or null while none is open.</summary>
        public RectTransform RailPopover => _railPopover;

        private static Sprite Or(Sprite sprite, Sprite fallback) => sprite != null ? sprite : fallback;

        private static (int, int) KeyOf(RailNode node) => (node.System.HasValue ? (int)node.System.Value : -1, node.ZoneIndex);

        /// <summary>Opens the popover of node <paramref name="node"/>, or closes it when it is the open one.</summary>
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
            var floor = tableArea.GetComponent<CanvasGroup>();
            if (floor == null) floor = tableArea.gameObject.AddComponent<CanvasGroup>();
            floor.alpha = screen.ChoiceSide == CardChoiceSide.Opponent ? 0.45f : 1f;
            // The cards of the popover about to go are no longer on screen.
            if (_railPopover != null)
                foreach (var gone in _railPopover.GetComponentsInChildren<CardView>(true))
                    foreach (var id in _cards.Where(c => c.Value == gone).Select(c => c.Key).ToList()) _cards.Remove(id);
            Ui.Clear(tableArea);
            _railNodes.Clear();
            _railPopover = null;
            _railFree = null;
            _railMap = null;
            _railCore = null;

            var layout = GetComponent<DeviceLayout>().Layout;
            var portrait = layout == ScreenLayout.Portrait;
            var nodes = screen.Rail.ToList();
            var choosing = screen.SelectableSystems.Count > 0 || screen.CanSelectUnassigned;
            var slots = screen.RailSlots(layout);
            var width = tableArea.rect.width;
            var height = tableArea.rect.height;

            var map = Ui.Rect("Orbit map", tableArea);
            Ui.Stretch(map);
            _railMap = map;
            var geometry = new MapGeometry(width, height, portrait);
            DrawMapBackdrop(map, geometry);
            var places = screen.SystemPlaceSlots(layout);
            for (var i = 0; i < places.Count; i++)
            {
                var slot = places[i];
                var number = 4 - screen.EmptySystemPlaces + i;
                var place = ShowSystemPlace(map, geometry.CentreOf(slot), screen.ShowsNewSystemPlace ? (int?)null : number,
                    slot.Orbit == Orbit.Inner ? geometry.InnerScale : 0.65f);
                if (i == 0) _railFree = place;
            }

            var open = (RailNode)null;
            RectTransform openRect = null;
            for (var i = 0; i < slots.Count; i++)
            {
                var node = i < nodes.Count ? nodes[i] : null;
                var slot = slots[i];
                var centre = geometry.CentreOf(slot);
                var scale = slot.Orbit == Orbit.Inner ? geometry.InnerScale : 1f;
                var size = slot.Orbit == Orbit.Inner ? OrbitNodeSize.Full : OrbitNodeSize.Small;
                var rect = ShowNode(screen, map, node, size, scale, centre, slot.Orbit == Orbit.Inner || !portrait, choosing);
                if (node != null && !node.IsUnassigned && screen.WinningHint.Groups.Any(g => g.NodeIndex == i)) MarkWinningNode(rect, node, size);
                _railNodes.Add(rect);
                if (node != null && _openNode.HasValue && KeyOf(node) == _openNode.Value)
                {
                    open = node;
                    openRect = rect;
                }
            }

            if (open == null)
            {
                _openNode = null;
                return;
            }
            ShowPopover(screen, open, openRect);
        }

        /// <summary>What stands above the ring of the Planet that wins the game.</summary>
        public const string WinHintText = "1 Planet to win";

        /// <summary>The missing Planet's ring: its lowest opacity while pulsing, and how much it swells.</summary>
        private const float WinRingLowAlpha = 0.3f, WinRingGrow = 0.35f;

        /// <summary>The "1 Planet to win" label's lowest opacity while pulsing.</summary>
        private const float WinLabelLowAlpha = 0.55f;

        /// <summary>The label's width, height and font size on a full node and on a small one, and the gap between it and the node's top.</summary>
        private const float WinLabelFullWidth = 120f, WinLabelFullHeight = 18f, WinLabelSmallWidth = 78f, WinLabelSmallHeight = 12f, WinLabelSmallFont = 10f, WinLabelGap = 2f;

        /// <summary>
        /// The winning hint on a node: its missing Planet's ring pulses and "1 Planet to win" stands above it. Both hold
        /// still under Reduce Motion (<see cref="HintPulse"/>).
        /// </summary>
        private void MarkWinningNode(RectTransform node, RailNode group, OrbitNodeSize size)
        {
            var ring = OrbitNode.FirstMissingRing(node);
            if (ring != null)
            {
                ring.name = "Winning ring";
                ring.gameObject.AddComponent<HintPulse>().Configure(WinRingLowAlpha, WinRingGrow);
            }
            var full = size == OrbitNodeSize.Full;
            var width = full ? WinLabelFullWidth : WinLabelSmallWidth;
            var height = full ? WinLabelFullHeight : WinLabelSmallHeight;
            var nodeSize = OrbitNode.SizeOf(size);
            var at = OrbitNode.DotCentre(size, group.Size, group.Planets);
            var text = Ui.Text("Win hint", node, boldFont, full ? Tokens.Type.Caption : WinLabelSmallFont, Tokens.Colors.Accent, TextAlignmentOptions.Center, WinHintText);
            text.fontStyle = FontStyles.UpperCase;
            text.raycastTarget = false;
            Ui.Place(text.rectTransform, Mathf.Clamp(at.x - width / 2f, 0f, nodeSize.x - width), -height - WinLabelGap, width, height);
            text.gameObject.AddComponent<HintPulse>().Configure(WinLabelLowAlpha);
        }

        /// <summary>The ellipses and sizes of the orbit map for an area of this size.</summary>
        private readonly struct MapGeometry
        {
            public readonly float Width, Height, InnerX, InnerY, OuterX, OuterY, InnerScale;
            private readonly bool _portrait;

            public MapGeometry(float width, float height, bool portrait)
            {
                Width = width;
                Height = height;
                _portrait = portrait;
                var capacity = RailOrbits.InnerCapacity(portrait ? ScreenLayout.Portrait : ScreenLayout.Landscape);
                if ((portrait ? InnerAnglesPortrait : InnerAnglesLandscape).Length < capacity)
                    throw new InvalidOperationException($"The inner orbit holds {capacity} nodes but has fewer angles.");
                InnerX = width * (portrait ? InnerRadiusXPortrait : InnerRadiusXLandscape);
                InnerY = height * (portrait ? InnerRadiusYPortrait : InnerRadiusYLandscape);
                OuterX = Mathf.Min(width * (portrait ? OuterRadiusXSharePortrait : OuterRadiusXShare),
                    Mathf.Max(0f, width / 2f - OrbitNode.SizeOf(OrbitNodeSize.Small).x / 2f - OuterEdgeMargin));
                OuterY = Mathf.Max(InnerY + 1f, height / 2f - OrbitNode.SizeOf(OrbitNodeSize.Small).y / 2f - OuterEdgeMargin);
                InnerScale = portrait ? InnerNodeScalePortrait : InnerNodeScaleLandscape;
            }

            /// <summary>Where a slot's node is centred, relative to the middle of the map, in canvas units with y downwards.</summary>
            public Vector2 CentreOf(OrbitSlot slot)
            {
                float degrees;
                float rx, ry;
                if (slot.Orbit == Orbit.Inner)
                {
                    var angles = _portrait ? InnerAnglesPortrait : InnerAnglesLandscape;
                    degrees = angles[slot.Index];
                    rx = InnerX;
                    ry = InnerY;
                }
                else
                {
                    degrees = (_portrait ? OuterStartAnglePortrait : OuterStartAngle) + 360f * slot.Index / Mathf.Max(1, slot.OuterCount);
                    rx = OuterX;
                    ry = OuterY;
                }
                var radians = degrees * Mathf.Deg2Rad;
                return new Vector2(rx * Mathf.Cos(radians), -ry * Mathf.Sin(radians));
            }
        }

        /// <summary>The map's still life: a faint radial grid, the orbits, the asteroid belt and the pulsing core.</summary>
        private void DrawMapBackdrop(RectTransform map, MapGeometry g)
        {
            var back = Ui.Rect("Backdrop", map);
            Ui.Stretch(back);
            var gridColour = CardPalette.WithAlpha(Tokens.Colors.Accent, 0.07f);
            for (var s = 0; s < GridSpokes; s++)
            {
                var radians = s * 360f / GridSpokes * Mathf.Deg2Rad;
                var end = new Vector2(g.OuterX * Mathf.Cos(radians), g.OuterY * Mathf.Sin(radians));
                var spoke = Ui.Panel("Grid", back, gridColour);
                MapPlace(spoke.rectTransform, Vector2.zero, end.magnitude, 1.5f);
                spoke.rectTransform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(end.y, end.x) * Mathf.Rad2Deg);
                spoke.rectTransform.pivot = new Vector2(0f, 0.5f);
            }
            MapRing(back, "Orbit core", g.InnerX * 0.45f, g.InnerY * 0.45f, 0.14f);
            MapRing(back, "Orbit inner", g.InnerX, g.InnerY, 0.26f);
            MapRing(back, "Orbit outer", g.OuterX, g.OuterY, 0.16f);

            var rng = new System.Random(331);
            for (var a = 0; a < BeltAsteroids; a++)
            {
                var radians = (a + (float)rng.NextDouble() * 0.6f) * 360f / BeltAsteroids * Mathf.Deg2Rad;
                var share = BeltShare + ((float)rng.NextDouble() - 0.5f) * 0.08f;
                var size = 2f + (float)rng.NextDouble() * 3f;
                var rock = Ui.Panel("Asteroid", back, CardPalette.WithAlpha(Tokens.Colors.TextMuted, 0.35f), roundedSprite);
                MapPlace(rock.rectTransform, new Vector2(g.InnerX * share * Mathf.Cos(radians), -g.InnerY * share * Mathf.Sin(radians)), size, size);
            }

            var core = Ui.Rect("Core", map);
            MapPlace(core, Vector2.zero, CoreSize, CoreSize);
            var glow = Ui.Panel("Glow", core, CardPalette.WithAlpha(Tokens.Colors.Accent, 0.28f), Or(planetDotSprite, roundedSprite));
            MapPlace(glow.rectTransform, Vector2.zero, CoreSize * CoreGlowShare, CoreSize * CoreGlowShare);
            var body = Ui.Panel("Body", core, Tokens.Colors.Accent, Or(planetDotSprite, roundedSprite));
            MapPlace(body.rectTransform, Vector2.zero, CoreSize * 0.5f, CoreSize * 0.5f);
            var pulse = core.gameObject.AddComponent<OrbitCorePulse>();
            pulse.Configure(glow.rectTransform, CorePulseGrow, CorePulsePeriod);
            _railCore = core;
        }

        private void MapRing(RectTransform parent, string name, float radiusX, float radiusY, float alpha)
        {
            var ring = Ui.Panel(name, parent, CardPalette.WithAlpha(Tokens.Colors.Accent, alpha));
            ring.sprite = orbitRingSprite;
            ring.type = Image.Type.Simple;
            if (orbitRingSprite == null) ring.enabled = false;
            MapPlace(ring.rectTransform, Vector2.zero, radiusX * 2f, radiusY * 2f);
        }

        /// <summary>Centres <paramref name="rect"/> on a point of the map, <paramref name="offset"/> from its middle (y downwards).</summary>
        private static void MapPlace(RectTransform rect, Vector2 offset, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(width, height);
            rect.anchoredPosition = new Vector2(offset.x, -offset.y);
        }

        private RectTransform ShowSystemPlace(RectTransform map, Vector2 centre, int? number, float scale)
        {
            var root = Ui.Rect(number.HasValue ? $"System place {number}" : "New system place", map);
            MapPlace(root, centre, 120f, 142f);
            root.localScale = Vector3.one * scale;
            var ring = Ui.Rect("Dashed circle", root);
            MapPlace(ring, new Vector2(0f, -12f), 92f, 92f);
            var colour = CardPalette.WithAlpha(Tokens.Colors.Accent, 0.45f);
            for (var dash = 0; dash < 24; dash++)
            {
                var angle = dash * Mathf.PI * 2f / 24f;
                var part = Ui.Panel("Dash", ring, colour);
                MapPlace(part.rectTransform, new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * 46f, 7f, 2f);
                part.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 90f - angle * Mathf.Rad2Deg);
            }
            ring.gameObject.AddComponent<OrbitPlaceMotion>();
            if (number.HasValue)
            {
                for (var edge = 0; edge < 10; edge++)
                {
                    Vector2 Point(int index)
                    {
                        var angle = (index * 36f - 90f) * Mathf.Deg2Rad;
                        return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (index % 2 == 0 ? 20f : 9f);
                    }
                    var from = Point(edge);
                    var to = Point(edge + 1);
                    var line = Ui.Panel("Star outline", root, colour);
                    MapPlace(line.rectTransform, (from + to) / 2f + new Vector2(0f, -12f), Vector2.Distance(from, to), 2f);
                    line.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -Mathf.Atan2(to.y - from.y, to.x - from.x) * Mathf.Rad2Deg);
                }
                var label = Ui.Text("System place label", root, headingFont, Tokens.Type.Caption, Tokens.Colors.TextMuted,
                    TextAlignmentOptions.Center, $"SYSTEM {number}");
                Ui.Place(label.rectTransform, 0f, 112f, 120f, 30f);
            }
            else
            {
                var plus = Ui.Text("New system label", root, headingFont, Tokens.Type.Heading, Tokens.Colors.Accent, TextAlignmentOptions.Center, "+");
                MapPlace(plus.rectTransform, new Vector2(0f, -12f), 64f, 64f);
            }
            return root;
        }

        /// <summary>
        /// One node: the orbit with a dot per Planet the Star System needs, filled for each held, the count in its middle, a
        /// star when complete and a mark when it carries add-ons, the Star System's name in its colour and the Tax pill. A
        /// node of <c>null</c> is an empty Unassigned Rogue Planet node, offered while a Rogue Planet may be left unassigned.
        /// </summary>
        private RectTransform ShowNode(ScreenModel screen, RectTransform map, RailNode node, OrbitNodeSize size, float scale, Vector2 centre,
            bool showName, bool choosing)
        {
            var unassigned = node == null || node.IsUnassigned;
            var system = node?.System;
            var colour = unassigned ? Tokens.Colors.TextMuted : CardPalette.SystemColour(system.Value);
            var complete = node != null && node.IsComplete;
            var planets = node?.Planets ?? 0;
            var isOpen = node != null && _openNode.HasValue && KeyOf(node) == _openNode.Value;

            var label = unassigned ? null : system.ToString();
            if (!unassigned && node.Number != null) label += $" #{node.Number}";
            var data = unassigned
                ? OrbitNodeData.ForUnassigned(colour, planets)
                : OrbitNodeData.ForGroup(label, colour, node.Size, planets, complete, node.HasAddOns, Crystals.Format(node.Tax));
            var rect = OrbitNode.Build(map, NodeStyle, data, size, 0f, 0f, showName);
            var nodeSize = OrbitNode.SizeOf(size);
            MapPlace(rect, centre, nodeSize.x, nodeSize.y);
            rect.localScale = new Vector3(scale, scale, 1f);
            rect.name = unassigned ? "Node Unassigned" : $"Node {system}";
            var root = rect.GetComponent<Image>();
            root.raycastTarget = true;
            if (isOpen) root.color = CardPalette.WithAlpha(Tokens.Colors.SurfaceRaised, 0.55f);
            if (!unassigned)
            {
                var tax = OrbitNode.TaxLabel(rect);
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
        private void ShowPopover(ScreenModel screen, RailNode node, RectTransform nodeRect)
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
