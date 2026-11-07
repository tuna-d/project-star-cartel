using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    /// <summary>
    /// Nothing to Pay (GLOSSARY, Shields Window): an action that demands a payment asks no shield question of a target
    /// with nothing payable (Rogue Planets don't count); the payment goes through as nothing.
    /// </summary>
    public class NothingToPayTests
    {
        private static readonly PlayerId P3 = new PlayerId(3);

        // --- arranging ---

        /// <summary>Banks a card from the player's hand, or places it on their table (a Rogue Planet unassigned).</summary>
        private static void Play(Game game, PlayerId player, CardDefinition definition)
        {
            var card = InHand(game, player, definition);
            Command command;
            if (!definition.IsPlanet) command = new PlayToVault(player, card.InstanceId);
            else if (definition.Kind == CardKind.RoguePlanet) command = new PlacePlanet(player, card.InstanceId, null);
            else command = new PlacePlanet(player, card.InstanceId, definition.Systems[0]);
            GameAssert.Accepted(game, command);
        }

        /// <summary>
        /// A game at P0's second turn. P0 holds <paramref name="p0Hand"/> (Lyra planets are placed in the first turn when
        /// listed in <paramref name="p0Planets"/>); each opponent, in seat order, plays <c>opponentPlays[i]</c> on their turn.
        /// </summary>
        private static Game Ready(CardDefinition[] p0Planets, CardDefinition[] p0Hand, params CardDefinition[][] opponentPlays)
        {
            var hands = new[] { p0Planets.Concat(p0Hand).ToArray() }.Concat(opponentPlays).ToArray();
            var game = GameWhere(hands);
            foreach (var planet in p0Planets) Play(game, P0, planet);
            GameAssert.Accepted(game, new EndTurn(P0));
            for (var i = 0; i < opponentPlays.Length; i++)
            {
                var player = new PlayerId(i + 1);
                foreach (var definition in opponentPlays[i]) Play(game, player, definition);
                GameAssert.Accepted(game, new EndTurn(player));
            }
            return game;
        }

        private static GameResult PlayBounty(Game game, PlayerId target) =>
            GameAssert.Accepted(game, new PlayAction(P0, InHand(game, P0, Bounty).InstanceId, target));

        private static PlayTaxLevy Levy(Game game, CardDefinition levy, StarSystemId system, PlayerId? target = null, int doubleTaxes = 0) =>
            new PlayTaxLevy(P0, InHand(game, P0, levy).InstanceId, system, target,
                Enumerable.Range(0, doubleTaxes).Select(i => InHand(game, P0, DoubleTax, i).InstanceId).ToArray());

        private static void AssertSettledAsNothing(GameResult result, PlayerId payer, bool heldOnlyRoguePlanets = false)
        {
            var payments = result.Events.OfType<PaymentMade>().Where(p => p.Payer == payer).ToArray();
            Assert.AreEqual(1, payments.Length, "The payment is recorded as made.");
            CollectionAssert.IsEmpty(payments[0].Cards);
            Assert.AreEqual(heldOnlyRoguePlanets, payments[0].HeldOnlyRoguePlanets);
            Assert.IsFalse(result.Events.OfType<ShieldDecisionRequired>().Any(s => s.Player == payer), "They are never asked about shields.");
            Assert.IsFalse(result.Events.OfType<PaymentRequired>().Any(p => p.Payer == payer), "They are never asked to pay.");
        }

        // --- Bounty ---

        [Test]
        public void Bounty_AgainstATargetWithNothingPayable_OpensNoShieldDecision_AndRecordsAnEmptyPayment()
        {
            var game = Ready(new CardDefinition[0], new[] { Bounty }, new CardDefinition[0]);

            var result = PlayBounty(game, P1);

            AssertSettledAsNothing(result, P1);
            Assert.IsNull(game.PendingDecision);
            Assert.AreEqual(P0, game.ActivePlayer);
        }

        [Test]
        public void Bounty_AgainstATargetHoldingOnlyRoguePlanets_OpensNoShieldDecision_AndRecordsAnEmptyPayment()
        {
            var game = Ready(new CardDefinition[0], new[] { Bounty }, new[] { Rogue });

            var result = PlayBounty(game, P1);

            AssertSettledAsNothing(result, P1, heldOnlyRoguePlanets: true);
            Assert.IsNull(game.PendingDecision);
        }

        [Test]
        public void Bounty_AgainstATargetWithSomethingPayable_StillAsksThemAboutShields()
        {
            var game = Ready(new CardDefinition[0], new[] { Bounty }, new[] { Money1 });

            var result = PlayBounty(game, P1);

            Assert.IsTrue(result.Events.OfType<ShieldDecisionRequired>().Any(s => s.Player == P1));
            Assert.IsInstanceOf<ShieldDecision>(game.PendingDecision);
            Assert.AreEqual(P1, game.PendingDecision.Player);
        }

        [Test]
        public void Bounty_AgainstATargetWithSomethingPayable_AsksThemHoldingRaiseShields()
        {
            var game = GameWhere(new[] { Bounty }, new[] { RaiseShields, Money1 });
            GameAssert.Accepted(game, new EndTurn(P0));
            GameAssert.Accepted(game, new PlayToVault(P1, InHand(game, P1, Money1).InstanceId));
            GameAssert.Accepted(game, new EndTurn(P1));

            PlayBounty(game, P1);

            Assert.AreEqual(P1, ((ShieldDecision)game.PendingDecision).Player);
        }

        [Test]
        public void Bounty_AgainstATargetWithNothingPayable_EvenHoldingRaiseShields_AsksNoOne()
        {
            var game = GameWhere(new[] { Bounty }, new[] { RaiseShields });
            GameAssert.Accepted(game, new EndTurn(P0));
            GameAssert.Accepted(game, new EndTurn(P1));

            var result = PlayBounty(game, P1);

            AssertSettledAsNothing(result, P1);
            Assert.IsNull(game.PendingDecision);
            Assert.IsNotNull(InHand(game, P1, RaiseShields), "Their Raise Shields stays in their hand.");
        }

        // --- Tax Levy ---

        [Test]
        public void TaxLevy_Universal_AgainstATargetWithNothingPayable_OpensNoShieldDecision()
        {
            var game = Ready(new[] { Lyra }, new[] { Universal }, new CardDefinition[0]);

            var result = GameAssert.Accepted(game, Levy(game, Universal, StarSystemId.Lyra, P1));

            AssertSettledAsNothing(result, P1);
            Assert.IsNull(game.PendingDecision);
        }

        [Test]
        public void TaxLevy_Regional_SkipsTheTargetWithNothingPayable_AndAsksTheNextOneWithSomething()
        {
            var game = Ready(new[] { Draco, Draco }, new[] { Regional }, new CardDefinition[0], new[] { Money3 });

            var result = GameAssert.Accepted(game, Levy(game, Regional, StarSystemId.Draco));

            AssertSettledAsNothing(result, P1);
            Assert.AreEqual(P2, ((ShieldDecision)game.PendingDecision).Player);
            Assert.AreEqual(P2, ((ShieldDecisionRequired)result.Events.Last()).Player);
        }

        [Test]
        public void TaxLevy_DoubleTaxed_AgainstATargetHoldingOnlyRoguePlanets_OpensNoShieldDecision()
        {
            var game = Ready(new[] { Lyra }, new[] { Universal, DoubleTax }, new[] { Rogue });

            var result = GameAssert.Accepted(game, Levy(game, Universal, StarSystemId.Lyra, P1, doubleTaxes: 1));

            AssertSettledAsNothing(result, P1, heldOnlyRoguePlanets: true);
            Assert.IsNull(game.PendingDecision);
        }

        [Test]
        public void TaxLevy_AgainstATargetWithSomethingPayable_StillAsksThemAboutShields()
        {
            var game = Ready(new[] { Lyra }, new[] { Universal }, new[] { Lyra });

            GameAssert.Accepted(game, Levy(game, Universal, StarSystemId.Lyra, P1));

            Assert.AreEqual(P1, ((ShieldDecision)game.PendingDecision).Player);
        }

        // --- Galactic Gala ---

        [Test]
        public void GalacticGala_SkipsEveryTargetWithNothingPayable_AndAsksOnlyThoseWithSomething()
        {
            var game = Ready(new CardDefinition[0], new[] { GalacticGala },
                new CardDefinition[0], new[] { Money1 }, new[] { Rogue });

            var result = GameAssert.Accepted(game, new PlayAction(P0, InHand(game, P0, GalacticGala).InstanceId));

            AssertSettledAsNothing(result, P1);
            Assert.AreEqual(P2, ((ShieldDecision)game.PendingDecision).Player);

            var declined = GameAssert.AcceptedDecline(game);
            Assert.IsInstanceOf<PaymentRequired>(declined.Events.Last());
            var paid = GameAssert.Accepted(game, new PayDebt(P2, new[] { game.ViewFor(P2).Vaults[P2].Single().InstanceId }));
            AssertSettledAsNothing(paid, P3, heldOnlyRoguePlanets: true);
            Assert.IsNull(game.PendingDecision);
        }

        // --- Actions that demand no payment ---

        [Test]
        public void SpySatellite_DemandsNoPayment_SoItsTargetIsStillAsked()
        {
            var game = Ready(new CardDefinition[0], new[] { SpySatellite }, new[] { Lyra });
            var planet = game.ViewFor(P0).Tables[P1].SelectMany(g => g.Cards).Single();

            GameAssert.Accepted(game, new PlaySpySatellite(P0, InHand(game, P0, SpySatellite).InstanceId, planet.InstanceId));

            Assert.AreEqual(P1, ((ShieldDecision)game.PendingDecision).Player);
        }
    }
}
