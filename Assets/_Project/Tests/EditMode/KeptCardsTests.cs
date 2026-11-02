using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using StarCartel.AI;
using StarCartel.GameCore;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    /// <summary>
    /// No AI Player puts Raise Shields or System Invasion into its Vault, unless ending the turn would make it discard one
    /// of them and it has a play left; it discards them last. Every Difficulty is checked, Hard included, whose
    /// play-outs follow the same rule. Hard searches possible games built by <see cref="Game.Determinize"/>, which needs
    /// a game of the full deck; a decision with a single move it takes without searching.
    /// </summary>
    public class KeptCardsTests
    {
        private static readonly CardDefinition Money10 = new CardDefinition("money.10", CardKind.Money, 10);

        private static IPolicy PolicyFor(Difficulty difficulty, ulong seed = 1) =>
            difficulty == Difficulty.Hard ? new HardPolicy(new Pcg32(seed), 2) : Difficulties.PolicyFor(difficulty, new Pcg32(seed));

        private static Command Decide(IPolicy policy, Game game)
        {
            var moves = game.LegalMoves();
            return policy.Decide(game.ViewFor(moves.Player.Value), moves).Command;
        }

        private static bool IsKept(CardDefinition card) =>
            card.ActionType == ActionType.RaiseShields || card.ActionType == ActionType.SystemInvasion;

        /// <summary>Lets <paramref name="policy"/> play P0's turn to its end, and returns every command it played.</summary>
        private static List<Command> PlayTurn(IPolicy policy, Game game)
        {
            var played = new List<Command>();
            while (game.Outcome == null && (game.PendingDecision?.Player ?? game.ActivePlayer) == P0)
            {
                var command = Decide(policy, game);
                GameAssert.Accepted(game, command);
                played.Add(command);
            }
            return played;
        }

        [TestCase(Difficulty.Easy)]
        [TestCase(Difficulty.Normal)]
        [TestCase(Difficulty.Hard)]
        public void APlayer_DoesNotBankRaiseShieldsOrSystemInvasion_WithAnEmptyVault(Difficulty difficulty)
        {
            // Five of them and two Planets in hand, nothing in the Vault: the cash would be welcome, but they stay in hand.
            var game = FullDeckGameWhere(new[] { RaiseShields, SystemInvasion, RaiseShields, SystemInvasion, RaiseShields, Lyra, Draco },
                new CardDefinition[0]);

            var played = PlayTurn(PolicyFor(difficulty), game);

            CollectionAssert.IsEmpty(game.ViewFor(P0).Vaults[P0].Where(c => IsKept(c.Definition)), string.Join(", ", played));
            Assert.AreEqual(5, game.ViewFor(P0).Hand.Count(c => IsKept(c.Definition)));
        }

        [TestCase(Difficulty.Easy)]
        [TestCase(Difficulty.Normal)]
        [TestCase(Difficulty.Hard)]
        public void APlayer_BanksThemRatherThanDiscard_WhenItHoldsNothingElse(Difficulty difficulty)
        {
            // Nine of them in hand on P0's second turn: two would be discarded, so two go to the Vault and seven stay.
            var game = GameWhereP0Holds(RaiseShields, SystemInvasion, RaiseShields, SystemInvasion, RaiseShields,
                RaiseShields, SystemInvasion, RaiseShields, SystemInvasion);
            GameAssert.Accepted(game, new EndTurn(P0));
            GameAssert.Accepted(game, new EndTurn(P1));
            Assert.AreEqual(9, game.ViewFor(P0).Hand.Count);

            var played = PlayTurn(PolicyFor(difficulty), game);

            Assert.AreEqual(2, played.OfType<PlayToVault>().Count(), string.Join(", ", played));
            Assert.IsFalse(played.OfType<DiscardCards>().Any(), string.Join(", ", played));
            Assert.AreEqual(7, game.ViewFor(P0).Hand.Count);
            Assert.AreEqual(2, game.ViewFor(P0).Vaults[P0].Count);
        }

        [TestCase(Difficulty.Easy)]
        [TestCase(Difficulty.Normal)]
        public void APlayer_DiscardsThemLast_EvenBehindCardsWorthMoreInHand(Difficulty difficulty)
        {
            // Nine cards at the end of P0's second turn: the two discarded are Money, though Money worth 10 counts for
            // more in hand than either of them.
            var game = GameWhereP0Holds(RaiseShields, SystemInvasion, Money10, Money10, Money10, Money10, Money10, Money10, Money10);
            GameAssert.Accepted(game, new EndTurn(P0));
            GameAssert.Accepted(game, new EndTurn(P1));
            GameAssert.Accepted(game, new EndTurn(P0, forced: true));
            Assert.IsInstanceOf<DiscardDecision>(game.PendingDecision);
            var hand = game.ViewFor(P0).Hand;

            for (var seed = 1UL; seed <= 10; seed++)
            {
                var discard = (DiscardCards)Decide(PolicyFor(difficulty, seed), game);

                var discarded = discard.CardIds.Select(id => hand.Single(c => c.InstanceId == id).Definition).ToList();
                CollectionAssert.AreEqual(new[] { Money10, Money10 }, discarded, $"seed {seed}");
            }
        }

        [TestCase(Difficulty.Easy)]
        [TestCase(Difficulty.Normal)]
        [TestCase(Difficulty.Hard)]
        public void APlayer_DiscardsThemLast_OfTheFullDeck(Difficulty difficulty)
        {
            // Nine cards at the end of P0's second turn, all five of them among them: the two discarded are others.
            var game = FullDeckGameWhere(new[] { RaiseShields, SystemInvasion, RaiseShields, SystemInvasion, RaiseShields,
                Money10, Money5, Lyra, Draco }, new CardDefinition[0]);
            GameAssert.Accepted(game, new EndTurn(P0));
            GameAssert.Accepted(game, new EndTurn(P1));
            GameAssert.Accepted(game, new EndTurn(P0, forced: true));
            Assert.IsInstanceOf<DiscardDecision>(game.PendingDecision);
            var hand = game.ViewFor(P0).Hand;

            var discard = (DiscardCards)Decide(PolicyFor(difficulty), game);

            Assert.IsFalse(discard.CardIds.Any(id => IsKept(hand.Single(c => c.InstanceId == id).Definition)));
        }

        [TestCase(Difficulty.Easy, 30)]
        [TestCase(Difficulty.Normal, 30)]
        [TestCase(Difficulty.Hard, 2)]
        public void SeededGames_HaveNoAIPlayerBankThem_OutsideTheException(Difficulty difficulty, int games)
        {
            var banked = new List<string>();
            for (var seed = 1UL; seed <= (ulong)games; seed++)
            {
                var outcome = Simulation.Play(seed, policyFor: (seat, random) => new BankWatcher(
                    difficulty == Difficulty.Hard ? new HardPolicy(random, 2) : Difficulties.PolicyFor(difficulty, random), banked));
                if (outcome.Failure != null) Assert.Fail(outcome.Failure);
            }

            Assert.IsEmpty(banked, string.Join("\n", banked.Take(20)));
        }

        /// <summary>
        /// Plays as <see cref="_policy"/>, noting every Raise Shields or System Invasion it banks while ending the turn
        /// would not make it discard one of them.
        /// </summary>
        private sealed class BankWatcher : IPolicy
        {
            private readonly IPolicy _policy;
            private readonly List<string> _banked;

            public BankWatcher(IPolicy policy, List<string> banked)
            {
                _policy = policy;
                _banked = banked;
            }

            public AIDecision Decide(PlayerView view, LegalMoves moves)
            {
                var decision = _policy.Decide(view, moves);
                if (decision?.Command is PlayToVault play)
                {
                    var card = view.Hand.Single(c => c.InstanceId == play.CardId);
                    var excess = view.Hand.Count - CoreInfo.MaxHandSizeAtTurnEnd;
                    var others = view.Hand.Count(c => !IsKept(c.Definition));
                    if (IsKept(card.Definition) && excess <= others)
                        _banked.Add($"{view.Viewer} banked {card} holding {string.Join(", ", view.Hand)}");
                }
                return decision;
            }
        }
    }
}
