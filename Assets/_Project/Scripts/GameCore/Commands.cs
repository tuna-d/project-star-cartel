using System.Collections.Generic;

namespace StarCartel.GameCore
{
    /// <summary>A request from a player. <see cref="Game.Execute"/> validates it and either applies it or rejects it.</summary>
    public abstract class Command
    {
        public PlayerId Player { get; }

        protected Command(PlayerId player) => Player = player;
    }

    /// <summary>
    /// Ends the turn; over the hand limit the player then discards (see <see cref="DiscardDecision"/>). While the player has
    /// plays left and more than <see cref="CoreInfo.MaxHandSizeAtTurnEnd"/> cards it is rejected (ADR 0007), unless it is
    /// <see cref="Forced"/>: the turn then ends whatever the hand and plays. A forced End Turn is never a legal move; only
    /// the side that owns the Turn Timer sends it, when time runs out.
    /// </summary>
    public sealed class EndTurn : Command
    {
        public bool Forced { get; }

        public EndTurn(PlayerId player, bool forced = false) : base(player) => Forced = forced;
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

    /// <summary>
    /// Plays an action card from the hand for its effect; the card then goes to the discard pile. Uses one of the turn's
    /// plays. Actions aimed at one player (Bounty) name them as <see cref="Target"/>; the others take no target.
    /// </summary>
    public sealed class PlayAction : Command
    {
        public int CardId { get; }
        public PlayerId? Target { get; }

        public PlayAction(PlayerId player, int cardId, PlayerId? target = null) : base(player)
        {
            CardId = cardId;
            Target = target;
        }
    }

    /// <summary>
    /// Plays a Spy Satellite from the hand to take <see cref="PlanetId"/>, a Planet an opponent holds in a Star System
    /// that is not complete, onto the player's table. Uses one of the turn's plays; the card goes to the discard pile.
    /// </summary>
    public sealed class PlaySpySatellite : Command
    {
        public int CardId { get; }
        public int PlanetId { get; }

        public PlaySpySatellite(PlayerId player, int cardId, int planetId) : base(player)
        {
            CardId = cardId;
            PlanetId = planetId;
        }
    }

    /// <summary>
    /// Plays a Planet Swap from the hand to trade <see cref="GivenPlanetId"/>, one of the player's Planets, for
    /// <see cref="TakenPlanetId"/>, an opponent's Planet; neither may be in a Complete System. Uses one of the turn's
    /// plays; the card goes to the discard pile.
    /// </summary>
    public sealed class PlayPlanetSwap : Command
    {
        public int CardId { get; }
        public int GivenPlanetId { get; }
        public int TakenPlanetId { get; }

        public PlayPlanetSwap(PlayerId player, int cardId, int givenPlanetId, int takenPlanetId) : base(player)
        {
            CardId = cardId;
            GivenPlanetId = givenPlanetId;
            TakenPlanetId = takenPlanetId;
        }
    }

    /// <summary>
    /// Plays a System Invasion from the hand to take an opponent's whole Complete System, with its add-ons, onto the
    /// player's table. <see cref="PlanetId"/> names any Planet of that Complete System. Uses one of the turn's plays; the
    /// card goes to the discard pile.
    /// </summary>
    public sealed class PlaySystemInvasion : Command
    {
        public int CardId { get; }
        public int PlanetId { get; }

        public PlaySystemInvasion(PlayerId player, int cardId, int planetId) : base(player)
        {
            CardId = cardId;
            PlanetId = planetId;
        }
    }

    /// <summary>
    /// Plays a Regional or Universal Tax Levy from the hand, charging the current Tax of <see cref="System"/>: a Regional
    /// Tax Levy names one of its two printed Star Systems and charges every opponent, a Universal Tax Levy names any Star
    /// System and charges the one opponent in <see cref="Target"/>. Each Double Tax in <see cref="DoubleTaxCardIds"/>
    /// doubles the amount. The Tax Levy and every Double Tax each use one of the turn's plays and go to the discard pile.
    /// </summary>
    public sealed class PlayTaxLevy : Command
    {
        private static readonly int[] NoCards = new int[0];

        public int CardId { get; }
        public StarSystemId System { get; }
        public PlayerId? Target { get; }
        public IReadOnlyList<int> DoubleTaxCardIds { get; }

        public PlayTaxLevy(PlayerId player, int cardId, StarSystemId system, PlayerId? target = null,
            IReadOnlyList<int> doubleTaxCardIds = null) : base(player)
        {
            CardId = cardId;
            System = system;
            Target = target;
            DoubleTaxCardIds = doubleTaxCardIds ?? NoCards;
        }

        /// <summary>What a Tax Levy charges for a Star System of Tax <paramref name="tax"/>: doubled for each Double Tax.</summary>
        public static int Amount(int tax, int doubleTaxes) => tax << doubleTaxes;
    }

    /// <summary>Answer to a <see cref="PaymentDecision"/>: the instance ids of the cards from the payer's Vault and table to pay with.</summary>
    public sealed class PayDebt : Command
    {
        public IReadOnlyList<int> CardIds { get; }

        public PayDebt(PlayerId player, IReadOnlyList<int> cardIds) : base(player) => CardIds = cardIds;
    }

    /// <summary>
    /// Answer to a <see cref="ShieldDecision"/>: plays a Raise Shields from the hand to cancel the action, or to restore
    /// it when answering the target's Raise Shields. The card goes to the discard pile. It uses one of the turn's plays
    /// only when the active player plays it.
    /// </summary>
    public sealed class PlayRaiseShields : Command
    {
        public int CardId { get; }

        public PlayRaiseShields(PlayerId player, int cardId) : base(player) => CardId = cardId;
    }

    /// <summary>Answer to a <see cref="ShieldDecision"/>: plays no Raise Shields, which ends the chain.</summary>
    public sealed class DeclineShields : Command
    {
        public DeclineShields(PlayerId player) : base(player) { }
    }

    /// <summary>
    /// Places a Planet, Dual Planet or Rogue Planet from the hand into one of the player's Star Systems, or a Rogue Planet
    /// outside every Star System as an Unassigned Rogue Planet when <see cref="System"/> is null (ADR-0004). A Rogue
    /// Planet joins a Star System only where a Planet that is not a Rogue Planet has room for it. Uses one of the turn's
    /// plays.
    /// </summary>
    public sealed class PlacePlanet : Command
    {
        public int CardId { get; }

        /// <summary>The Star System to place it in; null to lay a Rogue Planet unassigned.</summary>
        public StarSystemId? System { get; }

        /// <summary>
        /// Whether the Planet is placed on one of the player's Unassigned Rogue Planets, which joins its Planet Group; any
        /// other stays unassigned (ADR-0004). Only for a Planet or Dual Planet, and only when its Planet Group has room.
        /// </summary>
        public bool OnUnassignedRoguePlanet { get; }

        public PlacePlanet(PlayerId player, int cardId, StarSystemId? system, bool onUnassignedRoguePlanet = false) : base(player)
        {
            CardId = cardId;
            System = system;
            OnUnassignedRoguePlanet = onUnassignedRoguePlanet;
        }
    }

    /// <summary>
    /// Answer to a <see cref="RoguePlanetDecision"/>: the received Planet is placed on one of the player's Unassigned Rogue
    /// Planets, which joins its Planet Group, or as usual, leaving them unassigned (ADR-0004). Uses no play.
    /// </summary>
    public sealed class PlaceReceivedPlanet : Command
    {
        public bool OnUnassignedRoguePlanet { get; }

        public PlaceReceivedPlanet(PlayerId player, bool onUnassignedRoguePlanet) : base(player) =>
            OnUnassignedRoguePlanet = onUnassignedRoguePlanet;
    }

    /// <summary>
    /// Places a Space Station or Orbital Colony from the hand on one of the player's Complete Systems of
    /// <see cref="System"/>. Uses one of the turn's plays.
    /// </summary>
    public sealed class PlaceAddOn : Command
    {
        public int CardId { get; }
        public StarSystemId System { get; }

        public PlaceAddOn(PlayerId player, int cardId, StarSystemId system) : base(player)
        {
            CardId = cardId;
            System = system;
        }
    }

    /// <summary>
    /// Moves a Dual Planet or Rogue Planet already on the player's table to another valid Star System, or a Rogue Planet
    /// between a Planet Group and unassigned. Uses one of the turn's plays (ADR-0004).
    /// </summary>
    public sealed class MovePlanet : Command
    {
        public int CardId { get; }

        /// <summary>The Star System to move it to; null to make a Rogue Planet unassigned.</summary>
        public StarSystemId? System { get; }

        public MovePlanet(PlayerId player, int cardId, StarSystemId? system) : base(player)
        {
            CardId = cardId;
            System = system;
        }
    }
}
