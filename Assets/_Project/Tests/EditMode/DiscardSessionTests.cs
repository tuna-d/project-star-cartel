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
        private const int TurnTimer = 60;

        /// <summary>A two-player session in which P0's second turn ran out of time with 9 cards and must discard 2.</summary>
        private static HotSeatSession SessionWhereP0MustDiscardTwo()
        {
            // The Hand limit stops P0 ending the turn on nine cards with plays left: the Turn Timer ends it.
            var session = HotSeatSession.Start(2, 7UL, openHands: true, turnTimerSeconds: TurnTimer);
            for (var i = 0; i < 2; i++)
            {
                session.PlaybackFinished();
                session.EndTurn();
            }
            session.PlaybackFinished();
            session.TimePassed(TurnTimer);
            session.PlaybackFinished();
            Assert.AreEqual(DecisionPanel.Discard, session.Screen.Panel);
            return session;
        }

        private static int[] Hand(HotSeatSession session) => session.Screen.View.Hand.Select(c => c.InstanceId).ToArray();

        [Test]
        public void DiscardingOneCard_UsesTheSingularPrompt()
        {
            var session = HotSeatSession.Start(2, 7UL, openHands: true, turnTimerSeconds: TurnTimer);
            for (var i = 0; i < 2; i++)
            {
                session.PlaybackFinished();
                session.EndTurn();
            }
            session.PlaybackFinished();
            session.DropCard(Hand(session)[0], DropZone.Vault);
            session.PlaybackFinished();
            session.TimePassed(TurnTimer);
            session.PlaybackFinished();
            Assert.AreEqual(DecisionPanel.Discard, session.Screen.Panel);
            Assert.AreEqual("Choose 1 card to discard (0 of 1)", session.Screen.PanelText);
            Assert.AreEqual("Player 1: discard 1 card to end your turn.", session.Screen.Prompt);
        }

        [Test]
        public void UnmarkedHandCardsDuringADiscard_ListOnlyThePlayedPile()
        {
            var session = SessionWhereP0MustDiscardTwo();

            CollectionAssert.AreEquivalent(Hand(session), session.Screen.DropZones.Keys);
            foreach (var offers in session.Screen.DropZones.Values)
                Assert.AreEqual(DropZone.PlayedPile, offers.Single().Zone);

            var chosen = Hand(session)[0];
            session.ClickCard(chosen);
            Assert.IsFalse(session.Screen.DropZones.ContainsKey(chosen), "A marked card can be returned to the hand.");
            CollectionAssert.AreEquivalent(Hand(session).Except(new[] { chosen }), session.Screen.DropZones.Keys);
        }

        [Test]
        public void PlayedPileDrops_MixWithClicks_AndOnlyConfirmDiscardsTheCards()
        {
            var session = SessionWhereP0MustDiscardTwo();
            var before = Hand(session);
            var chosen = before.Take(2).ToArray();

            session.DropCard(chosen[0], DropZone.PlayedPile);
            CollectionAssert.AreEqual(new[] { chosen[0] }, session.Screen.ChosenCards);
            session.DropCard(chosen[0], DropZone.PlayedPile);
            CollectionAssert.AreEqual(new[] { chosen[0] }, session.Screen.ChosenCards, "Repeating the same drop keeps the card marked.");
            session.ClickCard(chosen[1]);
            Assert.IsTrue(session.Screen.CanConfirm);
            CollectionAssert.AreEqual(before, Hand(session), "Marked cards stay in the hand until confirmation.");
            Assert.IsEmpty(session.Screen.EventsToPlay);

            session.Confirm();

            CollectionAssert.AreEquivalent(chosen, session.Screen.EventsToPlay.OfType<CardsDiscarded>()
                .Single().Cards.Select(c => c.InstanceId));
        }

        [Test]
        public void AMarkedDiscardCard_IsUnmarkedOnlyByLandingBackInsideTheHand_EvenAtItsOriginalIndex()
        {
            var session = SessionWhereP0MustDiscardTwo();
            var before = Hand(session);
            var card = before[0];
            session.ClickCard(card);

            session.DropCard(card, null);
            session.DropCard(card, DropZone.Table);
            CollectionAssert.AreEqual(new[] { card }, session.Screen.ChosenCards, "A missed drop never unmarks a discard.");
            session.MoveHandCard(card, 0);

            Assert.IsEmpty(session.Screen.ChosenCards);
            CollectionAssert.AreEqual(before, Hand(session));
            Assert.AreEqual(DropZone.PlayedPile, session.Screen.DropZones[card].Single().Zone);
            session.MoveHandCard(before[1], before.Length - 1);
            Assert.AreEqual(before[1], session.Screen.Hand.Last().InstanceId);
            Assert.IsEmpty(session.Screen.ChosenCards, "An unmarked card landing in the hand only reorders it.");
        }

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
