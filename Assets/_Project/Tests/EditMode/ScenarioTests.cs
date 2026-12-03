using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    public class ScenarioTests
    {
        private static IEnumerable<Scenario> AllScenarios => Scenarios.All;

        [TestCaseSource(nameof(AllScenarios))]
        public void EveryScenario_StartsASessionWithItsScriptAccepted(Scenario scenario)
        {
            HotSeatSession session = null;

            Assert.DoesNotThrow(() => session = HotSeatSession.Start(scenario, openHands: true));
            Assert.AreEqual(scenario.PlayerCount, session.Screen.View.Tables.Count);
        }

        [TestCaseSource(nameof(AllScenarios))]
        public void EveryScenario_UsesOnlyCardsOfTheRealDeck(Scenario scenario)
        {
            var deck = DeckFactory.CreateDeck().GroupBy(d => d.Id).ToDictionary(g => g.Key, g => g.Count());

            foreach (var copies in scenario.Deck.GroupBy(d => d.Id))
                Assert.LessOrEqual(copies.Count(), deck[copies.Key], copies.Key);
        }

        [Test]
        public void Scenarios_HaveDistinctNames()
        {
            var names = Scenarios.All.Select(s => s.Name).ToList();

            CollectionAssert.AllItemsAreUnique(names);
            Assert.AreSame(Scenarios.All[0], Scenarios.Find(names[0]));
            Assert.IsNull(Scenarios.Find("No such scenario"));
        }

        [Test]
        public void TablesInPlay_OpensOnTheFirstPlayersTurnWithEveryKindOfTableShowing()
        {
            var session = HotSeatSession.Start(Scenarios.Find(Scenarios.TablesInPlay), openHands: true);

            var screen = session.Screen;
            Assert.AreEqual(P0, screen.Viewer);
            Assert.AreEqual(CoreInfo.MaxPlaysPerTurn, screen.View.PlaysLeft);
            Assert.IsFalse(screen.InputLocked);

            var orion = screen.View.Tables[P0].Single();
            Assert.AreEqual(StarSystemId.Orion, orion.System);
            Assert.AreEqual(3, orion.Cards.Count);
            Assert.IsTrue(orion.Cards.Any(c => c.Definition.Kind == CardKind.DualPlanet));
            Assert.AreEqual(5, screen.View.VaultValue(P0));

            var lyra = screen.View.Tables[P1].Single();
            Assert.IsTrue(lyra.IsComplete);
            Assert.IsNotNull(lyra.SpaceStation);
            Assert.IsNotNull(lyra.OrbitalColony);

            Assert.IsTrue(screen.View.Tables[P2].Single().IsComplete);
            Assert.AreEqual(10, screen.View.VaultValue(P2));
        }

        [Test]
        public void PlanetsToPlace_OpensWithEveryKindOfPlanetInHandAndWildcardPlanetsToMove()
        {
            var session = HotSeatSession.Start(Scenarios.Find(Scenarios.PlanetsToPlace), openHands: true);

            var screen = session.Screen;
            Assert.AreEqual(P0, screen.Viewer);
            Assert.AreEqual(CoreInfo.MaxPlaysPerTurn, screen.View.PlaysLeft);
            Assert.IsFalse(screen.InputLocked);

            var kinds = screen.View.Hand.Select(c => c.Definition.Kind).ToList();
            CollectionAssert.IsSupersetOf(kinds, new[] { CardKind.Money, CardKind.Planet, CardKind.DualPlanet, CardKind.RoguePlanet, CardKind.Action });

            var table = screen.View.Tables[P0];
            Assert.AreEqual(CardKind.DualPlanet, table.Single(g => g.System == StarSystemId.Orion).Cards.Single().Definition.Kind);
            var unassigned = screen.View.UnassignedRoguePlanets[P0];
            Assert.AreEqual(CardKind.RoguePlanet, unassigned.Single().Definition.Kind);
            Assert.IsTrue(table.SelectMany(g => g.Cards).Concat(unassigned).All(c => screen.SelectableCards.Contains(c.InstanceId)));
        }

        [Test]
        public void ScreenShowcase_StagesFourPlayersWithTheViewersFloorHandAndVaultFilled()
        {
            var session = HotSeatSession.Start(Scenarios.Find(Scenarios.ScreenShowcase), openHands: true);

            var screen = session.Screen;
            var p3 = new PlayerId(3);
            Assert.AreEqual(P0, screen.Viewer);
            Assert.AreEqual(4, screen.View.Tables.Count);
            Assert.AreEqual(CoreInfo.MaxPlaysPerTurn, screen.View.PlaysLeft);
            Assert.AreEqual(CoreInfo.MaxHandSizeAtTurnEnd, screen.View.Hand.Count);

            var table = screen.View.Tables[P0];
            Assert.AreEqual(5, table.Count);
            var lyra = table.Single(g => g.System == StarSystemId.Lyra);
            Assert.IsTrue(lyra.IsComplete);
            Assert.IsNotNull(lyra.SpaceStation);
            Assert.IsTrue(table.Single(g => g.System == StarSystemId.Phoenix).IsComplete);
            Assert.AreEqual(1, screen.View.UnassignedRoguePlanets[P0].Count);
            Assert.AreEqual(5, screen.View.VaultValue(P0));

            foreach (var opponent in new[] { P1, P2, p3 })
            {
                Assert.IsNotEmpty(screen.View.Tables[opponent], opponent.ToString());
                Assert.Greater(screen.View.VaultValue(opponent), 0, opponent.ToString());
            }
        }

        [Test]
        public void ScreenShowcase_IsTheSameSceneEveryTime()
        {
            var first = HotSeatSession.Start(Scenarios.Find(Scenarios.ScreenShowcase), openHands: true).Screen.View.Hand.Select(c => c.Definition.Id);
            var second = HotSeatSession.Start(Scenarios.Find(Scenarios.ScreenShowcase), openHands: true).Screen.View.Hand.Select(c => c.Definition.Id);

            CollectionAssert.AreEqual(first, second);
        }

        [Test]
        public void OverTheHandLimit_OpensOnTheFirstPlayersDiscard()
        {
            var session = HotSeatSession.Start(Scenarios.Find(Scenarios.OverTheHandLimit), openHands: true);

            var screen = session.Screen;
            Assert.AreEqual(P0, screen.Viewer);
            Assert.AreEqual(DecisionPanel.Discard, screen.Panel);
            Assert.AreEqual(2, ((DiscardDecision)screen.View.PendingDecision).Count);
            Assert.IsFalse(screen.InputLocked);
        }

        [Test]
        public void ActionsToPlay_OpensOnTheFirstPlayersTurnWithEveryActionPlayable()
        {
            var session = HotSeatSession.Start(Scenarios.Find(Scenarios.ActionsToPlay), openHands: true);

            var screen = session.Screen;
            Assert.AreEqual(P0, screen.Viewer);
            Assert.AreEqual(CoreInfo.MaxPlaysPerTurn, screen.View.PlaysLeft);
            Assert.IsFalse(screen.InputLocked);
            foreach (var action in new[] { ActionType.WarpJump, ActionType.Bounty, ActionType.GalacticGala })
            {
                var card = screen.View.Hand.First(c => c.Definition.ActionType == action);
                Assert.Contains(card.InstanceId, screen.SelectableCards.ToList(), action.ToString());
            }

            Assert.AreEqual(3, screen.View.VaultValue(P1));
            var draco = screen.View.Tables[P1].Single();
            Assert.AreEqual(StarSystemId.Draco, draco.System);
            CollectionAssert.AreEquivalent(new[] { CardKind.Planet, CardKind.RoguePlanet }, draco.Cards.Select(c => c.Definition.Kind));
            Assert.IsEmpty(screen.View.Vaults[P2]);
            Assert.IsEmpty(screen.View.Tables[P2]);
        }

        [Test]
        public void PaymentDue_OpensOnTheSecondPlayersPaymentLedger()
        {
            var session = HotSeatSession.Start(Scenarios.Find(Scenarios.PaymentDue), openHands: true);

            var screen = session.Screen;
            Assert.AreEqual(P1, screen.Viewer);
            Assert.AreEqual(DecisionPanel.Payment, screen.Panel);
            Assert.AreEqual("Pay Player 1 5<sprite=\"CutGem\" name=\"cut-gem\" tint=1> (0<sprite=\"CutGem\" name=\"cut-gem\" tint=1> chosen)", screen.PanelText);
            var rogue = screen.View.Tables[P1].Single().Cards.Single(c => c.Definition.Kind == CardKind.RoguePlanet);
            Assert.IsFalse(screen.SelectableCards.Contains(rogue.InstanceId));
            Assert.AreEqual(2, screen.SelectableCards.Count);
            Assert.IsFalse(screen.InputLocked);
        }

        [Test]
        public void TaxesToLevy_OpensOnTheFirstPlayersTurnWithBothTaxLeviesPlayableAndTwoDoubleTaxes()
        {
            var session = HotSeatSession.Start(Scenarios.Find(Scenarios.TaxesToLevy), openHands: true);

            var screen = session.Screen;
            Assert.AreEqual(P0, screen.Viewer);
            Assert.AreEqual(CoreInfo.MaxPlaysPerTurn, screen.View.PlaysLeft);
            Assert.IsFalse(screen.InputLocked);
            Assert.AreEqual(3, screen.View.Tax(P0, StarSystemId.Draco));
            Assert.AreEqual(4, screen.View.Tax(P0, StarSystemId.Andromeda));
            foreach (var kind in new[] { CardKind.RegionalTaxLevy, CardKind.UniversalTaxLevy })
            {
                var levy = screen.View.Hand.First(c => c.Definition.Kind == kind);
                Assert.Contains(levy.InstanceId, screen.SelectableCards.ToList(), kind.ToString());
            }
            Assert.AreEqual(2, screen.View.Hand.Count(c => c.Definition.ActionType == ActionType.DoubleTax));
            Assert.AreEqual(8, screen.View.VaultValue(P1));
            Assert.AreEqual(6, screen.View.VaultValue(P2));
        }

        [Test]
        public void PlanetsToTake_OpensWithEveryPlanetActionAndASpaceStationPlayable()
        {
            var session = HotSeatSession.Start(Scenarios.Find(Scenarios.PlanetsToTake), openHands: true);

            var screen = session.Screen;
            Assert.AreEqual(P0, screen.Viewer);
            Assert.AreEqual(CoreInfo.MaxPlaysPerTurn, screen.View.PlaysLeft);
            Assert.IsFalse(screen.InputLocked);
            var expectedMenus = new Dictionary<ActionType, string>
            {
                [ActionType.SpySatellite] = "Steal a Planet",
                [ActionType.PlanetSwap] = "Swap Planets",
                [ActionType.SystemInvasion] = "Invade a Complete System",
                [ActionType.SpaceStation] = "Place on Lyra",
            };
            foreach (var expected in expectedMenus)
            {
                session.SelectCard(screen.View.Hand.First(c => c.Definition.ActionType == expected.Key).InstanceId);
                CollectionAssert.Contains(session.Screen.PlayOptions.Select(o => o.Label), expected.Value, expected.Key.ToString());
            }

            session.SelectCard(screen.View.Hand.First(c => c.Definition.ActionType == ActionType.OrbitalColony).InstanceId);
            Assert.AreEqual(1, session.Screen.PlayOptions.Count(o => !o.IsLocked), "An Orbital Colony needs a Space Station first.");

            Assert.IsTrue(screen.View.Tables[P0].Single(g => g.System == StarSystemId.Lyra).IsComplete);
            CollectionAssert.Contains(screen.View.Tables[P1].SelectMany(g => g.Cards).Select(c => c.Definition.Kind), CardKind.DualPlanet);
            var draco = screen.View.Tables[P2].Single();
            Assert.IsTrue(draco.IsComplete);
            Assert.IsNotNull(draco.SpaceStation);
        }

        [Test]
        public void ShieldChainReady_OpensWithActionsAgainstPlayersWhoCanRaiseShields()
        {
            var session = HotSeatSession.Start(Scenarios.Find(Scenarios.ShieldChainReady), openHands: true);

            var screen = session.Screen;
            Assert.AreEqual(P0, screen.Viewer);
            Assert.AreEqual(CoreInfo.MaxPlaysPerTurn, screen.View.PlaysLeft);
            Assert.IsFalse(screen.InputLocked);
            Assert.AreEqual(3, screen.View.Tax(P0, StarSystemId.Draco));
            var hand = screen.View.Hand.Select(c => c.Definition).ToList();
            foreach (var action in new[] { ActionType.Bounty, ActionType.GalacticGala, ActionType.DoubleTax, ActionType.RaiseShields })
                Assert.IsTrue(hand.Any(d => d.ActionType == action), action.ToString());
            Assert.IsTrue(hand.Any(d => d.Kind == CardKind.RegionalTaxLevy));
            Assert.AreEqual(8, screen.View.VaultValue(P1));
            Assert.AreEqual(6, screen.View.VaultValue(P2));

            session.SelectCard(screen.View.Hand.First(c => c.Definition.ActionType == ActionType.Bounty).InstanceId);
            session.ChoosePlay(session.Screen.PlayOptions.Select(o => o.Label).ToList().IndexOf("Charge a player 5<sprite=\"CutGem\" name=\"cut-gem\" tint=1>"));
            session.SelectPlayer(P1);
            session.Confirm();
            session.PlaybackFinished();

            Assert.AreEqual(P1, session.Screen.Viewer);
            Assert.IsTrue(session.Screen.CanRaiseShields);
            Assert.AreEqual(2, session.Screen.View.Hand.Count(c => c.Definition.ActionType == ActionType.RaiseShields));
        }

        [Test]
        public void AddOnsAtStake_OpensOnAPaymentThatCanMoveASpaceStationToTheVault()
        {
            var session = HotSeatSession.Start(Scenarios.Find(Scenarios.AddOnsAtStake), openHands: true);

            var screen = session.Screen;
            Assert.AreEqual(P1, screen.Viewer);
            Assert.AreEqual(DecisionPanel.Payment, screen.Panel);
            Assert.AreEqual(1, screen.View.VaultValue(P1));
            var draco = screen.View.Tables[P1].Single();
            Assert.IsTrue(draco.IsComplete);

            session.ToggleCard(draco.Cards[0].InstanceId);
            session.ToggleCard(screen.View.Vaults[P1].Single().InstanceId);
            session.Confirm();

            var moved = session.Screen.EventsToPlay.OfType<AddOnsMovedToVault>().Single();
            CollectionAssert.AreEqual(new[] { draco.SpaceStation }, moved.Cards);
        }

        [Test]
        public void OneMoveFromWinning_OpensWithTheWinningPlanetInHand()
        {
            var session = HotSeatSession.Start(Scenarios.Find(Scenarios.OneMoveFromWinning), openHands: true);
            session.PlaybackFinished();
            var screen = session.Screen;
            var view = screen.View;

            Assert.AreEqual(P0, screen.Viewer);
            Assert.IsNull(screen.WinnerScreen);
            Assert.AreEqual(2, view.Tables[P0].Count(g => g.IsComplete));
            Assert.IsTrue(view.Tables[P0].Any(g => g.AddOns.Any()));

            var draco = view.Hand.First(c => c.Definition.Id == "planet.draco");
            session.SelectCard(draco.InstanceId);
            session.ChoosePlay(session.Screen.PlayOptions.Select(o => o.Label).ToList().IndexOf("Place in Draco"));
            session.PlaybackFinished();

            CollectionAssert.AreEqual(new[] { P0 }, session.Screen.WinnerScreen.Winners);
            Assert.AreEqual(3, session.Screen.WinnerScreen.CompleteSystems[P0].Count);
        }
    }
}
