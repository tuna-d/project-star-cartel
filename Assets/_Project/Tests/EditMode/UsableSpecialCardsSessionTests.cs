using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    /// <summary>The Raise Shields and Double Tax cards in hand the viewer can use right now, as the screen model exposes them.</summary>
    public class UsableSpecialCardsSessionTests
    {
        private static HotSeatSession BountyOnP1()
        {
            var game = GameWhere(new[] { Bounty, RaiseShields }, new[] { RaiseShields, Money5 });
            // P1 banks Money5, so they have something to pay with and are asked about shields.
            GameAssert.Accepted(game, new EndTurn(P0));
            GameAssert.Accepted(game, new PlayToVault(P1, InHand(game, P1, Money5).InstanceId));
            GameAssert.Accepted(game, new EndTurn(P1));
            GameAssert.Accepted(game, new PlayAction(P0, InHand(game, P0, Bounty).InstanceId, P1));
            return HotSeatSession.Start(game, openHands: true);
        }

        /// <summary>P0's second turn with a Draco planet placed and all three plays left, holding <paramref name="p0Cards"/>.</summary>
        private static HotSeatSession TaxReadySession(params CardDefinition[] p0Cards)
        {
            var game = GameWhere(new[] { Draco }.Concat(p0Cards).ToArray(), new[] { Money5, Money3 });
            GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, Draco).InstanceId, Draco.Systems[0]));
            GameAssert.Accepted(game, new EndTurn(P0));
            foreach (var money in new[] { Money5, Money3 })
                GameAssert.Accepted(game, new PlayToVault(P1, InHand(game, P1, money).InstanceId));
            GameAssert.Accepted(game, new EndTurn(P1));
            return HotSeatSession.Start(game, openHands: true);
        }

        private static int IdOf(HotSeatSession session, CardDefinition definition, int skip = 0) =>
            session.Screen.View.Hand.Where(c => c.Definition.Id == definition.Id).Skip(skip).First().InstanceId;

        private static void PlayLevy(HotSeatSession session)
        {
            session.SelectCard(IdOf(session, Regional));
            session.ChoosePlay(session.Screen.PlayOptions.Select(o => o.Label).ToList().IndexOf("Charge every opponent Tax"));
        }

        private static void PlayMoney(HotSeatSession session)
        {
            session.SelectCard(IdOf(session, Money1));
            session.ChoosePlay(0);
            session.PlaybackFinished();
        }

        [Test]
        public void RaiseShields_IsUsable_WhileTheViewerMayAnswerAnAction()
        {
            var session = BountyOnP1();

            CollectionAssert.AreEqual(new[] { IdOf(session, RaiseShields) }, session.Screen.UsableSpecialCards);
        }

        [Test]
        public void RaiseShields_IsNotUsable_OnATurnWithNothingToAnswer()
        {
            var session = HotSeatSession.Start(GameWhereP0Holds(RaiseShields, Money1), openHands: true);

            Assert.IsEmpty(session.Screen.UsableSpecialCards);
        }

        [Test]
        public void RaiseShields_StopsBeingUsable_OnceItIsPlayed()
        {
            var session = BountyOnP1();

            session.RaiseShields();

            Assert.IsEmpty(session.Screen.UsableSpecialCards);
        }

        [Test]
        public void DoubleTax_IsNotUsable_BeforeATaxLevyIsChosen()
        {
            var session = TaxReadySession(Regional, DoubleTax);

            Assert.IsEmpty(session.Screen.UsableSpecialCards);
        }

        [Test]
        public void DoubleTax_IsNotUsable_WithoutATaxLevyToPlayItWith()
        {
            var session = TaxReadySession(DoubleTax, Money1);

            Assert.IsEmpty(session.Screen.UsableSpecialCards);
        }

        [Test]
        public void DoubleTax_IsNotUsable_WithOnlyOnePlayLeft()
        {
            var session = TaxReadySession(Regional, DoubleTax, Money1, Money1);
            PlayMoney(session);
            PlayMoney(session);

            Assert.IsEmpty(session.Screen.UsableSpecialCards);
        }

        [Test]
        public void DoubleTax_IsUsable_AtTheLevysConfirmStep_ChosenOrNot()
        {
            var session = TaxReadySession(Regional, DoubleTax, DoubleTax);
            var first = IdOf(session, DoubleTax);
            var second = IdOf(session, DoubleTax, 1);

            PlayLevy(session);
            CollectionAssert.AreEquivalent(new[] { first, second }, session.Screen.UsableSpecialCards);

            session.ClickCard(first);
            CollectionAssert.AreEquivalent(new[] { first, second }, session.Screen.UsableSpecialCards);
        }

        [Test]
        public void DoubleTax_BeforeTheLevy_IsNotUsable_WithTwoPlaysLeft()
        {
            var session = TaxReadySession(Regional, DoubleTax, DoubleTax, Money1);
            PlayMoney(session);

            Assert.IsEmpty(session.Screen.UsableSpecialCards);
        }

        [Test]
        public void DoubleTax_AtTheConfirmStep_IsUsableOnlyForAsManyAsThePlaysLeftAllow()
        {
            var session = TaxReadySession(Regional, DoubleTax, DoubleTax, Money1);
            PlayMoney(session);
            var first = IdOf(session, DoubleTax);

            PlayLevy(session);
            session.ClickCard(first);

            CollectionAssert.AreEqual(new[] { first }, session.Screen.UsableSpecialCards);
        }

        [Test]
        public void DoubleTax_StopsBeingUsable_OnceTheLevyIsPlayedAndNoLevyIsLeft()
        {
            var session = TaxReadySession(Regional, DoubleTax);
            PlayLevy(session);
            session.ClickCard(IdOf(session, DoubleTax));
            session.Confirm();
            session.PlaybackFinished();

            Assert.IsEmpty(session.Screen.UsableSpecialCards);
        }
    }
}
