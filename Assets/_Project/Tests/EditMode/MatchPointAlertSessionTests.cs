using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    /// <summary>
    /// The Match Point alert of the <see cref="HotSeatSession"/>'s Screen Model: when an opponent reaches two Complete Systems
    /// (a new stretch at Match Point) the screen is told once; staying at Match Point does not tell it again.
    /// </summary>
    public class MatchPointAlertSessionTests
    {
        /// <summary>
        /// Two Human Players on one screen with open hands. P0 holds Lyra 2/2 and Phoenix 1/2 placed, and one Phoenix Planet
        /// left, on their second turn: placing it takes them to Match Point.
        /// </summary>
        private static (Game Game, HotSeatSession Session) P0OnePlanetFromMatchPoint()
        {
            var game = GameWhereP0Holds(Lyra, Lyra, Phoenix, Phoenix);
            Place(game, Lyra, StarSystemId.Lyra);
            Place(game, Lyra, StarSystemId.Lyra);
            Place(game, Phoenix, StarSystemId.Phoenix);
            GameAssert.Accepted(game, new EndTurn(P0));
            GameAssert.Accepted(game, new EndTurn(P1));
            return (game, HotSeatSession.Start(game, openHands: true));
        }

        private static void Place(Game game, CardDefinition definition, StarSystemId system) =>
            GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, definition).InstanceId, system));

        private static void PlacePhoenixAndEndTurn(HotSeatSession session, Game game)
        {
            session.DropCard(InHand(game, P0, Phoenix).InstanceId, DropZone.OfPlanetGroup(StarSystemId.Phoenix));
            session.PlaybackFinished();
            session.EndTurn();
        }

        [Test]
        public void AnOpponentReachingMatchPoint_IsAlertedOnce_ToTheViewerWhoSeesTheirTurnEnd()
        {
            var (game, session) = P0OnePlanetFromMatchPoint();
            CollectionAssert.IsEmpty(session.Screen.MatchPointAlerts);

            PlacePhoenixAndEndTurn(session, game);

            Assert.AreEqual(P1, session.Screen.Viewer);
            CollectionAssert.AreEqual(new[] { P0 }, session.Screen.MatchPointAlerts);
            session.PlaybackFinished();
            CollectionAssert.IsEmpty(session.Screen.MatchPointAlerts, "Played alerts are not offered again.");
        }

        [Test]
        public void AnOpponentStayingAtMatchPoint_IsNotAlertedAgain()
        {
            var (game, session) = P0OnePlanetFromMatchPoint();
            PlacePhoenixAndEndTurn(session, game);
            session.PlaybackFinished();

            session.EndTurn();
            session.PlaybackFinished();
            session.EndTurn();

            Assert.AreEqual(P1, session.Screen.Viewer, "P1 watches P0's second turn end with P0 still at Match Point.");
            CollectionAssert.IsEmpty(session.Screen.MatchPointAlerts);
        }

        [Test]
        public void TheViewerReachingMatchPoint_IsNotAnAlert_TheBannerSaysItInstead()
        {
            var (game, session) = P0OnePlanetFromMatchPoint();

            session.DropCard(InHand(game, P0, Phoenix).InstanceId, DropZone.OfPlanetGroup(StarSystemId.Phoenix));

            Assert.IsTrue(session.Screen.ViewerAtMatchPoint);
            CollectionAssert.IsEmpty(session.Screen.MatchPointAlerts);
        }
    }
}
