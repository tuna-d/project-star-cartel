using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    /// <summary>The winner screen at the end of a game, through the <see cref="HotSeatSession"/>.</summary>
    public class WinnerScreenSessionTests
    {
        private static readonly string[] Names = { "Ada", "Grace" };

        /// <summary>
        /// A two-player session on P0's third turn, with a Complete Lyra and Phoenix and a Draco Planet on their Table
        /// and the last Draco Planet in hand: placing it wins.
        /// </summary>
        private static HotSeatSession SessionWhereP0IsOneMoveFromWinning(out Card lastDraco)
        {
            var game = GameWhereP0Holds(Lyra, Lyra, Phoenix, Phoenix, Draco, Draco);
            foreach (var planet in new[] { Lyra, Lyra, Phoenix })
                GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, planet).InstanceId, planet.Systems[0]));
            GameAssert.Accepted(game, new EndTurn(P0));
            GameAssert.Accepted(game, new EndTurn(P1));
            foreach (var planet in new[] { Phoenix, Draco })
                GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, planet).InstanceId, planet.Systems[0]));
            GameAssert.Accepted(game, new EndTurn(P0));
            PassP1sTurn(game);
            lastDraco = InHand(game, P0, Draco);

            var session = HotSeatSession.Start(game, Names);
            session.ConfirmHandoff();
            return session;
        }

        /// <summary>P1 banks two cards and ends their turn, staying within the hand limit.</summary>
        private static void PassP1sTurn(Game game)
        {
            foreach (var card in game.ViewFor(P1).Hand.Take(2).ToList())
                GameAssert.Accepted(game, new PlayToVault(P1, card.InstanceId));
            GameAssert.Accepted(game, new EndTurn(P1));
        }

        private static void PlaceInDraco(HotSeatSession session, Card planet)
        {
            session.SelectCard(planet.InstanceId);
            session.ChoosePlay(session.Screen.PlayOptions.ToList().IndexOf("Place in Draco"));
        }

        [Test]
        public void WhileNobodyHasWon_NoWinnerScreenIsShown()
        {
            var session = SessionWhereP0IsOneMoveFromWinning(out _);

            Assert.IsNull(session.Screen.WinnerScreen);
        }

        [Test]
        public void TheWinningPlay_PlaysItsEventsFirst_ThenTheWinnerScreenNamesTheWinner()
        {
            var session = SessionWhereP0IsOneMoveFromWinning(out var lastDraco);

            PlaceInDraco(session, lastDraco);

            Assert.IsTrue(session.Screen.EventsToPlay.OfType<GameWon>().Any());
            Assert.IsNull(session.Screen.WinnerScreen);

            session.PlaybackFinished();

            var winner = session.Screen.WinnerScreen;
            Assert.IsNotNull(winner);
            Assert.AreEqual(P0, winner.Winner);
            Assert.AreEqual("Ada wins!", winner.Title);
            Assert.IsFalse(session.Screen.ShowsHandoffScreen);
        }

        [Test]
        public void TheWinnerScreen_ShowsTheWinnersThreeCompleteSystems_WithTheirCards()
        {
            var session = SessionWhereP0IsOneMoveFromWinning(out var lastDraco);
            PlaceInDraco(session, lastDraco);
            session.PlaybackFinished();

            var systems = session.Screen.WinnerScreen.CompleteSystems;
            CollectionAssert.AreEquivalent(new[] { StarSystemId.Lyra, StarSystemId.Phoenix, StarSystemId.Draco }, systems.Select(g => g.System));
            Assert.IsTrue(systems.All(g => g.IsComplete));
            CollectionAssert.Contains(systems.Single(g => g.System == StarSystemId.Draco).Cards, lastDraco);
        }

        [Test]
        public void TheWinnerScreen_ShowsOneCompleteSystemPerStarSystem_AndNoIncompleteGroups()
        {
            // Two Complete Phoenixes count once towards winning, so only one is shown.
            var won = HotSeatSession.Start(GameWhereP0HasWonWithTwoCompletePhoenixes(), Names);

            var systems = won.Screen.WinnerScreen.CompleteSystems.Select(g => g.System).ToList();
            CollectionAssert.AreEquivalent(new[] { StarSystemId.Lyra, StarSystemId.Phoenix, StarSystemId.Draco }, systems);
        }

        [Test]
        public void OnceTheGameIsWon_NoMoveIsOffered()
        {
            var session = HotSeatSession.Start(GameWhereP0HasWon(), Names);

            var screen = session.Screen;
            Assert.IsNotNull(screen.WinnerScreen);
            Assert.IsFalse(screen.CanEndTurn);
            Assert.IsFalse(screen.CanConfirm);
            Assert.IsEmpty(screen.SelectableCards);
            Assert.AreEqual(DecisionPanel.None, screen.Panel);
        }

        [Test]
        public void AGameWonByAnotherPlayersPayment_ShowsTheWinnerScreenForTheWinner()
        {
            // P1 pays P0's Bounty with the Draco Planet that completes P0's third Complete System.
            var game = GameWhere(new[] { Lyra, Lyra, Phoenix, Phoenix, Draco, Bounty }, new[] { Draco });
            foreach (var planet in new[] { Lyra, Lyra, Phoenix })
                GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, planet).InstanceId, planet.Systems[0]));
            GameAssert.Accepted(game, new EndTurn(P0));
            GameAssert.Accepted(game, new PlacePlanet(P1, InHand(game, P1, Draco).InstanceId, StarSystemId.Draco));
            GameAssert.Accepted(game, new EndTurn(P1));
            foreach (var planet in new[] { Phoenix, Draco })
                GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, planet).InstanceId, planet.Systems[0]));
            GameAssert.Accepted(game, new PlayAction(P0, InHand(game, P0, Bounty).InstanceId, P1));
            GameAssert.Accepted(game, new DeclineShields(P1));
            var session = HotSeatSession.Start(game, Names);
            session.ConfirmHandoff();
            Assert.AreEqual(DecisionPanel.Payment, session.Screen.Panel);

            foreach (var card in session.Screen.SelectableCards) session.ToggleCard(card);
            session.Confirm();
            session.PlaybackFinished();

            var screen = session.Screen;
            Assert.IsFalse(screen.ShowsHandoffScreen);
            Assert.AreEqual(P0, screen.WinnerScreen.Winner);
            Assert.AreEqual("Ada wins!", screen.WinnerScreen.Title);
            Assert.AreEqual(3, screen.WinnerScreen.CompleteSystems.Count);
        }

        /// <summary>A two-player game P0 has won with two Complete Phoenixes, a Complete Lyra and a Complete Draco.</summary>
        private static Game GameWhereP0HasWonWithTwoCompletePhoenixes()
        {
            var game = GameWhereP0Holds(Phoenix, Phoenix, Phoenix, Phoenix, Lyra, Lyra, Draco, Draco, Money1);
            for (var i = 0; i < 3; i++)
                GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, Phoenix).InstanceId, StarSystemId.Phoenix));
            GameAssert.Accepted(game, new EndTurn(P0));
            GameAssert.Accepted(game, new EndTurn(P1));
            foreach (var planet in new[] { Phoenix, Lyra, Lyra })
                GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, planet).InstanceId, planet.Systems[0]));
            GameAssert.Accepted(game, new EndTurn(P0));
            PassP1sTurn(game);
            Assert.IsNull(game.Winner);
            for (var i = 0; i < 2; i++)
                GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, Draco).InstanceId, StarSystemId.Draco));
            Assert.AreEqual(P0, game.Winner);
            Assert.AreEqual(2, game.ViewFor(P0).Tables[P0].Count(g => g.System == StarSystemId.Phoenix && g.IsComplete));
            return game;
        }
    }
}
