using System.Collections.Generic;
using System.Linq;

namespace StarCartel.GameCore
{
    /// <summary>
    /// An action card played against one player that has not taken effect yet: <see cref="Target"/> may still answer it
    /// with Raise Shields (see <see cref="ShieldDecision"/>). An action against every opponent is one of these per target.
    /// </summary>
    public sealed class TargetedAction
    {
        private static readonly Card[] NoCards = new Card[0];

        /// <summary>The player who played the action.</summary>
        public PlayerId Player { get; }

        public PlayerId Target { get; }

        /// <summary>The action card: a Bounty, Galactic Gala, Tax Levy, Spy Satellite, Planet Swap or System Invasion.</summary>
        public Card Card { get; }

        /// <summary>The Double Taxes played with a Tax Levy; a Raise Shields cancels them together with it.</summary>
        public IReadOnlyList<Card> DoubleTaxes { get; }

        /// <summary>The Crystals the target is to pay, or 0 for an action that moves Planets.</summary>
        public int Amount { get; }

        /// <summary>
        /// The target's Planet the action takes: the one a Spy Satellite steals or a Planet Swap takes, or one of the
        /// Complete System a System Invasion takes. Null for an action that demands Crystals.
        /// </summary>
        public Card Planet { get; }

        /// <summary>The player's own Planet a Planet Swap gives the target, or null.</summary>
        public Card GivenPlanet { get; }

        private TargetedAction(PlayerId player, PlayerId target, Card card, IReadOnlyList<Card> doubleTaxes, int amount,
            Card planet, Card givenPlanet)
        {
            Player = player;
            Target = target;
            Card = card;
            DoubleTaxes = doubleTaxes ?? NoCards;
            Amount = amount;
            Planet = planet;
            GivenPlanet = givenPlanet;
        }

        /// <summary>A Bounty, Galactic Gala or Tax Levy (with its Double Taxes) that makes the target pay <paramref name="amount"/>.</summary>
        public static TargetedAction Demand(PlayerId player, PlayerId target, Card card, int amount, IReadOnlyList<Card> doubleTaxes = null) =>
            new TargetedAction(player, target, card, doubleTaxes, amount, null, null);

        /// <summary>A Spy Satellite, Planet Swap or System Invasion aimed at the target's <paramref name="planet"/>.</summary>
        public static TargetedAction AgainstPlanet(PlayerId player, PlayerId target, Card card, Card planet, Card givenPlanet = null) =>
            new TargetedAction(player, target, card, null, 0, planet, givenPlanet);

        public override string ToString() =>
            $"{Card.InstanceId}{string.Concat(DoubleTaxes.Select(c => "+" + c.InstanceId))}:{Player}->{Target}," +
            $"{Amount},{Planet?.InstanceId},{GivenPlanet?.InstanceId}";
    }
}
