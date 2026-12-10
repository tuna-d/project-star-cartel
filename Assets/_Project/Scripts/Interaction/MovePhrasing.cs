using System;
using System.Collections.Generic;
using System.Linq;
using StarCartel.GameCore;

namespace StarCartel.Interaction
{
    /// <summary>
    /// The one place that turns a move into text for the viewer, in three forms:
    /// <list type="bullet">
    /// <item><description><see cref="PhrasedMove.Tag"/>, the Last Move Tag on a Comm Pod: "CHARGED YOU 5◆", "PLACED ORION", "BANKED 3◆".</description></item>
    /// <item><description><see cref="PhrasedMove.RecapLine"/>, a line of the Turn Recap: "Vex · Bounty → you · you paid 3◆", "Nyra · placed Orion".</description></item>
    /// <item><description><see cref="BeforeAfter"/>, the Action Summary's line of what an action against the viewer changed: "Your Vault 7◆ → 2◆".</description></item>
    /// </list>
    /// and the winner screen's line of how the game was won (<see cref="WinningMove"/>).
    /// Everything is built from the events the viewer may see (Event filtering): the events are filtered with
    /// <see cref="GameEvent.SeenBy"/> here, whatever the caller passes, and the text only ever names cards that are public
    /// (those played, paid or taken); cards drawn are counted, never named. Without a viewer (the Spectator View) every
    /// event is seen as it happened and no player is "you".
    /// </summary>
    /// <remarks>
    /// A move is one play and all that came of it: it starts at the event of the card played (<see cref="CardPlayedToVault"/>,
    /// <see cref="ActionPlayed"/>, <see cref="TaxLevied"/>, <see cref="PlanetPlaced"/>, <see cref="PlanetMoved"/>,
    /// <see cref="AddOnPlaced"/>) and takes the events that follow (the target's shields, the payments, the Planets that
    /// changed hands) up to the next play or the end of the turn. The events may be given in several batches, as long as
    /// each call gets every event of its moves so far: a payment that came in a later batch than its Bounty lands on the
    /// Bounty's line.
    /// </remarks>
    public sealed class MovePhrasing
    {
        private readonly PlayerId? _viewer;
        private readonly IReadOnlyList<string> _names;
        private readonly Func<PaymentMade, bool> _timedOut;

        /// <summary>
        /// Phrases for <paramref name="viewer"/> (null in the Spectator View), naming players by <paramref name="names"/> in seat
        /// order. A payment <paramref name="timedOut"/> says that the Turn Timer ran out.
        /// </summary>
        public MovePhrasing(PlayerId? viewer, IReadOnlyList<string> names, Func<PaymentMade, bool> timedOut = null)
        {
            _viewer = viewer;
            _names = names;
            _timedOut = timedOut;
        }

        // --- the three forms ---

        /// <summary>
        /// The moves among <paramref name="events"/>, in the order they were made, each with its Last Move Tag and its Turn
        /// Recap line. A player's own moves are included; the Turn Recap leaves the viewer's out by <see cref="PhrasedMove.Player"/>.
        /// </summary>
        public IReadOnlyList<PhrasedMove> MovesOf(IEnumerable<GameEvent> events) =>
            Segments(events).Where(s => s.Move != null).Select(s => Phrase(s.Move)).ToArray();

        /// <summary>The moves and reshuffles to consider for the Turn Recap, in event order.</summary>
        internal IEnumerable<PhrasedMove> RecapEntries(IEnumerable<GameEvent> events)
        {
            foreach (var segment in Segments(events))
            {
                if (segment.Move != null) yield return Phrase(segment.Move);
                else if (segment.Reshuffle != null)
                    yield return new PhrasedMove(null, new GameEvent[] { segment.Reshuffle }, null,
                        "The Played Pile was reshuffled into the deck");
            }
        }

        /// <summary>
        /// The Last Move Tag each player shows after <paramref name="events"/>: that of their latest resolved move.
        /// </summary>
        public IReadOnlyDictionary<PlayerId, string> LastMoveTags(IEnumerable<GameEvent> events) => LastMoveTags(events, int.MaxValue);

        /// <summary>
        /// The Last Move Tags after the first <paramref name="played"/> of <paramref name="events"/> have played on the screen. A move
        /// that transfers a Planet or a System waits for the transfer or cancellation to play. A charge describes the demand as played.
        /// </summary>
        public IReadOnlyDictionary<PlayerId, string> LastMoveTags(IEnumerable<GameEvent> events, int played) =>
            LastMoveTagsWithSequence(events, played).ToDictionary(pair => pair.Key, pair => pair.Value.Text);

        // The event position distinguishes consecutive moves with identical wording.
        internal IReadOnlyDictionary<PlayerId, SequencedTag> LastMoveTagsWithSequence(IEnumerable<GameEvent> events, int played)
        {
            var tags = new Dictionary<PlayerId, SequencedTag>();
            foreach (var segment in Segments(events))
            {
                if (segment.Start >= played) break;
                var move = segment.Move;
                if (move == null) continue;
                var offset = TagEventOffset(move);
                if (offset < 0 || offset >= played - segment.Start) continue;
                tags[move.Player] = new SequencedTag(Phrase(move).Tag, segment.Start + offset);
            }
            return tags;
        }

        private static int TagEventOffset(Move move)
        {
            if (!(move.Events[0] is ActionPlayed action)) return 0;
            switch (action.Card.Definition.ActionType)
            {
                case ActionType.SpySatellite:
                case ActionType.PlanetSwap:
                case ActionType.SystemInvasion:
                    return move.Events.FindIndex(e => e is PlanetStolen || e is PlanetsSwapped || e is SystemInvaded || e is ActionCancelled);
                case ActionType.WarpJump:
                    return Math.Max(0, move.Events.FindIndex(e => e is CardsDrawn));
                default:
                    return 0;
            }
        }

        /// <summary>
        /// What <paramref name="gameEvent"/>, an action against the viewer, changed for the viewer: the figures of
        /// <paramref name="before"/> and <paramref name="after"/> it, taken around the command that made it. A payment
        /// "Your Vault 7◆ → 2◆" (and "Your Draco 2/2 → 1/2" for a Planet given), a steal "Your Andromeda 3/3 → 2/3 · Vex's 1/3 → 2/3",
        /// a Planet Swap both of the viewer's groups on one line, a System Invasion "Your Systems 2 → 1". Null for an event
        /// that is not against the viewer, or that changed none of these figures.
        /// </summary>
        public string BeforeAfter(GameEvent gameEvent, TableFigures before, TableFigures after)
        {
            if (_viewer == null) return null;
            var viewer = _viewer.Value;
            var parts = new List<string>();

            switch (gameEvent)
            {
                case PaymentMade payment when payment.Payer == viewer:
                    if (before.VaultOf(viewer) != after.VaultOf(viewer))
                        parts.Add($"Your Vault {Crystals.Format(before.VaultOf(viewer))} → {Crystals.Format(after.VaultOf(viewer))}");
                    foreach (var system in StarSystems.All)
                        parts.AddRange(GroupChanges("Your " + system.Name, viewer, system.Id, before, after));
                    break;
                case PlanetStolen stolen when stolen.Victim == viewer:
                    parts.AddRange(GroupChanges("Your " + Notifications.System(stolen.System), viewer, stolen.System, before, after));
                    parts.AddRange(GroupChanges(Name(stolen.Player) + "'s", stolen.Player, stolen.System, before, after));
                    break;
                case PlanetsSwapped swapped when swapped.Opponent == viewer:
                    foreach (var system in new[] { swapped.TakenFrom, swapped.GivenFrom }.Distinct())
                        parts.AddRange(GroupChanges("Your " + Notifications.System(system), viewer, system, before, after));
                    break;
                case SystemInvaded invaded when invaded.Victim == viewer:
                    if (before.CompleteSystemsOf(viewer) != after.CompleteSystemsOf(viewer))
                        parts.Add($"Your Systems {before.CompleteSystemsOf(viewer)} → {after.CompleteSystemsOf(viewer)}");
                    break;
            }
            return parts.Count == 0 ? null : string.Join(" · ", parts);
        }

        /// <summary>
        /// "Your Andromeda 3/3 → 2/3" for each Planet Group of <paramref name="system"/> that <paramref name="player"/> gained or
        /// lost Planets in between. Groups that did not change drop out; one that appeared or vanished counts 0 on the other side.
        /// </summary>
        private static IEnumerable<string> GroupChanges(string label, PlayerId player, StarSystemId system, TableFigures before, TableFigures after)
        {
            var was = before.GroupsIn(player, system).ToList();
            var now = after.GroupsIn(player, system).ToList();
            foreach (var size in was.ToArray())
                if (now.Remove(size)) was.Remove(size);

            var systemSize = StarSystems.Get(system).Size;
            for (var i = 0; i < Math.Max(was.Count, now.Count); i++)
                yield return $"{label} {(i < was.Count ? was[i] : 0)}/{systemSize} → {(i < now.Count ? now[i] : 0)}/{systemSize}";
        }

        // --- grouping events into moves ---

        private sealed class Move
        {
            public PlayerId Player;
            public readonly List<GameEvent> Events = new List<GameEvent>();
        }

        /// <summary>A move or reshuffle and its position in the event stream.</summary>
        private readonly struct Segment
        {
            public Move Move { get; }
            public DrawPileReshuffled Reshuffle { get; }

            /// <summary>The position, among the events given, of the event that opened the move.</summary>
            public int Start { get; }

            public Segment(Move move, int start, DrawPileReshuffled reshuffle = null)
            {
                Move = move;
                Start = start;
                Reshuffle = reshuffle;
            }
        }

        private List<Segment> Segments(IEnumerable<GameEvent> events)
        {
            var segments = new List<Segment>();
            Move current = null;
            var position = -1;
            foreach (var raw in events)
            {
                position++;
                var gameEvent = _viewer is PlayerId viewer ? raw.SeenBy(viewer) : raw;
                if (gameEvent is TurnStarted || gameEvent is TurnEnded)
                {
                    current = null;
                }
                else if (OpenedBy(gameEvent) is PlayerId player)
                {
                    current = new Move { Player = player };
                    current.Events.Add(gameEvent);
                    segments.Add(new Segment(current, position));
                }
                else
                {
                    if (gameEvent is DrawPileReshuffled reshuffle)
                        segments.Add(new Segment(null, position, reshuffle));
                    current?.Events.Add(gameEvent);
                }
            }
            return segments;
        }

        /// <summary>The player whose move <paramref name="gameEvent"/> opens, or null when it does not open one.</summary>
        private static PlayerId? OpenedBy(GameEvent gameEvent)
        {
            switch (gameEvent)
            {
                case CardPlayedToVault vault: return vault.Player;
                case ActionPlayed action: return action.Player;
                case TaxLevied levy: return levy.Player;
                case PlanetPlaced placed: return placed.Player;
                case PlanetMoved moved: return moved.Player;
                case AddOnPlaced addOn: return addOn.Player;
                default: return null;
            }
        }

        // --- phrasing one move ---

        private PhrasedMove Phrase(Move move)
        {
            var (tag, line) = TagAndLine(move);
            return new PhrasedMove(move.Player, move.Events.ToArray(), tag, line);
        }

        private (string Tag, string Line) TagAndLine(Move move)
        {
            var actor = Name(move.Player);
            switch (move.Events[0])
            {
                case CardPlayedToVault vault:
                    var value = Crystals.Format(vault.Card.Definition.CashValue);
                    return ($"BANKED {value}", $"{actor} · put {value} in the Vault");
                case PlanetPlaced placed when placed.System == null:
                    return ("PLACED A ROGUE PLANET", $"{actor} · placed a Rogue Planet, unassigned");
                case PlanetPlaced placed when placed.Card.Definition.Kind == CardKind.RoguePlanet:
                    var system = Notifications.System(placed.System.Value);
                    return ($"PLACED A ROGUE PLANET IN {Upper(system)}", $"{actor} · placed a Rogue Planet in {system}");
                case PlanetPlaced placed:
                    return ($"PLACED {Upper(Notifications.System(placed.System.Value))}", $"{actor} · placed {Notifications.System(placed.System.Value)}");
                case PlanetMoved moved:
                    var to = moved.To == null ? "unassigned" : Notifications.System(moved.To.Value);
                    var movedTag = moved.To == null ? "UNASSIGNED A ROGUE PLANET" : $"MOVED A PLANET TO {Upper(to)}";
                    return (movedTag, $"{actor} · moved {Notifications.CardName(moved.Card)} to {to}");
                case AddOnPlaced addOn:
                    var addOnName = Notifications.CardName(addOn.Card);
                    var addOnSystem = Notifications.System(addOn.System);
                    return ($"PLACED {Upper(addOnName)} ON {Upper(addOnSystem)}", $"{actor} · placed {addOnName} on {addOnSystem}");
                case TaxLevied levy:
                    return TaxLevy(move, levy);
                case ActionPlayed action:
                    return Action(move, action);
                default:
                    return (null, null);
            }
        }

        private (string Tag, string Line) Action(Move move, ActionPlayed played)
        {
            var actor = Name(move.Player);
            var card = played.Card;
            var name = Notifications.CardName(card);

            switch (card.Definition.ActionType)
            {
                case ActionType.WarpJump:
                    var drawn = move.Events.OfType<CardsDrawn>().Where(d => d.Player == move.Player).Sum(d => d.Count);
                    var draw = $"drew {drawn} {(drawn == 1 ? "card" : "cards")}";
                    return (drawn == 0 ? "PLAYED WARP JUMP" : Upper(draw), drawn == 0 ? $"{actor} · played {name}" : $"{actor} · {draw}");
                case ActionType.GalacticGala:
                    var galaAmount = Crystals.Format(CoreInfo.GalacticGalaAmount);
                    return ($"CHARGED EVERYONE {galaAmount}", $"{actor} · {name} · {galaAmount} each{GroupDemandResults(move)}");
                case ActionType.Bounty:
                case ActionType.SpySatellite:
                case ActionType.PlanetSwap:
                case ActionType.SystemInvasion:
                    var action = ActionOf(move, card);
                    if (action == null) return ($"PLAYED {Upper(name)}", $"{actor} · {name}");
                    var result = ResultAgainst(move, action);
                    return (TargetedTag(move, action, name),
                        $"{actor} · {name} → {Who(action.Target, false)}{(result == null ? "" : " · " + result)}");
                default:
                    return ($"PLAYED {Upper(name)}", $"{actor} · played {name}");
            }
        }

        private (string Tag, string Line) TaxLevy(Move move, TaxLevied levy)
        {
            var actor = Name(move.Player);
            var name = Notifications.CardName(levy.Levy);
            var system = Notifications.System(levy.System);
            var doubleTaxes = levy.DoubleTaxes?.Count ?? 0;
            var amount = Crystals.Format(levy.Amount);
            var recapAmount = amount + (doubleTaxes switch
            {
                0 => "",
                1 => " (Double Tax)",
                _ => $" ({doubleTaxes} Double Taxes)"
            });

            if (levy.Levy.Definition.Kind != CardKind.UniversalTaxLevy)
                return ($"CHARGED {Upper(system)} TAX", $"{actor} · {name} · {system} {recapAmount} each{GroupDemandResults(move)}");

            var action = ActionOf(move, levy.Levy);
            if (action == null) return ($"CHARGED {Upper(system)} TAX", $"{actor} · {name} · {system} {recapAmount}");
            var result = ResultAgainst(move, action);
            return ($"CHARGED {Who(action.Target, true)} {amount} IN {Upper(system)} TAX",
                $"{actor} · {name} → {Who(action.Target, false)} · {system} {recapAmount}{(result == null ? "" : " · " + result)}");
        }

        private string TargetedTag(Move move, TargetedAction action, string name)
        {
            if (action.Card.Definition.ActionType == ActionType.Bounty)
                return $"CHARGED {Who(action.Target, true)} {Crystals.Format(action.Amount)}";

            var owner = action.Target == _viewer ? "YOUR" : $"{Who(action.Target, true)}'S";
            foreach (var gameEvent in move.Events)
            {
                switch (gameEvent)
                {
                    case PlanetStolen stolen:
                        return $"STOLE {owner} {PlanetTagName(stolen.Card, stolen.System)}";
                    case PlanetsSwapped swapped:
                        return $"SWAPPED FOR {owner} {PlanetTagName(swapped.Taken, swapped.TakenFrom)}";
                    case SystemInvaded invaded:
                        return $"TOOK {owner} {Upper(Notifications.System(invaded.Group.System))} SYSTEM";
                }
            }
            return $"PLAYED {Upper(name)} ON {Who(action.Target, true)}";
        }

        private static string PlanetTagName(Card card, StarSystemId system) =>
            card.Definition.Kind == CardKind.RoguePlanet ? "ROGUE PLANET" : Upper(Notifications.System(system));

        /// <summary>The action <paramref name="card"/> put to its target, from the first event of the move that carries it; null before any does.</summary>
        private static TargetedAction ActionOf(Move move, Card card) =>
            move.Events.Select(ActionIn).FirstOrDefault(a => a != null && a.Card.InstanceId == card.InstanceId);

        private static TargetedAction ActionIn(GameEvent gameEvent)
        {
            switch (gameEvent)
            {
                case ShieldDecisionRequired e: return e.Action;
                case ShieldsRaised e: return e.Action;
                case ActionAccepted e: return e.Action;
                case ActionCancelled e: return e.Action;
                default: return null;
            }
        }

        /// <summary>Whether the move targeted the viewer or took a payment, Planet or Complete System from them.</summary>
        internal static bool IsAgainst(PhrasedMove move, PlayerId viewer) =>
            move.Events.Any(gameEvent => gameEvent is PaymentRequired required
                ? required.Payer == viewer
                : TakenFrom(gameEvent) == viewer || ActionIn(gameEvent)?.Target == viewer);

        /// <summary>The player an event takes something from: the payer of a payment, the victim of a steal, a swap or an invasion; null for any other event.</summary>
        internal static PlayerId? TakenFrom(GameEvent gameEvent) =>
            gameEvent is PaymentMade paid ? paid.Payer : PlanetTakenFrom(gameEvent);

        /// <summary>The player whose Planet or Complete System an event takes: the victim of a steal, a swap or an invasion; null for any other event.</summary>
        internal static PlayerId? PlanetTakenFrom(GameEvent gameEvent)
        {
            switch (gameEvent)
            {
                case PlanetStolen stolen: return stolen.Victim;
                case PlanetsSwapped swapped: return swapped.Opponent;
                case SystemInvaded invaded: return invaded.Victim;
                default: return null;
            }
        }

        /// <summary>
        /// What came of <paramref name="action"/> against its one target, so far: blocked by shields, what was paid, what was
        /// taken, or for a demand not yet paid what it charges; null for a Planet action still waiting on its target.
        /// </summary>
        private string ResultAgainst(Move move, TargetedAction action)
        {
            if (move.Events.OfType<ActionCancelled>().Any(c => c.Action.Card.InstanceId == action.Card.InstanceId && c.Action.Target == action.Target))
                return "shielded";

            switch (action.Card.Definition.ActionType)
            {
                case ActionType.SpySatellite:
                    return move.Events.OfType<PlanetStolen>().Select(s => $"took {Notifications.System(s.System)}").FirstOrDefault();
                case ActionType.PlanetSwap:
                    return move.Events.OfType<PlanetsSwapped>()
                        .Select(s => $"took {Notifications.System(s.TakenFrom)} for {Notifications.System(s.GivenFrom)}").FirstOrDefault();
                case ActionType.SystemInvasion:
                    return move.Events.OfType<SystemInvaded>().Select(s => $"took {Notifications.System(s.Group.System)}").FirstOrDefault();
            }

            var payment = move.Events.OfType<PaymentMade>().FirstOrDefault(p => p.Payer == action.Target);
            if (payment != null) return Paid(payment);
            // A Tax Levy shows its own amount in the line already.
            return action.Card.Definition.Kind == CardKind.Action ? $"charged {Crystals.Format(action.Amount)}" : null;
        }

        /// <summary>Who shielded their charge and what the viewer paid for a move aimed at every opponent.</summary>
        private string GroupDemandResults(Move move)
        {
            var results = new List<string>();
            foreach (var gameEvent in move.Events)
            {
                if (gameEvent is ActionCancelled cancelled)
                    results.Add($"{Who(cancelled.Action.Target, false)} shielded");
                else if (gameEvent is PaymentMade payment && payment.Payer == _viewer)
                    results.Add(Paid(payment));
            }
            return results.Count == 0 ? "" : " · " + string.Join(" · ", results);
        }

        /// <summary>"you paid 3◆", "Korr paid 3◆ and gave Lyra", "you had nothing to pay": what a payer handed over.</summary>
        private string Paid(PaymentMade payment)
        {
            var payer = Who(payment.Payer, false);
            if (payment.Cards.Count == 0) return $"{payer} had nothing to pay";

            var given = ActionSummaries.AssetsGiven(payment, payer);
            if (payment.EmptiedVault)
            {
                var owner = payment.Payer == _viewer ? "your" : $"{payer}'s";
                given += $", emptying {owner} Vault";
            }
            return given + Notifications.TimedOutSuffix(_timedOut != null && _timedOut(payment));
        }

        // --- the winner line ---

        /// <summary>
        /// The line of the winner screen that tells how the game was won: "You completed Draco", "Ada won with Spy Satellite on
        /// your Lyra", "You completed Orion with Vex's payment". <paramref name="events"/> are those of the winning batch and
        /// <paramref name="receipts"/> the public transfers kept from before, while the receiver was placing a Planet;
        /// <paramref name="completeSystems"/> are the winner's Complete Systems. Null when no event names how it was won.
        /// </summary>
        public string WinningMove(PlayerId winner, IReadOnlyList<GameEvent> events, IEnumerable<GameEvent> receipts,
            IReadOnlyList<PlanetGroup> completeSystems)
        {
            var subject = winner == _viewer ? "You" : Name(winner);
            string Possessive(PlayerId player) => player == _viewer ? "your" : $"{Name(player)}'s";
            string Completed(StarSystemId system) => $"{subject} completed {Notifications.System(system)}";
            string WonWith(string action, PlayerId target, StarSystemId system) =>
                $"{subject} won with {action} on {Possessive(target)} {Notifications.System(system)}";

            var assignment = events.OfType<RoguePlanetAssigned>().LastOrDefault(e => e.Player == winner);
            var received = assignment?.ReceivedPlanet;
            foreach (var gameEvent in receipts.Concat(events).Reverse())
            {
                switch (gameEvent)
                {
                    case PlanetStolen steal when steal.Player == winner && (received == null || steal.Card == received):
                        return WonWith("Spy Satellite", steal.Victim, steal.System);
                    case PlanetsSwapped swap when swap.Player == winner && (received == null || swap.Taken == received):
                        return WonWith("Planet Swap", swap.Opponent, swap.TakenFrom);
                    case PlanetsSwapped swap when swap.Opponent == winner && (received == null || swap.Given == received):
                        return WonWith("Planet Swap", swap.Player, swap.GivenFrom);
                    case SystemInvaded invasion when invasion.Player == winner:
                        return WonWith("System Invasion", invasion.Victim, invasion.Group.System);
                    case PaymentMade payment when payment.Creditor == winner:
                        var group = completeSystems.FirstOrDefault(g => received != null
                            ? payment.Cards.Contains(received) && g.Cards.Contains(received)
                            : g.Cards.Any(payment.Cards.Contains));
                        if (group != null) return $"{Completed(group.System)} with {Possessive(payment.Payer)} payment";
                        break;
                    case PlanetMoved move when move.Player == winner && move.To.HasValue:
                        return Completed(move.To.Value);
                    case PlanetPlaced placement when placement.Player == winner && placement.System.HasValue:
                        return Completed(placement.System.Value);
                }
            }
            return assignment != null ? Completed(assignment.System) : null;
        }

        // --- names ---

        private string Name(PlayerId player) => _names[player.Index];

        /// <summary>The viewer as "you" ("YOU" in a tag), anyone else by name (in capitals in a tag).</summary>
        private string Who(PlayerId player, bool tag) =>
            player == _viewer ? (tag ? "YOU" : "you") : tag ? Upper(Name(player)) : Name(player);

        private static string Upper(string text) => text.ToUpperInvariant();
    }
    /// <summary>A Last Move Tag's text and the position of the event it was phrased at, which tells consecutive moves with identical wording apart.</summary>
    internal readonly struct SequencedTag
    {
        public string Text { get; }
        public int Sequence { get; }

        public SequencedTag(string text, int sequence)
        {
            Text = text;
            Sequence = sequence;
        }
    }
}
