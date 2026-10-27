using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    /// <summary>
    /// The opponents' Tables as the <see cref="HotSeatSession"/>'s Screen Model describes them: in turn order from the
    /// viewer, with their Planet Groups, Unassigned Rogue Planets, hand size, Vault total, Complete Systems, the plays the
    /// active player has left and who plays next.
    /// </summary>
    public class OpponentTableSessionTests
    {
        private const SeatKind Human = SeatKind.HumanPlayer;
        private const SeatKind AI = SeatKind.AIPlayer;

        private static readonly PlayerId P3 = new PlayerId(3);

        [Test]
        public void CommPodFloor_CarriesPublicCardStacks_MissingPlanets_TaxAndCompleteness_InTableOrder()
        {
            var game = GameWhereP0Holds(Lyra, Lyra, SpaceStation, Draco, Rogue);
            Play(game, P0, Lyra, StarSystemId.Lyra);
            Play(game, P0, Lyra, StarSystemId.Lyra);
            GameAssert.Accepted(game, new PlaceAddOn(P0, InHand(game, P0, SpaceStation).InstanceId, StarSystemId.Lyra));
            GameAssert.Accepted(game, new EndTurn(P0));
            GameAssert.Accepted(game, new EndTurn(P1));
            Play(game, P0, Draco, StarSystemId.Draco);
            Play(game, P0, Rogue);
            var screen = HotSeatSession.Start(game, openHands: true, seats: new[] { AI, Human }).Screen;

            var floor = screen.Opponents.Single().Floor;

            CollectionAssert.AreEqual(new StarSystemId?[] { StarSystemId.Lyra, StarSystemId.Draco, null }, floor.Select(c => c.System));
            CollectionAssert.AreEqual(new[] { 0, 1, 0 }, floor.Select(c => c.Missing));
            CollectionAssert.AreEqual(new[] { 2, 1, 1 }, floor.Select(c => c.Planets));
            CollectionAssert.AreEqual(new[] { 2, 2, 0 }, floor.Select(c => c.Size));
            CollectionAssert.AreEqual(new[] { 5, 3, 0 }, floor.Select(c => c.Tax));
            CollectionAssert.AreEqual(new[] { true, false, false }, floor.Select(c => c.IsComplete));
            CollectionAssert.AreEqual(new[] { "planet.lyra", "planet.lyra", "action.space-station" }, floor[0].Stack.Select(c => c.Definition.Id));
            CollectionAssert.AreEqual(screen.View.Tables[P0][1].Cards, floor[1].Cards);
            CollectionAssert.AreEqual(screen.View.UnassignedRoguePlanets[P0], floor[2].Stack);
            Assert.IsTrue(floor[2].IsUnassigned);
            Assert.IsEmpty(screen.Floor, "The viewer has no Planets; the miniature belongs to the opponent.");
        }

        [TestCase(false, true)]
        [TestCase(true, false)]
        public void MatchPoint_RequiresCompleteSystemsOfTwoDifferentStarSystems_ForViewerAndOpponent(bool sameSystem, bool expected)
        {
            var second = sameSystem ? Lyra : Phoenix;
            var game = GameWhereP0Holds(Lyra, Lyra, second, second);
            Assert.IsFalse(HotSeatSession.Start(game, openHands: true).Screen.ViewerAtMatchPoint);
            Play(game, P0, Lyra, StarSystemId.Lyra);
            Play(game, P0, Lyra, StarSystemId.Lyra);
            Assert.IsFalse(HotSeatSession.Start(game, openHands: true).Screen.ViewerAtMatchPoint);
            Play(game, P0, second, second.Systems[0]);
            GameAssert.Accepted(game, new EndTurn(P0));
            GameAssert.Accepted(game, new EndTurn(P1));
            Play(game, P0, second, second.Systems[0]);

            var viewer = HotSeatSession.Start(game, openHands: true).Screen;
            var opponent = HotSeatSession.Start(game, openHands: true, seats: new[] { AI, Human }).Screen;
            Assert.AreEqual(expected, viewer.ViewerAtMatchPoint);
            Assert.AreEqual(expected, viewer.Prompt == Prompts.OneSystemFromVictory);
            Assert.AreEqual(expected, opponent.Opponents.Single(o => o.Player == P0).IsMatchPoint);
        }

        private static void Play(Game game, PlayerId player, CardDefinition definition, StarSystemId? system = null)
        {
            var card = InHand(game, player, definition);
            if (definition.IsPlanet) GameAssert.Accepted(game, new PlacePlanet(player, card.InstanceId, system));
            else GameAssert.Accepted(game, new PlayToVault(player, card.InstanceId));
        }

        [Test]
        public void TheOpponents_AreListedInTurnOrderFromTheViewer_TheNextPlayerMarked()
        {
            var session = HotSeatSession.Start(GameWhere(new CardDefinition[0], new CardDefinition[0], new CardDefinition[0], new CardDefinition[0]),
                openHands: true);

            var opponents = session.Screen.Opponents;

            CollectionAssert.AreEqual(new[] { P1, P2, P3 }, opponents.Select(o => o.Player));
            CollectionAssert.AreEqual(new[] { true, false, false }, opponents.Select(o => o.IsNext));
            // The active player is the viewer, so no panel shows plays left.
            Assert.IsTrue(opponents.All(o => o.PlaysLeft == null));
            Assert.IsTrue(opponents.All(o => o.Floor.Count == 0), "An empty opponent Table has no miniature columns.");
        }

        [TestCase(2, 0, new[] { 1 })]
        [TestCase(2, 1, new[] { 0 })]
        [TestCase(3, 0, new[] { 1, 2 })]
        [TestCase(3, 2, new[] { 0, 1 })]
        [TestCase(4, 0, new[] { 1, 2, 3 })]
        [TestCase(4, 2, new[] { 3, 0, 1 })]
        [TestCase(5, 0, new[] { 1, 2, 3, 4 })]
        [TestCase(5, 3, new[] { 4, 0, 1, 2 })]
        public void OpponentOrder_StartsAfterTheViewer_AndWrapsAround(int playerCount, int viewer, int[] expected)
        {
            var game = GameWhere(Enumerable.Range(0, playerCount).Select(_ => new CardDefinition[0]).ToArray());
            for (var i = 0; i < viewer; i++) GameAssert.Accepted(game, new EndTurn(new PlayerId(i)));
            var session = HotSeatSession.Start(game, openHands: true);

            Assert.AreEqual(new PlayerId(viewer), session.Screen.Viewer);
            CollectionAssert.AreEqual(expected, session.Screen.Opponents.Select(o => o.Player.Index));
            Assert.IsTrue(session.Screen.Opponents[0].IsNext);
        }

        [Test]
        public void AnOpponentTable_HoldsTheirPlanetGroups_UnassignedRoguePlanets_HandSize_VaultTotal_AndCompleteSystems()
        {
            var game = GameWhere(new CardDefinition[0], new[] { Lyra, Lyra, Money3, Rogue, Draco });
            GameAssert.Accepted(game, new EndTurn(P0));
            Play(game, P1, Lyra, StarSystemId.Lyra);
            Play(game, P1, Lyra, StarSystemId.Lyra);
            Play(game, P1, Money3);
            GameAssert.Accepted(game, new EndTurn(P1));
            // P0 banks two cards, so their hand is down to seven again.
            foreach (var card in game.ViewFor(P0).Hand.Take(2).ToList()) GameAssert.Accepted(game, new PlayToVault(P0, card.InstanceId));
            GameAssert.Accepted(game, new EndTurn(P0));
            Play(game, P1, Rogue);
            Play(game, P1, Draco, StarSystemId.Draco);
            GameAssert.Accepted(game, new EndTurn(P1));
            var session = HotSeatSession.Start(game, openHands: true);

            var view = session.Screen.View;
            var table = session.Screen.Opponents.Single();
            Assert.AreEqual(P0, session.Screen.Viewer);
            Assert.AreEqual(P1, table.Player);
            var groups = table.Floor.Where(c => !c.IsUnassigned).ToArray();
            CollectionAssert.AreEqual(view.Tables[P1], groups.Select(c => c.Group));
            CollectionAssert.AreEqual(new StarSystemId?[] { StarSystemId.Lyra, StarSystemId.Draco }, groups.Select(c => c.System));
            CollectionAssert.AreEqual(new[] { view.Tax(P1, StarSystemId.Lyra), view.Tax(P1, StarSystemId.Draco) }, groups.Select(c => c.Tax));
            CollectionAssert.AreEqual(new[] { 2, 1 }, groups.Select(c => c.Planets));
            CollectionAssert.AreEqual(new[] { 2, 2 }, groups.Select(c => c.Size));
            CollectionAssert.AreEqual(new[] { "2/2 · 2<sprite=\"CutGem\" name=\"cut-gem\" tint=1>", "1/2 · 3<sprite=\"CutGem\" name=\"cut-gem\" tint=1>" }, groups.Select(c => c.Label));
            var unassigned = table.Floor.Last();
            Assert.IsTrue(unassigned.IsUnassigned, "The Unassigned Rogue Planets are the last column.");
            CollectionAssert.AreEqual(view.UnassignedRoguePlanets[P1], unassigned.Cards);
            Assert.AreEqual(Rogue, unassigned.Cards.Single().Definition);
            Assert.IsNull(unassigned.Label, "Unassigned Rogue Planets have no group label.");
            Assert.AreEqual(view.OpponentHandSizes[P1], table.HandSize);
            Assert.AreEqual(3, table.VaultTotal);
            Assert.AreEqual(1, table.CompleteSystems);
        }

        [Test]
        public void AnOpponentsPlanetGroups_OfAStarSystemWithMoreThanOne_AreNumbered()
        {
            var game = GameWhere(new CardDefinition[0], new[] { Lyra, Lyra, Draco, Lyra });
            GameAssert.Accepted(game, new EndTurn(P0));
            Play(game, P1, Lyra, StarSystemId.Lyra);
            Play(game, P1, Lyra, StarSystemId.Lyra);
            Play(game, P1, Draco, StarSystemId.Draco);
            GameAssert.Accepted(game, new EndTurn(P1));
            foreach (var card in game.ViewFor(P0).Hand.Take(2).ToList()) GameAssert.Accepted(game, new PlayToVault(P0, card.InstanceId));
            GameAssert.Accepted(game, new EndTurn(P0));
            Play(game, P1, Lyra, StarSystemId.Lyra);
            GameAssert.Accepted(game, new EndTurn(P1));
            var session = HotSeatSession.Start(game, openHands: true);

            var floor = session.Screen.Opponents.Single().Floor;

            CollectionAssert.AreEqual(new StarSystemId?[] { StarSystemId.Lyra, StarSystemId.Draco, StarSystemId.Lyra }, floor.Select(c => c.System));
            CollectionAssert.AreEqual(new int?[] { 1, null, 2 }, floor.Select(c => c.Number));
            CollectionAssert.AreEqual(new[] { 0, 0, 1 }, floor.Select(c => c.ZoneIndex));
            CollectionAssert.AreEqual(new[] { 0, 1, 1 }, floor.Select(c => c.Missing));
            CollectionAssert.AreEqual(new[] { "2/2 · 2<sprite=\"CutGem\" name=\"cut-gem\" tint=1>", "1/2 · 3<sprite=\"CutGem\" name=\"cut-gem\" tint=1>", "1/2 · 2<sprite=\"CutGem\" name=\"cut-gem\" tint=1>" }, floor.Select(c => c.Label));
        }

        [TestCase(0, "2/2 · 2<sprite=\"CutGem\" name=\"cut-gem\" tint=1>")]
        [TestCase(1, "2/2 · 5<sprite=\"CutGem\" name=\"cut-gem\" tint=1>")]
        [TestCase(2, "2/2 · 9<sprite=\"CutGem\" name=\"cut-gem\" tint=1>")]
        public void ACompleteSystemsLabel_IncludesItsAddOns_ButCountsOnlyPlanets(int addOns, string label)
        {
            var game = GameWhere(new CardDefinition[0], new[] { Lyra, Lyra, SpaceStation, OrbitalColony, Rogue });
            GameAssert.Accepted(game, new EndTurn(P0));
            Play(game, P1, Lyra, StarSystemId.Lyra);
            Play(game, P1, Lyra, StarSystemId.Lyra);
            if (addOns > 0)
                GameAssert.Accepted(game, new PlaceAddOn(P1, InHand(game, P1, SpaceStation).InstanceId, StarSystemId.Lyra));
            GameAssert.Accepted(game, new EndTurn(P1));
            foreach (var card in game.ViewFor(P0).Hand.Take(2).ToList())
                GameAssert.Accepted(game, new PlayToVault(P0, card.InstanceId));
            GameAssert.Accepted(game, new EndTurn(P0));
            if (addOns > 1)
                GameAssert.Accepted(game, new PlaceAddOn(P1, InHand(game, P1, OrbitalColony).InstanceId, StarSystemId.Lyra));
            Play(game, P1, Rogue);
            GameAssert.Accepted(game, new EndTurn(P1));

            var table = HotSeatSession.Start(game, openHands: true).Screen.Opponents.Single();

            Assert.AreEqual(label, table.Floor.First().Label);
            Assert.AreEqual(1, table.Floor.Last().Cards.Count);
            Assert.AreEqual(1, table.Floor.Count(c => c.Label != null), "Unassigned Rogue Planets have no group label.");
        }

        [Test]
        public void NumberOf_CountsThePlanetGroupsOfTheSameStarSystemUpToTheGroup_NullForTheOnlyOne()
        {
            var groups = new[]
            {
                new PlanetGroup(StarSystemId.Draco, new Card[0]),
                new PlanetGroup(StarSystemId.Lyra, new Card[0]),
                new PlanetGroup(StarSystemId.Draco, new Card[0]),
                new PlanetGroup(StarSystemId.Draco, new Card[0]),
            };

            CollectionAssert.AreEqual(new int?[] { 1, null, 2, 3 }, groups.Select((_, i) => TableGroup.NumberOf(groups, i)));
        }

        [Test]
        public void IndexInSystem_IsTheZeroBasedNumberOfTheGroupAmongThoseOfItsStarSystem()
        {
            var groups = new[]
            {
                new PlanetGroup(StarSystemId.Draco, new Card[0]),
                new PlanetGroup(StarSystemId.Lyra, new Card[0]),
                new PlanetGroup(StarSystemId.Draco, new Card[0]),
                new PlanetGroup(StarSystemId.Draco, new Card[0]),
            };

            CollectionAssert.AreEqual(new[] { 0, 0, 1, 2 }, groups.Select((_, i) => TableGroup.IndexInSystem(groups, i)));
        }

        [TestCase(0, 3)]
        [TestCase(1, 2)]
        [TestCase(2, 1)]
        [TestCase(3, 0)]
        public void TheActiveOpponentsTable_ShowsThePlaysTheyHaveLeft_AndThePlayerAfterThemIsNext(int plays, int left)
        {
            var game = GameWhere(new CardDefinition[0], new[] { Money3, Money3, Money3 }, new CardDefinition[0]);
            GameAssert.Accepted(game, new EndTurn(P0));
            for (var i = 0; i < plays; i++) Play(game, P1, Money3);
            var session = HotSeatSession.Start(game, seats: new[] { Human, AI, AI });

            var opponents = session.Screen.Opponents;

            Assert.AreEqual(P0, session.Screen.Viewer);
            CollectionAssert.AreEqual(new[] { P1, P2 }, opponents.Select(o => o.Player));
            CollectionAssert.AreEqual(new int?[] { left, null }, opponents.Select(o => o.PlaysLeft));
            CollectionAssert.AreEqual(new[] { false, true }, opponents.Select(o => o.IsNext));
        }

        [Test]
        public void WhenTheViewerPlaysNext_NoOpponentIsMarked()
        {
            var game = GameWhere(new CardDefinition[0], new CardDefinition[0], new CardDefinition[0]);
            GameAssert.Accepted(game, new EndTurn(P0));
            GameAssert.Accepted(game, new EndTurn(P1));
            var session = HotSeatSession.Start(game, seats: new[] { Human, AI, AI });

            var opponents = session.Screen.Opponents;

            CollectionAssert.AreEqual(new[] { P1, P2 }, opponents.Select(o => o.Player));
            CollectionAssert.AreEqual(new[] { false, false }, opponents.Select(o => o.IsNext));
            CollectionAssert.AreEqual(new int?[] { null, 3 }, opponents.Select(o => o.PlaysLeft));
        }

        [Test]
        public void AnOpponentTable_ListsTheCardsOfTheirVault_FromTheHighestCashValue_SoAnCommPodCanOpenThem()
        {
            var game = GameWhere(new CardDefinition[0], new[] { Money1, Money5, Money3 });
            GameAssert.Accepted(game, new EndTurn(P0));
            Play(game, P1, Money1);
            Play(game, P1, Money5);
            Play(game, P1, Money3);
            GameAssert.Accepted(game, new EndTurn(P1));

            var table = HotSeatSession.Start(game, openHands: true).Screen.Opponents.Single();

            CollectionAssert.AreEqual(new[] { 5, 3, 1 }, table.VaultCards.Select(c => c.Definition.CashValue));
            Assert.AreEqual(9, table.VaultTotal);
        }

        [Test]
        public void AnOpponentWithNoVaultCards_HasAnEmptyVaultList()
        {
            var game = GameWhere(new CardDefinition[0], new CardDefinition[0]);

            var table = HotSeatSession.Start(game, openHands: true).Screen.Opponents.Single();

            Assert.IsEmpty(table.VaultCards);
            Assert.AreEqual(0, table.VaultTotal);
        }

        [Test]
        public void OnlyTheOpponentWhoseTurnItIs_IsActive_SoOnlyTheirCommPodPulses()
        {
            var game = GameWhere(new CardDefinition[0], new CardDefinition[0], new CardDefinition[0]);
            GameAssert.Accepted(game, new EndTurn(P0));
            var session = HotSeatSession.Start(game, seats: new[] { Human, AI, AI });

            CollectionAssert.AreEqual(new[] { true, false }, session.Screen.Opponents.Select(o => o.IsActive));
        }

        [Test]
        public void WhenTheViewerHasTheTurn_NoOpponentIsActive()
        {
            var session = HotSeatSession.Start(GameWhere(new CardDefinition[0], new CardDefinition[0], new CardDefinition[0]), openHands: true);

            Assert.IsTrue(session.Screen.Opponents.All(o => !o.IsActive));
        }

        [Test]
        public void WhileTheHandoffScreenHidesTheGame_NoOpponentTableIsShown()
        {
            var session = HotSeatSession.Start(3, 7UL);

            Assert.IsTrue(session.Screen.ShowsHandoffScreen);
            Assert.IsEmpty(session.Screen.Opponents);
        }
    }
}
