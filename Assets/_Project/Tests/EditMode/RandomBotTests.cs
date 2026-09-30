using System.Linq;
using NUnit.Framework;
using StarCartel.AI;
using StarCartel.GameCore;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    public class RandomBotTests
    {
        private static RandomBot Bot(ulong seed = 1) => new RandomBot(new Pcg32(seed));

        [Test]
        public void Options_AreEmptyWhenThePlayerHasNothingToDecide()
        {
            var game = GameWhereP0Holds();

            CollectionAssert.IsEmpty(Bot().Options(game.ViewFor(P1)));
            Assert.IsNull(Bot().Choose(game.ViewFor(P1)));
        }

        [Test]
        public void Options_WithNoPlaysLeftAreOnlyEndTurn()
        {
            var game = GameWhereP0Holds(Money1, Money2, Money3, Lyra);
            foreach (var money in new[] { Money1, Money2, Money3 })
                GameAssert.Accepted(game, new PlayToVault(P0, InHand(game, P0, money).InstanceId));

            var options = Bot().Options(game.ViewFor(P0));

            Assert.IsInstanceOf<EndTurn>(options.Single());
        }

        [Test]
        public void Options_OnTheTurnOfferEveryPlayOfEachCard()
        {
            var game = GameWhereP0Holds(Money3, Lyra, PhoenixOrion, Bounty, WarpJump, DoubleTax, RaiseShields);

            var options = Bot().Options(game.ViewFor(P0));

            Assert.AreEqual(1, options.OfType<EndTurn>().Count());
            Assert.AreEqual(1, options.OfType<PlacePlanet>().Count(o => o.CardId == InHand(game, P0, Lyra).InstanceId));
            CollectionAssert.AreEquivalent(new[] { StarSystemId.Phoenix, StarSystemId.Orion },
                options.OfType<PlacePlanet>().Where(o => o.CardId == InHand(game, P0, PhoenixOrion).InstanceId).Select(o => o.System));
            Assert.AreEqual(P1, options.OfType<PlayAction>().Single(o => o.CardId == InHand(game, P0, Bounty).InstanceId).Target);
            Assert.IsNull(options.OfType<PlayAction>().Single(o => o.CardId == InHand(game, P0, WarpJump).InstanceId).Target);
            // Double Tax only goes with a Tax Levy and Raise Shields only answers an action, so both are just cash here.
            Assert.IsFalse(options.OfType<PlayAction>().Any(o => o.CardId == InHand(game, P0, DoubleTax).InstanceId));
            Assert.IsFalse(options.OfType<PlayAction>().Any(o => o.CardId == InHand(game, P0, RaiseShields).InstanceId));
            // Every card but the Planets can go to the Vault.
            Assert.AreEqual(5, options.OfType<PlayToVault>().Count());
        }

        [Test]
        public void Options_ChargeTaxOnlyForStarSystemsThePlayerOwnsAndWithTheDoubleTaxesTheyCanAfford()
        {
            var game = GameWhereP0Holds(Draco, Regional, DoubleTax, DoubleTax);
            GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, Draco).InstanceId, StarSystemId.Draco));

            var levies = Bot().Options(game.ViewFor(P0)).OfType<PlayTaxLevy>().ToList();

            // Draco only (P0 owns no Andromeda); two plays are left, so at most one Double Tax.
            Assert.IsTrue(levies.All(o => o.System == StarSystemId.Draco));
            CollectionAssert.AreEquivalent(new[] { 0, 1 }, levies.Select(o => o.DoubleTaxCardIds.Count));
        }

        [Test]
        public void Options_PlaceAnAddOnOnlyWhereItFits()
        {
            var game = GameWhereP0Holds(Lyra, Lyra, SpaceStation, OrbitalColony);
            GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, Lyra).InstanceId, StarSystemId.Lyra));
            GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, Lyra).InstanceId, StarSystemId.Lyra));

            var addOns = Bot().Options(game.ViewFor(P0)).OfType<PlaceAddOn>().ToList();

            Assert.AreEqual(InHand(game, P0, SpaceStation).InstanceId, addOns.Single().CardId);
            Assert.AreEqual(StarSystemId.Lyra, addOns.Single().System);
        }

        [Test]
        public void Options_AimActionsOnlyAtPlanetsTheyCanTake()
        {
            var game = GameWhere(
                new[] { SpySatellite, PlanetSwap, SystemInvasion, Phoenix },
                new[] { Lyra, Lyra, Orion });
            GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, Phoenix).InstanceId, StarSystemId.Phoenix));
            GameAssert.Accepted(game, new EndTurn(P0));
            GameAssert.Accepted(game, new PlacePlanet(P1, InHand(game, P1, Lyra).InstanceId, StarSystemId.Lyra));
            GameAssert.Accepted(game, new PlacePlanet(P1, InHand(game, P1, Lyra).InstanceId, StarSystemId.Lyra));
            GameAssert.Accepted(game, new PlacePlanet(P1, InHand(game, P1, Orion).InstanceId, StarSystemId.Orion));
            GameAssert.Accepted(game, new EndTurn(P1));
            var lyra = game.ViewFor(P0).Tables[P1].Single(g => g.System == StarSystemId.Lyra).Cards[0].InstanceId;
            var orion = game.ViewFor(P0).Tables[P1].Single(g => g.System == StarSystemId.Orion).Cards.Single().InstanceId;
            var phoenix = game.ViewFor(P0).Tables[P0].Single().Cards.Single().InstanceId;

            var options = Bot().Options(game.ViewFor(P0));

            // Lyra is a Complete System: only System Invasion takes it.
            Assert.AreEqual(orion, options.OfType<PlaySpySatellite>().Single().PlanetId);
            var swap = options.OfType<PlayPlanetSwap>().Single();
            Assert.AreEqual(phoenix, swap.GivenPlanetId);
            Assert.AreEqual(orion, swap.TakenPlanetId);
            Assert.AreEqual(lyra, options.OfType<PlaySystemInvasion>().Single().PlanetId);
        }

        [Test]
        public void Options_MoveWildcardPlanetsToEveryOtherStarSystemTheyFit()
        {
            var game = GameWhereP0Holds(PhoenixOrion);
            var card = InHand(game, P0, PhoenixOrion).InstanceId;
            GameAssert.Accepted(game, new PlacePlanet(P0, card, StarSystemId.Phoenix));

            var move = Bot().Options(game.ViewFor(P0)).OfType<MovePlanet>().Single();

            Assert.AreEqual(card, move.CardId);
            Assert.AreEqual(StarSystemId.Orion, move.System);
        }

        [Test]
        public void Options_ForAShieldDecisionAreDecliningOrEachRaiseShieldsInHand()
        {
            var game = GameWhere(new[] { Bounty }, new[] { RaiseShields, RaiseShields });
            GameAssert.Accepted(game, new PlayAction(P0, InHand(game, P0, Bounty).InstanceId, P1));

            var options = Bot().Options(game.ViewFor(P1));

            Assert.AreEqual(1, options.OfType<DeclineShields>().Count());
            Assert.AreEqual(2, options.OfType<PlayRaiseShields>().Count());
            Assert.AreEqual(3, options.Count);
        }

        [Test]
        public void Options_OfTheActivePlayerInAShieldChainLeaveOutRaiseShieldsOnceTheirPlaysAreUsed()
        {
            var game = GameWhere(new[] { Money1, Money2, Bounty, RaiseShields }, new[] { RaiseShields });
            GameAssert.Accepted(game, new PlayToVault(P0, InHand(game, P0, Money1).InstanceId));
            GameAssert.Accepted(game, new PlayToVault(P0, InHand(game, P0, Money2).InstanceId));
            GameAssert.Accepted(game, new PlayAction(P0, InHand(game, P0, Bounty).InstanceId, P1));
            GameAssert.Accepted(game, new PlayRaiseShields(P1, InHand(game, P1, RaiseShields).InstanceId));

            var options = Bot().Options(game.ViewFor(P0));

            Assert.IsInstanceOf<DeclineShields>(options.Single());
        }

        [TestCase(1UL)]
        [TestCase(2UL)]
        [TestCase(3UL)]
        public void Choose_AnswersAPaymentWithCardsTheGameAccepts(ulong seed)
        {
            var game = GameWhere(new[] { Bounty }, new[] { Money1, Money2, Money3, Lyra, Rogue });
            GameAssert.Accepted(game, new EndTurn(P0));
            foreach (var money in new[] { Money1, Money2, Money3 })
                GameAssert.Accepted(game, new PlayToVault(P1, InHand(game, P1, money).InstanceId));
            GameAssert.Accepted(game, new EndTurn(P1));
            GameAssert.Accepted(game, new PlayAction(P0, InHand(game, P0, Bounty).InstanceId, P1));
            GameAssert.AcceptedDecline(game);

            var pay = (PayDebt)Bot(seed).Choose(game.ViewFor(P1));

            GameAssert.Accepted(game, pay);
            Assert.IsNull(game.PendingDecision);
        }

        [Test]
        public void Choose_AnswersADiscardWithCardsTheGameAccepts()
        {
            var game = GameWhereP0Holds(WarpJump);
            GameAssert.Accepted(game, new PlayAction(P0, InHand(game, P0, WarpJump).InstanceId));
            GameAssert.Accepted(game, new EndTurn(P0));
            Assert.IsInstanceOf<DiscardDecision>(game.PendingDecision);

            GameAssert.Accepted(game, Bot().Choose(game.ViewFor(P0)));

            Assert.AreEqual(P1, game.ActivePlayer);
        }

        [Test]
        public void Choose_PlacesReceivedWildcardPlanetsWhereTheGameAccepts()
        {
            var game = GameWhere(new[] { SpySatellite }, new[] { Rogue });
            GameAssert.Accepted(game, new EndTurn(P0));
            GameAssert.Accepted(game, new PlacePlanet(P1, InHand(game, P1, Rogue).InstanceId, StarSystemId.Draco));
            GameAssert.Accepted(game, new EndTurn(P1));
            var rogue = game.ViewFor(P0).Tables[P1].Single().Cards.Single().InstanceId;
            GameAssert.AcceptedUnshielded(game, new PlaySpySatellite(P0, InHand(game, P0, SpySatellite).InstanceId, rogue));
            Assert.IsInstanceOf<PlacementDecision>(game.PendingDecision);

            GameAssert.Accepted(game, Bot().Choose(game.ViewFor(P0)));

            Assert.AreEqual(rogue, game.ViewFor(P0).Tables[P0].Single().Cards.Single().InstanceId);
        }
    }
}
