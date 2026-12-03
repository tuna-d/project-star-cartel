using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    /// <summary>
    /// Decision 21 "Why can't I": the play menu of a selected card lists every way to play it, the ones not legal now
    /// locked with one plain-English reason, and END TURN over the Hand limit carries its reason before it is pressed.
    /// </summary>
    public class LockedOptionsSessionTests
    {
        /// <summary>
        /// A two-player session on P0's second turn with all three plays left. On their first turn P0 put down
        /// <paramref name="p0Table"/> in order (an add-on on the Star System put down before it); P1 put down
        /// <paramref name="p1Table"/> the same way. P0 now also holds <paramref name="card"/>.
        /// </summary>
        private static HotSeatSession Ready(CardDefinition[] p0Table, CardDefinition[] p1Table, CardDefinition card)
        {
            var game = GameWhere(p0Table.Concat(new[] { card }).ToArray(), p1Table);
            PutDown(game, P0, p0Table);
            GameAssert.Accepted(game, new EndTurn(P0));
            PutDown(game, P1, p1Table);
            GameAssert.Accepted(game, new EndTurn(P1));
            return HotSeatSession.Start(game, openHands: true);
        }

        private static void PutDown(Game game, PlayerId player, CardDefinition[] table)
        {
            var system = StarSystemId.Lyra;
            foreach (var placed in table)
            {
                if (!placed.IsPlanet && !placed.IsAddOn) continue;
                var id = InHand(game, player, placed).InstanceId;
                if (placed.IsAddOn)
                {
                    GameAssert.Accepted(game, new PlaceAddOn(player, id, system));
                    continue;
                }
                system = placed.Systems[0];
                GameAssert.Accepted(game, new PlacePlanet(player, id, system));
            }
        }

        private static PlayOption[] MenuOf(HotSeatSession session, CardDefinition card)
        {
            session.SelectCard(session.Screen.Hand.First(c => c.Definition == card).InstanceId);
            return session.Screen.PlayOptions.ToArray();
        }

        [Test]
        public void ARegionalTaxLevyWithoutTheSystemsItTaxes_ListsChargeTaxLockedWithTheReason()
        {
            var session = Ready(new[] { Orion }, new[] { Phoenix }, Regional);

            var menu = MenuOf(session, Regional);

            var charge = menu.Single(o => o.Label == "Charge every opponent Tax");
            Assert.IsTrue(charge.IsLocked);
            Assert.AreEqual("No Draco or Andromeda on your table yet.", charge.LockReason);
            Assert.AreEqual(PlayKind.Primary, charge.Kind);
            Assert.IsFalse(menu.Single(o => o.Kind == PlayKind.Vault).IsLocked);
        }

        [Test]
        public void ChoosingALockedOption_DoesNothing_AndLeavesTheMenuOpen()
        {
            var session = Ready(new[] { Orion }, new[] { Phoenix }, Regional);
            var menu = MenuOf(session, Regional);

            session.ChoosePlay(System.Array.FindIndex(menu, o => o.IsLocked));

            Assert.IsNotNull(session.Screen.SelectedCard);
            Assert.AreEqual(menu.Length, session.Screen.PlayOptions.Count);
            Assert.AreEqual(3, session.Screen.View.PlaysLeft);
            Assert.IsNull(session.Screen.Rejection);
        }

        [Test]
        public void ALockedOption_SitsBetweenThePlaysAndTheVault()
        {
            var session = Ready(new[] { Orion }, new[] { Phoenix }, Regional);

            var menu = MenuOf(session, Regional);

            CollectionAssert.AreEqual(new[] { "Primary: Charge every opponent Tax", "Vault: Put in Vault" },
                menu.Select(o => $"{o.Kind}: {o.Label.Split('(')[0].Trim()}"));
        }

        [Test]
        public void ARogueWithoutAPlanetToJoin_PlacesUnassignedAndListsPlacingInAStarSystemLocked()
        {
            var session = Ready(new CardDefinition[0], new[] { Phoenix }, Rogue);

            var menu = MenuOf(session, Rogue);

            CollectionAssert.AreEqual(new[] { "Place unassigned", "Place in a Star System" }, menu.Select(o => o.Label));
            Assert.IsFalse(menu[0].IsLocked);
            Assert.AreEqual("No Planet of yours has room for a Rogue Planet.", menu[1].LockReason);
        }

        private static IEnumerable<TestCaseData> LockedKinds()
        {
            yield return Locked("A Universal Tax Levy with no Planet", Universal, new CardDefinition[0], new[] { Phoenix },
                "Charge a player Tax", "You have no Planet on your table to charge Tax for.");
            yield return Locked("A Spy Satellite with nothing to steal", SpySatellite, new[] { Orion }, new[] { Money1 },
                "Steal a Planet", "No opponent has a Planet outside a Complete System.");
            yield return Locked("A Planet Swap with no Planet to give", PlanetSwap, new CardDefinition[0], new[] { Phoenix },
                "Swap Planets", "You have no Planet to give.");
            yield return Locked("A Planet Swap with nothing to take", PlanetSwap, new[] { Orion }, new[] { Money1 },
                "Swap Planets", "No opponent has a Planet outside a Complete System.");
            yield return Locked("A System Invasion with no Complete System to take", SystemInvasion, new[] { Orion }, new[] { Phoenix },
                "Invade a Complete System", "No opponent has a Complete System.");
            yield return Locked("A Space Station with no Complete System", SpaceStation, new[] { Lyra }, new[] { Phoenix },
                "Place on a Complete System", "You have no Complete System yet.");
            yield return Locked("An Orbital Colony with no Space Station", OrbitalColony, new[] { Lyra, Lyra }, new[] { Phoenix },
                "Place on a Space Station", "You have no Space Station yet.");
            yield return Locked("A Double Tax with no Tax Levy in hand", DoubleTax, new[] { Orion }, new[] { Phoenix },
                "Play with a Tax Levy", "You have no Tax Levy in hand.");
            yield return Locked("A Raise Shields on your own turn", RaiseShields, new[] { Orion }, new[] { Phoenix },
                "Raise Shields", "Only in answer to an action played against you.");
        }

        private static TestCaseData Locked(string name, CardDefinition card, CardDefinition[] p0, CardDefinition[] p1, string label, string reason) =>
            new TestCaseData(card, p0, p1, label, reason).SetName(name);

        [TestCaseSource(nameof(LockedKinds))]
        public void AnOptionThatIsNotLegalNow_IsListedLockedWithItsReason(CardDefinition card, CardDefinition[] p0, CardDefinition[] p1, string label, string reason)
        {
            var menu = MenuOf(Ready(p0, p1, card), card);

            var locked = menu.Single(o => o.IsLocked);
            Assert.AreEqual(label, locked.Label);
            Assert.AreEqual(reason, locked.LockReason);
            Assert.AreEqual(PlayKind.Vault, menu.Last().Kind, "The Vault stays last.");
            Assert.IsFalse(menu.Last().IsLocked);
        }

        private static IEnumerable<TestCaseData> NeverLockedKinds()
        {
            yield return new TestCaseData(Money3).SetName("A Crystal card");
            yield return new TestCaseData(Orion).SetName("A Planet");
            yield return new TestCaseData(PhoenixOrion).SetName("A Dual Planet");
            yield return new TestCaseData(Bounty).SetName("A Bounty");
            yield return new TestCaseData(GalacticGala).SetName("A Galactic Gala");
            yield return new TestCaseData(WarpJump).SetName("A Warp Jump");
        }

        [TestCaseSource(nameof(NeverLockedKinds))]
        public void ACardWhoseEveryWayIsLegalWheneverItCanBePlayed_ListsNoLockedOption(CardDefinition card)
        {
            var menu = MenuOf(Ready(new CardDefinition[0], new[] { Money1 }, card), card);

            Assert.IsNotEmpty(menu);
            Assert.IsFalse(menu.Any(o => o.IsLocked));
        }

        [Test]
        public void ALegalOption_HasNoLockReason()
        {
            var legal = MenuOf(Ready(new[] { Andromeda }, new[] { Phoenix }, Regional), Regional);
            Assert.IsTrue(legal.All(o => !o.IsLocked && o.LockReason == null));
        }
    }
}
