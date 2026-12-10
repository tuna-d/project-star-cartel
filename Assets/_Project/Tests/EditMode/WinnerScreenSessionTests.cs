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
            session.ChoosePlay(session.Screen.PlayOptions.Select(o => o.Label).ToList().IndexOf("Place in Draco"));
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

            session.SetSpeedUpHeld(true);
            PlaceInDraco(session, lastDraco);

            Assert.AreEqual(PlaybackSpeed.Normal, session.Screen.Playback);
            Assert.IsTrue(session.Screen.EventsToPlay.OfType<GameEnded>().Any());
            Assert.IsNull(session.Screen.WinnerScreen);

            session.PlaybackFinished();

            var winner = session.Screen.WinnerScreen;
            Assert.IsNotNull(winner);
            CollectionAssert.AreEqual(new[] { P0 }, winner.Winners);
            Assert.AreEqual(GameEnding.ThreeCompleteSystems, winner.Ending);
            Assert.AreEqual("Ada wins!", winner.Title);
            Assert.AreEqual("with 3 Complete Systems", winner.Note);
            Assert.AreEqual("You completed Draco", winner.WinningMove);
            Assert.IsFalse(session.Screen.ShowsHandoffScreen);
        }

        [Test]
        public void AnAIThatWinsByPlacingAPlanet_IsNamedOnTheWinnerScreen()
        {
            var session = HotSeatSession.Start(Scenarios.Find(Scenarios.OneMoveFromWinning), Names,
                seats: new[] { SeatKind.AIPlayer, SeatKind.HumanPlayer });

            session.StepAI();
            session.PlaybackFinished();

            Assert.AreEqual("Ada completed Draco", session.Screen.WinnerScreen.WinningMove);
        }

        [Test]
        public void TheWinnerScreen_ShowsTheWinnersThreeCompleteSystems_WithTheirCards()
        {
            var session = SessionWhereP0IsOneMoveFromWinning(out var lastDraco);
            PlaceInDraco(session, lastDraco);
            session.PlaybackFinished();

            var systems = session.Screen.WinnerScreen.CompleteSystems[P0];
            CollectionAssert.AreEquivalent(new[] { StarSystemId.Lyra, StarSystemId.Phoenix, StarSystemId.Draco }, systems.Select(g => g.System));
            Assert.IsTrue(systems.All(g => g.IsComplete));
            CollectionAssert.Contains(systems.Single(g => g.System == StarSystemId.Draco).Cards, lastDraco);
        }

        [Test]
        public void TheWinnerScreen_ShowsOneCompleteSystemPerStarSystem_AndNoIncompleteGroups()
        {
            // Two Complete Phoenixes count once towards winning, so only one is shown.
            var won = HotSeatSession.Start(GameWhereP0HasWonWithTwoCompletePhoenixes(), Names);

            var systems = won.Screen.WinnerScreen.CompleteSystems[P0].Select(g => g.System).ToList();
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

        [TestCase(false, "Ada completed Draco with your payment")]
        [TestCase(true, "You completed Draco with Grace's payment")]
        public void AGameWonByAnotherPlayersPayment_ShowsTheWinnerScreenForTheWinner(bool onRogue, string expected)
        {
            // P1's Draco completes the third system, either on receipt or by joining an Unassigned Rogue Planet.
            var game = GameWhere(new[] { Lyra, Lyra, Phoenix, Phoenix, onRogue ? Rogue : Draco, Bounty }, new[] { Draco });
            foreach (var planet in new[] { Lyra, Lyra, Phoenix })
                GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, planet).InstanceId, planet.Systems[0]));
            GameAssert.Accepted(game, new EndTurn(P0));
            GameAssert.Accepted(game, new PlacePlanet(P1, InHand(game, P1, Draco).InstanceId, StarSystemId.Draco));
            GameAssert.Accepted(game, new EndTurn(P1));
            GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, Phoenix).InstanceId, StarSystemId.Phoenix));
            var setupPlanet = onRogue ? Rogue : Draco;
            GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, setupPlanet).InstanceId,
                onRogue ? null : StarSystemId.Draco));
            GameAssert.Accepted(game, new PlayAction(P0, InHand(game, P0, Bounty).InstanceId, P1));
            GameAssert.Accepted(game, new DeclineShields(P1));
            var session = HotSeatSession.Start(game, Names);
            session.ConfirmHandoff();
            Assert.AreEqual(DecisionPanel.Payment, session.Screen.Panel);

            foreach (var card in session.Screen.SelectableCards) session.ToggleCard(card);
            session.Confirm();
            session.PlaybackFinished();

            if (onRogue)
            {
                session.ConfirmHandoff();
                session.PlaybackFinished();
                Assert.AreEqual(DecisionPanel.RoguePlanet, session.Screen.Panel);
                session.PlaceReceivedPlanet(true);
                session.PlaybackFinished();
            }

            var screen = session.Screen;
            Assert.IsFalse(screen.ShowsHandoffScreen);
            CollectionAssert.AreEqual(new[] { P0 }, screen.WinnerScreen.Winners);
            Assert.AreEqual("Ada wins!", screen.WinnerScreen.Title);
            Assert.AreEqual(expected, screen.WinnerScreen.WinningMove);
            Assert.AreEqual(3, screen.WinnerScreen.CompleteSystems[P0].Count);
        }

        [TestCase(ActionType.SpySatellite, "Ada won with Spy Satellite on your Draco")]
        [TestCase(ActionType.PlanetSwap, "Ada won with Planet Swap on your Draco")]
        [TestCase(ActionType.SystemInvasion, "Ada won with System Invasion on your Draco")]
        public void AWinningAction_NamesTheActionAndTheTargetSystem(ActionType action, string expected)
        {
            var actionCard = action == ActionType.SpySatellite ? SpySatellite
                : action == ActionType.PlanetSwap ? PlanetSwap : SystemInvasion;
            var game = GameWhere(new[] { Lyra, Lyra, Phoenix, Phoenix, Draco, Orion, actionCard },
                action == ActionType.SystemInvasion ? new[] { Draco, Draco } : new[] { Draco });
            foreach (var planet in new[] { Lyra, Lyra, Phoenix })
                GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, planet).InstanceId, planet.Systems[0]));
            GameAssert.Accepted(game, new EndTurn(P0));
            GameAssert.Accepted(game, new PlacePlanet(P1, InHand(game, P1, Draco).InstanceId, StarSystemId.Draco));
            if (action == ActionType.SystemInvasion)
                GameAssert.Accepted(game, new PlacePlanet(P1, InHand(game, P1, Draco).InstanceId, StarSystemId.Draco));
            GameAssert.Accepted(game, new EndTurn(P1));
            foreach (var planet in new[] { Phoenix, Draco, Orion })
                GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, planet).InstanceId, planet.Systems[0]));
            GameAssert.Accepted(game, new EndTurn(P0));
            PassP1sTurn(game);

            var card = InHand(game, P0, actionCard).InstanceId;
            var draco = game.ViewFor(P0).Tables[P1].Single().Cards[0].InstanceId;
            var orion = game.ViewFor(P0).Tables[P0].Single(g => g.System == StarSystemId.Orion).Cards[0].InstanceId;
            Command play = action switch
            {
                ActionType.SpySatellite => new PlaySpySatellite(P0, card, draco),
                ActionType.PlanetSwap => new PlayPlanetSwap(P0, card, orion, draco),
                _ => new PlaySystemInvasion(P0, card, draco)
            };
            GameAssert.Accepted(game, play);
            var session = HotSeatSession.Start(game, Names);
            session.ConfirmHandoff();

            session.AcceptAction();
            session.PlaybackFinished();

            Assert.AreEqual(expected, session.Screen.WinnerScreen.WinningMove);
        }

        [Test]
        public void AGameEndedByDeckExhaustion_ExplainsWhenTheVaultBreaksASystemsTie()
        {
            // Both complete one Star System; Grace has 15 Cr in the Vault to Ada's 5 Cr.
            var game = GameOfTwelveCards(
                new[] { Lyra, Lyra, Money1, Money1, Money1, Money1, Money1 },
                new[] { Draco, Draco, Money5, Money5, Money5 });
            PlayEveryCardOut(game);

            var session = HotSeatSession.Start(game, Names);

            var screen = session.Screen;
            Assert.IsFalse(screen.ShowsHandoffScreen);
            Assert.AreEqual(P1, screen.Viewer);
            Assert.AreEqual(GameEnding.DeckExhaustion, screen.WinnerScreen.Ending);
            Assert.IsNull(screen.WinnerScreen.WinningMove);
            CollectionAssert.AreEqual(new[] { P1 }, screen.WinnerScreen.Winners);
            CollectionAssert.AreEqual(new[] { P0, P1 }, screen.WinnerScreen.Summary.Select(r => r.Player));
            CollectionAssert.AreEqual(new[] { false, true }, screen.WinnerScreen.Summary.Select(r => r.IsWinner));
            CollectionAssert.AreEqual(new[] { 1, 1 }, screen.WinnerScreen.Summary.Select(r => r.CompleteSystems));
            CollectionAssert.AreEqual(new[] { 5, 15 }, screen.WinnerScreen.Summary.Select(r => r.VaultValue));
            Assert.AreEqual("Grace wins!", screen.WinnerScreen.Title);
            Assert.AreEqual("Tied on 1 Complete System; Grace had the larger Vault", screen.WinnerScreen.Note);
            CollectionAssert.AreEqual(new[] { StarSystemId.Draco }, screen.WinnerScreen.CompleteSystems[P1].Select(g => g.System));
            Assert.AreEqual("Grace wins!", screen.Prompt);
        }

        [Test]
        public void ADeckExhaustionWinnerWithMoreSystemsHasTheRegularSubtitleEvenIfTheyAlsoHaveMoreInTheVault()
        {
            var game = GameOfTwelveCards(
                new[] { Lyra, Lyra, Money5, Money5, Money5, Money5, Money5 },
                new[] { Money1, Money1, Money1, Money1, Money1 });
            PlayEveryCardOut(game);

            var winner = HotSeatSession.Start(game, Names).Screen.WinnerScreen;

            Assert.AreEqual("The cards ran out: 1 Complete System and 25<sprite=\"CutGem\" name=\"cut-gem\" tint=1> in the Vault", winner.Note);
        }

        [Test]
        public void ATie_NamesEveryWinner_WithTheirCompleteSystems()
        {
            // Both complete one Star System with 9 Cr in the Vault.
            var game = GameOfTwelveCards(
                new[] { Lyra, Lyra, Money5, Money1, Money1, Money1, Money1 },
                new[] { Draco, Draco, Money5, Money3, Money1 });
            PlayEveryCardOut(game);

            var winner = HotSeatSession.Start(game, Names).Screen.WinnerScreen;

            CollectionAssert.AreEqual(new[] { P0, P1 }, winner.Winners);
            CollectionAssert.AreEqual(new[] { P0, P1 }, winner.Summary.Select(r => r.Player));
            CollectionAssert.AreEqual(new[] { true, true }, winner.Summary.Select(r => r.IsWinner));
            CollectionAssert.AreEqual(new[] { 3, 2 }, winner.Summary.Select(r => r.TurnsPlayed));
            CollectionAssert.AreEqual(new[] { 0, 0 }, winner.Summary.Select(r => r.CrystalsCollected));
            Assert.AreEqual("Ada and Grace tie!", winner.Title);
            Assert.AreEqual("The cards ran out: 1 Complete System and 9<sprite=\"CutGem\" name=\"cut-gem\" tint=1> in the Vault each", winner.Note);
            CollectionAssert.AreEqual(new[] { StarSystemId.Lyra }, winner.CompleteSystems[P0].Select(g => g.System));
            CollectionAssert.AreEqual(new[] { StarSystemId.Draco }, winner.CompleteSystems[P1].Select(g => g.System));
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
            Assert.IsNull(game.Outcome);
            for (var i = 0; i < 2; i++)
                GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, Draco).InstanceId, StarSystemId.Draco));
            CollectionAssert.AreEqual(new[] { P0 }, game.Outcome.Winners);
            Assert.AreEqual(2, game.ViewFor(P0).Tables[P0].Count(g => g.System == StarSystemId.Phoenix && g.IsComplete));
            return game;
        }
    }
}
