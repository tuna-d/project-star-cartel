using System;
using System.Collections.Generic;
using System.Linq;
using PrimeTween;
using StarCartel.GameCore;
using StarCartel.Interaction;
using UnityEngine;
using UnityEngine.UI;

namespace StarCartel.Presentation
{
    /// <summary>
    /// The switch between the Holo Floor and the Table laid out under the Payment Ledger never pops. Opening: the Ledger
    /// glides down while the hand sinks and the Holo Floor's labels fade; the glass tray fades in; the Vault pulses and its
    /// Crystals fly out first, then each Planet flies from its Holo Floor spot to its place, left to right, a short stagger
    /// apart, settling with a slight overshoot; each "CAN'T PAY" pill pops in as its card lands; the headers fade in last. Closing
    /// plays it back faster, the cards first. With Reduce Motion the two layouts only crossfade.
    /// <para>
    /// The screen is drawn anew every time, so the motion plays over the layout already drawn: each flying card is a copy
    /// (a ghost) in a layer of its own while the real card waits at its place, too small to be hit, until its copy lands.
    /// What lay on the other side of the switch is kept as a copy of the old Holo Floor.
    /// </para>
    /// </summary>
    public sealed partial class ScreenRenderer
    {
        private const float OpenCardsStart = 0.22f, OpenCardStagger = 0.055f, OpenFlight = 0.62f;
        private const float OpenLedger = 0.48f, OpenHand = 0.42f, OpenFloorFade = 0.22f, OpenTray = 0.42f, OpenTrayStart = 0.15f;
        private const float OpenVaultPulseStart = 0.18f, VaultPulse = 0.5f, VaultPulseGrow = 0.12f;
        private const float OpenHeadersGap = 0.3f, HeaderFade = 0.3f;
        private const float BadgePop = 0.26f, BadgePopShare = 0.8f, BadgeOvershoot = 1.25f;
        private const float CloseBadges = 0.26f, CloseCardsStart = 0.1f, CloseCardStagger = 0.027f, CloseFlight = 0.52f;
        private const float CloseHandStart = 0.38f, CloseVaultPulseStart = 0.3f, CloseFloorLabelsStart = 0.55f, CloseGhostFadeStart = 0.1f;
        private const float CloseGhostFade = 0.45f, Crossfade = 0.2f;

        /// <summary>A card flying out of the Vault starts this small, against its size on the Table.</summary>
        private const float VaultFlightScale = 0.3f;

        private enum PaymentMotionKind { Opening, Closing }

        /// <summary>What the screen looked like before the switch: where each card of the Holo Floor lay, and a copy of the floor.</summary>
        private sealed class PaymentMotionPlan
        {
            public PaymentMotionKind Kind;
            public readonly Dictionary<int, (Vector3 Centre, Vector3 Scale)> Origins = new Dictionary<int, (Vector3, Vector3)>();
            public RectTransform OldFloor;

            /// <summary>Under Reduce Motion, while the viewer starts to pay: a copy of the hand where it lay, which fades out as it would otherwise snap away.</summary>
            public RectTransform OldHand;
        }

        private RectTransform _motionLayer;
        private readonly List<Tween> _motionTweens = new List<Tween>();
        private readonly List<Action> _motionSettle = new List<Action>();
        private float _motionEnd;
        private int _cardsInFlight;
        private bool _motionPlaying;

        /// <summary>Whether the Table is moving into or out of its layout under the Ledger now.</summary>
        public bool PaymentMotionPlaying => _motionPlaying;

        /// <summary>How many cards are in the air between the Holo Floor (or the Vault) and their places on the Table.</summary>
        public int PaymentCardsInFlight => _cardsInFlight;

        /// <summary>The layer the flying cards and the copy of the old floor lie on: over the Holo Floor, under the Ledger, the Vault and the hand.</summary>
        private RectTransform MotionLayer()
        {
            var parent = (RectTransform)tableArea.parent;
            if (_motionLayer == null) _motionLayer = Ui.Stretch(Ui.Rect("Payment motion", parent));
            _motionLayer.SetAsLastSibling();
            _motionLayer.SetSiblingIndex(tableArea.GetSiblingIndex() + 1);
            if (_ledgerLayer != null && _ledgerLayer.GetSiblingIndex() < _motionLayer.GetSiblingIndex())
                _ledgerLayer.SetSiblingIndex(_motionLayer.GetSiblingIndex());
            return _motionLayer;
        }

        /// <summary>Ends the motion at once: every tween stops and everything it moved is where the layout drawn puts it.</summary>
        private void StopPaymentMotion()
        {
            foreach (var tween in _motionTweens) tween.Stop();
            _motionTweens.Clear();
            var settle = _motionSettle.ToArray();
            _motionSettle.Clear();
            foreach (var action in settle) action();
            if (_motionLayer != null) Ui.Clear(_motionLayer);
            _cardsInFlight = 0;
            _motionPlaying = false;
            _motionEnd = 0f;
        }

        /// <summary>
        /// Before the screen is drawn: whether the viewer starts or stops paying with the same player at the screen, and so
        /// the layout switches; if so, where each card of the old Holo Floor lies and a copy of that floor.
        /// </summary>
        private PaymentMotionPlan PlanPaymentMotion(ScreenModel next)
        {
            var previous = _screen;
            if (previous == null || previous.View == null || next.View == null || previous.ShowsHandoffScreen || next.ShowsHandoffScreen
                || previous.Viewer != next.Viewer || previous.ViewerPays == next.ViewerPays || _floor == null) return null;
            var plan = new PaymentMotionPlan { Kind = next.ViewerPays ? PaymentMotionKind.Opening : PaymentMotionKind.Closing };
            foreach (var (id, view) in _cards)
            {
                if (view == null || !view.transform.IsChildOf(_floor)) continue;
                var rect = (RectTransform)view.transform;
                if (!InPaymentViewport(rect)) continue;
                plan.Origins[id] = (rect.TransformPoint(rect.rect.center), rect.lossyScale);
            }
            var layer = MotionLayer();
            var copy = GhostOf(_floor, layer, "Floor ghost");
            // The hand leaves by sinking, which Reduce Motion replaces with a fade of a copy left where it lay.
            if (ReduceMotion && next.ViewerPays) plan.OldHand = GhostOf(handArea, layer, "Hand ghost");
            // The cards fly on their own (a crossfade has them stay in the copy).
            if (!ReduceMotion)
                foreach (var card in copy.GetComponentsInChildren<CardView>(true))
                {
                    card.gameObject.SetActive(false);
                    Destroy(card.gameObject);
                }
            plan.OldFloor = copy;
            return plan;
        }

        /// <summary>A copy of <paramref name="source"/> in <paramref name="layer"/>, lying exactly where it does, that nothing can touch.</summary>
        private RectTransform GhostOf(RectTransform source, RectTransform layer, string name)
        {
            var copy = (RectTransform)Instantiate(source.gameObject, layer, false).transform;
            copy.name = name;
            copy.anchorMin = copy.anchorMax = new Vector2(0.5f, 0.5f);
            copy.pivot = source.pivot;
            copy.sizeDelta = source.rect.size;
            copy.position = source.position;
            copy.rotation = source.rotation;
            var scale = source.lossyScale;
            var layerScale = layer.lossyScale;
            copy.localScale = new Vector3(scale.x / layerScale.x, scale.y / layerScale.y, 1f);
            var group = GroupOf(copy);
            group.alpha = 1f;
            group.blocksRaycasts = false;
            group.interactable = false;
            return copy;
        }

        /// <summary>After the screen is drawn in its new layout: plays the switch from the old one.</summary>
        private void PlayPaymentMotion(ScreenModel screen, PaymentMotionPlan plan)
        {
            if (plan == null) return;
            if (plan.OldFloor == null || _floor == null)
            {
                StopPaymentMotion();
                return;
            }
            MotionLayer();
            _motionPlaying = true;
            _motionEnd = 0f;
            if (ReduceMotion) PlayCrossfade(plan);
            else if (plan.Kind == PaymentMotionKind.Opening) PlayOpening(screen, plan);
            else PlayClosing(screen, plan);
            var clock = Tween.Custom(0f, 1f, Mathf.Max(_motionEnd, 0.05f), _ => { }, Ease.Linear, useUnscaledTime: true);
            clock.OnComplete(StopPaymentMotion);
            _motionTweens.Add(clock);
        }

        private void PlayCrossfade(PaymentMotionPlan plan)
        {
            Fade(GroupOf(plan.OldFloor), 1f, 0f, 0f, Crossfade);
            var group = GroupOf(_floor);
            Fade(group, 0f, 1f, 0f, Crossfade, restore: 1f);
            if (plan.Kind == PaymentMotionKind.Opening && Ledger != null)
                Fade(GroupOf(Ledger.Root), 0f, 1f, 0f, Crossfade, restore: 1f);
            // The hand does not snap either: it fades out where it lay, or back in where it returns.
            if (plan.OldHand != null) Fade(GroupOf(plan.OldHand), 1f, 0f, 0f, Crossfade);
            else if (plan.Kind == PaymentMotionKind.Closing) Fade(GroupOf(handArea), 0f, 1f, 0f, Crossfade, restore: -1f);
        }

        /// <summary>The Table's cards in the order they fly: the Vault's first, then each column's, left to right.</summary>
        private List<(Card Card, CardView View)> TableCards(ScreenModel screen)
        {
            var cards = new List<(Card, CardView)>();
            foreach (var card in screen.Vault.Concat(screen.Floor.SelectMany(c => c.Stack)))
                if (_cards.TryGetValue(card.InstanceId, out var view) && view != null && view.transform.IsChildOf(_floor)) cards.Add((card, view));
            return cards;
        }

        private void PlayOpening(ScreenModel screen, PaymentMotionPlan plan)
        {
            var vaultCentre = vaultArea.TransformPoint(vaultArea.rect.center);
            var vaultIds = new HashSet<int>(screen.Vault.Select(c => c.InstanceId));
            var cards = TableCards(screen);
            var count = cards.Count;

            // The Ledger glides down, the hand sinks, the old floor's labels fade, the tray fades in, the Vault pulses.
            var ledger = Ledger;
            if (ledger != null)
            {
                var root = ledger.Root;
                var group = GroupOf(root);
                var end = root.anchoredPosition;
                var above = -end.y + root.rect.height * Mathf.Abs(root.localScale.y) + 40f;
                Glide(root, end + new Vector2(0f, above), end, 0f, OpenLedger, Ease.OutCubic);
                if (group != null) Fade(group, 0f, 1f, 0f, OpenLedger * 0.6f, restore: 1f);
            }
            Glide(handArea, handArea.anchoredPosition + new Vector2(0f, HandTravel), handArea.anchoredPosition, 0f, OpenHand, Ease.InOutCubic);
            Fade(GroupOf(plan.OldFloor), 1f, 0f, 0f, OpenFloorFade);
            var trayRect = _floor.Find("Table tray");
            if (trayRect != null && trayRect.TryGetComponent<Image>(out var tray))
            {
                var alpha = tray.color.a;
                FadeImage(tray, alpha, OpenTrayStart, OpenTray);
            }
            Pulse(OpenVaultPulseStart);

            // The cards fly in order, each "CAN'T PAY" pill pops as its card lands, the headers fade in last.
            for (var i = 0; i < count; i++)
            {
                var (card, view) = cards[i];
                var delay = OpenCardsStart + i * OpenCardStagger;
                var landed = delay;
                if (plan.Origins.TryGetValue(card.InstanceId, out var origin) && InPaymentViewport((RectTransform)view.transform))
                {
                    Fly(card, view, origin.Centre, origin.Scale, delay, OpenFlight, Ease.OutBack, fadeIn: false);
                    landed = delay + OpenFlight * BadgePopShare;
                }
                else if (vaultIds.Contains(card.InstanceId))
                {
                    Fly(card, view, vaultCentre, view.transform.lossyScale * VaultFlightScale, delay, OpenFlight, Ease.OutBack, fadeIn: true);
                    landed = delay + OpenFlight * BadgePopShare;
                }
                PopCantPay(view, card.InstanceId, landed);
            }
            var headers = OpenCardsStart + count * OpenCardStagger + OpenHeadersGap;
            foreach (var header in Headers()) Fade(header, 0f, 1f, headers, HeaderFade, restore: 1f);
        }

        /// <summary>Cards clipped by the tray stay there. A flight copy would bypass the viewport mask.</summary>
        private bool InPaymentViewport(RectTransform card)
        {
            if (_paymentPlanetScroll == null || !card.IsChildOf(_paymentPlanetScroll.content)) return true;
            var viewport = _paymentPlanetScroll.viewport;
            var bounds = Ui.BoundsIn(viewport, card);
            return bounds.yMin >= viewport.rect.yMin && bounds.yMax <= viewport.rect.yMax;
        }

        private void PlayClosing(ScreenModel screen, PaymentMotionPlan plan)
        {
            var vaultCentre = vaultArea.TransformPoint(vaultArea.rect.center);
            var cards = TableCards(screen);
            var vaultIds = new HashSet<int>(screen.Vault.Select(c => c.InstanceId));

            // The old Table's pills shrink, then what is left of it fades; the hand rises, the floor's labels return.
            foreach (var badge in plan.OldFloor.GetComponentsInChildren<RectTransform>(true)
                .Where(r => r.name.StartsWith("Cant pay ")).ToList())
                Scale(badge, badge.localScale, Vector3.zero, 0f, CloseBadges);
            Fade(GroupOf(plan.OldFloor), 1f, 0f, CloseGhostFadeStart, CloseGhostFade);
            Glide(handArea, handArea.anchoredPosition - new Vector2(0f, HandTravel), handArea.anchoredPosition, CloseHandStart, OpenHand, Ease.InOutCubic);
            foreach (var header in Headers()) Fade(header, 0f, 1f, CloseFloorLabelsStart, HeaderFade, restore: -1f);
            Pulse(CloseVaultPulseStart);

            // The cards fly back last-first; Vault cards fly into the Vault and are gone.
            var flying = cards.Where(c => !vaultIds.Contains(c.Card.InstanceId)).ToList();
            for (var i = 0; i < flying.Count; i++)
            {
                var (card, view) = flying[i];
                if (!plan.Origins.TryGetValue(card.InstanceId, out var origin)) continue;
                var order = flying.Count - 1 - i;
                Fly(card, view, origin.Centre, origin.Scale, CloseCardsStart + order * CloseCardStagger, CloseFlight, Ease.OutCubic, fadeIn: false);
            }
            var into = 0;
            foreach (var card in screen.Vault)
                if (plan.Origins.TryGetValue(card.InstanceId, out var origin))
                    FlyInto(card, origin.Centre, origin.Scale, vaultCentre, CloseCardsStart + into++ * CloseCardStagger, CloseFlight);
        }

        /// <summary>
        /// What stands on the Table besides its cards and their "CAN'T PAY" pills: its title and each column's label, glow and reflection
        /// (the Vault column's too). They fade in last, and fade back in when the Holo Floor returns.
        /// </summary>
        private IEnumerable<CanvasGroup> Headers()
        {
            var parts = new List<RectTransform>();
            if (_floor.Find("Caption") is RectTransform caption) parts.Add(caption);
            var columns = _floorColumns.Where(c => c != null).ToList();
            if (_paymentVaultColumn != null) columns.Add(_paymentVaultColumn);
            foreach (var column in columns)
                foreach (Transform child in column)
                    if (child is RectTransform part && child.GetComponentInChildren<CardView>(true) == null
                        && !child.name.StartsWith("Cant pay ")) parts.Add(part);
            return parts.Select(GroupOf);
        }

        /// <summary>
        /// Flies <paramref name="card"/>'s copy from where it lay (<paramref name="fromCentre"/>, at <paramref name="fromScale"/> on
        /// screen) to the real card's place. The real card waits there at no size until the copy lands.
        /// </summary>
        private void Fly(Card card, CardView view, Vector3 fromCentre, Vector3 fromScale, float delay, float duration, Ease ease, bool fadeIn)
        {
            var rect = (RectTransform)view.transform;
            var toCentre = rect.TransformPoint(rect.rect.center);
            var rest = rect.localScale;
            var layer = MotionLayer();
            var ghost = NewFlightGhost(card, layer, fromCentre, fromScale, out var group, out var startScale);
            var endScale = Divide(rect.lossyScale, layer.lossyScale);
            var baseAlpha = rect.TryGetComponent<CanvasGroup>(out var dim) ? dim.alpha : 1f;
            group.alpha = fadeIn ? 0f : baseAlpha;
            rect.localScale = new Vector3(0f, 0f, 1f);
            _cardsInFlight++;
            var landed = false;
            void Land()
            {
                if (landed) return;
                landed = true;
                _cardsInFlight = Mathf.Max(0, _cardsInFlight - 1);
                if (ghost != null) Destroy(ghost.gameObject);
                if (rect != null) rect.localScale = rest;
            }
            Track(Tween.Custom(0f, 1f, duration, k =>
            {
                if (ghost == null) return;
                ghost.position = Vector3.LerpUnclamped(fromCentre, toCentre, k);
                ghost.localScale = Vector3.LerpUnclamped(startScale, endScale, k);
                if (fadeIn) group.alpha = baseAlpha * Mathf.Clamp01(k * 4f);
            }, ease, startDelay: delay, useUnscaledTime: true).OnComplete(Land), delay + duration);
            _motionSettle.Add(Land);
        }

        /// <summary>Flies a copy of a Vault card from the Table into the Vault icon, shrinking and fading as it goes in.</summary>
        private void FlyInto(Card card, Vector3 fromCentre, Vector3 fromScale, Vector3 toCentre, float delay, float duration)
        {
            var layer = MotionLayer();
            var ghost = NewFlightGhost(card, layer, fromCentre, fromScale, out var group, out var startScale);
            var endScale = startScale * VaultFlightScale;
            _cardsInFlight++;
            var landed = false;
            void Land()
            {
                if (landed) return;
                landed = true;
                _cardsInFlight = Mathf.Max(0, _cardsInFlight - 1);
                if (ghost != null) Destroy(ghost.gameObject);
            }
            Track(Tween.Custom(0f, 1f, duration, k =>
            {
                if (ghost == null) return;
                ghost.position = Vector3.Lerp(fromCentre, toCentre, k);
                ghost.localScale = Vector3.Lerp(startScale, endScale, k);
                group.alpha = 1f - Mathf.Clamp01((k - 0.5f) * 2f);
            }, Ease.OutCubic, startDelay: delay, useUnscaledTime: true).OnComplete(Land), delay + duration);
            _motionSettle.Add(Land);
        }

        private RectTransform NewFlightGhost(Card card, RectTransform layer, Vector3 centre, Vector3 screenScale, out CanvasGroup group,
            out Vector3 startScale)
        {
            var ghost = CreateGhost(card, layer);
            ghost.name = $"Payment flight {card}";
            ghost.GetComponent<CardView>().PlateOnTop = true;
            foreach (var graphic in ghost.GetComponentsInChildren<Graphic>()) graphic.raycastTarget = false;
            group = ghost.GetComponent<CanvasGroup>();
            startScale = Divide(screenScale, layer.lossyScale);
            ghost.position = centre;
            ghost.localScale = startScale;
            return ghost;
        }

        private static CanvasGroup GroupOf(Component part) => part.TryGetComponent<CanvasGroup>(out var group) ? group : part.gameObject.AddComponent<CanvasGroup>();

        private static Vector3 Divide(Vector3 a, Vector3 b) => new Vector3(a.x / Mathf.Max(b.x, 0.0001f), a.y / Mathf.Max(b.y, 0.0001f), 1f);

        /// <summary>The "CAN'T PAY" pill of the card with <paramref name="id"/>, if it has one, lies hidden until it pops in at <paramref name="at"/>.</summary>
        private void PopCantPay(CardView view, int id, float at)
        {
            var badge = view.transform.parent.Find($"Cant pay {id}") as RectTransform;
            if (badge == null) return;
            var rest = badge.localScale;
            badge.localScale = new Vector3(0f, 0f, 1f);
            Track(Tween.Custom(0f, 1f, BadgePop, k =>
            {
                if (badge == null) return;
                var size = k < 0.6f ? BadgeOvershoot * Mathf.Sin(k / 0.6f * Mathf.PI / 2f) : Mathf.Lerp(BadgeOvershoot, 1f, (k - 0.6f) / 0.4f);
                badge.localScale = new Vector3(rest.x * size, rest.y * size, 1f);
            }, Ease.Linear, startDelay: at, useUnscaledTime: true), at + BadgePop);
            _motionSettle.Add(() =>
            {
                if (badge != null) badge.localScale = rest;
            });
        }

        /// <summary>The Vault icon swells and settles once.</summary>
        private void Pulse(float at)
        {
            var rest = vaultArea.localScale;
            Track(Tween.Custom(0f, 1f, VaultPulse, k =>
            {
                if (vaultArea != null) vaultArea.localScale = rest * (1f + VaultPulseGrow * Mathf.Sin(k * Mathf.PI));
            }, Ease.Linear, startDelay: at, useUnscaledTime: true), at + VaultPulse);
            _motionSettle.Add(() =>
            {
                if (vaultArea != null) vaultArea.localScale = rest;
            });
        }

        /// <summary>Moves <paramref name="rect"/> from <paramref name="from"/> to its place <paramref name="to"/> (anchored positions).</summary>
        private void Glide(RectTransform rect, Vector2 from, Vector2 to, float at, float duration, Ease ease)
        {
            rect.anchoredPosition = from;
            Track(Tween.UIAnchoredPosition(rect, from, to, duration, ease, startDelay: at, useUnscaledTime: true), at + duration);
            _motionSettle.Add(() =>
            {
                if (rect != null) rect.anchoredPosition = to;
            });
        }

        private void Scale(RectTransform rect, Vector3 from, Vector3 to, float at, float duration)
        {
            Track(Tween.Scale(rect, from, to, duration, Ease.InCubic, startDelay: at, useUnscaledTime: true), at + duration);
            _motionSettle.Add(() =>
            {
                if (rect != null) rect.localScale = to;
            });
        }

        /// <summary>
        /// Fades <paramref name="group"/> from <paramref name="from"/> to <paramref name="to"/>; it ends at <paramref name="restore"/>
        /// (below zero: the alpha it had before).
        /// </summary>
        private void Fade(CanvasGroup group, float from, float to, float at, float duration, float restore = float.NaN)
        {
            if (group == null) return;
            var before = group.alpha;
            if (restore < 0f) restore = to = before;
            group.alpha = from;
            Track(Tween.Alpha(group, from, to, duration, Ease.OutCubic, startDelay: at, useUnscaledTime: true), at + duration);
            _motionSettle.Add(() =>
            {
                if (group != null) group.alpha = float.IsNaN(restore) ? to : restore;
            });
        }

        private void FadeImage(Image image, float alpha, float at, float duration)
        {
            image.color = CardPalette.WithAlpha(image.color, 0f);
            Track(Tween.Alpha(image, 0f, alpha, duration, Ease.OutCubic, startDelay: at, useUnscaledTime: true), at + duration);
            _motionSettle.Add(() =>
            {
                if (image != null) image.color = CardPalette.WithAlpha(image.color, alpha);
            });
        }

        private void Track(Tween tween, float end)
        {
            _motionTweens.Add(tween);
            _motionEnd = Mathf.Max(_motionEnd, end);
        }
    }
}
