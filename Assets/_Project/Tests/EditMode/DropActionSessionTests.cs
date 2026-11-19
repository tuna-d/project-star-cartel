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

        private static DropOffer PlayedPileOffer(HotSeatSession session, CardDefinition definition) =>
            session.Screen.DropZones[Id(session, definition)].SingleOrDefault(o => o.Zone == DropZone.PlayedPile);

        [Test]
        public void WarpJump_ListsItsMenuLabel_AndDropsImmediatelyDrawingTwoCards()
        {
            var session = HotSeatSession.Start(GameWhereP0Holds(WarpJump), openHands: true);
            var id = Id(session, WarpJump);
            var handCount = session.Screen.Hand.Count;
            Assert.IsNotNull(PlayedPileOffer(session, WarpJump));
            Assert.AreEqual("Draw 2 cards", PlayedPileOffer(session, WarpJump).Label);

            session.DropCard(id, DropZone.PlayedPile);

            Assert.IsNull(session.Screen.Confirmation);
            Assert.AreEqual(handCount + 1, session.Screen.Hand.Count);
            Assert.AreEqual(2, session.Screen.View.PlaysLeft);
            Assert.IsTrue(session.Screen.View.PlayedPile.Any(c => c.InstanceId == id));
        }

        [Test]
        public void Bounty_OffersAPlayerChoice_ThenConfirmation_AndCancelLeavesTheCardAndPlays()
        {
            var session = HotSeatSession.Start(GameWhere(new[] { Bounty }, new CardDefinition[0], new CardDefinition[0]), openHands: true);
            var id = Id(session, Bounty);
            Assert.IsNotNull(PlayedPileOffer(session, Bounty));
            Assert.AreEqual("Play Bounty", PlayedPileOffer(session, Bounty).Label);

            session.DropCard(id, DropZone.PlayedPile);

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
        public void CancellingTheBountyPlayerChoice_LeavesTheCardAndPlays()
        {
            var session = HotSeatSession.Start(GameWhere(new[] { Bounty }, new CardDefinition[0], new CardDefinition[0]), openHands: true);
            var id = Id(session, Bounty);

            session.DropCard(id, DropZone.PlayedPile);
            session.Cancel();

            Assert.IsEmpty(session.Screen.SelectablePlayers);
            Assert.IsTrue(session.Screen.Hand.Any(c => c.InstanceId == id));
            Assert.AreEqual(3, session.Screen.View.PlaysLeft);
        }

        [Test]
        public void GalacticGala_DropsIntoTheSameConfirmationAsClickingItsEntry_AndPlaysOnConfirm()
        {
            var clicked = HotSeatSession.Start(GameWhereP0Holds(GalacticGala), openHands: true);
            var dropped = HotSeatSession.Start(GameWhereP0Holds(GalacticGala), openHands: true);
            var id = Id(dropped, GalacticGala);
            Assert.AreEqual("Play Galactic Gala", PlayedPileOffer(dropped, GalacticGala).Label);
            clicked.SelectCard(Id(clicked, GalacticGala));
            clicked.ChoosePlay(clicked.Screen.PlayOptions.ToList().FindIndex(o => o.Kind == PlayKind.Primary));

            dropped.DropCard(id, DropZone.PlayedPile);

            Assert.IsNotNull(dropped.Screen.Confirmation);
            Assert.AreEqual(clicked.Screen.Confirmation, dropped.Screen.Confirmation);
            Assert.AreEqual(3, dropped.Screen.View.PlaysLeft);
            foreach (var session in new[] { clicked, dropped }) session.Confirm();
            Assert.AreEqual(2, dropped.Screen.View.PlaysLeft);
            Assert.IsTrue(dropped.Screen.View.PlayedPile.Any(c => c.InstanceId == id));
            CollectionAssert.AreEqual(clicked.Screen.EventsToPlay.Select(e => e.GetType()), dropped.Screen.EventsToPlay.Select(e => e.GetType()));
        }

        [Test]
        public void UniversalTaxLevy_FollowsTheClickChoices_DoubleTaxAndConfirmation_ToTheSameResult()
        {
            var clicked = HotSeatSession.Start(Scenarios.Find(Scenarios.TaxesToLevy), openHands: true);
            var dropped = HotSeatSession.Start(Scenarios.Find(Scenarios.TaxesToLevy), openHands: true);
            clicked.PlaybackFinished();
            dropped.PlaybackFinished();
            Assert.IsNotNull(PlayedPileOffer(dropped, Universal));
            Assert.AreEqual("Play Universal Tax Levy", PlayedPileOffer(dropped, Universal).Label);
            clicked.SelectCard(Id(clicked, Universal));
            clicked.ChoosePlay(0);
            dropped.DropCard(Id(dropped, Universal), DropZone.PlayedPile);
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

            CollectionAssert.AreEqual(clicked.Screen.View.PlayedPile.Select(c => c.InstanceId), dropped.Screen.View.PlayedPile.Select(c => c.InstanceId));
            CollectionAssert.AreEqual(clicked.Screen.EventsToPlay.Select(e => e.GetType()), dropped.Screen.EventsToPlay.Select(e => e.GetType()));
            Assert.AreEqual(1, dropped.Screen.View.PlaysLeft);
        }

        [Test]
        public void AnAddOnWithAPlacement_OffersNoPlayedPileDrop()
        {
            var session = HotSeatSession.Start(Scenarios.Find(Scenarios.PlanetsToTake), openHands: true);
            session.PlaybackFinished();
            Assert.IsNull(PlayedPileOffer(session, SpaceStation));
        }

        [Test]
        public void RegionalTaxLevy_KeepsDoubleTaxAndConfirmation_EvenWithOnlyOneStarSystem()
        {
            var game = GameWhereP0Holds(Draco, Regional, DoubleTax);
            GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, Draco).InstanceId, StarSystemId.Draco));
            var session = HotSeatSession.Start(game, openHands: true);

            session.DropCard(Id(session, Regional), DropZone.PlayedPile);

            StringAssert.Contains("Draco Tax", session.Screen.Confirmation);
            session.ToggleCard(Id(session, DoubleTax));
            StringAssert.Contains("doubled", session.Screen.Confirmation);
            session.Cancel();
            Assert.AreEqual(2, session.Screen.View.PlaysLeft);
            Assert.IsTrue(session.Screen.Hand.Any(c => c.Definition.Id == Regional.Id));
        }

        [Test]
        public void CardsWithNoPlayToMake_OfferNoPlayedPileDrop()
        {
            var session = HotSeatSession.Start(GameWhereP0Holds(Regional, Universal, DoubleTax, RaiseShields, SpaceStation), openHands: true);
            foreach (var definition in new[] { Regional, Universal, DoubleTax, RaiseShields, SpaceStation })
                Assert.IsNull(PlayedPileOffer(session, definition), definition.Id);
        }

        [Test]
        public void SpySatellite_DropsIntoTheSameCardChoicesAndConfirmationAsClicking() =>
            AssertDropMatchesClick(SpySatellite, "Play Spy Satellite");

        [Test]
        public void PlanetSwap_DropsIntoTheSameCardChoicesAndConfirmationAsClicking() =>
            AssertDropMatchesClick(PlanetSwap, "Play Planet Swap");

        [Test]
        public void SystemInvasion_DropsIntoTheSameCardChoicesAndConfirmationAsClicking() =>
            AssertDropMatchesClick(SystemInvasion, "Play System Invasion");

        private static void AssertDropMatchesClick(CardDefinition definition, string expectedLabel)
        {
            var clicked = HotSeatSession.Start(Scenarios.Find(Scenarios.PlanetsToTake), openHands: true);
            var dropped = HotSeatSession.Start(Scenarios.Find(Scenarios.PlanetsToTake), openHands: true);
            clicked.PlaybackFinished();
            dropped.PlaybackFinished();
            Assert.AreEqual(expectedLabel, PlayedPileOffer(dropped, definition).Label);
            clicked.SelectCard(Id(clicked, definition));
            clicked.ChoosePlay(0);
            dropped.DropCard(Id(dropped, definition), DropZone.PlayedPile);
            CollectionAssert.AreEquivalent(clicked.Screen.SelectableCards, dropped.Screen.SelectableCards);
            foreach (var session in new[] { clicked, dropped })
            {
                PickPlanetsOf(session, definition);
                Assert.IsNotNull(session.Screen.Confirmation);
                Assert.AreEqual(3, session.Screen.View.PlaysLeft);
            }
            Assert.AreEqual(clicked.Screen.Confirmation, dropped.Screen.Confirmation);
            foreach (var session in new[] { clicked, dropped }) session.Confirm();
            CollectionAssert.AreEqual(clicked.Screen.EventsToPlay.Select(e => e.GetType()), dropped.Screen.EventsToPlay.Select(e => e.GetType()));
            Assert.AreEqual(2, dropped.Screen.View.PlaysLeft);
            Assert.IsFalse(dropped.Screen.View.Hand.Any(c => c.Definition.Id == definition.Id));
        }

        /// <summary>Picks the Planet to take and, for a Planet Swap, the one to give. A System Invasion has none to pick.</summary>
        private static void PickPlanetsOf(HotSeatSession session, CardDefinition definition)
        {
            if (definition.ActionType == ActionType.SystemInvasion) return;
            session.ClickCard(session.Screen.View.Tables[P1].SelectMany(g => g.Cards).Single(c => c.Definition.Id == Andromeda.Id).InstanceId);
            if (definition.ActionType == ActionType.PlanetSwap)
                session.ClickCard(session.Screen.View.Tables[P0].SelectMany(g => g.Cards).Single(c => c.Definition.Id == Orion.Id).InstanceId);
        }
    }
}
