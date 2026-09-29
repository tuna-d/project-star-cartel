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

        public int PlayerCount => _hands.Count;
        public PlayerId ActivePlayer { get; private set; }
        public PendingDecision PendingDecision { get; private set; }

        /// <summary>Events of the deal and the first turn start, which both happen during creation.</summary>
        public IReadOnlyList<GameEvent> InitialEvents { get; }

        private Game(int playerCount, IReadOnlyList<CardDefinition> orderedDeck, IRandom random)
        {
            _random = random ?? throw new ArgumentNullException(nameof(random));
            for (var i = 0; i < playerCount; i++) _hands.Add(new List<Card>());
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
            if (!IsSeated(command.Player)) return GameResult.Reject($"{command.Player} is not in this game.");

            switch (command)
            {
                case EndTurn endTurn: return ExecuteEndTurn(endTurn);
                case DiscardCards discard: return ExecuteDiscard(discard);
                default: return GameResult.Reject($"{command.GetType().Name} is not supported.");
            }
        }

        public PlayerView ViewFor(PlayerId viewer)
        {
            if (!IsSeated(viewer)) throw new ArgumentOutOfRangeException(nameof(viewer), viewer, "Player is not in this game.");

            var opponentHandSizes = new Dictionary<PlayerId, int>();
            for (var i = 0; i < PlayerCount; i++)
                if (i != viewer.Index) opponentHandSizes[new PlayerId(i)] = _hands[i].Count;

            return new PlayerView(viewer, _hands[viewer.Index].ToArray(), opponentHandSizes,
                _drawPile.Count, _discardPile.Count, ActivePlayer, PendingDecision);
        }

        private static void ValidatePlayerCount(int playerCount)
        {
            if (playerCount < CoreInfo.MinPlayers || playerCount > CoreInfo.MaxPlayers)
                throw new ArgumentOutOfRangeException(nameof(playerCount), playerCount,
                    $"A game needs {CoreInfo.MinPlayers}-{CoreInfo.MaxPlayers} players.");
        }

        private bool IsSeated(PlayerId player) => player.Index >= 0 && player.Index < PlayerCount;

        private GameResult ExecuteEndTurn(EndTurn command)
        {
            if (PendingDecision != null) return GameResult.Reject("A decision is pending.");
            if (command.Player != ActivePlayer) return GameResult.Reject("It is not your turn.");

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

        private void PassTurn(List<GameEvent> events)
        {
            events.Add(new TurnEnded(ActivePlayer));
            ActivePlayer = new PlayerId((ActivePlayer.Index + 1) % PlayerCount);
            StartTurn(events);
        }

        private void StartTurn(List<GameEvent> events)
        {
            events.Add(new TurnStarted(ActivePlayer));
            var drawn = TakeCards(CardsToDrawAtTurnStart(_hands[ActivePlayer.Index].Count), events);
            if (drawn.Count == 0) return;
            _hands[ActivePlayer.Index].AddRange(drawn);
            events.Add(new CardsDrawn(ActivePlayer, drawn));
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
