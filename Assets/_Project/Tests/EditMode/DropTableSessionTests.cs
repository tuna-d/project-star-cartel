using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    /// <summary>Dragging a Planet or add-on from the hand onto the viewer's Table, a Planet Group or an Unassigned Rogue Planet.</summary>
    public class DropTableSessionTests
    {
        private static Game GameWhereP0Placed(CardDefinition[] hand, params (CardDefinition Card, StarSystemId? System)[] placed)
        {
            var game = GameWhereP0Holds(hand);
            foreach (var (card, system) in placed)
                GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, card).InstanceId, system));
            return game;
        }

        private static void NextTurnOfP0(Game game)
        {
            GameAssert.Accepted(game, new EndTurn(P0));
            GameAssert.Accepted(game, new EndTurn(P1));
        }

        private static HotSeatSession Open(Game game) => HotSeatSession.Start(game, openHands: true);

        private static int IdOf(HotSeatSession session, CardDefinition definition) =>
            session.Screen.View.Hand.First(c => c.Definition == definition).InstanceId;

        private static string[] OffersOf(HotSeatSession session, int cardId) =>
            session.Screen.DropZones.TryGetValue(cardId, out var offers)
                ? offers.Where(o => o.Zone.Kind != DropZoneKind.Vault).Select(o => $"{o.Zone}: {o.Label}").ToArray()
                : new string[0];

        private static PlanetGroup[] Groups(HotSeatSession session, StarSystemId system) =>
            session.Screen.View.Tables[P0].Where(g => g.System == system).ToArray();

        private static void Choose(HotSeatSession session, string option) =>
            session.ChoosePlay(session.Screen.PlayOptions.Select(o => o.Label).ToList().IndexOf(option));

        private static void AssertPlayedAtOnce(HotSeatSession session, int cardId, int playsBefore)
        {
            var screen = session.Screen;
            Assert.IsNull(screen.Confirmation);
            Assert.IsNull(screen.SelectedCard);
            Assert.IsEmpty(screen.SelectableSystems);
            Assert.AreEqual(playsBefore - 1, screen.View.PlaysLeft);
            CollectionAssert.DoesNotContain(screen.Hand.Select(c => c.InstanceId), cardId);
        }

        [Test]
        public void APlanetOfOneStarSystem_ListsTheTable_WithThePlayMenusLabel()
        {
            var session = Open(GameWhereP0Holds(Draco, Money3));

            CollectionAssert.AreEqual(new[] { "Table: Place in Draco" }, OffersOf(session, IdOf(session, Draco)));
        }

        [Test]
        public void APlanetOfOneStarSystem_ListsThePlanetGroupItJoins_ThenTheTable()
        {
            var session = Open(GameWhereP0Placed(new[] { Draco, Draco }, (Draco, StarSystemId.Draco)));

            CollectionAssert.AreEqual(new[] { "PlanetGroup(Draco, 0): Place in Draco", "Table: Place in Draco" },
                OffersOf(session, IdOf(session, Draco)));
        }

        [Test]
        public void APlanetOfOneStarSystem_WhoseGroupIsComplete_ListsTheTableAlone_ToStartANewGroup()
        {
            var game = GameWhereP0Placed(new[] { Lyra, Lyra, Lyra },
                (Lyra, StarSystemId.Lyra), (Lyra, StarSystemId.Lyra));
            var session = Open(game);
            Assert.IsTrue(Groups(session, StarSystemId.Lyra).Single().IsComplete);

            CollectionAssert.AreEqual(new[] { "Table: Place in Lyra" }, OffersOf(session, IdOf(session, Lyra)));
        }

        [Test]
        public void ADualPlanet_WithNoPlanetGroupItFits_ListsTheTableAlone_SoTheWholeRailCanTakeIt()
        {
            var session = Open(GameWhereP0Placed(new[] { Lyra, PhoenixOrion }, (Lyra, StarSystemId.Lyra)));

            CollectionAssert.AreEqual(new[] { "Table: Place Dual Planet" }, OffersOf(session, IdOf(session, PhoenixOrion)));
        }

        [Test]
        public void DroppingAPlanetOfOneStarSystemOnTheTable_PlacesItAtOnce_LikeClickingItsEntry()
        {
            var clicked = Open(GameWhereP0Placed(new[] { Draco, Draco }, (Draco, StarSystemId.Draco)));
            var dropped = Open(GameWhereP0Placed(new[] { Draco, Draco }, (Draco, StarSystemId.Draco)));
            var id = IdOf(dropped, Draco);
            var plays = dropped.Screen.View.PlaysLeft;

            clicked.SelectCard(id);
            Choose(clicked, "Place in Draco");
            dropped.DropCard(id, DropZone.Table);

            AssertPlayedAtOnce(dropped, id, plays);
            Assert.AreEqual(2, Groups(dropped, StarSystemId.Draco).Single().Cards.Count);
            CollectionAssert.AreEqual(clicked.Screen.EventsToPlay.Select(e => e.GetType()), dropped.Screen.EventsToPlay.Select(e => e.GetType()));
            CollectionAssert.AreEqual(Groups(clicked, StarSystemId.Draco).Single().Cards.Select(c => c.InstanceId),
                Groups(dropped, StarSystemId.Draco).Single().Cards.Select(c => c.InstanceId));
        }

        [Test]
        public void ADualPlanet_ListsThePlanetGroupsItFits_ThenTheTable()
        {
            var session = Open(GameWhereP0Placed(new[] { Phoenix, PhoenixOrion }, (Phoenix, StarSystemId.Phoenix)));

            CollectionAssert.AreEqual(new[] { "PlanetGroup(Phoenix, 0): Place in Phoenix", "Table: Place Dual Planet" },
                OffersOf(session, IdOf(session, PhoenixOrion)));
        }

        [Test]
        public void DroppingADualPlanetOnAPlanetGroupItFits_PlacesItInThatStarSystemAtOnce_LikeClickingItsEntry()
        {
            var clicked = Open(GameWhereP0Placed(new[] { Phoenix, PhoenixOrion }, (Phoenix, StarSystemId.Phoenix)));
            var dropped = Open(GameWhereP0Placed(new[] { Phoenix, PhoenixOrion }, (Phoenix, StarSystemId.Phoenix)));
            var id = IdOf(dropped, PhoenixOrion);
            var plays = dropped.Screen.View.PlaysLeft;

            clicked.SelectCard(id);
            Choose(clicked, "Place in Phoenix");
            dropped.DropCard(id, DropZone.OfPlanetGroup(StarSystemId.Phoenix));

            AssertPlayedAtOnce(dropped, id, plays);
            CollectionAssert.AreEqual(Groups(clicked, StarSystemId.Phoenix).Single().Cards.Select(c => c.InstanceId),
                Groups(dropped, StarSystemId.Phoenix).Single().Cards.Select(c => c.InstanceId));
            CollectionAssert.AreEqual(clicked.Screen.EventsToPlay.Select(e => e.GetType()), dropped.Screen.EventsToPlay.Select(e => e.GetType()));
        }

        [Test]
        public void DroppingADualPlanetOnTheTable_OpensTheStarSystemChoice_AndCancelLeavesItInTheHand()
        {
            var session = Open(GameWhereP0Placed(new[] { Phoenix, PhoenixOrion }, (Phoenix, StarSystemId.Phoenix)));
            var id = IdOf(session, PhoenixOrion);
            var plays = session.Screen.View.PlaysLeft;

            session.DropCard(id, DropZone.Table);

            var screen = session.Screen;
            CollectionAssert.AreEquivalent(new[] { StarSystemId.Phoenix, StarSystemId.Orion }, screen.SelectableSystems);
            Assert.AreEqual(id, screen.SelectedCard);
            Assert.IsNull(screen.Confirmation);
            Assert.IsTrue(screen.CanCancel);
            Assert.AreEqual(plays, screen.View.PlaysLeft);

            session.Cancel();

            Assert.IsNull(session.Screen.SelectedCard);
            Assert.IsEmpty(session.Screen.SelectableSystems);
            Assert.AreEqual(plays, session.Screen.View.PlaysLeft);
            CollectionAssert.Contains(session.Screen.Hand.Select(c => c.InstanceId), id);
        }

        [Test]
        public void ChoosingAStarSystemAfterADropOnTheTable_PlacesTheDualPlanetThere()
        {
            var session = Open(GameWhereP0Placed(new[] { Phoenix, PhoenixOrion }, (Phoenix, StarSystemId.Phoenix)));
            var id = IdOf(session, PhoenixOrion);
            session.DropCard(id, DropZone.Table);

            session.SelectSystem(StarSystemId.Orion);

            Assert.AreEqual(id, Groups(session, StarSystemId.Orion).Single().Cards.Single().InstanceId);
            Assert.IsNull(session.Screen.Confirmation);
            Assert.IsNull(session.Screen.SelectedCard);
            Assert.AreEqual(CoreInfo.MaxPlaysPerTurn - 2, session.Screen.View.PlaysLeft);
        }

        [Test]
        public void ADualPlanet_DoesNotListACompleteSystemOfItsStarSystem()
        {
            var session = Open(GameWhereP0Placed(new[] { Phoenix, Phoenix, PhoenixOrion }, (Phoenix, StarSystemId.Phoenix), (Phoenix, StarSystemId.Phoenix)));

            CollectionAssert.AreEqual(new[] { "Table: Place Dual Planet" }, OffersOf(session, IdOf(session, PhoenixOrion)));
        }

        [Test]
        public void ADualPlanet_ListsTheSecondPlanetGroupOfAStarSystem_WhenTheFirstIsComplete()
        {
            var game = GameWhereP0Placed(new[] { Lyra, Lyra, Lyra, CygnusLyra },
                (Lyra, StarSystemId.Lyra), (Lyra, StarSystemId.Lyra), (Lyra, StarSystemId.Lyra));
            NextTurnOfP0(game);
            var session = Open(game);
            var id = IdOf(session, CygnusLyra);
            Assert.AreEqual(2, Groups(session, StarSystemId.Lyra).Length);

            CollectionAssert.AreEqual(new[] { "PlanetGroup(Lyra, 1): Place in Lyra", "Table: Place Dual Planet" }, OffersOf(session, id));
            session.DropCard(id, DropZone.OfPlanetGroup(StarSystemId.Lyra, 1));

            Assert.AreEqual(2, Groups(session, StarSystemId.Lyra)[1].Cards.Count);
            Assert.AreEqual(2, Groups(session, StarSystemId.Lyra)[0].Cards.Count);
        }

        [Test]
        public void ARoguePlanet_ListsThePlanetGroupsItCanJoin_ThenTheTableAsAChoice()
        {
            var session = Open(GameWhereP0Placed(new[] { Draco, Andromeda, Rogue }, (Draco, StarSystemId.Draco), (Andromeda, StarSystemId.Andromeda)));

            var offers = OffersOf(session, IdOf(session, Rogue));

            CollectionAssert.AreEquivalent(new[] { "PlanetGroup(Draco, 0): Place in Draco", "PlanetGroup(Andromeda, 0): Place in Andromeda", "Table: Place Rogue Planet" }, offers);
            Assert.AreEqual("Table: Place Rogue Planet", offers.Last());
        }

        [Test]
        public void DroppingARoguePlanetOnAPlanetGroup_PlacesItThereAtOnce_LikeClickingItsEntry()
        {
            var clicked = Open(GameWhereP0Placed(new[] { Draco, Andromeda, Rogue }, (Draco, StarSystemId.Draco), (Andromeda, StarSystemId.Andromeda)));
            var id = IdOf(clicked, Rogue);
            clicked.SelectCard(id);
            Choose(clicked, "Place in a Star System");
            clicked.SelectSystem(StarSystemId.Draco);
            clicked.Confirm();
            var dropped = Open(GameWhereP0Placed(new[] { Draco, Andromeda, Rogue }, (Draco, StarSystemId.Draco), (Andromeda, StarSystemId.Andromeda)));
            var plays = dropped.Screen.View.PlaysLeft;

            dropped.DropCard(id, DropZone.OfPlanetGroup(StarSystemId.Draco));

            AssertPlayedAtOnce(dropped, id, plays);
            CollectionAssert.AreEqual(Groups(clicked, StarSystemId.Draco).Single().Cards.Select(c => c.InstanceId),
                Groups(dropped, StarSystemId.Draco).Single().Cards.Select(c => c.InstanceId));
        }

        [Test]
        public void DroppingARoguePlanetOnTheTable_OpensTheStarSystemChoice_AndCancelLeavesItInTheHand()
        {
            var session = Open(GameWhereP0Placed(new[] { Draco, Andromeda, Rogue }, (Draco, StarSystemId.Draco), (Andromeda, StarSystemId.Andromeda)));
            var id = IdOf(session, Rogue);

            session.DropCard(id, DropZone.Table);

            CollectionAssert.AreEquivalent(new[] { StarSystemId.Draco, StarSystemId.Andromeda }, session.Screen.SelectableSystems);
            session.Cancel();
            CollectionAssert.Contains(session.Screen.Hand.Select(c => c.InstanceId), id);
            Assert.AreEqual(1, session.Screen.View.PlaysLeft);
        }

        [Test]
        public void ARoguePlanet_WithOneStarSystemToJoin_PlacesAtOnceWhenDroppedOnTheTable()
        {
            var session = Open(GameWhereP0Placed(new[] { Draco, Rogue }, (Draco, StarSystemId.Draco)));
            var id = IdOf(session, Rogue);

            CollectionAssert.AreEqual(new[] { "PlanetGroup(Draco, 0): Place in Draco", "Table: Place in Draco" }, OffersOf(session, id));
            session.DropCard(id, DropZone.Table);

            Assert.AreEqual(2, Groups(session, StarSystemId.Draco).Single().Cards.Count);
            Assert.IsNull(session.Screen.Confirmation);
        }

        [Test]
        public void ARoguePlanet_WithNoStarSystemToJoin_ListsTheTable_WithThePlaceUnassignedLabel()
        {
            var session = Open(GameWhereP0Holds(Rogue));

            CollectionAssert.AreEqual(new[] { "Table: Place unassigned" }, OffersOf(session, IdOf(session, Rogue)));
        }

        [Test]
        public void DroppingARoguePlanetWithNoStarSystemToJoinOnTheTable_PlacesItUnassignedAtOnce_LikeClickingItsEntry()
        {
            var clicked = Open(GameWhereP0Holds(Rogue));
            var dropped = Open(GameWhereP0Holds(Rogue));
            var id = IdOf(dropped, Rogue);
            var plays = dropped.Screen.View.PlaysLeft;

            clicked.SelectCard(id);
            Choose(clicked, "Place unassigned");
            dropped.DropCard(id, DropZone.Table);

            AssertPlayedAtOnce(dropped, id, plays);
            CollectionAssert.AreEqual(clicked.Screen.View.UnassignedRoguePlanets[P0].Select(c => c.InstanceId),
                dropped.Screen.View.UnassignedRoguePlanets[P0].Select(c => c.InstanceId));
            CollectionAssert.AreEqual(clicked.Screen.EventsToPlay.Select(e => e.GetType()), dropped.Screen.EventsToPlay.Select(e => e.GetType()));
        }

        [Test]
        public void ChoosingAStarSystemAfterARoguePlanetDrop_PlacesItAtOnce_ButTheClickFlowStillConfirms()
        {
            var session = Open(GameWhereP0Placed(new[] { Draco, Andromeda, Rogue, Rogue }, (Draco, StarSystemId.Draco), (Andromeda, StarSystemId.Andromeda)));
            var id = IdOf(session, Rogue);
            session.DropCard(id, DropZone.Table);

            session.SelectSystem(StarSystemId.Draco);

            Assert.IsNull(session.Screen.Confirmation);
            Assert.AreEqual(2, Groups(session, StarSystemId.Draco).Single().Cards.Count);
            Assert.AreEqual(0, session.Screen.View.PlaysLeft);
        }

        [Test]
        public void ClickingAStarSystemChoice_AfterACancelledDrop_StillAsksToConfirm()
        {
            var session = Open(GameWhereP0Placed(new[] { Draco, Andromeda, Rogue }, (Draco, StarSystemId.Draco), (Andromeda, StarSystemId.Andromeda)));
            var id = IdOf(session, Rogue);
            session.DropCard(id, DropZone.Table);
            session.Cancel();

            session.SelectCard(id);
            Choose(session, "Place in a Star System");
            session.SelectSystem(StarSystemId.Draco);

            Assert.AreEqual("Place in Draco", session.Screen.Confirmation);
        }

        [Test]
        public void APlanet_ListsEachUnassignedRoguePlanet_WithThePlayMenusLabel()
        {
            var session = Open(GameWhereP0Placed(new[] { Rogue, Lyra }, (Rogue, null)));
            var rogue = session.Screen.View.UnassignedRoguePlanets[P0].Single().InstanceId;

            CollectionAssert.AreEqual(new[]
            {
                $"UnassignedRoguePlanet({rogue}): Place in Lyra on an Unassigned Rogue Planet", "Table: Place in Lyra",
            }, OffersOf(session, IdOf(session, Lyra)));
        }

        [Test]
        public void DroppingAPlanetOnAnUnassignedRoguePlanet_PlacesItWithTheRoguePlanetJoiningItsGroup()
        {
            var session = Open(GameWhereP0Placed(new[] { Rogue, Lyra }, (Rogue, null)));
            var rogue = session.Screen.View.UnassignedRoguePlanets[P0].Single().InstanceId;
            var id = IdOf(session, Lyra);
            var plays = session.Screen.View.PlaysLeft;

            session.DropCard(id, DropZone.OfUnassignedRoguePlanet(rogue));

            AssertPlayedAtOnce(session, id, plays);
            CollectionAssert.AreEquivalent(new[] { id, rogue }, Groups(session, StarSystemId.Lyra).Single().Cards.Select(c => c.InstanceId));
            Assert.IsEmpty(session.Screen.View.UnassignedRoguePlanets[P0]);
        }

        [Test]
        public void DroppingADualPlanetOnAnUnassignedRoguePlanet_OpensTheStarSystemChoice()
        {
            var session = Open(GameWhereP0Placed(new[] { Rogue, CygnusLyra }, (Rogue, null)));
            var rogue = session.Screen.View.UnassignedRoguePlanets[P0].Single().InstanceId;
            var id = IdOf(session, CygnusLyra);

            CollectionAssert.Contains(OffersOf(session, id), $"UnassignedRoguePlanet({rogue}): Place Dual Planet");
            session.DropCard(id, DropZone.OfUnassignedRoguePlanet(rogue));

            CollectionAssert.AreEquivalent(new[] { StarSystemId.Cygnus, StarSystemId.Lyra }, session.Screen.SelectableSystems);
            session.SelectSystem(StarSystemId.Lyra);
            Assert.IsNull(session.Screen.Confirmation);
            CollectionAssert.Contains(Groups(session, StarSystemId.Lyra).Single().Cards.Select(c => c.InstanceId), rogue);
        }

        [Test]
        public void AnAddOn_ListsTheCompleteSystemThatCanTakeIt_ThenTheTable()
        {
            var session = Open(GameWhereP0Placed(new[] { Lyra, Lyra, SpaceStation }, (Lyra, StarSystemId.Lyra), (Lyra, StarSystemId.Lyra)));

            CollectionAssert.AreEqual(new[] { "PlanetGroup(Lyra, 0): Place on Lyra", "Table: Place on Lyra" },
                OffersOf(session, IdOf(session, SpaceStation)));
        }

        [Test]
        public void DroppingAnAddOnOnACompleteSystem_PlacesItAtOnce_LikeClickingItsEntry()
        {
            var clicked = Open(GameWhereP0Placed(new[] { Lyra, Lyra, SpaceStation }, (Lyra, StarSystemId.Lyra), (Lyra, StarSystemId.Lyra)));
            var dropped = Open(GameWhereP0Placed(new[] { Lyra, Lyra, SpaceStation }, (Lyra, StarSystemId.Lyra), (Lyra, StarSystemId.Lyra)));
            var id = IdOf(dropped, SpaceStation);
            var plays = dropped.Screen.View.PlaysLeft;

            clicked.SelectCard(id);
            Choose(clicked, "Place on Lyra");
            dropped.DropCard(id, DropZone.OfPlanetGroup(StarSystemId.Lyra));

            AssertPlayedAtOnce(dropped, id, plays);
            Assert.AreEqual(id, Groups(dropped, StarSystemId.Lyra).Single().SpaceStation.InstanceId);
            CollectionAssert.AreEqual(clicked.Screen.EventsToPlay.Select(e => e.GetType()), dropped.Screen.EventsToPlay.Select(e => e.GetType()));
        }

        [Test]
        public void DroppingAnAddOnOnTheTable_WithOneCompleteSystemToTake_PlacesItAtOnce()
        {
            var session = Open(GameWhereP0Placed(new[] { Lyra, Lyra, SpaceStation }, (Lyra, StarSystemId.Lyra), (Lyra, StarSystemId.Lyra)));
            var id = IdOf(session, SpaceStation);

            session.DropCard(id, DropZone.Table);

            Assert.AreEqual(id, Groups(session, StarSystemId.Lyra).Single().SpaceStation.InstanceId);
            Assert.IsNull(session.Screen.Confirmation);
        }

        [Test]
        public void DroppingAnAddOnOnTheTable_WithSeveralCompleteSystemsToTake_OpensTheStarSystemChoice()
        {
            var game = GameWhereP0Placed(new[] { Draco, Draco, Lyra, Lyra, SpaceStation },
                (Draco, StarSystemId.Draco), (Draco, StarSystemId.Draco), (Lyra, StarSystemId.Lyra));
            NextTurnOfP0(game);
            GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, Lyra).InstanceId, StarSystemId.Lyra));
            var session = Open(game);
            var id = IdOf(session, SpaceStation);

            CollectionAssert.AreEqual(new[]
            {
                "PlanetGroup(Draco, 0): Place on Draco", "PlanetGroup(Lyra, 0): Place on Lyra", "Table: Place Space Station",
            }, OffersOf(session, id));
            session.DropCard(id, DropZone.Table);

            CollectionAssert.AreEquivalent(new[] { StarSystemId.Draco, StarSystemId.Lyra }, session.Screen.SelectableSystems);
            session.SelectSystem(StarSystemId.Draco);
            Assert.IsNull(session.Screen.Confirmation);
            Assert.AreEqual(id, Groups(session, StarSystemId.Draco).Single().SpaceStation.InstanceId);
        }

        [Test]
        public void CancellingAnAddOnsStarSystemChoice_LeavesItInTheHand()
        {
            var game = GameWhereP0Placed(new[] { Draco, Draco, Lyra, Lyra, SpaceStation },
                (Draco, StarSystemId.Draco), (Draco, StarSystemId.Draco), (Lyra, StarSystemId.Lyra));
            NextTurnOfP0(game);
            GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, Lyra).InstanceId, StarSystemId.Lyra));
            var session = Open(game);
            var id = IdOf(session, SpaceStation);
            session.DropCard(id, DropZone.Table);
            session.Cancel();
            CollectionAssert.Contains(session.Screen.Hand.Select(c => c.InstanceId), id);
            session.DropCard(id, DropZone.OfPlanetGroup(StarSystemId.Lyra));
            Assert.AreEqual(id, Groups(session, StarSystemId.Lyra).Single().SpaceStation.InstanceId);
            Assert.IsNull(Groups(session, StarSystemId.Draco).Single().SpaceStation);
        }

        [Test]
        public void AnOrbitalColony_ListsOnlyTheCompleteSystemWithASpaceStation()
        {
            var game = GameWhereP0Placed(new[] { Lyra, Lyra, SpaceStation, OrbitalColony }, (Lyra, StarSystemId.Lyra), (Lyra, StarSystemId.Lyra));
            GameAssert.Accepted(game, new PlaceAddOn(P0, InHand(game, P0, SpaceStation).InstanceId, StarSystemId.Lyra));
            NextTurnOfP0(game);
            var session = Open(game);

            CollectionAssert.AreEqual(new[] { "PlanetGroup(Lyra, 0): Place on Lyra", "Table: Place on Lyra" },
                OffersOf(session, IdOf(session, OrbitalColony)));
        }

        [Test]
        public void AnAddOn_WithNoCompleteSystemToTakeIt_ListsNoTableZone()
        {
            var session = Open(GameWhereP0Placed(new[] { Draco, SpaceStation }, (Draco, StarSystemId.Draco)));

            CollectionAssert.IsEmpty(OffersOf(session, IdOf(session, SpaceStation)));
        }

        [Test]
        public void DroppingOnAZoneTheCardDoesNotList_ChangesNothing()
        {
            var session = Open(GameWhereP0Placed(new[] { Phoenix, PhoenixOrion, Lyra }, (Phoenix, StarSystemId.Phoenix)));
            var screen = session.Screen;

            session.DropCard(IdOf(session, PhoenixOrion), DropZone.OfPlanetGroup(StarSystemId.Draco));
            session.DropCard(IdOf(session, PhoenixOrion), DropZone.OfPlanetGroup(StarSystemId.Phoenix, 1));
            session.DropCard(IdOf(session, Lyra), DropZone.OfPlanetGroup(StarSystemId.Phoenix));
            session.DropCard(IdOf(session, Lyra), DropZone.OfUnassignedRoguePlanet(1));

            Assert.AreSame(screen, session.Screen);
        }

        [Test]
        public void WithNoPlaysLeft_NoPlanetListsATableZone()
        {
            var game = GameWhereP0Placed(new[] { Lyra, Draco, Phoenix, Orion }, (Lyra, StarSystemId.Lyra), (Draco, StarSystemId.Draco), (Phoenix, StarSystemId.Phoenix));
            var session = Open(game);

            Assert.AreEqual(0, session.Screen.View.PlaysLeft);
            Assert.IsEmpty(session.Screen.DropZones);
        }

        [Test]
        public void ADropToPlay_WhileAnotherCardsMenuIsOpen_PlaysTheDroppedCard()
        {
            var session = Open(GameWhereP0Holds(Draco, Money3));
            session.SelectCard(IdOf(session, Money3));
            var id = IdOf(session, Draco);

            session.DropCard(id, DropZone.Table);

            Assert.AreEqual(id, Groups(session, StarSystemId.Draco).Single().Cards.Single().InstanceId);
        }

        [Test]
        public void ADropThatOpensAChoice_LeavesAutoSortOn()
        {
            var session = Open(GameWhereP0Placed(new[] { Phoenix, PhoenixOrion }, (Phoenix, StarSystemId.Phoenix)));
            session.SetAutoSort(true);

            session.DropCard(IdOf(session, PhoenixOrion), DropZone.Table);

            Assert.IsTrue(session.Screen.AutoSort);
        }
    }
    /// <summary>Moving Wildcard Planets already on the Table by dropping them.</summary>
    public class DropMoveSessionTests
    {
        private static Game GameWithDual()
        {
            var game = GameWhereP0Holds(PhoenixOrion, Phoenix, Draco);
            GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, PhoenixOrion).InstanceId, StarSystemId.Orion));
            GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, Phoenix).InstanceId, StarSystemId.Phoenix));
            GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, Draco).InstanceId, StarSystemId.Draco));
            GameAssert.Accepted(game, new EndTurn(P0));
            GameAssert.Accepted(game, new EndTurn(P1));
            return game;
        }

        private static int Dual(HotSeatSession session) => session.Screen.View.Tables[P0].SelectMany(g => g.Cards)
            .Single(c => c.Definition == PhoenixOrion).InstanceId;

        [Test]
        public void DroppingADualPlanetOnItsFittingGroup_MovesItLikeClicking_WithoutConfirmation()
        {
            var dropped = HotSeatSession.Start(GameWithDual(), openHands: true);
            var clicked = HotSeatSession.Start(GameWithDual(), openHands: true);
            var id = Dual(dropped);
            var plays = dropped.Screen.View.PlaysLeft;
            clicked.ClickCard(id);
            clicked.Confirm();

            dropped.DropCard(id, DropZone.OfPlanetGroup(StarSystemId.Phoenix));

            Assert.AreEqual(plays - 1, dropped.Screen.View.PlaysLeft);
            Assert.IsNull(dropped.Screen.Confirmation);
            Assert.IsNull(dropped.Screen.SelectedCard);
            CollectionAssert.AreEqual(clicked.Screen.View.Tables[P0].SelectMany(g => g.Cards).Select(c => c.InstanceId),
                dropped.Screen.View.Tables[P0].SelectMany(g => g.Cards).Select(c => c.InstanceId));
            Assert.AreEqual(StarSystemId.Phoenix, dropped.Screen.View.Tables[P0].Single(g => g.Cards.Any(c => c.InstanceId == id)).System);
        }

        [Test]
        public void TheTable_OpensTheMoveChoice_WhichCommitsWithoutConfirmation()
        {
            foreach (var zone in new[] { DropZone.Table })
            {
                var session = HotSeatSession.Start(GameWithDual(), openHands: true);
                var id = Dual(session);
                session.DropCard(id, zone);
                Assert.AreEqual(id, session.Screen.SelectedCard);
                CollectionAssert.AreEquivalent(new[] { StarSystemId.Phoenix }, session.Screen.SelectableSystems);
                Assert.IsNull(session.Screen.Confirmation);
                Assert.AreEqual(3, session.Screen.View.PlaysLeft);
                session.SelectSystem(StarSystemId.Phoenix);
                Assert.AreEqual(2, session.Screen.View.PlaysLeft);
                Assert.IsNull(session.Screen.Confirmation);
            }
        }

        [Test]
        public void ARoguePlanet_CanBeMadeUnassignedFromTheDropChoice()
        {
            var game = GameWhereP0Holds(Draco, Rogue);
            GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, Draco).InstanceId, StarSystemId.Draco));
            var id = InHand(game, P0, Rogue).InstanceId;
            GameAssert.Accepted(game, new PlacePlanet(P0, id, StarSystemId.Draco));
            var session = HotSeatSession.Start(game, openHands: true);
            session.DropCard(id, DropZone.Table);
            Assert.IsTrue(session.Screen.CanSelectUnassigned);
            session.SelectUnassigned();
            Assert.IsNull(session.Screen.Confirmation);
            CollectionAssert.Contains(session.Screen.View.UnassignedRoguePlanets[P0].Select(c => c.InstanceId), id);
            Assert.AreEqual(0, session.Screen.View.PlaysLeft);
        }

        [Test]
        public void NonMovableAndCapturedPlanets_AndLockedInput_ListNoTableDrops()
        {
            var game = GameWithDual();
            var session = HotSeatSession.Start(game, openHands: true);
            foreach (var card in session.Screen.View.Tables[P0].SelectMany(g => g.Cards).Where(c => c.Definition.Kind == CardKind.Planet))
                Assert.IsFalse(session.Screen.DropZones.ContainsKey(card.InstanceId));
            Assert.IsFalse(HotSeatSession.Start(game, openHands: true, seats: new[] { SeatKind.AIPlayer, SeatKind.AIPlayer })
                .Screen.DropZones.ContainsKey(Dual(session)));
            var dual = Dual(session);
            session.DropCard(dual, DropZone.OfPlanetGroup(StarSystemId.Phoenix));
            Assert.IsFalse(session.Screen.DropZones.ContainsKey(dual), "Events playing lock input.");

            game = GameWithDual();
            for (var i = 0; i < 3; i++) GameAssert.Accepted(game, new PlayToVault(P0, game.ViewFor(P0).Hand[i].InstanceId));
            session = HotSeatSession.Start(game, openHands: true);
            Assert.IsFalse(session.Screen.DropZones.ContainsKey(Dual(session)), "No plays left.");
            GameAssert.Accepted(game, new EndTurn(P0));
            session = HotSeatSession.Start(game, openHands: true);
            Assert.IsFalse(session.Screen.DropZones.ContainsKey(dual), "Another player's turn.");

            game = GameWhere(new[] { SystemInvasion }, new[] { Lyra, Rogue });
            GameAssert.Accepted(game, new EndTurn(P0));
            var lyra = InHand(game, P1, Lyra).InstanceId;
            var rogue = InHand(game, P1, Rogue).InstanceId;
            GameAssert.Accepted(game, new PlacePlanet(P1, lyra, StarSystemId.Lyra));
            GameAssert.Accepted(game, new PlacePlanet(P1, rogue, StarSystemId.Lyra));
            GameAssert.Accepted(game, new EndTurn(P1));
            GameAssert.AcceptedUnshielded(game, new PlaySystemInvasion(P0, InHand(game, P0, SystemInvasion).InstanceId, lyra));
            session = HotSeatSession.Start(game, openHands: true);
            Assert.IsFalse(session.Screen.DropZones.ContainsKey(rogue), "Captured Rogue Planet.");
            session.DropCard(rogue, DropZone.Table);
            Assert.IsNull(session.Screen.SelectedCard);
        }

        [Test]
        public void AMovableDualPlanet_OffersItsFittingGroupAndTheTable()
        {
            var session = HotSeatSession.Start(GameWithDual(), openHands: true);
            Assert.IsTrue(session.Screen.DropZones.ContainsKey(Dual(session)));
            CollectionAssert.AreEquivalent(new[] { DropZone.OfPlanetGroup(StarSystemId.Phoenix), DropZone.Table },
                session.Screen.DropZones[Dual(session)].Select(o => o.Zone));
            Assert.AreEqual("Move to Phoenix", session.Screen.DropZones[Dual(session)].First().Label);
        }
    }

}
