using System.Collections.Generic;
using System.Linq;

namespace StarCartel.GameCore
{
    /// <summary>
    /// What the player a decision waits on may do now (see <see cref="Game.LegalMoves"/>). On their turn and in a Shield
    /// Chain the moves are ready <see cref="Commands"/>; a payment, a discard or a placement is described instead by
    /// <see cref="Payment"/>, <see cref="Discard"/> or <see cref="Placements"/>, from which the player builds their answer.
    /// A snapshot: later commands do not change it.
    /// </summary>
    public sealed class LegalMoves
    {
        private static readonly Command[] NoCommands = new Command[0];
        private static readonly PlanetPlacement[] NoPlacements = new PlanetPlacement[0];
        private static readonly (Card, Command)[] NoPlays = new (Card, Command)[0];

        private readonly IReadOnlyDictionary<int, IReadOnlyList<Command>> _playsByCard;

        /// <summary>The player a decision waits on: the active player, or the one who must answer the pending decision. Null once the game is over.</summary>
        public PlayerId? Player { get; }

        /// <summary>
        /// Every command the player may submit as it is. On their turn: ending it, each move of a Wildcard Planet on their
        /// table and every play of every card in hand. In a Shield Chain: each Raise Shields they may play, and declining.
        /// A Tax Levy is listed once for each number of Double Taxes, naming the first ones in hand; any others are alike.
        /// </summary>
        public IReadOnlyList<Command> Commands { get; }

        /// <summary>The payment the player must make, or null.</summary>
        public PaymentChoice Payment { get; }

        /// <summary>
        /// In a Shield Chain, the payment declining leads to: the target of a Bounty, Galactic Gala or Tax Levy who lets it
        /// through must pay with these cards next. Null when declining demands no payment: the action takes Planets, it
        /// stays cancelled, or the target has nothing to pay with.
        /// </summary>
        public PaymentChoice PaymentOnDecline { get; }

        /// <summary>The discard the player must make at the end of their turn, or null.</summary>
        public DiscardChoice Discard { get; }

        /// <summary>For each Wildcard Planet the player received, the Star Systems it can go to; empty unless a placement is pending.</summary>
        public IReadOnlyList<PlanetPlacement> Placements { get; }

        private LegalMoves(PlayerId? player, IReadOnlyList<(Card Card, Command Play)> plays, IReadOnlyList<Command> otherCommands,
            PaymentChoice payment, DiscardChoice discard, IReadOnlyList<PlanetPlacement> placements, PaymentChoice paymentOnDecline = null)
        {
            Player = player;
            Commands = otherCommands.Concat(plays.Select(p => p.Play)).ToArray();
            _playsByCard = plays.GroupBy(p => p.Card.InstanceId)
                .ToDictionary(g => g.Key, g => (IReadOnlyList<Command>)g.Select(p => p.Play).ToArray());
            Payment = payment;
            Discard = discard;
            Placements = placements ?? NoPlacements;
            PaymentOnDecline = paymentOnDecline;
        }

        /// <summary>
        /// The commands among <see cref="Commands"/> that play <paramref name="card"/> from the player's hand: into the
        /// Vault, onto the table, as an action with each of its targets, or as a Raise Shields. Empty for a card with no
        /// legal play now.
        /// </summary>
        public IReadOnlyList<Command> PlaysOf(Card card) =>
            _playsByCard.TryGetValue(card.InstanceId, out var plays) ? plays : NoCommands;

        internal static LegalMoves None { get; } = new LegalMoves(null, NoPlays, NoCommands, null, null, null);

        /// <summary>Moves given as commands: the plays of cards in hand, and the commands that play no card.</summary>
        internal static LegalMoves OfCommands(PlayerId player, IReadOnlyList<(Card Card, Command Play)> plays, IReadOnlyList<Command> otherCommands) =>
            new LegalMoves(player, plays, otherCommands, null, null, null);

        /// <summary>The answers in a Shield Chain, with the payment declining leads to, if any.</summary>
        internal static LegalMoves OfShieldDecision(PlayerId player, IReadOnlyList<(Card Card, Command Play)> raiseShieldsPlays,
            Command decline, PaymentChoice paymentOnDecline) =>
            new LegalMoves(player, raiseShieldsPlays, new[] { decline }, null, null, null, paymentOnDecline);

        internal static LegalMoves OfPayment(PlayerId player, PaymentChoice payment) =>
            new LegalMoves(player, NoPlays, NoCommands, payment, null, null);

        internal static LegalMoves OfDiscard(PlayerId player, DiscardChoice discard) =>
            new LegalMoves(player, NoPlays, NoCommands, null, discard, null);

        internal static LegalMoves OfPlacements(PlayerId player, IReadOnlyList<PlanetPlacement> placements) =>
            new LegalMoves(player, NoPlays, NoCommands, null, null, placements);
    }

    /// <summary>
    /// A payment to choose (answered with <see cref="PayDebt"/>): any of <see cref="Cards"/> worth at least
    /// <see cref="Amount"/> in total, or all of them when they are worth less.
    /// </summary>
    public sealed class PaymentChoice
    {
        /// <summary>The cards the payer can pay with: their Vault, their add-ons and their Planets except Rogue Planets.</summary>
        public IReadOnlyList<Card> Cards { get; }

        public int Amount { get; }

        /// <summary>The Crystals all of <see cref="Cards"/> are worth together; less than <see cref="Amount"/> when the payer is short.</summary>
        public int Value => Cards.Sum(c => c.Definition.CashValue);

        public PaymentChoice(IReadOnlyList<Card> cards, int amount)
        {
            Cards = cards;
            Amount = amount;
        }

        /// <summary>
        /// Whether paying with <paramref name="chosen"/>, distinct cards among <see cref="Cards"/>, settles the payment:
        /// they are worth at least <see cref="Amount"/>, or they are all of <see cref="Cards"/>.
        /// </summary>
        public bool Accepts(IReadOnlyCollection<Card> chosen) =>
            chosen.Sum(c => c.Definition.CashValue) >= Amount || chosen.Count == Cards.Count;

        /// <summary>
        /// The cheapest cards that settle the payment: the smallest total Cash Value of at least <see cref="Amount"/>,
        /// keeping as many Planets on the Table as that allows and then paying with as few cards as it allows; all of
        /// <see cref="Cards"/> when they are worth less.
        /// </summary>
        public IReadOnlyList<Card> Cheapest()
        {
            if (Value <= Amount) return Cards.Where(c => Value < Amount || c.Definition.CashValue > 0).ToArray();
            // For each total, the best cards found so far that add up to exactly it; null for a total not reached yet.
            var best = new List<Card>[Value + 1];
            best[0] = new List<Card>();
            foreach (var card in Cards)
            {
                var value = card.Definition.CashValue;
                if (value == 0) continue;
                for (var total = Value; total >= value; total--)
                {
                    var without = best[total - value];
                    if (without == null) continue;
                    var with = new List<Card>(without) { card };
                    if (best[total] == null || IsBetter(with, best[total])) best[total] = with;
                }
            }
            return Enumerable.Range(Amount, Value - Amount + 1).Select(total => best[total]).First(cards => cards != null);
        }

        /// <summary>Whether paying with <paramref name="cards"/> keeps more Planets than <paramref name="other"/> of the same total, or uses fewer cards.</summary>
        private static bool IsBetter(List<Card> cards, List<Card> other)
        {
            var planets = cards.Count(c => c.Definition.IsPlanet);
            var otherPlanets = other.Count(c => c.Definition.IsPlanet);
            return planets != otherPlanets ? planets < otherPlanets : cards.Count < other.Count;
        }
    }

    /// <summary>A discard to choose (answered with <see cref="DiscardCards"/>): exactly <see cref="Count"/> of <see cref="Cards"/>.</summary>
    public sealed class DiscardChoice
    {
        /// <summary>The cards in the player's hand.</summary>
        public IReadOnlyList<Card> Cards { get; }

        public int Count { get; }

        public DiscardChoice(IReadOnlyList<Card> cards, int count)
        {
            Cards = cards;
            Count = count;
        }
    }

    /// <summary>A received Wildcard Planet and the Star Systems it can go to (answered with <see cref="PlaceReceivedPlanets"/>).</summary>
    public sealed class PlanetPlacement
    {
        public Card Card { get; }
        public IReadOnlyList<StarSystemId> Systems { get; }

        public PlanetPlacement(Card card, IReadOnlyList<StarSystemId> systems)
        {
            Card = card;
            Systems = systems;
        }
    }
}
