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
            session.ChoosePlay(session.Screen.PlayOptions.ToList().IndexOf(option));

        [Test]
        public void SelectingACard_OpensAMenuOfItsPlays()
        {
            var session = SessionWhereP0Holds(Money3);

            session.SelectCard(IdOf(session, Money3));

            var screen = session.Screen;
            Assert.AreEqual(IdOf(session, Money3), screen.SelectedCard);
            CollectionAssert.AreEqual(new[] { "Put in Vault (3 Cr)" }, screen.PlayOptions);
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

            CollectionAssert.AreEqual(new[] { "Place in Lyra" }, session.Screen.PlayOptions);
        }

        [Test]
        public void ADualPlanetsMenu_OffersBothOfItsStarSystems()
        {
            var session = SessionWhereP0Holds(PhoenixOrion);

            session.SelectCard(IdOf(session, PhoenixOrion));

            CollectionAssert.AreEqual(new[] { "Place in Phoenix", "Place in Orion" }, session.Screen.PlayOptions);
        }

        [Test]
        public void AnActionCardWithNothingToAimAt_OffersOnlyTheVault()
        {
            var session = SessionWhereP0Holds(SpySatellite);

            session.SelectCard(IdOf(session, SpySatellite));

            CollectionAssert.AreEqual(new[] { "Put in Vault (3 Cr)" }, session.Screen.PlayOptions);
        }

        [Test]
        public void PuttingACardInTheVault_PlaysItAndUsesAPlay()
        {
            var session = SessionWhereP0Holds(Money3);
            var id = IdOf(session, Money3);
            session.SelectCard(id);

            Choose(session, "Put in Vault (3 Cr)");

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
        public void PlacingARoguePlanet_HighlightsEveryStarSystemToChooseFrom()
        {
            var session = SessionWhereP0Holds(Rogue, Lyra);
            session.SelectCard(IdOf(session, Rogue));

            Choose(session, "Place in a Star System");

            var screen = session.Screen;
            CollectionAssert.AreEquivalent(StarSystems.All.Select(s => s.Id), screen.SelectableSystems);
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
            var session = SessionWhereP0Holds(Rogue);
            session.SelectCard(IdOf(session, Rogue));
            Choose(session, "Place in a Star System");

            session.SelectSystem(StarSystemId.Draco);

            var screen = session.Screen;
            Assert.AreEqual("Place in Draco", screen.Confirmation);
            Assert.IsTrue(screen.CanConfirm);
            Assert.IsTrue(screen.CanCancel);
            Assert.IsEmpty(screen.SelectableSystems);
            Assert.IsEmpty(session.Screen.View.Tables[P0]);
        }

        [Test]
        public void Confirming_SubmitsThePlay()
        {
            var session = SessionWhereP0Holds(Rogue);
            var id = IdOf(session, Rogue);
            session.SelectCard(id);
            Choose(session, "Place in a Star System");
            session.SelectSystem(StarSystemId.Draco);

            session.Confirm();

            var screen = session.Screen;
            var group = screen.View.Tables[P0].Single();
            Assert.AreEqual(StarSystemId.Draco, group.System);
            Assert.AreEqual(id, group.Cards.Single().InstanceId);
            Assert.AreEqual(CoreInfo.MaxPlaysPerTurn - 1, screen.View.PlaysLeft);
            Assert.IsNull(screen.Confirmation);
            Assert.IsNull(screen.SelectedCard);
            Assert.IsFalse(screen.CanConfirm);
        }

        [Test]
        public void Cancelling_AtAnyStep_PlaysNothingAndClosesThePlay()
        {
            var session = SessionWhereP0Holds(Rogue);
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
                Assert.AreEqual(CoreInfo.MaxPlaysPerTurn, screen.View.PlaysLeft);
                Assert.Contains(id, screen.SelectableCards.ToList());
            }
        }

        [Test]
        public void Misclicks_AreIgnored()
        {
            var session = SessionWhereP0Holds(Rogue, Money3);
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

            Assert.AreEqual(CoreInfo.MaxPlaysPerTurn, session.Screen.View.PlaysLeft);
            Assert.IsNull(session.Screen.Rejection);
        }

        [Test]
        public void SelectingAnotherCard_WhileTheMenuIsOpen_SwitchesToIt()
        {
            var session = SessionWhereP0Holds(Lyra, Money3);
            session.SelectCard(IdOf(session, Lyra));

            session.SelectCard(IdOf(session, Money3));

            Assert.AreEqual(IdOf(session, Money3), session.Screen.SelectedCard);
            CollectionAssert.AreEqual(new[] { "Put in Vault (3 Cr)" }, session.Screen.PlayOptions);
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
        public void SelectingARoguePlanetOnTheTable_HighlightsEveryOtherStarSystem()
        {
            var session = SessionWhereP0Holds(Rogue);
            session.SelectCard(IdOf(session, Rogue));
            Choose(session, "Place in a Star System");
            session.SelectSystem(StarSystemId.Draco);
            session.Confirm();
            session.PlaybackFinished();

            session.SelectCard(OnTable(session, Rogue));

            var expected = StarSystems.All.Select(s => s.Id).Where(s => s != StarSystemId.Draco);
            CollectionAssert.AreEquivalent(expected, session.Screen.SelectableSystems);
            session.SelectSystem(StarSystemId.Lyra);
            Assert.AreEqual("Move to Lyra", session.Screen.Confirmation);
        }

        [Test]
        public void WildcardPlanets_CannotMoveWithNoPlaysLeft()
        {
            var session = SessionWhereP0Holds(PhoenixOrion, Money1, Money2);
            foreach (var (card, option) in new[] { (PhoenixOrion, "Place in Orion"), (Money1, "Put in Vault (1 Cr)"), (Money2, "Put in Vault (2 Cr)") })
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
