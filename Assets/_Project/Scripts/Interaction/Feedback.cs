using System.Collections.Generic;
using System.Linq;
using StarCartel.GameCore;

namespace StarCartel.Interaction
{
    /// <summary>The kinds of motion the screen can add to a moment, besides the cards flying where they go.</summary>
    public enum MotionCueKind
    {
        /// <summary>A short shake of the whole screen.</summary>
        Shake,

        /// <summary>A flash of light over the target.</summary>
        Flash,

        /// <summary>A burst of sparks at the target.</summary>
        Burst,

        /// <summary>A Crystal amount counting up or down by <see cref="FeedbackCue.Amount"/> (negative to count down).</summary>
        Count,

        /// <summary>An amount popping up briefly over the target.</summary>
        PopUp,

        /// <summary>A glow around the target that fades.</summary>
        Glow,

        /// <summary>A shield effect over the target.</summary>
        Shield,

        /// <summary>The announcement of a turn starting.</summary>
        TurnBanner,

        /// <summary>A shower of confetti over the whole screen: the winner screen.</summary>
        Confetti,

        /// <summary>Rings expanding from a Planet Group that has just become a Complete System.</summary>
        Rings,

        /// <summary>A Complete System title landing on its owner's counter. Reduce Motion keeps the title as a fade only.</summary>
        StarFlight,

        /// <summary>The Tax pill of a Planet Group changing from <see cref="FeedbackCue.TaxBefore"/> to <see cref="FeedbackCue.TaxAfter"/>.</summary>
        TaxUpdate,

        /// <summary>A taken Complete System moving as one orbit from its previous owner to its new owner.</summary>
        SystemInvasion,

        /// <summary>Two public Planets simultaneously exchanging owners.</summary>
        PlanetSwap,

        /// <summary>A small satellite taking a public Planet from its victim's Planet Group to its thief's.</summary>
        SpySatellite,

        /// <summary>A "+N Planet" popup over the Planet Group that gained <see cref="FeedbackCue.Amount"/> Planets. Never left out by Reduce Motion.</summary>
        PlanetGain,

        /// <summary>A star leaving its owner's Complete Systems counter for the Planet Group that is no longer complete. Never left out by Reduce Motion.</summary>
        StarLoss,

        /// <summary>
        /// The alarm of an opponent arriving at Match Point: a red sweep along the screen's edges once and a ribbon naming
        /// <see cref="FeedbackCue.Player"/> across the middle, then both fade. Reduce Motion keeps the ribbon (it only fades) and leaves out the sweep.
        /// </summary>
        MatchPointAlarm,
    }

    /// <summary>What a <see cref="FeedbackCue"/> is aimed at.</summary>
    public enum CueTarget
    {
        /// <summary>The whole screen.</summary>
        Screen,

        /// <summary>A player's panel (or the viewer's own area).</summary>
        Player,

        /// <summary>A player's Vault.</summary>
        Vault,

        /// <summary>A player's Table, or one Star System on it when <see cref="FeedbackCue.System"/> is set.</summary>
        Table,

        /// <summary>
        /// One Planet Group of a player: <see cref="FeedbackCue.Player"/>, <see cref="FeedbackCue.System"/> and
        /// <see cref="FeedbackCue.GroupIndex"/> name it, so later cues (invasion, Spy Satellite, swap) can aim at it too. A null
        /// <see cref="FeedbackCue.System"/> names the player's Unassigned Rogue Planets, which lie in no Star System.
        /// </summary>
        PlanetGroup,
    }

    /// <summary>A button interaction that makes a sound.</summary>
    public enum ButtonInteraction
    {
        Hover,
        Press,
    }

    /// <summary>
    /// One thing the screen is to play for a moment: a sound (<see cref="Sound"/>) or a motion (<see cref="Motion"/>), with
    /// its <see cref="Strength"/> and what it is aimed at. A cue reveals nothing hidden: the only cards it carries are the public Planets and Planet Groups that a visible event moves between Tables (System Invasion, Planet Swap, Spy Satellite; see ADR-0006). Presentation
    /// performs cues and decides nothing about them.
    /// </summary>
    public sealed class FeedbackCue
    {
        /// <summary>The sound to play, or null for a motion cue.</summary>
        public SoundCue? Sound { get; }

        /// <summary>The motion to play, or null for a sound cue.</summary>
        public MotionCueKind? Motion { get; }

        /// <summary>How strongly to play it, from 0 to 1: the loudness of a sound, the size of a shake or burst.</summary>
        public float Strength { get; }

        public CueTarget Target { get; }

        /// <summary>The player the cue is aimed at (see <see cref="Target"/>), or null.</summary>
        public PlayerId? Player { get; }

        /// <summary>The Star System the cue is aimed at on the Table, or null.</summary>
        public StarSystemId? System { get; }

        /// <summary>For <see cref="CueTarget.PlanetGroup"/>: its position among the player's Planet Groups of <see cref="System"/> from 0, the index of its Drop Zone; 0 otherwise.</summary>
        public int GroupIndex { get; }

        /// <summary>For <see cref="MotionCueKind.TaxUpdate"/>: the Tax the Star System showed to the viewer before the events; 0 otherwise.</summary>
        public int TaxBefore => Amount;

        /// <summary>For <see cref="MotionCueKind.TaxUpdate"/>: the Tax the Star System shows after the events; 0 otherwise.</summary>
        public int TaxAfter { get; }

        /// <summary>The Crystals a <see cref="MotionCueKind.Count"/> or <see cref="MotionCueKind.PopUp"/> shows, negative for an amount paid by the viewer or counted down; 0 otherwise.</summary>
        public int Amount { get; }

        /// <summary>How long it lasts against its usual time: 1, or less when an AI Player's move is shortened by Fast AI speed.</summary>
        public float DurationScale { get; }

        /// <summary>The previous owner of an orbit transfer, or null for other cues.</summary>
        public PlayerId? FromPlayer { get; }

        /// <summary>The public group being transferred by System Invasion; never contains hidden cards.</summary>
        public PlanetGroup TransferredGroup { get; }

        /// <summary>Whether the orbit leaves a decorative trail. Reduce Motion leaves it out.</summary>
        public bool LeavesTrail { get; }

        /// <summary>The public Planet moving to <see cref="Player"/>; null for other cues.</summary>
        public Card TransferredCard { get; }

        /// <summary>The other public Planet of a swap, moving to <see cref="FromPlayer"/>.</summary>
        public Card CounterpartCard { get; }

        public StarSystemId? CounterpartSystem { get; }

        public int CounterpartGroupIndex { get; }

        /// <summary>Whether the exchanged Planets circle each other once. Reduce Motion leaves it out.</summary>
        public bool Circles { get; }

        public bool IsSound => Sound.HasValue;
        public bool IsMotion => Motion.HasValue;

        private FeedbackCue(SoundCue? sound, MotionCueKind? motion, float strength, CueTarget target, PlayerId? player,
            StarSystemId? system, int amount, float durationScale, int groupIndex = 0, int taxAfter = 0, PlayerId? fromPlayer = null, PlanetGroup transferredGroup = null, bool leavesTrail = false,
            Card transferredCard = null, Card counterpartCard = null, StarSystemId? counterpartSystem = null, int counterpartGroupIndex = 0, bool circles = false)
        {
            TransferredCard = transferredCard;
            CounterpartCard = counterpartCard;
            CounterpartSystem = counterpartSystem;
            CounterpartGroupIndex = counterpartGroupIndex;
            Circles = circles;
            FromPlayer = fromPlayer;
            TransferredGroup = transferredGroup;
            LeavesTrail = leavesTrail;
            GroupIndex = groupIndex;
            TaxAfter = taxAfter;
            Sound = sound;
            Motion = motion;
            Strength = strength;
            Target = target;
            Player = player;
            System = system;
            Amount = amount;
            DurationScale = durationScale;
        }

        public static FeedbackCue PlaySound(SoundCue sound, float strength = 1f) =>
            new FeedbackCue(sound, null, strength, CueTarget.Screen, null, null, 0, 1f);

        public static FeedbackCue PlayMotion(MotionCueKind motion, CueTarget target, PlayerId? player = null,
            StarSystemId? system = null, int amount = 0, float strength = 1f) =>
            new FeedbackCue(null, motion, strength, target, player, system, amount, 1f);

        /// <summary>A motion cue aimed at one Planet Group: the <paramref name="groupIndex"/>th of <paramref name="player"/>'s groups of <paramref name="system"/>.</summary>
        public static FeedbackCue PlayAtPlanetGroup(MotionCueKind motion, PlayerId player, StarSystemId? system, int groupIndex,
            int amount = 0, float strength = 1f) =>
            new FeedbackCue(null, motion, strength, CueTarget.PlanetGroup, player, system, amount, 1f, groupIndex);

        /// <summary>The Tax pill of one Planet Group changing from <paramref name="before"/> to <paramref name="after"/>.</summary>
        public static FeedbackCue PlayTaxUpdate(PlayerId player, StarSystemId system, int groupIndex, int before, int after) =>
            new FeedbackCue(null, MotionCueKind.TaxUpdate, 1f, CueTarget.PlanetGroup, player, system, before, 1f, groupIndex, after);

        /// <summary>The visible orbit taken by an invasion and where it will settle.</summary>
        public static FeedbackCue PlayInvasion(SystemInvaded invaded, int destinationIndex, bool leavesTrail) =>
            new FeedbackCue(null, MotionCueKind.SystemInvasion, 1f, CueTarget.PlanetGroup, invaded.Player,
                invaded.Group.System, 0, 1f, destinationIndex, fromPlayer: invaded.Victim,
                transferredGroup: invaded.Group, leavesTrail: leavesTrail);

        internal FeedbackCue WithDurationScale(float scale) =>
            new FeedbackCue(Sound, Motion, Strength, Target, Player, System, Amount, scale, GroupIndex, TaxAfter, FromPlayer, TransferredGroup, LeavesTrail,
                TransferredCard, CounterpartCard, CounterpartSystem, CounterpartGroupIndex, Circles);

        /// <summary>The public Planets of an exchange and the two groups they join.</summary>
        public static FeedbackCue PlaySwap(PlanetsSwapped swapped, int takenDestination, int givenDestination, bool decorate) =>
            new FeedbackCue(null, MotionCueKind.PlanetSwap, 1f, CueTarget.PlanetGroup, swapped.Player,
                swapped.TakenFrom, 0, 1f, takenDestination, fromPlayer: swapped.Opponent,
                leavesTrail: decorate, transferredCard: swapped.Taken, counterpartCard: swapped.Given,
                counterpartSystem: swapped.GivenFrom, counterpartGroupIndex: givenDestination, circles: decorate);

        /// <summary>The Planet a Spy Satellite carries to the thief's Planet Group, the <paramref name="destination"/>th of its system.</summary>
        public static FeedbackCue PlaySatellite(PlanetStolen stolen, int destination, bool decorate) =>
            new FeedbackCue(null, MotionCueKind.SpySatellite, 1f, CueTarget.PlanetGroup, stolen.Player,
                stolen.System, 0, 1f, destination, fromPlayer: stolen.Victim, leavesTrail: decorate, transferredCard: stolen.Card);

        public override string ToString() =>
            (IsSound ? Sound.ToString() : Motion.ToString()) + (Player.HasValue ? " " + Player.Value : "") + (Amount != 0 ? " " + Amount : "");
    }

    /// <summary>What <see cref="Feedback"/> needs to know about the screen it plays for.</summary>
    public sealed class FeedbackContext
    {
        private readonly HashSet<PlayerId> _aiPlayers;

        /// <summary>The player at the screen.</summary>
        public PlayerId Viewer { get; }

        /// <summary>The Reduce Motion setting: shakes, flashes, bursts and hand sway are left out.</summary>
        public bool ReduceMotion { get; }

        public AISpeed AISpeed { get; }

        public FeedbackContext(PlayerId viewer, bool reduceMotion, AISpeed aiSpeed, IEnumerable<PlayerId> aiPlayers)
        {
            Viewer = viewer;
            ReduceMotion = reduceMotion;
            AISpeed = aiSpeed;
            _aiPlayers = new HashSet<PlayerId>(aiPlayers ?? Enumerable.Empty<PlayerId>());
        }

        /// <summary>The context of <paramref name="screen"/>: its viewer and its AI Players.</summary>
        public static FeedbackContext For(ScreenModel screen, bool reduceMotion, AISpeed aiSpeed) =>
            new FeedbackContext(screen.Viewer, reduceMotion, aiSpeed,
                Enumerable.Range(0, screen.Difficulties.Count).Select(seat => new PlayerId(seat)).Where(p => screen.DifficultyOf(p) != null));

        public bool IsAI(PlayerId player) => _aiPlayers.Contains(player);
    }

    /// <summary>
    /// The table of which moment makes which sound and motion: turns the events the screen is about to play into the
    /// <see cref="FeedbackCue"/>s for each, in order. With Reduce Motion on it leaves out shakes, flashes and bursts, and with
    /// Fast AI speed it shortens the cues of AI Players' moves. The cards flying where they go are not cues; they stay as they
    /// are. It is built only from the events as the viewer sees them, so it reveals nothing hidden.
    /// </summary>
    public static class Feedback
    {
        /// <summary>The share of its usual time a cue of an AI Player's move lasts at Fast AI speed.</summary>
        public const float FastAIDurationScale = 0.5f;

        /// <summary>How loud the turn sound is when it is not the viewer's turn, against the viewer's.</summary>
        private const float OthersTurnStrength = 0.5f;

        /// <summary>
        /// The cues for each of <paramref name="events"/>, one list per event in the same order. <paramref name="view"/> is the
        /// viewer's view after all of them; it tells which placements completed a Star System. It may be null, which leaves
        /// completions out.
        /// <paramref name="ledgers"/> are the Payment Ledgers of <paramref name="events"/> (<see cref="ScreenModel.LedgersToPlay"/>),
        /// which know which demand each payment answered even when it was asked for in an earlier batch; only a payment of
        /// a Tax Levy hits the viewer. When null, the ledgers are stated from <paramref name="events"/> alone.
        /// </summary>
        public static IReadOnlyList<IReadOnlyList<FeedbackCue>> Plan(IReadOnlyList<GameEvent> events, PlayerView view, FeedbackContext context,
            IReadOnlyList<PaymentLedger> ledgers = null)
        {
            var taxPayments = new HashSet<PaymentMade>((ledgers ?? PaymentBreakdown.Of(events))
                .Where(l => l.Kind == PaymentKind.TaxLevy).SelectMany(l => l.Rows).Where(r => r.Event != null).Select(r => r.Event));
            var plan = events.Select(e => CuesOf(e, view, context, taxPayments)).ToList();
            if (view != null)
            {
                AddCompletions(events, view, plan);
                AddTransfers(events, view, plan);
            }

            var result = new IReadOnlyList<FeedbackCue>[events.Count];
            for (var i = 0; i < events.Count; i++)
                result[i] = Finish(plan[i], ActorOf(events[i]), context);
            return result;
        }

        /// <summary>The sound of a button being hovered or pressed.</summary>
        public static FeedbackCue ForButton(ButtonInteraction interaction) =>
            FeedbackCue.PlaySound(interaction == ButtonInteraction.Hover ? SoundCue.ButtonHover : SoundCue.ButtonPress);

        /// <summary>
        /// The cues of the winner screen appearing: a shower of confetti and, on every winner's Complete
        /// Systems, sparks and a glow. Reduce Motion leaves out the confetti and the sparks. It is built from the winner
        /// screen alone, which every player sees, so it reveals nothing hidden and is the same for whoever is at the screen.
        /// It has no sound cue: the victory audio is the music track <c>VictoryJingle</c>, which the game screen starts, so the winner
        /// screen has one victory moment.
        /// </summary>
        public static IReadOnlyList<FeedbackCue> ForWinnerScreen(WinnerScreen winner, FeedbackContext context)
        {
            var cues = new List<FeedbackCue>
            {
                FeedbackCue.PlayMotion(MotionCueKind.Confetti, CueTarget.Screen),
            };
            foreach (var player in winner.Winners)
                foreach (var group in winner.CompleteSystems[player])
                {
                    cues.Add(FeedbackCue.PlayMotion(MotionCueKind.Burst, CueTarget.Table, player, group.System));
                    cues.Add(FeedbackCue.PlayMotion(MotionCueKind.Glow, CueTarget.Table, player, group.System));
                }
            return Finish(cues, null, context);
        }

        /// <summary>
        /// The cues of <paramref name="arrivals"/> (see <see cref="ScreenModel.MatchPointAlerts"/>): the warning sound once, and an
        /// alarm for each player in turn. Reduce Motion keeps them all; drawing the alarm leaves out its sweep.
        /// </summary>
        public static IReadOnlyList<FeedbackCue> ForMatchPointAlerts(IReadOnlyList<PlayerId> arrivals, FeedbackContext context)
        {
            var cues = new List<FeedbackCue>();
            if (arrivals.Count > 0) cues.Add(FeedbackCue.PlaySound(SoundCue.MatchPoint));
            cues.AddRange(arrivals.Select(player => FeedbackCue.PlayMotion(MotionCueKind.MatchPointAlarm, CueTarget.Screen, player)));
            return Finish(cues, null, context);
        }

        /// <summary>Whether the cards in hand sway; they do not with Reduce Motion. The sway is not a cue: the hand asks here.</summary>
        public static bool HandSways(FeedbackContext context) => !context.ReduceMotion;

        private static List<FeedbackCue> CuesOf(GameEvent gameEvent, PlayerView view, FeedbackContext context, ISet<PaymentMade> taxPayments)
        {
            var cues = new List<FeedbackCue>();
            switch (gameEvent)
            {
                case CardsDealt _:
                case CardsDrawn _:
                    cues.Add(FeedbackCue.PlaySound(SoundCue.CardDraw));
                    break;
                case CardPlayedToVault toVault:
                    cues.Add(FeedbackCue.PlaySound(SoundCue.CardPlay));
                    cues.Add(FeedbackCue.PlayMotion(MotionCueKind.Count, CueTarget.Vault, toVault.Player, amount: toVault.Card.Definition.CashValue));
                    break;
                case ActionPlayed action:
                    cues.Add(FeedbackCue.PlaySound(SoundOfAction(action.Card.Definition)));
                    break;
                case TaxLevied _:
                    cues.Add(FeedbackCue.PlaySound(SoundCue.TaxLevy));
                    break;
                case PlanetPlaced _:
                case AddOnPlaced _:
                case PlanetMoved _:
                    cues.Add(FeedbackCue.PlaySound(SoundCue.CardPlace));
                    break;
                case SystemInvaded invaded:
                    var zone = 0;
                    if (view != null && view.Tables.TryGetValue(invaded.Player, out var groups))
                    {
                        var index = groups.ToList().FindIndex(g => g.Cards.Any(c => c.InstanceId == invaded.Group.Cards[0].InstanceId));
                        if (index >= 0) zone = TableGroup.IndexInSystem(groups, index);
                    }
                    cues.Add(FeedbackCue.PlayInvasion(invaded, zone, !context.ReduceMotion));
                    cues.Add(FeedbackCue.PlayMotion(MotionCueKind.Flash, CueTarget.Player, invaded.Victim));
                    cues.Add(FeedbackCue.PlayMotion(MotionCueKind.Shake, CueTarget.Player, invaded.Victim));
                    break;
                case PlanetsSwapped swapped:
                    cues.Add(FeedbackCue.PlaySwap(swapped,
                        DestinationIndex(view, swapped.Player, swapped.Taken),
                        DestinationIndex(view, swapped.Opponent, swapped.Given), !context.ReduceMotion));
                    break;
                case PlanetStolen stolen:
                    var landing = DestinationIndex(view, stolen.Player, stolen.Card);
                    cues.Add(FeedbackCue.PlaySatellite(stolen, landing, !context.ReduceMotion));
                    cues.Add(FeedbackCue.PlayAtPlanetGroup(MotionCueKind.Burst, stolen.Player, stolen.System, landing));
                    cues.Add(FeedbackCue.PlayAtPlanetGroup(MotionCueKind.PlanetGain, stolen.Player, stolen.System, landing, amount: 1));
                    break;
                case CardsDiscarded _:
                    cues.Add(FeedbackCue.PlaySound(SoundCue.CardDiscard));
                    break;
                case ShieldsRaised shields:
                    cues.Add(FeedbackCue.PlaySound(SoundCue.RaiseShields));
                    cues.Add(FeedbackCue.PlayMotion(MotionCueKind.Shield, CueTarget.Table, shields.Action.Target));
                    break;
                case ActionAccepted accepted when accepted.Action.Target == context.Viewer && Hits(accepted.Action.Card.Definition):
                    cues.Add(FeedbackCue.PlayMotion(MotionCueKind.Shake, CueTarget.Screen));
                    cues.Add(FeedbackCue.PlayMotion(MotionCueKind.Burst, CueTarget.Table, context.Viewer));
                    break;
                case PaymentMade payment when payment.Cards.Count > 0:
                    AddPayment(cues, payment, context, taxPayments.Contains(payment));
                    break;
                case TurnStarted turn:
                    var mine = turn.Player == context.Viewer;
                    cues.Add(FeedbackCue.PlaySound(SoundCue.TurnStart, mine ? 1f : OthersTurnStrength));
                    if (mine) cues.Add(FeedbackCue.PlayMotion(MotionCueKind.TurnBanner, CueTarget.Screen, turn.Player));
                    break;
            }
            return cues;
        }

        private static int DestinationIndex(PlayerView view, PlayerId owner, Card card)
        {
            if (view == null || !view.Tables.TryGetValue(owner, out var groups)) return 0;
            var at = groups.ToList().FindIndex(g => g.Cards.Any(c => c.InstanceId == card.InstanceId));
            return at < 0 ? 0 : TableGroup.IndexInSystem(groups, at);
        }

        private static SoundCue SoundOfAction(CardDefinition definition)
        {
            switch (definition.ActionType)
            {
                case ActionType.SystemInvasion: return SoundCue.SystemInvasion;
                case ActionType.SpySatellite: return SoundCue.SpySatellite;
                case ActionType.PlanetSwap: return SoundCue.PlanetSwap;
                case ActionType.Bounty: return SoundCue.Bounty;
                case ActionType.GalacticGala: return SoundCue.GalacticGala;
                default: return SoundCue.CardPlay;
            }
        }

        /// <summary>
        /// Whether an action landing on its target is a hit that shakes the screen the moment it lands: a System Invasion.
        /// A Tax Levy hits when the viewer pays (see <see cref="AddPayment"/>), not when it lands.
        /// </summary>
        private static bool Hits(CardDefinition definition) => definition.ActionType == ActionType.SystemInvasion;

        private static void AddPayment(List<FeedbackCue> cues, PaymentMade payment, FeedbackContext context, bool taxLevy)
        {
            var cash = payment.Cards.Where(c => !c.Definition.IsPlanet).Sum(c => c.Definition.CashValue);
            cues.Add(FeedbackCue.PlaySound(payment.Creditor == context.Viewer ? SoundCue.CrystalsReceived : SoundCue.CrystalsPaid));
            if (cash > 0)
            {
                cues.Add(FeedbackCue.PlayMotion(MotionCueKind.Count, CueTarget.Vault, payment.Payer, amount: -cash));
                cues.Add(FeedbackCue.PlayMotion(MotionCueKind.Count, CueTarget.Vault, payment.Creditor, amount: cash));
                var shownAt = payment.Payer == context.Viewer ? payment.Payer : payment.Creditor;
                cues.Add(FeedbackCue.PlayMotion(MotionCueKind.PopUp, CueTarget.Vault, shownAt,
                    amount: payment.Payer == context.Viewer ? -cash : cash));
            }
            if (payment.Payer == context.Viewer && payment.Cards.Count > 0 && taxLevy)
            {
                // The viewer handing over at least one card of a Tax Levy is the hit; paying nothing, or a Bounty or Galactic Gala, passes quietly.
                cues.Add(FeedbackCue.PlayMotion(MotionCueKind.Shake, CueTarget.Screen));
                cues.Add(FeedbackCue.PlayMotion(MotionCueKind.Burst, CueTarget.Table, context.Viewer));
            }
        }

        /// <summary>
        /// Adds the Complete System sound, flash and glow to the last event that put a Planet into each Planet Group that
        /// <paramref name="view"/> shows complete: the Planet that arrived is what completed it.
        /// </summary>
        private static void AddCompletions(IReadOnlyList<GameEvent> events, PlayerView view, List<List<FeedbackCue>> plan)
        {
            var completing = new Dictionary<PlanetGroup, (int Event, PlayerId Player)>();
            for (var i = 0; i < events.Count; i++)
                foreach (var (player, card) in PlanetsReceived(events[i]))
                {
                    if (!view.Tables.TryGetValue(player, out var groups)) continue;
                    var group = groups.FirstOrDefault(g => g.Cards.Any(c => c.InstanceId == card.InstanceId));
                    if (group != null && group.IsComplete) completing[group] = (i, player);
                }

            foreach (var pair in completing)
            {
                var (index, player) = pair.Value;
                plan[index].Add(FeedbackCue.PlaySound(SoundCue.CompleteSystem));
                var groups = view.Tables[player];
                var at = groups.ToList().IndexOf(pair.Key);
                var zone = TableGroup.IndexInSystem(groups, at);
                var system = pair.Key.System;
                plan[index].Add(FeedbackCue.PlayAtPlanetGroup(MotionCueKind.Flash, player, system, zone));
                plan[index].Add(FeedbackCue.PlayAtPlanetGroup(MotionCueKind.Glow, player, system, zone));
                plan[index].Add(FeedbackCue.PlayAtPlanetGroup(MotionCueKind.Rings, player, system, zone));
                plan[index].Add(FeedbackCue.PlayAtPlanetGroup(MotionCueKind.Burst, player, system, zone));
                // Taking another complete group of a system already counted adds no progress toward three different systems.
                var alreadyCounted = events[index] is SystemInvaded
                    && TableBefore(events, view, player).Any(g => g.System == system && g.IsComplete);
                if (!alreadyCounted)
                    plan[index].Add(FeedbackCue.PlayAtPlanetGroup(MotionCueKind.StarFlight, player, system, zone));
                plan[index].Add(FeedbackCue.PlayTaxUpdate(player, system, zone,
                    PlanetGroup.Tax(TableBefore(events, view, player), system), view.Tax(player, system)));
            }
        }

        /// <summary>
        /// <paramref name="owner"/>'s Planet Groups as they were before <paramref name="events"/>, rebuilt from the Table
        /// <paramref name="view"/> shows after them by taking away every Planet the events put on it, however many, and putting
        /// back every Planet they took from it (see <see cref="PlanetsGiven"/>). A group left with no Planet did not exist yet.
        /// </summary>
        private static IReadOnlyList<PlanetGroup> TableBefore(IReadOnlyList<GameEvent> events, PlayerView view, PlayerId owner)
        {
            var arrived = new HashSet<int>(events.SelectMany(PlanetsReceived).Where(r => r.Player == owner).Select(r => r.Card.InstanceId));
            var groups = view.Tables[owner]
                .Select(g => new PlanetGroup(g.System, g.Cards.Where(c => !arrived.Contains(c.InstanceId)).ToList(),
                    g.SpaceStation, g.OrbitalColony, g.CapturedRoguePlanets))
                .Where(g => g.Cards.Count > 0)
                .ToList();
            foreach (var (_, card, system) in events.SelectMany(PlanetsGiven).Where(r => r.Player == owner))
            {
                var at = RoomFor(groups, system);
                if (at < 0)
                    groups.Add(new PlanetGroup(system, new[] { card }));
                else
                    groups[at] = new PlanetGroup(system, groups[at].Cards.Append(card).ToList(), groups[at].SpaceStation,
                        groups[at].OrbitalColony, groups[at].CapturedRoguePlanets);
            }
            return groups;
        }

        /// <summary>
        /// The group of <paramref name="system"/> a Planet that left the Table most likely left: the one with room for it that
        /// holds the most Planets, since the group it left is the one it filled up; -1 when there is none.
        /// </summary>
        private static int RoomFor(IReadOnlyList<PlanetGroup> groups, StarSystemId system)
        {
            var size = StarSystems.Get(system).Size;
            var at = -1;
            for (var i = 0; i < groups.Count; i++)
                if (groups[i].System == system && groups[i].Cards.Count < size && (at < 0 || groups[i].Cards.Count > groups[at].Cards.Count))
                    at = i;
            return at;
        }

        /// <summary>The Planets an event took off a Table, each with the player whose Table it left and the Star System it left.</summary>
        private static IEnumerable<(PlayerId Player, Card Card, StarSystemId System)> PlanetsGiven(GameEvent gameEvent)
        {
            switch (gameEvent)
            {
                case PlanetStolen stolen:
                    yield return (stolen.Victim, stolen.Card, stolen.System);
                    break;
                case PlanetsSwapped swapped:
                    yield return (swapped.Player, swapped.Given, swapped.GivenFrom);
                    yield return (swapped.Opponent, swapped.Taken, swapped.TakenFrom);
                    break;
            }
        }

        /// <summary>
        /// For each Planet that changed hands in a Planet Swap or Spy Satellite: the Tax update of the groups it left and joined,
        /// when their Tax changed, and a lost star for a Complete System it broke. (The Complete System a Planet completed is
        /// <see cref="AddCompletions"/>'s.)
        /// </summary>
        private static void AddTransfers(IReadOnlyList<GameEvent> events, PlayerView view, List<List<FeedbackCue>> plan)
        {
            for (var i = 0; i < events.Count; i++)
            {
                if (!(events[i] is PlanetsSwapped) && !(events[i] is PlanetStolen)) continue;
                var moves = PlanetsReceived(events[i]).Select(r => (r.Player, r.Card, System: SystemOf(events[i], r.Player), Arrives: true))
                    .Concat(PlanetsGiven(events[i]).Select(g => (g.Player, g.Card, g.System, Arrives: false)))
                    .ToList();
                foreach (var (player, card, system, arrives) in moves)
                {
                    if (!view.Tables.TryGetValue(player, out var groups)) continue;
                    var at = arrives ? groups.ToList().FindIndex(g => g.Cards.Any(c => c.InstanceId == card.InstanceId)) : RoomFor(groups, system);
                    var zone = at < 0 ? 0 : TableGroup.IndexInSystem(groups, at);
                    var before = PlanetGroup.Tax(TableBefore(events, view, player), system);
                    var after = view.Tax(player, system);
                    var covered = plan[i].Any(c => c.Motion == MotionCueKind.TaxUpdate && c.Player == player && c.System == system && c.GroupIndex == zone);
                    if (before != after && !covered)
                        plan[i].Add(FeedbackCue.PlayTaxUpdate(player, system, zone, before, after));
                    if (arrives) continue;
                    var wasCounted = PlanetGroup.CountedCompleteSystems(TableBefore(events, view, player)).Any(g => g.System == system);
                    var isCounted = PlanetGroup.CountedCompleteSystems(groups).Any(g => g.System == system);
                    if (wasCounted && !isCounted)
                        plan[i].Add(FeedbackCue.PlayAtPlanetGroup(MotionCueKind.StarLoss, player, system, zone));
                }
            }
        }

        /// <summary>The Star System a Planet an event put on <paramref name="player"/>'s Table joined.</summary>
        private static StarSystemId SystemOf(GameEvent gameEvent, PlayerId player)
        {
            switch (gameEvent)
            {
                case PlanetStolen stolen: return stolen.System;
                case PlanetsSwapped swapped: return player == swapped.Player ? swapped.TakenFrom : swapped.GivenFrom;
                default: return StarSystemId.Orion;
            }
        }

        /// <summary>The Planets an event put on a Table, each with the player whose Table it joined.</summary>
        private static IEnumerable<(PlayerId Player, Card Card)> PlanetsReceived(GameEvent gameEvent)
        {
            switch (gameEvent)
            {
                case PlanetPlaced placed when placed.System != null:
                    yield return (placed.Player, placed.Card);
                    break;
                case PlanetMoved moved when moved.To != null:
                    yield return (moved.Player, moved.Card);
                    break;
                case RoguePlanetAssigned assigned:
                    yield return (assigned.Player, assigned.Card);
                    break;
                case DualPlanetJoined joined:
                    yield return (joined.Player, joined.Card);
                    break;
                case SystemInvaded invaded:
                    foreach (var card in invaded.Group.Cards) yield return (invaded.Player, card);
                    break;
                case PlanetStolen stolen:
                    yield return (stolen.Player, stolen.Card);
                    break;
                case PlanetsSwapped swapped:
                    yield return (swapped.Player, swapped.Taken);
                    yield return (swapped.Opponent, swapped.Given);
                    break;
                case PaymentMade payment:
                    foreach (var card in payment.Cards.Where(c => c.Definition.IsPlanet))
                        yield return (payment.Creditor, card);
                    break;
            }
        }

        /// <summary>The cues as the screen plays them: Reduce Motion's leave-outs, and AI Players' moves shortened at Fast AI speed.</summary>
        private static IReadOnlyList<FeedbackCue> Finish(List<FeedbackCue> cues, PlayerId? actor, FeedbackContext context)
        {
            var shorten = context.AISpeed == AISpeed.Fast && actor.HasValue && context.IsAI(actor.Value);
            return cues
                .Where(c => !(context.ReduceMotion && IsLeftOutByReduceMotion(c)))
                .Select(c => shorten ? c.WithDurationScale(FastAIDurationScale) : c)
                .ToArray();
        }

        private static bool IsLeftOutByReduceMotion(FeedbackCue cue) =>
            cue.IsMotion && (cue.Motion == MotionCueKind.Shake || cue.Motion == MotionCueKind.Flash
                || cue.Motion == MotionCueKind.Burst || cue.Motion == MotionCueKind.Rings
                || cue.Motion == MotionCueKind.Confetti);

        /// <summary>The player whose move an event is, or null for an event no one moves.</summary>
        private static PlayerId? ActorOf(GameEvent gameEvent)
        {
            switch (gameEvent)
            {
                case CardsDealt e: return e.Player;
                case CardsDrawn e: return e.Player;
                case CardPlayedToVault e: return e.Player;
                case ActionPlayed e: return e.Player;
                case SystemInvaded e: return e.Player;
                case TaxLevied e: return e.Player;
                case PlanetPlaced e: return e.Player;
                case AddOnPlaced e: return e.Player;
                case PlanetMoved e: return e.Player;
                case CardsDiscarded e: return e.Player;
                case ShieldsRaised e: return e.Player;
                case ActionAccepted e: return e.Action.Player;
                case PaymentMade e: return e.Payer;
                case TurnStarted e: return e.Player;
                case PlanetsSwapped e: return e.Player;
                case PlanetStolen e: return e.Player;
                default: return null;
            }
        }
    }
}
