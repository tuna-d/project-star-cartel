using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;

namespace StarCartel.Tests
{
    /// <summary>
    /// The <see cref="AutoPlayer"/> makes random legal moves through the <see cref="HotSeatSession"/>'s intents. Whole
    /// seeded games are played through it, the test standing in for the screen by reporting each playback finished. A
    /// failure names its seed: add it as a <see cref="SeededGame_PlaysToTheWinnerScreen"/> test case to replay it.
    /// </summary>
    /// <remarks>
    /// Now and then a game runs out of cards: every card sits on a Table or in a Vault, so nobody can draw or play again
    /// and no one can win. The rules have no ending for that yet; such a game ends here without a winner, and must stay rare.
    /// </remarks>
    public class AutoPlayerTests
    {
        private const int GameCount = 100;

        /// <summary>Guards against a stuck session; far more intents than any real game takes.</summary>
        private const int IntentCap = 50000;

        [Test]
        public void Step_OnTheHandoffScreen_ConfirmsIt()
        {
            var session = HotSeatSession.Start(3, 7UL);
            Assert.IsTrue(session.Screen.ShowsHandoffScreen);

            var acted = new AutoPlayer(new Pcg32(1UL)).Step(session);

            Assert.IsTrue(acted);
            Assert.IsFalse(session.Screen.ShowsHandoffScreen);
        }

        [Test]
        public void Step_WhileEventsPlay_DoesNothing()
        {
            var session = HotSeatSession.Start(3, 7UL, openHands: true);
            Assert.IsTrue(session.Screen.InputLocked);
            var before = session.Screen;

            var acted = new AutoPlayer(new Pcg32(1UL)).Step(session);

            Assert.IsFalse(acted);
            Assert.AreSame(before, session.Screen);
        }

        [Test]
        public void Step_OnTheWinnerScreen_DoesNothing()
        {
            var session = HotSeatSession.Start(2, 1UL, openHands: true);
            var outcome = PlayToTheEnd(session, new AutoPlayer(new Pcg32(1UL)));
            Assert.IsNull(outcome.Failure, outcome.Failure);
            Assert.IsNotNull(session.Screen.WinnerScreen);
            var winnerScreen = session.Screen;

            var acted = new AutoPlayer(new Pcg32(2UL)).Step(session);

            Assert.IsFalse(acted);
            Assert.AreSame(winnerScreen, session.Screen);
        }

        [Test]
        public void Step_OnTheirTurn_GoesThroughThePlayMenu()
        {
            // Selecting a card opens its menu rather than playing it at once, as a click would.
            var session = HotSeatSession.Start(3, 7UL, openHands: true);
            session.PlaybackFinished();
            var autoPlayer = new AutoPlayer(new Pcg32(3UL));

            var steps = 0;
            while (session.Screen.PlayOptions.Count == 0 && !session.Screen.InputLocked && steps++ < 100)
                autoPlayer.Step(session);

            Assert.IsNotEmpty(session.Screen.PlayOptions, "Auto-play never opened a play menu.");
            Assert.IsNotNull(session.Screen.SelectedCard);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ManySeededGames_PlayToTheWinnerScreen_AnsweringEveryKindOfDecision(bool openHands)
        {
            var failures = new List<string>();
            var exhausted = 0;
            var panels = new HashSet<DecisionPanel>();
            var handoffs = 0;
            var intents = 0L;
            for (var seed = 1UL; seed <= GameCount; seed++)
            {
                var outcome = Play(seed, openHands);
                if (outcome.Failure != null) failures.Add(outcome.Failure);
                if (outcome.Ending == GameEnding.DeckExhaustion) exhausted++;
                panels.UnionWith(outcome.Panels);
                handoffs += outcome.Handoffs;
                intents += outcome.Intents;
            }

            TestContext.WriteLine($"{GameCount} games: {failures.Count} failed, {exhausted} ended by Deck Exhaustion; " +
                $"{intents / GameCount} intents and {handoffs / GameCount} handoffs on average.");
            Assert.IsEmpty(failures, string.Join("\n", failures.Take(20)));
            Assert.LessOrEqual(exhausted, GameCount / 20, "Too many games ended by Deck Exhaustion to call it a soak of the whole game.");
            CollectionAssert.IsSupersetOf(panels,
                new[] { DecisionPanel.Discard, DecisionPanel.Payment, DecisionPanel.Shields, DecisionPanel.RoguePlanet },
                "Auto-play should meet every decision panel over this many games.");
            if (openHands) Assert.AreEqual(0, handoffs);
            else Assert.Greater(handoffs, 0);
        }

        [TestCase(1UL)]
        [TestCase(2UL)]
        [TestCase(3UL)]
        [TestCase(4UL)]
        public void SeededGame_PlaysToTheWinnerScreen(ulong seed)
        {
            var outcome = Play(seed, openHands: false);

            if (outcome.Failure != null) Assert.Fail(outcome.Failure);
        }

        [Test]
        public void EveryScenario_PlaysToTheWinnerScreen()
        {
            foreach (var scenario in Scenarios.All)
            {
                var outcome = PlayToTheEnd(HotSeatSession.Start(scenario), new AutoPlayer(new Pcg32(5UL)));
                if (outcome.Failure != null) Assert.Fail($"Scenario \"{scenario.Name}\": {outcome.Failure}");
            }
        }

        [Test]
        public void AGameThatRunsOutOfCards_PlaysToTheDeckExhaustionResult()
        {
            var game = TestGames.GameOfTwelveCards(
                Enumerable.Repeat(TestGames.Money1, 7).ToArray(), Enumerable.Repeat(TestGames.Money1, 5).ToArray());

            var outcome = PlayToTheEnd(HotSeatSession.Start(game), new AutoPlayer(new Pcg32(5UL)));

            if (outcome.Failure != null) Assert.Fail(outcome.Failure);
            Assert.AreEqual(GameEnding.DeckExhaustion, outcome.Ending);
        }

        /// <summary>The game of <paramref name="seed"/>, with as many players as the <see cref="Simulation"/> gives it.</summary>
        private static Outcome Play(ulong seed, bool openHands)
        {
            var playerCount = Simulation.PlayerCountFor(seed);
            var session = HotSeatSession.Start(playerCount, seed, openHands: openHands);
            var outcome = PlayToTheEnd(session, new AutoPlayer(new Pcg32(seed, 2000UL)));
            return outcome.Failure == null ? outcome
                : new Outcome($"Seed {seed} ({playerCount} players{(openHands ? ", open hands" : "")}): {outcome.Failure}",
                    null, outcome.Panels, outcome.Handoffs, outcome.Intents);
        }

        /// <summary>
        /// Auto-plays <paramref name="session"/> until the winner screen shows, by three Complete Systems or by Deck Exhaustion, reporting
        /// each playback finished (sped up now and then) as the screen would. Every intent auto-play makes must be taken,
        /// which changes the screen, and none may be refused by GameCore.
        /// </summary>
        private static Outcome PlayToTheEnd(HotSeatSession session, AutoPlayer autoPlayer)
        {
            var panels = new HashSet<DecisionPanel>();
            var handoffs = 0;
            var intents = 0;
            Outcome Failed(string what) =>
                new Outcome($"intent {intents}, prompt \"{session.Screen.Prompt}\": {what}", null, panels, handoffs, intents);

            try
            {
                while (session.Screen.WinnerScreen == null)
                {
                    if (++intents > IntentCap) return Failed($"no winner after {IntentCap} intents; the session may be stuck.");

                    var before = session.Screen;
                    if (before.InputLocked)
                    {
                        session.SetSpeedUpHeld(intents % 3 == 0);
                        session.PlaybackFinished();
                        // The screen holds for a summary the player closes once they have read it.
                        session.CloseActionSummary();
                        continue;
                    }

                    panels.Add(before.Panel);
                    if (before.ShowsHandoffScreen) handoffs++;
                    if (!autoPlayer.Step(session)) return Failed("auto-play found nothing to do.");
                    if (ReferenceEquals(before, session.Screen)) return Failed("the session ignored auto-play's intent.");
                    if (session.Screen.Rejection != null) return Failed($"GameCore refused auto-play's move: {session.Screen.Rejection}");
                }
                return new Outcome(null, session.Screen.WinnerScreen.Ending, panels, handoffs, intents);
            }
            catch (System.Exception e)
            {
                return Failed(e.ToString());
            }
        }

        private sealed class Outcome
        {
            /// <summary>What went wrong, or null once the winner screen showed.</summary>
            public string Failure { get; }

            /// <summary>How the game ended, or null when it failed.</summary>
            public GameEnding? Ending { get; }

            /// <summary>The decision panels shown while auto-play made its moves.</summary>
            public IReadOnlyCollection<DecisionPanel> Panels { get; }

            /// <summary>How many times auto-play confirmed the Handoff Screen.</summary>
            public int Handoffs { get; }

            public int Intents { get; }

            public Outcome(string failure, GameEnding? ending, IReadOnlyCollection<DecisionPanel> panels, int handoffs, int intents)
            {
                Failure = failure;
                Ending = ending;
                Panels = panels;
                Handoffs = handoffs;
                Intents = intents;
            }
        }
    }
}
