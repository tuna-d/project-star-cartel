using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    /// <summary>Handing events to the screen to play, locking input while they play, and speeding playback up, through the <see cref="HotSeatSession"/>.</summary>
    public class PlaybackSessionTests
    {
        private static int IdOf(HotSeatSession session, CardDefinition definition) =>
            session.Screen.View.Hand.First(c => c.Definition == definition).InstanceId;

        /// <summary>A session where P0 has just put a 3 Cr card in their Vault, whose event is still to play.</summary>
        private static HotSeatSession SessionPlayingAVaultPlay()
        {
            var session = HotSeatSession.Start(GameWhereP0Holds(Money3, Lyra), openHands: true);
            session.SelectCard(IdOf(session, Money3));
            session.ChoosePlay(0);
            return session;
        }

        [Test]
        public void APlay_HandsItsEventsToTheScreenAndLocksInput()
        {
            var session = SessionPlayingAVaultPlay();

            var screen = session.Screen;
            Assert.IsTrue(screen.InputLocked);
            Assert.AreEqual(3, screen.EventsToPlay.OfType<CardPlayedToVault>().Single().Card.Definition.CashValue);
            Assert.AreEqual(PlaybackSpeed.Normal, screen.Playback);
            Assert.IsEmpty(screen.SelectableCards);
            Assert.IsFalse(screen.CanEndTurn);
        }

        [Test]
        public void WhileEventsPlay_IntentsAreIgnored()
        {
            var session = SessionPlayingAVaultPlay();
            var lyra = IdOf(session, Lyra);

            session.SelectCard(lyra);
            session.ClickCard(lyra);
            session.ChoosePlay(0);
            session.SelectSystem(StarSystemId.Lyra);
            session.Confirm();
            session.Cancel();
            session.EndTurn();

            var screen = session.Screen;
            Assert.IsNull(screen.SelectedCard);
            Assert.IsEmpty(screen.PlayOptions);
            Assert.IsEmpty(screen.View.Tables[P0]);
            Assert.AreEqual(CoreInfo.MaxPlaysPerTurn - 1, screen.View.PlaysLeft);
            Assert.AreEqual(P0, screen.View.ActivePlayer);
            Assert.IsTrue(screen.InputLocked);
        }

        [Test]
        public void PlaybackFinished_UnlocksInput_SoTheNextCardCanBePlayed()
        {
            var session = SessionPlayingAVaultPlay();

            session.PlaybackFinished();
            session.SelectCard(IdOf(session, Lyra));

            Assert.IsFalse(session.Screen.InputLocked);
            Assert.IsEmpty(session.Screen.EventsToPlay);
            CollectionAssert.AreEqual(new[] { "Place in Lyra" }, session.Screen.PlayOptions.Select(o => o.Label));
        }

        [Test]
        public void PlaybackFinished_WithNothingPlaying_ChangesNothing()
        {
            var session = HotSeatSession.Start(GameWhereP0Holds(Money3), openHands: true);
            session.SelectCard(IdOf(session, Money3));

            session.PlaybackFinished();

            Assert.AreEqual(IdOf(session, Money3), session.Screen.SelectedCard);
            Assert.IsFalse(session.Screen.InputLocked);
        }

        [Test]
        public void HoldingTheSpeedUpKey_PlaysTheRunningEventsAtFast_AndLettingGoReturnsToNormalAtOnce()
        {
            var session = SessionPlayingAVaultPlay();

            session.SetSpeedUpHeld(true);
            Assert.AreEqual(PlaybackSpeed.Fast, session.Screen.Playback);
            Assert.IsTrue(session.Screen.InputLocked, "Only the screen reporting the playback finished unlocks input.");

            session.SetSpeedUpHeld(false);
            Assert.AreEqual(PlaybackSpeed.Normal, session.Screen.Playback);
            Assert.IsTrue(session.Screen.InputLocked);
        }

        [Test]
        public void HoldingTheSpeedUpKey_StaysFastForEverySpeedUpReport()
        {
            var session = SessionPlayingAVaultPlay();

            session.SetSpeedUpHeld(true);
            session.SetSpeedUpHeld(true);

            Assert.AreEqual(PlaybackSpeed.Fast, session.Screen.Playback);
        }

        [Test]
        public void ReportingTheKeyAsHeldAgain_ChangesNothing()
        {
            var session = SessionPlayingAVaultPlay();
            session.SetSpeedUpHeld(true);
            var screen = session.Screen;

            session.SetSpeedUpHeld(true);

            Assert.AreSame(screen, session.Screen, "A frame that reports the same state does not make a new screen.");
        }

        [Test]
        public void HoldingTheSpeedUpKey_WithNothingPlaying_PlaysNothingFast()
        {
            var session = HotSeatSession.Start(GameWhereP0Holds(Money3), openHands: true);

            session.SetSpeedUpHeld(true);

            Assert.AreEqual(PlaybackSpeed.Normal, session.Screen.Playback);
        }

        [Test]
        public void ANewEventQueue_StartsAtFast_WhileTheKeyIsHeld()
        {
            var session = SessionPlayingAVaultPlay();
            session.PlaybackFinished();
            session.SetSpeedUpHeld(true);

            session.EndTurn();

            Assert.IsTrue(session.Screen.InputLocked);
            Assert.AreEqual(PlaybackSpeed.Fast, session.Screen.Playback);
        }

        [Test]
        public void ANewEventQueue_StartsAtNormal_AfterTheKeyWasLetGo()
        {
            var session = SessionPlayingAVaultPlay();
            session.SetSpeedUpHeld(true);
            session.PlaybackFinished();
            session.SetSpeedUpHeld(false);

            session.EndTurn();

            Assert.IsTrue(session.Screen.InputLocked);
            Assert.AreEqual(PlaybackSpeed.Normal, session.Screen.Playback);
        }

        [Test]
        public void TheKeyStaysHeld_AcrossQueues()
        {
            var session = SessionPlayingAVaultPlay();
            session.SetSpeedUpHeld(true);
            session.PlaybackFinished();
            Assert.AreEqual(PlaybackSpeed.Normal, session.Screen.Playback, "Nothing plays, so nothing is fast.");

            session.EndTurn();

            Assert.AreEqual(PlaybackSpeed.Fast, session.Screen.Playback);
        }

        [Test]
        public void TheTurnChange_IsPlayedForTheNextPlayer_WithTheirOwnDrawOnly()
        {
            var session = HotSeatSession.Start(3, 7UL, openHands: true);
            session.PlaybackFinished();

            session.EndTurn();

            var events = session.Screen.EventsToPlay;
            Assert.IsInstanceOf<TurnEnded>(events.First());
            var drawn = events.OfType<CardsDrawn>().Single();
            Assert.AreEqual(P1, drawn.Player);
            Assert.IsNotNull(drawn.Cards);
        }
    }
}
