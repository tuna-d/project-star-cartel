using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    /// <summary>
    /// Auto end turn through the <see cref="HotSeatSession"/>: the Human Player's turn ends on its own once ending it is
    /// the only legal move left, after any discard.
    /// </summary>
    public class AutoEndTurnSessionTests
    {
        /// <summary>Plays the card <paramref name="cardId"/> from the viewer's hand into their Vault, as the player would.</summary>
        private static void PutInVault(HotSeatSession session, int cardId)
        {
            session.SelectCard(cardId);
            session.ChoosePlay(session.Screen.PlayOptions.ToList().FindIndex(o => o.Kind == PlayKind.Vault));
            session.PlaybackFinished();
        }

        /// <summary>A game of filler Money in which P0, on their first turn, has used two of their plays.</summary>
        private static Game GameWhereP0HasOnePlayLeft()
        {
            var game = GameWhereP0Holds();
            foreach (var card in game.ViewFor(P0).Hand.Take(2).ToArray())
                GameAssert.Accepted(game, new PlayToVault(P0, card.InstanceId));
            return game;
        }

        /// <summary>
        /// A game with a twelve-card deck, so the draw pile is empty from P0's first turn on, in which P0 is on their
        /// third turn holding a single card with no play used.
        /// </summary>
        private static Game GameWhereP0HoldsTheirLastCard()
        {
            var game = GameWhereP0Holds(12);
            for (var turn = 0; turn < 2; turn++)
            {
                foreach (var card in game.ViewFor(P0).Hand.Take(3).ToArray())
                    GameAssert.Accepted(game, new PlayToVault(P0, card.InstanceId));
                GameAssert.Accepted(game, new EndTurn(P0));
                GameAssert.Accepted(game, new EndTurn(P1));
            }
            Assert.AreEqual(1, game.ViewFor(P0).Hand.Count);
            return game;
        }

        [Test]
        public void WithNoPlaysLeft_TheTurnEnds_WithoutPressingEndTurn()
        {
            var game = GameWhereP0HasOnePlayLeft();
            var session = HotSeatSession.Start(game, openHands: true);
            session.AutoEndTurn = true;

            PutInVault(session, session.Screen.View.Hand[0].InstanceId);

            Assert.AreEqual(P1, game.ActivePlayer);
            Assert.IsTrue(session.Screen.EventsToPlay.OfType<TurnEnded>().Any(e => e.Player == P0),
                "How the turn ended plays like any other events.");
        }

        [Test]
        public void TheTurnEnds_OnlyOnceTheLastPlayHasPlayed()
        {
            var game = GameWhereP0HasOnePlayLeft();
            var session = HotSeatSession.Start(game, openHands: true);
            session.AutoEndTurn = true;

            session.SelectCard(session.Screen.View.Hand[0].InstanceId);
            session.ChoosePlay(0);

            Assert.AreEqual(P0, game.ActivePlayer);
            Assert.IsNotEmpty(session.Screen.EventsToPlay);
            session.PlaybackFinished();
            Assert.AreEqual(P1, game.ActivePlayer);
        }

        [Test]
        public void WithPlaysLeft_ButNothingToPlay_TheTurnEnds()
        {
            var game = GameWhereP0HoldsTheirLastCard();
            var session = HotSeatSession.Start(game, openHands: true);
            session.AutoEndTurn = true;

            PutInVault(session, session.Screen.View.Hand[0].InstanceId);

            Assert.AreEqual(P1, game.ActivePlayer);
        }

        [Test]
        public void WithMoreThanSevenCards_TheDiscardComesFirst_AndTheTurnEndsAfterIt()
        {
            // P0's second turn: nine cards, one a Warp Jump drawing more, so after three plays more than seven are left.
            var game = GameWhereP0Holds(WarpJump);
            GameAssert.Accepted(game, new EndTurn(P0));
            GameAssert.Accepted(game, new EndTurn(P1));
            GameAssert.Accepted(game, new PlayAction(P0, InHand(game, P0, WarpJump).InstanceId));
            GameAssert.Accepted(game, new PlayToVault(P0, game.ViewFor(P0).Hand[0].InstanceId));
            var session = HotSeatSession.Start(game, openHands: true);
            session.AutoEndTurn = true;

            PutInVault(session, session.Screen.View.Hand[0].InstanceId);
            session.PlaybackFinished();

            Assert.AreEqual(P0, game.ActivePlayer);
            Assert.AreEqual(DecisionPanel.Discard, session.Screen.Panel);
            var excess = session.Screen.View.Hand.Count - CoreInfo.MaxHandSizeAtTurnEnd;
            Assert.Greater(excess, 0);
            Assert.AreEqual($"Choose {excess} {(excess == 1 ? "card" : "cards")} to discard (0 of {excess})", session.Screen.PanelText);
            foreach (var card in session.Screen.View.Hand.Take(excess).ToArray()) session.ToggleCard(card.InstanceId);
            session.Confirm();
            Assert.AreEqual(P1, game.ActivePlayer);
        }

        [Test]
        public void WithAutoEndTurnOff_TheTurnWaitsForEndTurn()
        {
            var game = GameWhereP0HasOnePlayLeft();
            var session = HotSeatSession.Start(game, openHands: true);
            session.AutoEndTurn = false;

            PutInVault(session, session.Screen.View.Hand[0].InstanceId);

            Assert.AreEqual(P0, game.ActivePlayer);
            Assert.IsTrue(session.Screen.CanEndTurn);
            session.EndTurn();
            Assert.AreEqual(P1, game.ActivePlayer);
        }

        [Test]
        public void AutoEndTurn_IsOffUnlessTurnedOn()
        {
            Assert.IsFalse(HotSeatSession.Start(2, 7UL).AutoEndTurn);
        }

        [Test]
        public void TurningAutoEndTurnOn_WhenEndingTheTurnIsAllThatIsLeft_EndsIt()
        {
            var game = GameWhereP0HasOnePlayLeft();
            GameAssert.Accepted(game, new PlayToVault(P0, game.ViewFor(P0).Hand[0].InstanceId));
            var session = HotSeatSession.Start(game, openHands: true);
            Assert.AreEqual(P0, game.ActivePlayer);

            session.AutoEndTurn = true;

            Assert.AreEqual(P1, game.ActivePlayer);
        }

        [Test]
        public void TheTurnWaits_WhileTheHumanPlayerStillHasAMove()
        {
            var game = GameWhereP0Holds();
            var session = HotSeatSession.Start(game, openHands: true);
            session.AutoEndTurn = true;

            PutInVault(session, session.Screen.View.Hand[0].InstanceId);

            Assert.AreEqual(P0, game.ActivePlayer);
            Assert.IsTrue(session.Screen.CanEndTurn);
        }

        [Test]
        public void AnAIPlayersTurn_IsLeftToTheAIPlayer()
        {
            var game = GameWhereP0HasOnePlayLeft();
            var session = HotSeatSession.Start(game, seats: new[] { SeatKind.HumanPlayer, SeatKind.AIPlayer });
            session.AutoEndTurn = true;

            PutInVault(session, session.Screen.View.Hand[0].InstanceId);

            Assert.AreEqual(P1, game.ActivePlayer);
            Assert.AreEqual(P1, session.Screen.WaitingOnAI);
            session.PlaybackFinished();
            Assert.IsTrue(session.Screen.AIStepDue, "The AI Player's turn waits for the AI step as before.");
        }
    }
}
