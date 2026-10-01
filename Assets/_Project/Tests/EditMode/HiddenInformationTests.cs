using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    public class HiddenInformationTests
    {
        // --- Player View ---

        [Test]
        public void PlayerView_ShowsOwnHandAndOnlyTheSizesOfOtherHands()
        {
            var game = GameWhere(new CardDefinition[0], new CardDefinition[0], new CardDefinition[0]);

            var view = game.ViewFor(P1);

            Assert.AreEqual(P1, view.Viewer);
            Assert.AreEqual(5, view.Hand.Count);
            CollectionAssert.AreEquivalent(new[] { P0, P2 }, view.OpponentHandSizes.Keys);
            Assert.AreEqual(7, view.OpponentHandSizes[P0]);
            Assert.AreEqual(5, view.OpponentHandSizes[P2]);
        }

        [Test]
        public void PlayerView_ShowsEveryTableAndVaultAndThePileSizes()
        {
            var game = GameWhereP0Holds(Lyra, Money3);
            GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, Lyra).InstanceId, StarSystemId.Lyra));
            GameAssert.Accepted(game, new PlayToVault(P0, InHand(game, P0, Money3).InstanceId));

            var view = game.ViewFor(P1);

            CollectionAssert.AreEquivalent(new[] { P0, P1 }, view.Tables.Keys);
            CollectionAssert.AreEquivalent(new[] { P0, P1 }, view.Vaults.Keys);
            Assert.AreEqual(StarSystemId.Lyra, view.Tables[P0].Single().System);
            Assert.AreEqual(3, view.VaultValue(P0));
            Assert.AreEqual(DefaultDeckSize - 12, view.DrawPileSize);
            Assert.AreEqual(0, view.DiscardPileSize);
        }

        [Test]
        public void PlayerView_ShowsTheDiscardPilesCardsToEveryPlayer_InTheOrderTheyWereDiscarded()
        {
            var game = GameWhereP0Holds(WarpJump, Bounty);
            var warpJump = InHand(game, P0, WarpJump);
            var bounty = InHand(game, P0, Bounty);
            GameAssert.Accepted(game, new PlayAction(P0, warpJump.InstanceId));
            GameAssert.AcceptedUnshielded(game, new PlayAction(P0, bounty.InstanceId, P1));

            foreach (var viewer in new[] { P0, P1 })
            {
                var view = game.ViewFor(viewer);
                CollectionAssert.AreEqual(new[] { warpJump, bounty }, view.DiscardPile);
                Assert.AreEqual(2, view.DiscardPileSize);
            }
        }

        [Test]
        public void PlayerView_ShowsTheTurnAndThePlaysLeft()
        {
            var game = GameWhereP0Holds(Money3);
            Assert.AreEqual(CoreInfo.MaxPlaysPerTurn, game.ViewFor(P1).PlaysLeft);

            GameAssert.Accepted(game, new PlayToVault(P0, InHand(game, P0, Money3).InstanceId));

            var view = game.ViewFor(P1);
            Assert.AreEqual(P0, view.ActivePlayer);
            Assert.AreEqual(1, view.PlaysThisTurn);
            Assert.AreEqual(CoreInfo.MaxPlaysPerTurn - 1, view.PlaysLeft);
        }

        [Test]
        public void PlayerView_ShowsThePendingDecisionToEveryPlayer()
        {
            var game = GameWhereP0Holds(Bounty);
            GameAssert.Accepted(game, new PlayAction(P0, InHand(game, P0, Bounty).InstanceId, P1));

            Assert.IsInstanceOf<ShieldDecision>(game.ViewFor(P0).PendingDecision);
            Assert.AreSame(game.ViewFor(P0).PendingDecision, game.ViewFor(P1).PendingDecision);
        }

        [Test]
        public void PlayerView_ShowsTheActionsStillToPutToTheirTargets()
        {
            var game = GameWhere(new[] { GalacticGala }, new CardDefinition[0], new CardDefinition[0]);
            var gala = InHand(game, P0, GalacticGala);
            GameAssert.Accepted(game, new PlayAction(P0, gala.InstanceId));

            var view = game.ViewFor(P2);

            Assert.AreEqual(P1, view.PendingDecision.Player);
            var rest = view.ActionsToResolve.Single();
            Assert.AreSame(gala, rest.Card);
            Assert.AreEqual(P2, rest.Target);
        }

        [Test]
        public void PlayerView_ShowsReceivedWildcardPlanetsWaitingForTheirReceiversTurnToPlaceThem()
        {
            var game = GameWhere(new[] { PlanetSwap, PhoenixOrion }, new[] { CygnusLyra });
            var given = InHand(game, P0, PhoenixOrion);
            GameAssert.Accepted(game, new PlacePlanet(P0, given.InstanceId, StarSystemId.Phoenix));
            GameAssert.Accepted(game, new EndTurn(P0));
            var taken = InHand(game, P1, CygnusLyra);
            GameAssert.Accepted(game, new PlacePlanet(P1, taken.InstanceId, StarSystemId.Cygnus));
            GameAssert.Accepted(game, new EndTurn(P1));
            GameAssert.AcceptedUnshielded(game, new PlayPlanetSwap(P0, InHand(game, P0, PlanetSwap).InstanceId, given.InstanceId, taken.InstanceId));

            var view = game.ViewFor(P0);

            Assert.AreEqual(P0, view.PendingDecision.Player);
            var waiting = view.PlanetsToPlace.Single();
            Assert.AreEqual(P1, waiting.Receiver);
            Assert.AreSame(given, waiting.Card);
            Assert.AreEqual(StarSystemId.Phoenix, waiting.From);
        }

        [Test]
        public void PlayerView_IsASnapshotThatLaterCommandsDoNotChange()
        {
            var game = GameWhereP0Holds(Money3);
            var before = game.ViewFor(P0);

            GameAssert.Accepted(game, new PlayToVault(P0, InHand(game, P0, Money3).InstanceId));

            Assert.AreEqual(7, before.Hand.Count);
            CollectionAssert.IsEmpty(before.Vaults[P0]);
            Assert.AreEqual(0, before.PlaysThisTurn);
        }

        [Test]
        public void SeededGame_CardInstanceIdsFollowTheUnshuffledDeckSoTheyRevealNothingOfTheShuffle()
        {
            var deck = DeckFactory.CreateDeck();
            var game = Game.Create(2, 42UL);

            var seen = game.ViewFor(P0).Hand.Concat(game.ViewFor(P1).Hand).ToList();

            foreach (var card in seen) Assert.AreEqual(deck[card.InstanceId].Id, card.Definition.Id, card.ToString());
        }

        // --- event filtering ---

        [Test]
        public void CardsDrawn_ShowsTheCardsToTheDrawerAndOnlyTheCountToOthers()
        {
            var game = GameWhereP0Holds();
            var drawn = game.InitialEvents.OfType<CardsDrawn>().Single();

            var own = (CardsDrawn)drawn.SeenBy(P0);
            Assert.AreSame(drawn, own);
            Assert.AreEqual(2, own.Count);
            Assert.AreEqual(2, own.Cards.Count);

            var other = (CardsDrawn)drawn.SeenBy(P1);
            Assert.AreEqual(P0, other.Player);
            Assert.AreEqual(2, other.Count);
            Assert.IsNull(other.Cards);
        }

        [Test]
        public void CardsDealt_ShowsTheCardsToTheirOwnerAndOnlyTheCountToOthers()
        {
            var game = GameWhereP0Holds();
            var dealt = game.InitialEvents.OfType<CardsDealt>().First(e => e.Player == P1);

            Assert.AreSame(dealt, dealt.SeenBy(P1));
            var other = (CardsDealt)dealt.SeenBy(P0);
            Assert.AreEqual(P1, other.Player);
            Assert.AreEqual(CoreInfo.StartingHandSize, other.Count);
            Assert.IsNull(other.Cards);
        }

        [Test]
        public void InitialEventsFor_HidesTheOtherPlayersDealAndDraw()
        {
            var game = GameWhereP0Holds();

            var events = game.InitialEventsFor(P1);

            Assert.AreEqual(game.InitialEvents.Count, events.Count);
            Assert.IsNull(events.OfType<CardsDealt>().Single(e => e.Player == P0).Cards);
            Assert.AreEqual(CoreInfo.StartingHandSize, events.OfType<CardsDealt>().Single(e => e.Player == P1).Cards.Count);
            var drawn = events.OfType<CardsDrawn>().Single();
            Assert.AreEqual(P0, drawn.Player);
            Assert.AreEqual(2, drawn.Count);
            Assert.IsNull(drawn.Cards);
            Assert.AreSame(game.InitialEvents.OfType<TurnStarted>().Single(), events.OfType<TurnStarted>().Single());
        }

        [Test]
        public void EventsFor_HidesAnOpponentsDrawButKeepsEveryOtherEvent()
        {
            var game = GameWhereP0Holds(WarpJump);

            var result = GameAssert.Accepted(game, new PlayAction(P0, InHand(game, P0, WarpJump).InstanceId));

            CollectionAssert.AreEqual(result.Events, result.EventsFor(P0));
            var seenByP1 = result.EventsFor(P1);
            Assert.AreSame(result.Events[0], seenByP1[0]);
            var drawn = (CardsDrawn)seenByP1[1];
            Assert.AreEqual(P0, drawn.Player);
            Assert.AreEqual(CoreInfo.CardsDrawnByWarpJump, drawn.Count);
            Assert.IsNull(drawn.Cards);
        }

        [Test]
        public void EventsFor_ShowsTheNextPlayerTheirTurnStartDrawOnly()
        {
            var game = GameWhereP0Holds();

            var result = GameAssert.Accepted(game, new EndTurn(P0));

            Assert.IsNotNull(result.EventsFor(P1).OfType<CardsDrawn>().Single().Cards);
            Assert.IsNull(result.EventsFor(P0).OfType<CardsDrawn>().Single().Cards);
        }
    }
}
