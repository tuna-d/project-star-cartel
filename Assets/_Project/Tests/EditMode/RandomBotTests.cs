using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    /// <summary>The <see cref="RandomBot"/> turns <see cref="Game.LegalMoves"/> into commands; which moves are legal is tested in <see cref="LegalMovesTests"/>.</summary>
    public class RandomBotTests
    {
        private static RandomBot Bot(ulong seed = 1) => new RandomBot(new Pcg32(seed));

        [Test]
        public void Choose_ReturnsNullOnceTheGameIsOver()
        {
            var game = GameWhereP0HasWon();

            Assert.IsNull(Bot().Choose(game.LegalMoves()));
        }

        [TestCase(1UL)]
        [TestCase(2UL)]
        [TestCase(3UL)]
        public void Choose_OnATurnPicksOneOfTheLegalCommands(ulong seed)
        {
            var game = GameWhereP0Holds(Money3, Lyra, PhoenixOrion, Bounty, WarpJump);
            var moves = game.LegalMoves();

            CollectionAssert.Contains(moves.Commands, Bot(seed).Choose(moves));
        }

        [TestCase(1UL)]
        [TestCase(2UL)]
        [TestCase(3UL)]
        public void Choose_AnswersAPaymentWithCardsTheGameAccepts(ulong seed)
        {
            var game = GameWhere(new[] { Bounty }, new[] { Money1, Money2, Money3, Lyra, Rogue });
            GameAssert.Accepted(game, new EndTurn(P0));
            foreach (var money in new[] { Money1, Money2, Money3 })
                GameAssert.Accepted(game, new PlayToVault(P1, InHand(game, P1, money).InstanceId));
            GameAssert.Accepted(game, new EndTurn(P1));
            GameAssert.Accepted(game, new PlayAction(P0, InHand(game, P0, Bounty).InstanceId, P1));
            GameAssert.AcceptedDecline(game);

            var pay = (PayDebt)Bot(seed).Choose(game.LegalMoves());

            GameAssert.Accepted(game, pay);
            Assert.IsNull(game.PendingDecision);
        }

        [Test]
        public void Choose_AnswersADiscardWithCardsTheGameAccepts()
        {
            var game = GameWhereP0Holds(WarpJump);
            GameAssert.Accepted(game, new PlayAction(P0, InHand(game, P0, WarpJump).InstanceId));
            GameAssert.Accepted(game, new EndTurn(P0));
            Assert.IsInstanceOf<DiscardDecision>(game.PendingDecision);

            GameAssert.Accepted(game, Bot().Choose(game.LegalMoves()));

            Assert.AreEqual(P1, game.ActivePlayer);
        }

        [Test]
        public void Choose_PlacesReceivedWildcardPlanetsWhereTheGameAccepts()
        {
            var game = GameWhereP0MustPlaceAStolenRoguePlanet(out var rogue);
            Assert.IsInstanceOf<PlacementDecision>(game.PendingDecision);

            GameAssert.Accepted(game, Bot().Choose(game.LegalMoves()));

            Assert.AreSame(rogue, game.ViewFor(P0).Tables[P0].Single().Cards.Single());
        }
    }
}
