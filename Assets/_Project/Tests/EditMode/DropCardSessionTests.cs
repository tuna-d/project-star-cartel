using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    /// <summary>Dragging a hand card onto a <see cref="DropZone"/> through the <see cref="HotSeatSession"/>: which zones a card lists and what dropping on one does.</summary>
    public class DropCardSessionTests
    {
        private static readonly string Vault3 = "Put in Vault · +3<sprite=\"CutGem\" name=\"cut-gem\" tint=1>";

        private static HotSeatSession SessionWhereP0Holds(params CardDefinition[] cards) =>
            HotSeatSession.Start(GameWhereP0Holds(cards), openHands: true);

        private static int IdOf(HotSeatSession session, CardDefinition definition, int skip = 0) =>
            session.Screen.View.Hand.Where(c => c.Definition == definition).Skip(skip).First().InstanceId;

        private static DropOffer[] OffersOf(HotSeatSession session, int cardId) =>
            session.Screen.DropZones.TryGetValue(cardId, out var offers) ? offers.ToArray() : new DropOffer[0];

        private static int[] HandIds(HotSeatSession session) => session.Screen.Hand.Select(c => c.InstanceId).ToArray();

        private static void SpendAllPlays(HotSeatSession session)
        {
            for (var i = 0; i < CoreInfo.MaxPlaysPerTurn; i++)
            {
                session.DropCard(IdOf(session, Money3), DropZone.Vault);
                session.PlaybackFinished();
            }
        }

        [Test]
        public void AMoneyCard_ListsTheVault_WithTheCashValueItAdds()
        {
            var session = SessionWhereP0Holds(Money3);

            var offer = OffersOf(session, IdOf(session, Money3)).Single();

            Assert.AreEqual(DropZone.Vault, offer.Zone);
            Assert.AreEqual(Vault3, offer.Label);
        }

        [Test]
        public void TheVaultDropLabel_ShowsTheGain_WhileTheMenuKeepsItsActionLabel()
        {
            var session = SessionWhereP0Holds(Bounty);
            var id = IdOf(session, Bounty);

            session.SelectCard(id);
            var vaultEntry = session.Screen.PlayOptions.Single(o => o.Kind == PlayKind.Vault).Label;
            session.Cancel();

            Assert.AreEqual("Put in Vault (3<sprite=\"CutGem\" name=\"cut-gem\" tint=1>)", vaultEntry);
            Assert.AreEqual(Vault3, OffersOf(session, id).Single(o => o.Zone.Equals(DropZone.Vault)).Label);
        }

        [Test]
        public void ActionsAndTaxLevies_ListTheVault()
        {
            var session = SessionWhereP0Holds(Bounty, WarpJump, Regional, Universal);

            foreach (var card in new[] { Bounty, WarpJump, Regional, Universal })
                CollectionAssert.Contains(OffersOf(session, IdOf(session, card)).Select(o => o.Zone), DropZone.Vault, card.Id);
        }

        [Test]
        public void APlanet_DoesNotListTheVault()
        {
            var session = SessionWhereP0Holds(Lyra, PhoenixOrion, Rogue);

            foreach (var card in new[] { Lyra, PhoenixOrion, Rogue })
                CollectionAssert.DoesNotContain(OffersOf(session, IdOf(session, card)).Select(o => o.Zone), DropZone.Vault, card.Id);
        }

        [Test]
        public void DroppingOnTheVault_PutsTheCardInTheVault_WithoutConfirmation_UsingOnePlay()
        {
            var session = SessionWhereP0Holds(Money3);
            var id = IdOf(session, Money3);

            session.DropCard(id, DropZone.Vault);

            var screen = session.Screen;
            Assert.IsNull(screen.Confirmation);
            Assert.IsNull(screen.SelectedCard);
            Assert.AreEqual(CoreInfo.MaxPlaysPerTurn - 1, screen.View.PlaysLeft);
            CollectionAssert.Contains(screen.Vault.Select(c => c.InstanceId), id);
            CollectionAssert.DoesNotContain(HandIds(session), id);
        }

        [Test]
        public void DroppingOnTheVault_GivesTheSameResultAsChoosingTheVaultEntry()
        {
            var clicked = SessionWhereP0Holds(Bounty, Money3);
            var dropped = SessionWhereP0Holds(Bounty, Money3);
            var id = IdOf(clicked, Bounty);

            clicked.SelectCard(id);
            clicked.ChoosePlay(clicked.Screen.PlayOptions.ToList().FindIndex(o => o.Kind == PlayKind.Vault));
            dropped.DropCard(id, DropZone.Vault);

            CollectionAssert.AreEqual(clicked.Screen.EventsToPlay.Select(e => e.GetType()), dropped.Screen.EventsToPlay.Select(e => e.GetType()));
            CollectionAssert.AreEqual(clicked.Screen.Vault.Select(c => c.InstanceId), dropped.Screen.Vault.Select(c => c.InstanceId));
            CollectionAssert.AreEqual(HandIds(clicked), HandIds(dropped));
            Assert.AreEqual(clicked.Screen.View.PlaysLeft, dropped.Screen.View.PlaysLeft);
        }

        [Test]
        public void DroppingOnTheVault_WhileAnotherCardsMenuIsOpen_PlaysTheDroppedCard()
        {
            var session = SessionWhereP0Holds(Money3, Bounty);
            session.SelectCard(IdOf(session, Bounty));
            var money = IdOf(session, Money3);

            session.DropCard(money, DropZone.Vault);

            CollectionAssert.Contains(session.Screen.Vault.Select(c => c.InstanceId), money);
            Assert.IsNull(session.Screen.SelectedCard);
            Assert.AreEqual(CoreInfo.MaxPlaysPerTurn - 1, session.Screen.View.PlaysLeft);
        }

        [Test]
        public void WithNoPlaysLeft_NoCardListsAnyDropZone()
        {
            var session = SessionWhereP0Holds(Money3, Money3, Money3, Money3);
            SpendAllPlays(session);

            Assert.AreEqual(0, session.Screen.View.PlaysLeft);
            Assert.IsEmpty(session.Screen.DropZones);
        }

        [Test]
        public void WhileEventsPlay_NoCardListsAnyDropZone_AndADropIsIgnored()
        {
            var session = SessionWhereP0Holds(Money3, Money3);
            session.DropCard(IdOf(session, Money3), DropZone.Vault);
            Assert.IsTrue(session.Screen.InputLocked);
            var screen = session.Screen;

            session.DropCard(IdOf(session, Money3), DropZone.Vault);

            Assert.IsEmpty(screen.DropZones);
            Assert.AreSame(screen, session.Screen);
        }

        [Test]
        public void WhileAnAIPlayerDecides_NoCardListsAnyDropZone_ButTheHandCanStillBeRearranged()
        {
            var session = HotSeatSession.Start(GameWhereP0Holds(Money3), seats: new[] { SeatKind.HumanPlayer, SeatKind.AIPlayer });
            session.EndTurn();
            session.PlaybackFinished();
            Assert.IsTrue(session.Screen.AIStepDue);
            var before = HandIds(session);

            session.MoveHandCard(before[0], 3);

            Assert.IsEmpty(session.Screen.DropZones);
            Assert.AreEqual(before[0], HandIds(session)[3]);
        }

        [Test]
        public void InTheSpectatorView_NoCardListsAnyDropZone()
        {
            var session = HotSeatSession.Start(GameWhereP0Holds(Money3), seats: new[] { SeatKind.AIPlayer, SeatKind.AIPlayer });

            Assert.IsTrue(session.Screen.IsSpectatorView);
            Assert.IsEmpty(session.Screen.DropZones);
        }

        [Test]
        public void WhileTheHandoffScreenIsShown_NoCardListsAnyDropZone_AndTheNextPlayerGetsTheirOwn()
        {
            var session = HotSeatSession.Start(GameWhere(new[] { Money3 }, new[] { Bounty }));
            session.ConfirmHandoff();
            session.PlaybackFinished();
            session.EndTurn();
            session.PlaybackFinished();
            Assert.IsTrue(session.Screen.ShowsHandoffScreen);
            Assert.IsEmpty(session.Screen.DropZones);

            session.ConfirmHandoff();
            session.PlaybackFinished();

            Assert.AreEqual(P1, session.Screen.Viewer);
            var hand = session.Screen.Hand.Select(c => c.InstanceId).ToArray();
            CollectionAssert.IsSubsetOf(session.Screen.DropZones.Keys, hand);
            CollectionAssert.Contains(session.Screen.DropZones.Keys, IdOf(session, Bounty));
        }

        [Test]
        public void DroppingACardOnAZoneItDoesNotList_ChangesNothing()
        {
            var session = SessionWhereP0Holds(Lyra, Money3);
            var screen = session.Screen;

            session.DropCard(IdOf(session, Lyra), DropZone.Vault);
            session.DropCard(IdOf(session, Money3), DropZone.Table);
            session.DropCard(IdOf(session, Money3), DropZone.DiscardPile);
            session.DropCard(-1, DropZone.Vault);

            Assert.AreSame(screen, session.Screen);
        }

        [Test]
        public void ADragOutToPlay_LeavesAutoSortOn()
        {
            var session = SessionWhereP0Holds(Money3, Lyra);
            session.SetAutoSort(true);

            session.DropCard(IdOf(session, Money3), DropZone.Vault);

            Assert.IsTrue(session.Screen.AutoSort);
        }

        [Test]
        public void ADropInsideTheHand_TurnsAutoSortOff()
        {
            var session = SessionWhereP0Holds(Money3, Lyra);
            session.SetAutoSort(true);

            session.MoveHandCard(HandIds(session)[0], 2);

            Assert.IsFalse(session.Screen.AutoSort);
        }
    }
}
