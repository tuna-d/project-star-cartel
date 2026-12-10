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
    /// The Shields Window drawn on the table itself: the rest of the screen dims, the Planets the action would take glow red where
    /// they lie and the Planet it would give glows teal, arrows show which way each would go, the played card shows beside the
    /// Comm Pod of the other player, and a decision bar above the hand asks the question. Decides nothing: the screen's
    /// <see cref="ShieldPrompt"/> says what is marked and what the bar reads.
    /// </summary>
    public sealed partial class ScreenRenderer
    {
        /// <summary>The red of a Planet the action would take, and the teal (the accent) of the one it would give.</summary>
        private static readonly Color ShieldsTakeColour = CardPalette.Hex("#FF4D6D");

        private static Color ShieldsGiveColour => Tokens.Colors.Accent;

        /// <summary>How dark the rest of the screen goes under a Shields Window.</summary>
        private const float ShieldsDimAlpha = 0.7f;

        private const float ShieldsMarkWidth = 6f;
        private const float ShieldsArrowSpacing = 26f;
        private const float ShieldsArrowDot = 8f;
        private const float ShieldsArrowHead = 20f;
        private const float ShieldsBarMaxWidth = 1240f;
        private const float ShieldsBarPadNarrow = 14f;
        private const float ShieldsBarPadWide = 12f;
        private const float ShieldsAvatarSize = 56f;
        private const float ShieldsRingSize = 56f;
        private const float ShieldsPlayedGap = 12f;

        /// <summary>The cards the Shields Window marks as drawn now, with the colour each glows in; empty without one.</summary>
        private readonly Dictionary<int, Color> _shieldsMarks = new Dictionary<int, Color>();

        /// <summary>The small cards of the Comm Pods as last drawn, by card id: where a Planet an opponent would give or lose lies.</summary>
        private readonly Dictionary<int, CardView> _podCards = new Dictionary<int, CardView>();

        /// <summary>Whether <paramref name="screen"/> asks its viewer in a Shields Window drawn on the table.</summary>
        private static bool ShowsShieldsWindow(ScreenModel screen) =>
            screen.Panel == DecisionPanel.Shields && screen.CanAcceptAction && screen.ShieldPrompt != null;

        /// <summary>Notes which cards the Shields Window marks and in which colour, before the table is drawn.</summary>
        private void RememberShieldsMarks(ScreenModel screen)
        {
            _shieldsMarks.Clear();
            if (!ShowsShieldsWindow(screen)) return;
            var prompt = screen.ShieldPrompt;
            foreach (var id in prompt.TakenPlanets) _shieldsMarks[id] = ShieldsTakeColour;
            if (prompt.GivenPlanet is int given) _shieldsMarks[given] = ShieldsGiveColour;
        }

        /// <summary>Makes <paramref name="view"/> of card <paramref name="id"/> glow if the Shields Window marks it; true when it did.</summary>
        private bool MarkForShields(CardView view, int id, float width)
        {
            if (!_shieldsMarks.TryGetValue(id, out var colour)) return false;
            Highlight(view.gameObject, width, colour);
            return true;
        }

        /// <summary>
        /// The Shields Window, over everything the table shows: its dim with the Planets' places left bright, the arrows, the
        /// played card and the decision bar. No button has the focus when it opens, so a key never answers it: only a click, a tap
        /// or a deliberate move of the focus and a confirm does.
        /// </summary>
        private void ShowShieldsWindow(ScreenModel screen)
        {
            var prompt = screen.ShieldPrompt;
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            var root = Ui.Stretch(Ui.Rect("Shields Window", overlayArea));

            var counterpartPod = _commPods.TryGetValue(prompt.Counterpart, out var pod) && pod != null ? pod : null;
            ShowShieldsDim(root, counterpartPod);
            ShowShieldsArrows(screen, root, counterpartPod);
            if (counterpartPod != null) ShowPlayedCard(prompt, root, counterpartPod);
            ShowDecisionBar(screen, root);
        }

        /// <summary>
        /// Dims everything above the hand but the viewer's Holo Floor and the Comm Pod of the other player, which stay as bright as
        /// ever; the dim takes no clicks.
        /// </summary>
        private void ShowShieldsDim(RectTransform root, RectTransform counterpartPod)
        {
            var area = overlayArea.rect;
            var hand = Ui.BoundsIn(overlayArea, handArea);
            var pieces = new List<Rect> { Rect.MinMaxRect(area.xMin, Mathf.Clamp(hand.yMax, area.yMin, area.yMax), area.xMax, area.yMax) };
            foreach (var hole in new[] { tableArea, counterpartPod }.Where(h => h != null))
                pieces = Subtract(pieces, Ui.BoundsIn(overlayArea, hole));
            foreach (var piece in pieces.Where(p => p.width > 0.5f && p.height > 0.5f))
            {
                var dim = Ui.Panel("Shields dim", root, CardPalette.WithAlpha(Tokens.Colors.Background, ShieldsDimAlpha));
                dim.raycastTarget = false;
                Ui.Place(dim.rectTransform, piece.xMin - area.xMin, area.yMax - piece.yMax, piece.width, piece.height);
            }
        }

        /// <summary>The rectangles of <paramref name="pieces"/> that lie outside <paramref name="hole"/>.</summary>
        private static List<Rect> Subtract(List<Rect> pieces, Rect hole)
        {
            var result = new List<Rect>();
            foreach (var piece in pieces)
            {
                if (!piece.Overlaps(hole))
                {
                    result.Add(piece);
                    continue;
                }
                var left = Mathf.Clamp(hole.xMin, piece.xMin, piece.xMax);
                var right = Mathf.Clamp(hole.xMax, piece.xMin, piece.xMax);
                var bottom = Mathf.Clamp(hole.yMin, piece.yMin, piece.yMax);
                var top = Mathf.Clamp(hole.yMax, piece.yMin, piece.yMax);
                result.Add(Rect.MinMaxRect(piece.xMin, piece.yMin, left, piece.yMax));
                result.Add(Rect.MinMaxRect(right, piece.yMin, piece.xMax, piece.yMax));
                result.Add(Rect.MinMaxRect(left, top, right, piece.yMax));
                result.Add(Rect.MinMaxRect(left, piece.yMin, right, bottom));
            }
            return result;
        }

        /// <summary>The rectangle of the card <paramref name="id"/> as drawn, on the viewer's Holo Floor or a Comm Pod; null when it is not on screen.</summary>
        private RectTransform DrawnCard(int id)
        {
            if (_cards.TryGetValue(id, out var floor) && floor != null && floor.gameObject.activeInHierarchy) return (RectTransform)floor.transform;
            if (_podCards.TryGetValue(id, out var small) && small != null && small.gameObject.activeInHierarchy) return (RectTransform)small.transform;
            return null;
        }

        /// <summary>The world-space box around <paramref name="ids"/>' drawn cards, or null when none is on screen.</summary>
        private Rect? BoxOfCards(IEnumerable<int> ids)
        {
            Rect? box = null;
            foreach (var id in ids)
            {
                var card = DrawnCard(id);
                if (card == null) continue;
                var local = Ui.BoundsIn(overlayArea, card);
                box = box == null ? local : Rect.MinMaxRect(Mathf.Min(box.Value.xMin, local.xMin), Mathf.Min(box.Value.yMin, local.yMin),
                    Mathf.Max(box.Value.xMax, local.xMax), Mathf.Max(box.Value.yMax, local.yMax));
            }
            return box;
        }

        /// <summary>
        /// Red dots and an arrowhead from the Planets the action takes to where they go, teal ones from the Planet it gives to where
        /// that goes, each with a word on it. Where a Planet goes to the viewer, it goes where the other Planet lies, or to the
        /// middle of their Holo Floor when the action gives none.
        /// </summary>
        private void ShowShieldsArrows(ScreenModel screen, RectTransform root, RectTransform counterpartPod)
        {
            var prompt = screen.ShieldPrompt;
            var viewerTarget = prompt.Counterpart != screen.Viewer && screen.ShieldPrompt.TakenPlanets.Count > 0
                && _cards.ContainsKey(prompt.TakenPlanets.First());
            var taken = BoxOfCards(prompt.TakenPlanets);
            var given = prompt.GivenPlanet is int id ? BoxOfCards(new[] { id }) : null;
            var pod = counterpartPod != null ? Ui.BoundsIn(overlayArea, counterpartPod) : (Rect?)null;
            var floor = Ui.BoundsIn(overlayArea, tableArea);
            var name = screen.NameOf(prompt.Counterpart).ToUpperInvariant();
            if (taken != null)
            {
                // The Planets leave their place for the other player's Comm Pod when the viewer holds them, and come to the viewer's floor otherwise.
                var to = viewerTarget ? (pod != null ? PodAnchor(pod.Value) : (Vector2?)null) : given?.center ?? floor.center;
                if (to != null) ShowArrow(root, taken.Value.center, to.Value, ShieldsTakeColour, viewerTarget ? 1f : -1f, viewerTarget ? $"{name} TAKES" : "YOU TAKE", 0.72f);
            }
            if (given != null)
            {
                var to = viewerTarget ? taken?.center ?? floor.center : (pod != null ? PodAnchor(pod.Value) : (Vector2?)null);
                if (to != null) ShowArrow(root, given.Value.center, to.Value, ShieldsGiveColour, viewerTarget ? 1f : -1f, viewerTarget ? "YOU GET" : $"{name} GETS", 0.4f);
            }
        }

        /// <summary>Where an arrow meets a Comm Pod: the middle of its lower half, where its small Holo Floor lies.</summary>
        private static Vector2 PodAnchor(Rect pod) => new Vector2(pod.center.x, pod.yMin + pod.height * 0.35f);

        /// <summary>
        /// A dotted curve from <paramref name="from"/> to <paramref name="to"/> (positions in the overlay's space), bowing
        /// <paramref name="bow"/> (+1 or -1) to one side, ending in an arrowhead, with <paramref name="word"/> on a pill <paramref name="wordAt"/> of the way along it.
        /// </summary>
        private void ShowArrow(RectTransform root, Vector2 from, Vector2 to, Color colour, float bow, string word, float wordAt)
        {
            var span = to - from;
            if (span.sqrMagnitude < 1f) return;
            var normal = new Vector2(-span.y, span.x).normalized * bow;
            var control = (from + to) / 2f + normal * Mathf.Min(span.magnitude * 0.25f, 140f);
            Vector2 At(float t) => (1 - t) * (1 - t) * from + 2 * (1 - t) * t * control + t * t * to;

            var length = 0f;
            var previous = from;
            for (var i = 1; i <= 24; i++)
            {
                var point = At(i / 24f);
                length += Vector2.Distance(previous, point);
                previous = point;
            }
            var dots = Mathf.Max(2, Mathf.FloorToInt((length - ShieldsArrowHead) / ShieldsArrowSpacing));
            var layer = Ui.Rect("Shields arrow", root);
            Ui.Stretch(layer);
            for (var d = 1; d <= dots; d++)
            {
                var dot = Ui.Panel("Dot", layer, colour, Surfaces.Disc);
                dot.raycastTarget = false;
                PlaceAt(dot.rectTransform, At(d / (float)(dots + 1) * 0.92f), ShieldsArrowDot);
            }
            // The arrowhead lies along the curve's last stretch: two bars slanted back from the tip.
            var tip = At(1f);
            var back = (At(0.96f) - tip).normalized;
            foreach (var side in new[] { -1f, 1f })
            {
                var bar = Ui.Panel("Head", layer, colour, roundedSprite);
                bar.raycastTarget = false;
                var direction = Quaternion.Euler(0f, 0f, 32f * side) * back;
                PlaceAt(bar.rectTransform, tip + (Vector2)direction * ShieldsArrowHead / 2f, 1f);
                bar.rectTransform.sizeDelta = new Vector2(ShieldsArrowHead, 5f);
                bar.rectTransform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);
            }

            var pill = Ui.Panel("Word", layer, Tokens.Colors.Background, roundedSprite);
            pill.pixelsPerUnitMultiplier = Tokens.Radius.Control;
            pill.raycastTarget = false;
            var text = Ui.Text("Label", pill.transform, headingFont, Tokens.Type.Interface(12f), colour, TextAlignmentOptions.Center, word);
            text.raycastTarget = false;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            var width = text.GetPreferredValues(word).x + 2f * Tokens.Space.S;
            var height = text.GetPreferredValues(word).y + 6f;
            PlaceAt(pill.rectTransform, At(wordAt), width, height);
            Ui.Stretch(text.rectTransform);
            var outline = Ui.Panel("Outline", pill.transform, colour, roundedSprite);
            outline.fillCenter = false;
            outline.raycastTarget = false;
            outline.pixelsPerUnitMultiplier = Tokens.Radius.Control;
            Ui.Stretch(outline.rectTransform);
        }

        /// <summary>Centres <paramref name="rect"/> on <paramref name="point"/> (overlay space), <paramref name="size"/> square or <paramref name="size"/> by <paramref name="height"/>.</summary>
        private void PlaceAt(RectTransform rect, Vector2 point, float size, float? height = null)
        {
            var area = overlayArea.rect;
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(size, height ?? size);
            rect.anchoredPosition = new Vector2(point.x - area.xMin, point.y - area.yMax);
        }

        /// <summary>The played card as a small card beside the Comm Pod of the other player, on its side with the most room.</summary>
        private void ShowPlayedCard(ShieldPrompt prompt, RectTransform root, RectTransform pod)
        {
            if (prompt.PlayedCard == null) return;
            var area = overlayArea.rect;
            var box = Ui.BoundsIn(overlayArea, pod);
            var ghost = CreateGhost(prompt.PlayedCard, root);
            ghost.name = "Played card";
            var height = Mathf.Clamp(box.height * 0.8f, 96f, 260f);
            var scale = height / CardHeight;
            var width = CardWidth * scale;
            var right = box.xMax + ShieldsPlayedGap + width <= area.xMax - 8f;
            var centreX = right ? box.xMax + ShieldsPlayedGap + width / 2f : box.xMin - ShieldsPlayedGap - width / 2f;
            ghost.localScale = new Vector3(scale, scale, 1f);
            ghost.localRotation = Quaternion.Euler(0f, 0f, right ? -5f : 5f);
            PlaceAt(ghost, new Vector2(centreX, box.yMax - height / 2f - 4f), CardWidth, CardHeight);
            Highlight(ghost.gameObject, 3f / scale, CardPalette.Action);
        }

        /// <summary>
        /// The decision bar above the hand: who the action is about, what it says, the ring with a Turn Timer, and Raise Shields
        /// and Let it through, with the reason under a Raise Shields that cannot be taken.
        /// </summary>
        private void ShowDecisionBar(ScreenModel screen, RectTransform root)
        {
            var prompt = screen.ShieldPrompt;
            var area = overlayArea.rect;
            var timed = screen.ShieldsWindowTimeLimit != null;
            var wide = area.width >= area.height;
            var pad = wide ? ShieldsBarPadWide : ShieldsBarPadNarrow;
            var width = Mathf.Min(wide ? ShieldsBarMaxWidth : area.width - 16f, area.width - 16f);
            var bar = Ui.Rect("Decision bar", root);
            ModalGlass.Add(bar, CardPalette.Action);

            var colour = CommPodColour(prompt.Counterpart);
            var avatar = PlayerAvatar.Create("Avatar", bar, headingFont, colour, PlayerAvatar.InitialOf(screen.NameOf(prompt.Counterpart)), ShieldsAvatarSize);

            var raise = RaiseShieldsButton(screen.CanRaiseShields);
            var letThrough = Plain(prompt.ActionIsCancelled ? "LET IT GO" : "LET IT THROUGH", () => ActionAccepted?.Invoke(), StandardButtonWidth);
            foreach (var button in new Button[] { raise, letThrough }) button.transform.SetParent(bar, false);
            var raiseWidth = ((RectTransform)raise.transform).sizeDelta.x;
            var letWidth = ((RectTransform)letThrough.transform).sizeDelta.x;
            var buttonHeight = ButtonHeight;
            var reason = screen.RaiseShieldsDisabledReason;
            var reasonRoom = reason != null ? RaiseShieldsReasonGap + RaiseShieldsReasonHeight : 0f;

            var ringRoom = timed ? ShieldsRingSize + Gap : 0f;
            var buttonsWidth = raiseWidth + Gap + letWidth;
            // The words take what the buttons leave on a wide screen, the whole width on a narrow one (the buttons go below).
            var textLeft = pad + ShieldsAvatarSize + Gap;
            var textWidth = wide ? width - textLeft - ringRoom - buttonsWidth - 2f * pad - Gap : width - textLeft - ringRoom - pad;

            var title = Ui.Text("Title", bar, boldFont, Tokens.Type.Caption, CardPalette.Action, TextAlignmentOptions.Left, prompt.BarTitle);
            title.textWrappingMode = TextWrappingModes.NoWrap;
            title.overflowMode = TextOverflowModes.Ellipsis;
            // The swap sign is drawn: the fonts have no glyph for it. A line with one stays on one row; any other wraps.
            var swapAt = prompt.BarText.IndexOf(SwapSign, System.StringComparison.Ordinal);
            var text = Ui.Text("Text", bar, bodyFont, wide ? Tokens.Type.Body : Tokens.Type.Caption, Tokens.Colors.Text, TextAlignmentOptions.Left, swapAt < 0 ? prompt.BarText : prompt.BarText.Substring(0, swapAt).TrimEnd());
            var after = swapAt < 0 ? null : Ui.Text("Text after", bar, bodyFont, wide ? Tokens.Type.Body : Tokens.Type.Caption, Tokens.Colors.Text, TextAlignmentOptions.Left, prompt.BarText.Substring(swapAt + SwapSign.Length).TrimStart());
            text.textWrappingMode = TextWrappingModes.Normal;
            var titleHeight = Mathf.Ceil(title.GetPreferredValues(prompt.BarTitle).y);
            var textHeight = swapAt < 0 ? Mathf.Ceil(text.GetPreferredValues(text.text, textWidth, float.PositiveInfinity).y) : Mathf.Ceil(text.GetPreferredValues(text.text).y);
            var swapWidth = swapAt < 0 ? 0f : textHeight * 2.2f;
            var wordsHeight = titleHeight + textHeight;
            var topRow = Mathf.Max(ShieldsAvatarSize, wordsHeight, timed ? ShieldsRingSize : 0f, wide ? buttonHeight + reasonRoom : 0f);

            float height;
            if (wide)
            {
                height = topRow + 2f * pad;
                var buttonsLeft = width - pad - buttonsWidth;
                Ui.Place((RectTransform)raise.transform, buttonsLeft, pad, raiseWidth, buttonHeight);
                Ui.Place((RectTransform)letThrough.transform, buttonsLeft + raiseWidth + Gap, pad, letWidth, buttonHeight);
                if (reason != null) ShowRaiseShieldsReason(screen, bar, buttonsLeft, pad + buttonHeight, raiseWidth);
                if (timed) PlaceRing(bar, buttonsLeft - Gap - ShieldsRingSize, pad + (topRow - ShieldsRingSize) / 2f);
            }
            else
            {
                var buttonWidth = (width - 2f * pad - Gap) / 2f;
                height = pad + topRow + Gap + buttonHeight + reasonRoom + pad;
                var buttonsTop = pad + topRow + Gap;
                Ui.Place((RectTransform)raise.transform, pad, buttonsTop, buttonWidth, buttonHeight);
                Ui.Place((RectTransform)letThrough.transform, pad + buttonWidth + Gap, buttonsTop, buttonWidth, buttonHeight);
                if (reason != null) ShowRaiseShieldsReason(screen, bar, pad, buttonsTop + buttonHeight, buttonWidth);
                if (timed) PlaceRing(bar, width - pad - ShieldsRingSize, pad + (topRow - ShieldsRingSize) / 2f);
            }
            Ui.Place(avatar.rectTransform, pad, pad + (topRow - ShieldsAvatarSize) / 2f, ShieldsAvatarSize, ShieldsAvatarSize);
            var wordsTop = pad + (topRow - wordsHeight) / 2f;
            Ui.Place(title.rectTransform, textLeft, wordsTop, textWidth, titleHeight);
            if (after == null) Ui.Place(text.rectTransform, textLeft, wordsTop + titleHeight, textWidth, textHeight);
            else
            {
                after.textWrappingMode = TextWrappingModes.NoWrap;
                var first = Mathf.Ceil(text.GetPreferredValues(text.text).x);
                text.textWrappingMode = TextWrappingModes.NoWrap;
                Ui.Place(text.rectTransform, textLeft, wordsTop + titleHeight, first, textHeight);
                ShowSwapSign(bar, textLeft + first + textHeight * 0.5f, wordsTop + titleHeight + textHeight * 0.2f, swapWidth - textHeight, textHeight * 0.6f);
                Ui.Place(after.rectTransform, textLeft + first + swapWidth, wordsTop + titleHeight, Mathf.Ceil(after.GetPreferredValues(after.text).x), textHeight);
            }

            var bottom = BarBottomNow;
            Ui.Place(bar, (area.width - width) / 2f, Mathf.Max(8f, area.height - bottom - height), width, height);
            ShowTimeLeft(screen);
        }

        private const string SwapSign = "⇄";

        /// <summary>Two arrows, one each way, in the box at (<paramref name="x"/>, <paramref name="y"/>) of <paramref name="parent"/>: the sign of a Planet Swap.</summary>
        private void ShowSwapSign(RectTransform parent, float x, float y, float width, float height)
        {
            var colour = ShieldsGiveColour;
            for (var row = 0; row < 2; row++)
            {
                var rightwards = row == 0;
                var rowY = y + (row == 0 ? height * 0.15f : height * 0.85f);
                var line = Ui.Panel("Swap line", parent, colour);
                line.raycastTarget = false;
                Ui.Place(line.rectTransform, x, rowY - 1.5f, width, 3f);
                foreach (var side in new[] { -1f, 1f })
                {
                    var head = Ui.Panel("Swap head", parent, colour);
                    head.raycastTarget = false;
                    var length = height * 0.45f;
                    var tipX = rightwards ? x + width : x;
                    var angle = (rightwards ? 180f : 0f) + 38f * side;
                    head.rectTransform.anchorMin = head.rectTransform.anchorMax = new Vector2(0f, 1f);
                    head.rectTransform.pivot = new Vector2(1f, 0.5f);
                    head.rectTransform.sizeDelta = new Vector2(length, 3f);
                    head.rectTransform.anchoredPosition = new Vector2(tipX, -rowY);
                    head.rectTransform.localRotation = Quaternion.Euler(0f, 0f, angle);
                }
            }
        }

        /// <summary>The ring with a Turn Timer, a faint track under the time left and the whole seconds in its middle.</summary>
        private void PlaceRing(RectTransform bar, float x, float y)
        {
            var track = Ui.Panel("Time track", bar, CardPalette.WithAlpha(Color.white, 0.12f), Surfaces.ThickRing);
            Ui.Place(track.rectTransform, x, y, ShieldsRingSize, ShieldsRingSize);
            track.raycastTarget = false;
            _shieldsWindowRing = Ui.Panel("Time ring", bar, CardPalette.Action, Surfaces.ThickRing);
            Ui.Place(_shieldsWindowRing.rectTransform, x, y, ShieldsRingSize, ShieldsRingSize);
            _shieldsWindowRing.type = Image.Type.Filled;
            _shieldsWindowRing.fillMethod = Image.FillMethod.Radial360;
            _shieldsWindowRing.fillOrigin = (int)Image.Origin360.Top;
            _shieldsWindowRing.fillClockwise = false;
            _shieldsWindowRing.raycastTarget = false;
            _shieldsWindowSeconds = Ui.Text("Seconds", bar, headingFont, Tokens.Type.Interface(24f), CardPalette.Action, TextAlignmentOptions.Center, "");
            Ui.Place(_shieldsWindowSeconds.rectTransform, x, y, ShieldsRingSize, ShieldsRingSize);
            _shieldsWindowSeconds.raycastTarget = false;
        }

        private const float RaiseShieldsReasonGap = 4f;
        private static float RaiseShieldsReasonHeight => Tokens.Type.Scaled(24f);

        private void ShowRaiseShieldsReason(ScreenModel screen, RectTransform parent, float left, float buttonBottom, float width)
        {
            var reason = screen.RaiseShieldsDisabledReason;
            if (reason == null) return;
            var note = Ui.Text(reason, parent, bodyFont, Tokens.Type.Caption, Tokens.Colors.TextMuted, TextAlignmentOptions.Center, reason);
            Ui.Place(note.rectTransform, left, buttonBottom + RaiseShieldsReasonGap, width, RaiseShieldsReasonHeight);
        }

        private HoloButton RaiseShieldsButton(bool enabled) =>
            enabled
                ? Tinted("RAISE SHIELDS", CardPalette.Shield, () => ShieldsRaised?.Invoke(), RaiseShieldsButtonWidth)
                : Outlined("RAISE SHIELDS", Tokens.Colors.TextMuted, () => ShieldsRaised?.Invoke(), RaiseShieldsButtonWidth, false);
    }
}
