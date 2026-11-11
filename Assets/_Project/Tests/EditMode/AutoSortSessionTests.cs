using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    /// <summary>
    /// Auto-sort through the <see cref="HotSeatSession"/>: off at the start, it keeps the hand in a fixed order while it
    /// is on, drawn cards joining in their place; dragging a card turns it off, and each Human Player has their own.
    /// </summary>
    public class AutoSortSessionTests
    {
        private static string[] HandIds(HotSeatSession session) => session.Screen.Hand.Select(c => c.Definition.Id).ToArray();

        private static int[] HandInstanceIds(HotSeatSession session) => session.Screen.Hand.Select(c => c.InstanceId).ToArray();

        private static string[] Ids(params CardDefinition[] cards) => cards.Select(c => c.Id).ToArray();

        [Test]
        public void AutoSort_IsOff_WhenTheGameStarts()
        {
            var game = GameWhereP0Holds(Money5, Lyra, RaiseShields);
            var session = HotSeatSession.Start(game, openHands: true);

            Assert.IsFalse(session.Screen.AutoSort);
            CollectionAssert.AreEqual(game.ViewFor(P0).Hand.Select(c => c.InstanceId), HandInstanceIds(session));
        }

        [Test]
        public void TurningItOn_PutsShieldsAndInvasionFirst_ThenPlanets_ThenOtherActions_ThenMoneyByValue()
        {
            var session = HotSeatSession.Start(
                GameWhereP0Holds(Money5, Bounty, Lyra, SystemInvasion, Orion, Money2, RaiseShields), openHands: true);

            session.SetAutoSort(true);

            Assert.IsTrue(session.Screen.AutoSort);
            CollectionAssert.AreEqual(Ids(RaiseShields, SystemInvasion, Orion, Lyra, Bounty, Money2, Money5), HandIds(session));
        }

        [Test]
        public void Planets_GoInStarSystemOrder_WithDualPlanetsAndThenRoguePlanetsAfterThePlainOnes()
        {
            var session = HotSeatSession.Start(
                GameWhereP0Holds(Rogue, PhoenixOrion, Lyra, CygnusLyra, Andromeda, Orion, Draco), openHands: true);

            session.SetAutoSort(true);

            CollectionAssert.AreEqual(Ids(Orion, Andromeda, Draco, Lyra, CygnusLyra, PhoenixOrion, Rogue), HandIds(session));
        }

        [Test]
        public void OtherActions_ComeBeforeTaxLevies_AndBeforeMoney()
        {
            var session = HotSeatSession.Start(
                GameWhereP0Holds(Universal, Money1, Regional, DoubleTax, WarpJump, Bounty, SpySatellite), openHands: true);

            session.SetAutoSort(true);

            CollectionAssert.AreEqual(Ids(SpySatellite, Bounty, DoubleTax, WarpJump, Regional, Universal, Money1), HandIds(session));
        }

        [Test]
        public void DrawnCards_JoinInTheirPlace()
        {
            // The last two arrive at the start of P0's second turn.
            var session = HotSeatSession.Start(
                GameWhereP0Holds(Money5, Bounty, Lyra, Orion, Money2, Money1, Andromeda, RaiseShields, Money3), openHands: true);
            session.SetAutoSort(true);

            session.EndTurn();
            session.PlaybackFinished();
            session.EndTurn();
            session.PlaybackFinished();

            Assert.AreEqual(P0, session.Screen.Viewer);
            Assert.IsTrue(session.Screen.AutoSort);
            CollectionAssert.AreEqual(Ids(RaiseShields, Orion, Andromeda, Lyra, Bounty, Money1, Money2, Money3, Money5),
                HandIds(session));
        }

        [Test]
        public void DraggingACard_TurnsItOff_AndKeepsTheOrder_WithTheCardWhereItWasDropped()
        {
            var session = HotSeatSession.Start(
                GameWhereP0Holds(Money5, Bounty, Lyra, SystemInvasion, Orion, Money2, RaiseShields), openHands: true);
            session.SetAutoSort(true);
            var sorted = HandInstanceIds(session);

            session.MoveHandCard(sorted[6], 0);

            Assert.IsFalse(session.Screen.AutoSort);
            CollectionAssert.AreEqual(sorted.Take(6).Prepend(sorted[6]), HandInstanceIds(session));
        }

        [Test]
        public void DroppingACardWhereItWas_StillTurnsItOff()
        {
            var session = HotSeatSession.Start(
                GameWhereP0Holds(Money5, Bounty, Lyra, SystemInvasion, Orion, Money2, RaiseShields), openHands: true);
            session.SetAutoSort(true);
            var sorted = HandInstanceIds(session);

            session.MoveHandCard(sorted[2], 2);

            Assert.IsFalse(session.Screen.AutoSort);
            CollectionAssert.AreEqual(sorted, HandInstanceIds(session));
        }

        [Test]
        public void OnceTurnedOff_DrawnCardsJoinOnTheRight_AgainAsTheHandOrder()
        {
            var session = HotSeatSession.Start(
                GameWhereP0Holds(Money5, Bounty, Lyra, Orion, Money2, Money1, Andromeda, RaiseShields, Money3), openHands: true);
            session.SetAutoSort(true);
            session.SetAutoSort(false);
            var sorted = HandInstanceIds(session);

            session.EndTurn();
            session.PlaybackFinished();
            session.EndTurn();
            session.PlaybackFinished();

            Assert.IsFalse(session.Screen.AutoSort);
            CollectionAssert.AreEqual(sorted, HandInstanceIds(session).Take(sorted.Length));
            CollectionAssert.AreEqual(Ids(RaiseShields, Money3), HandIds(session).Skip(sorted.Length));
        }

        [Test]
        public void EachHumanPlayer_HasTheirOwnAutoSort()
        {
            var session = HotSeatSession.Start(GameWhere(
                new[] { Money5, Bounty, Lyra, SystemInvasion, Orion, Money2, RaiseShields },
                new[] { Money3, Draco, Money1, Bounty, Orion }));
            session.ConfirmHandoff();
            session.PlaybackFinished();
            session.SetAutoSort(true);

            session.EndTurn();
            session.PlaybackFinished();
            session.ConfirmHandoff();
            session.PlaybackFinished();
            Assert.AreEqual(P1, session.Screen.Viewer);
            Assert.IsFalse(session.Screen.AutoSort);
            CollectionAssert.AreEqual(Ids(Money3, Draco, Money1, Bounty, Orion), HandIds(session).Take(5));

            session.EndTurn();
            session.PlaybackFinished();
            session.ConfirmHandoff();
            session.PlaybackFinished();
            Assert.AreEqual(P0, session.Screen.Viewer);
            Assert.IsTrue(session.Screen.AutoSort);
            // The two drawn filler Money cards of value 1 sort in before Money2.
            CollectionAssert.AreEqual(Ids(RaiseShields, SystemInvasion, Orion, Lyra, Bounty), HandIds(session).Take(5));
        }

        private static HotSeatSession SessionAtAnAITurn()
        {
            var session = HotSeatSession.Start(
                GameWhereP0Holds(Money5, Bounty, Lyra, SystemInvasion, Orion, Money2, RaiseShields),
                seats: new[] { SeatKind.HumanPlayer, SeatKind.AIPlayer });
            session.PlaybackFinished();
            session.EndTurn();
            return session;
        }

        [Test]
        public void WhileEventsPlay_SwitchingAutoSort_IsAccepted()
        {
            var session = SessionAtAnAITurn();
            Assert.IsTrue(session.Screen.EventsToPlay.Count > 0, "events should be playing after End Turn");

            session.SetAutoSort(true);

            Assert.IsTrue(session.Screen.AutoSort);
            CollectionAssert.AreEqual(Ids(RaiseShields, SystemInvasion, Orion, Lyra, Bounty, Money2, Money5), HandIds(session).Take(7));
        }

        [Test]
        public void WhileEventsPlay_MovingAHandCard_IsAccepted()
        {
            var session = SessionAtAnAITurn();
            var before = HandInstanceIds(session);

            session.MoveHandCard(before[6], 0);

            CollectionAssert.AreEqual(before.Take(6).Prepend(before[6]), HandInstanceIds(session).Take(7));
        }

        [Test]
        public void OnAnAIPlayersTurn_SwitchingAndMoving_AreAccepted()
        {
            var session = SessionAtAnAITurn();
            session.PlaybackFinished();
            Assert.IsNotNull(session.Screen.WaitingOnAI, "an AI Player should be deciding");
            var before = HandInstanceIds(session);

            session.MoveHandCard(before[6], 0);
            Assert.AreEqual(before[6], HandInstanceIds(session)[0]);

            session.SetAutoSort(true);
            Assert.IsTrue(session.Screen.AutoSort);
            CollectionAssert.AreEqual(Ids(RaiseShields, SystemInvasion, Orion, Lyra, Bounty, Money2, Money5), HandIds(session).Take(7));
        }

        [Test]
        public void ACardArrivingByPlayback_AfterTheSwitch_TakesItsSortedPlace()
        {
            var session = HotSeatSession.Start(
                GameWhereP0Holds(Money5, Bounty, Lyra, Orion, Money2, Money1, Andromeda, RaiseShields, Money3),
                seats: new[] { SeatKind.HumanPlayer, SeatKind.AIPlayer });
            session.PlaybackFinished();
            session.EndTurn();
            session.SetAutoSort(true);

            while (session.Screen.Viewer != P0 || session.Screen.EventsToPlay.Count > 0 || session.Screen.WaitingOnAI != null)
            {
                if (session.Screen.EventsToPlay.Count > 0) session.PlaybackFinished();
                else session.StepAI();
            }

            Assert.IsTrue(session.Screen.AutoSort);
            CollectionAssert.AreEqual(Ids(RaiseShields, Orion, Andromeda, Lyra, Bounty, Money1, Money2, Money3, Money5), HandIds(session));
        }

        [Test]
        public void WhileTheHandoffScreenHidesTheGame_TurningItOn_IsIgnored()
        {
            var session = HotSeatSession.Start(GameWhereP0Holds());
            Assert.IsTrue(session.Screen.ShowsHandoffScreen);
            var screen = session.Screen;

            session.SetAutoSort(true);

            Assert.AreSame(screen, session.Screen);
        }

        [Test]
        public void InTheSpectatorView_TurningItOn_IsIgnored()
        {
            var session = HotSeatSession.Start(GameWhereP0Holds(), seats: new[] { SeatKind.AIPlayer, SeatKind.AIPlayer });
            Assert.IsTrue(session.Screen.IsSpectatorView);
            var screen = session.Screen;

            session.SetAutoSort(true);

            Assert.AreSame(screen, session.Screen);
        }
    }
}
