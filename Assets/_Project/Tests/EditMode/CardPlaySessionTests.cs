using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    /// <summary>Playing cards into the Vault and onto the Table, and moving Wildcard Planets, through the <see cref="HotSeatSession"/>.</summary>
    public class CardPlaySessionTests
    {
        private static HotSeatSession SessionWhereP0Holds(params CardDefinition[] cards) =>
            HotSeatSession.Start(GameWhereP0Holds(cards), openHands: true);

        private static int IdOf(HotSeatSession session, CardDefinition definition, int skip = 0) =>
            session.Screen.View.Hand.Where(c => c.Definition == definition).Skip(skip).First().InstanceId;

        private static int OnTable(HotSeatSession session, CardDefinition definition) =>
            session.Screen.View.Tables[session.Screen.Viewer].SelectMany(g => g.Cards).First(c => c.Definition == definition).InstanceId;

        private static void Choose(HotSeatSession session, string option) =>
            session.ChoosePlay(session.Screen.PlayOptions.Select(o => o.Label).ToList().IndexOf(option));

        /// <summary>
        /// A session on P0's first turn in which they placed a Draco and an Andromeda Planet, each with room for a Rogue
        /// Planet, and hold a Rogue Planet and <paramref name="more"/>: one play is left.
        /// </summary>
        private static HotSeatSession SessionWhereAPlanetHasRoomForARoguePlanet(params CardDefinition[] more)
        {
            var game = GameWhereP0Holds(new[] { TestGames.Draco, Andromeda, Rogue }.Concat(more).ToArray());
            GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, TestGames.Draco).InstanceId, StarSystemId.Draco));
            GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, Andromeda).InstanceId, StarSystemId.Andromeda));
            return HotSeatSession.Start(game, openHands: true);
        }

        private static PlanetGroup Draco(HotSeatSession session) =>
            session.Screen.View.Tables[P0].Single(g => g.System == StarSystemId.Draco);

        private static int Unassigned(HotSeatSession session) =>
            session.Screen.View.UnassignedRoguePlanets[session.Screen.Viewer].Single().InstanceId;

        [Test]
        public void PlaysLeft_CountsDownToZeroAsHandCardsArePlayed()
        {
            var session = SessionWhereP0Holds(Money3, Money3, Money3);
            Assert.AreEqual(3, session.Screen.View.PlaysLeft);
            for (var left = 2; left >= 0; left--)
            {
                session.ClickCard(IdOf(session, Money3));
                Choose(session, "Put in Vault (3<sprite=\"CutGem\" name=\"cut-gem\" tint=1>)");
                session.PlaybackFinished();

                Assert.AreEqual(left, session.Screen.View.PlaysLeft);
            }
        }

        [Test]
        public void SelectingACard_OpensAMenuOfItsPlays()
        {
            var session = SessionWhereP0Holds(Money3);

            session.SelectCard(IdOf(session, Money3));

            var screen = session.Screen;
            Assert.AreEqual(IdOf(session, Money3), screen.SelectedCard);
            CollectionAssert.AreEqual(new[] { "Put in Vault (3<sprite=\"CutGem\" name=\"cut-gem\" tint=1>)" }, screen.PlayOptions.Select(o => o.Label));
            Assert.IsTrue(screen.CanCancel);
            Assert.IsFalse(screen.CanConfirm);
        }

        [Test]
        public void ClickCard_OnTheirTurn_SelectsTheCard()
        {
            var session = SessionWhereP0Holds(Money3);

            session.ClickCard(IdOf(session, Money3));

            Assert.AreEqual(IdOf(session, Money3), session.Screen.SelectedCard);
            Assert.IsNull(session.Screen.PanelText);
        }

        [Test]
        public void APlanetsMenu_PlacesItInItsStarSystem()
        {
            var session = SessionWhereP0Holds(Lyra);

            session.SelectCard(IdOf(session, Lyra));

            CollectionAssert.AreEqual(new[] { "Place in Lyra" }, session.Screen.PlayOptions.Select(o => o.Label));
        }

        [Test]
        public void ADualPlanetsMenu_OffersBothOfItsStarSystems()
        {
            var session = SessionWhereP0Holds(PhoenixOrion);

            session.SelectCard(IdOf(session, PhoenixOrion));

            CollectionAssert.AreEqual(new[] { "Place in Phoenix", "Place in Orion" }, session.Screen.PlayOptions.Select(o => o.Label));
        }

        [Test]
        public void AnActionCardWithNothingToAimAt_OffersOnlyTheVault()
        {
            var session = SessionWhereP0Holds(SpySatellite);

            session.SelectCard(IdOf(session, SpySatellite));

            CollectionAssert.AreEqual(new[] { "Put in Vault (3<sprite=\"CutGem\" name=\"cut-gem\" tint=1>)" },
                session.Screen.PlayOptions.Where(o => !o.IsLocked).Select(o => o.Label));
        }

        [Test]
        public void PuttingACardInTheVault_PlaysItAndUsesAPlay()
        {
            var session = SessionWhereP0Holds(Money3);
            var id = IdOf(session, Money3);
            session.SelectCard(id);

            Choose(session, "Put in Vault (3<sprite=\"CutGem\" name=\"cut-gem\" tint=1>)");

            var screen = session.Screen;
            Assert.IsNull(screen.Rejection);
            Assert.IsTrue(screen.View.Vaults[P0].Any(c => c.InstanceId == id));
            Assert.IsFalse(screen.View.Hand.Any(c => c.InstanceId == id));
            Assert.AreEqual(CoreInfo.MaxPlaysPerTurn - 1, screen.View.PlaysLeft);
            Assert.AreEqual(id, screen.EventsToPlay.OfType<CardPlayedToVault>().Single().Card.InstanceId);
            Assert.IsNull(screen.SelectedCard);
            Assert.IsEmpty(screen.PlayOptions);
        }

        [Test]
        public void PlacingADualPlanet_PutsItInTheChosenStarSystem()
        {
            var session = SessionWhereP0Holds(PhoenixOrion);
            var id = IdOf(session, PhoenixOrion);
            session.SelectCard(id);

            Choose(session, "Place in Orion");

            var group = session.Screen.View.Tables[P0].Single();
            Assert.AreEqual(StarSystemId.Orion, group.System);
            Assert.AreEqual(id, group.Cards.Single().InstanceId);
            Assert.AreEqual(CoreInfo.MaxPlaysPerTurn - 1, session.Screen.View.PlaysLeft);
        }

        [Test]
        public void PlacingARoguePlanet_HighlightsEveryStarSystemWhereAPlanetHasRoomForIt()
        {
            var session = SessionWhereAPlanetHasRoomForARoguePlanet();
            session.SelectCard(IdOf(session, Rogue));

            Choose(session, "Place in a Star System");

            var screen = session.Screen;
            CollectionAssert.AreEquivalent(new[] { StarSystemId.Draco, StarSystemId.Andromeda }, screen.SelectableSystems);
            Assert.IsFalse(screen.CanSelectUnassigned);
            Assert.IsEmpty(screen.PlayOptions);
            Assert.IsEmpty(screen.SelectableCards);
            Assert.IsFalse(screen.CanConfirm);
            Assert.IsTrue(screen.CanCancel);
            Assert.AreEqual(IdOf(session, Rogue), screen.SelectedCard);
            StringAssert.Contains("Star System", screen.Prompt);
        }

        [Test]
        public void ChoosingAStarSystem_AsksToConfirmThePlay()
        {
            var session = SessionWhereAPlanetHasRoomForARoguePlanet();
            session.SelectCard(IdOf(session, Rogue));
            Choose(session, "Place in a Star System");

            session.SelectSystem(StarSystemId.Draco);

            var screen = session.Screen;
            Assert.AreEqual("Place in Draco", screen.Confirmation);
            Assert.IsTrue(screen.CanConfirm);
            Assert.IsTrue(screen.CanCancel);
            Assert.IsEmpty(screen.SelectableSystems);
            Assert.AreEqual(1, Draco(session).Cards.Count);
        }

        [Test]
        public void Confirming_SubmitsThePlay()
        {
            var session = SessionWhereAPlanetHasRoomForARoguePlanet();
            var id = IdOf(session, Rogue);
            session.SelectCard(id);
            Choose(session, "Place in a Star System");
            session.SelectSystem(StarSystemId.Draco);

            session.Confirm();

            var screen = session.Screen;
            Assert.AreEqual(id, Draco(session).Cards.Last().InstanceId);
            Assert.AreEqual(0, screen.View.PlaysLeft);
            Assert.IsNull(screen.Confirmation);
            Assert.IsNull(screen.SelectedCard);
            Assert.IsFalse(screen.CanConfirm);
        }

        [Test]
        public void Cancelling_AtAnyStep_PlaysNothingAndClosesThePlay()
        {
            var session = SessionWhereAPlanetHasRoomForARoguePlanet();
            var id = IdOf(session, Rogue);

            session.SelectCard(id);
            session.Cancel();
            AssertNothingPlayed();

            session.SelectCard(id);
            Choose(session, "Place in a Star System");
            session.Cancel();
            AssertNothingPlayed();

            session.SelectCard(id);
            Choose(session, "Place in a Star System");
            session.SelectSystem(StarSystemId.Draco);
            session.Cancel();
            AssertNothingPlayed();

            void AssertNothingPlayed()
            {
                var screen = session.Screen;
                Assert.IsNull(screen.SelectedCard);
                Assert.IsEmpty(screen.PlayOptions);
                Assert.IsEmpty(screen.SelectableSystems);
                Assert.IsNull(screen.Confirmation);
                Assert.IsFalse(screen.CanCancel);
                Assert.IsTrue(screen.View.Hand.Any(c => c.InstanceId == id));
                Assert.AreEqual(1, screen.View.PlaysLeft);
                Assert.Contains(id, screen.SelectableCards.ToList());
            }
        }

        [Test]
        public void Misclicks_AreIgnored()
        {
            var session = SessionWhereAPlanetHasRoomForARoguePlanet(Money3);
            var rogue = IdOf(session, Rogue);

            session.SelectCard(9999);
            session.ChoosePlay(0);
            session.SelectSystem(StarSystemId.Lyra);
            session.Confirm();
            Assert.IsNull(session.Screen.SelectedCard);

            session.SelectCard(rogue);
            session.ChoosePlay(5);
            Choose(session, "Place in a Star System");
            session.SelectCard(IdOf(session, Money3));
            session.Confirm();
            Assert.AreEqual(rogue, session.Screen.SelectedCard);
            Assert.IsNotEmpty(session.Screen.SelectableSystems);

            Assert.AreEqual(1, session.Screen.View.PlaysLeft);
            Assert.IsNull(session.Screen.Rejection);
        }

        [Test]
        public void SelectingAnotherCard_WhileTheMenuIsOpen_SwitchesToIt()
        {
            var session = SessionWhereP0Holds(Lyra, Money3);
            session.SelectCard(IdOf(session, Lyra));

            session.SelectCard(IdOf(session, Money3));

            Assert.AreEqual(IdOf(session, Money3), session.Screen.SelectedCard);
            CollectionAssert.AreEqual(new[] { "Put in Vault (3<sprite=\"CutGem\" name=\"cut-gem\" tint=1>)" }, session.Screen.PlayOptions.Select(o => o.Label));
        }

        [Test]
        public void WhileInputIsLocked_CardsCannotBeSelected()
        {
            var session = HotSeatSession.Start(3, 7UL, openHands: true);
            var card = session.Screen.View.Hand[0].InstanceId;

            session.SelectCard(card);

            Assert.IsNull(session.Screen.SelectedCard);
            Assert.IsEmpty(session.Screen.PlayOptions);
        }

        [Test]
        public void AfterThreePlays_NoCardInHandIsSelectable()
        {
            var session = SessionWhereP0Holds(Money1, Money2, Money3);
            foreach (var money in new[] { Money1, Money2, Money3 })
            {
                session.PlaybackFinished();
                session.SelectCard(IdOf(session, money));
                session.ChoosePlay(0);
            }
            session.PlaybackFinished();

            Assert.AreEqual(0, session.Screen.View.PlaysLeft);
            Assert.IsEmpty(session.Screen.SelectableCards);
            Assert.IsTrue(session.Screen.CanEndTurn);
        }

        [Test]
        public void AWildcardPlanetOnTheTable_IsSelectable_ButOtherPlanetsAreNot()
        {
            var session = SessionWhereP0Holds(PhoenixOrion, Orion);
            session.SelectCard(IdOf(session, PhoenixOrion));
            Choose(session, "Place in Orion");
            session.PlaybackFinished();
            session.SelectCard(IdOf(session, Orion));
            Choose(session, "Place in Orion");
            session.PlaybackFinished();

            var selectable = session.Screen.SelectableCards;
            Assert.Contains(OnTable(session, PhoenixOrion), selectable.ToList());
            Assert.IsFalse(selectable.Contains(OnTable(session, Orion)));
        }

        [Test]
        public void SelectingADualPlanetOnTheTable_AsksToConfirmMovingItToItsOtherStarSystem()
        {
            var session = SessionWhereP0Holds(PhoenixOrion);
            session.SelectCard(IdOf(session, PhoenixOrion));
            Choose(session, "Place in Orion");
            session.PlaybackFinished();
            var dual = OnTable(session, PhoenixOrion);

            session.SelectCard(dual);

            var screen = session.Screen;
            Assert.AreEqual(dual, screen.SelectedCard);
            Assert.IsEmpty(screen.PlayOptions);
            Assert.AreEqual("Move to Phoenix", screen.Confirmation);
            Assert.IsTrue(screen.CanConfirm);
        }

        [TestCase(0, "Uses 1 play · 2 plays left after.")]
        [TestCase(1, "Uses 1 play · 1 play left after.")]
        [TestCase(2, "Uses 1 play · 0 plays left after.")]
        public void DualPlanetMove_ExplainsThePlayCostAndBothGroupsBeforeAndAfter(int playsUsed, string cost)
        {
            var game = GameWhereP0Holds(PhoenixOrion, Orion, Phoenix);
            var dual = InHand(game, P0, PhoenixOrion).InstanceId;
            GameAssert.Accepted(game, new PlacePlanet(P0, dual, StarSystemId.Orion));
            GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, Orion).InstanceId, StarSystemId.Orion));
            GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, Phoenix).InstanceId, StarSystemId.Phoenix));
            GameAssert.Accepted(game, new EndTurn(P0, forced: true));
            GameAssert.Accepted(game, new EndTurn(P1, forced: true));
            for (var i = 0; i < playsUsed; i++)
                GameAssert.Accepted(game, new PlayToVault(P0, game.ViewFor(P0).Hand.First().InstanceId));
            var session = HotSeatSession.Start(game, openHands: true);
            session.AutoEndTurn = false;

            session.SelectCard(dual);

            Assert.AreEqual(cost, session.Screen.ConfirmationOutcome);
            Assert.AreEqual("MOVE", session.Screen.ConfirmLabel);
            CollectionAssert.AreEqual(new[] { "Orion 2/4 → 1/4", "Phoenix 1/2 → 2/2" }, session.Screen.ConfirmationGroups.Select(g => g.Text));
            Assert.IsFalse(session.Screen.ConfirmationGroups[0].CompleteAfter);
            Assert.IsTrue(session.Screen.ConfirmationGroups[1].CompleteAfter);
            Assert.AreEqual(3 - playsUsed, session.Screen.View.PlaysLeft);
            session.Confirm();
            Assert.AreEqual(2 - playsUsed, session.Screen.View.PlaysLeft);
            Assert.IsTrue(session.Screen.View.Tables[P0].Single(g => g.System == StarSystemId.Phoenix).IsComplete);
        }

        [Test]
        public void MovingTheOnlyHostPlanet_ShowsTheSourceGroupEmptyWhenItsRogueBecomesUnassigned()
        {
            var game = GameWhereP0Holds(PhoenixOrion, Rogue);
            var dual = InHand(game, P0, PhoenixOrion).InstanceId;
            GameAssert.Accepted(game, new PlacePlanet(P0, dual, StarSystemId.Orion));
            GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, Rogue).InstanceId, StarSystemId.Orion));
            var session = HotSeatSession.Start(game, openHands: true);
            session.SelectCard(dual);

            CollectionAssert.AreEqual(new[] { "Orion 2/4 → 0/4", "Phoenix 0/2 → 1/2" }, session.Screen.ConfirmationGroups.Select(g => g.Text));
        }

        [Test]
        public void MovingAWildcardPlanet_UsesAPlay()
        {
            var session = SessionWhereP0Holds(PhoenixOrion);
            session.SelectCard(IdOf(session, PhoenixOrion));
            Choose(session, "Place in Orion");
            session.PlaybackFinished();
            var dual = OnTable(session, PhoenixOrion);
            session.SelectCard(dual);

            session.Confirm();

            var screen = session.Screen;
            Assert.AreEqual(StarSystemId.Phoenix, screen.View.Tables[P0].Single().System);
            Assert.AreEqual(CoreInfo.MaxPlaysPerTurn - 2, screen.View.PlaysLeft);
            Assert.AreEqual(dual, screen.EventsToPlay.OfType<PlanetMoved>().Single().Card.InstanceId);
        }

        [Test]
        public void SelectingARoguePlanetOnTheTable_OffersTheOtherStarSystemsWithRoomForIt_AndUnassigned()
        {
            // P0 placed a Draco and an Andromeda Planet and a Rogue Planet in Draco on their first turn.
            var game = GameWhereP0Holds(TestGames.Draco, Andromeda, Rogue);
            GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, TestGames.Draco).InstanceId, StarSystemId.Draco));
            GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, Andromeda).InstanceId, StarSystemId.Andromeda));
            var rogue = InHand(game, P0, Rogue).InstanceId;
            GameAssert.Accepted(game, new PlacePlanet(P0, rogue, StarSystemId.Draco));
            GameAssert.Accepted(game, new EndTurn(P0));
            GameAssert.Accepted(game, new EndTurn(P1));
            var session = HotSeatSession.Start(game, openHands: true);

            session.SelectCard(rogue);

            var screen = session.Screen;
            CollectionAssert.AreEquivalent(new[] { StarSystemId.Andromeda }, screen.SelectableSystems);
            Assert.IsTrue(screen.CanSelectUnassigned);
            StringAssert.Contains("unassigned", screen.Prompt);
            session.SelectUnassigned();
            Assert.AreEqual("Make unassigned", session.Screen.Confirmation);
            session.Confirm();
            Assert.AreEqual(rogue, Unassigned(session));
            Assert.AreEqual(1, Draco(session).Cards.Count);
            Assert.AreEqual(CoreInfo.MaxPlaysPerTurn - 1, session.Screen.View.PlaysLeft);
        }

        [Test]
        public void ARoguePlanetWithNoPlanetToJoin_OffersOnlyToLieUnassigned()
        {
            var session = SessionWhereP0Holds(Rogue);
            var rogue = IdOf(session, Rogue);
            session.SelectCard(rogue);

            CollectionAssert.AreEqual(new[] { "Place unassigned" }, session.Screen.PlayOptions.Where(o => !o.IsLocked).Select(o => o.Label));
            Choose(session, "Place unassigned");

            var screen = session.Screen;
            Assert.AreEqual(rogue, Unassigned(session));
            CollectionAssert.IsEmpty(screen.View.Tables[P0]);
            Assert.AreEqual(CoreInfo.MaxPlaysPerTurn - 1, screen.View.PlaysLeft);
            Assert.IsNull(screen.EventsToPlay.OfType<PlanetPlaced>().Single().System);
        }

        [Test]
        public void ARoguePlanetsMenu_OffersUnassignedBeforeTheStarSystems()
        {
            var session = SessionWhereAPlanetHasRoomForARoguePlanet();

            session.SelectCard(IdOf(session, Rogue));

            CollectionAssert.AreEqual(new[] { "Place unassigned", "Place in a Star System" }, session.Screen.PlayOptions.Select(o => o.Label));
        }

        [Test]
        public void APlanetsMenu_OffersToPlaceItOnAnUnassignedRoguePlanet()
        {
            var game = GameWhereP0Holds(Rogue, Orion);
            var rogue = InHand(game, P0, Rogue).InstanceId;
            GameAssert.Accepted(game, new PlacePlanet(P0, rogue, null));
            var session = HotSeatSession.Start(game, openHands: true);
            var orion = IdOf(session, Orion);
            session.SelectCard(orion);

            CollectionAssert.AreEqual(new[] { "Place in Orion", "Place in Orion on an Unassigned Rogue Planet" }, session.Screen.PlayOptions.Select(o => o.Label));
            Choose(session, "Place in Orion on an Unassigned Rogue Planet");

            var group = session.Screen.View.Tables[P0].Single();
            CollectionAssert.AreEqual(new[] { orion, rogue }, group.Cards.Select(c => c.InstanceId));
            CollectionAssert.IsEmpty(session.Screen.View.UnassignedRoguePlanets[P0]);
            Assert.AreEqual(rogue, session.Screen.EventsToPlay.OfType<RoguePlanetAssigned>().Single().Card.InstanceId);
        }

        [Test]
        public void AnUnassignedRoguePlanet_IsSelectable_AndMovesToAStarSystemWithAPlanet()
        {
            var game = GameWhereP0Holds(Rogue, TestGames.Draco);
            var rogue = InHand(game, P0, Rogue).InstanceId;
            GameAssert.Accepted(game, new PlacePlanet(P0, rogue, null));
            GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, TestGames.Draco).InstanceId, StarSystemId.Draco));
            var session = HotSeatSession.Start(game, openHands: true);
            Assert.Contains(rogue, session.Screen.SelectableCards.ToList());

            session.SelectCard(rogue);

            // Draco is the only place to go, so the move only waits to be confirmed.
            Assert.AreEqual("Move to Draco", session.Screen.Confirmation);
            session.Confirm();
            CollectionAssert.Contains(Draco(session).Cards.Select(c => c.InstanceId), rogue);
            CollectionAssert.IsEmpty(session.Screen.View.UnassignedRoguePlanets[P0]);
        }

        [Test]
        public void WildcardPlanets_CannotMoveWithNoPlaysLeft()
        {
            var session = SessionWhereP0Holds(PhoenixOrion, Money1, Money2);
            foreach (var (card, option) in new[] { (PhoenixOrion, "Place in Orion"), (Money1, "Put in Vault (1<sprite=\"CutGem\" name=\"cut-gem\" tint=1>)"), (Money2, "Put in Vault (2<sprite=\"CutGem\" name=\"cut-gem\" tint=1>)") })
            {
                session.SelectCard(IdOf(session, card));
                Choose(session, option);
                session.PlaybackFinished();
            }

            CollectionAssert.IsEmpty(session.Screen.SelectableCards);
            Assert.AreEqual(0, session.Screen.View.PlaysLeft);
        }

        [Test]
        public void EndingTheTurn_ClosesAnOpenMenu()
        {
            var session = SessionWhereP0Holds(Money3);
            session.SelectCard(IdOf(session, Money3));

            session.EndTurn();

            Assert.AreEqual(P1, session.Screen.Viewer);
            Assert.IsNull(session.Screen.SelectedCard);
            Assert.IsEmpty(session.Screen.PlayOptions);
        }
    }
}
