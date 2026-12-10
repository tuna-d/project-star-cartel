using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    public class GameSummaryTests
    {
        [Test]
        public void TheFinishedGameSummaryShowsDistinctCompleteSystemsAndVaultValuesForEverySeat()
        {
            var game = GameOfTwelveCards(
                new[] { Lyra, Lyra, Lyra, Lyra, Money1, Money1, Money1 },
                new[] { Money5, Money5, Money5, Money5, Draco });
            PlayEveryCardOut(game);

            CollectionAssert.AreEqual(new[] { 1, 0 }, game.Summary.Select(r => r.CompleteSystems));
            CollectionAssert.AreEqual(new[] { 3, 20 }, game.Summary.Select(r => r.VaultValue));
            CollectionAssert.AreEqual(new[] { 0, 0 }, game.Summary.Select(r => r.CrystalsCollected));
        }

        private static Card OnTable(Game game, PlayerId p, CardDefinition d) => game.ViewFor(p).Tables[p].SelectMany(g => g.Cards).First(c => c.Definition == d);
        private static Game Ready(CardDefinition[] first, CardDefinition[] second)
        {
            var game = GameWhere(first, second);
            for (var i = 0; i < 2; i++)
            {
                var p = new PlayerId(i);
                foreach (var d in (i == 0 ? first : second).Where(d => d.IsPlanet).OrderBy(d => d.Kind == CardKind.RoguePlanet ? 0 : 1))
                    GameAssert.Accepted(game, new PlacePlanet(p, InHand(game, p, d).InstanceId, d.Kind == CardKind.RoguePlanet ? (StarSystemId?)null : d.Systems[0],
                        d.Kind != CardKind.RoguePlanet && game.ViewFor(p).UnassignedRoguePlanets[p].Count > 0));
                if ((i == 0 ? first : second).Contains(SpaceStation))
                    GameAssert.Accepted(game, new PlaceAddOn(p, InHand(game, p, SpaceStation).InstanceId, StarSystemId.Draco));
                GameAssert.Accepted(game, new EndTurn(p));
            }
            return game;
        }

        [TestCase(0, TestName = "BountyCountsTheCashValueOfPlanetPaymentsWithoutCallingThemTakenPlanets")]
        [TestCase(1, TestName = "GalacticGalaCountsTheOverpaidPlanetCashValue")]
        [TestCase(2, TestName = "UniversalTaxCountsTheOverpaidPlanetCashValue")]
        public void PaymentCountsOnlyTheValueActuallyReceived(int action)
        {
            var definition = action == 0 ? Bounty : action == 1 ? GalacticGala : Universal;
            var game = Ready(new[] { Draco, definition }, new[] { Draco });
            var card = InHand(game, P0, definition);
            GameAssert.AcceptedUnshielded(game, action == 2
                ? (Command)new PlayTaxLevy(P0, card.InstanceId, StarSystemId.Draco, P1)
                : new PlayAction(P0, card.InstanceId, action == 0 ? (PlayerId?)P1 : null));
            GameAssert.Accepted(game, new PayDebt(P1, new[] { OnTable(game, P1, Draco).InstanceId }));
            CollectionAssert.AreEqual(new[] { 4, 0 }, game.Summary.Select(r => r.CrystalsCollected));
            CollectionAssert.AreEqual(new[] { 0, 0 }, game.Summary.Select(r => r.PlanetsTaken));
        }
        [TestCase(1, 1)]
        [TestCase(2, 0)]
        [TestCase(3, 1)]
        public void ShieldChainsCreditOnlyThePlayerWhoseFinalShieldCancelsTheAction(int shields, int blocked)
        {
            // P1 owns a Planet to pay with, so they are asked about shields.
            var game = Ready(new[] { Bounty, RaiseShields }, new[] { RaiseShields, RaiseShields, Lyra });
            GameAssert.Accepted(game, new PlayAction(P0, InHand(game, P0, Bounty).InstanceId, P1));
            for (var n = 0; n < shields; n++)
            {
                var p = n % 2 == 0 ? P1 : P0;
                GameAssert.Accepted(game, new PlayRaiseShields(p, InHand(game, p, RaiseShields).InstanceId));
            }
            GameAssert.AcceptedDecline(game);
            CollectionAssert.AreEqual(new[] { 0, blocked }, game.Summary.Select(r => r.ActionsBlocked));
        }
        [Test]
        public void SystemInvasionCountsEveryPlanetIncludingRogueButNotAddOns()
        {
            var game = Ready(new[] { SystemInvasion }, new[] { Draco, Rogue, SpaceStation });
            GameAssert.AcceptedUnshielded(game, new PlaySystemInvasion(P0, InHand(game, P0, SystemInvasion).InstanceId, OnTable(game, P1, Draco).InstanceId));
            CollectionAssert.AreEqual(new[] { 2, 0 }, game.Summary.Select(r => r.PlanetsTaken));
        }
        [Test]
        public void PlanetSwapCountsThePlanetReceivedOnlyForThePlayerWhoPlayedIt()
        {
            var game = Ready(new[] { PlanetSwap, Lyra }, new[] { Draco });
            GameAssert.AcceptedUnshielded(game, new PlayPlanetSwap(P0, InHand(game, P0, PlanetSwap).InstanceId,
                OnTable(game, P0, Lyra).InstanceId, OnTable(game, P1, Draco).InstanceId));
            CollectionAssert.AreEqual(new[] { 1, 0 }, game.Summary.Select(r => r.PlanetsTaken));
        }
        [Test]
        public void SpySatelliteCountsThePlanetTakenOnlyForItsReceiver()
        {
            var game = Ready(new[] { SpySatellite }, new[] { Draco });
            GameAssert.AcceptedUnshielded(game, new PlaySpySatellite(P0, InHand(game, P0, SpySatellite).InstanceId, OnTable(game, P1, Draco).InstanceId));
            CollectionAssert.AreEqual(new[] { 1, 0 }, game.Summary.Select(r => r.PlanetsTaken));
        }

        [Test]
        public void RegionalDoubleTaxCountsTheActualOverpaidCardsReceivedFromEveryOpponent()
        {
            var game = GameWhere(new[] { Draco, Regional, DoubleTax }, new[] { Money5, Money3 }, new[] { Money5, Money3 });
            GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, Draco).InstanceId, StarSystemId.Draco));
            GameAssert.Accepted(game, new EndTurn(P0));
            foreach (var p in new[] { P1, P2 })
            {
                foreach (var d in new[] { Money5, Money3 }) GameAssert.Accepted(game, new PlayToVault(p, InHand(game, p, d).InstanceId));
                GameAssert.Accepted(game, new EndTurn(p));
            }
            GameAssert.Accepted(game, new PlayTaxLevy(P0, InHand(game, P0, Regional).InstanceId, StarSystemId.Draco,
                null, new[] { InHand(game, P0, DoubleTax).InstanceId }));
            foreach (var p in new[] { P1, P2 })
            {
                GameAssert.AcceptedDecline(game);
                GameAssert.Accepted(game, new PayDebt(p, game.ViewFor(p).Vaults[p].Select(c => c.InstanceId).ToArray()));
            }
            CollectionAssert.AreEqual(new[] { 16, 0, 0 }, game.Summary.Select(r => r.CrystalsCollected));
        }

        [Test]
        public void TurnsIncludeTheOpeningTurn_AndRejectedCommandsDoNotCount()
        {
            var game = GameWhereP0Holds(Money1);
            var opening = game.Summary;
            GameAssert.RejectedWithoutChange(game, new EndTurn(P1));
            GameAssert.Accepted(game, new EndTurn(P0));
            CollectionAssert.AreEqual(new[] { 1, 1 }, game.Summary.Select(r => r.TurnsPlayed));
            CollectionAssert.AreEqual(new[] { 1, 0 }, opening.Select(r => r.TurnsPlayed));
        }
    }
}
