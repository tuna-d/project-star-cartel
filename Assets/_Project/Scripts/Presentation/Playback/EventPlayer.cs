using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using PrimeTween;
using StarCartel.GameCore;
using StarCartel.Interaction;
using UnityEngine;

namespace StarCartel.Presentation
{
    /// <summary>
    /// Plays a <see cref="ScreenModel"/>'s events in order over the screen the <see cref="ScreenRenderer"/> has already
    /// drawn in their outcome: each event's line joins the <see cref="MoveLogView"/> as it plays, and cards arriving in the
    /// viewer's hand, Vault or Table stay hidden until a copy of them has flown there. Then it reports that it has
    /// finished. Decides nothing. Each event's animation is in <see cref="Animate"/>; the cards it brings into view are
    /// listed by <see cref="Arriving"/>, so they stay hidden until then. A card an AI Player plays stays highlighted
    /// where it lands for a while that follows the AI speed, so their moves can be followed.
    /// </summary>
    public sealed class EventPlayer : MonoBehaviour
    {
        /// <summary>How much faster <see cref="PlaybackSpeed.Fast"/> plays.</summary>
        private const float FastSpeed = 4f;

        private const float MoveDuration = 0.3f;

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

        /// <summary>The share of the AI step delay a card an AI Player played stays highlighted where it lands.</summary>
        private const float AIPlayHoldShare = 0.5f;

        /// <summary>
        /// The scale a card an AI Player played stays at where no drawn card waits for it, as on the discard pile:
        /// large enough to read before it shrinks away.
        /// </summary>
        private const float HeldScale = 0.6f;

        private static readonly Card[] NoCards = new Card[0];

        [SerializeField] private ScreenRenderer screenRenderer;
        [SerializeField] private MoveLogView moveLog;

        [Tooltip("Where the copies of flying cards are drawn: over the table, under the zoomed card.")]
        [SerializeField] private RectTransform flightLayer;

        private float _speed = 1f;
        private Sequence _animation;
        private GameEffects _effects;
        private readonly Dictionary<int, CanvasGroup> _hidden = new Dictionary<int, CanvasGroup>();

        private PlayerId _viewer;
        private IReadOnlyList<string> _names;
        private ScreenModel _screen;
        private float _aiPlayHold;
        private IReadOnlyList<GameEvent> _events;
        private IReadOnlyList<IReadOnlyList<FeedbackCue>> _cues;
        private int _next;
        private Coroutine _playing;
        private Action _finished;

        public bool IsPlaying => _finished != null;

        private void OnDisable()
        {
            _animation.Stop();
            _effects?.Stop();
            if (_playing != null) StopCoroutine(_playing);
            _playing = null;
            _finished = null;
        }

        /// <summary>Plays <paramref name="screen"/>'s events, then calls <paramref name="finished"/>.</summary>
        /// <param name="speedUpKey">The key that speeds playback up, named in the Move Log's header while events play.</param>
        /// <param name="feedback">What the cues of the events depend on (see <see cref="Feedback"/>).</param>
        /// <param name="aiStepDelay">The seconds AI Players wait before each step, which a card they play stays highlighted for a share of.</param>
        public void Play(ScreenModel screen, string speedUpKey, float aiStepDelay, FeedbackContext feedback, Action finished)
        {
            if (IsPlaying) throw new InvalidOperationException("Events are already playing.");
            _viewer = screen.Viewer;
            _names = screen.PlayerNames;
            _screen = screen;
            _aiPlayHold = aiStepDelay * AIPlayHoldShare;
            _events = screen.EventsToPlay;
            _cues = Feedback.Plan(_events, screen.View, feedback);
            _next = 0;
            _finished = finished;
            _effects ??= new GameEffects(screenRenderer);
            _effects.Begin(_cues.SelectMany(c => c));
            SetSpeed(screen.Playback);
            if (!IsPlaying) return;

            moveLog.ShowHint(speedUpKey);
            foreach (var card in _events.SelectMany(Arriving)) Hide(card.InstanceId);
            _playing = StartCoroutine(PlayAll());
        }

        /// <summary>Plays the rest faster, or skips straight to the end.</summary>
        public void SetSpeed(PlaybackSpeed speed)
        {
            _speed = speed == PlaybackSpeed.Fast ? FastSpeed : 1f;
            if (_animation.isAlive) _animation.timeScale = _speed;
            _effects?.SetSpeed(_speed);
            if (speed == PlaybackSpeed.Skip && IsPlaying) Finish(true);
        }

        private IEnumerator PlayAll()
        {
            while (_next < _events.Count)
            {
                var gameEvent = _events[_next];
                Perform(_cues[_next++]);
                var line = Notifications.Describe(gameEvent, _names);
                if (line != null) moveLog.Add(line);
                _animation = Sequence.Create().ChainDelay(MinimumEventTime);
                var motion = Animate(gameEvent);
                if (motion.isAlive) _animation.Insert(0f, motion);
                _animation.timeScale = _speed;
                yield return _animation.ToYieldInstruction();
            }
            _playing = null;
            Finish(false);
        }

        /// <summary>
        /// Performs the cues <see cref="Feedback"/> gave an event as it starts. Sounds play through the audio service; the
        /// motion cues (shake, flash, burst, count, pop-up, glow, shield, turn banner) are performed by the juice tickets.
        /// </summary>
        private void Perform(IReadOnlyList<FeedbackCue> cues)
        {
            AudioService.Play(cues);
            _effects.Play(cues);
        }

        /// <summary>
        /// Ends playback at once: every card shows in its place. The lines of the events skipped join the Move Log as the
        /// screen is drawn again once playback is reported finished.
        /// </summary>
        private void Finish(bool skipped)
        {
            if (_playing != null) StopCoroutine(_playing);
            _playing = null;
            _animation.Stop();
            // Skipped, every effect ends at once; played to the end, the last ones fade out over the finished screen.
            if (skipped) _effects.Stop();
            else _effects.Settle();

            moveLog.ShowHint(null);
            foreach (var id in _hidden.Keys.ToList()) Reveal(id);
            Ui.Clear(flightLayer);
            screenRenderer.TurnText.localScale = Vector3.one;

            var finished = _finished;
            _finished = null;
            finished?.Invoke();
        }

        /// <summary>The animation of one event; events without one only hold the screen for their Move Log line.</summary>
        private Sequence Animate(GameEvent gameEvent)
        {
            switch (gameEvent)
            {
                case CardsDealt dealt:
                    return DrawInto(dealt.Player, dealt.Cards, dealt.Count);
                case CardsDrawn drawn:
                    return DrawInto(drawn.Player, drawn.Cards, drawn.Count);
                case CardPlayedToVault toVault:
                    return Played(toVault.Player, toVault.Card, screenRenderer.VaultOf(toVault.Player));
                case ActionPlayed action:
                    return Played(action.Player, action.Card, screenRenderer.DiscardPile);
                case TaxLevied levy:
                    return Staggered(levy.DoubleTaxes.Prepend(levy.Levy), card => Played(levy.Player, card, screenRenderer.DiscardPile));
                case ShieldsRaised shields:
                    return Played(shields.Player, shields.Card, screenRenderer.DiscardPile);
                case PaymentMade payment:
                    return Staggered(payment.Cards,
                        card => Fly(card, PaidFrom(payment.Payer, card), PaidTo(payment.Creditor, card)));
                case PlanetPlaced placed:
                    return Played(placed.Player, placed.Card, screenRenderer.TableOf(placed.Player));
                case PlanetMoved moved:
                    return Pop(moved.Card, screenRenderer.TableOf(moved.Player));
                case RoguePlanetAssigned assigned:
                    return Pop(assigned.Card, screenRenderer.TableOf(assigned.Player));
                case RoguePlanetsUnassigned unassigned:
                    return Staggered(unassigned.Cards, card => Pop(card, screenRenderer.TableOf(unassigned.Player)));
                case PlanetStolen stolen:
                    return Fly(stolen.Card, screenRenderer.TableOf(stolen.Victim), screenRenderer.TableOf(stolen.Player));
                case PlanetsSwapped swapped:
                    return Sequence.Create()
                        .Insert(0f, Fly(swapped.Taken, screenRenderer.TableOf(swapped.Opponent), screenRenderer.TableOf(swapped.Player)))
                        .Insert(0f, Fly(swapped.Given, screenRenderer.TableOf(swapped.Player), screenRenderer.TableOf(swapped.Opponent)));
                case SystemInvaded invaded:
                    return Staggered(CardsOf(invaded.Group),
                        card => Fly(card, screenRenderer.TableOf(invaded.Victim), screenRenderer.TableOf(invaded.Player)));
                case AddOnPlaced addOn:
                    return Played(addOn.Player, addOn.Card, screenRenderer.TableOf(addOn.Player));
                case AddOnsMovedToVault addOns:
                    return Staggered(addOns.Cards,
                        card => Fly(card, screenRenderer.TableOf(addOns.Player), screenRenderer.VaultOf(addOns.Player)));
                case CardsDiscarded discarded:
                    return Staggered(discarded.Cards,
                        card => Fly(card, screenRenderer.HandOf(discarded.Player), screenRenderer.DiscardPile));
                case TurnStarted _:
                    return Sequence.Create(Tween.Scale(screenRenderer.TurnText,
                        new Vector3(TurnPulseScale, TurnPulseScale, 1f), Vector3.one, MoveDuration, Ease.OutCubic));
                default:
                    return default;
            }
        }

        /// <summary>The flight of each of <paramref name="cards"/>, each setting off a little after the one before.</summary>
        private Sequence Staggered(IEnumerable<Card> cards, Func<Card, Sequence> flight)
        {
            var sequence = Sequence.Create();
            var index = 0;
            foreach (var card in cards) sequence.Insert(index++ * Stagger, flight(card));
            return sequence;
        }

        /// <summary>Where a card paid by <paramref name="payer"/> leaves from: their Table for a Planet, their Vault otherwise.</summary>
        private RectTransform PaidFrom(PlayerId payer, Card card) =>
            card.Definition.IsPlanet ? screenRenderer.TableOf(payer) : screenRenderer.VaultOf(payer);

        /// <summary>Where a card paid to <paramref name="creditor"/> lands: their Table for a Planet, their Vault otherwise (add-ons included).</summary>
        private RectTransform PaidTo(PlayerId creditor, Card card) =>
            card.Definition.IsPlanet ? screenRenderer.TableOf(creditor) : screenRenderer.VaultOf(creditor);

        /// <summary>Cards flying from the draw pile into <paramref name="player"/>'s hand; card backs when the viewer may not see them.</summary>
        private Sequence DrawInto(PlayerId player, IReadOnlyList<Card> cards, int count)
        {
            var from = screenRenderer.DrawPile;
            var to = screenRenderer.HandOf(player);
            var sequence = Sequence.Create();
            for (var i = 0; i < count; i++)
                sequence.Insert(i * Stagger, cards != null ? Fly(cards[i], from, to) : FlyBack(from, to));
            return sequence;
        }

        /// <summary>
        /// <paramref name="card"/> flying from <paramref name="player"/>'s hand to <paramref name="to"/> as they play it;
        /// an AI Player's stays there highlighted for a while before it settles in or fades away.
        /// </summary>
        private Sequence Played(PlayerId player, Card card, RectTransform to) =>
            Fly(card, screenRenderer.HandOf(player), to, _screen.DifficultyOf(player) != null ? _aiPlayHold : 0f);

        /// <summary>
        /// A copy of <paramref name="card"/> flying from <paramref name="from"/> onto the card itself when it is drawn
        /// in <paramref name="to"/>, which then shows; otherwise into <paramref name="to"/>'s middle, shrinking away.
        /// With a <paramref name="hold"/> it stays there highlighted for that many seconds of playback first.
        /// </summary>
        private Sequence Fly(Card card, RectTransform from, RectTransform to, float hold = 0f)
        {
            var ghost = screenRenderer.CreateGhost(card, flightLayer);
            var landing = Target(card, to);
            var discardHold = hold > 0f && to == screenRenderer.DiscardPile;
            float? settledScale = discardHold && !landing.Fades ? landing.Scale : (float?)null;
            if (hold > 0f && (landing.Fades || discardHold))
                landing = new Landing(landing.Position, HeldScale, landing.Fades);
            return Flight(ghost, from, landing, () => Reveal(card.InstanceId), hold, settledScale);
        }

        private Sequence FlyBack(RectTransform from, RectTransform to)
        {
            var back = screenRenderer.CreateCardBack(flightLayer);
            return Flight(back, from, Landing.Away(Centre(to)), null);
        }

        /// <summary>
        /// <paramref name="ghost"/> flying from the middle of <paramref name="from"/>, at full size when that is the
        /// viewer's hand, to <paramref name="to"/>; <paramref name="landed"/> runs as it lands. With a
        /// <paramref name="hold"/> it stays there highlighted for that many seconds of playback first, and only then
        /// fades away or settles in.
        /// </summary>
        private Sequence Flight(RectTransform ghost, RectTransform from, Landing to, Action landed, float hold = 0f,
            float? settledScale = null)
        {
            var start = Centre(from);
            var startScale = from == screenRenderer.HandOf(_viewer) ? 1f : SmallScale;
            ghost.position = start;
            ghost.localScale = new Vector3(startScale, startScale, 1f);
            var group = ghost.GetComponent<CanvasGroup>();
            var sequence = Sequence.Create()
                .ChainCallback(() => ghost.gameObject.SetActive(true))
                .Group(Tween.Position(ghost, start, to.Position, MoveDuration, to.Fades ? Ease.OutCubic : Ease.OutBack))
                .Group(Tween.Scale(ghost, new Vector3(startScale, startScale, 1f),
                    new Vector3(to.Scale, to.Scale, 1f), MoveDuration, to.Fades ? Ease.OutCubic : Ease.OutBack));
            if (to.Fades && hold <= 0f)
                sequence.Group(Tween.Alpha(group, 1f, 0f, MoveDuration, Ease.OutCubic));
            if (hold > 0f)
            {
                sequence.ChainCallback(() => screenRenderer.HighlightPlayed(ghost.gameObject, to.Scale))
                    .ChainDelay(hold);
                if (to.Fades) sequence.Chain(Tween.Alpha(group, 1f, 0f, MoveDuration, Ease.OutCubic));
                else if (settledScale != null)
                    sequence.Chain(Tween.Scale(ghost, new Vector3(to.Scale, to.Scale, 1f),
                        new Vector3(settledScale.Value, settledScale.Value, 1f), MoveDuration, Ease.OutCubic));
            }
            sequence.ChainCallback(() =>
            {
                landed?.Invoke();
                Destroy(ghost.gameObject);
            });
            ghost.gameObject.SetActive(false);
            return sequence;
        }

        /// <summary>A card already in its place growing into view there.</summary>
        private Sequence Pop(Card card, RectTransform area)
        {
            var landing = Target(card, area);
            var ghost = screenRenderer.CreateGhost(card, flightLayer);
            ghost.position = landing.Position;
            var group = ghost.GetComponent<CanvasGroup>();
            var sequence = Sequence.Create()
                .ChainCallback(() => ghost.gameObject.SetActive(true))
                .Group(Tween.Scale(ghost, new Vector3(landing.Scale * PopScale, landing.Scale * PopScale, 1f),
                    new Vector3(landing.Scale, landing.Scale, 1f), MoveDuration, Ease.OutCubic))
                .Group(Tween.Alpha(group, 0f, 1f, MoveDuration, Ease.OutCubic))
                .ChainCallback(() =>
                {
                    Reveal(card.InstanceId);
                    Destroy(ghost.gameObject);
                });
            ghost.gameObject.SetActive(false);
            return sequence;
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
                case ActionPlayed action: return new[] { action.Card };
                case TaxLevied levy: return levy.DoubleTaxes.Prepend(levy.Levy);
                case ShieldsRaised shields: return new[] { shields.Card };
                case CardsDiscarded discarded: return discarded.Cards;
                case PlanetPlaced placed: return new[] { placed.Card };
                case PlanetMoved moved: return new[] { moved.Card };
                case RoguePlanetAssigned assigned: return new[] { assigned.Card };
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
