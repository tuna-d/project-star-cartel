using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    /// <summary>System Invasion, the action that takes an opponent's whole Complete System.</summary>
    public class SystemInvasionTests
    {
        // Lyra, Draco and Phoenix each need two Planets to be complete. Lyra's Tax is 1 / 2.

        // --- arranging ---

        /// <summary>Plays a card from the player's hand onto their table: a Planet into, or an add-on onto, <paramref name="system"/>.</summary>
        private static void Place(Game game, PlayerId player, CardDefinition card, StarSystemId system)
        {
            var id = InHand(game, player, card).InstanceId;
            GameAssert.Accepted(game, card.IsAddOn ? (Command)new PlaceAddOn(player, id, system) : new PlacePlanet(player, id, system));
        }

        /// <summary>Ends the player's turn, discarding filler Money if their hand holds more than seven cards.</summary>
        private static void EndTurn(Game game, PlayerId player)
        {
            GameAssert.Accepted(game, new EndTurn(player, forced: true));
            if (!(game.PendingDecision is DiscardDecision decision)) return;
            var filler = game.ViewFor(player).Hand.Where(c => c.Definition.Kind == CardKind.Money).Take(decision.Count);
            GameAssert.Accepted(game, new DiscardCards(player, filler.Select(c => c.InstanceId).ToArray()));
        }

        private static PlaySystemInvasion Invade(Game game, Card planet) =>
            new PlaySystemInvasion(P0, InHand(game, P0, SystemInvasion).InstanceId, planet.InstanceId);

        private static PlanetGroup[] Groups(Game game, PlayerId player) => game.ViewFor(player).Tables[player].ToArray();

        private static PlanetGroup GroupOf(Game game, PlayerId player, StarSystemId system, int skip = 0) =>
            Groups(game, player).Where(g => g.System == system).Skip(skip).First();

        // --- taking a Complete System ---

        [Test]
        public void SystemInvasion_TakesAnOpponentsCompleteSystem()
        {
            var game = GameWhere(new[] { SystemInvasion }, new[] { Lyra, Lyra, Draco });
            EndTurn(game, P0);
            Place(game, P1, Lyra, StarSystemId.Lyra);
            Place(game, P1, Lyra, StarSystemId.Lyra);
            Place(game, P1, Draco, StarSystemId.Draco);
            EndTurn(game, P1);
            var invasion = InHand(game, P0, SystemInvasion);
            var lyras = GroupOf(game, P1, StarSystemId.Lyra).Cards;

            var events = GameAssert.AcceptedUnshielded(game, new PlaySystemInvasion(P0, invasion.InstanceId, lyras[1].InstanceId)).Events;

            Assert.AreEqual(4, events.Count);
            Assert.AreSame(invasion, ((ActionPlayed)events[0]).Card);
            Assert.AreSame(lyras[1], ((ShieldDecisionRequired)events[1]).Action.Planet);
            Assert.IsInstanceOf<ActionAccepted>(events[2]);
            var invaded = (SystemInvaded)events[3];
            Assert.AreEqual(P0, invaded.Player);
            Assert.AreEqual(P1, invaded.Victim);
            Assert.AreEqual(StarSystemId.Lyra, invaded.Group.System);
            CollectionAssert.AreEqual(lyras, invaded.Group.Cards);

            var taken = Groups(game, P0).Single();
            Assert.AreEqual(StarSystemId.Lyra, taken.System);
            Assert.IsTrue(taken.IsComplete);
            CollectionAssert.AreEqual(lyras, taken.Cards);
            Assert.AreEqual(StarSystemId.Draco, Groups(game, P1).Single().System);

            var view = game.ViewFor(P0);
            CollectionAssert.DoesNotContain(view.Hand, invasion);
            Assert.AreEqual(1, view.DiscardPileSize);
            Assert.AreEqual(1, view.PlaysThisTurn);
            Assert.AreEqual(2, view.Tax(P0, StarSystemId.Lyra));
            Assert.AreEqual(0, view.Tax(P1, StarSystemId.Lyra));
            Assert.IsNull(game.PendingDecision);
            Assert.IsNull(game.Outcome);
        }

        [Test]
        public void SystemInvasion_TakesTheSpaceStationAndOrbitalColony_WithTheCompleteSystem()
        {
            var game = GameWhere(new[] { SystemInvasion }, new[] { Lyra, Lyra, SpaceStation, OrbitalColony });
            EndTurn(game, P0);
            Place(game, P1, Lyra, StarSystemId.Lyra);
            Place(game, P1, Lyra, StarSystemId.Lyra);
            Place(game, P1, SpaceStation, StarSystemId.Lyra);
            EndTurn(game, P1);
            EndTurn(game, P0);
            Place(game, P1, OrbitalColony, StarSystemId.Lyra);
            EndTurn(game, P1);
            var equipped = GroupOf(game, P1, StarSystemId.Lyra);

            var invaded = GameAssert.AcceptedUnshielded(game, Invade(game, equipped.Cards[0])).Events.OfType<SystemInvaded>().Single();

            Assert.AreSame(equipped.SpaceStation, invaded.Group.SpaceStation);
            Assert.AreSame(equipped.OrbitalColony, invaded.Group.OrbitalColony);
            var taken = Groups(game, P0).Single();
            Assert.AreSame(equipped.SpaceStation, taken.SpaceStation);
            Assert.AreSame(equipped.OrbitalColony, taken.OrbitalColony);
            Assert.AreEqual(2 + CoreInfo.SpaceStationTax + CoreInfo.OrbitalColonyTax, game.ViewFor(P0).Tax(P0, StarSystemId.Lyra));
            CollectionAssert.IsEmpty(Groups(game, P1));
            CollectionAssert.IsEmpty(game.ViewFor(P1).Vaults[P1].Where(c => c.Definition.IsAddOn));
        }

        [Test]
        public void SystemInvasion_TakesWildcardPlanets_InTheStarSystemTheyCompleted()
        {
            var game = GameWhere(new[] { SystemInvasion }, new[] { PhoenixOrion, Phoenix });
            EndTurn(game, P0);
            Place(game, P1, PhoenixOrion, StarSystemId.Phoenix);
            Place(game, P1, Phoenix, StarSystemId.Phoenix);
            EndTurn(game, P1);

            var events = GameAssert.AcceptedUnshielded(game, Invade(game, GroupOf(game, P1, StarSystemId.Phoenix).Cards[0])).Events;

            CollectionAssert.IsEmpty(events.OfType<DualPlanetJoined>());
            Assert.IsNull(game.PendingDecision);
            var taken = Groups(game, P0).Single();
            Assert.AreEqual(StarSystemId.Phoenix, taken.System);
            Assert.IsTrue(taken.IsComplete);
            CollectionAssert.AreEquivalent(new[] { PhoenixOrion, Phoenix }, taken.Cards.Select(c => c.Definition));
        }

        [Test]
        public void SystemInvasion_TakesTheNamedCompleteSystem_WhenTheOpponentHasTwoOfTheSameStarSystem()
        {
            var game = GameWhere(new[] { SystemInvasion }, new[] { Lyra, Lyra, SpaceStation, Lyra, Lyra });
            EndTurn(game, P0);
            Place(game, P1, Lyra, StarSystemId.Lyra);
            Place(game, P1, Lyra, StarSystemId.Lyra);
            Place(game, P1, SpaceStation, StarSystemId.Lyra);
            EndTurn(game, P1);
            EndTurn(game, P0);
            Place(game, P1, Lyra, StarSystemId.Lyra);
            Place(game, P1, Lyra, StarSystemId.Lyra);
            EndTurn(game, P1);
            var equipped = GroupOf(game, P1, StarSystemId.Lyra);
            var bare = GroupOf(game, P1, StarSystemId.Lyra, 1);
            Assert.IsNotNull(equipped.SpaceStation);
            Assert.IsTrue(bare.IsComplete);

            GameAssert.AcceptedUnshielded(game, Invade(game, bare.Cards[1]));

            var taken = Groups(game, P0).Single();
            CollectionAssert.AreEqual(bare.Cards, taken.Cards);
            Assert.IsNull(taken.SpaceStation);
            var kept = Groups(game, P1).Single();
            CollectionAssert.AreEqual(equipped.Cards, kept.Cards);
            Assert.AreSame(equipped.SpaceStation, kept.SpaceStation);
        }

        [Test]
        public void SystemInvasion_KeepsTheTakenSystemComplete_BesideTheInvadersOwnPlanetsOfThatStarSystem()
        {
            var game = GameWhere(new[] { Lyra, SystemInvasion }, new[] { Lyra, Lyra, SpaceStation });
            Place(game, P0, Lyra, StarSystemId.Lyra);
            EndTurn(game, P0);
            Place(game, P1, Lyra, StarSystemId.Lyra);
            Place(game, P1, Lyra, StarSystemId.Lyra);
            Place(game, P1, SpaceStation, StarSystemId.Lyra);
            EndTurn(game, P1);
            var equipped = GroupOf(game, P1, StarSystemId.Lyra);

            GameAssert.AcceptedUnshielded(game, Invade(game, equipped.Cards[0]));

            var lyraGroups = Groups(game, P0).Where(g => g.System == StarSystemId.Lyra).ToArray();
            Assert.AreEqual(2, lyraGroups.Length);
            var taken = lyraGroups.Single(g => g.IsComplete);
            CollectionAssert.AreEqual(equipped.Cards, taken.Cards);
            Assert.AreSame(equipped.SpaceStation, taken.SpaceStation);
            Assert.AreEqual(1, lyraGroups.Single(g => !g.IsComplete).Cards.Count);
        }

        /// <summary>
        /// P1 has placed <paramref name="planets"/> in Draco, in order, then a Space Station when <paramref name="withSpaceStation"/>:
        /// two Draco Planets and the Draco/Andromeda Dual Planet make one Complete System and a second Planet Group of Draco.
        /// </summary>
        private static Game GameWhereP1HoldsAThirdDracoPlanet(CardDefinition[] planets, bool withSpaceStation)
        {
            var game = GameWhere(new[] { SystemInvasion }, planets.Concat(new[] { SpaceStation }).ToArray());
            EndTurn(game, P0);
            foreach (var planet in planets) Place(game, P1, planet, StarSystemId.Draco);
            EndTurn(game, P1);
            if (!withSpaceStation) return game;
            EndTurn(game, P0);
            Place(game, P1, SpaceStation, StarSystemId.Draco);
            EndTurn(game, P1);
            return game;
        }

        private static readonly object[] ThirdDracoPlanetCases =
        {
            new object[] { new[] { Draco, Draco, DracoAndromeda }, false },
            new object[] { new[] { Draco, Draco, DracoAndromeda }, true },
            new object[] { new[] { DracoAndromeda, Draco, Draco }, false },
            new object[] { new[] { DracoAndromeda, Draco, Draco }, true },
            new object[] { new[] { Draco, DracoAndromeda, Draco }, true },
        };

        [TestCaseSource(nameof(ThirdDracoPlanetCases))]
        public void SystemInvasion_TakesOnlyTheTargetedCompleteSystem_WhenASecondPlanetGroupOfItsStarSystemIsOnTheTable(
            CardDefinition[] planets, bool withSpaceStation)
        {
            for (var target = 0; target < 2; target++)
            {
                var game = GameWhereP1HoldsAThirdDracoPlanet(planets, withSpaceStation);
                var complete = GroupOf(game, P1, StarSystemId.Draco);
                var second = GroupOf(game, P1, StarSystemId.Draco, 1);
                Assert.IsTrue(complete.IsComplete);
                Assert.AreEqual(withSpaceStation, complete.SpaceStation != null);
                Assert.AreEqual(1, second.Cards.Count);
                Assert.AreSame(planets[2], second.Cards[0].Definition);

                var invaded = GameAssert.AcceptedUnshielded(game, Invade(game, complete.Cards[target])).Events.OfType<SystemInvaded>().Single();

                CollectionAssert.AreEqual(complete.Cards, invaded.Group.Cards);
                Assert.AreSame(complete.SpaceStation, invaded.Group.SpaceStation);
                var taken = Groups(game, P0).Single();
                CollectionAssert.AreEqual(complete.Cards, taken.Cards);
                Assert.AreSame(complete.SpaceStation, taken.SpaceStation);
                var kept = Groups(game, P1).Single();
                Assert.AreEqual(StarSystemId.Draco, kept.System);
                CollectionAssert.AreEqual(second.Cards, kept.Cards);
                Assert.IsNull(kept.SpaceStation);
                CollectionAssert.IsEmpty(game.ViewFor(P1).Vaults[P1].Where(c => c.Definition.IsAddOn));
                Assert.AreEqual(StarSystems.Get(StarSystemId.Draco).GetTax(1), game.ViewFor(P0).Tax(P1, StarSystemId.Draco));
            }
        }

        [TestCaseSource(nameof(ThirdDracoPlanetCases))]
        public void SystemInvasion_OnThePlanetGroupThatIsNotComplete_IsRejected(CardDefinition[] planets, bool withSpaceStation)
        {
            var game = GameWhereP1HoldsAThirdDracoPlanet(planets, withSpaceStation);

            GameAssert.RejectedWithoutChange(game, Invade(game, GroupOf(game, P1, StarSystemId.Draco, 1).Cards[0]));
        }

        // --- rejections ---

        [Test]
        public void SystemInvasion_WhenTheOpponentHasNoCompleteSystem_IsRejected()
        {
            var game = GameWhere(new[] { SystemInvasion }, new[] { Lyra, Draco });
            EndTurn(game, P0);
            Place(game, P1, Lyra, StarSystemId.Lyra);
            Place(game, P1, Draco, StarSystemId.Draco);
            EndTurn(game, P1);

            GameAssert.RejectedWithoutChange(game, Invade(game, GroupOf(game, P1, StarSystemId.Lyra).Cards[0]));
            GameAssert.RejectedWithoutChange(game, Invade(game, GroupOf(game, P1, StarSystemId.Draco).Cards[0]));
        }

        [Test]
        public void SystemInvasion_WithoutAnOpponentsCompleteSystemAsItsTarget_IsRejected()
        {
            var game = GameWhere(new[] { Lyra, Lyra, SystemInvasion, SpySatellite }, new[] { Draco, Draco });
            Place(game, P0, Lyra, StarSystemId.Lyra);
            Place(game, P0, Lyra, StarSystemId.Lyra);
            EndTurn(game, P0);
            Place(game, P1, Draco, StarSystemId.Draco);
            Place(game, P1, Draco, StarSystemId.Draco);
            EndTurn(game, P1);
            var invasion = InHand(game, P0, SystemInvasion);
            var opponents = GroupOf(game, P1, StarSystemId.Draco).Cards[0];

            GameAssert.RejectedWithoutChange(game, Invade(game, GroupOf(game, P0, StarSystemId.Lyra).Cards[0]));
            GameAssert.RejectedWithoutChange(game, Invade(game, InHand(game, P0, SpySatellite)));
            GameAssert.RejectedWithoutChange(game, new PlaySystemInvasion(P0, invasion.InstanceId, -1));
            GameAssert.RejectedWithoutChange(game, new PlayAction(P0, invasion.InstanceId, P1));
            GameAssert.RejectedWithoutChange(game, new PlaySystemInvasion(P0, InHand(game, P0, SpySatellite).InstanceId, opponents.InstanceId));
            GameAssert.RejectedWithoutChange(game, new PlaySystemInvasion(P1, invasion.InstanceId, opponents.InstanceId));
        }

        [Test]
        public void SystemInvasion_AsTheFourthPlay_IsRejected()
        {
            var game = GameWhere(new[] { SystemInvasion }, new[] { Lyra, Lyra });
            EndTurn(game, P0);
            Place(game, P1, Lyra, StarSystemId.Lyra);
            Place(game, P1, Lyra, StarSystemId.Lyra);
            EndTurn(game, P1);
            for (var i = 0; i < CoreInfo.MaxPlaysPerTurn; i++)
            {
                var filler = game.ViewFor(P0).Hand.First(c => c.Definition.Kind == CardKind.Money);
                GameAssert.Accepted(game, new PlayToVault(P0, filler.InstanceId));
            }

            GameAssert.RejectedWithoutChange(game, Invade(game, GroupOf(game, P1, StarSystemId.Lyra).Cards[0]));
        }

        // --- winning ---

        /// <summary>P0 has completed Lyra and Draco and holds a System Invasion; P1 has completed <paramref name="system"/> with two copies of <paramref name="planet"/>.</summary>
        private static Game GameWhereP0CanInvadeWithTwoCompleteSystems(CardDefinition planet, StarSystemId system)
        {
            var game = GameWhere(new[] { Lyra, Lyra, Draco, SystemInvasion, Money1, Money1, Money1, Draco },
                new[] { planet, planet });
            Place(game, P0, Lyra, StarSystemId.Lyra);
            Place(game, P0, Lyra, StarSystemId.Lyra);
            Place(game, P0, Draco, StarSystemId.Draco);
            EndTurn(game, P0);
            Place(game, P1, planet, system);
            Place(game, P1, planet, system);
            EndTurn(game, P1);
            Place(game, P0, Draco, StarSystemId.Draco);
            return game;
        }

        [Test]
        public void SystemInvasion_TakingAThirdDistinctCompleteSystem_WinsImmediately()
        {
            var game = GameWhereP0CanInvadeWithTwoCompleteSystems(Phoenix, StarSystemId.Phoenix);
            Assert.IsNull(game.Outcome);

            var events = GameAssert.AcceptedUnshielded(game, Invade(game, GroupOf(game, P1, StarSystemId.Phoenix).Cards[0])).Events;

            Assert.IsInstanceOf<SystemInvaded>(events[events.Count - 2]);
            CollectionAssert.AreEqual(new[] { P0 }, ((GameEnded)events.Last()).Outcome.Winners);
            CollectionAssert.AreEqual(new[] { P0 }, game.Outcome.Winners);
        }

        [Test]
        public void SystemInvasion_TakingASecondCompleteSystemOfAStarSystemAlreadyComplete_DoesNotWin()
        {
            var game = GameWhereP0CanInvadeWithTwoCompleteSystems(Lyra, StarSystemId.Lyra);

            var events = GameAssert.AcceptedUnshielded(game, Invade(game, GroupOf(game, P1, StarSystemId.Lyra).Cards[0])).Events;

            CollectionAssert.IsEmpty(events.OfType<GameEnded>());
            Assert.IsNull(game.Outcome);
            Assert.AreEqual(2, Groups(game, P0).Count(g => g.System == StarSystemId.Lyra && g.IsComplete));
        }
    }
}
