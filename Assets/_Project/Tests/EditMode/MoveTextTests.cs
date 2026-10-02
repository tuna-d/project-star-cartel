using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    /// <summary>Commands as the AI reasoning log phrases them, naming cards as the deciding player's Player View shows them.</summary>
    public class MoveTextTests
    {
        private static readonly string[] Names = { "Ada", "Grace", "Linus" };

        /// <summary>"Tables in play", seen by the first player: Orion 3/4 and 5 Cr of their own, a Complete Lyra for Grace.</summary>
        private static PlayerView View() => Scenarios.Find(Scenarios.TablesInPlay).CreateGame().ViewFor(P0);

        private static string Describe(Command command, PlayerView view) => MoveText.Describe(command, view, Names);

        private static int InHand(PlayerView view, string id) => view.Hand.First(c => c.Definition.Id == id).InstanceId;

        private static int OnTable(PlayerView view, PlayerId owner, string id) =>
            view.Tables[owner].SelectMany(g => g.Cards).First(c => c.Definition.Id == id).InstanceId;

        [Test]
        public void TurnAndShieldAnswers_ReadPlainly()
        {
            var view = View();

            Assert.AreEqual("end the turn", Describe(new EndTurn(P0), view));
            Assert.AreEqual("raise no shields", Describe(new DeclineShields(P0), view));
        }

        [Test]
        public void PlaysFromHand_NameTheCardAndWhereItGoes()
        {
            var view = View();

            Assert.AreEqual("put 1 Cr in the Vault", Describe(new PlayToVault(P0, InHand(view, "money.1")), view));
            Assert.AreEqual("place an Andromeda Planet in Andromeda",
                Describe(new PlacePlanet(P0, InHand(view, "planet.andromeda"), StarSystemId.Andromeda), view));
            Assert.AreEqual("move a Phoenix / Orion Dual Planet to Phoenix",
                Describe(new MovePlanet(P0, OnTable(view, P0, "dual.phoenix-orion"), StarSystemId.Phoenix), view));
            Assert.AreEqual("place an Andromeda Planet in Andromeda with the Unassigned Rogue Planets",
                Describe(new PlacePlanet(P0, InHand(view, "planet.andromeda"), StarSystemId.Andromeda, true), view));
        }

        [Test]
        public void RoguePlanetPlays_SayWhenTheyAreUnassigned()
        {
            // "Planets to place": Player 1 holds a Rogue Planet and has another one unassigned.
            var view = Scenarios.Find(Scenarios.PlanetsToPlace).CreateGame().ViewFor(P0);
            var unassigned = view.UnassignedRoguePlanets[P0].Single().InstanceId;

            Assert.AreEqual("place a Rogue Planet unassigned", Describe(new PlacePlanet(P0, InHand(view, "rogue.planet"), null), view));
            Assert.AreEqual("move a Rogue Planet to Orion", Describe(new MovePlanet(P0, unassigned, StarSystemId.Orion), view));
            Assert.AreEqual("make a Rogue Planet unassigned", Describe(new MovePlanet(P0, unassigned, null), view));
        }

        [Test]
        public void Actions_NameTheirTarget()
        {
            var view = View();

            Assert.AreEqual("play Bounty on Grace", Describe(new PlayAction(P0, InHand(view, "action.bounty"), P1), view));
            Assert.AreEqual("levy Orion Tax on Linus with Universal Tax Levy",
                Describe(new PlayTaxLevy(P0, InHand(view, "tax.universal"), StarSystemId.Orion, P2), view));
            Assert.AreEqual("swap their Orion Planet for Grace's Lyra Planet",
                Describe(new PlayPlanetSwap(P0, InHand(view, "action.planet-swap"), OnTable(view, P0, "planet.orion"),
                    OnTable(view, P1, "planet.lyra")), view));
            Assert.AreEqual("invade Grace's Complete System Lyra",
                Describe(new PlaySystemInvasion(P0, InHand(view, "action.bounty"), OnTable(view, P1, "planet.lyra")), view));
        }

        [Test]
        public void PaymentsAndDiscards_ListTheirCards()
        {
            var view = View();
            var vault = view.Vaults[P0].Single(c => c.Definition.Id == "money.5").InstanceId;

            Assert.AreEqual("pay with 5 Cr and an Orion Planet",
                Describe(new PayDebt(P0, new[] { vault, OnTable(view, P0, "planet.orion") }), view));
            Assert.AreEqual("pay with nothing", Describe(new PayDebt(P0, new int[0]), view));
            Assert.AreEqual("discard Bounty and 1 Cr",
                Describe(new DiscardCards(P0, new[] { InHand(view, "action.bounty"), InHand(view, "money.1") }), view));
        }

        [Test]
        public void APlacementOfReceivedPlanets_NamesEachPlanetsStarSystem()
        {
            var view = View();
            var systems = new Dictionary<int, StarSystemId>
            {
                [InHand(view, "planet.andromeda")] = StarSystemId.Andromeda,
                [OnTable(view, P0, "dual.phoenix-orion")] = StarSystemId.Phoenix,
            };

            Assert.AreEqual("place an Andromeda Planet in Andromeda and a Phoenix / Orion Dual Planet in Phoenix",
                Describe(new PlaceReceivedPlanets(P0, systems), view));
        }
    }
}
