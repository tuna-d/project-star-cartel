using System;
using System.Collections.Generic;
using System.Linq;

namespace StarCartel.GameCore
{
    /// <summary>
    /// The rules engine (ADR-0001): players submit <see cref="Command"/>s to <see cref="Execute"/>, which returns the
    /// resulting <see cref="GameEvent"/>s, or a rejection that leaves the state untouched.
    /// </summary>
    public sealed class Game
    {
        private readonly IRandom _random;
        private readonly List<List<Card>> _hands = new List<List<Card>>();
        private readonly List<Card> _drawPile = new List<Card>(); // the top card is the last element
        private readonly List<Card> _playedPile = new List<Card>();
        private readonly List<List<Card>> _vaults = new List<List<Card>>();
        private readonly List<Table> _tables = new List<Table>();
        private int _playsThisTurn;
        private readonly GameSummary _summary;

        /// <summary>
        /// The public Game Summary numbers, in seat order. Each read builds a new list from the game as it stands, so a list already read is a
        /// snapshot that later moves do not change; read it when it is shown, not on every frame.
        /// </summary>
        public IReadOnlyList<GameSummaryRow> Summary => Enumerable.Range(0, PlayerCount)
            .Select(i => _summary.Row(i, _tables[i].DistinctCompleteSystemCount(), VaultValue(i))).ToArray();

        /// <summary>The action being resolved, once for each target still to be asked for a <see cref="ShieldDecision"/>, in order.</summary>
        private readonly Queue<TargetedAction> _actionsToResolve = new Queue<TargetedAction>();

        /// <summary>The Planets just received whose receiver is still to be asked for a <see cref="RoguePlanetDecision"/>, in order (see <see cref="PlayerView.ReceivedPlanets"/>).</summary>
        private readonly Queue<RoguePlanetDecision> _receivedPlanets = new Queue<RoguePlanetDecision>();

        public int PlayerCount => _hands.Count;
        public PlayerId ActivePlayer { get; private set; }
        public PendingDecision PendingDecision { get; private set; }

        /// <summary>How the game ended and who won, or null while it is running. Once set, every command is rejected.</summary>
        public GameOutcome Outcome { get; private set; }

        /// <summary>Events of the deal and the first turn start, which both happen during creation.</summary>
        public IReadOnlyList<GameEvent> InitialEvents { get; }

        /// <summary><see cref="InitialEvents"/> as <paramref name="viewer"/> may see them (see <see cref="GameEvent.SeenBy"/>).</summary>
        public IReadOnlyList<GameEvent> InitialEventsFor(PlayerId viewer) => InitialEvents.Select(e => e.SeenBy(viewer)).ToArray();

        /// <param name="orderedDeck">The draw pile, index 0 on top.</param>
        private Game(int playerCount, IReadOnlyList<Card> orderedDeck, IRandom random, int startingPlayer)
        {
            if (startingPlayer < 0 || startingPlayer >= playerCount)
                throw new ArgumentOutOfRangeException(nameof(startingPlayer), startingPlayer, "The Starting Player must be a seat in this game.");
            _random = random ?? throw new ArgumentNullException(nameof(random));
            for (var i = 0; i < playerCount; i++)
            {
                _hands.Add(new List<Card>());
                _vaults.Add(new List<Card>());
                _tables.Add(new Table());
            }
            for (var i = orderedDeck.Count - 1; i >= 0; i--) _drawPile.Add(orderedDeck[i]);

            var events = new List<GameEvent>();
            Deal(events);
            ActivePlayer = new PlayerId(startingPlayer);
            StartTurn(events);
            InitialEvents = events;
            _summary = new GameSummary(playerCount);
            _summary.Record(events);
        }

        /// <summary>Creates a game with the full deck, shuffled by a random source seeded with <paramref name="seed"/>.</summary>
        /// <param name="startingPlayer">The seat taking the first turn, drawing normally after the unchanged deal.</param>
        public static Game Create(int playerCount, ulong seed, int startingPlayer = 0)
        {
            ValidatePlayerCount(playerCount);
            var random = new Pcg32(seed);
            // Ids are handed out before the shuffle, so a card's id says nothing about where it lay in the draw pile.
            var deck = DeckFactory.CreateDeck().Select((definition, i) => new Card(i, definition)).ToList();
            deck.Shuffle(random);
            return new Game(playerCount, deck, random, startingPlayer);
        }

        /// <summary>
        /// Creates a game from an explicitly ordered deck (index 0 is the top of the draw pile), each card's id being its
        /// index. Intended for tests.
        /// </summary>
        /// <param name="startingPlayer">The seat taking the first turn; the deal still starts with seat 0.</param>
        public static Game Create(int playerCount, IReadOnlyList<CardDefinition> orderedDeck, IRandom random, int startingPlayer = 0)
        {
            ValidatePlayerCount(playerCount);
            if (orderedDeck == null) throw new ArgumentNullException(nameof(orderedDeck));
            return new Game(playerCount, orderedDeck.Select((definition, i) => new Card(i, definition)).ToArray(), random, startingPlayer);
        }

        /// <summary>
        /// Builds a possible game from what <paramref name="view"/> shows and nothing else (ADR-0003): everything the view
        /// shows is as it is, and the cards it does not show, the full deck minus every card it shows, are dealt at
        /// random into the opponents' hands, as many as each holds, and the draw pile. The game plays on from there,
        /// drawing randomness from <paramref name="random"/>, which deals first. Since the view is the only input, the
        /// possible game cannot leak hidden information. The view must come from a game of the full deck, in any order.
        /// </summary>
        /// <exception cref="ArgumentException">The view shows cards the full deck cannot account for.</exception>
        public static Game Determinize(PlayerView view, IRandom random)
        {
            if (view == null) throw new ArgumentNullException(nameof(view));
            if (random == null) throw new ArgumentNullException(nameof(random));

            var unseen = UnseenCards(view);
            unseen.Shuffle(random);
            return new Game(view, unseen, random);
        }

        /// <summary>
        /// The full deck minus every card <paramref name="view"/> shows. A card's id says nothing about its definition
        /// (see <see cref="Create(int, ulong, int)"/>), so the ids no shown card has go to the definitions no shown card has,
        /// both in deck factory order.
        /// </summary>
        private static List<Card> UnseenCards(PlayerView view)
        {
            var shown = view.ShownCards.ToList();

            var unseenDefinitions = DeckFactory.CreateDeck().ToList();
            foreach (var card in shown)
            {
                var index = unseenDefinitions.FindIndex(d => d.Id == card.Definition.Id);
                if (index < 0) throw new ArgumentException($"{card} is not a card of the full deck, or more copies of it are shown than it has.", nameof(view));
                unseenDefinitions.RemoveAt(index);
            }
            var shownIds = new HashSet<int>(shown.Select(c => c.InstanceId));
            var unseenIds = Enumerable.Range(0, CoreInfo.TotalCardCount).Where(id => !shownIds.Contains(id)).ToList();

            var unseenCount = view.OpponentHandSizes.Values.Sum() + view.DrawPileSize;
            if (unseenIds.Count != unseenDefinitions.Count || unseenIds.Count != unseenCount)
                throw new ArgumentException($"The view hides {unseenCount} cards, but {unseenDefinitions.Count} of the full deck are not shown.", nameof(view));
            return unseenIds.Select((id, i) => new Card(id, unseenDefinitions[i])).ToList();
        }

        public static int CardsToDrawAtTurnStart(int handSize) =>
            handSize == 0 ? CoreInfo.CardsDrawnWithEmptyHand : CoreInfo.CardsDrawnPerTurn;

        public GameResult Execute(Command command)
        {
            if (command == null) throw new ArgumentNullException(nameof(command));
            if (Outcome != null) return GameResult.Reject($"The game is over ({Outcome}).");
            if (!IsSeated(command.Player)) return GameResult.Reject($"{command.Player} is not in this game.");

            var result = Dispatch(command);
            if (!result.Accepted) return result;

            var ended = CheckForWinner(command.Player) ?? CheckForDeckExhaustion();
            var completed = ended == null ? result : GameResult.Accept(result.Events.Append(ended).ToArray());
            _summary.Record(completed.Events);
            return completed;
        }

        private GameResult Dispatch(Command command)
        {
            switch (command)
            {
                case EndTurn endTurn: return ExecuteEndTurn(endTurn);
                case DiscardCards discard: return ExecuteDiscard(discard);
                case PlayToVault play: return ExecutePlayToVault(play);
                case PlayAction play: return ExecutePlayAction(play);
                case PlayTaxLevy play: return ExecutePlayTaxLevy(play);
                case PlaySpySatellite play: return ExecutePlaySpySatellite(play);
                case PlayPlanetSwap play: return ExecutePlayPlanetSwap(play);
                case PlaySystemInvasion play: return ExecutePlaySystemInvasion(play);
                case PlacePlanet place: return ExecutePlacePlanet(place);
                case MovePlanet move: return ExecuteMovePlanet(move);
                case PlaceAddOn place: return ExecutePlaceAddOn(place);
                case PlayRaiseShields raise: return ExecutePlayRaiseShields(raise);
                case DeclineShields decline: return ExecuteDeclineShields(decline);
                case PayDebt pay: return ExecutePayDebt(pay);
                case PlaceReceivedPlanet place: return ExecutePlaceReceivedPlanet(place);
                default: return GameResult.Reject($"{command.GetType().Name} is not supported.");
            }
        }

        public PlayerView ViewFor(PlayerId viewer)
        {
            if (!IsSeated(viewer)) throw new ArgumentOutOfRangeException(nameof(viewer), viewer, "Player is not in this game.");

            var opponentHandSizes = new Dictionary<PlayerId, int>();
            var tables = new Dictionary<PlayerId, IReadOnlyList<PlanetGroup>>();
            var unassignedRoguePlanets = new Dictionary<PlayerId, IReadOnlyList<Card>>();
            var vaults = new Dictionary<PlayerId, IReadOnlyList<Card>>();
            for (var i = 0; i < PlayerCount; i++)
            {
                var player = new PlayerId(i);
                if (i != viewer.Index) opponentHandSizes[player] = _hands[i].Count;
                tables[player] = _tables[i].Snapshot();
                unassignedRoguePlanets[player] = _tables[i].UnassignedRoguePlanets.ToArray();
                vaults[player] = _vaults[i].ToArray();
            }

            return new PlayerView(viewer, _hands[viewer.Index].ToArray(), opponentHandSizes, tables, unassignedRoguePlanets, vaults,
                _drawPile.Count, _playedPile.ToArray(), ActivePlayer, _playsThisTurn, PendingDecision, _actionsToResolve.ToArray(), _receivedPlanets.ToArray(), Outcome);
        }

        /// <summary>
        /// What the player a decision waits on may do now (ADR-0001), so the UI, the AI and the simulation offer only moves
        /// <see cref="Execute"/> accepts. Every command it lists is accepted; a payment or discard accepts any valid choice
        /// of the cards it names. Nothing once the game is over.
        /// </summary>
        public LegalMoves LegalMoves()
        {
            if (Outcome != null) return GameCore.LegalMoves.None;
            var player = PendingDecision?.Player ?? ActivePlayer;
            switch (PendingDecision)
            {
                case DiscardDecision discard:
                    return GameCore.LegalMoves.OfDiscard(player, new DiscardChoice(_hands[player.Index].ToArray(), discard.Count));
                case PaymentDecision payment:
                    return GameCore.LegalMoves.OfPayment(player, PaymentChoiceFor(player, payment.Amount));
                case ShieldDecision shield:
                    // On their own turn a Raise Shields uses one of the player's plays.
                    var raiseShieldsPlays = player != ActivePlayer || _playsThisTurn < CoreInfo.MaxPlaysPerTurn
                        ? _hands[player.Index].Where(c => c.Definition.ActionType == ActionType.RaiseShields)
                            .Select(c => (c, (Command)new PlayRaiseShields(player, c.InstanceId))).ToArray()
                        : new (Card, Command)[0];
                    // Declining a demand that stands asks its target to pay, unless they have nothing to pay with (see TakeEffect).
                    var payable = PayableCards(player);
                    var paymentOnDecline = !shield.ActionIsCancelled && DemandsPayment(shield.Action) && payable.Count > 0
                        ? PaymentChoiceFor(player, shield.Action.Amount)
                        : null;
                    return GameCore.LegalMoves.OfShieldDecision(player, raiseShieldsPlays, new DeclineShields(player), paymentOnDecline);
                case RoguePlanetDecision _:
                    return GameCore.LegalMoves.OfCommands(player, new (Card, Command)[0],
                        new Command[] { new PlaceReceivedPlanet(player, true), new PlaceReceivedPlanet(player, false) });
                default:
                    return GameCore.LegalMoves.OfCommands(player, CardPlays(player), TableMoves(player));
            }
        }

        private static readonly StarSystemId[] AllSystems = StarSystems.All.Select(s => s.Id).ToArray();

        private static IEnumerable<StarSystemId> SystemsFor(CardDefinition planet) => AllSystems.Where(planet.FitsIn);

        /// <summary>
        /// Ending the turn, and, while the player has plays left this turn, moving each Wildcard Planet on their table to
        /// each other Star System it may go to, except a captured Rogue Planet (ADR-0004), and each wildcard Rogue Planet
        /// between its Planet Group and unassigned.
        /// </summary>
        private List<Command> TableMoves(PlayerId player)
        {
            var moves = new List<Command>();
            if (!IsEndTurnBlockedByHandLimit(player)) moves.Add(new EndTurn(player));
            if (_playsThisTurn >= CoreInfo.MaxPlaysPerTurn) return moves;
            var table = _tables[player.Index];
            foreach (var group in table.Snapshot())
                foreach (var card in group.Cards.Where(group.IsWildcard))
                {
                    moves.AddRange(DestinationsFor(table, card).Where(s => s != group.System)
                        .Select(s => new MovePlanet(player, card.InstanceId, s)));
                    if (card.Definition.Kind == CardKind.RoguePlanet) moves.Add(new MovePlanet(player, card.InstanceId, null));
                }
            foreach (var card in table.UnassignedRoguePlanets)
                moves.AddRange(DestinationsFor(table, card).Select(s => new MovePlanet(player, card.InstanceId, s)));
            return moves;
        }

        /// <summary>
        /// The Star Systems a Planet may be placed or moved in on <paramref name="table"/>: those it fits, and for a Rogue
        /// Planet only those where a Planet has room for it (see <see cref="Table.CanTakeRoguePlanet"/>).
        /// </summary>
        private static IEnumerable<StarSystemId> DestinationsFor(Table table, Card planet) =>
            planet.Definition.Kind == CardKind.RoguePlanet
                ? AllSystems.Where(table.CanTakeRoguePlanet)
                : SystemsFor(planet.Definition);

        /// <summary>Every play of every card in the player's hand, while they have plays left this turn.</summary>
        private List<(Card, Command)> CardPlays(PlayerId player)
        {
            var plays = new List<(Card, Command)>();
            if (_playsThisTurn >= CoreInfo.MaxPlaysPerTurn) return plays;
            foreach (var card in _hands[player.Index])
            {
                if (card.Definition.CanBePlayedAsCash) plays.Add((card, new PlayToVault(player, card.InstanceId)));
                plays.AddRange(PlaysForEffect(player, card).Select(play => (card, play)));
            }
            return plays;
        }

        /// <summary>The plays of a card other than putting it in the Vault.</summary>
        private IEnumerable<Command> PlaysForEffect(PlayerId player, Card card)
        {
            var id = card.InstanceId;
            var definition = card.Definition;
            var table = _tables[player.Index];
            var opponents = OpponentsInSeatOrder(player).ToArray();
            if (definition.IsPlanet) return PlanetPlacements(player, card);
            switch (definition.Kind)
            {
                case CardKind.RegionalTaxLevy:
                    return TaxLevies(player, card, definition.Systems, new PlayerId?[] { null });
                case CardKind.UniversalTaxLevy:
                    return TaxLevies(player, card, AllSystems, opponents.Select(p => (PlayerId?)p));
            }

            var opponentsMovablePlanets = opponents.SelectMany(MovablePlanets);
            switch (definition.ActionType)
            {
                case ActionType.WarpJump:
                case ActionType.GalacticGala:
                    return new[] { new PlayAction(player, id) };
                case ActionType.Bounty:
                    return opponents.Select(p => new PlayAction(player, id, p));
                case ActionType.SpySatellite:
                    return opponentsMovablePlanets.Select(planet => new PlaySpySatellite(player, id, planet.InstanceId));
                case ActionType.PlanetSwap:
                    return GivablePlanets(player).SelectMany(given =>
                        opponentsMovablePlanets.Select(taken => new PlayPlanetSwap(player, id, given.InstanceId, taken.InstanceId)));
                case ActionType.SystemInvasion:
                    // Naming any Planet of a Complete System takes all of it.
                    return opponents.SelectMany(p => _tables[p.Index].Snapshot()).Where(g => g.IsComplete)
                        .SelectMany(g => g.Cards).Select(planet => new PlaySystemInvasion(player, id, planet.InstanceId));
                case ActionType.SpaceStation:
                case ActionType.OrbitalColony:
                    return AllSystems.Where(s => table.CanPlaceAddOn(card, s)).Select(s => new PlaceAddOn(player, id, s));
                default:
                    // Double Tax goes with a Tax Levy, Raise Shields answers an action.
                    return new Command[0];
            }
        }

        /// <summary>
        /// The placements of a Planet from the hand: in each Star System it may go to (see <see cref="DestinationsFor"/>),
        /// for a Planet or Dual Planet also on an Unassigned Rogue Planet where its Planet Group has room, and for a
        /// Rogue Planet also unassigned (ADR-0004).
        /// </summary>
        private IEnumerable<Command> PlanetPlacements(PlayerId player, Card planet)
        {
            var table = _tables[player.Index];
            var id = planet.InstanceId;
            foreach (var system in DestinationsFor(table, planet))
            {
                yield return new PlacePlanet(player, id, system);
                if (planet.Definition.Kind != CardKind.RoguePlanet && table.CanPlaceOnRoguePlanet(system))
                    yield return new PlacePlanet(player, id, system, true);
            }
            if (planet.Definition.Kind == CardKind.RoguePlanet) yield return new PlacePlanet(player, id, null);
        }

        /// <summary>
        /// A Tax Levy for each Star System the player has Tax in and each target, with as many Double Taxes from the hand
        /// as the plays left allow (none, one, two ...). Double Taxes are alike, so each count names the first ones in hand.
        /// </summary>
        private IEnumerable<Command> TaxLevies(PlayerId player, Card levy, IEnumerable<StarSystemId> systems, IEnumerable<PlayerId?> targets)
        {
            var doubleTaxes = _hands[player.Index].Where(c => c.Definition.ActionType == ActionType.DoubleTax).Select(c => c.InstanceId).ToArray();
            var maxDoubleTaxes = Math.Min(doubleTaxes.Length, CoreInfo.MaxPlaysPerTurn - _playsThisTurn - 1);
            return from system in systems.Where(s => _tables[player.Index].Tax(s) > 0)
                from target in targets
                from count in Enumerable.Range(0, maxDoubleTaxes + 1)
                select new PlayTaxLevy(player, levy.InstanceId, system, target, doubleTaxes.Take(count).ToArray());
        }

        /// <summary>
        /// The Planets on the player's table outside Complete Systems, which Spy Satellite and Planet Swap can move; never
        /// a Rogue Planet, which is not taken on its own (ADR-0004).
        /// </summary>
        private IEnumerable<Card> MovablePlanets(PlayerId player) =>
            _tables[player.Index].Cards.Where(c => CheckTakeableAlone(player, c) == null);

        /// <summary>
        /// The Planets on the player's table Planet Swap can give: the movable ones, and those of the player's own Complete
        /// Systems unless the system carries an add-on. Never a Rogue Planet (ADR-0004).
        /// </summary>
        private IEnumerable<Card> GivablePlanets(PlayerId player) =>
            _tables[player.Index].Cards.Where(c => CheckGivable(player, c) == null);

        /// <summary>
        /// A copy of the game in its current state that plays on independently, drawing randomness from
        /// <paramref name="random"/>. For the test that tries every legal move.
        /// </summary>
        internal Game Copy(IRandom random) => new Game(this, random);

        /// <summary>
        /// The player's view after a proposed Planet move, or null if it is illegal. Runs the normal command on a copy;
        /// neither this game's state nor its random source changes.
        /// </summary>
        public PlayerView PreviewPlanetMove(MovePlanet command)
        {
            var preview = Copy(new Pcg32(0));
            return preview.Execute(command).Accepted ? preview.ViewFor(command.Player) : null;
        }

        private Game(Game original, IRandom random)
        {
            _random = random ?? throw new ArgumentNullException(nameof(random));
            foreach (var hand in original._hands) _hands.Add(new List<Card>(hand));
            foreach (var vault in original._vaults) _vaults.Add(new List<Card>(vault));
            foreach (var table in original._tables) _tables.Add(table.Copy());
            _drawPile.AddRange(original._drawPile);
            _playedPile.AddRange(original._playedPile);
            _playsThisTurn = original._playsThisTurn;
            foreach (var action in original._actionsToResolve) _actionsToResolve.Enqueue(action);
            foreach (var received in original._receivedPlanets) _receivedPlanets.Enqueue(received);
            ActivePlayer = original.ActivePlayer;
            PendingDecision = original.PendingDecision;
            Outcome = original.Outcome;
            InitialEvents = original.InitialEvents;
            _summary = original._summary.Copy();
        }

        /// <summary>A game where <paramref name="view"/> shows it and the <paramref name="unseen"/> cards are dealt, in order, into the opponents' hands and then the draw pile.</summary>
        private Game(PlayerView view, IReadOnlyList<Card> unseen, IRandom random)
        {
            _random = random;
            var next = 0;
            var playerCount = view.OpponentHandSizes.Count + 1;
            for (var i = 0; i < playerCount; i++)
            {
                var player = new PlayerId(i);
                var hand = player == view.Viewer ? view.Hand : unseen.Skip(next).Take(view.OpponentHandSizes[player]).ToArray();
                if (player != view.Viewer) next += hand.Count;
                _hands.Add(new List<Card>(hand));
                _vaults.Add(new List<Card>(view.Vaults[player]));
                _tables.Add(Table.FromSnapshot(view.Tables[player], view.UnassignedRoguePlanets[player]));
            }
            _drawPile.AddRange(unseen.Skip(next));
            _playedPile.AddRange(view.PlayedPile);
            _playsThisTurn = view.PlaysThisTurn;
            foreach (var action in view.ActionsToResolve) _actionsToResolve.Enqueue(action);
            foreach (var received in view.ReceivedPlanets) _receivedPlanets.Enqueue(received);
            ActivePlayer = view.ActivePlayer;
            PendingDecision = view.PendingDecision;
            Outcome = view.Outcome;
            InitialEvents = new GameEvent[0];
            _summary = new GameSummary(playerCount);
        }

        /// <summary>
        /// Every card in the game with the zone it is in: hands, the draw pile and Played Pile, Vaults, tables (add-ons and
        /// Unassigned Rogue Planets included). For the simulation test's card accounting.
        /// </summary>
        internal IEnumerable<(string Zone, Card Card)> CardLocations()
        {
            for (var i = 0; i < PlayerCount; i++)
            {
                var player = new PlayerId(i);
                foreach (var card in _hands[i]) yield return ($"{player} hand", card);
                foreach (var card in _vaults[i]) yield return ($"{player} Vault", card);
                foreach (var card in _tables[i].Cards.Concat(_tables[i].AddOns)) yield return ($"{player} table", card);
            }
            foreach (var card in _drawPile) yield return ("draw pile", card);
            foreach (var card in _playedPile) yield return ("Played Pile", card);
        }

        private static void ValidatePlayerCount(int playerCount)
        {
            if (playerCount < CoreInfo.MinPlayers || playerCount > CoreInfo.MaxPlayers)
                throw new ArgumentOutOfRangeException(nameof(playerCount), playerCount,
                    $"A game needs {CoreInfo.MinPlayers}-{CoreInfo.MaxPlayers} players.");
        }

        private bool IsSeated(PlayerId player) => player.Index >= 0 && player.Index < PlayerCount;

        /// <summary>
        /// Runs after every accepted command. Checks every player, not only the one who acted, starting with the acting
        /// player and going round the table, so the actor wins a tie. Returns the game-ending event, or null.
        /// </summary>
        private GameEnded CheckForWinner(PlayerId actor)
        {
            for (var offset = 0; offset < PlayerCount; offset++)
            {
                var index = (actor.Index + offset) % PlayerCount;
                if (HasWon(index)) return End(new[] { new PlayerId(index) }, GameEnding.ThreeCompleteSystems);
            }
            return null;
        }

        /// <summary>
        /// Runs after every accepted command nobody won with. Once the draw pile, the Played Pile and every hand are
        /// empty and no decision waits, nobody can draw or play again: the most Complete Systems win, then the highest
        /// Vault value, and players level on both share a Tie. Returns the game-ending event, or null.
        /// </summary>
        private GameEnded CheckForDeckExhaustion()
        {
            if (_drawPile.Count > 0 || _playedPile.Count > 0 || PendingDecision != null || _hands.Any(h => h.Count > 0))
                return null;

            var standings = Enumerable.Range(0, PlayerCount)
                .Select(i => (Player: new PlayerId(i), Systems: _tables[i].DistinctCompleteSystemCount(),
                    Vault: VaultValue(i)))
                .ToList();
            var best = standings.OrderByDescending(s => s.Systems).ThenByDescending(s => s.Vault).First();
            var leaders = standings.Where(s => s.Systems == best.Systems).ToArray();
            var winners = leaders.Where(s => s.Vault == best.Vault).Select(s => s.Player).ToArray();
            return End(winners, GameEnding.DeckExhaustion, wonByVault: winners.Length == 1 && leaders.Length > 1);
        }

        private GameEnded End(IReadOnlyList<PlayerId> winners, GameEnding ending, bool wonByVault = false)
        {
            Outcome = new GameOutcome(winners, ending, wonByVault);
            return new GameEnded(Outcome);
        }

        private bool HasWon(int index) => _tables[index].DistinctCompleteSystemCount() >= CoreInfo.CompleteSystemsToWin;

        private int VaultValue(int index) => _vaults[index].Sum(c => c.Definition.CashValue);

        private bool AnyoneHasWon() => Enumerable.Range(0, PlayerCount).Any(HasWon);

        /// <summary>The Hand limit (ADR 0007): a player with plays left and more than the limit in hand may not end their turn.</summary>
        private bool IsEndTurnBlockedByHandLimit(PlayerId player) =>
            _playsThisTurn < CoreInfo.MaxPlaysPerTurn && _hands[player.Index].Count > CoreInfo.MaxHandSizeAtTurnEnd;

        /// <summary>
        /// While <paramref name="player"/> may not end their turn because of the Hand limit (ADR 0007), how many more cards
        /// they have to play first: the cards over the limit, or the plays they have left when those are fewer. 0 when
        /// they may end the turn, when it is not their turn, while a decision is pending and once the game is over.
        /// </summary>
        public int CardsToPlayBeforeEndingTurn(PlayerId player)
        {
            if (Outcome != null || PendingDecision != null || player != ActivePlayer || !IsEndTurnBlockedByHandLimit(player)) return 0;
            return Math.Min(_hands[player.Index].Count - CoreInfo.MaxHandSizeAtTurnEnd, CoreInfo.MaxPlaysPerTurn - _playsThisTurn);
        }

        private GameResult ExecuteEndTurn(EndTurn command)
        {
            var rejection = CheckIsActingOnOwnTurn(command.Player);
            if (rejection != null) return rejection;
            if (!command.Forced && IsEndTurnBlockedByHandLimit(command.Player))
                return GameResult.Reject($"Play cards first: you have {_hands[command.Player.Index].Count} cards, more than {CoreInfo.MaxHandSizeAtTurnEnd}, and plays left.");

            var events = new List<GameEvent>();
            var excess = _hands[command.Player.Index].Count - CoreInfo.MaxHandSizeAtTurnEnd;
            if (excess > 0)
            {
                PendingDecision = new DiscardDecision(command.Player, excess);
                events.Add(new DiscardRequired(command.Player, excess));
            }
            else
            {
                PassTurn(events);
            }
            return GameResult.Accept(events);
        }

        private GameResult ExecuteDiscard(DiscardCards command)
        {
            if (!(PendingDecision is DiscardDecision decision)) return GameResult.Reject("No discard is pending.");
            if (command.Player != decision.Player) return GameResult.Reject("It is not your decision.");
            if (command.CardIds == null || command.CardIds.Count != decision.Count)
                return GameResult.Reject($"You must discard exactly {decision.Count} cards.");

            var hand = _hands[command.Player.Index];
            var chosen = new List<Card>();
            foreach (var id in command.CardIds)
            {
                var card = hand.FirstOrDefault(c => c.InstanceId == id);
                if (card == null) return GameResult.Reject($"Card {id} is not in your hand.");
                if (chosen.Contains(card)) return GameResult.Reject($"Card {id} was chosen more than once.");
                chosen.Add(card);
            }

            foreach (var card in chosen) hand.Remove(card);
            _playedPile.AddRange(chosen);
            PendingDecision = null;

            var events = new List<GameEvent> { new CardsDiscarded(command.Player, chosen) };
            PassTurn(events);
            return GameResult.Accept(events);
        }

        private GameResult ExecutePlayToVault(PlayToVault command)
        {
            var rejection = CheckCanPlay(command.Player, command.CardId, out var card);
            if (rejection != null) return rejection;
            if (!card.Definition.CanBePlayedAsCash) return GameResult.Reject($"{card} cannot be played as cash.");

            _hands[command.Player.Index].Remove(card);
            _vaults[command.Player.Index].Add(card);
            _playsThisTurn++;
            return GameResult.Accept(new GameEvent[] { new CardPlayedToVault(command.Player, card) });
        }

        private GameResult ExecutePlayAction(PlayAction command)
        {
            var rejection = CheckCanPlay(command.Player, command.CardId, out var card);
            if (rejection != null) return rejection;
            rejection = CheckActionTarget(command, card);
            if (rejection != null) return rejection;

            // The card goes to the Played Pile before its effect, so a Warp Jump that empties the draw pile can be reshuffled back in.
            PlayToPlayedPile(command.Player, card);

            var events = new List<GameEvent> { new ActionPlayed(command.Player, card) };
            switch (card.Definition.ActionType)
            {
                case ActionType.WarpJump:
                    Draw(command.Player, CoreInfo.CardsDrawnByWarpJump, events);
                    break;
                case ActionType.Bounty:
                    _actionsToResolve.Enqueue(TargetedAction.Demand(command.Player, command.Target.Value, card, CoreInfo.BountyAmount));
                    ContinueResolving(events);
                    break;
                case ActionType.GalacticGala:
                    foreach (var payer in OpponentsInSeatOrder(command.Player))
                        _actionsToResolve.Enqueue(TargetedAction.Demand(command.Player, payer, card, CoreInfo.GalacticGalaAmount));
                    ContinueResolving(events);
                    break;
            }
            return GameResult.Accept(events);
        }

        /// <summary>Checks that the card is a playable action and names a target exactly when it needs one; returns the rejection, or null.</summary>
        private GameResult CheckActionTarget(PlayAction command, Card card)
        {
            switch (card.Definition.ActionType)
            {
                case ActionType.WarpJump:
                case ActionType.GalacticGala:
                    return command.Target == null ? null : GameResult.Reject($"{card} does not take a target.");
                case ActionType.Bounty:
                    return CheckOpponentTarget(command.Player, command.Target, card);
                case ActionType.DoubleTax:
                    return GameResult.Reject($"{card} can only be played together with a Tax Levy.");
                case ActionType.SpySatellite:
                case ActionType.PlanetSwap:
                    return GameResult.Reject($"{card} must be played naming the Planets it moves.");
                case ActionType.SystemInvasion:
                    return GameResult.Reject($"{card} must be played naming the Complete System it takes.");
                case ActionType.RaiseShields:
                    return GameResult.Reject($"{card} can only be played in answer to an action played against you.");
                default:
                    return GameResult.Reject($"{card} cannot be played as an action.");
            }
        }

        /// <summary>Checks that <paramref name="target"/> names a seated player other than <paramref name="player"/>; returns the rejection, or null.</summary>
        private GameResult CheckOpponentTarget(PlayerId player, PlayerId? target, Card card)
        {
            if (target == null) return GameResult.Reject($"{card} needs a target player.");
            if (!IsSeated(target.Value)) return GameResult.Reject($"{target.Value} is not in this game.");
            return target.Value == player ? GameResult.Reject($"You cannot target yourself with {card}.") : null;
        }

        private IEnumerable<PlayerId> OpponentsInSeatOrder(PlayerId player) =>
            Enumerable.Range(1, PlayerCount - 1).Select(offset => new PlayerId((player.Index + offset) % PlayerCount));

        private GameResult ExecutePlayTaxLevy(PlayTaxLevy command)
        {
            var rejection = CheckCanPlay(command.Player, command.CardId, out var levy);
            if (rejection != null) return rejection;
            IEnumerable<PlayerId> payers;
            switch (levy.Definition.Kind)
            {
                case CardKind.RegionalTaxLevy:
                    if (!levy.Definition.Systems.Contains(command.System))
                        return GameResult.Reject($"{levy} does not name {command.System}.");
                    if (command.Target != null) return GameResult.Reject($"{levy} charges every opponent and takes no target.");
                    payers = OpponentsInSeatOrder(command.Player);
                    break;
                case CardKind.UniversalTaxLevy:
                    rejection = CheckOpponentTarget(command.Player, command.Target, levy);
                    if (rejection != null) return rejection;
                    payers = new[] { command.Target.Value };
                    break;
                default:
                    return GameResult.Reject($"{levy} is not a Tax Levy.");
            }

            rejection = CheckDoubleTaxes(command.Player, command.DoubleTaxCardIds, out var doubleTaxes);
            if (rejection != null) return rejection;
            if (_playsThisTurn + 1 + doubleTaxes.Count > CoreInfo.MaxPlaysPerTurn)
                return GameResult.Reject($"The Tax Levy and each Double Tax use a play; you have {CoreInfo.MaxPlaysPerTurn - _playsThisTurn} left.");

            var tax = _tables[command.Player.Index].Tax(command.System);
            if (tax == 0) return GameResult.Reject($"You own no Planets in {command.System}.");

            foreach (var card in doubleTaxes.Prepend(levy)) PlayToPlayedPile(command.Player, card);

            var amount = PlayTaxLevy.Amount(tax, doubleTaxes.Count);
            foreach (var payer in payers)
                _actionsToResolve.Enqueue(TargetedAction.Demand(command.Player, payer, levy, amount, doubleTaxes));

            var events = new List<GameEvent> { new TaxLevied(command.Player, levy, doubleTaxes, command.System, amount) };
            ContinueResolving(events);
            return GameResult.Accept(events);
        }

        /// <summary>Checks that every id names a distinct Double Tax in the player's hand; returns the rejection, or null.</summary>
        private GameResult CheckDoubleTaxes(PlayerId player, IReadOnlyList<int> cardIds, out List<Card> doubleTaxes)
        {
            doubleTaxes = new List<Card>();
            foreach (var id in cardIds)
            {
                var card = _hands[player.Index].FirstOrDefault(c => c.InstanceId == id);
                if (card == null) return GameResult.Reject($"Card {id} is not in your hand.");
                if (card.Definition.ActionType != ActionType.DoubleTax) return GameResult.Reject($"{card} is not a Double Tax.");
                if (doubleTaxes.Contains(card)) return GameResult.Reject($"Card {id} was chosen more than once.");
                doubleTaxes.Add(card);
            }
            return null;
        }

        private GameResult ExecutePayDebt(PayDebt command)
        {
            if (!(PendingDecision is PaymentDecision decision)) return GameResult.Reject("No payment is pending.");
            if (command.Player != decision.Player) return GameResult.Reject("It is not your decision.");
            if (command.CardIds == null) return GameResult.Reject("Choose the cards to pay with.");

            var payable = PayableCards(command.Player);
            var chosen = new List<Card>();
            foreach (var id in command.CardIds)
            {
                var card = payable.FirstOrDefault(c => c.InstanceId == id);
                if (card == null) return GameResult.Reject($"Card {id} is not in your Vault or on your table, or cannot be used to pay.");
                if (chosen.Contains(card)) return GameResult.Reject($"Card {id} was chosen more than once.");
                chosen.Add(card);
            }
            if (!new PaymentChoice(payable, decision.Amount).Accepts(chosen))
                return GameResult.Reject($"Pay at least {decision.Amount}◆, or everything you can pay with.");

            // Orbital Colonies leave the table first, then Space Stations, then Planets, so no chosen add-on is reported
            // as moving to the payer's Vault on its way to the creditor.
            var addOnsMoved = new List<GameEvent>();
            var systemsLeft = new Dictionary<Card, StarSystemId>();
            var vault = _vaults[command.Player.Index];
            var vaultSize = vault.Count;
            foreach (var card in chosen.OrderBy(TableRemovalOrder))
                if (!vault.Remove(card)) systemsLeft[card] = RemoveFromTable(command.Player, card, addOnsMoved);

            var vaultCards = chosen.Where(card => !systemsLeft.ContainsKey(card)).ToArray();
            var events = new List<GameEvent>
            {
                new PaymentMade(command.Player, decision.Creditor, chosen,
                    vaultCards: vaultCards, emptiedVault: vaultSize > 0 && vaultCards.Length == vaultSize)
            };
            events.AddRange(addOnsMoved);
            foreach (var card in chosen)
            {
                if (card.Definition.IsPlanet) HandOver(decision.Creditor, card, systemsLeft[card], events);
                else _vaults[decision.Creditor.Index].Add(card);
            }

            PendingDecision = null;
            ContinueResolving(events);
            return GameResult.Accept(events);
        }

        private GameResult ExecutePlaceReceivedPlanet(PlaceReceivedPlanet command)
        {
            if (!(PendingDecision is RoguePlanetDecision decision)) return GameResult.Reject("No received Planet is waiting to be placed.");
            if (command.Player != decision.Player) return GameResult.Reject("It is not your decision.");

            PendingDecision = null;
            var events = new List<GameEvent>();
            if (command.OnUnassignedRoguePlanet)
                events.Add(new RoguePlanetAssigned(command.Player, decision.System,
                    _tables[command.Player.Index].AssignRoguePlanet(decision.Planet), decision.Planet));
            ContinueResolving(events);
            return GameResult.Accept(events);
        }

        private GameResult ExecutePlaySpySatellite(PlaySpySatellite command)
        {
            var rejection = CheckCanPlay(command.Player, command.CardId, out var card);
            if (rejection != null) return rejection;
            if (card.Definition.ActionType != ActionType.SpySatellite) return GameResult.Reject($"{card} is not a Spy Satellite.");
            rejection = CheckOpponentsMovablePlanet(command.Player, command.PlanetId, out var victim, out var planet);
            if (rejection != null) return rejection;

            return PlayAgainst(TargetedAction.AgainstPlanet(command.Player, victim, card, planet));
        }

        private GameResult ExecutePlayPlanetSwap(PlayPlanetSwap command)
        {
            var rejection = CheckCanPlay(command.Player, command.CardId, out var card);
            if (rejection != null) return rejection;
            if (card.Definition.ActionType != ActionType.PlanetSwap) return GameResult.Reject($"{card} is not a Planet Swap.");
            rejection = CheckGivablePlanet(command.Player, command.GivenPlanetId, out var given);
            if (rejection != null) return rejection;
            rejection = CheckOpponentsMovablePlanet(command.Player, command.TakenPlanetId, out var opponent, out var taken);
            if (rejection != null) return rejection;

            return PlayAgainst(TargetedAction.AgainstPlanet(command.Player, opponent, card, taken, given));
        }

        private GameResult ExecutePlaySystemInvasion(PlaySystemInvasion command)
        {
            var rejection = CheckCanPlay(command.Player, command.CardId, out var card);
            if (rejection != null) return rejection;
            if (card.Definition.ActionType != ActionType.SystemInvasion) return GameResult.Reject($"{card} is not a System Invasion.");
            rejection = CheckOnOpponentsTable(command.Player, command.PlanetId, out var victim, out var planet);
            if (rejection != null) return rejection;
            if (!_tables[victim.Index].IsInCompleteSystem(planet)) return GameResult.Reject($"{planet} is not in a Complete System.");

            return PlayAgainst(TargetedAction.AgainstPlanet(command.Player, victim, card, planet));
        }

        /// <summary>Plays the card of an action against one player and asks them for a <see cref="ShieldDecision"/>.</summary>
        private GameResult PlayAgainst(TargetedAction action)
        {
            PlayToPlayedPile(action.Player, action.Card);
            _actionsToResolve.Enqueue(action);
            var events = new List<GameEvent> { new ActionPlayed(action.Player, action.Card) };
            ContinueResolving(events);
            return GameResult.Accept(events);
        }

        private GameResult ExecutePlayRaiseShields(PlayRaiseShields command)
        {
            var rejection = CheckShieldDecision(command.Player, out var decision);
            if (rejection != null) return rejection;
            var card = _hands[command.Player.Index].FirstOrDefault(c => c.InstanceId == command.CardId);
            if (card == null) return GameResult.Reject($"Card {command.CardId} is not in your hand.");
            if (card.Definition.ActionType != ActionType.RaiseShields) return GameResult.Reject($"{card} is not a Raise Shields.");

            // Answering on someone else's turn uses no play; answering in a chain on your own turn does.
            if (command.Player != ActivePlayer)
            {
                MoveHandCardToPlayedPile(command.Player, card);
            }
            else
            {
                rejection = CheckHasPlaysLeft();
                if (rejection != null) return rejection;
                PlayToPlayedPile(command.Player, card);
            }

            var next = new ShieldDecision(decision.Action, decision.Shields.Append(card).ToArray());
            PendingDecision = next;
            return GameResult.Accept(new GameEvent[]
            {
                new ShieldsRaised(command.Player, card, decision.Action),
                new ShieldDecisionRequired(next.Player, next.Action),
            });
        }

        private GameResult ExecuteDeclineShields(DeclineShields command)
        {
            var rejection = CheckShieldDecision(command.Player, out var decision);
            if (rejection != null) return rejection;

            PendingDecision = null;
            var events = new List<GameEvent>();
            if (decision.ActionIsCancelled)
            {
                events.Add(new ActionCancelled(decision.Action, decision.Shields));
                ContinueResolving(events);
            }
            else
            {
                events.Add(new ActionAccepted(decision.Action, decision.Shields));
                TakeEffect(decision.Action, events);
            }
            return GameResult.Accept(events);
        }

        /// <summary>Checks that a <see cref="ShieldDecision"/> is pending and is the player's to answer; returns the rejection, or null.</summary>
        private GameResult CheckShieldDecision(PlayerId player, out ShieldDecision decision)
        {
            decision = PendingDecision as ShieldDecision;
            if (decision == null) return GameResult.Reject("No action is waiting for Raise Shields.");
            return player == decision.Player ? null : GameResult.Reject("It is not your decision.");
        }

        /// <summary>Carries out an action its target accepted, then carries on resolving (see <see cref="ContinueResolving"/>).</summary>
        private void TakeEffect(TargetedAction action, List<GameEvent> events)
        {
            var target = action.Target;
            switch (action.Card.Definition.ActionType)
            {
                case ActionType.SpySatellite:
                {
                    var from = _tables[target.Index].SystemOf(action.Planet);
                    events.Add(new PlanetStolen(action.Player, target, action.Planet, from));
                    RemoveFromTable(target, action.Planet, events);
                    HandOver(action.Player, action.Planet, from, events);
                    break;
                }
                case ActionType.PlanetSwap:
                {
                    var givenFrom = _tables[action.Player.Index].SystemOf(action.GivenPlanet);
                    var takenFrom = _tables[target.Index].SystemOf(action.Planet);
                    events.Add(new PlanetsSwapped(action.Player, target, action.GivenPlanet, givenFrom, action.Planet, takenFrom));
                    RemoveFromTable(action.Player, action.GivenPlanet, events);
                    RemoveFromTable(target, action.Planet, events);
                    HandOver(action.Player, action.Planet, takenFrom, events);
                    HandOver(target, action.GivenPlanet, givenFrom, events);
                    break;
                }
                case ActionType.SystemInvasion:
                {
                    var completeSystem = _tables[target.Index].TakeCompleteSystem(action.Planet);
                    _tables[action.Player.Index].AddCompleteSystem(completeSystem);
                    events.Add(new SystemInvaded(action.Player, target, completeSystem));
                    break;
                }
                default:
                    // Bounty, Galactic Gala and Tax Levies demand Crystals; a payer with nothing payable pays nothing.
                    if (PayableCards(target).Count > 0)
                    {
                        PendingDecision = new PaymentDecision(target, action.Player, action.Amount);
                        events.Add(new PaymentRequired(target, action.Player, action.Amount));
                        return;
                    }
                    // With nothing payable, any card left on the Table is a Rogue Planet.
                    events.Add(new PaymentMade(target, action.Player, new Card[0], _tables[target.Index].Cards.Any()));
                    break;
            }
            ContinueResolving(events);
        }

        /// <summary>
        /// Checks that the card is a Planet on the table of an opponent of <paramref name="player"/> that Spy Satellite and
        /// Planet Swap can move (see <see cref="CheckTakeableAlone"/>); returns the rejection, or null.
        /// </summary>
        private GameResult CheckOpponentsMovablePlanet(PlayerId player, int planetId, out PlayerId owner, out Card planet) =>
            CheckOnOpponentsTable(player, planetId, out owner, out planet) ?? CheckTakeableAlone(owner, planet);

        /// <summary>Checks that the card is a Planet on the table of an opponent of <paramref name="player"/>; returns the rejection, or null.</summary>
        private GameResult CheckOnOpponentsTable(PlayerId player, int planetId, out PlayerId owner, out Card planet)
        {
            foreach (var opponent in OpponentsInSeatOrder(player))
            {
                planet = _tables[opponent.Index].Find(planetId)?.card;
                if (planet == null) continue;
                owner = opponent;
                return null;
            }
            owner = default;
            planet = null;
            return GameResult.Reject($"Card {planetId} is not on an opponent's table.");
        }

        /// <summary>Checks that the card is a Planet on the owner's table that Planet Swap can give; returns the rejection, or null.</summary>
        private GameResult CheckGivablePlanet(PlayerId owner, int planetId, out Card planet)
        {
            planet = _tables[owner.Index].Find(planetId)?.card;
            return planet == null ? GameResult.Reject($"Card {planetId} is not on {owner}'s table.") : CheckGivable(owner, planet);
        }

        /// <summary>
        /// Checks that a Planet on the owner's table can be given with Planet Swap: not a Rogue Planet (ADR-0004), and
        /// outside a Complete System or in one without an add-on; returns the rejection, or null.
        /// </summary>
        private GameResult CheckGivable(PlayerId owner, Card planet) => CheckMovable(owner, planet, allowCompleteSystemWithoutAddOn: true);

        /// <summary>
        /// Checks that a Planet on the owner's table can change hands on its own: it is outside a Complete System and is
        /// not a Rogue Planet (ADR-0004); returns the rejection, or null.
        /// </summary>
        private GameResult CheckTakeableAlone(PlayerId owner, Card planet) => CheckMovable(owner, planet, allowCompleteSystemWithoutAddOn: false);

        /// <summary>
        /// The one place that decides whether a Planet on the owner's table may move: never a Rogue Planet (ADR-0004), and
        /// never out of a Complete System, except, when <paramref name="allowCompleteSystemWithoutAddOn"/>, out of one
        /// that carries no add-on; returns the rejection, or null.
        /// </summary>
        private GameResult CheckMovable(PlayerId owner, Card planet, bool allowCompleteSystemWithoutAddOn)
        {
            if (planet.Definition.Kind == CardKind.RoguePlanet) return GameResult.Reject($"{planet} is a Rogue Planet, which never changes hands on its own.");
            var table = _tables[owner.Index];
            if (!table.IsInCompleteSystem(planet)) return null;
            if (!allowCompleteSystemWithoutAddOn) return GameResult.Reject($"{planet} is in a Complete System.");
            return table.IsInCompleteSystemWithAddOn(planet) ? GameResult.Reject($"{planet} is in a Complete System with an add-on.") : null;
        }

        /// <summary>
        /// Gives a Planet that left another table to <paramref name="receiver"/>: it joins the Star System it was in,
        /// <paramref name="from"/>, without anyone choosing (ADR-0004), starting a new Planet Group when the receiver's is
        /// complete. A Dual Planet's new owner may move it later, using a play. The receiver is asked later whether to
        /// place it on an Unassigned Rogue Planet (see <see cref="ContinueResolving"/>).
        /// </summary>
        private void HandOver(PlayerId receiver, Card planet, StarSystemId from, List<GameEvent> events)
        {
            _tables[receiver.Index].Place(planet, from);
            if (planet.Definition.Kind == CardKind.DualPlanet) events.Add(new DualPlanetJoined(receiver, planet, from));
            _receivedPlanets.Enqueue(new RoguePlanetDecision(receiver, planet, from));
        }

        /// <summary>
        /// Carries on resolving the card being played: asks the receiver of each Planet just received, in turn, whether to
        /// place it on an Unassigned Rogue Planet, as long as its Planet Group has room and they have one (ADR-0004); then
        /// opens a <see cref="ShieldDecision"/> for the action's next target. Once someone has won, nobody is asked
        /// anything more and the game ends with no decision open.
        /// </summary>
        private void ContinueResolving(List<GameEvent> events)
        {
            if (AnyoneHasWon())
            {
                _receivedPlanets.Clear();
                _actionsToResolve.Clear();
            }
            while (_receivedPlanets.Count > 0)
            {
                var received = _receivedPlanets.Dequeue();
                if (!_tables[received.Player.Index].CanAssignRoguePlanetTo(received.Planet)) continue;
                PendingDecision = received;
                events.Add(new RoguePlanetDecisionRequired(received.Player, received.Planet, received.System));
                return;
            }
            while (_actionsToResolve.Count > 0)
            {
                var action = _actionsToResolve.Dequeue();
                if (DemandsPayment(action) && PayableCards(action.Target).Count == 0)
                {
                    // Nothing to Pay: everyone can see the target has nothing payable, so nobody is asked anything and
                    // the payment goes through as nothing, as if the target had declined to raise shields (see TakeEffect).
                    events.Add(new ActionAccepted(action, new Card[0]));
                    events.Add(new PaymentMade(action.Target, action.Player, new Card[0], _tables[action.Target.Index].Cards.Any()));
                    continue;
                }
                var decision = new ShieldDecision(action, new Card[0]);
                PendingDecision = decision;
                events.Add(new ShieldDecisionRequired(decision.Player, decision.Action));
                return;
            }
        }

        /// <summary>Whether the action makes its target pay Crystals (Bounty, Galactic Gala, Tax Levy) rather than move Planets.</summary>
        private static bool DemandsPayment(TargetedAction action) => action.Planet == null;

        /// <summary>The cards a player can pay with: their Vault, their add-ons and every Planet on their table except Rogue Planets.</summary>
        public IReadOnlyList<Card> PayableCards(PlayerId player) =>
            _vaults[player.Index]
                .Concat(_tables[player.Index].AddOns)
                .Concat(_tables[player.Index].Cards.Where(c => c.Definition.Kind != CardKind.RoguePlanet))
                .ToList();

        /// <summary>
        /// The payment of <paramref name="amount"/> that <paramref name="player"/> would make now: the <see cref="PayableCards"/> to choose from, and which
        /// of them belong to the Complete Systems of their Table (see <see cref="PaymentChoice.CompleteSystemCards"/>). It states a payment before GameCore asks for it.
        /// </summary>
        public PaymentChoice PaymentChoiceFor(PlayerId player, int amount) =>
            new PaymentChoice(PayableCards(player).ToArray(), amount, CompleteSystemCards(player));

        /// <summary>The Planets and add-ons of the Complete Systems on the player's table.</summary>
        private IReadOnlyCollection<Card> CompleteSystemCards(PlayerId player) =>
            _tables[player.Index].Snapshot().Where(g => g.IsComplete).SelectMany(g => g.Cards.Concat(g.AddOns)).ToArray();

        private static int TableRemovalOrder(Card card)
        {
            switch (card.Definition.ActionType)
            {
                case ActionType.OrbitalColony: return 0;
                case ActionType.SpaceStation: return 1;
                default: return 2;
            }
        }

        /// <summary>
        /// Takes a Planet or add-on in a Planet Group off the player's table and returns the Star System it left. Add-ons
        /// its Star System can no longer hold move to the player's Vault as cash; wildcard Rogue Planets left without
        /// another Planet become unassigned.
        /// </summary>
        private StarSystemId RemoveFromTable(PlayerId player, Card card, List<GameEvent> events)
        {
            var table = _tables[player.Index];
            var system = table.SystemOf(card);
            var (addOns, unassigned) = table.Remove(card);
            if (unassigned.Count > 0) events.Add(new RoguePlanetsUnassigned(player, system, unassigned));
            if (addOns.Count == 0) return system;
            _vaults[player.Index].AddRange(addOns);
            events.Add(new AddOnsMovedToVault(player, system, addOns));
            return system;
        }

        private GameResult ExecutePlacePlanet(PlacePlanet command)
        {
            var rejection = CheckCanPlay(command.Player, command.CardId, out var card);
            if (rejection != null) return rejection;
            if (!card.Definition.IsPlanet) return GameResult.Reject($"{card} is not a Planet.");
            var table = _tables[command.Player.Index];
            rejection = CheckDestination(table, card, command.System);
            if (rejection != null) return rejection;
            if (command.OnUnassignedRoguePlanet)
            {
                if (command.System == null || card.Definition.Kind == CardKind.RoguePlanet)
                    return GameResult.Reject("Only a Planet or Dual Planet placed in a Star System goes on an Unassigned Rogue Planet.");
                if (!table.CanPlaceOnRoguePlanet(command.System.Value))
                    return GameResult.Reject($"No Unassigned Rogue Planet has room to join {card} in {command.System}.");
            }

            _hands[command.Player.Index].Remove(card);
            _playsThisTurn++;
            var events = new List<GameEvent> { new PlanetPlaced(command.Player, card, command.System) };
            if (command.System == null)
            {
                table.PlaceUnassigned(card);
                return GameResult.Accept(events);
            }
            table.Place(card, command.System.Value);
            if (command.OnUnassignedRoguePlanet)
                events.Add(new RoguePlanetAssigned(command.Player, command.System.Value, table.AssignRoguePlanet(card)));
            return GameResult.Accept(events);
        }

        /// <summary>
        /// Checks that a Planet may go to <paramref name="system"/> on <paramref name="table"/>: a Star System it fits,
        /// for a Rogue Planet only one where a Planet has room for it, or unassigned (null) for a Rogue Planet only
        /// (ADR-0004); returns the rejection, or null.
        /// </summary>
        private static GameResult CheckDestination(Table table, Card planet, StarSystemId? system)
        {
            var isRoguePlanet = planet.Definition.Kind == CardKind.RoguePlanet;
            if (system == null)
                return isRoguePlanet ? null : GameResult.Reject($"Only a Rogue Planet can lie outside every Star System, not {planet}.");
            if (!planet.Definition.FitsIn(system.Value)) return GameResult.Reject($"{planet} does not belong to {system}.");
            return isRoguePlanet && !table.CanTakeRoguePlanet(system.Value)
                ? GameResult.Reject($"A Rogue Planet joins {system} only where a Planet of yours there has room for it.")
                : null;
        }

        private GameResult ExecutePlaceAddOn(PlaceAddOn command)
        {
            var rejection = CheckCanPlay(command.Player, command.CardId, out var card);
            if (rejection != null) return rejection;
            if (!card.Definition.IsAddOn) return GameResult.Reject($"{card} is not a Space Station or an Orbital Colony.");
            if (!_tables[command.Player.Index].CanPlaceAddOn(card, command.System))
                return GameResult.Reject(card.Definition.ActionType == ActionType.SpaceStation
                    ? $"A Space Station needs a Complete System of {command.System} without one, and Orion and Phoenix take none."
                    : $"An Orbital Colony needs a Complete System of {command.System} with a Space Station and no Orbital Colony.");

            _hands[command.Player.Index].Remove(card);
            _tables[command.Player.Index].PlaceAddOn(card, command.System);
            _playsThisTurn++;
            return GameResult.Accept(new GameEvent[] { new AddOnPlaced(command.Player, card, command.System) });
        }

        private GameResult ExecuteMovePlanet(MovePlanet command)
        {
            var rejection = CheckIsActingOnOwnTurn(command.Player) ?? CheckHasPlaysLeft();
            if (rejection != null) return rejection;

            var table = _tables[command.Player.Index];
            var found = table.Find(command.CardId);
            if (found == null) return GameResult.Reject($"Card {command.CardId} is not on your table.");
            var (card, from) = found.Value;
            if (!card.Definition.IsWildcardPlanet) return GameResult.Reject($"{card} cannot be moved.");
            if (!table.IsWildcard(card)) return GameResult.Reject($"{card} was taken by System Invasion and stays in {from} for good.");
            if (from == command.System)
                return GameResult.Reject(from == null ? $"{card} is already unassigned." : $"{card} is already in {from}.");
            rejection = CheckDestination(table, card, command.System);
            if (rejection != null) return rejection;

            var events = new List<GameEvent> { new PlanetMoved(command.Player, card, from, command.System) };
            if (from == null) table.Remove(card);
            else RemoveFromTable(command.Player, card, events);
            if (command.System == null) table.PlaceUnassigned(card);
            else table.Place(card, command.System.Value);
            _playsThisTurn++;
            return GameResult.Accept(events);
        }

        /// <summary>Moves a card played for its effect from the player's hand to the Played Pile, using one of the turn's plays.</summary>
        private void PlayToPlayedPile(PlayerId player, Card card)
        {
            MoveHandCardToPlayedPile(player, card);
            _playsThisTurn++;
        }

        private void MoveHandCardToPlayedPile(PlayerId player, Card card)
        {
            _hands[player.Index].Remove(card);
            _playedPile.Add(card);
        }

        /// <summary>Checks that the player may play a card from their hand now; returns the rejection, or null.</summary>
        private GameResult CheckCanPlay(PlayerId player, int cardId, out Card card)
        {
            card = null;
            var rejection = CheckIsActingOnOwnTurn(player) ?? CheckHasPlaysLeft();
            if (rejection != null) return rejection;

            card = _hands[player.Index].FirstOrDefault(c => c.InstanceId == cardId);
            return card == null ? GameResult.Reject($"Card {cardId} is not in your hand.") : null;
        }

        private GameResult CheckHasPlaysLeft() => _playsThisTurn >= CoreInfo.MaxPlaysPerTurn
            ? GameResult.Reject($"You have already used your {CoreInfo.MaxPlaysPerTurn} plays this turn.")
            : null;

        private GameResult CheckIsActingOnOwnTurn(PlayerId player)
        {
            if (PendingDecision != null) return GameResult.Reject("A decision is pending.");
            if (player != ActivePlayer) return GameResult.Reject("It is not your turn.");
            return null;
        }

        private void PassTurn(List<GameEvent> events)
        {
            events.Add(new TurnEnded(ActivePlayer));
            ActivePlayer = new PlayerId((ActivePlayer.Index + 1) % PlayerCount);
            StartTurn(events);
        }

        private void StartTurn(List<GameEvent> events)
        {
            _playsThisTurn = 0;
            events.Add(new TurnStarted(ActivePlayer));
            Draw(ActivePlayer, CardsToDrawAtTurnStart(_hands[ActivePlayer.Index].Count), events);
        }

        /// <summary>Moves up to <paramref name="count"/> cards into the player's hand (see <see cref="TakeCards"/>).</summary>
        private void Draw(PlayerId player, int count, List<GameEvent> events)
        {
            var drawn = TakeCards(count, events);
            if (drawn.Count == 0) return;
            _hands[player.Index].AddRange(drawn);
            events.Add(new CardsDrawn(player, drawn));
        }

        private void Deal(List<GameEvent> events)
        {
            for (var round = 0; round < CoreInfo.StartingHandSize; round++)
                for (var i = 0; i < PlayerCount; i++)
                    _hands[i].AddRange(TakeCards(1, events));

            for (var i = 0; i < PlayerCount; i++)
                events.Add(new CardsDealt(new PlayerId(i), _hands[i].ToArray()));
        }

        /// <summary>
        /// Takes up to <paramref name="count"/> cards from the top of the draw pile. When the draw pile runs out, the
        /// Played Pile is shuffled into a new one; when both are empty, returns as many cards as there were.
        /// </summary>
        private List<Card> TakeCards(int count, List<GameEvent> events)
        {
            var taken = new List<Card>();
            while (taken.Count < count)
            {
                if (_drawPile.Count == 0 && _playedPile.Count > 0)
                {
                    events.Add(new DrawPileReshuffled(_playedPile.Count));
                    _playedPile.Shuffle(_random);
                    _drawPile.AddRange(_playedPile);
                    _playedPile.Clear();
                }
                if (_drawPile.Count == 0) break;

                taken.Add(_drawPile[_drawPile.Count - 1]);
                _drawPile.RemoveAt(_drawPile.Count - 1);
            }
            return taken;
        }
    }
}
