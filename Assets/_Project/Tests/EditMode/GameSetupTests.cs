using System;
using System.Linq;
using NUnit.Framework;
using StarCartel.AI;
using StarCartel.GameCore;
using StarCartel.Interaction;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    /// <summary>Setting up a game from the main menu, and playing it again from the winner screen.</summary>
    public class GameSetupTests
    {
        private static readonly SeatKind[] FiveHumans = Enumerable.Repeat(SeatKind.HumanPlayer, CoreInfo.MaxPlayers).ToArray();

        [Test]
        public void AIDifficulties_AreTheDifficultiesOfTheAIPlayersSeatsOnly()
        {
            var setup = new GameSetup(4, seats: new[] { SeatKind.HumanPlayer, SeatKind.AIPlayer, SeatKind.AIPlayer, SeatKind.HumanPlayer },
                difficulties: new[] { Difficulty.Hard, Difficulty.Easy, Difficulty.Normal, Difficulty.Hard });

            CollectionAssert.AreEqual(new[] { Difficulty.Easy, Difficulty.Normal }, setup.AIDifficulties);
        }

        [Test]
        public void AIDifficulties_AreEmptyInAGameOfHumanPlayersOnly()
        {
            Assert.IsEmpty(new GameSetup(2, seats: new[] { SeatKind.HumanPlayer, SeatKind.HumanPlayer }).AIDifficulties);
        }

        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        public void PlayingAgain_RotatesTheStartingPlayerAndWrapsAround(int playerCount)
        {
            var setup = new GameSetup(playerCount, seed: 42UL, openHands: true, turnTimer: 90);
            for (var seat = 0; seat < playerCount; seat++)
            {
                Assert.AreEqual(new PlayerId(seat), setup.Start(7UL).Screen.View.ActivePlayer);
                var again = setup.ForNextGame();
                CollectionAssert.AreEqual(setup.Seats, again.Seats);
                CollectionAssert.AreEqual(setup.PlayerNames, again.PlayerNames);
                CollectionAssert.AreEqual(setup.Difficulties, again.Difficulties);
                Assert.AreEqual(42UL, again.Seed);
                Assert.IsTrue(again.OpenHands);
                Assert.AreEqual(90, again.TurnTimer);
                setup = again;
            }
            Assert.AreEqual(P0, setup.Start(7UL).Screen.View.ActivePlayer);
            Assert.AreEqual(P0, new GameSetup(playerCount, openHands: true).Start(7UL).Screen.View.ActivePlayer);
        }

        [Test]
        public void PlayingAgain_AHumanPlayerInALaterSeatGetsTheHandoffScreen()
        {
            var setup = new GameSetup(3, new[] { "Ada", "Grace", "Linus" }, seats: FiveHumans).ForNextGame();
            var session = setup.Start(7UL);

            Assert.IsTrue(session.Screen.ShowsHandoffScreen);
            Assert.AreEqual("Pass the screen to Grace.", session.Screen.Prompt);
            session.ConfirmHandoff();
            Assert.AreEqual(new PlayerId(1), session.Screen.View.ActivePlayer);
            Assert.AreEqual(7, session.Screen.View.Hand.Count);
        }

        [Test]
        public void PlayingAgain_WithOneHumanPlayerLetsTheNextAIPlayerStart()
        {
            var session = new GameSetup(3).ForNextGame().Start(7UL);
            session.PlaybackFinished();

            Assert.IsFalse(session.Screen.ShowsHandoffScreen);
            Assert.AreEqual(new PlayerId(1), session.Screen.WaitingOnAI);
        }

        [Test]
        public void ByDefault_TwoPlayers_TheFirstAHumanPlayerAndTheSecondAnAIPlayer()
        {
            var setup = new GameSetup();

            Assert.AreEqual(2, setup.PlayerCount);
            CollectionAssert.AreEqual(new[] { SeatKind.HumanPlayer, SeatKind.AIPlayer }, setup.Seats);
            CollectionAssert.AreEqual(new[] { "Player 1", "Vex" }, setup.PlayerNames);
        }

        [Test]
        public void ByDefault_EverySeatAfterTheFirstIsAnAIPlayer_WithThemedNamesInOrder()
        {
            var setup = new GameSetup(5);

            CollectionAssert.AreEqual(new[] { SeatKind.HumanPlayer, SeatKind.AIPlayer, SeatKind.AIPlayer, SeatKind.AIPlayer, SeatKind.AIPlayer },
                setup.Seats);
            CollectionAssert.AreEqual(new[] { "Player 1", "Vex", "Nyra", "Korr", "Zael" }, setup.PlayerNames);
        }

        [Test]
        public void DefaultNames_ArePlayer1ToPlayerNForHumanPlayers_AndThemedForAIPlayers()
        {
            var seats = new[] { SeatKind.AIPlayer, SeatKind.HumanPlayer, SeatKind.AIPlayer, SeatKind.HumanPlayer };

            CollectionAssert.AreEqual(new[] { "Vex", "Player 2", "Nyra", "Player 4" }, new GameSetup(4, seats: seats).PlayerNames);
            CollectionAssert.AreEqual(new[] { "Vex", "Player 2", "Nyra", "Player 4", "Korr" }, GameSetup.DefaultNames(seats.Append(SeatKind.AIPlayer).ToArray()));
        }

        [Test]
        public void AIPlayersNames_CanBeChanged()
        {
            var setup = new GameSetup(2, new[] { "Ada", "Grace" });

            CollectionAssert.AreEqual(new[] { "Ada", "Grace" }, setup.PlayerNames);
            Assert.AreEqual(SeatKind.AIPlayer, setup.Seats[1]);
        }

        [Test]
        public void SeatsBeyondThePlayerCount_AreIgnored_AndMissingOnesAreDefaults()
        {
            // The menu keeps a seat kind per seat, whatever the player count.
            CollectionAssert.AreEqual(new[] { SeatKind.HumanPlayer, SeatKind.HumanPlayer }, new GameSetup(2, seats: FiveHumans).Seats);
            CollectionAssert.AreEqual(new[] { SeatKind.HumanPlayer, SeatKind.AIPlayer, SeatKind.AIPlayer },
                new GameSetup(3, seats: new[] { SeatKind.HumanPlayer }).Seats);
        }

        [Test]
        public void BlankNames_FallBackToTheDefault_AndNamesAreTrimmed()
        {
            var setup = new GameSetup(3, new[] { "  Ada ", "", null }, seats: FiveHumans);

            CollectionAssert.AreEqual(new[] { "Ada", "Player 2", "Player 3" }, setup.PlayerNames);
        }

        [Test]
        public void NamesBeyondThePlayerCount_AreIgnored_AndMissingOnesAreDefaults()
        {
            // The menu keeps a name field per seat, whatever the player count.
            Assert.AreEqual(new[] { "Ada", "Grace" }, new GameSetup(2, new[] { "Ada", "Grace", "Linus", "Ken", "Barbara" }).PlayerNames);
            Assert.AreEqual(new[] { "Ada", "Player 2", "Player 3" }, new GameSetup(3, new[] { "Ada" }, seats: FiveHumans).PlayerNames);
        }

        [TestCase(1)]
        [TestCase(6)]
        public void APlayerCountOutside2To5_IsRefused(int playerCount)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new GameSetup(playerCount));
        }

        [Test]
        public void Start_BeginsAGameOfHumanPlayersWithTheirNames_OnTheHandoffScreen()
        {
            var session = new GameSetup(3, new[] { "Ada", "Grace", "Linus" }, seats: FiveHumans).Start(7UL);

            var screen = session.Screen;
            Assert.IsTrue(screen.ShowsHandoffScreen);
            CollectionAssert.AreEqual(new[] { "Ada", "Grace", "Linus" }, screen.PlayerNames);
            Assert.AreEqual("Pass the screen to Ada.", screen.Prompt);
        }

        [Test]
        public void Start_WithOneHumanPlayer_BeginsWithoutTheHandoffScreen_AndAIPlayersTakeTheirSeats()
        {
            var session = new GameSetup(3).Start(7UL);
            session.PlaybackFinished();
            session.EndTurn();
            session.PlaybackFinished();

            Assert.IsFalse(session.Screen.ShowsHandoffScreen);
            Assert.AreEqual(new PlayerId(1), session.Screen.WaitingOnAI);
        }

        [Test]
        public void WithOpenHands_TheGameStartsWithoutTheHandoffScreen()
        {
            var session = new GameSetup(2, openHands: true).Start(7UL);

            Assert.IsFalse(session.Screen.ShowsHandoffScreen);
        }

        [Test]
        public void AFixedSeed_WinsOverTheRandomOne_SoEveryStartDealsTheSame()
        {
            var setup = new GameSetup(2, seed: 42UL, openHands: true);

            Assert.AreEqual(42UL, setup.SeedFor(7UL));
            CollectionAssert.AreEqual(Hand(setup.Start(7UL)), Hand(setup.Start(8UL)));
            CollectionAssert.AreEqual(Hand(setup.Start(7UL)), Hand(HotSeatSession.Start(2, 42UL, openHands: true)));
        }

        [Test]
        public void WithoutAFixedSeed_EachStartShufflesWithTheRandomSeedItIsGiven()
        {
            var setup = new GameSetup(2, openHands: true);

            Assert.AreEqual(7UL, setup.SeedFor(7UL));
            CollectionAssert.AreEqual(Hand(setup.Start(7UL)), Hand(HotSeatSession.Start(2, 7UL, openHands: true)));
            CollectionAssert.AreNotEqual(Hand(setup.Start(7UL)), Hand(setup.Start(8UL)));
        }

        [Test]
        public void AScenario_SetsThePlayerCount_AndOpensOnItsSituation()
        {
            var scenario = Scenarios.Find(Scenarios.ShieldChainReady);
            var setup = new GameSetup(scenario, new[] { "Ada", "Grace", "Linus", "Ken", "Barbara" }, openHands: true,
                seats: new[] { SeatKind.HumanPlayer, SeatKind.HumanPlayer, SeatKind.AIPlayer });

            Assert.AreEqual(3, setup.PlayerCount);
            Assert.AreSame(scenario, setup.Scenario);
            var screen = setup.Start(7UL).Screen;
            CollectionAssert.AreEqual(new[] { "Ada", "Grace", "Linus" }, screen.PlayerNames);
            Assert.AreEqual(1, screen.View.Tables[P0].Count);
            CollectionAssert.AreEqual(new[] { SeatKind.HumanPlayer, SeatKind.HumanPlayer, SeatKind.AIPlayer }, setup.Seats);
        }

        [Test]
        public void PlayingAgain_StartsANewGameWithTheSameSeats()
        {
            // "Play again" on the winner screen starts the same setup over.
            var setup = new GameSetup(3, new[] { "Ada", "Grace", "Linus" }, seats: new[] { SeatKind.HumanPlayer, SeatKind.HumanPlayer, SeatKind.AIPlayer });
            var first = setup.Start(7UL);

            var again = setup.Start(8UL);

            CollectionAssert.AreEqual(first.Screen.PlayerNames, again.Screen.PlayerNames);
            Assert.AreEqual("Pass the screen to Ada.", again.Screen.Prompt);
            again.ConfirmHandoff();
            again.PlaybackFinished();
            again.EndTurn();
            Assert.AreEqual("Pass the screen to Grace.", again.Screen.Prompt);
            again.ConfirmHandoff();
            again.PlaybackFinished();
            again.EndTurn();
            again.PlaybackFinished();
            Assert.AreEqual(new PlayerId(2), again.Screen.WaitingOnAI);
        }

        [Test]
        public void ByDefault_EveryAIPlayerPlaysNormal()
        {
            CollectionAssert.AreEqual(new[] { Difficulty.Normal, Difficulty.Normal, Difficulty.Normal }, new GameSetup(3).Difficulties);
        }

        [Test]
        public void DifficultiesBeyondThePlayerCount_AreIgnored_AndMissingOnesAreNormal()
        {
            // The menu keeps a Difficulty per seat, whatever the player count.
            var easy = Enumerable.Repeat(Difficulty.Easy, CoreInfo.MaxPlayers).ToArray();
            CollectionAssert.AreEqual(new[] { Difficulty.Easy, Difficulty.Easy }, new GameSetup(2, difficulties: easy).Difficulties);
            CollectionAssert.AreEqual(new[] { Difficulty.Easy, Difficulty.Normal, Difficulty.Normal },
                new GameSetup(3, difficulties: new[] { Difficulty.Easy }).Difficulties);
        }

        [Test]
        public void PlayingAgain_KeepsEachAIPlayersDifficulty()
        {
            var setup = new GameSetup(3, difficulties: new[] { Difficulty.Normal, Difficulty.Easy, Difficulty.Normal });
            var expected = new Difficulty?[] { null, Difficulty.Easy, Difficulty.Normal };

            CollectionAssert.AreEqual(expected, setup.Start(7UL).Screen.Difficulties);
            CollectionAssert.AreEqual(expected, setup.Start(8UL).Screen.Difficulties);
        }

        [Test]
        public void AScenario_KeepsEachAIPlayersDifficulty()
        {
            var setup = new GameSetup(Scenarios.Find(Scenarios.ShieldChainReady), openHands: true,
                seats: new[] { SeatKind.HumanPlayer, SeatKind.AIPlayer, SeatKind.AIPlayer },
                difficulties: new[] { Difficulty.Normal, Difficulty.Easy, Difficulty.Normal });

            CollectionAssert.AreEqual(new Difficulty?[] { null, Difficulty.Easy, Difficulty.Normal }, setup.Start(7UL).Screen.Difficulties);
        }

        [Test]
        public void AutoPlay_IsOffByDefault_AndKeptByTheSetupForEveryGame()
        {
            Assert.IsFalse(new GameSetup(3).AutoPlay);
            Assert.IsTrue(new GameSetup(3, autoPlay: true).AutoPlay);
            Assert.IsTrue(new GameSetup(Scenarios.Find(Scenarios.ShieldChainReady), autoPlay: true).AutoPlay);
        }

        [Test]
        public void AIPlayersOnly_MakesEverySeatAnAIPlayer_KeepingTheirDifficulties_AndStartsInTheSpectatorView()
        {
            var setup = new GameSetup(3, seats: FiveHumans, difficulties: new[] { Difficulty.Easy, Difficulty.Normal, Difficulty.Easy },
                aiPlayersOnly: true);

            Assert.IsTrue(setup.AIPlayersOnly);
            CollectionAssert.AreEqual(new[] { SeatKind.AIPlayer, SeatKind.AIPlayer, SeatKind.AIPlayer }, setup.Seats);
            CollectionAssert.AreEqual(new[] { "Vex", "Nyra", "Korr" }, setup.PlayerNames);
            var screen = setup.Start(7UL).Screen;
            Assert.IsTrue(screen.IsSpectatorView);
            Assert.IsFalse(screen.ShowsHandoffScreen);
            CollectionAssert.AreEqual(new Difficulty?[] { Difficulty.Easy, Difficulty.Normal, Difficulty.Easy }, screen.Difficulties);
        }

        [Test]
        public void TheDeveloperSettingsForAIPlayers_AreOffByDefault_AndKeptByTheSetup()
        {
            Assert.IsFalse(new GameSetup(3).AIPlayersOnly);
            Assert.IsFalse(new GameSetup(3).LogAIReasoning);
            Assert.IsTrue(new GameSetup(3, logAIReasoning: true).LogAIReasoning);
            var scenario = new GameSetup(Scenarios.Find(Scenarios.ShieldChainReady), aiPlayersOnly: true, logAIReasoning: true);
            Assert.IsTrue(scenario.AIPlayersOnly);
            Assert.IsTrue(scenario.LogAIReasoning);
            CollectionAssert.AreEqual(new[] { SeatKind.AIPlayer, SeatKind.AIPlayer, SeatKind.AIPlayer }, scenario.Seats);
        }

        [Test]
        public void TheTurnTimer_IsOffByDefault_AndTimesTheGamesTheSetupStarts()
        {
            CollectionAssert.AreEqual(new[] { 0, 60, 90, 120 }, GameSetup.TurnTimers);
            Assert.AreEqual(0, new GameSetup().TurnTimer);
            var session = new GameSetup().Start(7UL);
            session.PlaybackFinished();
            Assert.IsNull(session.Screen.TurnTimeLeft);

            var setup = new GameSetup(turnTimer: 90);
            Assert.AreEqual(90, setup.TurnTimer);
            session = setup.Start(7UL);
            session.PlaybackFinished();
            Assert.AreEqual(90, session.Screen.TurnTimeLeft);
            Assert.AreEqual(120, new GameSetup(Scenarios.Find(Scenarios.ShieldChainReady), turnTimer: 120).TurnTimer);
            Assert.Throws<System.ArgumentOutOfRangeException>(() => new GameSetup(turnTimer: 45));
        }

        /// <summary>The Card Definition ids of the first player's opening hand.</summary>
        private static string[] Hand(HotSeatSession session) => session.Screen.View.Hand.Select(c => c.Definition.Id).ToArray();

        private static readonly SeatKind[] HumanThenAIs = { SeatKind.HumanPlayer, SeatKind.AIPlayer, SeatKind.AIPlayer, SeatKind.AIPlayer };

        [Test]
        public void ResolveNames_GivesEverySeatItsDefault_WhenNoNameIsTyped()
        {
            CollectionAssert.AreEqual(new[] { "Player 1", "Vex", "Nyra", "Korr" }, GameSetup.ResolveNames(HumanThenAIs, null));
        }

        [Test]
        public void ResolveNames_KeepsATypedName_AndTrimsIt()
        {
            var names = GameSetup.ResolveNames(HumanThenAIs, new[] { "  Sam  ", null, "", "Rex" });

            CollectionAssert.AreEqual(new[] { "Sam", "Vex", "Nyra", "Rex" }, names);
        }

        [Test]
        public void ResolveNames_AnAISeatWhoseDefaultAHumanTyped_TakesTheNextUnusedThemedName_NotANumber()
        {
            var names = GameSetup.ResolveNames(HumanThenAIs, new[] { "Vex", null, null, null });

            CollectionAssert.AreEqual(new[] { "Vex", "Nyra", "Korr", "Zael" }, names);
        }

        [Test]
        public void ResolveNames_TheThemedNamesAreComparedWithoutRegardToCase()
        {
            var names = GameSetup.ResolveNames(HumanThenAIs, new[] { "nYRA", null, null, null });

            CollectionAssert.AreEqual(new[] { "nYRA", "Vex", "Korr", "Zael" }, names);
        }

        [Test]
        public void ResolveNames_AnAISeatIsNotRenamedByAnotherAISeatsTypedName_WhenItsDefaultIsStillFree()
        {
            var names = GameSetup.ResolveNames(HumanThenAIs, new[] { null, null, "Korr", null });

            CollectionAssert.AreEqual(new[] { "Player 1", "Vex", "Korr", "Nyra" }, names);
        }

        [Test]
        public void ResolveNames_TwoTypedNamesTheSame_GetANumberOnTheSecond()
        {
            var names = GameSetup.ResolveNames(new[] { SeatKind.HumanPlayer, SeatKind.HumanPlayer, SeatKind.HumanPlayer },
                new[] { "Sam", "sam", "Sam" });

            CollectionAssert.AreEqual(new[] { "Sam", "sam 2", "Sam 3" }, names);
        }

        [Test]
        public void ResolveNames_ATypedNameOnAnAISeatThatRepeatsAnother_GetsANumber_NotAThemedName()
        {
            var names = GameSetup.ResolveNames(new[] { SeatKind.HumanPlayer, SeatKind.AIPlayer }, new[] { "Rex", "Rex" });

            CollectionAssert.AreEqual(new[] { "Rex", "Rex 2" }, names);
        }

        [Test]
        public void ResolveNames_ATypedNameTakenFromAnAISeatsDefaultInAFullGame_KeepsEveryNameDistinct()
        {
            var seats = new[] { SeatKind.HumanPlayer, SeatKind.HumanPlayer, SeatKind.AIPlayer, SeatKind.AIPlayer, SeatKind.AIPlayer };

            var names = GameSetup.ResolveNames(seats, new[] { "Vex", "Nyra", null, null, null });

            CollectionAssert.AreEqual(new[] { "Vex", "Nyra", "Korr", "Zael", "Orrin" }, names);
            Assert.AreEqual(names.Count, names.Select(name => name.ToLowerInvariant()).Distinct().Count());
        }
    }
}
