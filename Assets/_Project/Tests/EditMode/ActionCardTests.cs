using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;

namespace StarCartel.Tests
{
    public class ActionCardTests
    {
        private static readonly PlayerId P0 = new PlayerId(0);
        private static readonly PlayerId P1 = new PlayerId(1);

        private static readonly CardDefinition WarpJump = new CardDefinition("action.warp-jump", CardKind.Action, 1, null, ActionType.WarpJump);
        private static readonly CardDefinition Money3 = new CardDefinition("money.3", CardKind.Money, 3);
        private static readonly CardDefinition Lyra = new CardDefinition("planet.lyra", CardKind.Planet, 1, new[] { StarSystemId.Lyra });

        // With two players, P0 is dealt deck positions 0, 2, 4, 6, 8 and draws 10 and 11 at the start of the first turn.
        private static readonly int[] P0Positions = { 0, 2, 4, 6, 8, 10, 11 };

        /// <summary>
        /// A two-player game in which P0 opens their first turn holding <paramref name="cards"/> (plus filler Money).
        /// The deck has <paramref name="deckSize"/> cards, so <c>deckSize - 12</c> are left in the draw pile.
        /// </summary>
        private static Game GameWhereP0Holds(int deckSize, params CardDefinition[] cards)
        {
            var deck = Enumerable.Range(0, deckSize).Select(i => new CardDefinition($"t{i}", CardKind.Money, 1)).ToList();
            for (var i = 0; i < cards.Length; i++) deck[P0Positions[i]] = cards[i];
            return Game.Create(2, deck, new Pcg32(1));
        }

        private static Card InHand(Game game, PlayerId player, CardDefinition definition) =>
            game.ViewFor(player).Hand.First(c => c.Definition == definition);

        // --- Warp Jump ---

        [Test]
        public void WarpJump_DrawsTheTopTwoCardsAndGoesToTheDiscardPile()
        {
            var game = GameWhereP0Holds(40, WarpJump);
            var warpJump = InHand(game, P0, WarpJump);

            var events = GameAssert.Accepted(game, new PlayAction(P0, warpJump.InstanceId)).Events;

            Assert.AreEqual(2, events.Count);
            var played = (ActionPlayed)events[0];
            Assert.AreEqual(P0, played.Player);
            Assert.AreSame(warpJump, played.Card);
            var drawn = (CardsDrawn)events[1];
            Assert.AreEqual(P0, drawn.Player);
            CollectionAssert.AreEqual(new[] { "t12", "t13" }, drawn.Cards.Select(c => c.Definition.Id));

            var view = game.ViewFor(P0);
            Assert.AreEqual(7 - 1 + CoreInfo.CardsDrawnByWarpJump, view.Hand.Count);
            CollectionAssert.DoesNotContain(view.Hand, warpJump);
            CollectionAssert.IsSubsetOf(drawn.Cards, view.Hand);
            Assert.AreEqual(1, view.DiscardPileSize);
            Assert.AreEqual(40 - 12 - CoreInfo.CardsDrawnByWarpJump, view.DrawPileSize);
            CollectionAssert.IsEmpty(view.Vaults[P0]);
        }

        [Test]
        public void WarpJump_UsesOneOfTheTurnsPlays()
        {
            var game = GameWhereP0Holds(40, WarpJump, WarpJump, WarpJump, Money3);
            GameAssert.Accepted(game, new PlayAction(P0, InHand(game, P0, WarpJump).InstanceId));
            Assert.AreEqual(1, game.ViewFor(P0).PlaysThisTurn);
            GameAssert.Accepted(game, new PlayAction(P0, InHand(game, P0, WarpJump).InstanceId));
            GameAssert.Accepted(game, new PlayAction(P0, InHand(game, P0, WarpJump).InstanceId));
            Assert.AreEqual(CoreInfo.MaxPlaysPerTurn, game.ViewFor(P0).PlaysThisTurn);

            GameAssert.RejectedWithoutChange(game, new PlayToVault(P0, InHand(game, P0, Money3).InstanceId));
        }

        [Test]
        public void WarpJump_AsTheFourthPlay_IsRejected()
        {
            var game = GameWhereP0Holds(40, Money3, Money3, Money3, WarpJump);
            for (var i = 0; i < CoreInfo.MaxPlaysPerTurn; i++)
                GameAssert.Accepted(game, new PlayToVault(P0, InHand(game, P0, Money3).InstanceId));

            GameAssert.RejectedWithoutChange(game, new PlayAction(P0, InHand(game, P0, WarpJump).InstanceId));
        }

        [Test]
        public void WarpJump_EmptyDrawPile_ReshufflesTheDiscardPileIncludingTheWarpJumpsPlayed()
        {
            // 14-card deck: 2 cards are left in the draw pile when P0's first turn starts. The first Warp Jump takes
            // them; the second finds the draw pile empty and reshuffles both played Warp Jumps into a new one.
            var game = GameWhereP0Holds(14, WarpJump, WarpJump);
            var first = InHand(game, P0, WarpJump);
            GameAssert.Accepted(game, new PlayAction(P0, first.InstanceId));
            Assert.AreEqual(0, game.ViewFor(P0).DrawPileSize);
            var second = InHand(game, P0, WarpJump);

            var events = GameAssert.Accepted(game, new PlayAction(P0, second.InstanceId)).Events.ToList();

            var reshuffle = events.OfType<DrawPileReshuffled>().Single();
            var drawn = events.OfType<CardsDrawn>().Single();
            Assert.AreEqual(2, reshuffle.CardCount);
            Assert.Less(events.IndexOf(reshuffle), events.IndexOf(drawn));
            CollectionAssert.AreEquivalent(new[] { first, second }, drawn.Cards);
            var view = game.ViewFor(P0);
            Assert.AreEqual(0, view.DrawPileSize);
            Assert.AreEqual(0, view.DiscardPileSize);
            Assert.AreEqual(7 - 1 + 2 - 1 + 2, view.Hand.Count);
        }

        [Test]
        public void WarpJump_BothPilesEmpty_IsStillPlayedAndDrawsWhatRemains()
        {
            // 12-card deck: the draw pile is empty when P0's first turn starts, so the only card to draw is the
            // Warp Jump itself once it is in the discard pile.
            var game = GameWhereP0Holds(12, WarpJump);
            var warpJump = InHand(game, P0, WarpJump);

            var events = GameAssert.Accepted(game, new PlayAction(P0, warpJump.InstanceId)).Events;

            CollectionAssert.AreEqual(new[] { warpJump }, events.OfType<CardsDrawn>().Single().Cards);
            Assert.AreEqual(1, game.ViewFor(P0).PlaysThisTurn);
            Assert.AreEqual(7, game.ViewFor(P0).Hand.Count);
        }

        [Test]
        public void WarpJump_CanBePlayedIntoTheVaultAsCashInstead()
        {
            var game = GameWhereP0Holds(40, WarpJump);
            var warpJump = InHand(game, P0, WarpJump);

            GameAssert.Accepted(game, new PlayToVault(P0, warpJump.InstanceId));

            var view = game.ViewFor(P0);
            CollectionAssert.AreEqual(new[] { warpJump }, view.Vaults[P0]);
            Assert.AreEqual(1, view.VaultValue(P0));
            Assert.AreEqual(6, view.Hand.Count);
            Assert.AreEqual(0, view.DiscardPileSize);
            Assert.AreEqual(1, view.PlaysThisTurn);
        }

        // --- play action rules ---

        [Test]
        public void PlayAction_MoneyOrPlanet_IsRejected()
        {
            var game = GameWhereP0Holds(40, Money3, Lyra);
            GameAssert.RejectedWithoutChange(game, new PlayAction(P0, InHand(game, P0, Money3).InstanceId));
            GameAssert.RejectedWithoutChange(game, new PlayAction(P0, InHand(game, P0, Lyra).InstanceId));
        }

        [Test]
        public void PlayAction_OnSomeoneElsesTurnOrWithACardNotInHand_IsRejected()
        {
            var game = GameWhereP0Holds(40, WarpJump);
            GameAssert.Accepted(game, new EndTurn(P0));

            GameAssert.RejectedWithoutChange(game, new PlayAction(P0, InHand(game, P0, WarpJump).InstanceId));
            GameAssert.RejectedWithoutChange(game, new PlayAction(P1, InHand(game, P0, WarpJump).InstanceId));
        }
    }
}
