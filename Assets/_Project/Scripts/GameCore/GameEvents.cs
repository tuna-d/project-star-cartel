using System.Collections.Generic;

namespace StarCartel.GameCore
{
    /// <summary>Something that happened in the game. Commands return them in the order they happened.</summary>
    public abstract class GameEvent { }

    public sealed class CardsDealt : GameEvent
    {
        public PlayerId Player { get; }
        public IReadOnlyList<Card> Cards { get; }

        public CardsDealt(PlayerId player, IReadOnlyList<Card> cards)
        {
            Player = player;
            Cards = cards;
        }
    }

    public sealed class TurnStarted : GameEvent
    {
        public PlayerId Player { get; }

        public TurnStarted(PlayerId player) => Player = player;
    }

    public sealed class CardsDrawn : GameEvent
    {
        public PlayerId Player { get; }
        public IReadOnlyList<Card> Cards { get; }

        public CardsDrawn(PlayerId player, IReadOnlyList<Card> cards)
        {
            Player = player;
            Cards = cards;
        }
    }

    /// <summary>The discard pile was shuffled into a new draw pile because the draw pile ran out.</summary>
    public sealed class DrawPileReshuffled : GameEvent
    {
        public int CardCount { get; }

        public DrawPileReshuffled(int cardCount) => CardCount = cardCount;
    }

    public sealed class DiscardRequired : GameEvent
    {
        public PlayerId Player { get; }
        public int Count { get; }

        public DiscardRequired(PlayerId player, int count)
        {
            Player = player;
            Count = count;
        }
    }

    public sealed class CardsDiscarded : GameEvent
    {
        public PlayerId Player { get; }
        public IReadOnlyList<Card> Cards { get; }

        public CardsDiscarded(PlayerId player, IReadOnlyList<Card> cards)
        {
            Player = player;
            Cards = cards;
        }
    }

    public sealed class TurnEnded : GameEvent
    {
        public PlayerId Player { get; }

        public TurnEnded(PlayerId player) => Player = player;
    }
}
