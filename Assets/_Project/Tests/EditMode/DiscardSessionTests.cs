using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    /// <summary>Choosing the cards to discard at the end of a turn through the <see cref="HotSeatSession"/>.</summary>
    public class DiscardSessionTests
    {
        /// <summary>A two-player session in which P0 ended their second turn with 9 cards and must discard 2.</summary>
        private static HotSeatSession SessionWhereP0MustDiscardTwo()
        {
            var session = HotSeatSession.Start(2, 7UL, openHands: true);
            for (var i = 0; i < 3; i++)
            {
                session.PlaybackFinished();
                session.EndTurn();
            }
            session.PlaybackFinished();
            Assert.AreEqual(DecisionPanel.Discard, session.Screen.Panel);
            return session;
        }

        private static int[] Hand(HotSeatSession session) => session.Screen.View.Hand.Select(c => c.InstanceId).ToArray();

        [Test]
        public void TheDiscardPanel_OpensWithNothingChosen_AndEveryCardInHandSelectable()
        {
            var session = SessionWhereP0MustDiscardTwo();

            var screen = session.Screen;
            CollectionAssert.AreEquivalent(Hand(session), screen.SelectableCards);
            Assert.IsEmpty(screen.ChosenCards);
            Assert.IsFalse(screen.CanConfirm);
            Assert.IsFalse(screen.CanCancel);
            Assert.AreEqual("Choose 2 cards to discard (0 of 2)", screen.PanelText);
        }

        [Test]
        public void ToggleCard_ChoosesAndUnchoosesACard()
        {
            var session = SessionWhereP0MustDiscardTwo();
            var card = Hand(session)[0];

            session.ToggleCard(card);
            CollectionAssert.AreEqual(new[] { card }, session.Screen.ChosenCards);
            Assert.AreEqual("Choose 2 cards to discard (1 of 2)", session.Screen.PanelText);

            session.ToggleCard(card);
            Assert.IsEmpty(session.Screen.ChosenCards);
        }

        [Test]
        public void Discard_IsEnabledOnlyForTheRightNumberOfCards()
        {
            var session = SessionWhereP0MustDiscardTwo();
            var hand = Hand(session);

            session.ToggleCard(hand[0]);
            Assert.IsFalse(session.Screen.CanConfirm);
            session.ToggleCard(hand[1]);
            Assert.IsTrue(session.Screen.CanConfirm);
            session.ToggleCard(hand[2]);
            Assert.IsFalse(session.Screen.CanConfirm);
        }

        [Test]
        public void ConfirmingTooFewCards_IsIgnored()
        {
            var session = SessionWhereP0MustDiscardTwo();
            session.ToggleCard(Hand(session)[0]);

            session.Confirm();

            Assert.AreEqual(DecisionPanel.Discard, session.Screen.Panel);
            Assert.IsNull(session.Screen.Rejection);
        }

        [Test]
        public void ConfirmingTheDiscard_DiscardsTheChosenCardsAndPassesTheTurn()
        {
            var session = SessionWhereP0MustDiscardTwo();
            var chosen = Hand(session).Take(2).ToArray();
            foreach (var card in chosen) session.ToggleCard(card);

            session.Confirm();

            var screen = session.Screen;
            Assert.IsNull(screen.Rejection);
            Assert.AreEqual(DecisionPanel.None, screen.Panel);
            Assert.AreEqual(P1, screen.Viewer);
            CollectionAssert.AreEquivalent(chosen, screen.EventsToPlay.OfType<CardsDiscarded>().Single().Cards.Select(c => c.InstanceId));
            Assert.IsEmpty(screen.ChosenCards);
        }

        [Test]
        public void ToggleCard_IsIgnoredWithoutADiscardAndForCardsNotInHand()
        {
            var session = HotSeatSession.Start(2, 7UL, openHands: true);
            session.PlaybackFinished();

            session.ToggleCard(Hand(session)[0]);
            Assert.IsEmpty(session.Screen.ChosenCards);

            session = SessionWhereP0MustDiscardTwo();
            session.ToggleCard(9999);
            Assert.IsEmpty(session.Screen.ChosenCards);
        }

        [Test]
        public void ClickCard_DuringADiscard_ChoosesTheCard()
        {
            var session = SessionWhereP0MustDiscardTwo();
            var card = Hand(session)[0];

            session.ClickCard(card);

            CollectionAssert.AreEqual(new[] { card }, session.Screen.ChosenCards);
            Assert.IsNull(session.Screen.SelectedCard);
        }

        [Test]
        public void SelectCard_IsIgnoredDuringADiscard()
        {
            var session = SessionWhereP0MustDiscardTwo();

            session.SelectCard(Hand(session)[0]);

            Assert.IsNull(session.Screen.SelectedCard);
            Assert.IsEmpty(session.Screen.PlayOptions);
        }
    }
}
