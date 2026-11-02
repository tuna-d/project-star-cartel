using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;

namespace StarCartel.Tests
{
    public class GameTests
    {
        private static readonly PlayerId P0 = new PlayerId(0);
        private static readonly PlayerId P1 = new PlayerId(1);
        private static readonly PlayerId P2 = new PlayerId(2);

        /// <summary>Deck of distinct cards "t0", "t1", ...; t0 is the top of the draw pile.</summary>
        private static List<CardDefinition> TestDeck(int count) =>
            Enumerable.Range(0, count).Select(i => new CardDefinition($"t{i}", CardKind.Money, 1)).ToList();

        private static Game NewGame(int players, int deckSize = 40, ulong seed = 1) =>
            Game.Create(players, TestDeck(deckSize), new Pcg32(seed));

        private static string[] Ids(IEnumerable<Card> cards) => cards.Select(c => c.Definition.Id).ToArray();

        private static int[] InstanceIds(IEnumerable<Card> cards) => cards.Select(c => c.InstanceId).ToArray();

        private static void PassTurn(Game game)
        {
            var result = game.Execute(new EndTurn(game.ActivePlayer));
            Assert.IsTrue(result.Accepted, result.RejectionReason);
        }

        // Nothing can be played yet, so hands only grow: P0 starts on 7, P1 draws to 7, P0 draws to 9.
        private static Game GameWhereActivePlayerHoldsNine()
        {
            var game = NewGame(2, 60);
            PassTurn(game);
            PassTurn(game);
            Assert.AreEqual(P0, game.ActivePlayer);
            Assert.AreEqual(9, game.ViewFor(P0).Hand.Count);
            return game;
        }

        // --- creation ---

        [Test]
        public void Create_WithALaterStartingPlayer_DealsInSeatOrderAndDrawsTwoForTheirFirstTurn()
        {
            var game = Game.Create(3, TestDeck(40), new Pcg32(7), startingPlayer: 2);

            Assert.AreEqual(P2, game.ActivePlayer);
            CollectionAssert.AreEqual(new[] { "t0", "t3", "t6", "t9", "t12" }, Ids(game.ViewFor(P0).Hand));
            CollectionAssert.AreEqual(new[] { "t2", "t5", "t8", "t11", "t14", "t15", "t16" }, Ids(game.ViewFor(P2).Hand));
            Assert.AreEqual(P2, game.InitialEvents.OfType<TurnStarted>().Single().Player);
            Assert.AreEqual(P2, game.InitialEvents.OfType<CardsDrawn>().Single().Player);
            PassTurn(game);
            Assert.AreEqual(P0, game.ActivePlayer);
        }

        [Test]
        public void Create_WithALaterStartingPlayer_IsDeterministicForAFixedSeed()
        {
            var first = Game.Create(3, 99UL, startingPlayer: 1);
            var again = Game.Create(3, 99UL, startingPlayer: 1);
            var defaultStart = Game.Create(3, 99UL);

            Assert.AreEqual(P1, first.ActivePlayer);
            for (var seat = 0; seat < 3; seat++)
            {
                var player = new PlayerId(seat);
                CollectionAssert.AreEqual(InstanceIds(first.ViewFor(player).Hand), InstanceIds(again.ViewFor(player).Hand));
                CollectionAssert.AreEqual(InstanceIds(defaultStart.ViewFor(player).Hand.Take(5)), InstanceIds(first.ViewFor(player).Hand.Take(5)));
                Assert.AreEqual(seat == 1 ? 7 : 5, first.ViewFor(player).Hand.Count);
            }
        }

        [TestCase(-1)]
        [TestCase(3)]
        public void Create_RejectsAStartingPlayerOutsideTheSeats(int startingPlayer)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => Game.Create(3, 7UL, startingPlayer));
            Assert.Throws<ArgumentOutOfRangeException>(() => Game.Create(3, TestDeck(40), new Pcg32(7), startingPlayer));
        }

        [TestCase(-1)]
        [TestCase(0)]
        [TestCase(1)]
        [TestCase(6)]
        public void Create_RejectsUnsupportedPlayerCounts(int players)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => Game.Create(players, 1UL));
            Assert.Throws<ArgumentOutOfRangeException>(() => Game.Create(players, TestDeck(40), new Pcg32(1)));
        }

        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        public void Create_AcceptsTwoToFivePlayers(int players)
        {
            var game = Game.Create(players, 7UL);
            Assert.AreEqual(players, game.PlayerCount);
        }

        [Test]
        public void Create_FromSeed_UsesTheFullDeck()
        {
            var game = Game.Create(2, 7UL);
            // 10 dealt, then the first player's turn-start draw of 2.
            Assert.AreEqual(CoreInfo.TotalCardCount - 12, game.ViewFor(P0).DrawPileSize);
        }

        [Test]
        public void Create_SameSeed_DealsSameHands()
        {
            var a = Game.Create(3, 99UL);
            var b = Game.Create(3, 99UL);
            for (var i = 0; i < 3; i++)
                Assert.AreEqual(Ids(a.ViewFor(new PlayerId(i)).Hand), Ids(b.ViewFor(new PlayerId(i)).Hand));
        }

        [Test]
        public void Create_DifferentSeeds_DealDifferentHands()
        {
            var a = Game.Create(2, 1UL);
            var b = Game.Create(2, 2UL);
            Assert.AreNotEqual(Ids(a.ViewFor(P1).Hand), Ids(b.ViewFor(P1).Hand));
        }

        [Test]
        public void Create_DealsFiveCardsToEachPlayerRoundRobinFromTheTop()
        {
            var game = NewGame(2);
            Assert.AreEqual(new[] { "t1", "t3", "t5", "t7", "t9" }, Ids(game.ViewFor(P1).Hand));
            // P0 also drew t10 and t11 at the start of the first turn.
            Assert.AreEqual(new[] { "t0", "t2", "t4", "t6", "t8", "t10", "t11" }, Ids(game.ViewFor(P0).Hand));
        }

        [Test]
        public void Create_FirstPlayerDrawsTwoAtStartOfTurn()
        {
            var game = NewGame(3);
            Assert.AreEqual(P0, game.ActivePlayer);
            Assert.AreEqual(7, game.ViewFor(P0).Hand.Count);
            Assert.AreEqual(5, game.ViewFor(P1).Hand.Count);
            Assert.AreEqual(5, game.ViewFor(P2).Hand.Count);
        }

        [Test]
        public void Create_InitialEventsListTheDealAndTheFirstTurn()
        {
            var events = NewGame(2).InitialEvents;

            Assert.IsInstanceOf<CardsDealt>(events[0]);
            Assert.IsInstanceOf<CardsDealt>(events[1]);
            Assert.AreEqual(P0, events.OfType<TurnStarted>().Single().Player);
            var drawn = events.OfType<CardsDrawn>().Single();
            Assert.AreEqual(P0, drawn.Player);
            Assert.AreEqual(2, drawn.Cards.Count);
        }

        // --- turn loop ---

        [Test]
        public void TurnStartDraw_IsFiveWithAnEmptyHandAndTwoOtherwise()
        {
            Assert.AreEqual(CoreInfo.CardsDrawnWithEmptyHand, Game.CardsToDrawAtTurnStart(0));
            Assert.AreEqual(CoreInfo.CardsDrawnPerTurn, Game.CardsToDrawAtTurnStart(1));
            Assert.AreEqual(CoreInfo.CardsDrawnPerTurn, Game.CardsToDrawAtTurnStart(7));
        }

        [Test]
        public void EndTurn_PassesTurnToNextPlayerWhoDrawsTwo()
        {
            var game = NewGame(3);
            var result = game.Execute(new EndTurn(P0));

            Assert.IsTrue(result.Accepted);
            Assert.AreEqual(P1, game.ActivePlayer);
            Assert.AreEqual(7, game.ViewFor(P1).Hand.Count);
        }

        [Test]
        public void EndTurn_ReturnsOrderedEvents()
        {
            var result = NewGame(2).Execute(new EndTurn(P0));

            Assert.AreEqual(3, result.Events.Count);
            Assert.AreEqual(P0, ((TurnEnded)result.Events[0]).Player);
            Assert.AreEqual(P1, ((TurnStarted)result.Events[1]).Player);
            Assert.AreEqual(P1, ((CardsDrawn)result.Events[2]).Player);
        }

        [Test]
        public void EndTurn_AfterTheLastPlayer_WrapsToTheFirst()
        {
            var game = NewGame(2);
            PassTurn(game);
            PassTurn(game);
            Assert.AreEqual(P0, game.ActivePlayer);
        }

        [Test]
        public void EndTurn_WithSevenCards_NeedsNoDiscard()
        {
            var game = NewGame(2);
            var result = game.Execute(new EndTurn(P0));

            Assert.IsTrue(result.Accepted);
            Assert.IsNull(game.PendingDecision);
            Assert.AreEqual(P1, game.ActivePlayer);
        }

        // --- discard down to 7 ---

        [Test]
        public void ForcedEndTurn_WithMoreThanSevenCards_CreatesAPendingDiscardDecision()
        {
            var game = GameWhereActivePlayerHoldsNine();
            var result = game.Execute(new EndTurn(P0, forced: true));

            Assert.IsTrue(result.Accepted);
            var decision = (DiscardDecision)game.PendingDecision;
            Assert.AreEqual(P0, decision.Player);
            Assert.AreEqual(2, decision.Count);
            Assert.AreEqual(P0, game.ActivePlayer);
            var required = (DiscardRequired)result.Events.Single();
            Assert.AreEqual(P0, required.Player);
            Assert.AreEqual(2, required.Count);
        }

        [Test]
        public void Discard_ExactCount_DiscardsAndPassesTheTurn()
        {
            var game = GameWhereActivePlayerHoldsNine();
            game.Execute(new EndTurn(P0, forced: true));
            var hand = game.ViewFor(P0).Hand;
            var discarded = hand.Take(2).ToArray();

            var result = game.Execute(new DiscardCards(P0, InstanceIds(discarded)));

            Assert.IsTrue(result.Accepted, result.RejectionReason);
            Assert.IsNull(game.PendingDecision);
            Assert.AreEqual(7, game.ViewFor(P0).Hand.Count);
            CollectionAssert.IsSubsetOf(InstanceIds(game.ViewFor(P0).Hand), InstanceIds(hand));
            CollectionAssert.IsEmpty(InstanceIds(game.ViewFor(P0).Hand).Intersect(InstanceIds(discarded)));
            Assert.AreEqual(2, game.ViewFor(P0).DiscardPileSize);
            Assert.AreEqual(P1, game.ActivePlayer);
            Assert.IsInstanceOf<CardsDiscarded>(result.Events[0]);
            Assert.IsInstanceOf<TurnEnded>(result.Events[1]);
            Assert.IsInstanceOf<TurnStarted>(result.Events[2]);
        }

        [Test]
        public void Discard_WrongCount_IsRejectedAndLeavesStateUntouched()
        {
            var game = GameWhereActivePlayerHoldsNine();
            game.Execute(new EndTurn(P0, forced: true));
            var hand = game.ViewFor(P0).Hand;

            GameAssert.RejectedWithoutChange(game, new DiscardCards(P0, InstanceIds(hand.Take(1))));
            GameAssert.RejectedWithoutChange(game, new DiscardCards(P0, InstanceIds(hand.Take(3))));
            GameAssert.RejectedWithoutChange(game, new DiscardCards(P0, new int[0]));
        }

        [Test]
        public void Discard_CardNotInHandOrDuplicated_IsRejected()
        {
            var game = GameWhereActivePlayerHoldsNine();
            game.Execute(new EndTurn(P0, forced: true));
            var mine = game.ViewFor(P0).Hand[0].InstanceId;
            var theirs = game.ViewFor(P1).Hand[0].InstanceId;

            GameAssert.RejectedWithoutChange(game, new DiscardCards(P0, new[] { mine, theirs }));
            GameAssert.RejectedWithoutChange(game, new DiscardCards(P0, new[] { mine, mine }));
        }

        [Test]
        public void Discard_WithoutPendingDecision_IsRejected()
        {
            var game = NewGame(2);
            var card = game.ViewFor(P0).Hand[0].InstanceId;
            GameAssert.RejectedWithoutChange(game, new DiscardCards(P0, new[] { card }));
        }

        [Test]
        public void EndTurn_WhileDiscardIsPending_IsRejected()
        {
            var game = GameWhereActivePlayerHoldsNine();
            game.Execute(new EndTurn(P0, forced: true));
            GameAssert.RejectedWithoutChange(game, new EndTurn(P0));
        }

        // --- rejections ---

        [Test]
        public void EndTurn_FromNonActivePlayer_IsRejectedWithReason()
        {
            GameAssert.RejectedWithoutChange(NewGame(3), new EndTurn(P1));
        }

        [Test]
        public void Command_FromUnknownPlayer_IsRejected()
        {
            var game = NewGame(2);
            GameAssert.RejectedWithoutChange(game, new EndTurn(new PlayerId(5)));
            GameAssert.RejectedWithoutChange(game, new EndTurn(new PlayerId(-1)));
        }

        [Test]
        public void Discard_FromPlayerWhoIsNotDeciding_IsRejected()
        {
            var game = GameWhereActivePlayerHoldsNine();
            game.Execute(new EndTurn(P0, forced: true));
            var otherCards = InstanceIds(game.ViewFor(P1).Hand.Take(2));
            GameAssert.RejectedWithoutChange(game, new DiscardCards(P1, otherCards));
        }

        // --- draw pile exhaustion ---

        // 16-card deck, 2 players: after the deal and three turn-start draws the draw pile is empty and P0 holds 9.
        // P0 discards 2, so P1's turn starts against an empty draw pile and a 2-card discard pile.
        private static (Game game, GameResult result) ReshuffleScenario(ulong seed)
        {
            var game = NewGame(2, 16, seed);
            PassTurn(game);
            PassTurn(game);
            Assert.AreEqual(0, game.ViewFor(P0).DrawPileSize);
            game.Execute(new EndTurn(P0, forced: true));
            var discarded = InstanceIds(game.ViewFor(P0).Hand.Take(2));
            var result = game.Execute(new DiscardCards(P0, discarded));
            Assert.IsTrue(result.Accepted, result.RejectionReason);
            return (game, result);
        }

        [Test]
        public void Draw_EmptyDrawPile_ReshufflesTheDiscardPileIntoANewDrawPile()
        {
            var (game, result) = ReshuffleScenario(1);

            var reshuffle = result.Events.OfType<DrawPileReshuffled>().Single();
            var drawn = result.Events.OfType<CardsDrawn>().Single();
            Assert.AreEqual(2, reshuffle.CardCount);
            Assert.AreEqual(2, drawn.Cards.Count);
            Assert.Less(result.Events.ToList().IndexOf(reshuffle), result.Events.ToList().IndexOf(drawn));
            Assert.AreEqual(0, game.ViewFor(P1).DiscardPileSize);
            Assert.AreEqual(0, game.ViewFor(P1).DrawPileSize);
            Assert.AreEqual(9, game.ViewFor(P1).Hand.Count);
        }

        [Test]
        public void Draw_DrawPileRunsOutMidDraw_TakesTheLastCardThenReshuffles()
        {
            // 17-card deck: one card is left in the draw pile when P1's turn starts after P0 discards 2.
            var game = NewGame(2, 17);
            PassTurn(game);
            PassTurn(game);
            Assert.AreEqual(1, game.ViewFor(P0).DrawPileSize);
            game.Execute(new EndTurn(P0, forced: true));
            var discarded = InstanceIds(game.ViewFor(P0).Hand.Take(2));

            var result = game.Execute(new DiscardCards(P0, discarded));

            var events = result.Events.ToList();
            var drawn = events.OfType<CardsDrawn>().Single();
            Assert.AreEqual("t16", drawn.Cards[0].Definition.Id);
            CollectionAssert.Contains(discarded, drawn.Cards[1].InstanceId);
            Assert.AreEqual(2, events.OfType<DrawPileReshuffled>().Single().CardCount);
            Assert.AreEqual(1, game.ViewFor(P1).DrawPileSize);
            Assert.AreEqual(0, game.ViewFor(P1).DiscardPileSize);
        }

        [Test]
        public void Reshuffle_UsesTheGameRandom_DeterministicPerSeed()
        {
            var a = ReshuffleScenario(5).game;
            var b = ReshuffleScenario(5).game;
            Assert.AreEqual(Ids(a.ViewFor(P1).Hand), Ids(b.ViewFor(P1).Hand));
        }

        [Test]
        public void Draw_BothPilesEmpty_DrawsAsManyAsRemain()
        {
            // 13-card deck: after the deal and P0's draw a single card is left for P1.
            var game = NewGame(2, 13);
            var result = game.Execute(new EndTurn(P0));

            Assert.AreEqual(1, result.Events.OfType<CardsDrawn>().Single().Cards.Count);
            Assert.AreEqual(6, game.ViewFor(P1).Hand.Count);
        }

        [Test]
        public void Draw_NothingLeftAtAll_EmitsNoDrawEvent()
        {
            var game = NewGame(2, 12);
            var result = game.Execute(new EndTurn(P0));

            Assert.IsEmpty(result.Events.OfType<CardsDrawn>());
            Assert.AreEqual(5, game.ViewFor(P1).Hand.Count);
        }

        // --- player view ---

        [Test]
        public void View_ExposesOwnHandOpponentSizesPilesTurnAndPendingDecision()
        {
            var view = NewGame(3, 40).ViewFor(P1);

            Assert.AreEqual(P1, view.Viewer);
            Assert.AreEqual(5, view.Hand.Count);
            Assert.AreEqual(7, view.OpponentHandSizes[P0]);
            Assert.AreEqual(5, view.OpponentHandSizes[P2]);
            Assert.IsFalse(view.OpponentHandSizes.ContainsKey(P1));
            Assert.AreEqual(40 - 17, view.DrawPileSize);
            Assert.AreEqual(0, view.DiscardPileSize);
            Assert.AreEqual(P0, view.ActivePlayer);
            Assert.IsNull(view.PendingDecision);
        }

        [Test]
        public void View_ShowsThePendingDecisionToEveryone()
        {
            var game = GameWhereActivePlayerHoldsNine();
            game.Execute(new EndTurn(P0, forced: true));

            var decision = (DiscardDecision)game.ViewFor(P1).PendingDecision;
            Assert.AreEqual(P0, decision.Player);
        }

        [Test]
        public void View_OfUnknownPlayer_Throws()
        {
            var game = NewGame(2);
            Assert.Throws<ArgumentOutOfRangeException>(() => game.ViewFor(new PlayerId(2)));
        }

        [Test]
        public void ThePlayerView_NamesThePlayerAfterTheActivePlayer_AsNext_UntilTheGameIsOver()
        {
            var game = NewGame(3);
            Assert.AreEqual(new PlayerId(1), game.ViewFor(new PlayerId(2)).NextPlayer);

            game.Execute(new EndTurn(new PlayerId(0)));
            game.Execute(new EndTurn(new PlayerId(1)));
            Assert.AreEqual(new PlayerId(0), game.ViewFor(new PlayerId(1)).NextPlayer);

            Assert.IsNull(TestGames.GameWhereP0HasWon().ViewFor(new PlayerId(1)).NextPlayer);
        }
    }
}
