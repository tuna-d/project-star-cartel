using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    public class DropActionSessionTests
    {
        private static int Id(HotSeatSession session, CardDefinition definition) =>
            session.Screen.Hand.First(c => c.Definition.Id == definition.Id).InstanceId;

        private static DropOffer DiscardOffer(HotSeatSession session, CardDefinition definition) =>
            session.Screen.DropZones[Id(session, definition)].SingleOrDefault(o => o.Zone == DropZone.DiscardPile);

        [Test]
        public void WarpJump_ListsItsMenuLabel_AndDropsImmediatelyDrawingTwoCards()
        {
            var session = HotSeatSession.Start(GameWhereP0Holds(WarpJump), openHands: true);
            var id = Id(session, WarpJump);
            var handCount = session.Screen.Hand.Count;
            Assert.IsNotNull(DiscardOffer(session, WarpJump));
            Assert.AreEqual("Draw 2 cards", DiscardOffer(session, WarpJump).Label);

            session.DropCard(id, DropZone.DiscardPile);

            Assert.IsNull(session.Screen.Confirmation);
            Assert.AreEqual(handCount + 1, session.Screen.Hand.Count);
            Assert.AreEqual(2, session.Screen.View.PlaysLeft);
            Assert.IsTrue(session.Screen.View.DiscardPile.Any(c => c.InstanceId == id));
        }

        [Test]
        public void Bounty_OffersAPlayerChoice_ThenConfirmation_AndCancelLeavesTheCardAndPlays()
        {
            var session = HotSeatSession.Start(GameWhere(new[] { Bounty }, new CardDefinition[0], new CardDefinition[0]), openHands: true);
            var id = Id(session, Bounty);
            Assert.IsNotNull(DiscardOffer(session, Bounty));
            Assert.AreEqual("Play Bounty", DiscardOffer(session, Bounty).Label);

            session.DropCard(id, DropZone.DiscardPile);

            CollectionAssert.AreEquivalent(new[] { P1, P2 }, session.Screen.SelectablePlayers);
            session.SelectPlayer(P2);
            StringAssert.StartsWith("Charge Player 3 5", session.Screen.Confirmation);
            Assert.AreEqual(3, session.Screen.View.PlaysLeft);
            session.Cancel();
            Assert.IsNull(session.Screen.Confirmation);
            Assert.IsTrue(session.Screen.Hand.Any(c => c.InstanceId == id));
            Assert.AreEqual(3, session.Screen.View.PlaysLeft);
        }

        [Test]
        public void GalacticGala_ListsItsCertainMenuLabel_ButWaitsForConfirmation()
        {
            var session = HotSeatSession.Start(GameWhereP0Holds(GalacticGala), openHands: true);
            var id = Id(session, GalacticGala);
            session.SelectCard(id);
            var label = session.Screen.PlayOptions.First(o => o.Kind == PlayKind.Primary).Label;
            session.Cancel();
            Assert.AreEqual(label, DiscardOffer(session, GalacticGala).Label);

            session.DropCard(id, DropZone.DiscardPile);

            Assert.AreEqual(label, session.Screen.Confirmation);
            Assert.IsTrue(session.Screen.Hand.Any(c => c.InstanceId == id));
            Assert.AreEqual(3, session.Screen.View.PlaysLeft);
            session.Confirm();
            Assert.AreEqual(2, session.Screen.View.PlaysLeft);
            Assert.IsTrue(session.Screen.View.DiscardPile.Any(c => c.InstanceId == id));
        }

        [Test]
        public void UniversalTaxLevy_FollowsTheClickChoices_DoubleTaxAndConfirmation_ToTheSameResult()
        {
            var clicked = HotSeatSession.Start(Scenarios.Find(Scenarios.TaxesToLevy), openHands: true);
            var dropped = HotSeatSession.Start(Scenarios.Find(Scenarios.TaxesToLevy), openHands: true);
            clicked.PlaybackFinished();
            dropped.PlaybackFinished();
            Assert.IsNotNull(DiscardOffer(dropped, Universal));
            Assert.AreEqual("Play Universal Tax Levy", DiscardOffer(dropped, Universal).Label);
            clicked.SelectCard(Id(clicked, Universal));
            clicked.ChoosePlay(0);
            dropped.DropCard(Id(dropped, Universal), DropZone.DiscardPile);
            CollectionAssert.AreEquivalent(clicked.Screen.SelectableSystems, dropped.Screen.SelectableSystems);

            foreach (var session in new[] { clicked, dropped })
            {
                session.SelectSystem(StarSystemId.Draco);
                CollectionAssert.AreEquivalent(new[] { P1, P2 }, session.Screen.SelectablePlayers);
                session.SelectPlayer(P1);
                Assert.IsNotNull(session.Screen.Confirmation);
                session.ToggleCard(Id(session, DoubleTax));
                StringAssert.Contains("doubled", session.Screen.Confirmation);
                Assert.AreEqual(3, session.Screen.View.PlaysLeft);
                session.Confirm();
            }

            CollectionAssert.AreEqual(clicked.Screen.View.DiscardPile.Select(c => c.InstanceId), dropped.Screen.View.DiscardPile.Select(c => c.InstanceId));
            CollectionAssert.AreEqual(clicked.Screen.EventsToPlay.Select(e => e.GetType()), dropped.Screen.EventsToPlay.Select(e => e.GetType()));
            Assert.AreEqual(1, dropped.Screen.View.PlaysLeft);
        }

        [Test]
        public void AnAddOnWithAPlacement_AlsoListsTheDiscardPile_AndPlacesWithoutConfirmation()
        {
            var session = HotSeatSession.Start(Scenarios.Find(Scenarios.PlanetsToTake), openHands: true);
            session.PlaybackFinished();
            Assert.IsNotNull(DiscardOffer(session, SpaceStation));
            Assert.AreEqual("Place on Lyra", DiscardOffer(session, SpaceStation).Label);

            session.DropCard(Id(session, SpaceStation), DropZone.DiscardPile);

            Assert.IsNull(session.Screen.Confirmation);
            Assert.IsNotNull(session.Screen.View.Tables[P0].Single(g => g.System == StarSystemId.Lyra).SpaceStation);
            Assert.AreEqual(2, session.Screen.View.PlaysLeft);
        }

        [Test]
        public void RegionalTaxLevy_KeepsDoubleTaxAndConfirmation_EvenWithOnlyOneStarSystem()
        {
            var game = GameWhereP0Holds(Draco, Regional, DoubleTax);
            GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, Draco).InstanceId, StarSystemId.Draco));
            var session = HotSeatSession.Start(game, openHands: true);

            session.DropCard(Id(session, Regional), DropZone.DiscardPile);

            StringAssert.Contains("Draco Tax", session.Screen.Confirmation);
            session.ToggleCard(Id(session, DoubleTax));
            StringAssert.Contains("doubled", session.Screen.Confirmation);
            session.Cancel();
            Assert.AreEqual(2, session.Screen.View.PlaysLeft);
            Assert.IsTrue(session.Screen.Hand.Any(c => c.Definition.Id == Regional.Id));
        }

        [Test]
        public void CardsWithNoStandalonePlay_OfferNoDiscardDrop()
        {
            var session = HotSeatSession.Start(GameWhereP0Holds(Regional, Universal, DoubleTax, RaiseShields, SpaceStation, SpySatellite, SystemInvasion), openHands: true);
            foreach (var definition in new[] { Regional, Universal, DoubleTax, RaiseShields, SpaceStation, SpySatellite, SystemInvasion })
                Assert.IsNull(DiscardOffer(session, definition), definition.Id);
        }

        [Test]
        public void PlanetActions_DropIntoTheSameCardChoicesAndConfirmationAsClicking()
        {
            foreach (var (definition, expectedLabel) in new[]
            {
                (SpySatellite, "Play Spy Satellite"),
                (PlanetSwap, "Play Planet Swap"),
                (SystemInvasion, "Play System Invasion"),
            })
            {
                var clicked = HotSeatSession.Start(Scenarios.Find(Scenarios.PlanetsToTake), openHands: true);
                var dropped = HotSeatSession.Start(Scenarios.Find(Scenarios.PlanetsToTake), openHands: true);
                clicked.PlaybackFinished();
                dropped.PlaybackFinished();
                Assert.AreEqual(expectedLabel, DiscardOffer(dropped, definition).Label);
                clicked.SelectCard(Id(clicked, definition));
                clicked.ChoosePlay(0);
                dropped.DropCard(Id(dropped, definition), DropZone.DiscardPile);
                CollectionAssert.AreEquivalent(clicked.Screen.SelectableCards, dropped.Screen.SelectableCards);
                foreach (var session in new[] { clicked, dropped })
                {
                    if (definition.ActionType != ActionType.SystemInvasion)
                    {
                        var taken = session.Screen.View.Tables[P1].SelectMany(g => g.Cards)
                            .Single(c => c.Definition.Id == Andromeda.Id).InstanceId;
                        session.ClickCard(taken);
                        if (definition.ActionType == ActionType.PlanetSwap)
                        {
                            var given = session.Screen.View.Tables[P0].SelectMany(g => g.Cards)
                                .Single(c => c.Definition.Id == Orion.Id).InstanceId;
                            session.ClickCard(given);
                        }
                    }
                    Assert.IsNotNull(session.Screen.Confirmation);
                    Assert.AreEqual(3, session.Screen.View.PlaysLeft);
                }
                Assert.AreEqual(clicked.Screen.Confirmation, dropped.Screen.Confirmation);
                foreach (var session in new[] { clicked, dropped }) session.Confirm();
                CollectionAssert.AreEqual(clicked.Screen.EventsToPlay.Select(e => e.GetType()), dropped.Screen.EventsToPlay.Select(e => e.GetType()));
                Assert.AreEqual(2, dropped.Screen.View.PlaysLeft);
                Assert.IsFalse(dropped.Screen.View.Hand.Any(c => c.Definition.Id == definition.Id));
            }
        }
    }
}
