using NUnit.Framework;
using StarCartel.GameCore;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    /// <summary>
    /// What the game says about the Planet Groups whose next Planet wins it, and about Match Point (two counted Complete
    /// Systems).
    /// </summary>
    public class WinningGroupTests
    {
        private static void Place(Game game, CardDefinition definition, StarSystemId system) =>
            GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, definition).InstanceId, system));

        private static void PassToP0sSecondTurn(Game game)
        {
            GameAssert.Accepted(game, new EndTurn(P0));
            GameAssert.Accepted(game, new EndTurn(P1));
        }

        /// <summary>P0 holds Complete Lyra and Phoenix, with <paramref name="extra"/> placed on their second turn.</summary>
        private static Game AtMatchPoint(params CardDefinition[] extra)
        {
            var hand = new System.Collections.Generic.List<CardDefinition> { Lyra, Lyra, Phoenix, Phoenix };
            hand.AddRange(extra);
            var game = GameWhereP0Holds(hand.ToArray());
            Place(game, Lyra, StarSystemId.Lyra);
            Place(game, Lyra, StarSystemId.Lyra);
            Place(game, Phoenix, StarSystemId.Phoenix);
            PassToP0sSecondTurn(game);
            Place(game, Phoenix, StarSystemId.Phoenix);
            return game;
        }

        [Test]
        public void MatchPoint_IsOneCompleteSystemShortOfWinning()
        {
            Assert.IsFalse(CoreInfo.IsMatchPoint(CoreInfo.CompleteSystemsToWin - 2));
            Assert.IsTrue(CoreInfo.IsMatchPoint(CoreInfo.CompleteSystemsToWin - 1));
            Assert.IsFalse(CoreInfo.IsMatchPoint(CoreInfo.CompleteSystemsToWin));
        }

        [Test]
        public void AViewer_WithTwoCountedCompleteSystems_IsAtMatchPoint()
        {
            var game = AtMatchPoint();

            Assert.IsTrue(game.ViewFor(P0).IsAtMatchPoint(P0));
            Assert.IsFalse(game.ViewFor(P0).IsAtMatchPoint(P1));
        }

        [Test]
        public void AtMatchPoint_AGroupOneShortOfADifferentSystem_WinsWithItsNextPlanet()
        {
            var game = AtMatchPoint(Draco, Draco);
            Place(game, Draco, StarSystemId.Draco);

            var view = game.ViewFor(P0);
            var winning = view.WinningGroupIndexes(P0);

            Assert.AreEqual(1, winning.Count);
            Assert.AreEqual(StarSystemId.Draco, view.Tables[P0][winning[0]].System);
        }

        [Test]
        public void ASecondGroupOfAHeldSystem_DoesNotWin()
        {
            var game = AtMatchPoint(Lyra, Lyra);
            Place(game, Lyra, StarSystemId.Lyra);

            Assert.IsEmpty(game.ViewFor(P0).WinningGroupIndexes(P0));
        }

        [Test]
        public void BelowMatchPoint_NoGroupWins()
        {
            var game = GameWhereP0Holds(Lyra, Lyra, Draco);
            Place(game, Lyra, StarSystemId.Lyra);
            Place(game, Lyra, StarSystemId.Lyra);
            Place(game, Draco, StarSystemId.Draco);

            Assert.IsEmpty(game.ViewFor(P0).WinningGroupIndexes(P0));
        }
    }
}
