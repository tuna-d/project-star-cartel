using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    /// <summary>
    /// The hand order through the <see cref="HotSeatSession"/>: each Human Player arranges their hand, the order lasts the
    /// whole game, new cards join on the right and cards that leave drop out.
    /// </summary>
    public class HandOrderSessionTests
    {
        private static int[] HandIds(HotSeatSession session) => session.Screen.Hand.Select(c => c.InstanceId).ToArray();

        /// <summary><paramref name="ids"/> with the card at <paramref name="from"/> moved to <paramref name="to"/>.</summary>
        private static int[] Moved(int[] ids, int from, int to)
        {
            var list = ids.ToList();
            var id = list[from];
            list.RemoveAt(from);
            list.Insert(to, id);
            return list.ToArray();
        }

        [Test]
        public void HandReadout_ReportsTheCountAndLimit()
        {
            var session = HotSeatSession.Start(GameWhereP0Holds(), openHands: true);
            Assert.AreEqual(7, session.Screen.HandCount);
            Assert.AreEqual(7, session.Screen.HandLimit);
        }

        [Test]
        public void TheLargestHandOfTheTurn_IsKeptUntilTheTurnEnds_ThenTheNextTurnStartsAnew()
        {
            var warp = DeckFactory.CreateDeck().First(d => d.Id == "action.warp-jump");
            var game = Game.Create(2, Enumerable.Repeat(warp, 50).ToArray(), new Pcg32(1));
            var viewer = game.ActivePlayer;
            var session = HotSeatSession.Start(game, openHands: true);
            session.PlaybackFinished();
            Assert.AreEqual(7, session.Screen.HandPeakThisTurn);

            for (var i = 0; i < 3; i++)
            {
                session.DropCard(session.Screen.Hand[0].InstanceId, DropZone.Vault);
                session.PlaybackFinished();
            }
            Assert.AreEqual(4, session.Screen.HandCount);
            Assert.AreEqual(7, session.Screen.HandPeakThisTurn, "The hand was 7 cards this turn.");

            session.EndTurn();
            session.PlaybackFinished();
            session.EndTurn();
            session.PlaybackFinished();
            Assert.AreEqual(viewer, session.Screen.Viewer);
            Assert.AreEqual(6, session.Screen.HandCount);
            Assert.AreEqual(6, session.Screen.HandPeakThisTurn, "The next turn starts from its own hand.");
        }

        [Test]
        public void HandReadout_UpdatesAfterDiscard()
        {
            var game = Scenarios.Find(Scenarios.OverTheHandLimit).CreateGame();
            var session = HotSeatSession.Start(game, seats: new[] { SeatKind.HumanPlayer, SeatKind.AIPlayer });
            Assert.AreEqual(9, session.Screen.HandCount);
            foreach (var card in session.Screen.Hand.Take(2).ToArray()) session.ToggleCard(card.InstanceId);

            session.Confirm();
            session.PlaybackFinished();

            Assert.AreEqual(P0, session.Screen.Viewer);
            Assert.AreEqual(7, session.Screen.HandCount);
        }

        [Test]
        public void TheHand_StartsInTheOrderTheCardsArrived()
        {
            var game = GameWhereP0Holds();
            var session = HotSeatSession.Start(game, openHands: true);

            CollectionAssert.AreEqual(game.ViewFor(P0).Hand.Select(c => c.InstanceId), HandIds(session));
        }

        [Test]
        public void MovingACard_PutsItAtTheDropPosition()
        {
            var session = HotSeatSession.Start(GameWhereP0Holds(), openHands: true);
            var before = HandIds(session);

            session.MoveHandCard(before[5], 1);

            CollectionAssert.AreEqual(Moved(before, 5, 1), HandIds(session));
        }

        [Test]
        public void MovingACard_ToTheRight_PutsItAtTheDropPosition()
        {
            var session = HotSeatSession.Start(GameWhereP0Holds(), openHands: true);
            var before = HandIds(session);

            session.MoveHandCard(before[0], 4);

            CollectionAssert.AreEqual(Moved(before, 0, 4), HandIds(session));
        }

        [Test]
        public void APositionPastEitherEnd_MovesTheCardToThatEnd()
        {
            var session = HotSeatSession.Start(GameWhereP0Holds(), openHands: true);
            var before = HandIds(session);

            session.MoveHandCard(before[2], 99);
            CollectionAssert.AreEqual(Moved(before, 2, before.Length - 1), HandIds(session));

            session.MoveHandCard(before[2], -3);
            CollectionAssert.AreEqual(Moved(before, 2, 0), HandIds(session));
        }

        [Test]
        public void ACardNotInHand_IsIgnored()
        {
            var game = GameWhereP0Holds();
            var session = HotSeatSession.Start(game, openHands: true);
            var screen = session.Screen;

            session.MoveHandCard(game.ViewFor(P1).Hand[0].InstanceId, 0);

            Assert.AreSame(screen, session.Screen);
        }

        [Test]
        public void MovingACard_KeepsThePlayInProgress()
        {
            var session = HotSeatSession.Start(GameWhereP0Holds(), openHands: true);
            var ids = HandIds(session);
            session.SelectCard(ids[3]);

            session.MoveHandCard(ids[3], 0);

            Assert.AreEqual(ids[3], session.Screen.SelectedCard);
            Assert.IsNotEmpty(session.Screen.PlayOptions);
        }

        [Test]
        public void DroppingACardWhereItWas_LeavesTheScreenAsItIs()
        {
            var session = HotSeatSession.Start(GameWhereP0Holds(), openHands: true);
            var screen = session.Screen;

            session.MoveHandCard(HandIds(session)[2], 2);

            Assert.AreSame(screen, session.Screen);
        }

        [Test]
        public void WhileAnAIPlayerDecides_TheHumanPlayerCanStillMoveTheirCards()
        {
            var session = HotSeatSession.Start(GameWhereP0Holds(), seats: new[] { SeatKind.HumanPlayer, SeatKind.AIPlayer });
            session.EndTurn();
            session.PlaybackFinished();
            Assert.IsTrue(session.Screen.AIStepDue);
            var before = HandIds(session);

            session.MoveHandCard(before[0], 3);

            CollectionAssert.AreEqual(Moved(before, 0, 3), HandIds(session));
            Assert.IsTrue(session.Screen.AIStepDue);
        }

        [Test]
        public void InTheSpectatorView_MovingACard_IsIgnored()
        {
            var game = GameWhereP0Holds();
            var session = HotSeatSession.Start(game, seats: new[] { SeatKind.AIPlayer, SeatKind.AIPlayer });
            Assert.IsTrue(session.Screen.IsSpectatorView);
            var screen = session.Screen;

            session.MoveHandCard(game.ViewFor(P0).Hand[0].InstanceId, 3);

            Assert.AreSame(screen, session.Screen);
        }

        [Test]
        public void WhileEventsPlay_MovingACard_IsAccepted()
        {
            var session = HotSeatSession.Start(GameWhereP0Holds(), openHands: true);
            var ids = HandIds(session);
            session.SelectCard(ids[0]);
            session.ChoosePlay(session.Screen.PlayOptions.ToList().FindIndex(o => o.Kind == PlayKind.Vault));
            var before = HandIds(session);

            session.MoveHandCard(before[3], 0);

            CollectionAssert.AreEqual(new[] { before[3] }.Concat(before.Where(id => id != before[3])), HandIds(session));
        }

        [Test]
        public void ThePlayedCard_DropsOut_AndTheRestKeepTheirOrder()
        {
            var session = HotSeatSession.Start(GameWhereP0Holds(), openHands: true);
            var ids = HandIds(session);
            session.MoveHandCard(ids[6], 0);
            var arranged = HandIds(session);

            session.SelectCard(arranged[2]);
            session.ChoosePlay(session.Screen.PlayOptions.ToList().FindIndex(o => o.Kind == PlayKind.Vault));
            session.PlaybackFinished();

            CollectionAssert.AreEqual(arranged.Where(id => id != arranged[2]), HandIds(session));
            Assert.AreEqual(6, session.Screen.HandCount);
        }

        [Test]
        public void DrawnCards_JoinOnTheRight_AndTheOrderLastsOverTurns()
        {
            var game = GameWhereP0Holds();
            var session = HotSeatSession.Start(game, openHands: true);
            var ids = HandIds(session);
            session.MoveHandCard(ids[6], 0);
            session.MoveHandCard(ids[0], 3);
            var arranged = HandIds(session);

            session.EndTurn();
            session.PlaybackFinished();
            session.EndTurn();
            session.PlaybackFinished();

            Assert.AreEqual(P0, session.Screen.Viewer);
            var hand = HandIds(session);
            Assert.AreEqual(arranged.Length + CoreInfo.CardsDrawnPerTurn, hand.Length);
            Assert.AreEqual(9, session.Screen.HandCount);
            CollectionAssert.AreEqual(arranged, hand.Take(arranged.Length));
            var drawn = game.ViewFor(P0).Hand.Select(c => c.InstanceId).Except(arranged);
            CollectionAssert.AreEqual(drawn, hand.Skip(arranged.Length));
        }

        [Test]
        public void EachHumanPlayer_KeepsTheirOwnOrder()
        {
            var session = HotSeatSession.Start(GameWhereP0Holds(), turnTimerSeconds: 60);
            session.ConfirmHandoff();
            session.PlaybackFinished();
            var p0 = HandIds(session);
            session.MoveHandCard(p0[0], 6);
            var p0Arranged = HandIds(session);

            session.EndTurn();
            session.PlaybackFinished();
            session.ConfirmHandoff();
            session.PlaybackFinished();
            Assert.AreEqual(P1, session.Screen.Viewer);
            var p1 = HandIds(session);
            session.MoveHandCard(p1[p1.Length - 1], 0);
            var p1Arranged = HandIds(session);

            session.EndTurn();
            session.PlaybackFinished();
            session.ConfirmHandoff();
            session.PlaybackFinished();
            Assert.AreEqual(P0, session.Screen.Viewer);
            CollectionAssert.AreEqual(p0Arranged, HandIds(session).Take(p0Arranged.Length));

            // Nine cards in hand with plays left: only the Turn Timer ends the turn, and two cards are discarded.
            session.TimePassed(60);
            session.PlaybackFinished();
            Assert.AreEqual(DecisionPanel.Discard, session.Screen.Panel);
            foreach (var card in HandIds(session).Take(2)) session.ToggleCard(card);
            session.Confirm();
            session.PlaybackFinished();
            session.ConfirmHandoff();
            session.PlaybackFinished();
            Assert.AreEqual(P1, session.Screen.Viewer);
            CollectionAssert.AreEqual(p1Arranged, HandIds(session).Take(p1Arranged.Length));
        }

        private static HotSeatSession CrowdedHand()
        {
            var game = Scenarios.Find(Scenarios.OverTheHandLimit).CreateGame();
            return HotSeatSession.Start(game, seats: new[] { SeatKind.HumanPlayer, SeatKind.AIPlayer });
        }

        [Test]
        public void ACrowdedHand_ReadsAlongTheBackRowAndThenTheFrontRow()
        {
            var session = CrowdedHand();
            var ids = HandIds(session);
            Assert.AreEqual(9, ids.Length);
            Assert.IsTrue(HandRows.IsTwoRows(ids.Length, ScreenLayout.Landscape));

            var back = Enumerable.Range(0, HandRows.BackCount(ids.Length)).Select(c => ids[HandRows.IndexOf(ids.Length, HandRows.Back, c)]);
            var front = Enumerable.Range(0, HandRows.FrontCount(ids.Length)).Select(c => ids[HandRows.IndexOf(ids.Length, HandRows.Front, c)]);

            CollectionAssert.AreEqual(ids.Take(4), back);
            CollectionAssert.AreEqual(ids.Skip(4), front);
        }

        [Test]
        public void DraggingACardFromTheBackRowToTheFrontRow_ReordersTheHand()
        {
            var session = CrowdedHand();
            var before = HandIds(session);
            var count = before.Length;

            // The second card of the back row is let go on the first slot of the front row.
            var from = HandRows.IndexOf(count, HandRows.Back, 1);
            var to = HandRows.IndexOf(count, HandRows.Front, 0);
            session.MoveHandCard(before[from], to);

            var after = HandIds(session);
            CollectionAssert.AreEqual(Moved(before, from, to), after);
            Assert.AreEqual(before[from], after[HandRows.IndexOf(count, HandRows.Front, 0)], "It now leads the front row.");
        }

        [Test]
        public void DraggingACardFromTheFrontRowToTheBackRow_ReordersTheHand()
        {
            var session = CrowdedHand();
            var before = HandIds(session);
            var count = before.Length;

            var from = HandRows.IndexOf(count, HandRows.Front, 3);
            var to = HandRows.IndexOf(count, HandRows.Back, 0);
            session.MoveHandCard(before[from], to);

            var after = HandIds(session);
            CollectionAssert.AreEqual(Moved(before, from, to), after);
            Assert.AreEqual(before[from], after[0], "It now leads the back row.");
        }

        [Test]
        public void WhileTheHandoffScreenHidesTheGame_NoHandIsShown_AndMovingIsIgnored()
        {
            var game = GameWhereP0Holds();
            var session = HotSeatSession.Start(game);
            Assert.IsTrue(session.Screen.ShowsHandoffScreen);
            Assert.IsEmpty(session.Screen.Hand);
            Assert.AreEqual(0, session.Screen.HandCount);
            var screen = session.Screen;

            session.MoveHandCard(game.ViewFor(P0).Hand[0].InstanceId, 3);

            Assert.AreSame(screen, session.Screen);
        }
    }
}
