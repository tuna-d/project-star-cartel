using System;
using System.Collections.Generic;
using StarCartel.Interaction;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StarCartel.Presentation
{
    /// <summary>
    /// The Drop Zones lit while a card is held: a highlight over each zone's area with a label that shows while the card
    /// is over it, and finding which offered zone a screen point is over. Draws only; what a drop means is the session's.
    /// A new kind of Drop Zone becomes visible and hittable by giving it an area in the function passed to the constructor.
    /// A zone that has a landing ghost (<see cref="LandingGhost"/>) is lit by that alone: its highlight stays clear, with no
    /// outline, and only carries the label.
    /// </summary>
    internal sealed class DropLights
    {
        /// <summary>The least width and height of a Drop Zone's hit area, in canvas pixels: about a fingertip at the reference resolution.</summary>
        public const float MinHitSize = 88f;

        private const float HighlightOutline = 3f;
        private const float LabelWidth = 400f;
        private const float LabelHeight = 54f;
        private const float LabelTop = Tokens.Space.S;
        private const float LabelInset = Tokens.Space.S;

        private static readonly Color Rest = CardPalette.WithAlpha(Tokens.Colors.Accent, 0.12f);
        private static readonly Color Over = CardPalette.WithAlpha(Tokens.Colors.Accent, 0.32f);

        private readonly Func<DropZone, RectTransform> _areaOf;
        private readonly Sprite _rounded;
        private readonly TMP_FontAsset _font;
        private readonly Action<GameObject, float, Color> _outline;
        private readonly Func<DropZone, Transform, RectTransform> _ghostOf;
        private readonly Dictionary<DropZone, Light> _lights = new Dictionary<DropZone, Light>();
        private Canvas _rootCanvas;

        /// <summary>Whether drop offers are being shown, including while a released card's drop is resolved.</summary>
        public bool IsActive { get; private set; }

        private readonly struct Light
        {
            public Image Highlight { get; }
            public GameObject Label { get; }

            /// <summary>Whether a landing ghost lights the zone, so its highlight never takes a colour.</summary>
            public bool HasGhost { get; }

            public Light(Image highlight, GameObject label, bool hasGhost)
            {
                Highlight = highlight;
                Label = label;
                HasGhost = hasGhost;
            }
        }

        /// <param name="areaOf">Where a zone is drawn, or null when it has no area yet (then it is neither lit nor hit).</param>
        /// <param name="outline">Gives a graphic an outline of the given width and colour.</param>
        /// <param name="ghostOf">Draws the landing ghost of a zone under the given parent and returns it, or null when the zone has none.</param>
        public DropLights(Func<DropZone, RectTransform> areaOf, Sprite rounded, TMP_FontAsset font, Action<GameObject, float, Color> outline,
            Func<DropZone, Transform, RectTransform> ghostOf = null)
        {
            _ghostOf = ghostOf;
            _areaOf = areaOf;
            _rounded = rounded;
            _font = font;
            _outline = outline;
        }

        /// <summary>
        /// Whether <paramref name="screenPoint"/> is over <paramref name="area"/>, which counts as at least
        /// <see cref="MinHitSize"/> wide and tall around its centre, so a narrow column is still easy to hit with a finger.
        /// Only the hit grows: the highlight is drawn on the area itself.
        /// </summary>
        public bool Contains(RectTransform area, Vector2 screenPoint)
        {
            var camera = CanvasCamera(area);
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(area, screenPoint, camera, out var local)) return false;
            // A group in a scrolling Holo Floor only takes a drop where its viewport shows it.
            var mask = area.GetComponentInParent<RectMask2D>();
            if (mask != null && !mask.IsRaycastLocationValid(screenPoint, camera)) return false;
            var rect = area.rect;
            var half = new Vector2(Mathf.Max(rect.width, MinHitSize), Mathf.Max(rect.height, MinHitSize)) / 2f;
            var offset = local - rect.center;
            return Mathf.Abs(offset.x) <= half.x && Mathf.Abs(offset.y) <= half.y;
        }

        /// <summary>The offer in <paramref name="offers"/> whose area holds <paramref name="screenPoint"/>, or null when none does.</summary>
        public DropOffer OfferAt(IReadOnlyList<DropOffer> offers, Vector2 screenPoint)
        {
            if (offers == null) return null;
            foreach (var offer in offers)
            {
                var area = _areaOf(offer.Zone);
                if (area != null && Contains(area, screenPoint)) return offer;
            }
            return null;
        }

        /// <summary>Lights every Drop Zone in <paramref name="offers"/> that has an area, over everything else drawn there, dimming nothing.</summary>
        public void LightUp(IReadOnlyList<DropOffer> offers)
        {
            Clear();
            if (offers == null) return;
            IsActive = true;
            foreach (var offer in offers)
            {
                var area = _areaOf(offer.Zone);
                if (area == null || _lights.ContainsKey(offer.Zone)) continue;
                var highlight = Ui.Panel("DropHighlight", area, Rest, _rounded);
                var ghost = _ghostOf?.Invoke(offer.Zone, highlight.transform);
                if (ghost != null)
                {
                    // The ghost is the light: nothing washes or outlines the area, which still carries the label and the hit.
                    highlight.color = Color.clear;
                    Ui.Stretch(highlight.rectTransform);
                }
                else
                {
                    // Inset by the outline's width so the glow ends exactly at the area's edge and never spills over its neighbours.
                    Ui.Stretch(highlight.rectTransform, HighlightOutline, HighlightOutline, HighlightOutline, HighlightOutline);
                    _outline(highlight.gameObject, HighlightOutline, Tokens.Colors.Accent);
                }

                var chip = Ui.Panel("DropLabel", highlight.transform, Tokens.Colors.Accent, _rounded);
                chip.pixelsPerUnitMultiplier = Tokens.Radius.Control;
                Ui.Place(chip.rectTransform, (area.rect.width - LabelWidth) / 2f, area.rect.height + LabelTop, LabelWidth, LabelHeight);
                // A held card has its own sorting canvas; the instruction must be above that too.
                var canvas = chip.gameObject.AddComponent<Canvas>();
                canvas.overrideSorting = true;
                canvas.sortingOrder = 110;
                var text = Ui.Text("Label", chip.transform, _font, Tokens.Type.Interface(28f), Tokens.Colors.Background,
                    TextAlignmentOptions.Center, offer.Label);
                Ui.Stretch(text.rectTransform, LabelInset, 0f, LabelInset, 0f);
                chip.gameObject.SetActive(false);
                _lights[offer.Zone] = new Light(highlight, chip.gameObject, ghost != null);
            }
        }

        /// <summary>Shows the label of <paramref name="offer"/>'s Drop Zone, and no other; null shows none.</summary>
        public void ShowLabel(DropOffer offer, RectTransform held = null)
        {
            foreach (var light in _lights)
            {
                if (light.Value.Label == null) continue;
                var over = offer != null && light.Key.Equals(offer.Zone);
                light.Value.Label.SetActive(over);
                if (!light.Value.HasGhost) light.Value.Highlight.color = over ? Over : Rest;
                if (over) PlaceLabel(light.Value, held);
            }
        }

        /// <summary>
        /// Places the label under the zone and the held card, kept inside the canvas sideways; where there is no room below
        /// (a zone near the bottom edge), above them instead. Distances are measured down from the zone's top.
        /// </summary>
        private void PlaceLabel(Light light, RectTransform held)
        {
            var area = light.Highlight.rectTransform;
            var below = area.rect.height + LabelTop;
            var above = -LabelTop - LabelHeight;
            if (held != null)
            {
                held.GetWorldCorners(_corners);
                foreach (var corner in _corners)
                {
                    var down = area.rect.yMax - area.InverseTransformPoint(corner).y;
                    below = Mathf.Max(below, down + LabelTop);
                    above = Mathf.Min(above, down - LabelTop - LabelHeight);
                }
            }
            var canvas = RootCanvas(area);
            if (canvas == null) return;
            ((RectTransform)canvas.transform).GetWorldCorners(_corners);
            var left = area.InverseTransformPoint(_corners[0]).x - area.rect.xMin + LabelInset;
            var right = area.InverseTransformPoint(_corners[2]).x - area.rect.xMin - LabelInset;
            var canvasTop = area.rect.yMax - area.InverseTransformPoint(_corners[1]).y + LabelInset;
            var canvasBottom = area.rect.yMax - area.InverseTransformPoint(_corners[0]).y - LabelInset;
            var x = Mathf.Clamp((area.rect.width - LabelWidth) / 2f, left, Mathf.Max(left, right - LabelWidth));
            var y = below + LabelHeight <= canvasBottom ? below : Mathf.Max(above, canvasTop);
            Ui.Place((RectTransform)light.Label.transform, x, y, LabelWidth, LabelHeight);
        }

        private readonly Vector3[] _corners = new Vector3[4];

        public void Clear()
        {
            foreach (var light in _lights.Values)
                if (light.Highlight != null) UnityEngine.Object.Destroy(light.Highlight.gameObject);
            _lights.Clear();
            IsActive = false;
        }

        /// <summary>The camera the canvas draws with, null for an overlay canvas; the root canvas is looked up once.</summary>
        private Camera CanvasCamera(RectTransform area)
        {
            var root = RootCanvas(area);
            return root == null || root.renderMode == RenderMode.ScreenSpaceOverlay ? null : root.worldCamera;
        }

        /// <summary>The root canvas <paramref name="area"/> is drawn on, looked up once; null when it is on none.</summary>
        private Canvas RootCanvas(RectTransform area)
        {
            if (_rootCanvas == null)
            {
                var canvas = area.GetComponentInParent<Canvas>();
                _rootCanvas = canvas == null ? null : canvas.rootCanvas;
            }
            return _rootCanvas;
        }
    }
}
