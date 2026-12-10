using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    /// <summary>
    /// The Tips of the <see cref="HotSeatSession"/>'s Screen Model: each of the six triggers shows its Tip once, to a Human Player
    /// in a real game, with Tips on, and never again once seen.
    /// </summary>
    public class TipsSessionTests
    {
        private static readonly CardDefinition[] Nothing = new CardDefinition[0];

        /// <summary>An open-hands session over <paramref name="game"/> with <paramref name="book"/> as its Tips.</summary>
        private static HotSeatSession Start(Game game, TipBook book)
        {
            var session = HotSeatSession.Start(game, openHands: true);
            session.Tips = book;
            return session;
        }

        /// <summary>A game on P0's second turn, with P0 holding nine cards, <paramref name="p0Cards"/> among them.</summary>
        private static Game SecondTurn(params CardDefinition[] p0Cards)
        {
            var game = GameWhereP0Holds(p0Cards);
            GameAssert.Accepted(game, new EndTurn(P0));
            GameAssert.Accepted(game, new EndTurn(P1));
            return game;
        }

        // --- the six triggers ---

        [Test]
        public void ADualPlanetInHand_ShowsItsTip()
        {
            var session = Start(GameWhereP0Holds(PhoenixOrion), new TipBook());

            Assert.AreEqual(Tip.DualPlanet, session.Screen.Tip);
        }

        [Test]
        public void ARoguePlanetInHand_ShowsItsTip()
        {
            var session = Start(GameWhereP0Holds(Rogue), new TipBook());

            Assert.AreEqual(Tip.RoguePlanet, session.Screen.Tip);
        }

        [Test]
        public void MoreCardsInHandThanTheHandLimit_ShowsItsTip_ButSevenDoNot()
        {
            var seven = Start(GameWhereP0Holds(Lyra), new TipBook());
            var nine = Start(SecondTurn(Lyra), new TipBook());

            Assert.IsNull(seven.Screen.Tip, "Seven cards are within the Hand limit.");
            Assert.AreEqual(Tip.HandLimit, nine.Screen.Tip);
        }

        [Test]
        public void BeingAskedToPay_ShowsThePaymentTip()
        {
            var game = GameWhere(new[] { Bounty }, new[] { Orion, Money5 });
            GameAssert.Accepted(game, new EndTurn(P0));
            GameAssert.Accepted(game, new PlayToVault(P1, InHand(game, P1, Money5).InstanceId));
            GameAssert.Accepted(game, new EndTurn(P1));
            var book = new TipBook();
            book.MarkSeen(Tip.HandLimit);
            var session = Start(game, book);
            Assert.IsNull(session.Screen.Tip, "Nothing is asked of P0 yet.");

            session.SelectCard(session.Screen.View.Hand.First(c => c.Definition == Bounty).InstanceId);
            session.ChoosePlay(0);
            session.Confirm();
            Assert.IsNull(session.Screen.Tip, "The action is still playing.");
            session.PlaybackFinished();

            Assert.AreEqual(P1, session.Screen.Viewer);
            Assert.AreEqual(Tip.FirstPayment, session.Screen.Tip);
        }

        [Test]
        public void TheShieldsWindowOpening_ShowsItsTip()
        {
            var game = GameWhere(new[] { SpySatellite }, new[] { Orion });
            GameAssert.Accepted(game, new EndTurn(P0));
            GameAssert.Accepted(game, new PlacePlanet(P1, InHand(game, P1, Orion).InstanceId, StarSystemId.Orion));
            GameAssert.Accepted(game, new EndTurn(P1));
            var orion = game.ViewFor(P0).Tables[P1].Single().Cards.Single().InstanceId;
            GameAssert.Accepted(game, new PlaySpySatellite(P0, InHand(game, P0, SpySatellite).InstanceId, orion));
            var session = Start(game, new TipBook());

            Assert.AreEqual(DecisionPanel.Shields, session.Screen.Panel);
            Assert.AreEqual(Tip.ShieldsWindow, session.Screen.Tip);
        }

        [Test]
        public void AnOpponentReachingMatchPoint_ShowsItsTip_OnceTheEventsHavePlayed()
        {
            var game = GameWhereP0Holds(Lyra, Lyra, Phoenix, Phoenix);
            foreach (var planet in new[] { Lyra, Lyra, Phoenix })
                GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, planet).InstanceId, planet.Systems[0]));
            GameAssert.Accepted(game, new EndTurn(P0));
            GameAssert.Accepted(game, new EndTurn(P1));
            var session = Start(game, new TipBook());
            session.DropCard(InHand(game, P0, Phoenix).InstanceId, DropZone.OfPlanetGroup(StarSystemId.Phoenix));
            session.PlaybackFinished();
            Assert.IsNull(session.Screen.Tip, "The viewer's own Match Point is the banner's, not a Tip.");

            session.EndTurn();
            Assert.AreEqual(P1, session.Screen.Viewer);
            Assert.IsNull(session.Screen.Tip, "P0's turn end is still playing.");
            session.PlaybackFinished();

            Assert.AreEqual(Tip.MatchPoint, session.Screen.Tip);
        }

        // --- once, and only when allowed ---

        [Test]
        public void ATipShown_GoesOnDismiss_AndIsNeverShownAgain()
        {
            var book = new TipBook();
            var session = Start(GameWhereP0Holds(PhoenixOrion), book);

            session.DismissTip();

            Assert.IsNull(session.Screen.Tip);
            Assert.IsTrue(book.IsSeen(Tip.DualPlanet));
            session.SetAutoSort(true);
            Assert.IsNull(session.Screen.Tip, "Still holding the Dual Planet shows nothing more.");
            Assert.IsNull(Start(GameWhereP0Holds(PhoenixOrion), book).Screen.Tip, "A later game, with the same book, shows nothing either.");
        }

        [Test]
        public void ATipShown_ClosesByItself_AfterTipSeconds()
        {
            var session = Start(GameWhereP0Holds(PhoenixOrion), new TipBook());

            session.TimePassed(HotSeatSession.TipSeconds - 0.5f);
            Assert.AreEqual(Tip.DualPlanet, session.Screen.Tip);
            session.TimePassed(1f);

            Assert.IsNull(session.Screen.Tip);
        }

        [Test]
        public void TwoTipsDue_ShowOneAfterTheOther()
        {
            var book = new TipBook();
            var session = Start(GameWhereP0Holds(PhoenixOrion, Rogue), book);

            Assert.AreEqual(Tip.DualPlanet, session.Screen.Tip);
            Assert.IsFalse(book.IsSeen(Tip.RoguePlanet), "The Rogue Planet's Tip has not been shown yet.");
            session.DismissTip();
            Assert.AreEqual(Tip.RoguePlanet, session.Screen.Tip);
            session.DismissTip();
            Assert.IsNull(session.Screen.Tip);
        }

        [Test]
        public void WithTipsOff_NothingIsShown_AndNothingIsUsedUp()
        {
            var book = new TipBook { On = false };
            var session = Start(GameWhereP0Holds(PhoenixOrion), book);

            Assert.IsNull(session.Screen.Tip);
            Assert.IsFalse(book.IsSeen(Tip.DualPlanet));
        }

        [Test]
        public void WithTipsTurnedOnAgain_TheTipThatWasHeldBackIsShown()
        {
            var book = new TipBook { On = false };
            var session = Start(GameWhereP0Holds(PhoenixOrion), book);
            book.On = true;

            session.SetAutoSort(true);

            Assert.AreEqual(Tip.DualPlanet, session.Screen.Tip);
        }

        [Test]
        public void InATutorialGame_NoTipIsShown()
        {
            var book = new TipBook();
            var session = HotSeatSession.Start(GameWhereP0Holds(PhoenixOrion), openHands: true);
            session.IsTutorialGame = true;
            session.Tips = book;

            Assert.IsNull(session.Screen.Tip);
            Assert.IsFalse(book.IsSeen(Tip.DualPlanet));
        }

        [Test]
        public void WithoutTips_NothingIsShown()
        {
            var session = HotSeatSession.Start(GameWhereP0Holds(PhoenixOrion), openHands: true);

            Assert.IsNull(session.Screen.Tip);
        }

        [Test]
        public void InAGameOfAIPlayersOnly_NoTipIsShown()
        {
            var book = new TipBook();
            var session = HotSeatSession.Start(GameWhereP0Holds(PhoenixOrion), seats: new[] { SeatKind.AIPlayer, SeatKind.AIPlayer });
            session.Tips = book;

            Assert.IsNull(session.Screen.Tip);
            Assert.IsFalse(book.IsSeen(Tip.DualPlanet));
        }

        [Test]
        public void ATipHasWords()
        {
            foreach (Tip tip in System.Enum.GetValues(typeof(Tip)))
            {
                Assert.IsNotEmpty(TipText.TitleOf(tip), tip.ToString());
                Assert.IsNotEmpty(TipText.BodyOf(tip), tip.ToString());
            }
        }
    }
}
