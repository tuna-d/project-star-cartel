using System.Collections.Generic;
using System.Linq;

namespace StarCartel.GameCore
{
    /// <summary>Something that happened in the game. Commands return them in the order they happened.</summary>
    public abstract class GameEvent
    {
        /// <summary>
        /// This event as <paramref name="viewer"/> may see it: itself, unless it reveals cards in another player's hand,
        /// in which case a copy without them. Every event that carries cards from a hand that stay hidden must override it.
        /// </summary>
        public virtual GameEvent SeenBy(PlayerId viewer) => this;
    }

    /// <summary><see cref="Player"/> was dealt their starting hand.</summary>
    public sealed class CardsDealt : GameEvent
    {
        public PlayerId Player { get; }
        public int Count { get; }

        /// <summary>The cards dealt, or null in the copy seen by another player (see <see cref="GameEvent.SeenBy"/>).</summary>
        public IReadOnlyList<Card> Cards { get; }

        public CardsDealt(PlayerId player, IReadOnlyList<Card> cards) : this(player, cards.Count, cards) { }

        private CardsDealt(PlayerId player, int count, IReadOnlyList<Card> cards)
        {
            Player = player;
            Count = count;
            Cards = cards;
        }

        public override GameEvent SeenBy(PlayerId viewer) => viewer == Player ? this : new CardsDealt(Player, Count, null);
    }

    public sealed class TurnStarted : GameEvent
    {
        public PlayerId Player { get; }

        public TurnStarted(PlayerId player) => Player = player;
    }

    /// <summary><see cref="Player"/> drew cards from the draw pile into their hand.</summary>
    public sealed class CardsDrawn : GameEvent
    {
        public PlayerId Player { get; }
        public int Count { get; }

        /// <summary>The cards drawn, or null in the copy seen by another player (see <see cref="GameEvent.SeenBy"/>).</summary>
        public IReadOnlyList<Card> Cards { get; }

        public CardsDrawn(PlayerId player, IReadOnlyList<Card> cards) : this(player, cards.Count, cards) { }

        private CardsDrawn(PlayerId player, int count, IReadOnlyList<Card> cards)
        {
            Player = player;
            Count = count;
            Cards = cards;
        }

        public override GameEvent SeenBy(PlayerId viewer) => viewer == Player ? this : new CardsDrawn(Player, Count, null);
    }

    /// <summary>The Played Pile was shuffled into a new draw pile because the draw pile ran out.</summary>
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

    public sealed class CardPlayedToVault : GameEvent
    {
        public PlayerId Player { get; }
        public Card Card { get; }

        public CardPlayedToVault(PlayerId player, Card card)
        {
            Player = player;
            Card = card;
        }
    }

    /// <summary>
    /// An action card other than a Tax Levy (see <see cref="TaxLevied"/>) was played for its effect and went to the
    /// Played Pile. The events of its effect follow; for an action played against other players, a
    /// <see cref="ShieldDecisionRequired"/> comes first.
    /// </summary>
    public sealed class ActionPlayed : GameEvent
    {
        public PlayerId Player { get; }
        public Card Card { get; }

        public ActionPlayed(PlayerId player, Card card)
        {
            Player = player;
            Card = card;
        }
    }

    /// <summary>
    /// A Tax Levy was played, with any Double Tax, and went to the Played Pile: it charges <see cref="Amount"/> Crystals,
    /// the Tax of <see cref="System"/> doubled for each Double Tax. Each target's <see cref="ShieldDecisionRequired"/>
    /// and payment follow, target by target.
    /// </summary>
    public sealed class TaxLevied : GameEvent
    {
        public PlayerId Player { get; }
        public Card Levy { get; }
        public IReadOnlyList<Card> DoubleTaxes { get; }
        public StarSystemId System { get; }
        public int Amount { get; }

        public TaxLevied(PlayerId player, Card levy, IReadOnlyList<Card> doubleTaxes, StarSystemId system, int amount)
        {
            Player = player;
            Levy = levy;
            DoubleTaxes = doubleTaxes;
            System = system;
            Amount = amount;
        }
    }

    /// <summary><see cref="Payer"/> owes <see cref="Creditor"/> <see cref="Amount"/> Crystals; a <see cref="PaymentDecision"/> is now pending.</summary>
    public sealed class PaymentRequired : GameEvent
    {
        public PlayerId Payer { get; }
        public PlayerId Creditor { get; }
        public int Amount { get; }

        public PaymentRequired(PlayerId payer, PlayerId creditor, int amount)
        {
            Payer = payer;
            Creditor = creditor;
            Amount = amount;
        }
    }

    /// <summary>
    /// <see cref="Payer"/> handed <see cref="Cards"/> to <see cref="Creditor"/>: cash to the Vault, Planets to the table
    /// (a Dual Planet to the Star System it was in, see <see cref="DualPlanetJoined"/>). Empty when the payer had nothing payable.
    /// </summary>
    public sealed class PaymentMade : GameEvent
    {
        public PlayerId Payer { get; }
        public PlayerId Creditor { get; }
        public IReadOnlyList<Card> Cards { get; }

        /// <summary>
        /// The paid cards that came from the payer's Vault (money and banked Action Cards alike), in payment order. When the event is
        /// built without them, every paid card that is not a Planet or an add-on counts: those are the cards a Vault holds.
        /// </summary>
        public IReadOnlyList<Card> VaultCards { get; }

        /// <summary>This payment took every card from a previously nonempty Vault.</summary>
        public bool EmptiedVault { get; }

        /// <summary>
        /// Whether the payer paid nothing though their Table held cards: only Rogue Planets, which cannot be used to pay.
        /// </summary>
        public bool HeldOnlyRoguePlanets { get; }

        public PaymentMade(PlayerId payer, PlayerId creditor, IReadOnlyList<Card> cards, bool heldOnlyRoguePlanets = false,
            IReadOnlyList<Card> vaultCards = null, bool emptiedVault = false)
        {
            Payer = payer;
            Creditor = creditor;
            Cards = cards;
            HeldOnlyRoguePlanets = heldOnlyRoguePlanets;
            VaultCards = vaultCards ?? cards.Where(card => !card.Definition.IsPlanet && !card.Definition.IsAddOn).ToArray();
            EmptiedVault = emptiedVault;
        }
    }

    /// <summary><see cref="Player"/> may answer <see cref="Action"/> with a Raise Shields; a <see cref="ShieldDecision"/> is now pending.</summary>
    public sealed class ShieldDecisionRequired : GameEvent
    {
        public PlayerId Player { get; }
        public TargetedAction Action { get; }

        public ShieldDecisionRequired(PlayerId player, TargetedAction action)
        {
            Player = player;
            Action = action;
        }
    }

    /// <summary><see cref="Player"/> played the Raise Shields <see cref="Card"/> against <see cref="Action"/>, or against the target's Raise Shields.</summary>
    public sealed class ShieldsRaised : GameEvent
    {
        public PlayerId Player { get; }
        public Card Card { get; }
        public TargetedAction Action { get; }

        public ShieldsRaised(PlayerId player, Card card, TargetedAction action)
        {
            Player = player;
            Card = card;
            Action = action;
        }
    }

    /// <summary>
    /// The target let <see cref="Action"/> through, after the Shield Chain <see cref="Shields"/> (empty when
    /// nobody raised any). The events of its effect follow.
    /// </summary>
    public sealed class ActionAccepted : GameEvent
    {
        public TargetedAction Action { get; }
        public IReadOnlyList<Card> Shields { get; }

        public ActionAccepted(TargetedAction action, IReadOnlyList<Card> shields)
        {
            Action = action;
            Shields = shields;
        }
    }

    /// <summary>
    /// <see cref="Action"/> was cancelled for its target by the Shield Chain <see cref="Shields"/>; a Tax Levy's Double
    /// Taxes are cancelled with it.
    /// </summary>
    public sealed class ActionCancelled : GameEvent
    {
        public TargetedAction Action { get; }
        public IReadOnlyList<Card> Shields { get; }

        public ActionCancelled(TargetedAction action, IReadOnlyList<Card> shields)
        {
            Action = action;
            Shields = shields;
        }
    }

    /// <summary>
    /// <see cref="Player"/> received the Dual Planet <see cref="Card"/>, as payment or through a Spy Satellite or Planet
    /// Swap, and it joined <see cref="System"/>, the Star System it was in on its previous owner's table (ADR-0004).
    /// </summary>
    public sealed class DualPlanetJoined : GameEvent
    {
        public PlayerId Player { get; }
        public Card Card { get; }
        public StarSystemId System { get; }

        public DualPlanetJoined(PlayerId player, Card card, StarSystemId system)
        {
            Player = player;
            Card = card;
            System = system;
        }
    }

    /// <summary>
    /// <see cref="Player"/> received <see cref="Planet"/> into <see cref="System"/> and may place it on an Unassigned Rogue
    /// Planet; a <see cref="RoguePlanetDecision"/> is now pending.
    /// </summary>
    public sealed class RoguePlanetDecisionRequired : GameEvent
    {
        public PlayerId Player { get; }
        public Card Planet { get; }
        public StarSystemId System { get; }

        public RoguePlanetDecisionRequired(PlayerId player, Card planet, StarSystemId system)
        {
            Player = player;
            Planet = planet;
            System = system;
        }
    }

    /// <summary>
    /// <see cref="Player"/> took <see cref="Card"/> from <see cref="Victim"/>'s <see cref="System"/> with a Spy Satellite.
    /// The Planet joins the same Star System on the thief's table.
    /// </summary>
    public sealed class PlanetStolen : GameEvent
    {
        public PlayerId Player { get; }
        public PlayerId Victim { get; }
        public Card Card { get; }
        public StarSystemId System { get; }

        public PlanetStolen(PlayerId player, PlayerId victim, Card card, StarSystemId system)
        {
            Player = player;
            Victim = victim;
            Card = card;
            System = system;
        }
    }

    /// <summary>
    /// <see cref="Player"/> traded <see cref="Given"/> from their <see cref="GivenFrom"/> for <see cref="Opponent"/>'s
    /// <see cref="Taken"/> from their <see cref="TakenFrom"/> with a Planet Swap. Each Planet joins the same Star
    /// System on its receiver's table.
    /// </summary>
    public sealed class PlanetsSwapped : GameEvent
    {
        public PlayerId Player { get; }
        public PlayerId Opponent { get; }
        public Card Given { get; }
        public StarSystemId GivenFrom { get; }
        public Card Taken { get; }
        public StarSystemId TakenFrom { get; }

        public PlanetsSwapped(PlayerId player, PlayerId opponent, Card given, StarSystemId givenFrom, Card taken, StarSystemId takenFrom)
        {
            Player = player;
            Opponent = opponent;
            Given = given;
            GivenFrom = givenFrom;
            Taken = taken;
            TakenFrom = takenFrom;
        }
    }

    /// <summary>
    /// <see cref="Player"/> took <see cref="Victim"/>'s Complete System <see cref="Group"/>, with its add-ons, with a
    /// System Invasion. It stays one Complete System on the invader's table, Wildcard Planets included.
    /// </summary>
    public sealed class SystemInvaded : GameEvent
    {
        public PlayerId Player { get; }
        public PlayerId Victim { get; }
        public PlanetGroup Group { get; }

        public SystemInvaded(PlayerId player, PlayerId victim, PlanetGroup group)
        {
            Player = player;
            Victim = victim;
            Group = group;
        }
    }

    /// <summary>
    /// A Planet was placed on a table from the hand; a Rogue Planet laid unassigned has
    /// no <see cref="System"/>.
    /// </summary>
    public sealed class PlanetPlaced : GameEvent
    {
        public PlayerId Player { get; }
        public Card Card { get; }

        /// <summary>The Star System it was placed in; null for an Unassigned Rogue Planet.</summary>
        public StarSystemId? System { get; }

        public PlanetPlaced(PlayerId player, Card card, StarSystemId? system)
        {
            Player = player;
            Card = card;
            System = system;
        }
    }

    /// <summary>A Wildcard Planet moved on its owner's table; a Rogue Planet moved from or to unassigned has no <see cref="From"/> or <see cref="To"/>.</summary>
    public sealed class PlanetMoved : GameEvent
    {
        public PlayerId Player { get; }
        public Card Card { get; }

        /// <summary>The Star System it left; null when it was unassigned.</summary>
        public StarSystemId? From { get; }

        /// <summary>The Star System it went to; null when it became unassigned.</summary>
        public StarSystemId? To { get; }

        public PlanetMoved(PlayerId player, Card card, StarSystemId? from, StarSystemId? to)
        {
            Player = player;
            Card = card;
            From = from;
            To = to;
        }
    }

    /// <summary>A Space Station or Orbital Colony was placed on a Complete System of <see cref="System"/>.</summary>
    public sealed class AddOnPlaced : GameEvent
    {
        public PlayerId Player { get; }
        public Card Card { get; }
        public StarSystemId System { get; }

        public AddOnPlaced(PlayerId player, Card card, StarSystemId system)
        {
            Player = player;
            Card = card;
            System = system;
        }
    }

    /// <summary>
    /// A Planet Group of <see cref="System"/> stopped being complete, or lost its Space Station, so the add-ons it could
    /// no longer hold moved to <see cref="Player"/>'s Vault as cash.
    /// </summary>
    public sealed class AddOnsMovedToVault : GameEvent
    {
        public PlayerId Player { get; }
        public StarSystemId System { get; }
        public IReadOnlyList<Card> Cards { get; }

        public AddOnsMovedToVault(PlayerId player, StarSystemId system, IReadOnlyList<Card> cards)
        {
            Player = player;
            System = system;
            Cards = cards;
        }
    }

    /// <summary>
    /// An Unassigned Rogue Planet of <see cref="Player"/> joined the Planet just placed on it in <see cref="System"/>,
    /// played from the hand or received (ADR-0004).
    /// </summary>
    public sealed class RoguePlanetAssigned : GameEvent
    {
        public PlayerId Player { get; }
        public StarSystemId System { get; }

        /// <summary>The Rogue Planet that joined.</summary>
        public Card Card { get; }

        /// <summary>The received Planet its receiver placed on it (see <see cref="RoguePlanetDecision"/>); null for a Planet played from the hand.</summary>
        public Card ReceivedPlanet { get; }

        public RoguePlanetAssigned(PlayerId player, StarSystemId system, Card card, Card receivedPlanet = null)
        {
            Player = player;
            System = system;
            Card = card;
            ReceivedPlanet = receivedPlanet;
        }
    }

    /// <summary>
    /// Wildcard Rogue Planets of <see cref="Player"/> in <see cref="From"/> lost the other Planets of their Planet Group,
    /// so they became Unassigned Rogue Planets (ADR-0004).
    /// </summary>
    public sealed class RoguePlanetsUnassigned : GameEvent
    {
        public PlayerId Player { get; }
        public StarSystemId From { get; }
        public IReadOnlyList<Card> Cards { get; }

        public RoguePlanetsUnassigned(PlayerId player, StarSystemId from, IReadOnlyList<Card> cards)
        {
            Player = player;
            From = from;
            Cards = cards;
        }
    }

    /// <summary>
    /// The game is over: a player holds <see cref="CoreInfo.CompleteSystemsToWin"/> Complete Systems of distinct Star
    /// Systems, or the cards ran out in a Deck Exhaustion.
    /// </summary>
    public sealed class GameEnded : GameEvent
    {
        public GameOutcome Outcome { get; }

        public GameEnded(GameOutcome outcome) => Outcome = outcome;
    }
}
