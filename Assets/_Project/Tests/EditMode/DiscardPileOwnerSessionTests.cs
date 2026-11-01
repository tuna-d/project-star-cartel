using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    /// <summary>Who put the top card of the discard pile there, and the low-deck state, through the <see cref="HotSeatSession"/>.</summary>
    public class DiscardPileOwnerSessionTests
    {
        [Test]
        public void AnEmptyDiscardPile_HasNoTopCardOwner()
        {
            var session = HotSeatSession.Start(GameWhereP0Holds(WarpJump), openHands: true);

            Assert.AreEqual(0, session.Screen.View.DiscardPile.Count);
            Assert.IsNull(session.Screen.DiscardPileTopOwner);
        }

        [Test]
        public void APlayedAction_NamesItsPlayerAsTheTopCardOwner()
        {
            var session = HotSeatSession.Start(GameWhereP0Holds(WarpJump), openHands: true);
            var id = session.Screen.Hand.First(c => c.Definition.Id == WarpJump.Id).InstanceId;

            session.DropCard(id, DropZone.DiscardPile);

            Assert.AreEqual(id, session.Screen.View.DiscardPile.Last().InstanceId);
            Assert.AreEqual(P0, session.Screen.DiscardPileTopOwner);
        }

        [Test]
        public void APlayedTaxLevy_NamesItsPlayerAsTheTopCardOwner()
        {
            var game = GameWhereP0Holds(Draco, Regional);
            GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, Draco).InstanceId, StarSystemId.Draco));
            var session = HotSeatSession.Start(game, openHands: true);
            var levy = session.Screen.Hand.First(c => c.Definition.Id == Regional.Id).InstanceId;
            session.SelectCard(levy);
            session.ChoosePlay(session.Screen.PlayOptions.Select(o => o.Label).ToList().IndexOf("Charge every opponent Tax"));

            session.Confirm();

            Assert.IsTrue(session.Screen.View.DiscardPile.Any(c => c.InstanceId == levy));
            Assert.AreEqual(P0, session.Screen.DiscardPileTopOwner);
        }

        [Test]
        public void ATurnEndDiscard_NamesTheDiscardingPlayer()
        {
            var session = HotSeatSession.Start(2, 7UL, openHands: true, turnTimerSeconds: 60);
            for (var i = 0; i < 2; i++)
            {
                session.PlaybackFinished();
                session.EndTurn();
            }
            session.PlaybackFinished();
            session.TimePassed(60);
            session.PlaybackFinished();
            Assert.AreEqual(DecisionPanel.Discard, session.Screen.Panel);
            Assert.AreEqual(P0, session.Screen.Viewer);
            foreach (var card in session.Screen.View.Hand.Take(2)) session.ClickCard(card.InstanceId);

            session.Confirm();
            session.PlaybackFinished();

            Assert.AreEqual(2, session.Screen.View.DiscardPile.Count);
            Assert.AreEqual(P0, session.Screen.DiscardPileTopOwner);
        }

        [Test]
        public void ThePlayerWhoPlayedLast_OwnsTheTopCard()
        {
            var game = GameWhere(new[] { WarpJump }, new[] { WarpJump });
            // A card in the Vault keeps P0 at seven cards after their Warp Jump, so no discard comes first.
            GameAssert.Accepted(game, new PlayToVault(P0, game.ViewFor(P0).Hand.First(c => c.Definition.Kind == CardKind.Money).InstanceId));
            var session = HotSeatSession.Start(game, openHands: true);
            session.DropCard(session.Screen.Hand.First(c => c.Definition.Id == WarpJump.Id).InstanceId, DropZone.DiscardPile);
            session.PlaybackFinished();
            session.EndTurn();
            session.PlaybackFinished();
            Assert.AreEqual(P1, session.Screen.Viewer);
            Assert.AreEqual(P0, session.Screen.DiscardPileTopOwner, "The next player sees who put the card there.");

            var id = session.Screen.Hand.First(c => c.Definition.Id == WarpJump.Id).InstanceId;
            Assert.IsTrue(session.Screen.DropZones.ContainsKey(id), $"P1 can play it (plays left {session.Screen.View.PlaysLeft}, locked {session.Screen.InputLocked}).");
            session.DropCard(id, DropZone.DiscardPile);

            Assert.AreEqual(id, session.Screen.View.DiscardPile.Last().InstanceId);
            Assert.AreEqual(P1, session.Screen.DiscardPileTopOwner);
        }

        [Test]
        public void ARaiseShieldsPlayedInResponse_NamesTheShieldingPlayerAsTheTopCardOwner()
        {
            var session = HotSeatSession.Start(GameWhere(new[] { Bounty }, new[] { RaiseShields }), openHands: true);
            session.SelectCard(session.Screen.Hand.First(c => c.Definition.Id == Bounty.Id).InstanceId);
            session.ChoosePlay(session.Screen.PlayOptions.Select(o => o.Label).ToList().IndexOf("Charge a player 5<sprite=\"CutGem\" name=\"cut-gem\" tint=1>"));
            session.Confirm();
            session.PlaybackFinished();
            Assert.AreEqual(P1, session.Screen.Viewer);
            var shield = session.Screen.Hand.First(c => c.Definition.ActionType == ActionType.RaiseShields).InstanceId;

            session.RaiseShields();

            Assert.AreEqual(shield, session.Screen.View.DiscardPile.Last().InstanceId, "The Raise Shields lands on the discard pile.");
            Assert.AreEqual(P1, session.Screen.DiscardPileTopOwner);
        }

        [TestCase(22, true)]
        [TestCase(23, true)]
        [TestCase(24, false)]
        [TestCase(40, false)]
        public void TheDeck_IsLowBelowTwelveCards(int deckSize, bool low)
        {
            // deckSize - 12 cards are in the draw pile on P0's first turn.
            var session = HotSeatSession.Start(GameWhereP0Holds(deckSize, Lyra), openHands: true);

            Assert.AreEqual(deckSize - 12, session.Screen.View.DrawPileSize);
            Assert.AreEqual(low, session.Screen.IsDrawPileLow);
        }
    }
}
