using System.Collections.Generic;
using System.Linq;
using StarCartel.GameCore;

namespace StarCartel.AI
{
    /// <summary>
    /// What the Normal policy knows of the game, taken from one Player View, in a form it can change to try a move out:
    /// each player's Planets and add-ons by Star System, their Vault, and the viewer's hand. A copy shares each player's
    /// <see cref="Seat"/> until it edits it, so trying a move out copies only the players it touches.
    /// </summary>
    internal sealed class Position
    {
        private readonly Seat[] _seats;

        /// <summary>Which seats this position may change in place, because no other position shares them.</summary>
        private readonly bool[] _owned;

        /// <summary>The player whose Player View this is.</summary>
        public PlayerId Me { get; }

        /// <summary>
        /// How much cards in hand are worth, from 0 to 1: nothing once the draw pile and the discard pile are empty, as no
        /// card can be drawn any more and the game ends by Deck Exhaustion only when every hand is empty.
        /// </summary>
        public double HandFactor { get; }

        public int PlayerCount => _seats.Length;

        private Position(PlayerId me, double handFactor, Seat[] seats, bool owned)
        {
            Me = me;
            HandFactor = handFactor;
            _seats = seats;
            _owned = Enumerable.Repeat(owned, seats.Length).ToArray();
        }

        public static Position Of(PlayerView view)
        {
            var seats = new Seat[view.Tables.Count];
            for (var i = 0; i < seats.Length; i++)
            {
                var player = new PlayerId(i);
                var seat = new Seat(view.Vaults[player], player == view.Viewer ? view.Hand : null,
                    player == view.Viewer ? view.Hand.Count : view.OpponentHandSizes[player]);
                foreach (var group in view.Tables[player])
                {
                    foreach (var planet in group.Cards) seat.AddPlanet(planet, group.System);
                    foreach (var addOn in group.AddOns) seat.AddAddOn(addOn, group.System);
                }
                seats[i] = seat;
            }
            var handFactor = view.DrawPileSize + view.DiscardPileSize == 0 ? 0 : 1;
            return new Position(view.Viewer, handFactor, seats, true);
        }

        /// <summary>A position that starts the same as this one and changes independently of it.</summary>
        public Position Copy() => new Position(Me, HandFactor, (Seat[])_seats.Clone(), false);

        /// <summary>A player's seat, to read only.</summary>
        public Seat this[PlayerId player] => _seats[player.Index];

        /// <summary>A player's seat, to change.</summary>
        public Seat Edit(PlayerId player)
        {
            var i = player.Index;
            if (!_owned[i])
            {
                _seats[i] = _seats[i].Copy();
                _owned[i] = true;
            }
            return _seats[i];
        }

        /// <summary>The players other than <see cref="Me"/>, in seat order.</summary>
        public IEnumerable<PlayerId> Opponents()
        {
            for (var i = 0; i < _seats.Length; i++)
                if (i != Me.Index) yield return new PlayerId(i);
        }

        /// <summary>The owner of a Planet on a table, or null.</summary>
        public PlayerId? OwnerOf(int planetId)
        {
            for (var i = 0; i < _seats.Length; i++)
                if (_seats[i].FindPlanet(planetId) != null) return new PlayerId(i);
            return null;
        }
    }

    /// <summary>One player's holdings in a <see cref="Position"/>: their Planets and add-ons by Star System, Vault and hand.</summary>
    internal sealed class Seat
    {
        public static readonly int SystemCount = StarSystems.All.Count;

        private static readonly Card[] NoCards = new Card[0];

        // Planets and add-ons by Star System, indexed by StarSystemId; null where there are none.
        private readonly List<Card>[] _planets = new List<Card>[SystemCount];
        private readonly List<Card>[] _addOns = new List<Card>[SystemCount];

        public List<Card> Vault { get; }

        /// <summary>The cards in hand; null for an opponent, whose hand is hidden.</summary>
        public List<Card> Hand { get; }

        public int HandSize { get; set; }

        /// <summary>What the cards a move tried out draws are expected to be worth in hand.</summary>
        public double DrawnValue { get; set; }

        public Seat(IEnumerable<Card> vault, IEnumerable<Card> hand, int handSize)
        {
            Vault = new List<Card>(vault);
            Hand = hand == null ? null : new List<Card>(hand);
            HandSize = handSize;
        }

        private Seat(Seat other)
        {
            for (var s = 0; s < SystemCount; s++)
            {
                if (other._planets[s] != null) _planets[s] = new List<Card>(other._planets[s]);
                if (other._addOns[s] != null) _addOns[s] = new List<Card>(other._addOns[s]);
            }
            Vault = new List<Card>(other.Vault);
            Hand = other.Hand == null ? null : new List<Card>(other.Hand);
            HandSize = other.HandSize;
            DrawnValue = other.DrawnValue;
        }

        public Seat Copy() => new Seat(this);

        public IReadOnlyList<Card> PlanetsIn(int system) => (IReadOnlyList<Card>)_planets[system] ?? NoCards;

        public IReadOnlyList<Card> AddOnsIn(int system) => (IReadOnlyList<Card>)_addOns[system] ?? NoCards;

        public void AddPlanet(Card planet, StarSystemId system) => Add(_planets, planet, (int)system);

        public void AddAddOn(Card addOn, StarSystemId system) => Add(_addOns, addOn, (int)system);

        private static void Add(List<Card>[] bySystem, Card card, int system) =>
            (bySystem[system] ?? (bySystem[system] = new List<Card>())).Add(card);

        /// <summary>The Star System a Planet on this table is in, or null.</summary>
        public StarSystemId? FindPlanet(int planetId)
        {
            for (var s = 0; s < SystemCount; s++)
            {
                var planets = _planets[s];
                if (planets == null) continue;
                for (var i = 0; i < planets.Count; i++)
                    if (planets[i].InstanceId == planetId) return (StarSystemId)s;
            }
            return null;
        }

        public Card PlanetById(int planetId)
        {
            var system = FindPlanet(planetId);
            return system == null ? null : _planets[(int)system.Value].First(c => c.InstanceId == planetId);
        }

        /// <summary>
        /// Takes a Planet off the table and returns the Star System it left. When its Star System stops being complete,
        /// the system's add-ons move to the Vault.
        /// </summary>
        public StarSystemId RemovePlanet(Card planet)
        {
            var system = FindPlanet(planet.InstanceId).Value;
            var s = (int)system;
            _planets[s].Remove(planet);
            if (_addOns[s] != null && _planets[s].Count < StarSystems.All[s].Size)
            {
                Vault.AddRange(_addOns[s]);
                _addOns[s] = null;
            }
            return system;
        }

        /// <summary>Takes a card the player can pay with off their Vault or table.</summary>
        public void RemovePayable(Card card)
        {
            if (Vault.Remove(card)) return;
            if (card.Definition.IsAddOn)
            {
                for (var s = 0; s < SystemCount; s++)
                    if (_addOns[s] != null && _addOns[s].Remove(card)) return;
                return;
            }
            RemovePlanet(card);
        }

        /// <summary>Takes a card out of the hand by instance id and returns it.</summary>
        public Card TakeFromHand(int cardId)
        {
            var card = Hand.First(c => c.InstanceId == cardId);
            Hand.Remove(card);
            HandSize--;
            return card;
        }

        /// <summary>Takes a System's Complete System off the table, add-ons included, and returns its Planets and add-ons.</summary>
        public (List<Card> Planets, List<Card> AddOns) TakeCompleteSystem(int system)
        {
            var size = StarSystems.All[system].Size;
            var planets = _planets[system];
            var taken = planets.Take(size).ToList();
            planets.RemoveRange(0, taken.Count);
            var addOns = _addOns[system] ?? new List<Card>();
            _addOns[system] = null;
            return (taken, addOns);
        }

        /// <summary>The cards this player can pay with: the Vault, add-ons and Planets except Rogue Planets.</summary>
        public List<Card> Payable()
        {
            var cards = new List<Card>(Vault);
            for (var s = 0; s < SystemCount; s++)
            {
                if (_addOns[s] != null) cards.AddRange(_addOns[s]);
                if (_planets[s] != null) cards.AddRange(_planets[s].Where(c => c.Definition.Kind != CardKind.RoguePlanet));
            }
            return cards;
        }

        /// <summary>The current Tax of a Star System for this player.</summary>
        public int Tax(int system)
        {
            var count = PlanetsIn(system).Count;
            if (count == 0) return 0;
            // Only the best-equipped Complete System's add-ons count: at most one Space Station and one Orbital Colony.
            var addOns = AddOnsIn(system);
            var station = addOns.Any(a => a.Definition.ActionType == ActionType.SpaceStation) ? CoreInfo.SpaceStationTax : 0;
            var colony = addOns.Any(a => a.Definition.ActionType == ActionType.OrbitalColony) ? CoreInfo.OrbitalColonyTax : 0;
            return StarSystems.All[system].GetTax(count) + station + colony;
        }

        public int VaultValue()
        {
            var value = 0;
            foreach (var card in Vault) value += card.Definition.CashValue;
            return value;
        }
    }
}
