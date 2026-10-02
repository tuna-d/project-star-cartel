using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using StarCartel.GameCore;
using StarCartel.Interaction;
using UnityEngine;

namespace StarCartel.Presentation
{
    /// <summary>
    /// Plays a <see cref="ScreenModel"/>'s events in order over the screen the <see cref="ScreenRenderer"/> has already
    /// drawn in their outcome: each event's line goes to the <see cref="NotificationStrip"/>, and cards arriving in the
    /// viewer's hand, Vault or Table stay hidden until a copy of them has flown there. Then it reports that it has
    /// finished. Decides nothing. Each event's animation is in <see cref="Animate"/>; the cards it brings into view are
    /// listed by <see cref="Arriving"/>, so they stay hidden until then.
    /// </summary>
    public sealed class EventPlayer : MonoBehaviour
    {
        /// <summary>How much faster <see cref="PlaybackSpeed.Fast"/> plays.</summary>
        private const float FastSpeed = 4f;

        /// <summary>The least time an event holds the screen, so its line can be read.</summary>
        private const float MinimumEventTime = 0.45f;

        /// <summary>The delay between cards leaving one after another, as in a deal.</summary>
        private const float Stagger = 0.08f;

        /// <summary>The scale of a card that has flown into an opponent's panel, the discard pile or a Planet's new place.</summary>
        private const float SmallScale = 0.3f;

        /// <summary>How much larger than its place a moved Planet starts, before shrinking into it.</summary>
        private const float PopScale = 1.4f;

        /// <summary>How much larger the turn text starts when a turn starts.</summary>
        private const float TurnPulseScale = 1.25f;

        private static readonly Card[] NoCards = new Card[0];

        [SerializeField] private ScreenRenderer screenRenderer;
        [SerializeField] private NotificationStrip strip;

        [Tooltip("Where the copies of flying cards are drawn: over the table, under the zoomed card.")]
        [SerializeField] private RectTransform flightLayer;

        private readonly PlaybackClock _clock = new PlaybackClock();
        private readonly Dictionary<int, CanvasGroup> _hidden = new Dictionary<int, CanvasGroup>();

        /// <summary>The received Wildcard Planets waiting for a Star System, which settle into it rather than fly from a hand.</summary>
        private readonly HashSet<int> _received = new HashSet<int>();
        private PlayerId _viewer;
        private IReadOnlyList<string> _names;
        private IReadOnlyList<GameEvent> _events;
        private int _next;
        private Coroutine _playing;
        private Action _finished;

        public bool IsPlaying => _finished != null;

        /// <summary>Plays <paramref name="screen"/>'s events, then calls <paramref name="finished"/>.</summary>
        /// <param name="speedUpKey">The key that speeds playback up, named in the strip while events play.</param>
        public void Play(ScreenModel screen, string speedUpKey, Action finished)
        {
            if (IsPlaying) throw new InvalidOperationException("Events are already playing.");
            _viewer = screen.Viewer;
            _names = screen.PlayerNames;
            _events = screen.EventsToPlay;
            _next = 0;
            _finished = finished;
            _clock.Skipping = false;
            SetSpeed(screen.Playback);
            if (!IsPlaying) return;

            strip.ShowHint(speedUpKey);
            foreach (var card in _events.OfType<PlacementRequired>().SelectMany(p => p.Cards)) _received.Add(card.InstanceId);
            foreach (var card in _events.SelectMany(Arriving)) Hide(card.InstanceId);
            _playing = StartCoroutine(PlayAll());
        }

        /// <summary>Plays the rest faster, or skips straight to the end.</summary>
        public void SetSpeed(PlaybackSpeed speed)
        {
            _clock.Speed = speed == PlaybackSpeed.Fast ? FastSpeed : 1f;
            if (speed == PlaybackSpeed.Skip && IsPlaying) Finish();
        }

        private IEnumerator PlayAll()
        {
            while (_next < _events.Count)
            {
                var gameEvent = _events[_next++];
                var line = Notifications.Describe(gameEvent, _names);
                if (line != null) strip.Show(line);
                yield return Tween.Together(Animate(gameEvent), Tween.Wait(MinimumEventTime, _clock));
            }
            _playing = null;
            Finish();
        }

        /// <summary>Ends playback at once: every card shows in its place, the latest line is the last event's.</summary>
        private void Finish()
        {
            if (_playing != null) StopCoroutine(_playing);
            _playing = null;
            _clock.Skipping = true;

            var last = _events.Skip(_next).Select(e => Notifications.Describe(e, _names)).LastOrDefault(l => l != null);
            if (last != null) strip.ShowNow(last);
            strip.ShowHint(null);
            foreach (var id in _hidden.Keys.ToList()) Reveal(id);
            Ui.Clear(flightLayer);
            screenRenderer.TurnText.localScale = Vector3.one;

            var finished = _finished;
            _finished = null;
            finished?.Invoke();
        }

        /// <summary>The animation of one event; events without one only hold the screen for their line.</summary>
        private IEnumerator Animate(GameEvent gameEvent)
        {
            switch (gameEvent)
            {
                case CardsDealt dealt:
                    return DrawInto(dealt.Player, dealt.Cards, dealt.Count);
                case CardsDrawn drawn:
                    return DrawInto(drawn.Player, drawn.Cards, drawn.Count);
                case CardPlayedToVault toVault:
                    return Fly(toVault.Card, screenRenderer.HandOf(toVault.Player), screenRenderer.VaultOf(toVault.Player));
                case ActionPlayed action:
                    return Fly(action.Card, screenRenderer.HandOf(action.Player), screenRenderer.Piles);
                case TaxLevied levy:
                    return Staggered(levy.DoubleTaxes.Prepend(levy.Levy),
                        card => Fly(card, screenRenderer.HandOf(levy.Player), screenRenderer.Piles));
                case ShieldsRaised shields:
                    return Fly(shields.Card, screenRenderer.HandOf(shields.Player), screenRenderer.Piles);
                case PaymentMade payment:
                    return Staggered(payment.Cards,
                        card => Fly(card, PaidFrom(payment.Payer, card), PaidTo(payment.Creditor, card)));
                case PlanetPlaced placed when _received.Remove(placed.Card.InstanceId):
                    // A received Planet already flew over when it was taken or paid; it only settles into its place.
                    return Pop(placed.Card, screenRenderer.TableOf(placed.Player));
                case PlanetPlaced placed:
                    return Fly(placed.Card, screenRenderer.HandOf(placed.Player), screenRenderer.TableOf(placed.Player));
                case PlanetMoved moved:
                    return Pop(moved.Card, screenRenderer.TableOf(moved.Player));
                case RoguePlanetsAssigned assigned:
                    return Staggered(assigned.Cards, card => Pop(card, screenRenderer.TableOf(assigned.Player)));
                case RoguePlanetsUnassigned unassigned:
                    return Staggered(unassigned.Cards, card => Pop(card, screenRenderer.TableOf(unassigned.Player)));
                case PlanetStolen stolen:
                    return Fly(stolen.Card, screenRenderer.TableOf(stolen.Victim), screenRenderer.TableOf(stolen.Player));
                case PlanetsSwapped swapped:
                    return Tween.Together(
                        Fly(swapped.Taken, screenRenderer.TableOf(swapped.Opponent), screenRenderer.TableOf(swapped.Player)),
                        Fly(swapped.Given, screenRenderer.TableOf(swapped.Player), screenRenderer.TableOf(swapped.Opponent)));
                case SystemInvaded invaded:
                    return Staggered(CardsOf(invaded.Group),
                        card => Fly(card, screenRenderer.TableOf(invaded.Victim), screenRenderer.TableOf(invaded.Player)));
                case AddOnPlaced addOn:
                    return Fly(addOn.Card, screenRenderer.HandOf(addOn.Player), screenRenderer.TableOf(addOn.Player));
                case AddOnsMovedToVault addOns:
                    return Staggered(addOns.Cards,
                        card => Fly(card, screenRenderer.TableOf(addOns.Player), screenRenderer.VaultOf(addOns.Player)));
                case CardsDiscarded discarded:
                    return Staggered(discarded.Cards,
                        card => Fly(card, screenRenderer.HandOf(discarded.Player), screenRenderer.Piles));
                case TurnStarted _:
                    return Tween.Scale(screenRenderer.TurnText, TurnPulseScale, 1f, Tween.MoveDuration, _clock);
                default:
                    return null;
            }
        }

        /// <summary>The flight of each of <paramref name="cards"/>, each setting off a little after the one before.</summary>
        private IEnumerator Staggered(IEnumerable<Card> cards, Func<Card, IEnumerator> flight) =>
            Tween.Together(cards.Select((card, i) => Tween.Sequence(Tween.Wait(i * Stagger, _clock), flight(card))));

        /// <summary>Where a card paid by <paramref name="payer"/> leaves from: their Table for a Planet, their Vault otherwise.</summary>
        private RectTransform PaidFrom(PlayerId payer, Card card) =>
            card.Definition.IsPlanet ? screenRenderer.TableOf(payer) : screenRenderer.VaultOf(payer);

        /// <summary>Where a card paid to <paramref name="creditor"/> lands: their Table for a Planet, their Vault otherwise (add-ons included).</summary>
        private RectTransform PaidTo(PlayerId creditor, Card card) =>
            card.Definition.IsPlanet ? screenRenderer.TableOf(creditor) : screenRenderer.VaultOf(creditor);

        /// <summary>Cards flying from the draw pile into <paramref name="player"/>'s hand; card backs when the viewer may not see them.</summary>
        private IEnumerator DrawInto(PlayerId player, IReadOnlyList<Card> cards, int count)
        {
            var from = screenRenderer.Piles;
            var to = screenRenderer.HandOf(player);
            return Tween.Together(Enumerable.Range(0, count).Select(i => Tween.Sequence(
                Tween.Wait(i * Stagger, _clock),
                cards != null ? Fly(cards[i], from, to) : FlyBack(from, to))));
        }

        /// <summary>
        /// A copy of <paramref name="card"/> flying from <paramref name="from"/> onto the card itself when it is drawn
        /// in <paramref name="to"/>, which then shows; otherwise into <paramref name="to"/>'s middle, shrinking away.
        /// </summary>
        private IEnumerator Fly(Card card, RectTransform from, RectTransform to)
        {
            var ghost = screenRenderer.CreateGhost(card, flightLayer);
            ghost.gameObject.SetActive(false);
            return Flight(ghost, from, Target(card, to), () => Reveal(card.InstanceId));
        }

        private IEnumerator FlyBack(RectTransform from, RectTransform to)
        {
            var back = screenRenderer.CreateCardBack(flightLayer);
            back.gameObject.SetActive(false);
            return Flight(back, from, Landing.Away(Centre(to)), null);
        }

        /// <summary>
        /// <paramref name="ghost"/> flying from the middle of <paramref name="from"/>, at full size when that is the
        /// viewer's hand, to <paramref name="to"/>; <paramref name="landed"/> runs as it lands.
        /// </summary>
        private IEnumerator Flight(RectTransform ghost, RectTransform from, Landing to, Action landed)
        {
            var start = Centre(from);
            var startScale = from == screenRenderer.HandOf(_viewer) ? 1f : SmallScale;
            ghost.gameObject.SetActive(true);
            ghost.position = start;
            var group = ghost.GetComponent<CanvasGroup>();
            yield return Tween.Together(
                Tween.Move(ghost, start, to.Position, Tween.MoveDuration, _clock),
                Tween.Scale(ghost, startScale, to.Scale, Tween.MoveDuration, _clock),
                to.Fades ? Tween.Fade(group, 1f, 0f, Tween.MoveDuration, _clock) : null);
            landed?.Invoke();
            Destroy(ghost.gameObject);
        }

        /// <summary>A card already in its place growing into view there.</summary>
        private IEnumerator Pop(Card card, RectTransform area)
        {
            var landing = Target(card, area);
            var ghost = screenRenderer.CreateGhost(card, flightLayer);
            ghost.position = landing.Position;
            var group = ghost.GetComponent<CanvasGroup>();
            yield return Tween.Together(
                Tween.Scale(ghost, landing.Scale * PopScale, landing.Scale, Tween.MoveDuration, _clock),
                Tween.Fade(group, 0f, 1f, Tween.MoveDuration, _clock));
            Reveal(card.InstanceId);
            Destroy(ghost.gameObject);
        }

        /// <summary>Where a card flying into <paramref name="area"/> lands: onto its drawn copy, or shrinking away into the area's middle.</summary>
        private Landing Target(Card card, RectTransform area)
        {
            var drawn = screenRenderer.FindCard(card.InstanceId);
            if (drawn == null || !drawn.transform.IsChildOf(area)) return Landing.Away(Centre(area));
            var rect = (RectTransform)drawn.transform;
            return new Landing(Centre(rect), rect.lossyScale.x / flightLayer.lossyScale.x, false);
        }

        /// <summary>The cards an event brings into view on the screen: they stay hidden until they arrive.</summary>
        private static IEnumerable<Card> Arriving(GameEvent gameEvent)
        {
            switch (gameEvent)
            {
                case CardsDealt dealt: return dealt.Cards ?? NoCards;
                case CardsDrawn drawn: return drawn.Cards ?? NoCards;
                case CardPlayedToVault toVault: return new[] { toVault.Card };
                case PlanetPlaced placed: return new[] { placed.Card };
                case PlanetMoved moved: return new[] { moved.Card };
                case RoguePlanetsAssigned assigned: return assigned.Cards;
                case RoguePlanetsUnassigned unassigned: return unassigned.Cards;
                case PaymentMade payment: return payment.Cards;
                case PlanetStolen stolen: return new[] { stolen.Card };
                case PlanetsSwapped swapped: return new[] { swapped.Taken, swapped.Given };
                case SystemInvaded invaded: return CardsOf(invaded.Group);
                case AddOnPlaced addOn: return new[] { addOn.Card };
                case AddOnsMovedToVault addOns: return addOns.Cards;
                default: return NoCards;
            }
        }

        /// <summary>A Planet Group's Planets, then its add-ons.</summary>
        private static IEnumerable<Card> CardsOf(PlanetGroup group) =>
            group.Cards.Concat(group.AddOns);

        private void Hide(int cardId)
        {
            var card = screenRenderer.FindCard(cardId);
            if (card == null || _hidden.ContainsKey(cardId)) return;
            if (!card.TryGetComponent<CanvasGroup>(out var group)) group = card.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            _hidden[cardId] = group;
        }

        private void Reveal(int cardId)
        {
            if (!_hidden.TryGetValue(cardId, out var group)) return;
            if (group != null) group.alpha = 1f;
            _hidden.Remove(cardId);
        }

        private static Vector3 Centre(RectTransform rect) => rect.TransformPoint(rect.rect.center);

        /// <summary>Where and at what scale a flying card ends, and whether it fades out as it gets there.</summary>
        private readonly struct Landing
        {
            public Vector3 Position { get; }
            public float Scale { get; }
            public bool Fades { get; }

            public Landing(Vector3 position, float scale, bool fades)
            {
                Position = position;
                Scale = scale;
                Fades = fades;
            }

            /// <summary>Shrinking away into <paramref name="position"/>, where no drawn card waits for it.</summary>
            public static Landing Away(Vector3 position) => new Landing(position, SmallScale, true);
        }
    }
}
