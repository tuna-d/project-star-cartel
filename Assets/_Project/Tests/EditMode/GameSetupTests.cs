using System;
using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    /// <summary>Setting up a game from the main menu, and playing it again from the winner screen.</summary>
    public class GameSetupTests
    {
        [Test]
        public void DefaultNames_ArePlayer1ToPlayerN()
        {
            var setup = new GameSetup(4);

            CollectionAssert.AreEqual(new[] { "Player 1", "Player 2", "Player 3", "Player 4" }, setup.PlayerNames);
        }

        [Test]
        public void BlankNames_FallBackToTheDefault_AndNamesAreTrimmed()
        {
            var setup = new GameSetup(3, new[] { "  Ada ", "", null });

            CollectionAssert.AreEqual(new[] { "Ada", "Player 2", "Player 3" }, setup.PlayerNames);
        }

        [Test]
        public void NamesBeyondThePlayerCount_AreIgnored_AndMissingOnesAreDefaults()
        {
            // The menu keeps a name field per seat, whatever the player count.
            Assert.AreEqual(new[] { "Ada", "Grace" }, new GameSetup(2, new[] { "Ada", "Grace", "Linus", "Ken", "Barbara" }).PlayerNames);
            Assert.AreEqual(new[] { "Ada", "Player 2", "Player 3" }, new GameSetup(3, new[] { "Ada" }).PlayerNames);
        }

        [TestCase(1)]
        [TestCase(6)]
        public void APlayerCountOutside2To5_IsRefused(int playerCount)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new GameSetup(playerCount));
        }

        [Test]
        public void Start_BeginsAGameWithThePlayersNames_OnTheHandoffScreen()
        {
            var session = new GameSetup(3, new[] { "Ada", "Grace", "Linus" }).Start(7UL);

            var screen = session.Screen;
            Assert.IsTrue(screen.ShowsHandoffScreen);
            CollectionAssert.AreEqual(new[] { "Ada", "Grace", "Linus" }, screen.PlayerNames);
            Assert.AreEqual("Pass the screen to Ada.", screen.Prompt);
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
            var setup = new GameSetup(scenario, new[] { "Ada", "Grace", "Linus", "Ken", "Barbara" }, openHands: true);

            Assert.AreEqual(3, setup.PlayerCount);
            Assert.AreSame(scenario, setup.Scenario);
            var screen = setup.Start(7UL).Screen;
            CollectionAssert.AreEqual(new[] { "Ada", "Grace", "Linus" }, screen.PlayerNames);
            Assert.AreEqual(1, screen.View.Tables[P0].Count);
        }

        [Test]
        public void PlayingAgain_StartsANewGameWithTheSamePlayers()
        {
            // "Play again" on the winner screen starts the same setup over.
            var setup = new GameSetup(3, new[] { "Ada", "Grace", "Linus" });
            var first = setup.Start(7UL);

            var again = setup.Start(8UL);

            CollectionAssert.AreEqual(first.Screen.PlayerNames, again.Screen.PlayerNames);
            Assert.AreEqual("Pass the screen to Ada.", again.Screen.Prompt);
        }

        [Test]
        public void AutoPlay_IsOffByDefault_AndKeptByTheSetupForEveryGame()
        {
            Assert.IsFalse(new GameSetup(3).AutoPlay);
            Assert.IsTrue(new GameSetup(3, autoPlay: true).AutoPlay);
            Assert.IsTrue(new GameSetup(Scenarios.Find(Scenarios.ShieldChainReady), autoPlay: true).AutoPlay);
        }

        /// <summary>The Card Definition ids of the first player's opening hand.</summary>
        private static string[] Hand(HotSeatSession session) => session.Screen.View.Hand.Select(c => c.Definition.Id).ToArray();
    }
}
