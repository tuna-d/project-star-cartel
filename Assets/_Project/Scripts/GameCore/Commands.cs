using System.Collections.Generic;

namespace StarCartel.GameCore
{
    /// <summary>A request from a player. <see cref="Game.Execute"/> validates it and either applies it or rejects it.</summary>
    public abstract class Command
    {
        public PlayerId Player { get; }

        protected Command(PlayerId player) => Player = player;
    }

    public sealed class EndTurn : Command
    {
        public EndTurn(PlayerId player) : base(player) { }
    }

    /// <summary>Answer to a <see cref="DiscardDecision"/>: the instance ids of the cards to discard.</summary>
    public sealed class DiscardCards : Command
    {
        public IReadOnlyList<int> CardIds { get; }

        public DiscardCards(PlayerId player, IReadOnlyList<int> cardIds) : base(player) => CardIds = cardIds;
    }
}
