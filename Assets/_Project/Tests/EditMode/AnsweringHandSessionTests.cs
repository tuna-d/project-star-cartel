using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    /// <summary>
    /// The viewer's hand while they answer an action played on them, paying a demand or under the Shields Window: the screen
    /// model says the hand is held to answering, which hand cards are usable right then (only a Raise Shields that can answer),
    /// and whether such a card is in hand (the HAND button glows with it).
    /// </summary>
    public class AnsweringHandSessionTests
    {
        private static readonly CardDefinition[] Nothing = new CardDefinition[0];

        /// <summary>P0's second turn: P0 holds <paramref name="p0Cards"/>; P1 banked <paramref name="p1Vault"/>, placed an Orion Planet and holds <paramref name="p1Cards"/>.</summary>
        private static Game GameOnP0sSecondTurn(CardDefinition[] p0Cards, CardDefinition[] p1Cards, params CardDefinition[] p1Vault)
        {
            var game = GameWhere(p0Cards, new[] { Orion }.Concat(p1Vault).Concat(p1Cards).ToArray());
            GameAssert.Accepted(game, new EndTurn(P0));
            GameAssert.Accepted(game, new PlacePlanet(P1, InHand(game, P1, Orion).InstanceId, StarSystemId.Orion));
            foreach (var money in p1Vault) GameAssert.Accepted(game, new PlayToVault(P1, InHand(game, P1, money).InstanceId));
            GameAssert.Accepted(game, new EndTurn(P1));
            return game;
        }

        private static int IdOf(HotSeatSession session, CardDefinition definition) =>
            session.Screen.View.Hand.First(c => c.Definition == definition).InstanceId;

        private static void PlayBounty(HotSeatSession session)
        {
            session.SelectCard(IdOf(session, Bounty));
            session.ChoosePlay(0);
            session.Confirm();
            session.PlaybackFinished();
        }

        /// <summary>P1 is asked to pay a Bounty, holding <paramref name="p1Cards"/> besides.</summary>
        private static HotSeatSession P1PaysABounty(params CardDefinition[] p1Cards)
        {
            var session = HotSeatSession.Start(GameOnP0sSecondTurn(new[] { Bounty }, p1Cards, Money5), openHands: true);
            PlayBounty(session);
            return session;
        }

        /// <summary>P1 is under the Shields Window for a Spy Satellite, holding <paramref name="p1Cards"/>.</summary>
        private static HotSeatSession P1UnderTheShieldsWindow(params CardDefinition[] p1Cards)
        {
            var game = GameOnP0sSecondTurn(new[] { SpySatellite }, p1Cards);
            var orion = game.ViewFor(P0).Tables[P1].Single().Cards.Single().InstanceId;
            GameAssert.Accepted(game, new PlaySpySatellite(P0, InHand(game, P0, SpySatellite).InstanceId, orion));
            var session = HotSeatSession.Start(game, openHands: true);
            session.PlaybackFinished();
            return session;
        }

        [Test]
        public void WhilePaying_OnlyARaiseShieldsThatCanAnswer_IsUsable()
        {
            var session = P1PaysABounty(RaiseShields, Money1);
            var screen = session.Screen;

            Assert.IsTrue(screen.ViewerPays);
            Assert.IsTrue(screen.HandAnswersOnly);
            CollectionAssert.AreEqual(new[] { IdOf(session, RaiseShields) }, screen.UsableSpecialCards);
            Assert.IsTrue(screen.ShieldsPlayableFromHand);
        }

        [Test]
        public void WhilePaying_WithoutARaiseShields_NoHandCardIsUsable()
        {
            var session = P1PaysABounty(Money1);
            var screen = session.Screen;

            Assert.IsTrue(screen.HandAnswersOnly);
            Assert.IsEmpty(screen.UsableSpecialCards);
            Assert.IsFalse(screen.ShieldsPlayableFromHand);
        }

        [Test]
        public void WhilePaying_ARaiseShieldsThatCannotAnswerBecauseNoPlaysAreLeft_IsNotUsable()
        {
            // P0's third play is the Bounty; P1 raises shields, and P0 holds a Raise Shields to restore it with but has no plays left.
            var p0 = new[] { Money1, Money1, Bounty, RaiseShields };
            var game = GameOnP0sSecondTurn(p0, new[] { RaiseShields }, Money5);
            var session = HotSeatSession.Start(game, openHands: true);
            foreach (var _ in new[] { 0, 1 })
            {
                session.SelectCard(IdOf(session, Money1));
                session.ChoosePlay(0);
                session.PlaybackFinished();
            }
            PlayBounty(session);
            session.RaiseShields();
            session.PlaybackFinished();

            var screen = session.Screen;
            Assert.AreEqual(P0, screen.Viewer);
            Assert.AreEqual(DecisionPanel.Shields, screen.Panel);
            Assert.IsTrue(screen.HandAnswersOnly);
            Assert.IsFalse(screen.CanRaiseShields);
            Assert.IsEmpty(screen.UsableSpecialCards);
            Assert.IsFalse(screen.ShieldsPlayableFromHand);
        }

        [Test]
        public void UnderTheShieldsWindow_WithoutAPayment_TheSameRuleHolds()
        {
            var with = P1UnderTheShieldsWindow(RaiseShields, Money1);
            var without = P1UnderTheShieldsWindow(Money1);

            Assert.AreEqual(DecisionPanel.Shields, with.Screen.Panel);
            Assert.IsFalse(with.Screen.ViewerPays);
            Assert.IsTrue(with.Screen.HandAnswersOnly);
            CollectionAssert.AreEqual(new[] { IdOf(with, RaiseShields) }, with.Screen.UsableSpecialCards);
            Assert.IsTrue(with.Screen.ShieldsPlayableFromHand);

            Assert.IsTrue(without.Screen.HandAnswersOnly);
            Assert.IsEmpty(without.Screen.UsableSpecialCards);
            Assert.IsFalse(without.Screen.ShieldsPlayableFromHand);
        }

        [Test]
        public void OnAnOrdinaryTurn_TheHandIsNotHeldToAnswering()
        {
            var session = HotSeatSession.Start(GameWhereP0Holds(RaiseShields, Money1), openHands: true);

            Assert.IsFalse(session.Screen.HandAnswersOnly);
            Assert.IsFalse(session.Screen.ShieldsPlayableFromHand);
        }

        [Test]
        public void ClickingTheUsableRaiseShields_PlaysItAsTheLedgersButtonDoes()
        {
            var session = P1PaysABounty(RaiseShields, Money1);

            session.ClickCard(IdOf(session, RaiseShields));

            Assert.IsNotEmpty(session.Screen.EventsToPlay.OfType<ShieldsRaised>());
        }

        [Test]
        public void ClickingAnyOtherHandCard_WhilePaying_DoesNothing()
        {
            var session = P1PaysABounty(RaiseShields, Money1);
            var money = IdOf(session, Money1);

            session.ClickCard(money);

            Assert.IsNull(session.Screen.SelectedCard, "No card menu opens.");
            Assert.IsEmpty(session.Screen.PlayOptions);
            Assert.IsEmpty(session.Screen.ChosenCards);
            Assert.IsEmpty(session.Screen.EventsToPlay);
            Assert.IsFalse(session.Screen.DropZones.ContainsKey(money), "It has no Drop Zone either: no Vault.");
        }

        [Test]
        public void ClickingAnyOtherHandCard_UnderTheShieldsWindow_DoesNothing()
        {
            var session = P1UnderTheShieldsWindow(RaiseShields, Money1);
            var money = IdOf(session, Money1);

            session.ClickCard(money);

            Assert.IsNull(session.Screen.SelectedCard);
            Assert.IsEmpty(session.Screen.PlayOptions);
            Assert.IsEmpty(session.Screen.EventsToPlay);
            Assert.IsFalse(session.Screen.DropZones.ContainsKey(money));
        }
    }
}
