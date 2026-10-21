using System.Collections.Generic;
using StarCartel.GameCore;

namespace StarCartel.Interaction
{
    /// <summary>
    /// Remembers who put each card on the discard pile, from the game events as they happen, so the screen can name the
    /// player of the pile's top card. Who discarded or played a card is public. Cards that reached the pile before the
    /// tracker saw the game have no known owner.
    /// </summary>
    internal sealed class DiscardPileOwners
    {
        private readonly Dictionary<int, PlayerId> _owners = new Dictionary<int, PlayerId>();

        /// <summary>Takes note of the cards <paramref name="events"/> put on the discard pile.</summary>
        public void Record(IEnumerable<GameEvent> events)
        {
            foreach (var e in events)
            {
                switch (e)
                {
                    case CardsDiscarded discarded:
                        foreach (var card in discarded.Cards) _owners[card.InstanceId] = discarded.Player;
                        break;
                    case ActionPlayed action:
                        _owners[action.Card.InstanceId] = action.Player;
                        break;
                    case TaxLevied levy:
                        _owners[levy.Levy.InstanceId] = levy.Player;
                        foreach (var tax in levy.DoubleTaxes) _owners[tax.InstanceId] = levy.Player;
                        break;
                    case ShieldsRaised shields:
                        _owners[shields.Card.InstanceId] = shields.Player;
                        break;
                }
            }
        }

        /// <summary>The player who put the last card of <paramref name="pile"/> there; null for an empty pile or an unknown owner.</summary>
        public PlayerId? TopOwner(IReadOnlyList<Card> pile)
        {
            if (pile.Count == 0) return null;
            return _owners.TryGetValue(pile[pile.Count - 1].InstanceId, out var owner) ? owner : (PlayerId?)null;
        }
    }
}
