using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    /// <summary>
    /// The winning hint of the <see cref="HotSeatSession"/>'s Screen Model: at Match Point, the Planet Groups one Planet
    /// short of a Star System that differs from both Complete Systems, and the hand cards the game's rules let complete one.
    /// </summary>
    public class WinningHintSessionTests
    {
        /// <summary>
        /// P0 on their second turn with Complete Lyra and Phoenix, a Draco Planet placed (one of two) and one play left,
        /// holding <paramref name="held"/> and Money.
        /// </summary>
        private static Game AtMatchPointOneDracoShort(CardDefinition held)
        {
            var game = GameWhereP0Holds(Lyra, Lyra, Phoenix, Phoenix, Draco, held, Money1);
            Place(game, Lyra, StarSystemId.Lyra);
            Place(game, Lyra, StarSystemId.Lyra);
            Place(game, Phoenix, StarSystemId.Phoenix);
            GameAssert.Accepted(game, new EndTurn(P0));
            GameAssert.Accepted(game, new EndTurn(P1));
            Place(game, Phoenix, StarSystemId.Phoenix);
            Place(game, Draco, StarSystemId.Draco);
            return game;
        }

        private static void Place(Game game, CardDefinition definition, StarSystemId system) =>
            GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, definition).InstanceId, system));

        private static ScreenModel ScreenOf(Game game) => HotSeatSession.Start(game, openHands: true).Screen;

        [Test]
        public void AtMatchPoint_APlanetOfTheShortSystem_CompletesItsGroup()
        {
            var game = AtMatchPointOneDracoShort(Draco);
            var screen = ScreenOf(game);

            Assert.IsTrue(screen.ViewerAtMatchPoint);
            var hint = screen.WinningHint;
            var group = hint.Groups.Single();
            Assert.AreEqual(StarSystemId.Draco, group.System);
            Assert.AreEqual(StarSystemId.Draco, screen.Floor[group.ColumnIndex].System, "The column index points into the Holo Floor.");
            CollectionAssert.AreEqual(new[] { InHand(game, P0, Draco).InstanceId }, group.CompletingCards.Select(c => c.InstanceId));
            CollectionAssert.AreEqual(new[] { InHand(game, P0, Draco).InstanceId }, hint.CompletingCardIds);
        }

        [Test]
        public void AtMatchPoint_ADualPlanetPrintedWithTheShortSystem_CompletesItsGroup()
        {
            var game = AtMatchPointOneDracoShort(DracoAndromeda);

            var group = ScreenOf(game).WinningHint.Groups.Single();

            Assert.AreEqual(StarSystemId.Draco, group.System);
            Assert.AreEqual(InHand(game, P0, DracoAndromeda).InstanceId, group.CompletingCards.Single().InstanceId);
        }

        [Test]
        public void AtMatchPoint_ARoguePlanet_CompletesAGroupThatHoldsAPlanet()
        {
            var game = AtMatchPointOneDracoShort(Rogue);

            var group = ScreenOf(game).WinningHint.Groups.Single();

            Assert.AreEqual(StarSystemId.Draco, group.System);
            Assert.AreEqual(InHand(game, P0, Rogue).InstanceId, group.CompletingCards.Single().InstanceId);
        }

        [TestCase("orion")]
        [TestCase("money")]
        public void AtMatchPoint_WithNoHandCardThatFits_ThereIsNoHint(string held)
        {
            var game = AtMatchPointOneDracoShort(held == "orion" ? Orion : Money2);

            var screen = ScreenOf(game);

            Assert.IsTrue(screen.ViewerAtMatchPoint);
            Assert.IsFalse(screen.WinningHint.Exists);
            Assert.IsEmpty(screen.WinningHint.Groups);
            Assert.IsEmpty(screen.WinningHint.CompletingCardIds);
        }

        [Test]
        public void WithoutPlaysLeft_ThereIsNoHint()
        {
            var game = AtMatchPointOneDracoShort(Draco);
            GameAssert.Accepted(game, new PlayToVault(P0, InHand(game, P0, Money1).InstanceId));

            Assert.IsFalse(ScreenOf(game).WinningHint.Exists, "A card that cannot be played now is not raised.");
        }

        [Test]
        public void BelowMatchPoint_ThereIsNoHint()
        {
            // Only Lyra is complete; Draco is one short and a second Draco Planet is in hand.
            var game = GameWhereP0Holds(Lyra, Lyra, Draco, Draco);
            Place(game, Lyra, StarSystemId.Lyra);
            Place(game, Lyra, StarSystemId.Lyra);
            Place(game, Draco, StarSystemId.Draco);
            GameAssert.Accepted(game, new EndTurn(P0));
            GameAssert.Accepted(game, new EndTurn(P1));

            var screen = ScreenOf(game);

            Assert.IsFalse(screen.ViewerAtMatchPoint);
            Assert.IsTrue(screen.Hand.Any(c => c.Definition == Draco));
            Assert.IsFalse(screen.WinningHint.Exists);
        }

        [Test]
        public void AGroupOfAStarSystemAlreadyComplete_DoesNotWin_SoThereIsNoHint()
        {
            // Complete Lyra and Phoenix, then a second Lyra group one short with a Lyra Planet in hand.
            var game = GameWhereP0Holds(Lyra, Lyra, Phoenix, Phoenix, Lyra, Lyra, Money1);
            Place(game, Lyra, StarSystemId.Lyra);
            Place(game, Lyra, StarSystemId.Lyra);
            Place(game, Phoenix, StarSystemId.Phoenix);
            GameAssert.Accepted(game, new EndTurn(P0));
            GameAssert.Accepted(game, new EndTurn(P1));
            Place(game, Phoenix, StarSystemId.Phoenix);
            Place(game, Lyra, StarSystemId.Lyra);

            var screen = ScreenOf(game);

            Assert.IsTrue(screen.ViewerAtMatchPoint);
            Assert.AreEqual(1, screen.Floor.Count(n => n.System == StarSystemId.Lyra && !n.IsComplete));
            Assert.IsTrue(screen.Hand.Any(c => c.Definition == Lyra));
            Assert.IsFalse(screen.WinningHint.Exists);
        }

        [Test]
        public void TheBanner_SaysOnePlanetFromVictory_OnlyWhileAWinningGroupExists()
        {
            Assert.AreEqual("One Planet from victory", Prompts.OnePlanetFromVictory);
            Assert.AreEqual(Prompts.OnePlanetFromVictory, ScreenOf(AtMatchPointOneDracoShort(Draco)).Prompt);
            Assert.AreEqual(Prompts.OneSystemFromVictory, ScreenOf(AtMatchPointOneDracoShort(Orion)).Prompt);
        }

        [Test]
        public void TheHint_IsHiddenDuringHandoff()
        {
            var handoff = HotSeatSession.Start(AtMatchPointOneDracoShort(Draco), openHands: false).Screen;

            Assert.IsTrue(handoff.ShowsHandoffScreen);
            Assert.IsFalse(handoff.WinningHint.Exists);
        }
    }
}
