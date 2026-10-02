using System;
using System.Collections.Generic;
using System.Linq;
using StarCartel.GameCore;

namespace StarCartel.AI
{
    /// <summary>
    /// What the Normal policy knows of the game, taken from one Player View, in a form it can change to try a move out:
    /// each player's Planets and add-ons by Star System, their Vault, and the viewer's hand. A copy shares each player's
    /// <see cref="Holdings"/> until it edits it, so trying a move out copies only the players it touches.
    /// It estimates where a move leads and is no rules engine: each Star System's Planet Groups are merged into one, and
    /// the outcome of a move is what the Normal policy expects, not what <see cref="Game"/> decides.
    /// </summary>
    internal sealed class Position
    {
        private readonly Holdings[] _seats;

        /// <summary>Which seats this position may change in place, because no other position shares them.</summary>
        private readonly bool[] _owned;

        /// <summary>The player whose Player View this is.</summary>
        public PlayerId Me { get; }

        /// <summary>
        /// How much cards in hand are worth, from 0 to 1: nothing once the draw pile and the discard pile are empty, as no
        /// card can be drawn any more and the game ends by Deck Exhaustion only when every hand is empty.
        /// </summary>
        public double HandFactor { get; }

        private Position(PlayerId me, double handFactor, Holdings[] seats, bool owned)
        {
            Me = me;
            HandFactor = handFactor;
            _seats = seats;
            _owned = Enumerable.Repeat(owned, seats.Length).ToArray();
        }

        public static Position Of(PlayerView view)
        {
            var seats = new Holdings[view.Tables.Count];
            for (var i = 0; i < seats.Length; i++)
            {
                var player = new PlayerId(i);
                var seat = new Holdings(view.Vaults[player], player == view.Viewer ? view.Hand : null,
                    player == view.Viewer ? view.Hand.Count : view.OpponentHandSizes[player]);
                foreach (var group in view.Tables[player])
                {
                    foreach (var planet in group.Cards) seat.AddPlanet(planet, group.System);
                    foreach (var addOn in group.AddOns) seat.AddAddOn(addOn, group.System);
                }
                seat.UnassignedRoguePlanets.AddRange(view.UnassignedRoguePlanets[player]);
                seats[i] = seat;
            }
            var handFactor = view.DrawPileSize + view.DiscardPileSize == 0 ? 0 : 1;
            return new Position(view.Viewer, handFactor, seats, true);
        }

        /// <summary>A position that starts the same as this one and changes independently of it.</summary>
        public Position Copy() => new Position(Me, HandFactor, (Holdings[])_seats.Clone(), false);

        /// <summary>A player's seat, to read only.</summary>
        public Holdings this[PlayerId player] => _seats[player.Index];

        /// <summary>A player's seat, to change.</summary>
        public Holdings Edit(PlayerId player)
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

    /// <summary>
    /// What one player holds in a <see cref="Position"/>: their Planets and add-ons by Star System, Unassigned Rogue
    /// Planets, Vault and hand.
    /// </summary>
    internal sealed class Holdings
    {
        public static readonly int SystemCount = StarSystems.All.Count;

        private static readonly Card[] NoCards = new Card[0];

        // Planets and add-ons by Star System, indexed by StarSystemId; null where there are none.
        private readonly List<Card>[] _planets = new List<Card>[SystemCount];
        private readonly List<Card>[] _addOns = new List<Card>[SystemCount];

        /// <summary>The Rogue Planets lying outside every Star System (ADR-0004).</summary>
        public List<Card> UnassignedRoguePlanets { get; }

        public List<Card> Vault { get; }

        /// <summary>The cards in hand; null for an opponent, whose hand is hidden.</summary>
        public List<Card> Hand { get; }

        public int HandSize { get; set; }

        /// <summary>What the cards a move tried out draws are expected to be worth in hand.</summary>
        public double DrawnValue { get; set; }

        public Holdings(IEnumerable<Card> vault, IEnumerable<Card> hand, int handSize)
        {
            UnassignedRoguePlanets = new List<Card>();
            Vault = new List<Card>(vault);
            Hand = hand == null ? null : new List<Card>(hand);
            HandSize = handSize;
        }

        private Holdings(Holdings other)
        {
            for (var s = 0; s < SystemCount; s++)
            {
                if (other._planets[s] != null) _planets[s] = new List<Card>(other._planets[s]);
                if (other._addOns[s] != null) _addOns[s] = new List<Card>(other._addOns[s]);
            }
            UnassignedRoguePlanets = new List<Card>(other.UnassignedRoguePlanets);
            Vault = new List<Card>(other.Vault);
            Hand = other.Hand == null ? null : new List<Card>(other.Hand);
            HandSize = other.HandSize;
            DrawnValue = other.DrawnValue;
        }

        public Holdings Copy() => new Holdings(this);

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
        /// Places a Planet in <paramref name="system"/>, or a Rogue Planet unassigned when it is null; with
        /// <paramref name="withUnassignedRoguePlanets"/>, Unassigned Rogue Planets join it as far as its Planet Group has room.
        /// </summary>
        public void PlacePlanet(Card planet, StarSystemId? system, bool withUnassignedRoguePlanets = false)
        {
            if (system == null)
            {
                UnassignedRoguePlanets.Add(planet);
                return;
            }
            AddPlanet(planet, system.Value);
            if (!withUnassignedRoguePlanets) return;
            var s = (int)system.Value;
            var size = StarSystems.All[s].Size;
            var room = (size - _planets[s].Count % size) % size;
            var joining = Math.Min(room, UnassignedRoguePlanets.Count);
            _planets[s].AddRange(UnassignedRoguePlanets.Take(joining));
            UnassignedRoguePlanets.RemoveRange(0, joining);
        }

        /// <summary>Takes a Planet off the table, from a Star System or unassigned, and returns it.</summary>
        public Card TakePlanet(int planetId)
        {
            var unassigned = UnassignedRoguePlanets.FirstOrDefault(c => c.InstanceId == planetId);
            if (unassigned != null)
            {
                UnassignedRoguePlanets.Remove(unassigned);
                return unassigned;
            }
            var planet = PlanetById(planetId);
            RemovePlanet(planet);
            return planet;
        }

        /// <summary>
        /// Takes a Planet off the table and returns the Star System it left. When its Star System stops being complete,
        /// the system's add-ons move to the Vault; when only Rogue Planets are left in it, they become unassigned (a
        /// guess: it does not tell captured Rogue Planets, which stay, from wildcards).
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
            if (_planets[s].All(c => c.Definition.Kind == CardKind.RoguePlanet))
            {
                UnassignedRoguePlanets.AddRange(_planets[s]);
                _planets[s].Clear();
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
                {
                    if (_addOns[s] == null || !_addOns[s].Remove(card)) continue;
                    // An Orbital Colony needs a Space Station under it, so it leaves for the Vault with the last one.
                    if (card.Definition.ActionType == ActionType.SpaceStation
                        && !_addOns[s].Any(a => a.Definition.ActionType == ActionType.SpaceStation))
                    {
                        Vault.AddRange(_addOns[s]);
                        _addOns[s] = null;
                    }
                    return;
                }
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

        public int VaultValue()
        {
            var value = 0;
            foreach (var card in Vault) value += card.Definition.CashValue;
            return value;
        }
    }
}
