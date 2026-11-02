using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    /// <summary>ADR 0007: no ending a turn over the hand limit while plays are left.</summary>
    public class HandLimitTests
    {
        /// <summary>A game on P0's second turn, with nine cards in their hand (<paramref name="cards"/> among them) and no play used.</summary>
        private static Game GameWhereP0HoldsNine(params CardDefinition[] cards)
        {
            var game = GameWhereP0Holds(cards);
            GameAssert.Accepted(game, new EndTurn(P0));
            GameAssert.Accepted(game, new EndTurn(P1));
            Assert.AreEqual(P0, game.ActivePlayer);
            Assert.AreEqual(9, game.ViewFor(P0).Hand.Count);
            return game;
        }

        private static void PlayOneToVault(Game game, PlayerId player) =>
            GameAssert.Accepted(game, new PlayToVault(player, game.ViewFor(player).Hand[0].InstanceId));

        private static int EndTurnCount(Game game) => game.LegalMoves().Commands.OfType<EndTurn>().Count();

        [Test]
        public void EndTurn_WithPlaysLeftAndMoreThanSevenCards_IsNotALegalMove()
        {
            var game = GameWhereP0HoldsNine();

            Assert.AreEqual(0, EndTurnCount(game));
            Assert.IsNotEmpty(game.LegalMoves().Commands);
        }

        [Test]
        public void EndTurn_WithPlaysLeftAndMoreThanSevenCards_IsRejected()
        {
            var game = GameWhereP0HoldsNine();

            GameAssert.RejectedWithoutChange(game, new EndTurn(P0));
        }

        [Test]
        public void EndTurn_ComesBack_OnceThePlaysBringTheHandDownToSeven()
        {
            var game = GameWhereP0HoldsNine();
            PlayOneToVault(game, P0);
            Assert.AreEqual(0, EndTurnCount(game));
            PlayOneToVault(game, P0);

            Assert.AreEqual(7, game.ViewFor(P0).Hand.Count);
            Assert.AreEqual(1, EndTurnCount(game));
            GameAssert.Accepted(game, new EndTurn(P0));
            Assert.AreEqual(P1, game.ActivePlayer);
            Assert.IsNull(game.PendingDecision);
        }

        [Test]
        public void EndTurn_AtExactlySevenCards_IsLegalWithPlaysLeft()
        {
            var game = GameWhereP0Holds();

            Assert.AreEqual(1, EndTurnCount(game));
        }

        [Test]
        public void EndTurn_WithPlaysSpentAndMoreThanSevenCards_IsLegalAndLeadsToTheDiscardDecision()
        {
            var game = GameWhereP0HoldsNine(PhoenixOrion);
            var dual = InHand(game, P0, PhoenixOrion);
            GameAssert.Accepted(game, new PlacePlanet(P0, dual.InstanceId, StarSystemId.Phoenix));
            GameAssert.Accepted(game, new MovePlanet(P0, dual.InstanceId, StarSystemId.Orion));
            GameAssert.Accepted(game, new MovePlanet(P0, dual.InstanceId, StarSystemId.Phoenix));
            Assert.AreEqual(0, game.ViewFor(P0).PlaysLeft);
            Assert.AreEqual(8, game.ViewFor(P0).Hand.Count);

            Assert.AreEqual(1, EndTurnCount(game));
            GameAssert.Accepted(game, new EndTurn(P0));

            var decision = (DiscardDecision)game.PendingDecision;
            Assert.AreEqual(1, decision.Count);
            Assert.AreEqual(P0, game.ActivePlayer);
        }

        [Test]
        public void WildcardPlanetMoves_AreStillLegal_WhileEndTurnIsBlocked()
        {
            var game = GameWhereP0HoldsNine(PhoenixOrion);
            var dual = InHand(game, P0, PhoenixOrion);
            GameAssert.Accepted(game, new PlacePlanet(P0, dual.InstanceId, StarSystemId.Phoenix));

            Assert.AreEqual(0, EndTurnCount(game));
            Assert.IsNotEmpty(game.LegalMoves().Commands.OfType<MovePlanet>());
        }

        [Test]
        public void ForcedEndTurn_EndsTheTurnInAnyState_AndLeadsToTheDiscardDecisionWhenOverTheLimit()
        {
            var game = GameWhereP0HoldsNine();

            var result = GameAssert.Accepted(game, new EndTurn(P0, forced: true));

            Assert.IsInstanceOf<DiscardRequired>(result.Events.Single());
            var decision = (DiscardDecision)game.PendingDecision;
            Assert.AreEqual(2, decision.Count);
            Assert.AreEqual(P0, game.ActivePlayer);
        }

        [Test]
        public void ForcedEndTurn_UnderTheLimit_PassesTheTurn()
        {
            var game = GameWhereP0Holds();

            GameAssert.Accepted(game, new EndTurn(P0, forced: true));

            Assert.AreEqual(P1, game.ActivePlayer);
            Assert.IsNull(game.PendingDecision);
        }

        [Test]
        public void ForcedEndTurn_NeverAppearsInTheLegalMoves()
        {
            foreach (var game in new[] { GameWhereP0HoldsNine(), GameWhereP0Holds() })
                Assert.IsFalse(game.LegalMoves().Commands.OfType<EndTurn>().Any(c => c.Forced));
        }

        [Test]
        public void ForcedEndTurn_IsStillRejected_OutOfTurnOrDuringADecision()
        {
            var game = GameWhereP0HoldsNine();
            GameAssert.RejectedWithoutChange(game, new EndTurn(P1, forced: true));
            GameAssert.Accepted(game, new EndTurn(P0, forced: true));
            GameAssert.RejectedWithoutChange(game, new EndTurn(P0, forced: true));
        }

        [Test]
        public void CardsToPlayBeforeEndingTurn_IsTheExcess_WhileEndTurnIsBlocked()
        {
            var game = GameWhereP0HoldsNine();
            Assert.AreEqual(2, game.CardsToPlayBeforeEndingTurn(P0));

            PlayOneToVault(game, P0);

            Assert.AreEqual(1, game.CardsToPlayBeforeEndingTurn(P0));
        }

        [Test]
        public void CardsToPlayBeforeEndingTurn_IsZero_OnceTheHandIsDownToSeven()
        {
            var game = GameWhereP0HoldsNine();
            PlayOneToVault(game, P0);
            PlayOneToVault(game, P0);

            Assert.AreEqual(0, game.CardsToPlayBeforeEndingTurn(P0));
            Assert.AreEqual(0, GameWhereP0Holds().CardsToPlayBeforeEndingTurn(P0), "Seven cards are no excess.");
        }

        [Test]
        public void CardsToPlayBeforeEndingTurn_IsZero_ForAPlayerWhoseTurnItIsNot_AndDuringADecision()
        {
            var game = GameWhereP0HoldsNine();
            Assert.AreEqual(0, game.CardsToPlayBeforeEndingTurn(P1));

            GameAssert.Accepted(game, new EndTurn(P0, forced: true));

            Assert.IsInstanceOf<DiscardDecision>(game.PendingDecision);
            Assert.AreEqual(0, game.CardsToPlayBeforeEndingTurn(P0), "The Discard Decision has taken over.");
        }
    }
}
