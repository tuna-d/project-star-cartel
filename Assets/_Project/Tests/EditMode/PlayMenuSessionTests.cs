using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    /// <summary>
    /// The order and kinds of a selected card's <see cref="ScreenModel.PlayOptions"/> for every card kind, through the
    /// <see cref="HotSeatSession"/>: the plays that use the card for what it does first, the ones not legal now locked after them, putting it in the Vault last.
    /// </summary>
    public class PlayMenuSessionTests
    {
        private static readonly CardDefinition[] OwnTable = { Lyra, Lyra, Andromeda };
        private static readonly CardDefinition[] OwnTableWithASpaceStation = { Lyra, Lyra, SpaceStation };

        /// <summary>
        /// A two-player session on P0's second turn, with all three plays left. On their first turn P0 put down
        /// <paramref name="p0Table"/> in order, an add-on on the Star System put down before it; P1 put down a Phoenix
        /// Planet and a Complete System of Draco. P0 now also holds <paramref name="card"/>.
        /// </summary>
        private static HotSeatSession Ready(CardDefinition[] p0Table, CardDefinition card)
        {
            var p1Table = new[] { Phoenix, Draco, Draco };
            var game = GameWhere(p0Table.Concat(new[] { card }).ToArray(), p1Table);
            var system = StarSystemId.Lyra;
            foreach (var placed in p0Table)
            {
                var id = InHand(game, P0, placed).InstanceId;
                if (placed.IsAddOn)
                {
                    GameAssert.Accepted(game, new PlaceAddOn(P0, id, system));
                    continue;
                }
                system = placed.Systems[0];
                GameAssert.Accepted(game, new PlacePlanet(P0, id, system));
            }
            GameAssert.Accepted(game, new EndTurn(P0));
            GameAssert.Accepted(game, new PlacePlanet(P1, InHand(game, P1, Phoenix).InstanceId, StarSystemId.Phoenix));
            GameAssert.Accepted(game, new PlacePlanet(P1, InHand(game, P1, Draco).InstanceId, StarSystemId.Draco));
            GameAssert.Accepted(game, new PlacePlanet(P1, InHand(game, P1, Draco).InstanceId, StarSystemId.Draco));
            GameAssert.Accepted(game, new EndTurn(P1));
            return HotSeatSession.Start(game, openHands: true);
        }

        /// <summary>Each option of the open play menu as its kind and label, such as "Vault: Put in Vault (3 Cr)".</summary>
        private static IEnumerable<string> Menu(HotSeatSession session) =>
            session.Screen.PlayOptions.Select(o => $"{o.Kind}: {o.Label}");

        private static IEnumerable<string> MenuOf(CardDefinition card, CardDefinition[] p0Table = null)
        {
            var session = Ready(p0Table ?? OwnTable, card);
            session.SelectCard(session.Screen.View.Hand.First(c => c.Definition == card).InstanceId);
            return Menu(session);
        }

        private static IEnumerable<TestCaseData> EveryCardKind()
        {
            yield return Case("A Crystal card", Money3, OwnTable, "Vault: Put in Vault (3<sprite=\"CutGem\" name=\"cut-gem\" tint=1>)");
            yield return Case("A Planet", Orion, OwnTable, "Primary: Place in Orion");
            yield return Case("A Dual Planet", PhoenixOrion, OwnTable, "Primary: Place in Phoenix", "Primary: Place in Orion");
            yield return Case("A Rogue Planet", Rogue, OwnTable, "Primary: Place unassigned", "Primary: Place in a Star System");
            yield return Case("A Regional Tax Levy", Regional, OwnTable, "Primary: Charge every opponent Tax", "Vault: Put in Vault (1<sprite=\"CutGem\" name=\"cut-gem\" tint=1>)");
            yield return Case("A Universal Tax Levy", Universal, OwnTable, "Primary: Charge a player Tax", "Vault: Put in Vault (3<sprite=\"CutGem\" name=\"cut-gem\" tint=1>)");
            yield return Case("A Bounty", Bounty, OwnTable, "Primary: Charge a player 5<sprite=\"CutGem\" name=\"cut-gem\" tint=1>", "Vault: Put in Vault (3<sprite=\"CutGem\" name=\"cut-gem\" tint=1>)");
            yield return Case("A Galactic Gala", GalacticGala, OwnTable, "Primary: Charge every opponent 2<sprite=\"CutGem\" name=\"cut-gem\" tint=1>", "Vault: Put in Vault (2<sprite=\"CutGem\" name=\"cut-gem\" tint=1>)");
            yield return Case("A Warp Jump", WarpJump, OwnTable, "Primary: Draw 2 cards", "Vault: Put in Vault (1<sprite=\"CutGem\" name=\"cut-gem\" tint=1>)");
            yield return Case("A Spy Satellite", SpySatellite, OwnTable, "Primary: Steal a Planet", "Vault: Put in Vault (3<sprite=\"CutGem\" name=\"cut-gem\" tint=1>)");
            yield return Case("A Planet Swap", PlanetSwap, OwnTable, "Primary: Swap Planets", "Vault: Put in Vault (3<sprite=\"CutGem\" name=\"cut-gem\" tint=1>)");
            yield return Case("A System Invasion", SystemInvasion, OwnTable, "Primary: Invade a Complete System", "Vault: Put in Vault (5<sprite=\"CutGem\" name=\"cut-gem\" tint=1>)");
            yield return Case("A Space Station", SpaceStation, OwnTable, "Primary: Place on Lyra", "Vault: Put in Vault (3<sprite=\"CutGem\" name=\"cut-gem\" tint=1>)");
            yield return Case("An Orbital Colony", OrbitalColony, OwnTableWithASpaceStation, "Primary: Place on Lyra", "Vault: Put in Vault (4<sprite=\"CutGem\" name=\"cut-gem\" tint=1>)");
            yield return Case("A Double Tax", DoubleTax, OwnTable, "Primary: Play with a Tax Levy", "Vault: Put in Vault (1<sprite=\"CutGem\" name=\"cut-gem\" tint=1>)");
            yield return Case("A Raise Shields", RaiseShields, OwnTable, "Primary: Raise Shields", "Vault: Put in Vault (4<sprite=\"CutGem\" name=\"cut-gem\" tint=1>)");
        }

        private static TestCaseData Case(string name, CardDefinition card, CardDefinition[] p0Table, params string[] menu) =>
            new TestCaseData(card, p0Table, menu).SetName($"{name}'s menu: {string.Join(", ", menu)}");

        [TestCaseSource(nameof(EveryCardKind))]
        public void ThePlayMenu_PutsThePlaysFirstAndTheVaultLast(CardDefinition card, CardDefinition[] p0Table, string[] menu)
        {
            CollectionAssert.AreEqual(menu, MenuOf(card, p0Table));
        }

        [Test]
        public void ChoosingTheVaultOption_PutsTheCardInTheVault()
        {
            var session = Ready(OwnTable, Bounty);
            var bounty = session.Screen.View.Hand.First(c => c.Definition == Bounty).InstanceId;
            session.SelectCard(bounty);

            session.ChoosePlay(session.Screen.PlayOptions.ToList().FindIndex(o => o.Kind == PlayKind.Vault));

            Assert.IsTrue(session.Screen.View.Vaults[P0].Any(c => c.InstanceId == bounty));
        }

        [Test]
        public void CancellingTheSelection_ClosesTheMenuWithoutPlayingTheCard()
        {
            var session = Ready(OwnTable, Money3);
            var money = session.Screen.Hand.First(c => c.Definition == Money3).InstanceId;
            session.ClickCard(money);

            session.Cancel();

            Assert.IsNull(session.Screen.SelectedCard);
            Assert.IsEmpty(session.Screen.PlayOptions);
            Assert.IsFalse(session.Screen.CanCancel);
            Assert.IsTrue(session.Screen.Hand.Any(c => c.InstanceId == money));
            Assert.AreEqual(3, session.Screen.View.PlaysLeft);
            Assert.IsEmpty(session.Screen.EventsToPlay);
        }

        [Test]
        public void ClickingAnotherHandCard_ReplacesTheSelection()
        {
            var session = Ready(OwnTable, Money3);
            var hand = session.Screen.Hand;
            session.ClickCard(hand[0].InstanceId);

            session.ClickCard(hand[1].InstanceId);

            Assert.AreEqual(hand[1].InstanceId, session.Screen.SelectedCard);
            Assert.IsNotEmpty(session.Screen.PlayOptions);
            Assert.AreEqual(3, session.Screen.View.PlaysLeft);
        }

        [Test]
        public void ClickingAnotherHandCard_WhileConfirmingAPlay_ReplacesThePlay()
        {
            var session = Ready(OwnTable, Bounty);
            var bounty = session.Screen.Hand.First(c => c.Definition == Bounty).InstanceId;
            var other = session.Screen.Hand.First(c => c.InstanceId != bounty);
            session.ClickCard(bounty);
            session.ChoosePlay(0);

            session.ClickCard(other.InstanceId);

            Assert.AreEqual(other.InstanceId, session.Screen.SelectedCard);
            Assert.IsEmpty(session.Screen.SelectablePlayers);
            Assert.IsNull(session.Screen.Confirmation);
            Assert.IsNotEmpty(session.Screen.PlayOptions);
            Assert.AreEqual(3, session.Screen.View.PlaysLeft);
        }

        [Test]
        public void SelectingTheSelectedCardAgain_ClosesItsMenu()
        {
            var session = Ready(OwnTable, Money3);
            var money = session.Screen.View.Hand.First(c => c.Definition == Money3).InstanceId;
            session.SelectCard(money);

            session.ClickCard(money);

            Assert.IsNull(session.Screen.SelectedCard);
            Assert.IsEmpty(session.Screen.PlayOptions);
            Assert.IsFalse(session.Screen.CanCancel);
        }
    }
}
