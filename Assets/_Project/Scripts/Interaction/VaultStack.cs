using System.Collections.Generic;
using System.Linq;
using StarCartel.GameCore;

namespace StarCartel.Interaction
{
    /// <summary>
    /// One Value Stack of the viewer's Vault while they pay: every Vault card of one Cash Value, with how many of them are
    /// picked for the payment. A Vault holds at most one stack per Cash Value, however many cards it holds.
    /// </summary>
    public sealed class VaultStack
    {
        /// <summary>The Cash Value every card of the stack has.</summary>
        public int CashValue { get; }

        /// <summary>The label over the stack's pile: its value and how many cards it holds, such as "5◆ ×1".</summary>
        public string Label => $"{Crystals.Format(CashValue)} ×{Count}";

        /// <summary>The stack's cards in Vault order.</summary>
        public IReadOnlyList<Card> Cards { get; }

        /// <summary>How many cards the stack holds.</summary>
        public int Count => Cards.Count;

        /// <summary>How many of its cards are picked.</summary>
        public int Picked { get; }

        /// <summary>The card a click on the stack picks: its last card not picked yet; null when all are picked.</summary>
        public Card TopUnpicked { get; }

        /// <summary>The picked card a click puts back first: its last picked card; null when none is picked.</summary>
        public Card TopPicked { get; }

        internal VaultStack(int cashValue, IReadOnlyList<Card> cards, IReadOnlyCollection<int> chosen)
        {
            CashValue = cashValue;
            Cards = cards;
            var picked = cards.Where(c => chosen.Contains(c.InstanceId)).ToArray();
            Picked = picked.Length;
            TopPicked = picked.LastOrDefault();
            TopUnpicked = cards.LastOrDefault(c => !chosen.Contains(c.InstanceId));
        }

        /// <summary>The stacks of <paramref name="vault"/>, from the highest Cash Value, with <paramref name="chosen"/> (instance ids) picked.</summary>
        internal static IReadOnlyList<VaultStack> Of(IReadOnlyList<Card> vault, IReadOnlyCollection<int> chosen) =>
            vault.GroupBy(c => c.Definition.CashValue)
                .OrderByDescending(g => g.Key)
                .Select(g => new VaultStack(g.Key, g.ToArray(), chosen))
                .ToArray();
    }
}
