using System;
using System.Collections.Generic;
using System.Linq;

namespace StarCartel.GameCore
{
    /// <summary>
    /// What the player a decision waits on may do now (see <see cref="Game.LegalMoves"/>). On their turn and in a Shield
    /// Chain the moves are ready <see cref="Commands"/>; a payment or a discard is described instead by
    /// <see cref="Payment"/> or <see cref="Discard"/>, from which the player builds their answer.
    /// A snapshot: later commands do not change it.
    /// </summary>
    public sealed class LegalMoves
    {
        private static readonly Command[] NoCommands = new Command[0];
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

        private LegalMoves(PlayerId? player, IReadOnlyList<Command> commands, IReadOnlyDictionary<int, IReadOnlyList<Command>> playsByCard,
            PaymentChoice payment, DiscardChoice discard, PaymentChoice paymentOnDecline)
        {
            Player = player;
            Commands = commands;
            _playsByCard = playsByCard;
            Payment = payment;
            Discard = discard;
            PaymentOnDecline = paymentOnDecline;
        }

        private LegalMoves(PlayerId? player, IReadOnlyList<(Card Card, Command Play)> plays, IReadOnlyList<Command> otherCommands,
            PaymentChoice payment, DiscardChoice discard, PaymentChoice paymentOnDecline = null)
        {
            Player = player;
            Commands = otherCommands.Concat(plays.Select(p => p.Play)).ToArray();
            _playsByCard = plays.GroupBy(p => p.Card.InstanceId)
                .ToDictionary(g => g.Key, g => (IReadOnlyList<Command>)g.Select(p => p.Play).ToArray());
            Payment = payment;
            Discard = discard;
            PaymentOnDecline = paymentOnDecline;
        }

        /// <summary>
        /// The commands among <see cref="Commands"/> that play <paramref name="card"/> from the player's hand: into the
        /// Vault, onto the table, as an action with each of its targets, or as a Raise Shields. Empty for a card with no
        /// legal play now.
        /// </summary>
        public IReadOnlyList<Command> PlaysOf(Card card) =>
            _playsByCard.TryGetValue(card.InstanceId, out var plays) ? plays : NoCommands;

        /// <summary>
        /// These moves with only the <see cref="Commands"/> that <paramref name="allowed"/> accepts, and only those plays of
        /// each card. A payment or a discard to choose stays as it is. A narrowing of what is legal, never a widening.
        /// </summary>
        public LegalMoves Restrict(Func<Command, bool> allowed) => new LegalMoves(Player,
            Commands.Where(allowed).ToArray(),
            _playsByCard.ToDictionary(p => p.Key, p => (IReadOnlyList<Command>)p.Value.Where(allowed).ToArray()),
            Payment, Discard, PaymentOnDecline);

        /// <summary>
        /// Whether the player a decision waits on has no real choice: a payment or a discard that is forced, or exactly one
        /// command to submit (ending their turn with nothing to play, declining with no Raise Shields in hand).
        /// </summary>
        public bool HasSingleOption =>
            Payment != null ? Payment.IsForced : Discard != null ? Discard.IsForced : Commands.Count == 1;

        internal static LegalMoves None { get; } = new LegalMoves(null, NoPlays, NoCommands, null, null);

        /// <summary>Moves given as commands: the plays of cards in hand, and the commands that play no card.</summary>
        internal static LegalMoves OfCommands(PlayerId player, IReadOnlyList<(Card Card, Command Play)> plays, IReadOnlyList<Command> otherCommands) =>
            new LegalMoves(player, plays, otherCommands, null, null);

        /// <summary>The answers in a Shield Chain, with the payment declining leads to, if any.</summary>
        internal static LegalMoves OfShieldDecision(PlayerId player, IReadOnlyList<(Card Card, Command Play)> raiseShieldsPlays,
            Command decline, PaymentChoice paymentOnDecline) =>
            new LegalMoves(player, raiseShieldsPlays, new[] { decline }, null, null, paymentOnDecline);

        internal static LegalMoves OfPayment(PlayerId player, PaymentChoice payment) =>
            new LegalMoves(player, NoPlays, NoCommands, payment, null);

        internal static LegalMoves OfDiscard(PlayerId player, DiscardChoice discard) =>
            new LegalMoves(player, NoPlays, NoCommands, null, discard);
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

        /// <summary>
        /// The cards of <see cref="Cards"/> that belong to a Complete System of the payer: its Planets and its add-ons.
        /// <see cref="AutoPick"/> leaves them alone unless it has to.
        /// </summary>
        public IReadOnlyCollection<Card> CompleteSystemCards { get; }

        public PaymentChoice(IReadOnlyList<Card> cards, int amount, IReadOnlyCollection<Card> completeSystemCards = null)
        {
            Cards = cards;
            Amount = amount;
            CompleteSystemCards = completeSystemCards ?? new Card[0];
        }

        /// <summary>
        /// Whether paying with <paramref name="chosen"/>, distinct cards among <see cref="Cards"/>, settles the payment:
        /// they are worth at least <see cref="Amount"/>, or they are all of <see cref="Cards"/>.
        /// </summary>
        public bool Accepts(IReadOnlyCollection<Card> chosen) =>
            chosen.Sum(c => c.Definition.CashValue) >= Amount || chosen.Count == Cards.Count;

        /// <summary>
        /// Whether the payer has no real choice: they must give everything they have (it is worth no more than the
        /// debt), or only one of their cards is worth anything. Cards worth nothing are not a choice.
        /// </summary>
        public bool IsForced => Value <= Amount || Cards.Count(c => c.Definition.CashValue > 0) <= 1;

        /// <summary>
        /// The cheapest cards that settle the payment: the smallest total Cash Value of at least <see cref="Amount"/>,
        /// keeping as many Planets on the Table as that allows and then paying with as few cards as it allows; all of
        /// <see cref="Cards"/> when they are worth less.
        /// </summary>
        public IReadOnlyList<Card> Cheapest() => Cheapest(Cards, Amount);

        /// <summary>
        /// The cheapest covering payment from the payer's Vault. When the Vault is short, gives the whole Vault
        /// and the cheapest Table cards outside Complete Systems that cover the rest; only when those fall short, the
        /// cheapest Table cards of any kind (a Complete System's Planet or add-on, even if that overpays). Everything
        /// when the payer cannot cover the debt.
        /// </summary>
        public IReadOnlyList<Card> AutoPick(IReadOnlyList<Card> vault)
        {
            if (Value < Amount) return Cards.ToArray();
            var vaultIds = new HashSet<int>(vault.Select(c => c.InstanceId));
            var vaultCards = Cards.Where(c => vaultIds.Contains(c.InstanceId)).ToArray();
            var vaultValue = vaultCards.Sum(c => c.Definition.CashValue);
            if (vaultValue >= Amount) return Cheapest(vaultCards, Amount);

            var tableCards = Cards.Where(c => !vaultIds.Contains(c.InstanceId)).ToArray();
            var left = Amount - vaultValue;
            var outsideCompleteSystems = tableCards.Where(c => !CompleteSystemCards.Contains(c)).ToArray();
            var fromTable = outsideCompleteSystems.Sum(c => c.Definition.CashValue) >= left
                ? Cheapest(outsideCompleteSystems, left)
                : Cheapest(tableCards, left);
            return vaultCards.Concat(fromTable).ToArray();
        }

        private static IReadOnlyList<Card> Cheapest(IReadOnlyList<Card> cards, int amount)
        {
            var available = cards.Sum(c => c.Definition.CashValue);
            if (available <= amount) return cards.Where(c => available < amount || c.Definition.CashValue > 0).ToArray();
            // For each total, the best cards found so far that add up to exactly it; null for a total not reached yet.
            var best = new List<Card>[available + 1];
            best[0] = new List<Card>();
            foreach (var card in cards)
            {
                var value = card.Definition.CashValue;
                if (value == 0) continue;
                for (var total = available; total >= value; total--)
                {
                    var without = best[total - value];
                    if (without == null) continue;
                    var with = new List<Card>(without) { card };
                    if (best[total] == null || IsBetter(with, best[total])) best[total] = with;
                }
            }
            return Enumerable.Range(amount, available - amount + 1).Select(total => best[total]).First(pick => pick != null);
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

        /// <summary>Whether the player has no real choice: the whole hand goes.</summary>
        public bool IsForced => Count >= Cards.Count;

        public DiscardChoice(IReadOnlyList<Card> cards, int count)
        {
            Cards = cards;
            Count = count;
        }
    }
}
