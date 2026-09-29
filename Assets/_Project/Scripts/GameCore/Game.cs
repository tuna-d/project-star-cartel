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
        private readonly List<Card> _discardPile = new List<Card>();
        private readonly List<List<Card>> _vaults = new List<List<Card>>();
        private readonly List<Table> _tables = new List<Table>();
        private int _playsThisTurn;

        public int PlayerCount => _hands.Count;
        public PlayerId ActivePlayer { get; private set; }
        public PendingDecision PendingDecision { get; private set; }

        /// <summary>The player who won, or null while the game is running. Once set, every command is rejected.</summary>
        public PlayerId? Winner { get; private set; }

        /// <summary>Events of the deal and the first turn start, which both happen during creation.</summary>
        public IReadOnlyList<GameEvent> InitialEvents { get; }

        private Game(int playerCount, IReadOnlyList<CardDefinition> orderedDeck, IRandom random)
        {
            _random = random ?? throw new ArgumentNullException(nameof(random));
            for (var i = 0; i < playerCount; i++)
            {
                _hands.Add(new List<Card>());
                _vaults.Add(new List<Card>());
                _tables.Add(new Table());
            }
            for (var i = orderedDeck.Count - 1; i >= 0; i--) _drawPile.Add(new Card(i, orderedDeck[i]));

            var events = new List<GameEvent>();
            Deal(events);
            ActivePlayer = new PlayerId(0);
            StartTurn(events);
            InitialEvents = events;
        }

        /// <summary>Creates a game with the full deck, shuffled by a random source seeded with <paramref name="seed"/>.</summary>
        public static Game Create(int playerCount, ulong seed)
        {
            ValidatePlayerCount(playerCount);
            var random = new Pcg32(seed);
            var deck = DeckFactory.CreateDeck().ToList();
            deck.Shuffle(random);
            return new Game(playerCount, deck, random);
        }

        /// <summary>Creates a game from an explicitly ordered deck (index 0 is the top of the draw pile). Intended for tests.</summary>
        public static Game Create(int playerCount, IReadOnlyList<CardDefinition> orderedDeck, IRandom random)
        {
            ValidatePlayerCount(playerCount);
            if (orderedDeck == null) throw new ArgumentNullException(nameof(orderedDeck));
            return new Game(playerCount, orderedDeck, random);
        }

        public static int CardsToDrawAtTurnStart(int handSize) =>
            handSize == 0 ? CoreInfo.CardsDrawnWithEmptyHand : CoreInfo.CardsDrawnPerTurn;

        public GameResult Execute(Command command)
        {
            if (command == null) throw new ArgumentNullException(nameof(command));
            if (Winner != null) return GameResult.Reject($"The game is over: {Winner} won.");
            if (!IsSeated(command.Player)) return GameResult.Reject($"{command.Player} is not in this game.");

            var result = Dispatch(command);
            if (!result.Accepted) return result;

            var won = CheckForWinner(command.Player);
            return won == null ? result : GameResult.Accept(result.Events.Append(won).ToArray());
        }

        private GameResult Dispatch(Command command)
        {
            switch (command)
            {
                case EndTurn endTurn: return ExecuteEndTurn(endTurn);
                case DiscardCards discard: return ExecuteDiscard(discard);
                case PlayToVault play: return ExecutePlayToVault(play);
                case PlayAction play: return ExecutePlayAction(play);
                case PlacePlanet place: return ExecutePlacePlanet(place);
                case MovePlanet move: return ExecuteMovePlanet(move);
                default: return GameResult.Reject($"{command.GetType().Name} is not supported.");
            }
        }

        public PlayerView ViewFor(PlayerId viewer)
        {
            if (!IsSeated(viewer)) throw new ArgumentOutOfRangeException(nameof(viewer), viewer, "Player is not in this game.");

            var opponentHandSizes = new Dictionary<PlayerId, int>();
            var tables = new Dictionary<PlayerId, IReadOnlyList<PlanetGroup>>();
            var vaults = new Dictionary<PlayerId, IReadOnlyList<Card>>();
            for (var i = 0; i < PlayerCount; i++)
            {
                var player = new PlayerId(i);
                if (i != viewer.Index) opponentHandSizes[player] = _hands[i].Count;
                tables[player] = _tables[i].Snapshot();
                vaults[player] = _vaults[i].ToArray();
            }

            return new PlayerView(viewer, _hands[viewer.Index].ToArray(), opponentHandSizes, tables, vaults,
                _drawPile.Count, _discardPile.Count, ActivePlayer, _playsThisTurn, PendingDecision, Winner);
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
        /// player and going round the table, so the actor wins a tie. Returns the win event, or null.
        /// </summary>
        private GameWon CheckForWinner(PlayerId actor)
        {
            for (var offset = 0; offset < PlayerCount; offset++)
            {
                var index = (actor.Index + offset) % PlayerCount;
                if (_tables[index].DistinctCompleteSystemCount() < CoreInfo.CompleteSystemsToWin) continue;
                Winner = new PlayerId(index);
                return new GameWon(Winner.Value);
            }
            return null;
        }

        private GameResult ExecuteEndTurn(EndTurn command)
        {
            var rejection = CheckIsActingOnOwnTurn(command.Player);
            if (rejection != null) return rejection;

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
            _discardPile.AddRange(chosen);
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
            if (card.Definition.ActionType != ActionType.WarpJump) return GameResult.Reject($"{card} cannot be played as an action.");

            // The card goes to the discard pile before its effect, so a Warp Jump that empties the draw pile can be reshuffled back in.
            _hands[command.Player.Index].Remove(card);
            _discardPile.Add(card);
            _playsThisTurn++;

            var events = new List<GameEvent> { new ActionPlayed(command.Player, card) };
            Draw(command.Player, CoreInfo.CardsDrawnByWarpJump, events);
            return GameResult.Accept(events);
        }

        private GameResult ExecutePlacePlanet(PlacePlanet command)
        {
            var rejection = CheckCanPlay(command.Player, command.CardId, out var card);
            if (rejection != null) return rejection;
            if (!card.Definition.IsPlanet) return GameResult.Reject($"{card} is not a Planet.");
            if (!card.Definition.FitsIn(command.System)) return GameResult.Reject($"{card} does not belong to {command.System}.");

            _hands[command.Player.Index].Remove(card);
            _tables[command.Player.Index].Place(card, command.System);
            _playsThisTurn++;
            return GameResult.Accept(new GameEvent[] { new PlanetPlaced(command.Player, card, command.System) });
        }

        private GameResult ExecuteMovePlanet(MovePlanet command)
        {
            var rejection = CheckIsActingOnOwnTurn(command.Player);
            if (rejection != null) return rejection;

            var table = _tables[command.Player.Index];
            var found = table.Find(command.CardId);
            if (found == null) return GameResult.Reject($"Card {command.CardId} is not on your table.");
            var (card, from) = found.Value;
            if (!card.Definition.IsWildcardPlanet) return GameResult.Reject($"{card} cannot be moved.");
            if (from == command.System) return GameResult.Reject($"{card} is already in {command.System}.");
            if (!card.Definition.FitsIn(command.System)) return GameResult.Reject($"{card} does not belong to {command.System}.");

            table.Remove(card);
            table.Place(card, command.System);
            return GameResult.Accept(new GameEvent[] { new PlanetMoved(command.Player, card, from, command.System) });
        }

        /// <summary>Checks that the player may play a card from their hand now; returns the rejection, or null.</summary>
        private GameResult CheckCanPlay(PlayerId player, int cardId, out Card card)
        {
            card = null;
            var rejection = CheckIsActingOnOwnTurn(player);
            if (rejection != null) return rejection;
            if (_playsThisTurn >= CoreInfo.MaxPlaysPerTurn)
                return GameResult.Reject($"You have already played {CoreInfo.MaxPlaysPerTurn} cards this turn.");

            card = _hands[player.Index].FirstOrDefault(c => c.InstanceId == cardId);
            return card == null ? GameResult.Reject($"Card {cardId} is not in your hand.") : null;
        }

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
        /// discard pile is shuffled into a new one; when both are empty, returns as many cards as there were.
        /// </summary>
        private List<Card> TakeCards(int count, List<GameEvent> events)
        {
            var taken = new List<Card>();
            while (taken.Count < count)
            {
                if (_drawPile.Count == 0 && _discardPile.Count > 0)
                {
                    events.Add(new DrawPileReshuffled(_discardPile.Count));
                    _discardPile.Shuffle(_random);
                    _drawPile.AddRange(_discardPile);
                    _discardPile.Clear();
                }
                if (_drawPile.Count == 0) break;

                taken.Add(_drawPile[_drawPile.Count - 1]);
                _drawPile.RemoveAt(_drawPile.Count - 1);
            }
            return taken;
        }
    }
}
