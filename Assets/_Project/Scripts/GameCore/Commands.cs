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

    /// <summary>Plays a card from the hand into the player's Vault as cash. Uses one of the turn's plays.</summary>
    public sealed class PlayToVault : Command
    {
        public int CardId { get; }

        public PlayToVault(PlayerId player, int cardId) : base(player) => CardId = cardId;
    }

    /// <summary>Plays an action card from the hand for its effect; the card then goes to the discard pile. Uses one of the turn's plays.</summary>
    public sealed class PlayAction : Command
    {
        public int CardId { get; }

        public PlayAction(PlayerId player, int cardId) : base(player) => CardId = cardId;
    }

    /// <summary>Places a Planet, Dual Planet or Rogue Planet from the hand into one of the player's Star Systems. Uses one of the turn's plays.</summary>
    public sealed class PlacePlanet : Command
    {
        public int CardId { get; }
        public StarSystemId System { get; }

        public PlacePlanet(PlayerId player, int cardId, StarSystemId system) : base(player)
        {
            CardId = cardId;
            System = system;
        }
    }

    /// <summary>Moves a Dual Planet or Rogue Planet already on the player's table to another valid Star System. Does not use a play.</summary>
    public sealed class MovePlanet : Command
    {
        public int CardId { get; }
        public StarSystemId System { get; }

        public MovePlanet(PlayerId player, int cardId, StarSystemId system) : base(player)
        {
            CardId = cardId;
            System = system;
        }
    }
}
