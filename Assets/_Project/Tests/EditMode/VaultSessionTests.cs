using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    /// <summary>The viewer's Vault as the <see cref="HotSeatSession"/>'s Screen Model lists it: one stack, from the highest Cash Value.</summary>
    public class VaultSessionTests
    {
        [Test]
        public void TheVault_IsSortedFromTheHighestCashValue_CardsOfEqualValueInTheOrderTheyWentIn()
        {
            var game = GameWhereP0Holds(Money1, Money5, SpySatellite);
            var filler = game.ViewFor(P0).Hand.First(c => c.Definition.Id.StartsWith("t"));
            foreach (var card in new[] { InHand(game, P0, Money1), filler, InHand(game, P0, Money5) })
                GameAssert.Accepted(game, new PlayToVault(P0, card.InstanceId));
            GameAssert.Accepted(game, new EndTurn(P0));
            GameAssert.Accepted(game, new EndTurn(P1));
            GameAssert.Accepted(game, new PlayToVault(P0, InHand(game, P0, SpySatellite).InstanceId));
            var session = HotSeatSession.Start(game, openHands: true);

            var vault = session.Screen.Vault;

            CollectionAssert.AreEqual(new[] { Money5, SpySatellite, Money1, filler.Definition }, vault.Select(c => c.Definition));
            Assert.AreEqual(filler, vault[3]);
            CollectionAssert.AreEquivalent(session.Screen.View.Vaults[P0], vault);
        }

        [Test]
        public void TheVault_IsTheViewers()
        {
            var game = GameWhere(new CardDefinition[0], new[] { Money3 });
            GameAssert.Accepted(game, new EndTurn(P0));
            GameAssert.Accepted(game, new PlayToVault(P1, InHand(game, P1, Money3).InstanceId));
            var session = HotSeatSession.Start(game, openHands: true);

            Assert.AreEqual(P1, session.Screen.Viewer);
            Assert.AreEqual(Money3, session.Screen.Vault.Single().Definition);
        }
    }
}
