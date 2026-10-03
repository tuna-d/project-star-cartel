using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    /// <summary>
    /// Spy Satellite, Planet Swap, System Invasion, add-ons, placing received Wildcard Planets and inspecting an
    /// opponent's Table, through the <see cref="HotSeatSession"/>.
    /// </summary>
    public class PlanetActionSessionTests
    {
        private static readonly CardDefinition[] Nothing = new CardDefinition[0];

        /// <summary>
        /// A three-player session on P0's second turn, with all three plays left. On their first turns each player put
        /// the cards of their table down in order (up to three): a Rogue Planet in Draco, another Planet in its first
        /// Star System, an add-on on the Star System put down before it. P0 now also holds <paramref name="p0Cards"/>.
        /// </summary>
        private static HotSeatSession Ready(CardDefinition[] p0Table, CardDefinition[] p1Table, CardDefinition[] p2Table,
            params CardDefinition[] p0Cards)
        {
            // Each opponent holds a Raise Shields, so they are asked to answer an action.
            var game = GameWhere(p0Table.Concat(p0Cards).ToArray(), p1Table.Append(RaiseShields).ToArray(),
                p2Table.Append(RaiseShields).ToArray());
            var tables = new[] { p0Table, p1Table, p2Table };
            for (var p = 0; p < tables.Length; p++)
            {
                var player = new PlayerId(p);
                var system = StarSystemId.Draco;
                foreach (var card in tables[p])
                {
                    var id = InHand(game, player, card).InstanceId;
                    if (card.IsAddOn)
                    {
                        GameAssert.Accepted(game, new PlaceAddOn(player, id, system));
                        continue;
                    }
                    system = card.Kind == CardKind.RoguePlanet ? StarSystemId.Draco : card.Systems[0];
                    GameAssert.Accepted(game, new PlacePlanet(player, id, system));
                }
                GameAssert.Accepted(game, new EndTurn(player));
            }
            return HotSeatSession.Start(game, openHands: true);
        }

        private static int IdOf(HotSeatSession session, CardDefinition definition) =>
            session.Screen.View.Hand.First(c => c.Definition == definition).InstanceId;

        private static Card OnTable(HotSeatSession session, PlayerId owner, CardDefinition definition, int skip = 0) =>
            TableCards(session, owner).Where(c => c.Definition == definition).Skip(skip).First();

        private static int IdOn(HotSeatSession session, PlayerId owner, CardDefinition definition) =>
            OnTable(session, owner, definition).InstanceId;

        private static IEnumerable<Card> TableCards(HotSeatSession session, PlayerId owner) =>
            session.Screen.View.Tables[owner].SelectMany(g => g.Cards);

        private static void Play(HotSeatSession session, CardDefinition card, string option)
        {
            session.SelectCard(IdOf(session, card));
            var index = session.Screen.PlayOptions.Select(o => o.Label).ToList().IndexOf(option);
            Assert.GreaterOrEqual(index, 0, $"\"{option}\" is not in the menu: {string.Join(", ", session.Screen.PlayOptions)}");
            session.ChoosePlay(index);
        }

        /// <summary>Confirms the play waiting to be confirmed, has its target accept it and plays every event.</summary>
        private static void ConfirmAndAccept(HotSeatSession session)
        {
            session.Confirm();
            session.PlaybackFinished();
            session.AcceptAction();
            session.PlaybackFinished();
        }

        // --- Spy Satellite ---

        [Test]
        public void ASpySatellitesMenu_OffersStealingAPlanet()
        {
            var session = Ready(Nothing, new[] { Orion }, Nothing, SpySatellite);

            session.SelectCard(IdOf(session, SpySatellite));

            CollectionAssert.AreEqual(new[] { "Steal a Planet", "Put in Vault (3 Cr)" }, session.Screen.PlayOptions.Select(o => o.Label));
        }

        [Test]
        public void StealingAPlanet_HighlightsOnlyOpponentsPlanetsOutsideCompleteSystems()
        {
            var session = Ready(new[] { Phoenix }, new[] { Draco, Draco, Orion }, new[] { Lyra }, SpySatellite);

            Play(session, SpySatellite, "Steal a Planet");

            var screen = session.Screen;
            var expected = new[] { OnTable(session, P1, Orion).InstanceId, OnTable(session, P2, Lyra).InstanceId };
            CollectionAssert.AreEquivalent(expected, screen.HighlightedCards);
            CollectionAssert.AreEquivalent(expected, screen.SelectableCards);
            Assert.AreEqual("Choose a Planet to take", screen.TargetText);
            StringAssert.Contains("choose a Planet to take, or cancel", screen.Prompt);
            Assert.IsNull(screen.Confirmation);
            Assert.IsTrue(screen.CanCancel);
        }

        [Test]
        public void ClickingAHighlightedPlanet_AsksToConfirmTheSteal()
        {
            var session = Ready(Nothing, new[] { Orion }, new[] { Lyra }, SpySatellite);
            Play(session, SpySatellite, "Steal a Planet");

            session.ClickCard(OnTable(session, P1, Orion).InstanceId);

            var screen = session.Screen;
            Assert.AreEqual("Steal Player 2's Orion Planet", screen.Confirmation);
            Assert.IsTrue(screen.CanConfirm);
            StringAssert.Contains("Click a target to change or clear it, then confirm or cancel", screen.Prompt);
            CollectionAssert.AreEqual(new[] { OnTable(session, P1, Orion).InstanceId }, screen.TargetedCards);
            CollectionAssert.AreEqual(new[] { OnTable(session, P2, Lyra).InstanceId }, screen.HighlightedCards,
                "The other Planet can still be clicked instead.");
        }

        [Test]
        public void ClickingAnotherPlanet_WhileConfirmingASteal_SwitchesToIt()
        {
            var session = Ready(Nothing, new[] { Orion }, new[] { Lyra }, SpySatellite);
            var orion = OnTable(session, P1, Orion);
            var lyra = OnTable(session, P2, Lyra);
            Play(session, SpySatellite, "Steal a Planet");
            session.ClickCard(orion.InstanceId);

            session.ClickCard(lyra.InstanceId);

            var screen = session.Screen;
            Assert.AreEqual("Steal Player 3's Lyra Planet", screen.Confirmation);
            CollectionAssert.AreEqual(new[] { lyra.InstanceId }, screen.TargetedCards);
            CollectionAssert.AreEqual(new[] { orion.InstanceId }, screen.HighlightedCards);
            session.Confirm();
            session.PlaybackFinished();
            Assert.AreSame(lyra, ((ShieldDecision)session.Screen.View.PendingDecision).Action.Planet);
        }

        [Test]
        public void ClickingTheChosenPlanetAgain_ClearsIt()
        {
            var session = Ready(Nothing, new[] { Orion }, new[] { Lyra }, SpySatellite);
            var orion = OnTable(session, P1, Orion).InstanceId;
            var lyra = OnTable(session, P2, Lyra).InstanceId;
            Play(session, SpySatellite, "Steal a Planet");
            session.ClickCard(orion);

            session.ClickCard(orion);

            var screen = session.Screen;
            Assert.IsNull(screen.Confirmation);
            Assert.IsFalse(screen.CanConfirm);
            Assert.IsEmpty(screen.TargetedCards);
            CollectionAssert.AreEquivalent(new[] { orion, lyra }, screen.HighlightedCards);
            Assert.AreEqual("Choose a Planet to take", screen.TargetText);
            Assert.IsTrue(screen.CanCancel);
        }

        [Test]
        public void ClickingACardThatIsNotHighlighted_WhileConfirmingASteal_IsIgnored()
        {
            var session = Ready(Nothing, new[] { Draco, Draco, Orion }, new[] { Lyra }, SpySatellite, Money1);
            var draco = OnTable(session, P1, Draco).InstanceId;
            Play(session, SpySatellite, "Steal a Planet");
            session.ClickCard(OnTable(session, P1, Orion).InstanceId);

            CollectionAssert.DoesNotContain(session.Screen.SelectableCards, draco);
            session.ClickCard(draco);

            Assert.AreEqual("Steal Player 2's Orion Planet", session.Screen.Confirmation);
        }

        [Test]
        public void ClickingACardThatIsNotHighlighted_WhileChoosingAPlanet_IsIgnored()
        {
            var session = Ready(Nothing, new[] { Draco, Draco, Orion }, new[] { Lyra }, SpySatellite, Money1);
            Play(session, SpySatellite, "Steal a Planet");

            session.ClickCard(OnTable(session, P1, Draco).InstanceId);

            Assert.IsNull(session.Screen.Confirmation);
            Assert.AreEqual(2, session.Screen.HighlightedCards.Count);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ClickingAnotherHandCard_ReplacesAStealWhileChoosingOrConfirming(bool confirm)
        {
            var session = Ready(Nothing, new[] { Orion }, new[] { Lyra }, SpySatellite, Money1);
            Play(session, SpySatellite, "Steal a Planet");
            if (confirm) session.ClickCard(OnTable(session, P1, Orion).InstanceId);
            var money = IdOf(session, Money1);

            session.ClickCard(money);

            Assert.AreEqual(money, session.Screen.SelectedCard);
            Assert.IsNotEmpty(session.Screen.PlayOptions);
            Assert.IsNull(session.Screen.Confirmation);
            Assert.IsEmpty(session.Screen.HighlightedCards);
            Assert.IsNull(session.Screen.InspectedPlayer);
            Assert.AreEqual(3, session.Screen.View.PlaysLeft);
        }

        [Test]
        public void WithOnePlanetToTake_ASpySatelliteGoesStraightToConfirming()
        {
            var session = Ready(Nothing, new[] { Orion }, Nothing, SpySatellite);

            Play(session, SpySatellite, "Steal a Planet");

            Assert.AreEqual("Steal Player 2's Orion Planet", session.Screen.Confirmation);
        }

        [Test]
        public void ConfirmingTheSteal_PlaysSpySatelliteAgainstThePlanetsOwner()
        {
            var session = Ready(Nothing, new[] { Orion }, new[] { Lyra }, SpySatellite);
            var lyra = OnTable(session, P2, Lyra);
            Play(session, SpySatellite, "Steal a Planet");
            session.ClickCard(lyra.InstanceId);

            session.Confirm();
            session.PlaybackFinished();

            var shield = (ShieldDecision)session.Screen.View.PendingDecision;
            Assert.AreEqual(P2, shield.Action.Target);
            Assert.AreSame(lyra, shield.Action.Planet);
            Assert.AreEqual("Player 1 played Spy Satellite on you: they take your Lyra Planet", session.Screen.PanelText);
        }

        [Test]
        public void AnAcceptedSteal_MovesThePlanetAndPlaysItsEvent()
        {
            var session = Ready(Nothing, new[] { Orion }, Nothing, SpySatellite);
            var orion = OnTable(session, P1, Orion);
            Play(session, SpySatellite, "Steal a Planet");

            session.Confirm();
            session.PlaybackFinished();
            session.AcceptAction();

            Assert.AreSame(orion, session.Screen.EventsToPlay.OfType<PlanetStolen>().Single().Card);
            session.PlaybackFinished();
            CollectionAssert.AreEqual(new[] { orion }, TableCards(session, P0));
        }

        // --- inspecting an opponent's Table ---

        [Test]
        public void InspectPlayer_EnlargesAnOpponentsTable_UntilItIsClosed()
        {
            var session = Ready(Nothing, new[] { Orion }, Nothing);
            Assert.IsNull(session.Screen.InspectedPlayer);

            session.InspectPlayer(P1);
            Assert.AreEqual(P1, session.Screen.InspectedPlayer);

            session.InspectPlayer(P2);
            Assert.AreEqual(P2, session.Screen.InspectedPlayer);

            session.CloseInspection();
            Assert.IsNull(session.Screen.InspectedPlayer);
        }

        [Test]
        public void InspectPlayer_IsIgnoredForTheViewer_AndWhileEventsPlay()
        {
            var session = Ready(Nothing, Nothing, Nothing, Money1);

            session.InspectPlayer(P0);
            Assert.IsNull(session.Screen.InspectedPlayer);

            session.SelectCard(IdOf(session, Money1));
            session.ChoosePlay(0);
            Assert.IsTrue(session.Screen.InputLocked);
            session.InspectPlayer(P1);
            Assert.IsNull(session.Screen.InspectedPlayer);
        }

        [Test]
        public void Cancel_WithNoPlayInProgress_ClosesTheInspection()
        {
            var session = Ready(Nothing, Nothing, Nothing);
            session.InspectPlayer(P1);
            Assert.IsTrue(session.Screen.CanCancel);

            session.Cancel();

            Assert.IsNull(session.Screen.InspectedPlayer);
            Assert.IsFalse(session.Screen.CanCancel);
        }

        [Test]
        public void ChoosingAPlanet_WhenAllOfThemAreOnOneOpponentsTable_OpensThatTable()
        {
            var session = Ready(Nothing, Nothing, new[] { Lyra, Orion }, SpySatellite);

            Play(session, SpySatellite, "Steal a Planet");

            Assert.AreEqual(P2, session.Screen.InspectedPlayer);
        }

        [Test]
        public void CancellingThePlay_ClosesTheTableItOpened_ButNotOneThePlayerOpened()
        {
            var session = Ready(Nothing, new[] { Orion }, new[] { Lyra, Orion }, SpySatellite);
            Play(session, SpySatellite, "Steal a Planet");
            Assert.IsNull(session.Screen.InspectedPlayer);

            session.InspectPlayer(P2);
            session.Cancel();
            Assert.AreEqual(P2, session.Screen.InspectedPlayer, "The player opened this Table themselves.");

            var opened = Ready(Nothing, Nothing, new[] { Lyra, Orion }, SpySatellite);
            Play(opened, SpySatellite, "Steal a Planet");
            opened.Cancel();
            Assert.IsNull(opened.Screen.InspectedPlayer);
        }

        [Test]
        public void ChoosingAPlanet_OnSeveralOpponentsTables_LeavesTheInspectionAsItIs()
        {
            var session = Ready(Nothing, new[] { Orion }, new[] { Lyra }, SpySatellite);

            Play(session, SpySatellite, "Steal a Planet");

            Assert.IsNull(session.Screen.InspectedPlayer);
        }

        [Test]
        public void SubmittingAPlay_ClosesTheInspection()
        {
            var session = Ready(Nothing, new[] { Orion }, new[] { Lyra }, SpySatellite);
            session.InspectPlayer(P1);
            Play(session, SpySatellite, "Steal a Planet");
            session.ClickCard(OnTable(session, P1, Orion).InstanceId);

            session.Confirm();

            Assert.IsNull(session.Screen.InspectedPlayer);
        }

        // --- Planet Swap ---

        [Test]
        public void APlanetSwapsMenu_OffersSwappingPlanets_OnlyWithAPlanetToGive()
        {
            var withPlanet = Ready(new[] { Phoenix }, new[] { Orion }, Nothing, PlanetSwap);
            withPlanet.SelectCard(IdOf(withPlanet, PlanetSwap));
            CollectionAssert.AreEqual(new[] { "Swap Planets", "Put in Vault (3 Cr)" }, withPlanet.Screen.PlayOptions.Select(o => o.Label));

            var withoutPlanet = Ready(Nothing, new[] { Orion }, Nothing, PlanetSwap);
            withoutPlanet.SelectCard(IdOf(withoutPlanet, PlanetSwap));
            CollectionAssert.AreEqual(new[] { "Put in Vault (3 Cr)" }, withoutPlanet.Screen.PlayOptions.Select(o => o.Label));
        }

        [Test]
        public void SwappingPlanets_ChoosesThePlanetToTake_ThenOneOfYoursToGive()
        {
            var session = Ready(new[] { Draco, Draco, Phoenix }, new[] { Orion }, new[] { Lyra }, PlanetSwap);

            Play(session, PlanetSwap, "Swap Planets");
            CollectionAssert.AreEquivalent(new[] { OnTable(session, P1, Orion).InstanceId, OnTable(session, P2, Lyra).InstanceId },
                session.Screen.HighlightedCards);
            Assert.AreEqual("Choose a Planet to take", session.Screen.TargetText);

            session.ClickCard(OnTable(session, P2, Lyra).InstanceId);

            // P0's Draco is complete, so only the Phoenix Planet can be given; with one choice the swap goes to confirming.
            Assert.AreEqual("Swap your Phoenix Planet for Player 3's Lyra Planet", session.Screen.Confirmation);
        }

        [Test]
        public void WithSeveralPlanetsToGive_TheSwapHighlightsTheViewersOwnPlanets()
        {
            var session = Ready(new[] { Phoenix, Orion }, new[] { Lyra }, Nothing, PlanetSwap);
            Play(session, PlanetSwap, "Swap Planets");

            var screen = session.Screen;
            CollectionAssert.AreEquivalent(new[] { OnTable(session, P0, Phoenix).InstanceId, OnTable(session, P0, Orion).InstanceId },
                screen.HighlightedCards);
            Assert.AreEqual("Choose one of your Planets to give", screen.TargetText);
            StringAssert.Contains("choose one of your Planets to give, or cancel", screen.Prompt);

            session.ClickCard(OnTable(session, P0, Orion).InstanceId);

            Assert.AreEqual("Swap your Orion Planet for Player 2's Lyra Planet", session.Screen.Confirmation);
        }

        [Test]
        public void TheTakenAndTheGivenPlanet_CanEachBeSwitchedOnTheirOwn()
        {
            var session = Ready(new[] { Phoenix, Orion }, new[] { Lyra }, new[] { Andromeda }, PlanetSwap);
            Play(session, PlanetSwap, "Swap Planets");
            session.ClickCard(IdOn(session, P1, Lyra));
            session.ClickCard(IdOn(session, P0, Phoenix));
            Assert.AreEqual("Swap your Phoenix Planet for Player 2's Lyra Planet", session.Screen.Confirmation);
            CollectionAssert.AreEquivalent(new[] { IdOn(session, P1, Lyra), IdOn(session, P0, Phoenix) }, session.Screen.TargetedCards);
            CollectionAssert.AreEquivalent(new[] { IdOn(session, P2, Andromeda), IdOn(session, P0, Orion) }, session.Screen.HighlightedCards);

            session.ClickCard(IdOn(session, P2, Andromeda));
            Assert.AreEqual("Swap your Phoenix Planet for Player 3's Andromeda Planet", session.Screen.Confirmation);

            session.ClickCard(IdOn(session, P0, Orion));
            Assert.AreEqual("Swap your Orion Planet for Player 3's Andromeda Planet", session.Screen.Confirmation);

            session.Confirm();
            session.PlaybackFinished();
            var action = ((ShieldDecision)session.Screen.View.PendingDecision).Action;
            Assert.AreEqual(P2, action.Target);
            Assert.AreEqual(IdOn(session, P2, Andromeda), action.Planet.InstanceId);
            Assert.AreEqual(IdOn(session, P0, Orion), action.GivenPlanet.InstanceId);
        }

        [Test]
        public void ClearingTheTakenPlanet_KeepsTheGivenOne()
        {
            var session = Ready(new[] { Phoenix, Orion }, new[] { Lyra }, new[] { Andromeda }, PlanetSwap);
            Play(session, PlanetSwap, "Swap Planets");
            session.ClickCard(IdOn(session, P1, Lyra));
            session.ClickCard(IdOn(session, P0, Phoenix));

            session.ClickCard(IdOn(session, P1, Lyra));

            var screen = session.Screen;
            Assert.IsNull(screen.Confirmation);
            Assert.AreEqual("Choose a Planet to take", screen.TargetText);
            CollectionAssert.AreEqual(new[] { IdOn(session, P0, Phoenix) }, screen.TargetedCards);
            CollectionAssert.AreEquivalent(new[] { IdOn(session, P1, Lyra), IdOn(session, P2, Andromeda), IdOn(session, P0, Orion) }, screen.HighlightedCards);

            session.ClickCard(IdOn(session, P2, Andromeda));
            Assert.AreEqual("Swap your Phoenix Planet for Player 3's Andromeda Planet", session.Screen.Confirmation);
        }

        [Test]
        public void ClearingTheGivenPlanet_KeepsTheTakenOne()
        {
            var session = Ready(new[] { Phoenix, Orion }, new[] { Lyra }, new[] { Andromeda }, PlanetSwap);
            Play(session, PlanetSwap, "Swap Planets");
            session.ClickCard(IdOn(session, P1, Lyra));
            session.ClickCard(IdOn(session, P0, Phoenix));

            session.ClickCard(IdOn(session, P0, Phoenix));

            var screen = session.Screen;
            Assert.IsNull(screen.Confirmation);
            Assert.AreEqual("Choose one of your Planets to give", screen.TargetText);
            CollectionAssert.AreEqual(new[] { IdOn(session, P1, Lyra) }, screen.TargetedCards);
            CollectionAssert.AreEquivalent(new[] { IdOn(session, P2, Andromeda), IdOn(session, P0, Phoenix), IdOn(session, P0, Orion) }, screen.HighlightedCards);

            session.ClickCard(IdOn(session, P0, Orion));
            Assert.AreEqual("Swap your Orion Planet for Player 2's Lyra Planet", session.Screen.Confirmation);
        }

        [Test]
        public void APlanetToGivePickedForBeingTheOnlyOne_CanBeClearedToo()
        {
            var session = Ready(new[] { Phoenix }, new[] { Orion }, new[] { Lyra }, PlanetSwap);
            var phoenix = OnTable(session, P0, Phoenix).InstanceId;
            Play(session, PlanetSwap, "Swap Planets");
            session.ClickCard(OnTable(session, P2, Lyra).InstanceId);
            Assert.IsNotNull(session.Screen.Confirmation);

            session.ClickCard(phoenix);

            Assert.IsNull(session.Screen.Confirmation);
            Assert.AreEqual("Choose one of your Planets to give", session.Screen.TargetText);
            CollectionAssert.Contains(session.Screen.HighlightedCards, phoenix);
        }

        [Test]
        public void BeforeThePlanetToTakeIsChosen_TheViewersOwnPlanetsCannotBeClicked()
        {
            var session = Ready(new[] { Phoenix, Orion }, new[] { Lyra }, new[] { Andromeda }, PlanetSwap);

            Play(session, PlanetSwap, "Swap Planets");
            session.ClickCard(OnTable(session, P0, Phoenix).InstanceId);

            CollectionAssert.DoesNotContain(session.Screen.SelectableCards, OnTable(session, P0, Phoenix).InstanceId);
            Assert.IsEmpty(session.Screen.TargetedCards);
            Assert.AreEqual("Choose a Planet to take", session.Screen.TargetText);
        }

        [Test]
        public void AnAcceptedSwap_TradesThePlanets()
        {
            var session = Ready(new[] { Phoenix }, new[] { Orion }, Nothing, PlanetSwap);
            var phoenix = OnTable(session, P0, Phoenix);
            var orion = OnTable(session, P1, Orion);
            Play(session, PlanetSwap, "Swap Planets");

            ConfirmAndAccept(session);

            CollectionAssert.AreEqual(new[] { orion }, TableCards(session, P0));
            CollectionAssert.AreEqual(new[] { phoenix }, TableCards(session, P1));
        }

        // --- System Invasion ---

        [Test]
        public void InvadingASystem_HighlightsTheCardsOfOpponentsCompleteSystemsOnly()
        {
            var session = Ready(Nothing, new[] { Draco, Draco, SpaceStation }, new[] { Lyra, Lyra, Orion }, SystemInvasion);

            session.SelectCard(IdOf(session, SystemInvasion));
            CollectionAssert.AreEqual(new[] { "Invade a Complete System", "Put in Vault (5 Cr)" }, session.Screen.PlayOptions.Select(o => o.Label));
            session.ChoosePlay(0);

            var screen = session.Screen;
            var draco = session.Screen.View.Tables[P1].Single();
            var lyra = session.Screen.View.Tables[P2].Single(g => g.System == StarSystemId.Lyra);
            var expected = draco.Cards.Append(draco.SpaceStation).Concat(lyra.Cards).Select(c => c.InstanceId);
            CollectionAssert.AreEquivalent(expected, screen.HighlightedCards);
            Assert.AreEqual("Choose a Complete System to invade", screen.TargetText);
        }

        [Test]
        public void ClickingAnyCardOfACompleteSystem_AsksToConfirmTheInvasion()
        {
            var session = Ready(Nothing, new[] { Draco, Draco, SpaceStation }, new[] { Lyra, Lyra }, SystemInvasion);
            Play(session, SystemInvasion, "Invade a Complete System");

            session.ClickCard(session.Screen.View.Tables[P1].Single().SpaceStation.InstanceId);

            Assert.AreEqual("Invade Player 2's Complete System Draco", session.Screen.Confirmation);
        }

        [Test]
        public void ClickingAnotherCompleteSystem_SwitchesTheInvasion_AndClickingTheChosenOneAgainClearsIt()
        {
            var session = Ready(Nothing, new[] { Draco, Draco, SpaceStation }, new[] { Lyra, Lyra }, SystemInvasion);
            var draco = session.Screen.View.Tables[P1].Single();
            var lyra = session.Screen.View.Tables[P2].Single();
            var dracoCards = draco.Cards.Append(draco.SpaceStation).Select(c => c.InstanceId).ToArray();
            var lyraCards = lyra.Cards.Select(c => c.InstanceId).ToArray();
            Play(session, SystemInvasion, "Invade a Complete System");
            session.ClickCard(dracoCards[0]);
            CollectionAssert.AreEquivalent(dracoCards, session.Screen.TargetedCards);

            session.ClickCard(lyraCards[1]);
            Assert.AreEqual("Invade Player 3's Complete System Lyra", session.Screen.Confirmation);
            CollectionAssert.AreEquivalent(lyraCards, session.Screen.TargetedCards);
            CollectionAssert.AreEquivalent(dracoCards, session.Screen.HighlightedCards);

            // Any card of the chosen Complete System clears it.
            session.ClickCard(lyraCards[0]);
            Assert.IsNull(session.Screen.Confirmation);
            Assert.IsEmpty(session.Screen.TargetedCards);
            CollectionAssert.AreEquivalent(dracoCards.Concat(lyraCards), session.Screen.HighlightedCards);
            Assert.AreEqual("Choose a Complete System to invade", session.Screen.TargetText);
        }

        [Test]
        public void WithOneCompleteSystemToInvade_TheInvasionGoesStraightToConfirming()
        {
            var session = Ready(Nothing, new[] { Draco, Draco }, Nothing, SystemInvasion);

            Play(session, SystemInvasion, "Invade a Complete System");

            Assert.AreEqual("Invade Player 2's Complete System Draco", session.Screen.Confirmation);
        }

        [Test]
        public void AnAcceptedInvasion_TakesTheCompleteSystemWithItsAddOns()
        {
            var session = Ready(Nothing, new[] { Draco, Draco, SpaceStation }, Nothing, SystemInvasion);
            var draco = session.Screen.View.Tables[P1].Single();
            Play(session, SystemInvasion, "Invade a Complete System");

            ConfirmAndAccept(session);

            var taken = session.Screen.View.Tables[P0].Single();
            CollectionAssert.AreEqual(draco.Cards, taken.Cards);
            Assert.AreSame(draco.SpaceStation, taken.SpaceStation);
            Assert.IsEmpty(session.Screen.View.Tables[P1]);
        }

        // --- add-ons ---

        [Test]
        public void ASpaceStationsMenu_OffersTheCompleteSystemsThatCanTakeIt()
        {
            var session = Ready(new[] { Lyra, Lyra, Orion }, Nothing, Nothing, SpaceStation);

            session.SelectCard(IdOf(session, SpaceStation));

            CollectionAssert.AreEqual(new[] { "Place on Lyra", "Put in Vault (3 Cr)" }, session.Screen.PlayOptions.Select(o => o.Label));
        }

        [Test]
        public void AnAddOnWithNowhereToGo_CanOnlyGoInTheVault()
        {
            // Lyra is complete but has no Space Station for an Orbital Colony; Phoenix takes no add-ons.
            var session = Ready(new[] { Lyra, Lyra, Phoenix }, Nothing, Nothing, OrbitalColony, Phoenix, SpaceStation);
            session.SelectCard(IdOf(session, OrbitalColony));
            CollectionAssert.AreEqual(new[] { "Put in Vault (4 Cr)" }, session.Screen.PlayOptions.Select(o => o.Label));

            session.Cancel();
            Play(session, Phoenix, "Place in Phoenix");
            session.PlaybackFinished();
            session.SelectCard(IdOf(session, SpaceStation));
            CollectionAssert.AreEqual(new[] { "Place on Lyra", "Put in Vault (3 Cr)" }, session.Screen.PlayOptions.Select(o => o.Label));
        }

        [Test]
        public void PlacingAnAddOn_PutsItOnTheCompleteSystem()
        {
            var session = Ready(new[] { Lyra, Lyra, SpaceStation }, Nothing, Nothing, OrbitalColony);

            Play(session, OrbitalColony, "Place on Lyra");

            Assert.IsNotEmpty(session.Screen.EventsToPlay.OfType<AddOnPlaced>());
            session.PlaybackFinished();
            Assert.AreEqual(OrbitalColony, session.Screen.View.Tables[P0].Single().OrbitalColony.Definition);
        }

        // --- placing received Wildcard Planets ---

        [Test]
        public void StealingADualPlanet_AsksWhichOfItsStarSystemsItGoesTo()
        {
            var session = Ready(Nothing, new[] { PhoenixOrion }, Nothing, SpySatellite);
            var dual = OnTable(session, P1, PhoenixOrion);
            Play(session, SpySatellite, "Steal a Planet");

            ConfirmAndAccept(session);

            var screen = session.Screen;
            Assert.AreEqual(P0, screen.Viewer);
            Assert.AreEqual(DecisionPanel.Placement, screen.Panel);
            Assert.AreSame(dual, screen.PlacingCard);
            CollectionAssert.AreEquivalent(new[] { StarSystemId.Phoenix, StarSystemId.Orion }, screen.SelectableSystems);
            Assert.AreEqual("Choose a Star System for the Phoenix / Orion Dual Planet you received", screen.PanelText);
            Assert.IsFalse(screen.CanConfirm);
            Assert.IsFalse(screen.CanCancel);
        }

        [Test]
        public void ChoosingTheStarSystem_ForAReceivedPlanet_AsksToConfirmThePlacement()
        {
            var session = Ready(Nothing, new[] { PhoenixOrion }, Nothing, SpySatellite);
            Play(session, SpySatellite, "Steal a Planet");
            ConfirmAndAccept(session);

            session.SelectSystem(StarSystemId.Orion);

            var screen = session.Screen;
            Assert.IsNull(screen.PlacingCard);
            Assert.IsEmpty(screen.SelectableSystems);
            Assert.AreEqual("Place the Phoenix / Orion Dual Planet in Orion", screen.PanelText);
            Assert.IsTrue(screen.CanConfirm);
            Assert.IsTrue(screen.CanCancel);
        }

        [Test]
        public void ConfirmingThePlacement_PutsTheReceivedPlanetThere()
        {
            var session = Ready(Nothing, new[] { PhoenixOrion }, Nothing, SpySatellite);
            var dual = OnTable(session, P1, PhoenixOrion);
            Play(session, SpySatellite, "Steal a Planet");
            ConfirmAndAccept(session);
            session.SelectSystem(StarSystemId.Orion);

            session.Confirm();

            Assert.IsNull(session.Screen.Rejection);
            Assert.AreSame(dual, session.Screen.EventsToPlay.OfType<PlanetPlaced>().Single().Card);
            session.PlaybackFinished();
            var group = session.Screen.View.Tables[P0].Single();
            Assert.AreEqual(StarSystemId.Orion, group.System);
            Assert.AreEqual(DecisionPanel.None, session.Screen.Panel);
        }

        [Test]
        public void CancellingThePlacement_StartsItOver()
        {
            var session = Ready(Nothing, new[] { PhoenixOrion }, Nothing, SpySatellite);
            Play(session, SpySatellite, "Steal a Planet");
            ConfirmAndAccept(session);
            session.SelectSystem(StarSystemId.Orion);

            session.Cancel();

            Assert.IsNotNull(session.Screen.PlacingCard);
            Assert.IsFalse(session.Screen.CanConfirm);
            CollectionAssert.AreEquivalent(new[] { StarSystemId.Phoenix, StarSystemId.Orion }, session.Screen.SelectableSystems);
        }

        [Test]
        public void SeveralReceivedPlanets_ArePlacedOneAfterAnother()
        {
            // P1 has nothing but two Wildcard Planets, so a Bounty takes both.
            var session = Ready(Nothing, new[] { PhoenixOrion, CygnusLyra }, Nothing, Bounty);
            var dual = OnTable(session, P1, PhoenixOrion);
            var other = OnTable(session, P1, CygnusLyra);
            Play(session, Bounty, "Charge a player 5 Cr");
            session.SelectPlayer(P1);
            ConfirmAndAccept(session);
            session.ToggleCard(dual.InstanceId);
            session.ToggleCard(other.InstanceId);
            session.Confirm();
            session.PlaybackFinished();

            var screen = session.Screen;
            Assert.AreSame(dual, screen.PlacingCard);
            Assert.AreEqual("Choose a Star System for the Phoenix / Orion Dual Planet you received (1 of 2)", screen.PanelText);

            session.SelectSystem(StarSystemId.Phoenix);
            Assert.AreSame(other, session.Screen.PlacingCard);
            Assert.AreEqual("Choose a Star System for the Cygnus / Lyra Dual Planet you received (2 of 2)", session.Screen.PanelText);
            CollectionAssert.AreEquivalent(new[] { StarSystemId.Cygnus, StarSystemId.Lyra }, session.Screen.SelectableSystems);

            session.SelectSystem(StarSystemId.Lyra);
            Assert.AreEqual("Place the Phoenix / Orion Dual Planet in Phoenix and the Cygnus / Lyra Dual Planet in Lyra",
                session.Screen.PanelText);
            session.Confirm();
            session.PlaybackFinished();

            CollectionAssert.AreEquivalent(new[] { StarSystemId.Phoenix, StarSystemId.Lyra },
                session.Screen.View.Tables[P0].Select(g => g.System));
        }

        [Test]
        public void AReceivedPlanet_IsPlacedByItsReceiver_AfterTheHandoffScreen()
        {
            var game = GameWhere(new[] { SpySatellite }, new[] { PhoenixOrion, RaiseShields }, Nothing);
            GameAssert.Accepted(game, new EndTurn(P0));
            GameAssert.Accepted(game, new PlacePlanet(P1, InHand(game, P1, PhoenixOrion).InstanceId, StarSystemId.Phoenix));
            GameAssert.Accepted(game, new EndTurn(P1));
            GameAssert.Accepted(game, new EndTurn(P2));
            var session = HotSeatSession.Start(game);
            session.ConfirmHandoff();
            var dual = TableCards(session, P1).Single();
            Play(session, SpySatellite, "Steal a Planet");
            session.Confirm();
            session.ConfirmHandoff();
            session.PlaybackFinished();
            session.AcceptAction();
            Assert.IsTrue(session.Screen.ShowsHandoffScreen);
            Assert.AreEqual(P0, session.Screen.Viewer);

            session.ConfirmHandoff();
            session.PlaybackFinished();

            Assert.AreSame(dual, session.Screen.PlacingCard);
        }
    }
}
