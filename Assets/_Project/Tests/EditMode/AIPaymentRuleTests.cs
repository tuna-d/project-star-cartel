using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using StarCartel.AI;
using StarCartel.GameCore;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    /// <summary>
    /// How an AI Player pays a debt, at every Difficulty: from its Vault first, Planets only when the Vault cannot cover
    /// the debt, and never a Planet that completes one of the receiver's Planet Groups while anything else would do.
    /// P0 is the receiver and P1 the AI Player that pays.
    /// </summary>
    public class AIPaymentRuleTests
    {
        private static readonly CardDefinition Cassiopeia =
            new CardDefinition("planet.cassiopeia", CardKind.Planet, 3, new[] { StarSystemId.Cassiopeia });

        /// <summary>One AI Player of each Difficulty, Easy and Hard with a few seeds, each by a name that reads in the test report.</summary>
        public static IEnumerable<TestCaseData> Policies()
        {
            yield return new TestCaseData(new NormalPolicy()).SetName("Normal");
            for (var seed = 1UL; seed <= 5; seed++) yield return new TestCaseData(new EasyPolicy(new Pcg32(seed))).SetName($"Easy seed {seed}");
            for (var seed = 1UL; seed <= 2; seed++) yield return new TestCaseData(new HardPolicy(new Pcg32(seed), 3)).SetName($"Hard seed {seed}");
        }

        [TestCaseSource(nameof(Policies))]
        public void WithAVaultThatCoversTheDebt_PaysFromTheVaultOnly(IPolicy policy)
        {
            // A Bounty of 5. The Vault holds 6; the three lone Planets on the table are worth exactly 5 and would be cheap to give.
            var game = Owing(Bounty, new[] { Phoenix }, new[] { Money5, Money1, Lyra, Phoenix, Orion });

            var paid = Pay(policy, game);

            Assert.IsTrue(paid.All(c => c.Kind == CardKind.Money), Describe(paid));
        }

        [TestCaseSource(nameof(Policies))]
        public void WithAVaultThatCoversTheDebt_NeverGivesTheCompletingPlanet(IPolicy policy)
        {
            // The receiver holds one of Draco's two Planets. Money covers a Galactic Gala of 2, so Draco stays home.
            var game = Owing(GalacticGala, new[] { Draco }, new[] { Money2, Draco });

            var paid = Pay(policy, game);

            CollectionAssert.AreEqual(new[] { Money2 }, paid);
        }

        [TestCaseSource(nameof(Policies))]
        public void WhenTheVaultCannotCoverTheDebt_GivesItAllBeforeAnyTableCard(IPolicy policy)
        {
            // A Bounty of 5: Money1 first, then the 4 that Phoenix and Orion make up together.
            var game = Owing(Bounty, new CardDefinition[0], new[] { Money1, Phoenix, Orion });

            var paid = Pay(policy, game);

            CollectionAssert.AreEquivalent(new[] { Money1, Phoenix, Orion }, paid);
        }

        [TestCaseSource(nameof(Policies))]
        public void WhenTheVaultCannotCoverTheDebt_NeverGivesThePlanetThatCompletesAPlanetGroup_WhileAnythingElseCovers(IPolicy policy)
        {
            // A Bounty of 5 against a Vault of 1: Draco alone would make 4 and complete the receiver's Draco, Phoenix and Orion make 4 too.
            var game = Owing(Bounty, new[] { Draco }, new[] { Money1, Draco, Phoenix, Orion });

            var paid = Pay(policy, game);

            CollectionAssert.AreEquivalent(new[] { Money1, Phoenix, Orion }, paid);
        }

        [TestCaseSource(nameof(Policies))]
        public void WhenOnlyACompletingPlanetCoversTheDebt_StillPaysWithIt(IPolicy policy)
        {
            // Draco is the only way to find the 4 beyond the Vault's 1, and it completes the receiver's Draco: the debt is still paid.
            var game = Owing(Bounty, new[] { Draco }, new[] { Money1, Draco, Lyra });

            var paid = Pay(policy, game);

            CollectionAssert.Contains(paid, Draco);
            CollectionAssert.Contains(paid, Money1);
        }

        [TestCaseSource(nameof(Policies))]
        public void WhenOnlyTableCardsCanCoverTheDebt_GivesTheSetThatHelpsTheReceiverLeast(IPolicy policy)
        {
            // A Galactic Gala of 2 and no Vault. Andromeda and Cassiopeia cost their owner the same; Andromeda would take
            // the receiver, who holds one, from one Planet to two, and Cassiopeia from none to one.
            var game = Owing(GalacticGala, new[] { Andromeda }, new[] { Andromeda, Cassiopeia });

            var paid = Pay(policy, game);

            CollectionAssert.AreEqual(new[] { Cassiopeia }, paid);
        }

        /// <summary>
        /// A game in which P0 holds <paramref name="receiverPlanets"/> on their table and plays <paramref name="action"/> on P1,
        /// who holds <paramref name="payerCards"/> (Money goes to the Vault, Planets to their Star System), and P1's payment is
        /// pending. Nobody holds a Raise Shields.
        /// </summary>
        private static Game Owing(CardDefinition action, IReadOnlyList<CardDefinition> receiverPlanets, IReadOnlyList<CardDefinition> payerCards)
        {
            // The full deck, so that Hard can deal possible games from what its view shows.
            var game = FullDeckGameWhere(new[] { action }.Concat(receiverPlanets).ToArray(), payerCards.ToArray());
            var arranged = new HashSet<string>(new[] { action }.Concat(receiverPlanets).Concat(payerCards).Select(c => c.Id));
            var turns = new[] { (P0: Take(receiverPlanets, 0), P1: Take(payerCards, 0)), (P0: Take(receiverPlanets, 3), P1: Take(payerCards, 3)) };
            foreach (var turn in turns)
            {
                Put(game, P0, turn.P0);
                EndTurnKeepingTheCards(game, P0, arranged);
                Put(game, P1, turn.P1);
                EndTurnKeepingTheCards(game, P1, arranged);
            }
            var play = game.LegalMoves().PlaysOf(InHand(game, P0, action)).First(c => c is PlayAction);
            GameAssert.AcceptedUnshielded(game, play);
            Assert.IsInstanceOf<PaymentDecision>(game.PendingDecision);
            Assert.AreEqual(P1, game.PendingDecision.Player);
            return game;
        }

        private static IReadOnlyList<CardDefinition> Take(IReadOnlyList<CardDefinition> cards, int skip) => cards.Skip(skip).Take(3).ToList();

        private static void Put(Game game, PlayerId player, IEnumerable<CardDefinition> cards)
        {
            foreach (var card in cards)
            {
                var id = InHand(game, player, card).InstanceId;
                GameAssert.Accepted(game, card.IsPlanet ? (Command)new PlacePlanet(player, id, card.Systems[0]) : new PlayToVault(player, id));
            }
        }

        /// <summary>Ends the turn, discarding cards of the deck's own beyond seven (never one of the <paramref name="arranged"/> definitions), so the arranged cards stay where they are.</summary>
        private static void EndTurnKeepingTheCards(Game game, PlayerId player, ISet<string> arranged)
        {
            var excess = game.ViewFor(player).Hand.Count - CoreInfo.MaxHandSizeAtTurnEnd;
            if (excess <= 0)
            {
                GameAssert.Accepted(game, new EndTurn(player));
                return;
            }
            GameAssert.Accepted(game, new EndTurn(player, forced: true));
            var filler = game.ViewFor(player).Hand.Where(c => !arranged.Contains(c.Definition.Id)).Take(excess).Select(c => c.InstanceId).ToArray();
            GameAssert.Accepted(game, new DiscardCards(player, filler));
        }

        /// <summary>The definitions of the cards the policy pays with, after the game accepted its payment.</summary>
        private static List<CardDefinition> Pay(IPolicy policy, Game game)
        {
            var view = game.ViewFor(P1);
            var moves = game.LegalMoves();
            var pay = (PayDebt)policy.Decide(view, moves).Command;
            var held = view.Vaults[P1].Concat(view.Tables[P1].SelectMany(g => g.Cards.Concat(g.AddOns))).ToList();
            var paid = pay.CardIds.Select(id => held.Single(c => c.InstanceId == id).Definition).ToList();
            GameAssert.Accepted(game, pay);
            return paid;
        }

        private static string Describe(IEnumerable<CardDefinition> cards) => string.Join(", ", cards.Select(c => c.Id));
    }
}
