using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    public class DropShieldSessionTests
    {
        private static HotSeatSession BountyOnP1()
        {
            var game = GameWhere(new[] { Bounty, RaiseShields }, new[] { RaiseShields, Money5 });
            // P1 banks Money5, so they have something to pay with and are asked about shields.
            GameAssert.Accepted(game, new EndTurn(P0));
            GameAssert.Accepted(game, new PlayToVault(P1, InHand(game, P1, Money5).InstanceId));
            GameAssert.Accepted(game, new EndTurn(P1));
            GameAssert.Accepted(game, new PlayAction(P0, InHand(game, P0, Bounty).InstanceId, P1));
            return HotSeatSession.Start(game, openHands: true);
        }

        /// <summary>P0, on their second turn, has just played Spy Satellite on P1's Orion Planet (it demands no payment); P1 holds a Raise Shields.</summary>
        private static HotSeatSession SpyOnP1()
        {
            var game = GameWhere(new[] { SpySatellite }, new[] { Orion, RaiseShields });
            GameAssert.Accepted(game, new EndTurn(P0));
            GameAssert.Accepted(game, new PlacePlanet(P1, InHand(game, P1, Orion).InstanceId, StarSystemId.Orion));
            GameAssert.Accepted(game, new EndTurn(P1));
            var orion = game.ViewFor(P0).Tables[P1].Single().Cards.Single();
            GameAssert.Accepted(game, new PlaySpySatellite(P0, InHand(game, P0, SpySatellite).InstanceId, orion.InstanceId));
            return HotSeatSession.Start(game, openHands: true);
        }

        private static int ShieldId(HotSeatSession session) =>
            session.Screen.Hand.First(c => c.Definition.ActionType == ActionType.RaiseShields).InstanceId;

        [Test]
        public void InTheShieldsWindow_RaiseShieldsListsPlayedPile_AndADropMatchesTheButton()
        {
            var clicked = SpyOnP1();
            var dropped = SpyOnP1();
            Assert.AreEqual(DecisionPanel.Shields, dropped.Screen.Panel);
            var id = ShieldId(dropped);
            Assert.IsTrue(dropped.Screen.DropZones.ContainsKey(id));
            var offer = dropped.Screen.DropZones[id].Single();
            Assert.AreEqual(DropZone.PlayedPile, offer.Zone);
            Assert.AreEqual("Raise Shields", offer.Label);

            clicked.RaiseShields();
            dropped.DropCard(id, DropZone.PlayedPile);

            CollectionAssert.AreEqual(clicked.Screen.EventsToPlay.Select(e => e.GetType()), dropped.Screen.EventsToPlay.Select(e => e.GetType()));
            Assert.AreEqual(P1, dropped.Screen.EventsToPlay.OfType<ShieldsRaised>().Single().Player);
            Assert.IsTrue(dropped.Screen.View.PlayedPile.Any(c => c.InstanceId == id));
        }

        [Test]
        public void BesideAPayment_TheHandShieldStillListsPlayedPile_AndDroppingMatchesTheButton()
        {
            var clicked = BountyOnP1();
            var dropped = BountyOnP1();
            Assert.AreEqual(DecisionPanel.Payment, dropped.Screen.Panel);
            var id = ShieldId(dropped);
            Assert.AreEqual("Raise Shields", dropped.Screen.DropZones[id].Single(o => o.Zone == DropZone.PlayedPile).Label);

            clicked.RaiseShields();
            dropped.DropCard(id, DropZone.PlayedPile);

            CollectionAssert.AreEqual(clicked.Screen.EventsToPlay.Select(e => e.GetType()), dropped.Screen.EventsToPlay.Select(e => e.GetType()));
            Assert.AreEqual(P1, dropped.Screen.EventsToPlay.OfType<ShieldsRaised>().Single().Player);
        }

        [Test]
        public void OnTheActivePlayersShieldChain_DroppingRestoresTheAction_UsingOnePlay()
        {
            var clicked = BountyOnP1();
            var dropped = BountyOnP1();
            foreach (var session in new[] { clicked, dropped })
            {
                session.RaiseShields();
                session.PlaybackFinished();
                Assert.AreEqual(P0, session.Screen.Viewer);
                Assert.IsTrue(session.Screen.CanRaiseShields);
            }
            var id = ShieldId(dropped);
            Assert.AreEqual(DropZone.PlayedPile, dropped.Screen.DropZones[id].Single().Zone);

            clicked.RaiseShields();
            dropped.DropCard(id, DropZone.PlayedPile);

            Assert.AreEqual(1, dropped.Screen.View.PlaysLeft);
            Assert.AreEqual(P0, dropped.Screen.EventsToPlay.OfType<ShieldsRaised>().Single().Player);
            CollectionAssert.AreEqual(clicked.Screen.EventsToPlay.Select(e => e.GetType()), dropped.Screen.EventsToPlay.Select(e => e.GetType()));
        }

        [Test]
        public void WhenShieldsAreUnavailable_TheHandShieldHasNoPlayedPileOffer_AndDroppingDoesNothing()
        {
            var session = HotSeatSession.Start(GameWhereP0Holds(RaiseShields), openHands: true);
            var id = ShieldId(session);
            Assert.IsFalse(session.Screen.CanRaiseShields);
            Assert.IsFalse(session.Screen.DropZones[id].Any(o => o.Zone == DropZone.PlayedPile));
            var screen = session.Screen;

            session.DropCard(id, DropZone.PlayedPile);

            Assert.AreSame(screen, session.Screen);
        }

        [Test]
        public void WhileShieldEventsPlay_AnotherShieldDropIsIgnored()
        {
            var session = BountyOnP1();
            session.DropCard(ShieldId(session), DropZone.PlayedPile);
            var screen = session.Screen;
            Assert.IsTrue(screen.InputLocked);
            Assert.IsEmpty(screen.DropZones);

            session.DropCard(ShieldId(session), DropZone.PlayedPile);

            Assert.AreSame(screen, session.Screen);
        }
    }
}
