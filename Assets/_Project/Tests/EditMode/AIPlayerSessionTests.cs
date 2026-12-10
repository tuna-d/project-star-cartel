using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using StarCartel.AI;
using StarCartel.GameCore;
using StarCartel.Interaction;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    /// <summary>
    /// AI Players in the <see cref="HotSeatSession"/>: input is locked while a decision waits on one, the "step AI" intent
    /// has it decide and plays the events, and the Handoff Screen only appears between Human Players.
    /// </summary>
    public class AIPlayerSessionTests
    {
        private const SeatKind Human = SeatKind.HumanPlayer;
        private const SeatKind AI = SeatKind.AIPlayer;

        private static readonly string[] Names = { "Ada", "Vex", "Nyra" };

        /// <summary>Guards against a stuck session; far more intents than any real game takes.</summary>
        private const int IntentCap = 50000;

        /// <summary>A two-player session of a Human Player against an AI Player, on the Human Player's first turn.</summary>
        private static HotSeatSession HumanAgainstAI()
        {
            var session = HotSeatSession.Start(2, 7UL, Names.Take(2).ToArray(), seats: new[] { Human, AI });
            session.PlaybackFinished();
            return session;
        }

        [Test]
        public void WithOneHumanPlayer_TheGameOpensOnTheirViewWithoutTheHandoffScreen()
        {
            var session = HotSeatSession.Start(2, 7UL, seats: new[] { Human, AI });

            Assert.IsFalse(session.Screen.ShowsHandoffScreen);
            Assert.AreEqual(P0, session.Screen.View.Viewer);
            Assert.IsNull(session.Screen.WaitingOnAI);
            Assert.IsFalse(session.Screen.AIStepDue);
        }

        [Test]
        public void WhileADecisionWaitsOnAnAIPlayer_InputIsLocked_AndTheScreenNamesThemAndSaysAStepIsDue()
        {
            var session = HumanAgainstAI();

            session.EndTurn();
            session.PlaybackFinished();

            var screen = session.Screen;
            Assert.IsFalse(screen.ShowsHandoffScreen);
            Assert.AreEqual(P1, screen.WaitingOnAI);
            Assert.IsTrue(screen.AIStepDue);
            Assert.IsTrue(screen.InputLocked);
            Assert.IsEmpty(screen.EventsToPlay);
            Assert.IsEmpty(screen.SelectableCards);
            Assert.IsFalse(screen.CanEndTurn);
            Assert.AreEqual(DecisionPanel.None, screen.Panel);
            Assert.IsEmpty(screen.Prompt);
            Assert.IsNull(screen.WinnerScreen);
        }

        [Test]
        public void WhileTheAIPlayersEventsPlay_NoStepIsDueYet()
        {
            var session = HumanAgainstAI();

            session.EndTurn();

            Assert.AreEqual(P1, session.Screen.WaitingOnAI);
            Assert.IsFalse(session.Screen.AIStepDue);
            Assert.IsNotEmpty(session.Screen.EventsToPlay);
        }

        [Test]
        public void IntentsOfThePlayerAtTheScreen_AreIgnoredWhileAnAIPlayerDecides()
        {
            var session = HumanAgainstAI();
            session.EndTurn();
            session.PlaybackFinished();
            var before = session.Screen;

            session.EndTurn();
            session.ClickCard(before.View.Hand[0].InstanceId);
            session.InspectPlayedPile();
            session.Confirm();

            Assert.AreSame(before, session.Screen);
        }

        [Test]
        public void StepAI_SubmitsTheAIPlayersCommand_AndPlaysItsEventsLikeAnyOther()
        {
            var session = HumanAgainstAI();
            session.EndTurn();
            session.PlaybackFinished();
            var playsLeft = session.Screen.View.PlaysLeft;
            var handSize = session.Screen.View.OpponentHandSizes[P1];
            var playedPile = session.Screen.View.PlayedPile.Count;

            session.StepAI();

            var screen = session.Screen;
            Assert.IsNull(screen.Rejection);
            Assert.IsNotEmpty(screen.EventsToPlay, "The AI Player's command should have had effects to play.");
            Assert.IsFalse(screen.AIStepDue, "No step is due while its events play.");
            Assert.AreEqual(P0, screen.View.Viewer);
            var view = screen.View;
            Assert.IsTrue(view.ActivePlayer == P0 || view.PlaysLeft < playsLeft || view.OpponentHandSizes[P1] != handSize
                || view.PlayedPile.Count != playedPile, "The AI Player's move should show in the view.");
        }

        [Test]
        public void StepAI_WhenNoStepIsDue_IsIgnored()
        {
            var session = HumanAgainstAI();
            var before = session.Screen;

            session.StepAI();

            Assert.AreSame(before, session.Screen);

            session.EndTurn();
            var playing = session.Screen;
            session.StepAI();
            Assert.AreSame(playing, session.Screen, "No step is due while events play.");
        }

        [Test]
        public void DuringAITurns_TheViewStaysTheHumanPlayers_AndTheAIPlayersDrawnCardsStayHidden()
        {
            var session = HumanAgainstAI();
            session.EndTurn();

            var events = new List<GameEvent>(session.Screen.EventsToPlay);
            session.PlaybackFinished();
            while (session.Screen.WaitingOnAI == P1)
            {
                Assert.AreEqual(P0, session.Screen.Viewer);
                Assert.AreEqual(P0, session.Screen.View.Viewer);
                Assert.IsFalse(session.Screen.ShowsHandoffScreen);
                session.StepAI();
                events.AddRange(session.Screen.EventsToPlay);
                session.PlaybackFinished();
            }

            var aiDraws = events.OfType<CardsDrawn>().Where(e => e.Player == P1).ToList();
            Assert.IsNotEmpty(aiDraws);
            Assert.IsTrue(aiDraws.All(e => e.Cards == null), "The AI Player's drawn cards must stay hidden from the Human Player.");
            Assert.IsTrue(events.OfType<CardsDrawn>().Where(e => e.Player == P0).All(e => e.Cards != null));
            Assert.AreEqual(P0, session.Screen.View.ActivePlayer);
            Assert.IsFalse(session.Screen.ShowsHandoffScreen, "With one Human Player the Handoff Screen never shows.");
        }

        [Test]
        public void AnAIPlayer_AnswersAShieldDecisionAndAPayment_DuringTheHumanPlayersTurn()
        {
            // P1 banks three cards on their first turn, so they have something to pay the Bounty with on P0's second.
            var game = GameWhereP0Holds(Bounty);
            GameAssert.Accepted(game, new EndTurn(P0));
            foreach (var card in game.ViewFor(P1).Hand.Take(3).ToList()) GameAssert.Accepted(game, new PlayToVault(P1, card.InstanceId));
            GameAssert.Accepted(game, new EndTurn(P1));
            GameAssert.Accepted(game, new PlayAction(P0, InHand(game, P0, Bounty).InstanceId, P1));
            var session = HotSeatSession.Start(game, Names.Take(2).ToArray(), seats: new[] { Human, AI });
            Assert.IsInstanceOf<ShieldDecision>(session.Screen.View.PendingDecision);
            Assert.AreEqual(P1, session.Screen.WaitingOnAI);
            Assert.IsTrue(session.Screen.AIStepDue);
            var vault = session.Screen.View.Vaults[P0].Count;

            var steps = 0;
            while (session.Screen.WaitingOnAI == P1 && steps++ < 10)
            {
                session.StepAI();
                Assert.IsNull(session.Screen.Rejection);
                session.PlaybackFinished();
            }

            var view = session.Screen.View;
            Assert.IsNull(view.PendingDecision, "The AI Player should have answered the Bounty and paid it.");
            Assert.AreEqual(P0, view.ActivePlayer);
            Assert.Greater(view.Vaults[P0].Count, vault, "P0 should have been paid.");
            // P0 holds nine cards on their second turn and played the Bounty: eight are over the Hand limit with plays left.
            Assert.IsFalse(session.Screen.CanEndTurn, "The Hand limit leaves End Turn out.");
            Assert.IsTrue(session.Screen.EndTurnBlocked, "The turn goes on, with the End Turn button warning.");
            Assert.AreEqual(1, session.Screen.CardsToPlayFirst);
        }

        [TestCase(Difficulty.Easy, true)]
        [TestCase(Difficulty.Normal, false)]
        public void AnAIPlayer_DecidesAtItsDifficulty_EasyRaisingShieldsAtTheFirstChance(Difficulty difficulty, bool raises)
        {
            // A small Galactic Gala P1 could pay: Normal keeps its Raise Shields, Easy spends it.
            var game = GameWhere(new[] { GalacticGala }, new[] { Money5, Money3, RaiseShields });
            GameAssert.Accepted(game, new EndTurn(P0));
            GameAssert.Accepted(game, new PlayToVault(P1, InHand(game, P1, Money5).InstanceId));
            GameAssert.Accepted(game, new PlayToVault(P1, InHand(game, P1, Money3).InstanceId));
            GameAssert.Accepted(game, new EndTurn(P1));
            GameAssert.Accepted(game, new PlayAction(P0, InHand(game, P0, GalacticGala).InstanceId));
            var session = HotSeatSession.Start(game, Names.Take(2).ToArray(), seats: new[] { Human, AI },
                difficulties: new[] { Difficulty.Normal, difficulty });

            session.StepAI();

            Assert.AreEqual(raises, session.Screen.EventsToPlay.OfType<ShieldsRaised>().Any());
        }

        [Test]
        public void TheScreen_ShowsEachAIPlayersDifficulty_AndNoneForAHumanPlayer()
        {
            var session = HotSeatSession.Start(3, 7UL, Names, seats: new[] { Human, AI, AI },
                difficulties: new[] { Difficulty.Easy, Difficulty.Easy, Difficulty.Normal });

            CollectionAssert.AreEqual(new Difficulty?[] { null, Difficulty.Easy, Difficulty.Normal }, session.Screen.Difficulties);
            Assert.AreEqual(Difficulty.Easy, session.Screen.DifficultyOf(P1));
            Assert.IsNull(session.Screen.DifficultyOf(P0));
        }

        [Test]
        public void ByDefault_AIPlayersPlayNormal()
        {
            var session = HotSeatSession.Start(2, 7UL, seats: new[] { Human, AI });

            Assert.AreEqual(Difficulty.Normal, session.Screen.DifficultyOf(P1));
        }

        [Test]
        public void ASeededGameOfEasyAgainstNormalAIPlayers_Finishes()
        {
            var outcome = PlayToTheEnd(HotSeatSession.Start(4, 9UL, seats: new[] { AI, AI, AI, AI },
                difficulties: new[] { Difficulty.Easy, Difficulty.Normal, Difficulty.Easy, Difficulty.Normal }), 9UL);

            Assert.IsNull(outcome.Failure, outcome.Failure);
        }

        [Test]
        public void ASeededGameOfAHardAgainstANormalAIPlayer_Finishes()
        {
            var outcome = PlayToTheEnd(HotSeatSession.Start(2, 9UL, seats: new[] { AI, AI },
                difficulties: new[] { Difficulty.Hard, Difficulty.Normal }), 9UL);

            Assert.IsNull(outcome.Failure, outcome.Failure);
        }

        [Test]
        public void TheHandoffScreen_StillShowsBetweenTwoHumanPlayers_AcrossAnAITurn()
        {
            // With this seed the AI Player plays no action on P2, so P2 takes the screen when their turn starts.
            var session = HotSeatSession.Start(3, 1UL, Names, seats: new[] { Human, AI, Human });
            Assert.IsTrue(session.Screen.ShowsHandoffScreen, "With several Human Players the first one is asked to take the screen.");
            Assert.AreEqual(P0, session.Screen.Viewer);
            session.ConfirmHandoff();
            session.PlaybackFinished();

            session.EndTurn();
            Assert.IsFalse(session.Screen.ShowsHandoffScreen, "No handoff to an AI Player.");
            session.PlaybackFinished();
            while (session.Screen.WaitingOnAI == P1)
            {
                Assert.AreEqual(P0, session.Screen.View.Viewer);
                session.StepAI();
                session.PlaybackFinished();
            }

            var screen = session.Screen;
            Assert.IsTrue(screen.ShowsHandoffScreen);
            Assert.AreEqual(P2, screen.Viewer);
            Assert.AreEqual("Pass the screen to Nyra.", screen.Prompt);

            session.ConfirmHandoff();

            var events = session.Screen.EventsToPlay;
            Assert.AreEqual(P2, session.Screen.View.Viewer);
            Assert.IsTrue(events.OfType<TurnStarted>().Any(e => e.Player == P1), "The Human Player catches up on the AI Player's turn.");
            Assert.IsTrue(events.OfType<CardsDrawn>().Where(e => e.Player == P1).All(e => e.Cards == null));
            Assert.AreEqual(P2, session.Screen.View.ActivePlayer);
            Assert.IsNotNull(events.OfType<CardsDrawn>().Single(e => e.Player == P2).Cards);
        }

        [Test]
        public void WithSeveralHumanPlayers_AnAIPlayerToMoveFirst_WaitsForTheFirstHumanPlayerToTakeTheScreen()
        {
            var session = HotSeatSession.Start(3, 7UL, Names, seats: new[] { AI, Human, Human });

            Assert.IsTrue(session.Screen.ShowsHandoffScreen);
            Assert.AreEqual(P1, session.Screen.Viewer);
            Assert.IsFalse(session.Screen.AIStepDue);

            session.ConfirmHandoff();
            session.PlaybackFinished();

            Assert.AreEqual(P1, session.Screen.View.Viewer);
            Assert.AreEqual(P0, session.Screen.WaitingOnAI);
            Assert.IsTrue(session.Screen.AIStepDue);
        }

        [TestCase(2, 1UL)]
        [TestCase(3, 2UL)]
        [TestCase(5, 3UL)]
        public void SeededGamesOfOneHumanPlayerAgainstAIPlayers_FinishWithoutAHandoffScreen(int playerCount, ulong seed)
        {
            var seats = new[] { Human }.Concat(Enumerable.Repeat(AI, playerCount - 1)).ToArray();
            var outcome = PlayToTheEnd(HotSeatSession.Start(playerCount, seed, seats: seats), seed);

            Assert.IsNull(outcome.Failure, outcome.Failure);
            Assert.AreEqual(0, outcome.Handoffs);
        }

        [Test]
        public void SeededMixedGames_Finish_AndAIPlayersAnswerEveryKindOfDecisionOnAHumanPlayersTurn()
        {
            var answered = new HashSet<System.Type>();
            for (var seed = 1UL; seed <= 30; seed++)
            {
                var playerCount = Simulation.PlayerCountFor(seed);
                var seats = Enumerable.Range(0, playerCount).Select(i => i % 2 == 0 ? Human : AI).ToArray();
                var outcome = PlayToTheEnd(HotSeatSession.Start(playerCount, seed, seats: seats), seed);

                Assert.IsNull(outcome.Failure, $"Seed {seed}: {outcome.Failure}");
                answered.UnionWith(outcome.AnsweredOnHumanTurns);
                if (playerCount > 2) Assert.Greater(outcome.Handoffs, 0, $"Seed {seed}: the Human Players should pass the screen.");
            }

            CollectionAssert.IsSupersetOf(answered, new[] { typeof(ShieldDecision), typeof(PaymentDecision) });
        }

        [Test]
        public void ASeededGameOfAIPlayersOnly_Finishes()
        {
            var outcome = PlayToTheEnd(HotSeatSession.Start(4, 5UL, seats: new[] { AI, AI, AI, AI }), 5UL);

            Assert.IsNull(outcome.Failure, outcome.Failure);
        }

        [Test]
        public void TheSameSeed_PlaysTheSameAIMoves()
        {
            string Moves()
            {
                var session = HumanAgainstAI();
                session.EndTurn();
                var events = new List<GameEvent>();
                session.PlaybackFinished();
                while (session.Screen.WaitingOnAI == P1)
                {
                    session.StepAI();
                    events.AddRange(session.Screen.EventsToPlay);
                    session.PlaybackFinished();
                }
                return string.Join(",", events.Select(e => e.GetType().Name));
            }

            Assert.AreEqual(Moves(), Moves());
        }

        /// <summary>
        /// Plays <paramref name="session"/> to the winner screen: the AI Players through "step AI", the Human Players by
        /// auto-play, the test reporting each playback finished as the screen would.
        /// </summary>
        private static Outcome PlayToTheEnd(HotSeatSession session, ulong seed)
        {
            var autoPlayer = new AutoPlayer(new Pcg32(seed, 2000UL));
            var answered = new HashSet<System.Type>();
            var handoffs = 0;
            var intents = 0;
            Outcome Failed(string what) => new Outcome($"intent {intents}, prompt \"{session.Screen.Prompt}\": {what}", answered, handoffs);

            while (session.Screen.WinnerScreen == null)
            {
                if (++intents > IntentCap) return Failed("no winner; the session may be stuck.");
                var before = session.Screen;
                if (before.AIStepDue)
                {
                    var decision = before.View.PendingDecision;
                    if (decision != null && decision.Player != before.View.ActivePlayer && before.View.ActivePlayer == before.Viewer)
                        answered.Add(decision.GetType());
                    session.StepAI();
                }
                else if (before.InputLocked)
                {
                    session.PlaybackFinished();
                    session.CloseActionSummary();
                }
                else
                {
                    if (before.ShowsHandoffScreen) handoffs++;
                    if (!autoPlayer.Step(session)) return Failed("auto-play found nothing to do.");
                }
                if (ReferenceEquals(before, session.Screen)) return Failed("the session ignored the intent.");
                if (session.Screen.Rejection != null) return Failed($"GameCore refused a move: {session.Screen.Rejection}");
            }
            return new Outcome(null, answered, handoffs);
        }

        private sealed class Outcome
        {
            public string Failure { get; }

            /// <summary>The kinds of decision an AI Player answered on a Human Player's turn.</summary>
            public IReadOnlyCollection<System.Type> AnsweredOnHumanTurns { get; }

            public int Handoffs { get; }

            public Outcome(string failure, IReadOnlyCollection<System.Type> answered, int handoffs)
            {
                Failure = failure;
                AnsweredOnHumanTurns = answered;
                Handoffs = handoffs;
            }
        }
    }
}
