using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    /// <summary>
    /// Asking a receiver through the <see cref="HotSeatSession"/> whether a received Planet goes on an Unassigned Rogue
    /// Planet (ADR-0004): the panel with its two choices, the Handoff Screen for Planet Swap's victim, the Turn Timer and
    /// the Move Log.
    /// </summary>
    public class ReceivedPlanetSessionTests
    {
        private const int Minute = 60;

        /// <summary>A game in which P0 has just stolen P1's Orion Planet with a Spy Satellite and is asked about it.</summary>
        private static Game P0StoleOrion()
        {
            var game = GameWhere(new[] { Rogue, SpySatellite }, new[] { Orion });
            GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, Rogue).InstanceId, null));
            GameAssert.Accepted(game, new EndTurn(P0));
            var orion = InHand(game, P1, Orion);
            GameAssert.Accepted(game, new PlacePlanet(P1, orion.InstanceId, StarSystemId.Orion));
            GameAssert.Accepted(game, new EndTurn(P1));
            GameAssert.AcceptedUnshielded(game, new PlaySpySatellite(P0, InHand(game, P0, SpySatellite).InstanceId, orion.InstanceId));
            Assert.IsInstanceOf<RoguePlanetDecision>(game.PendingDecision);
            return game;
        }

        /// <summary>A game in which P0 has just swapped their Orion Planet for P1's Draco Planet, and P1 is asked about the Orion Planet.</summary>
        private static Game P0SwappedOrionForDraco()
        {
            var game = GameWhere(new[] { Orion, PlanetSwap }, new[] { Rogue, Draco });
            var orion = InHand(game, P0, Orion);
            GameAssert.Accepted(game, new PlacePlanet(P0, orion.InstanceId, StarSystemId.Orion));
            GameAssert.Accepted(game, new EndTurn(P0));
            GameAssert.Accepted(game, new PlacePlanet(P1, InHand(game, P1, Rogue).InstanceId, null));
            var draco = InHand(game, P1, Draco);
            GameAssert.Accepted(game, new PlacePlanet(P1, draco.InstanceId, StarSystemId.Draco));
            GameAssert.Accepted(game, new EndTurn(P1));
            GameAssert.AcceptedUnshielded(game,
                new PlayPlanetSwap(P0, InHand(game, P0, PlanetSwap).InstanceId, orion.InstanceId, draco.InstanceId));
            Assert.AreEqual(P1, game.PendingDecision.Player);
            return game;
        }

        [Test]
        public void TheReceiver_IsAskedWithTwoChoices()
        {
            var session = HotSeatSession.Start(P0StoleOrion(), openHands: true);

            var screen = session.Screen;
            Assert.AreEqual(P0, screen.Viewer);
            Assert.AreEqual(DecisionPanel.RoguePlanet, screen.Panel);
            Assert.AreEqual("You received an Orion Planet: place it on an Unassigned Rogue Planet, or as usual?", screen.PanelText);
            StringAssert.Contains("Orion Planet", screen.Prompt);
            Assert.IsFalse(screen.CanEndTurn);
            CollectionAssert.IsEmpty(screen.SelectableCards);
        }

        [Test]
        public void PlacingOnARoguePlanet_AssignsIt_AndTheTurnGoesOn()
        {
            var session = HotSeatSession.Start(P0StoleOrion(), openHands: true);

            session.PlaceReceivedPlanet(true);

            var assigned = session.Screen.EventsToPlay.OfType<RoguePlanetAssigned>().Single();
            Assert.AreEqual(StarSystemId.Orion, assigned.System);
            session.PlaybackFinished();
            Assert.AreEqual(DecisionPanel.None, session.Screen.Panel);
            Assert.IsTrue(session.Screen.CanEndTurn);
            CollectionAssert.IsEmpty(session.Screen.View.UnassignedRoguePlanets[P0]);
            Assert.AreEqual(2, session.Screen.View.Tables[P0].Single().Cards.Count);
        }

        [Test]
        public void PlacingAsUsual_LeavesTheRoguePlanetUnassigned()
        {
            var session = HotSeatSession.Start(P0StoleOrion(), openHands: true);

            session.PlaceReceivedPlanet(false);

            Assert.IsNull(session.Screen.Rejection);
            session.PlaybackFinished();
            Assert.AreEqual(DecisionPanel.None, session.Screen.Panel);
            Assert.AreEqual(1, session.Screen.View.UnassignedRoguePlanets[P0].Count);
        }

        [Test]
        public void TheIntent_IsIgnoredWithoutTheQuestion()
        {
            var game = GameWhere(new[] { Rogue }, new CardDefinition[0]);
            var session = HotSeatSession.Start(game, openHands: true);

            session.PlaceReceivedPlanet(true);

            CollectionAssert.IsEmpty(session.Screen.EventsToPlay);
            Assert.IsNull(session.Screen.Rejection);
        }

        [Test]
        public void PlanetSwapsVictim_GetsTheHandoffScreen_ThenTheScreenGoesBack()
        {
            var session = HotSeatSession.Start(P0SwappedOrionForDraco());

            Assert.IsTrue(session.Screen.ShowsHandoffScreen);
            Assert.AreEqual(P1, session.Screen.Viewer);

            session.ConfirmHandoff();
            session.PlaybackFinished();
            Assert.AreEqual(P1, session.Screen.View.Viewer);
            Assert.AreEqual(P0, session.Screen.View.ActivePlayer);
            Assert.AreEqual(DecisionPanel.RoguePlanet, session.Screen.Panel);

            session.PlaceReceivedPlanet(true);

            Assert.IsTrue(session.Screen.ShowsHandoffScreen);
            Assert.AreEqual(P0, session.Screen.Viewer);
        }

        [Test]
        public void OnTheirOwnTurn_TheQuestionGetsTheWholeTurnTimer_ThenThePlanetIsPlacedAsUsual()
        {
            var session = HotSeatSession.Start(P0StoleOrion(), openHands: true, turnTimerSeconds: Minute);
            Assert.AreEqual(Minute, session.Screen.TurnTimeLeft);

            session.TimePassed(Minute - 0.5f);
            Assert.AreEqual(DecisionPanel.RoguePlanet, session.Screen.Panel);
            session.TimePassed(0.5f);

            Assert.IsNull(session.Screen.Rejection);
            CollectionAssert.IsEmpty(session.Screen.EventsToPlay.OfType<RoguePlanetAssigned>());
            session.PlaybackFinished();
            Assert.AreEqual(DecisionPanel.None, session.Screen.Panel);
            Assert.AreEqual(1, session.Screen.View.UnassignedRoguePlanets[P0].Count);
            Assert.IsTrue(session.Screen.CanEndTurn);
        }

        [Test]
        public void OnAnotherPlayersTurn_TheQuestionGetsHalfTheTurnTimer_ThenThePlanetIsPlacedAsUsual()
        {
            var session = HotSeatSession.Start(P0SwappedOrionForDraco(), openHands: true, turnTimerSeconds: Minute);
            Assert.AreEqual(P1, session.Screen.Viewer);
            Assert.AreEqual(Minute / 2, session.Screen.TurnTimeLeft);

            session.TimePassed(Minute / 2);

            CollectionAssert.IsEmpty(session.Screen.EventsToPlay.OfType<RoguePlanetAssigned>());
            session.PlaybackFinished();
            Assert.AreEqual(P0, session.Screen.Viewer);
            Assert.AreEqual(1, session.Screen.View.UnassignedRoguePlanets[P1].Count);
        }

        [Test]
        public void TheMoveLog_SaysWhenAReceivedPlanetWasPlacedOnARoguePlanet()
        {
            var session = HotSeatSession.Start(P0StoleOrion(), openHands: true, playerNames: new[] { "Ada", "Grace" });

            session.PlaceReceivedPlanet(true);
            session.PlaybackFinished();

            CollectionAssert.Contains(session.Screen.MoveLog,
                "Ada placed their new Orion Planet on an Unassigned Rogue Planet, which joined Orion.");
        }
    }
}
