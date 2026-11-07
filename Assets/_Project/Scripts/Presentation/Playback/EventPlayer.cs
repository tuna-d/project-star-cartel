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
    public sealed partial class EventPlayer : MonoBehaviour
    {
        /// <summary>How much faster <see cref="PlaybackSpeed.Fast"/> plays.</summary>
        private const float FastSpeed = 4f;

        private const float MoveDuration = 0.3f;

        /// <summary>The least time an event holds the screen, so its line can be read.</summary>
        private const float MinimumEventTime = 0.45f;

        /// <summary>The delay between cards leaving one after another, as in a deal.</summary>
        private const float Stagger = 0.08f;

        /// <summary>The scale of a card that has flown into a Comm Pod, the Played Pile or a Planet's new place.</summary>
        private const float SmallScale = 0.3f;

        /// <summary>How much larger than its place a moved Planet starts, before shrinking into it.</summary>
        private const float PopScale = 1.4f;

        /// <summary>How much larger the turn text starts when a turn starts.</summary>
        private const float TurnPulseScale = 1.25f;

        /// <summary>The share of the AI step delay a card an AI Player played stays highlighted where it lands.</summary>
        private const float AIPlayHoldShare = 0.5f;

        /// <summary>
        /// The scale a card an AI Player played stays at where no drawn card waits for it, as on the Played Pile:
        /// large enough to read before it shrinks away.
        /// </summary>
        private const float HeldScale = 0.6f;

        /// <summary>The delay between the cards a payer hands over, as they fly into their row of the Payment Ledger.</summary>
        private const float PanelCardStagger = 0.22f;

        /// <summary>How long the Payment Ledger takes to open, before the first card flies in.</summary>
        private const float PanelOpenTime = 0.25f;

        /// <summary>How long the Vault bubble stays open after the last card has landed in it, before it closes again.</summary>
        private const float VaultStay = 0.45f;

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

        private FeedbackContext _feedback;
        private float _aiStepDelay;
        private PaymentSparks _sparks;

        private readonly PaymentPlayback _payment = new PaymentPlayback();

        public bool IsPlaying => _finished != null;

        /// <summary>The Payment Ledger on screen while a Tax Levy, Bounty or Galactic Gala is being paid; null otherwise.</summary>
        public LedgerView Ledger => LedgerOnScreen;

        /// <summary>The ledger on screen, or null when none is or there is no renderer.</summary>
        private LedgerView LedgerOnScreen => screenRenderer != null ? screenRenderer.Ledger : null;

        private void OnDisable()
        {
            _animation.Stop();
            EndPayment();
            EndInvasions();
            _effects?.Stop();
            if (_playing != null) StopCoroutine(_playing);
            _playing = null;
            _finished = null;
            foreach (var id in _hidden.Keys.ToList()) Reveal(id);
            if (flightLayer != null) Ui.Clear(flightLayer);
            if (moveLog != null) moveLog.ShowHint(null);
            if (screenRenderer != null && screenRenderer.TurnText != null)
                screenRenderer.TurnText.localScale = Vector3.one;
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
            _aiStepDelay = aiStepDelay;
            _feedback = feedback;
            _payment.Begin(screen.LedgersToPlay);
            _events = screen.EventsToPlay;
            _cues = Feedback.Plan(_events, screen.View, feedback, screen.LedgersToPlay);
            _next = 0;
            _finished = finished;
            _effects ??= new GameEffects(screenRenderer);
            _effects.Begin(_cues.Select((cues, i) => (cues, i)).SelectMany(e => e.cues.Where(c => !IsReceivedVaultCue(_events[e.i], c))));
            PrepareInvasions();
            PrepareSwaps();
            PrepareSatellites();
            SetSpeed(screen.Playback);
            if (!IsPlaying) return;

            moveLog.ShowHint(speedUpKey);
            screenRenderer.LedgerInPlayback = true;
            foreach (var card in _events.SelectMany(Arriving)) Hide(card.InstanceId);
            // An open ledger still holds the cards its payers gave: they reach the receiver when it closes.
            HidePaidCards();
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
            // A ledger left open for a demand that ended since, such as one whose last payer raised shields, closes first.
            var over = PaymentPlayback.LedgerToCloseFor(screenRenderer.Ledger, _screen);
            if (over != null) yield return ReleasePayment(over);
            while (_next < _events.Count)
            {
                var gameEvent = _events[_next];
                var cues = _cues[_next++];
                var received = ReceivedByViewer(gameEvent);
                Perform(PlaysArrivals(gameEvent) || received ? cues.Where(c => !IsArrivalCue(c) && !IsReceivedVaultCue(gameEvent, c)).ToArray() : cues);
                if (received) DeferArrivalCues((PaymentMade)gameEvent, cues);
                var line = Notifications.Describe(gameEvent, _names);
                if (line != null) moveLog.Add(line);
                _animation = Sequence.Create().ChainDelay(MinimumEventTime);
                var motion = Animate(gameEvent);
                if (motion.isAlive) _animation.Insert(0f, motion);
                _animation.timeScale = _speed;
                yield return _animation.ToYieldInstruction();
                var release = _payment.TakeLedgerToRelease();
                if (release != null) yield return ReleasePayment(release);
            }
            while (_effects.CompletionPlaying) yield return null;
            _playing = null;
            Finish(false);
        }

        /// <summary>
        /// Whether <paramref name="gameEvent"/> is a payment to the viewer whose cards stay off their screen until the ledger
        /// closes (<see cref="ScreenModel.ReceivedCards"/>).
        /// </summary>
        private bool ReceivedByViewer(GameEvent gameEvent) =>
            gameEvent is PaymentMade payment && payment.Creditor == _viewer
            && payment.Cards.Any(c => _screen.ReceivedCards.Contains(c.InstanceId));

        /// <summary>
        /// Whether <paramref name="cue"/> counts the viewer's Vault total up, or pops the amount over the Vault, for what
        /// <paramref name="gameEvent"/> pays them. The Vault does not show those cards until they land, so both play as each
        /// lands (<see cref="CardArrived"/>).
        /// </summary>
        private bool IsReceivedVaultCue(GameEvent gameEvent, FeedbackCue cue) =>
            (cue.Motion == MotionCueKind.Count || cue.Motion == MotionCueKind.PopUp) && cue.Player == _viewer && cue.Amount > 0 && ReceivedByViewer(gameEvent);

        /// <summary>The cues that mark the Planet Groups a payment's Planets join wait for its last Planet to land (<see cref="ReleasePayment"/>).</summary>
        private void DeferArrivalCues(PaymentMade payment, IReadOnlyList<FeedbackCue> cues)
        {
            var arrival = cues.Where(IsArrivalCue).ToArray();
            var planet = payment.Cards.LastOrDefault(c => c.Definition.IsPlanet);
            if (arrival.Length > 0 && planet != null) _payment.DeferArrival(planet.InstanceId, arrival);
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
            EndInvasions();
            // Skipped, the ledger goes at once (it is drawn again as it stands); one left open for a demand that goes on stays.
            if (skipped) EndPayment();
            else _sparks?.Stop();
            // Skipped, every effect ends at once; played to the end, the last ones fade out over the finished screen.
            if (skipped) _effects.Stop();
            else _effects.Settle();
            // The events have played, so the warning is about the screen as it now stands; a skip still hears it.
            Perform(Feedback.ForMatchPointAlerts(_screen.MatchPointAlerts, _feedback));

            moveLog.ShowHint(null);
            foreach (var id in _hidden.Keys.ToList()) Reveal(id);
            Ui.Clear(flightLayer);
            screenRenderer.LedgerInPlayback = false;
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
                    return IsShownLarge(action.Card.Definition.ActionType) ? RevealAction(action)
                        : Played(action.Player, action.Card, screenRenderer.PlayedPile);
                case TaxLevied levy:
                    return Staggered(levy.DoubleTaxes.Prepend(levy.Levy), card => Played(levy.Player, card, screenRenderer.PlayedPile));
                case ShieldsRaised shields:
                    return Played(shields.Player, shields.Card, screenRenderer.PlayedPile);
                case PaymentMade payment when _payment.TryRowOf(payment, out var ledger, out var row):
                    return PayIntoLedger(payment, ledger, row);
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
                    return MoveSatellite(stolen);
                case PlanetsSwapped swapped:
                    return MoveSwap(swapped);
                case SystemInvaded invaded:
                    return MoveInvasion(invaded);
                case AddOnPlaced addOn:
                    return Played(addOn.Player, addOn.Card, screenRenderer.TableOf(addOn.Player));
                case AddOnsMovedToVault addOns:
                    return Staggered(addOns.Cards,
                        card => Fly(card, screenRenderer.TableOf(addOns.Player), screenRenderer.VaultOf(addOns.Player)));
                case CardsDiscarded discarded:
                    return Staggered(discarded.Cards,
                        card => Fly(card, screenRenderer.HandOf(discarded.Player), screenRenderer.PlayedPile));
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

        /// <summary>
        /// Where a card paid to <paramref name="creditor"/> lands: the Planet Group it joined for a Planet, their Vault otherwise
        /// (add-ons included).
        /// </summary>
        private RectTransform PaidTo(PlayerId creditor, Card card) =>
            card.Definition.IsPlanet ? screenRenderer.GroupAreaHolding(creditor, card) : screenRenderer.VaultOf(creditor);

        /// <summary>
        /// One payer's row of the Payment Ledger: the ledger opens with the first payment of a demand not on screen, then
        /// the cards the payer gave fly in one by one from their Comm Pod (or from the viewer's Vault and Table), each
        /// counting up the row's total, and the row's notes appear. Once every payer has answered, the ledger holds
        /// (<see cref="LedgerTiming"/>) and <see cref="ReleasePayment"/> sends the cards on; while a payer is still to
        /// answer it stays open as it is.
        /// </summary>
        private Sequence PayIntoLedger(PaymentMade payment, PaymentLedger ledger, int row)
        {
            var sequence = Sequence.Create();
            var view = screenRenderer.LedgerFor(ledger);
            var start = 0f;
            if (view.IsNew)
            {
                view.IsNew = false;
                var open = view.Open(animate: !_feedback.ReduceMotion);
                if (open.isAlive) sequence.Insert(0f, open);
                start = PanelOpenTime;
            }
            for (var i = 0; i < payment.Cards.Count; i++)
            {
                var index = i;
                var card = payment.Cards[i];
                var landing = new Landing(Centre(view.Slot(row, i)), view.CardScaleOn(row, flightLayer), false);
                sequence.Insert(start + i * PanelCardStagger,
                    FlyCard(card, PaidFrom(payment.Payer, card), landing, () => view.Land(row, index)));
            }
            sequence.ChainCallback(() => view.ShowNotes(row));
            if (_payment.IsLastRowPlayed(ledger, row) && !ledger.IsOpen)
            {
                sequence.ChainDelay(LedgerTiming.HoldSeconds(ledger, _feedback, _aiStepDelay));
                _payment.ReleaseAfterHold(ledger);
            }
            return sequence;
        }

        /// <summary>
        /// The ledger closes and the cards of every row fly on to the receiver: money into their Vault, which opens to show
        /// them arrive when the receiver is the viewer and closes again, Planets into the Planet Group they joined. With
        /// Reduce Motion the cards still fly but leave no trail and land without a burst.
        /// </summary>
        private IEnumerator ReleasePayment(PaymentLedger ledger)
        {
            var view = screenRenderer.Ledger;
            if (view == null) yield break;
            var shown = view.Ledger;
            var creditor = shown.Creditor;
            var cards = new List<(Card Card, int Row, int Index)>();
            for (var row = 0; row < view.RowCount; row++)
                for (var i = 0; i < view.LandedCards(row).Count; i++)
                    cards.Add((shown.Rows[row].Given[i], row, i));

            // What the viewer receives was kept off their screen while the ledger was open: it is drawn now, hidden in its place.
            var arriving = creditor == _viewer && _screen.ReceivedCards.Count > 0;
            if (arriving)
            {
                screenRenderer.ShowReceived(_screen);
                HideAgain();
                foreach (var id in _screen.ReceivedCards) Hide(id);
            }

            if (creditor == _viewer && cards.Any(c => !c.Card.Definition.IsPlanet))
            {
                _payment.HoldVaultOpen(screenRenderer);
                // The drawn cards take their places once the opened bubble has been laid out.
                yield return null;
                Canvas.ForceUpdateCanvases();
            }

            var trails = LedgerTiming.ShowsTrailsAndBursts(_feedback);
            _sparks ??= new PaymentSparks(screenRenderer, flightLayer);
            var flights = Sequence.Create();
            for (var n = 0; n < cards.Count; n++)
            {
                var (card, row, index) = cards[n];
                var landing = Target(card, PaidTo(creditor, card));
                Action landed = () =>
                {
                    Reveal(card.InstanceId);
                    if (arriving) CardArrived(card);
                    if (trails) _sparks.Burst(landing.Position);
                };
                // Reduce Motion: the received cards fade in at their places instead of flying there.
                flights.Insert(n * Stagger, arriving && _feedback.ReduceMotion ? FadeIn(card, landing, landed)
                    : FlyCard(card, view.Slot(row, index), landing, landed, view.CardScaleOn(row, flightLayer), trails));
            }
            // The viewer's own payment ends as it began: their ledger glides back up rather than fading.
            var close = view.Close(animate: !_feedback.ReduceMotion, glideUp: shown.RowOf(_viewer) != null);
            if (close.isAlive) flights.Insert(0f, close);
            flights.ChainCallback(() => view.Destroy());
            _animation = flights;
            _animation.timeScale = _speed;
            yield return _animation.ToYieldInstruction();
            view.Destroy();

            if (_payment.VaultHeldOpen)
            {
                yield return new WaitForSecondsRealtime(VaultStay / _speed);
                _payment.RestoreVault(screenRenderer);
            }
        }

        /// <summary>
        /// A card the viewer received has landed: the parts of its column appear, the Vault total counts up and its amount pops up for money, and the
        /// cues waiting for it play.
        /// </summary>
        private void CardArrived(Card card)
        {
            screenRenderer.ShowColumnParts(card.InstanceId, !_feedback.ReduceMotion);
            if (!card.Definition.IsPlanet && card.Definition.CashValue > 0)
                _effects.Play(new[]
                {
                    FeedbackCue.PlayMotion(MotionCueKind.Count, CueTarget.Vault, _viewer, amount: card.Definition.CashValue),
                    FeedbackCue.PlayMotion(MotionCueKind.PopUp, CueTarget.Vault, _viewer, amount: card.Definition.CashValue),
                });
            var cues = _payment.TakeArrival(card.InstanceId);
            if (cues != null) _effects.Play(cues);
        }

        /// <summary>The screen was drawn again in the middle of playback: the cards hidden before are hidden once more.</summary>
        private void HideAgain()
        {
            foreach (var id in _hidden.Where(h => h.Value == null).Select(h => h.Key).ToList())
            {
                _hidden.Remove(id);
                Hide(id);
            }
        }

        /// <summary>
        /// The screen was drawn again: the cards the ledger on screen holds are drawn where they will end up, and stay
        /// hidden there until they fly in when the ledger closes.
        /// </summary>
        public void HidePaidCards()
        {
            var view = LedgerOnScreen;
            if (view == null) return;
            foreach (var id in view.HeldCards) Hide(id);
        }

        /// <summary>Takes the ledger away at once, as the screen is hidden, the game is over or no payer is awaited; nothing flies.</summary>
        public void DismissPayment()
        {
            if (LedgerOnScreen != null) EndPayment();
        }

        /// <summary>Takes the ledger, its mark and its trails away, and puts the Vault bubble as it was: playback ended.</summary>
        private void EndPayment()
        {
            _sparks?.Stop();
            var view = LedgerOnScreen;
            if (view != null)
                foreach (var id in view.HeldCards.ToList()) Reveal(id);
            if (screenRenderer != null)
            {
                screenRenderer.CloseLedger();
                screenRenderer.LedgerInPlayback = false;
            }
            _payment.End(screenRenderer);
        }

        /// <summary>Visible cards fly into the hand; hidden draws send light into the opponent's Comm Pod.</summary>
        private Sequence DrawInto(PlayerId player, IReadOnlyList<Card> cards, int count)
        {
            var from = screenRenderer.DrawPile;
            var to = screenRenderer.HandOf(player);
            var sequence = Sequence.Create();
            for (var i = 0; i < count; i++)
            {
                if (cards == null) sequence.Insert(i * Stagger, HiddenDraw(from, player));
                else
                {
                    var card = cards[i];
                    sequence.Insert(i * Stagger, Flight(screenRenderer.CreateCardBack(flightLayer), from,
                        Target(card, to), () => Reveal(card.InstanceId)));
                }
            }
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
            var playedPileHold = hold > 0f && to == screenRenderer.PlayedPile;
            float? settledScale = playedPileHold && !landing.Fades ? landing.Scale : (float?)null;
            if (hold > 0f && (landing.Fades || playedPileHold))
                landing = new Landing(landing.Position, HeldScale, landing.Fades);
            return Flight(ghost, from, landing, () => Reveal(card.InstanceId), hold, settledScale);
        }

        /// <summary>
        /// A copy of <paramref name="card"/> flying from <paramref name="from"/> to <paramref name="landing"/>, drawn at
        /// <paramref name="fromScale"/> to begin with; <paramref name="landed"/> runs as it lands. With a
        /// <paramref name="trail"/> it leaves glowing dots along the way.
        /// </summary>
        private Sequence FlyCard(Card card, RectTransform from, Landing landing, Action landed, float? fromScale = null, bool trail = false) =>
            Flight(screenRenderer.CreateGhost(card, flightLayer), from, landing, landed, fromScale: fromScale, trail: trail);

        private Sequence HiddenDraw(RectTransform from, PlayerId player)
        {
            var avatar = screenRenderer.AvatarOf(player);
            var destination = Centre(avatar != null ? avatar : screenRenderer.HandOf(player));
            var sequence = Flight(screenRenderer.CreateCardBack(flightLayer), from, Landing.Away(destination), null);
            if (_feedback.ReduceMotion) return sequence;

            var light = Ui.Panel("CommPod arrival flash", flightLayer, Tokens.Colors.Accent);
            light.sprite = screenRenderer.PaymentSpark;
            var rect = light.rectTransform;
            rect.sizeDelta = new Vector2(38f, 38f);
            rect.position = destination;
            var group = light.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            sequence.ChainCallback(() => light.gameObject.SetActive(true))
                .Chain(Tween.Alpha(group, 1f, 0f, 0.12f, Ease.OutQuad))
                .Group(Tween.Scale(rect, Vector3.one, Vector3.one * 1.6f, 0.12f, Ease.OutQuad));
            sequence.ChainCallback(() => Destroy(light.gameObject));
            light.gameObject.SetActive(false);
            return sequence;
        }

        /// <summary>
        /// <paramref name="ghost"/> flying from the middle of <paramref name="from"/>, at full size when that is the
        /// viewer's hand, to <paramref name="to"/>; <paramref name="landed"/> runs as it lands. With a
        /// <paramref name="hold"/> it stays there highlighted for that many seconds of playback first, and only then
        /// fades away or settles in.
        /// </summary>
        private Sequence Flight(RectTransform ghost, RectTransform from, Landing to, Action landed, float hold = 0f,
            float? settledScale = null, float? fromScale = null, bool trail = false)
        {
            var start = Centre(from);
            var startScale = fromScale ?? (from == screenRenderer.HandOf(_viewer) ? 1f : SmallScale);
            ghost.position = start;
            ghost.localScale = new Vector3(startScale, startScale, 1f);
            var group = ghost.GetComponent<CanvasGroup>();
            var sequence = Sequence.Create()
                .ChainCallback(() => ghost.gameObject.SetActive(true))
                .Group(Tween.Position(ghost, start, to.Position, MoveDuration, to.Fades ? Ease.OutCubic : Ease.OutBack))
                .Group(Tween.Scale(ghost, new Vector3(startScale, startScale, 1f),
                    new Vector3(to.Scale, to.Scale, 1f), MoveDuration, to.Fades ? Ease.OutCubic : Ease.OutBack));
            if (trail && _sparks != null)
            {
                var leave = _sparks.NewTrail();
                sequence.Group(Tween.Custom(0f, 1f, MoveDuration, _ => leave(ghost.position)));
            }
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

        /// <summary>A card already in its place, where <paramref name="landing"/> is, fading into view there; <paramref name="landed"/> runs once it has.</summary>
        private Sequence FadeIn(Card card, Landing landing, Action landed)
        {
            var ghost = screenRenderer.CreateGhost(card, flightLayer);
            ghost.position = landing.Position;
            ghost.localScale = new Vector3(landing.Scale, landing.Scale, 1f);
            var group = ghost.GetComponent<CanvasGroup>();
            var sequence = Sequence.Create()
                .ChainCallback(() => ghost.gameObject.SetActive(true))
                .Chain(Tween.Alpha(group, 0f, 1f, MoveDuration, Ease.OutCubic))
                .ChainCallback(() =>
                {
                    landed();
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
            // A card drawn inside a closed Vault drawer is out of sight: the flight ends in the Vault icon instead.
            if (drawn == null || !drawn.transform.IsChildOf(area) || !drawn.gameObject.activeInHierarchy) return Landing.Away(Centre(area));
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
