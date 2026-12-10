using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    public class DeckExhaustionTests
    {
        private static CardDefinition[] Cards(params CardDefinition[] cards) => cards;

        [Test]
        public void TheLastCardLeavingTheHands_WithBothPilesEmpty_EndsTheGameByDeckExhaustion()
        {
            var game = GameOfTwelveCards(
                Cards(Money1, Money1, Money1, Money1, Money1, Money1, Money1),
                Cards(Money1, Money1, Money1, Money1, Money1));

            var result = PlayEveryCardOut(game);

            Assert.AreEqual(GameEnding.DeckExhaustion, game.Outcome.Ending);
            var ended = (GameEnded)result.Events.Last();
            Assert.AreEqual(GameEnding.DeckExhaustion, ended.Outcome.Ending);
            Assert.AreEqual(1, result.Events.OfType<GameEnded>().Count());
            Assert.AreSame(game.Outcome, game.ViewFor(P1).Outcome);
            Assert.IsTrue(game.ViewFor(P0).Hand.Count == 0 && game.ViewFor(P1).Hand.Count == 0);
            GameAssert.RejectedWithoutChange(game, new EndTurn(game.ActivePlayer));
        }

        [Test]
        public void WhileAHandStillHoldsCards_TheGameGoesOn_ThoughBothPilesAreEmpty()
        {
            var game = GameOfTwelveCards(
                Cards(Money1, Money1, Money1, Money1, Money1, Money1, Money1),
                Cards(Money1, Money1, Money1, Money1, Money1));
            for (var i = 0; i < 3; i++) GameAssert.Accepted(game, new PlayToVault(P0, game.ViewFor(P0).Hand[0].InstanceId));
            GameAssert.Accepted(game, new EndTurn(P0));
            // P1 empties their hand, but P0 still holds four cards.
            for (var i = 0; i < 3; i++) GameAssert.Accepted(game, new PlayToVault(P1, game.ViewFor(P1).Hand[0].InstanceId));
            GameAssert.Accepted(game, new EndTurn(P1));
            for (var i = 0; i < 2; i++) GameAssert.Accepted(game, new PlayToVault(P0, game.ViewFor(P0).Hand[0].InstanceId));
            GameAssert.Accepted(game, new EndTurn(P0));
            for (var i = 0; i < 2; i++) GameAssert.Accepted(game, new PlayToVault(P1, game.ViewFor(P1).Hand[0].InstanceId));

            Assert.AreEqual(0, game.ViewFor(P1).Hand.Count);
            Assert.AreEqual(2, game.ViewFor(P0).Hand.Count);
            Assert.IsNull(game.Outcome);
            GameAssert.Accepted(game, new EndTurn(P1));
            Assert.IsNull(game.Outcome);
        }

        [Test]
        public void WhileThePlayedPileHoldsCards_TheGameGoesOn_ThoughEveryHandIsEmpty()
        {
            // P1's last card is a Bounty, played against P0 as an action into the Played Pile. P0 draws it back from the
            // reshuffled pile and plays it against P1, so it lies in the Played Pile again once every hand is empty.
            var game = GameOfTwelveCards(
                Cards(Money1, Money1, Money1, Money1, Money1, Money1, Money1),
                Cards(Money1, Money1, Money1, Money1, Bounty));
            for (var i = 0; i < 3; i++) GameAssert.Accepted(game, new PlayToVault(P0, game.ViewFor(P0).Hand[0].InstanceId));
            GameAssert.Accepted(game, new EndTurn(P0));
            for (var i = 0; i < 3; i++) GameAssert.Accepted(game, new PlayToVault(P1, InHand(game, P1, Money1).InstanceId));
            GameAssert.Accepted(game, new EndTurn(P1));
            for (var i = 0; i < 3; i++) GameAssert.Accepted(game, new PlayToVault(P0, game.ViewFor(P0).Hand[0].InstanceId));
            GameAssert.Accepted(game, new EndTurn(P0));
            GameAssert.Accepted(game, new PlayToVault(P1, InHand(game, P1, Money1).InstanceId));
            GameAssert.AcceptedUnshielded(game, new PlayAction(P1, InHand(game, P1, Bounty).InstanceId, P0));
            var payment = game.ViewFor(P0).Vaults[P0].Take(5).Select(c => c.InstanceId).ToArray();
            GameAssert.Accepted(game, new PayDebt(P0, payment));
            GameAssert.Accepted(game, new EndTurn(P1));
            CollectionAssert.AreEquivalent(new[] { Money1, Bounty }, game.ViewFor(P0).Hand.Select(c => c.Definition));
            GameAssert.Accepted(game, new PlayToVault(P0, InHand(game, P0, Money1).InstanceId));
            GameAssert.AcceptedUnshielded(game, new PlayAction(P0, InHand(game, P0, Bounty).InstanceId, P1));

            GameAssert.Accepted(game, new PayDebt(P1, game.ViewFor(P1).Vaults[P1].Select(c => c.InstanceId).ToArray()));

            Assert.IsTrue(game.ViewFor(P0).Hand.Count == 0 && game.ViewFor(P1).Hand.Count == 0);
            Assert.AreEqual(0, game.ViewFor(P0).DrawPileSize);
            Assert.AreEqual(1, game.ViewFor(P0).PlayedPileSize);
            Assert.IsNull(game.Outcome);
        }

        [Test]
        public void InADeckExhaustion_ThePlayerWithTheMostCompleteSystemsWins_ThoughAnotherHasMoreInTheVault()
        {
            // P0 completes Lyra with 5 Cr in the Vault; P1 has no Complete System and 25 Cr.
            var game = GameOfTwelveCards(
                Cards(Lyra, Lyra, Money1, Money1, Money1, Money1, Money1),
                Cards(Money5, Money5, Money5, Money5, Money5));

            var result = PlayEveryCardOut(game);

            CollectionAssert.AreEqual(new[] { P0 }, game.Outcome.Winners);
            Assert.IsFalse(game.Outcome.IsTie);
            CollectionAssert.AreEqual(new[] { P0 }, ((GameEnded)result.Events.Last()).Outcome.Winners);
        }

        [Test]
        public void InADeckExhaustion_LevelOnCompleteSystems_TheHighestVaultValueWins()
        {
            // Both complete one Star System; P0 has 5 Cr in the Vault and P1 15 Cr.
            var game = GameOfTwelveCards(
                Cards(Lyra, Lyra, Money1, Money1, Money1, Money1, Money1),
                Cards(Draco, Draco, Money5, Money5, Money5));

            PlayEveryCardOut(game);

            Assert.AreEqual(GameEnding.DeckExhaustion, game.Outcome.Ending);
            CollectionAssert.AreEqual(new[] { P1 }, game.Outcome.Winners);
            Assert.IsFalse(game.Outcome.IsTie);
        }

        [Test]
        public void InADeckExhaustion_PlayersLevelOnCompleteSystemsAndVaultValue_ShareATie()
        {
            // Both complete one Star System with 9 Cr in the Vault.
            var game = GameOfTwelveCards(
                Cards(Lyra, Lyra, Money5, Money1, Money1, Money1, Money1),
                Cards(Draco, Draco, Money5, Money3, Money1));

            PlayEveryCardOut(game);

            Assert.AreEqual(GameEnding.DeckExhaustion, game.Outcome.Ending);
            CollectionAssert.AreEqual(new[] { P0, P1 }, game.Outcome.Winners);
            Assert.IsTrue(game.Outcome.IsTie);
        }

        [Test]
        public void InADeckExhaustion_NobodyWithACompleteSystem_TheHighestVaultValueWins()
        {
            var game = GameOfTwelveCards(
                Cards(Money1, Money1, Money1, Money1, Money1, Money1, Money1),
                Cards(Money5, Money1, Money1, Money1, Money1));

            PlayEveryCardOut(game);

            CollectionAssert.AreEqual(new[] { P1 }, game.Outcome.Winners);
        }

        // --- GameOutcome.WonByVault: whether the Vault broke a tie on Complete Systems ---

        [Test]
        public void WonByVault_IsTrue_WhenPlayersTiedOnCompleteSystemsAndTheVaultBrokeIt()
        {
            var game = GameOfTwelveCards(
                Cards(Lyra, Lyra, Money1, Money1, Money1, Money1, Money1),
                Cards(Draco, Draco, Money5, Money5, Money5));

            PlayEveryCardOut(game);

            CollectionAssert.AreEqual(new[] { P1 }, game.Outcome.Winners);
            Assert.IsTrue(game.Outcome.WonByVault);
        }

        [Test]
        public void WonByVault_IsTrue_WhenNobodyHasACompleteSystemAndTheVaultDecided()
        {
            var game = GameOfTwelveCards(
                Cards(Money1, Money1, Money1, Money1, Money1, Money1, Money1),
                Cards(Money5, Money1, Money1, Money1, Money1));

            PlayEveryCardOut(game);

            Assert.IsTrue(game.Outcome.WonByVault, "Everyone is level on 0 Complete Systems, so the Vault decided.");
        }

        [Test]
        public void WonByVault_IsFalse_WhenOnePlayerLedOnCompleteSystems_ThoughAnotherHadTheLargerVault()
        {
            var game = GameOfTwelveCards(
                Cards(Lyra, Lyra, Money1, Money1, Money1, Money1, Money1),
                Cards(Money5, Money5, Money5, Money5, Money5));

            PlayEveryCardOut(game);

            CollectionAssert.AreEqual(new[] { P0 }, game.Outcome.Winners);
            Assert.IsFalse(game.Outcome.WonByVault, "No tie on Complete Systems to break.");
        }

        [Test]
        public void WonByVault_IsFalse_WhenTheTieOnCompleteSystemsWasNotBroken()
        {
            var game = GameOfTwelveCards(
                Cards(Lyra, Lyra, Money5, Money1, Money1, Money1, Money1),
                Cards(Draco, Draco, Money5, Money3, Money1));

            PlayEveryCardOut(game);

            Assert.IsTrue(game.Outcome.IsTie);
            Assert.IsFalse(game.Outcome.WonByVault, "The Vaults were level too, so the win is shared.");
        }

        [Test]
        public void WonByVault_IsFalse_WhenTheGameEndedWithThreeCompleteSystems()
        {
            var game = GameWhereP0HasWon();

            Assert.AreEqual(GameEnding.ThreeCompleteSystems, game.Outcome.Ending);
            Assert.IsFalse(game.Outcome.WonByVault);
        }
    }
}
