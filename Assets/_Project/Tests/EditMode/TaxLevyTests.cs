using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    public class TaxLevyTests
    {
        // Tax tables used here (docs/rules.md): Draco 3 / 8, Lyra 1 / 2.

        // --- arranging ---

        /// <summary>
        /// A game of <c>1 + opponentVaults.Length</c> players at P0's second turn. P0 placed <paramref name="p0Planets"/>
        /// (up to three) in their first Star System during their first turn and now holds <paramref name="p0Cards"/>;
        /// each opponent banked their <c>opponentVaults</c> cards (up to three).
        /// </summary>
        private static Game TaxReady(CardDefinition[] p0Planets, CardDefinition[] p0Cards, params CardDefinition[][] opponentVaults)
        {
            var game = GameWhere(new[] { p0Planets.Concat(p0Cards).ToArray() }.Concat(opponentVaults).ToArray());
            foreach (var planet in p0Planets)
                GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, planet).InstanceId, planet.Systems[0]));
            GameAssert.Accepted(game, new EndTurn(P0));
            for (var i = 0; i < opponentVaults.Length; i++)
            {
                var player = new PlayerId(i + 1);
                foreach (var definition in opponentVaults[i])
                    GameAssert.Accepted(game, new PlayToVault(player, InHand(game, player, definition).InstanceId));
                GameAssert.Accepted(game, new EndTurn(player));
            }
            return game;
        }

        private static PlayTaxLevy Levy(Game game, CardDefinition levy, StarSystemId system, PlayerId? target = null, int doubleTaxes = 0) =>
            new PlayTaxLevy(P0, InHand(game, P0, levy).InstanceId, system, target,
                Enumerable.Range(0, doubleTaxes).Select(i => InHand(game, P0, DoubleTax, i).InstanceId).ToArray());

        private static Card Vaulted(Game game, PlayerId player, CardDefinition definition, int skip = 0) =>
            game.ViewFor(player).Vaults[player].Where(c => c.Definition == definition).Skip(skip).First();

        private static PayDebt Pay(PlayerId payer, params Card[] cards) =>
            new PayDebt(payer, cards.Select(c => c.InstanceId).ToArray());

        // --- Tax ---

        [Test]
        public void Tax_FollowsTheTaxTable_ForThePlanetsTheOwnerHoldsInTheStarSystem()
        {
            var game = GameWhereP0Holds(Draco, Draco, Draco);
            Assert.AreEqual(0, game.ViewFor(P1).Tax(P0, StarSystemId.Draco));

            GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, Draco).InstanceId, StarSystemId.Draco));
            Assert.AreEqual(3, game.ViewFor(P1).Tax(P0, StarSystemId.Draco));
            GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, Draco).InstanceId, StarSystemId.Draco));
            Assert.AreEqual(8, game.ViewFor(P1).Tax(P0, StarSystemId.Draco));

            // A third Planet starts a second Planet Group; the Tax stays that of the Complete System.
            GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, Draco).InstanceId, StarSystemId.Draco));
            Assert.AreEqual(8, game.ViewFor(P1).Tax(P0, StarSystemId.Draco));

            Assert.AreEqual(0, game.ViewFor(P1).Tax(P0, StarSystemId.Lyra));
            Assert.AreEqual(0, game.ViewFor(P1).Tax(P1, StarSystemId.Draco));
        }

        // --- Regional Tax Levy ---

        [Test]
        public void RegionalTaxLevy_ChargesTheTaxOfAPrintedStarSystem_ToEveryOpponent_InSeatOrder()
        {
            var game = TaxReady(new[] { Draco, Draco }, new[] { Regional }, new[] { Money5, Money3 }, new[] { Money5, Money5 });
            var levy = InHand(game, P0, Regional);

            var events = GameAssert.AcceptedUnshielded(game, new PlayTaxLevy(P0, levy.InstanceId, StarSystemId.Draco)).Events;

            Assert.AreEqual(4, events.Count);
            var levied = (TaxLevied)events[0];
            Assert.AreEqual(P0, levied.Player);
            Assert.AreSame(levy, levied.Levy);
            CollectionAssert.IsEmpty(levied.DoubleTaxes);
            Assert.AreEqual(StarSystemId.Draco, levied.System);
            Assert.AreEqual(8, levied.Amount);
            Assert.AreEqual(P1, ((ShieldDecisionRequired)events[1]).Player);
            Assert.IsInstanceOf<ActionAccepted>(events[2]);
            var first = (PaymentRequired)events[3];
            Assert.AreEqual(P1, first.Payer);
            Assert.AreEqual(P0, first.Creditor);
            Assert.AreEqual(8, first.Amount);
            var view = game.ViewFor(P0);
            Assert.AreEqual(1, view.PlaysThisTurn);
            Assert.AreEqual(1, view.DiscardPileSize);
            CollectionAssert.DoesNotContain(view.Hand, levy);

            GameAssert.Accepted(game, Pay(P1, Vaulted(game, P1, Money5), Vaulted(game, P1, Money3)));
            var second = (PaymentRequired)GameAssert.AcceptedDecline(game).Events.Last();
            Assert.AreEqual(P2, second.Payer);
            Assert.AreEqual(8, second.Amount);

            GameAssert.Accepted(game, Pay(P2, Vaulted(game, P2, Money5), Vaulted(game, P2, Money5, 1)));
            Assert.IsNull(game.PendingDecision);
            Assert.AreEqual(18, game.ViewFor(P0).VaultValue(P0));
        }

        [Test]
        public void RegionalTaxLevy_ForAStarSystemNotPrintedOnIt_OrWithATarget_IsRejected()
        {
            var game = TaxReady(new[] { Draco, Lyra }, new[] { Regional }, new[] { Money5 });

            GameAssert.RejectedWithoutChange(game, Levy(game, Regional, StarSystemId.Lyra));
            GameAssert.RejectedWithoutChange(game, Levy(game, Regional, StarSystemId.Draco, P1));
        }

        // --- Universal Tax Levy ---

        [Test]
        public void UniversalTaxLevy_ChargesTheTaxOfAnyOwnedStarSystem_ToTheOneChosenOpponent()
        {
            var game = TaxReady(new[] { Lyra, Lyra }, new[] { Universal }, new[] { Money5 }, new[] { Money5 });

            var events = GameAssert.AcceptedUnshielded(game, Levy(game, Universal, StarSystemId.Lyra, P2)).Events;

            Assert.AreEqual(2, ((TaxLevied)events[0]).Amount);
            var required = (PaymentRequired)events.Single(e => e is PaymentRequired);
            Assert.AreEqual(P2, required.Payer);
            Assert.AreEqual(2, required.Amount);

            GameAssert.Accepted(game, Pay(P2, Vaulted(game, P2, Money5)));
            Assert.IsNull(game.PendingDecision);
            Assert.AreEqual(5, game.ViewFor(P0).VaultValue(P1));
        }

        [Test]
        public void UniversalTaxLevy_WithoutATarget_AgainstOneself_OrAgainstAnUnseatedPlayer_IsRejected()
        {
            var game = TaxReady(new[] { Lyra }, new[] { Universal }, new[] { Money5 });

            GameAssert.RejectedWithoutChange(game, Levy(game, Universal, StarSystemId.Lyra));
            GameAssert.RejectedWithoutChange(game, Levy(game, Universal, StarSystemId.Lyra, P0));
            GameAssert.RejectedWithoutChange(game, Levy(game, Universal, StarSystemId.Lyra, P2));
        }

        [Test]
        public void TaxLevy_ForAStarSystemThePlayerOwnsNoPlanetsIn_IsRejected()
        {
            var game = TaxReady(new[] { Lyra }, new[] { Regional, Universal }, new[] { Money5 });

            GameAssert.RejectedWithoutChange(game, Levy(game, Regional, StarSystemId.Draco));
            GameAssert.RejectedWithoutChange(game, Levy(game, Regional, StarSystemId.Andromeda));
            GameAssert.RejectedWithoutChange(game, Levy(game, Universal, StarSystemId.Draco, P1));
        }

        // --- Double Tax ---

        [Test]
        public void DoubleTax_PlayedWithATaxLevy_DoublesTheAmount_AndUsesAPlayOfItsOwn()
        {
            var game = TaxReady(new[] { Draco }, new[] { Regional, DoubleTax }, new[] { Money5 });
            var doubleTax = InHand(game, P0, DoubleTax);

            var events = GameAssert.AcceptedUnshielded(game, Levy(game, Regional, StarSystemId.Draco, doubleTaxes: 1)).Events;

            var levied = (TaxLevied)events[0];
            CollectionAssert.AreEqual(new[] { doubleTax }, levied.DoubleTaxes);
            Assert.AreEqual(6, levied.Amount);
            Assert.AreEqual(6, events.OfType<PaymentRequired>().Single().Amount);
            var view = game.ViewFor(P0);
            Assert.AreEqual(2, view.PlaysThisTurn);
            Assert.AreEqual(2, view.DiscardPileSize);
            CollectionAssert.DoesNotContain(view.Hand, doubleTax);
        }

        [Test]
        public void TwoDoubleTax_PlayedWithATaxLevy_QuadrupleTheAmount_AndUseAllThreePlays()
        {
            var game = TaxReady(new[] { Lyra }, new[] { Universal, DoubleTax, DoubleTax }, new[] { Money5 });

            var events = GameAssert.AcceptedUnshielded(game, Levy(game, Universal, StarSystemId.Lyra, P1, 2)).Events;

            Assert.AreEqual(4, ((TaxLevied)events[0]).Amount);
            Assert.AreEqual(4, events.OfType<PaymentRequired>().Single().Amount);
            Assert.AreEqual(CoreInfo.MaxPlaysPerTurn, game.ViewFor(P0).PlaysThisTurn);
            Assert.AreEqual(3, game.ViewFor(P0).DiscardPileSize);
        }

        [Test]
        public void TaxLevyAmount_IsTheTaxDoubledForEachDoubleTax()
        {
            var game = TaxReady(new[] { Draco }, new CardDefinition[0], new[] { Money5 });
            var view = game.ViewFor(P1);

            Assert.AreEqual(3, view.TaxLevyAmount(P0, StarSystemId.Draco, 0));
            Assert.AreEqual(6, view.TaxLevyAmount(P0, StarSystemId.Draco, 1));
            Assert.AreEqual(12, view.TaxLevyAmount(P0, StarSystemId.Draco, 2));
            Assert.AreEqual(0, view.TaxLevyAmount(P0, StarSystemId.Lyra, 1));
        }

        [Test]
        public void DoubleTax_WithoutAPlayLeftForEachCard_IsRejected()
        {
            var game = TaxReady(new[] { Lyra }, new[] { Universal, DoubleTax, DoubleTax, Money3 }, new[] { Money5 });
            GameAssert.Accepted(game, new PlayToVault(P0, InHand(game, P0, Money3).InstanceId));

            GameAssert.RejectedWithoutChange(game, Levy(game, Universal, StarSystemId.Lyra, P1, 2));
            GameAssert.AcceptedUnshielded(game, Levy(game, Universal, StarSystemId.Lyra, P1, 1));
        }

        [Test]
        public void DoubleTax_NotInHand_NotADoubleTax_OrChosenTwice_IsRejected()
        {
            var game = TaxReady(new[] { Lyra }, new[] { Universal, DoubleTax, Bounty }, new[] { Money5 });
            var universal = InHand(game, P0, Universal).InstanceId;
            var doubleTax = InHand(game, P0, DoubleTax).InstanceId;
            var bounty = InHand(game, P0, Bounty).InstanceId;
            var p1Money = Vaulted(game, P1, Money5).InstanceId;

            GameAssert.RejectedWithoutChange(game, new PlayTaxLevy(P0, universal, StarSystemId.Lyra, P1, new[] { p1Money }));
            GameAssert.RejectedWithoutChange(game, new PlayTaxLevy(P0, universal, StarSystemId.Lyra, P1, new[] { bounty }));
            GameAssert.RejectedWithoutChange(game, new PlayTaxLevy(P0, universal, StarSystemId.Lyra, P1, new[] { doubleTax, doubleTax }));
            GameAssert.RejectedWithoutChange(game, new PlayTaxLevy(P0, universal, StarSystemId.Lyra, P1, new[] { universal }));
        }

        [Test]
        public void DoubleTax_OnItsOwn_IsRejected()
        {
            var game = TaxReady(new[] { Lyra }, new[] { DoubleTax }, new[] { Money5 });
            var doubleTax = InHand(game, P0, DoubleTax).InstanceId;

            GameAssert.RejectedWithoutChange(game, new PlayAction(P0, doubleTax));
            GameAssert.RejectedWithoutChange(game, new PlayAction(P0, doubleTax, P1));
            GameAssert.RejectedWithoutChange(game, new PlayTaxLevy(P0, doubleTax, StarSystemId.Lyra, P1));
        }

        [Test]
        public void ATaxLevy_OnlyPlaysThroughPlayTaxLevy_AndOnlyTaxLeviesDo()
        {
            var game = TaxReady(new[] { Lyra }, new[] { Universal, Bounty }, new[] { Money5 });

            GameAssert.RejectedWithoutChange(game, new PlayAction(P0, InHand(game, P0, Universal).InstanceId, P1));
            GameAssert.RejectedWithoutChange(game, new PlayTaxLevy(P0, InHand(game, P0, Bounty).InstanceId, StarSystemId.Lyra, P1));
        }

        [Test]
        public void TaxLevy_OnSomeoneElsesTurn_IsRejected()
        {
            var game = GameWhere(new[] { Lyra }, new[] { Lyra, Universal });
            GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, Lyra).InstanceId, StarSystemId.Lyra));
            GameAssert.Accepted(game, new EndTurn(P0));
            GameAssert.Accepted(game, new PlacePlanet(P1, InHand(game, P1, Lyra).InstanceId, StarSystemId.Lyra));
            GameAssert.Accepted(game, new EndTurn(P1));

            GameAssert.RejectedWithoutChange(game,
                new PlayTaxLevy(P1, InHand(game, P1, Universal).InstanceId, StarSystemId.Lyra, P0));
        }

        // --- payment ---

        [Test]
        public void TaxLevy_IsCollectedByTheRulesOfPayment()
        {
            // P1 has nothing payable and is skipped; P2 owns less than the Tax and hands over everything.
            var game = TaxReady(new[] { Draco, Draco }, new[] { Regional }, new CardDefinition[0], new[] { Money3 });

            var events = GameAssert.AcceptedUnshielded(game, Levy(game, Regional, StarSystemId.Draco)).Events;

            var skipped = events.OfType<PaymentMade>().Single();
            Assert.AreEqual(P1, skipped.Payer);
            CollectionAssert.IsEmpty(skipped.Cards);
            Assert.AreEqual(P2, ((ShieldDecisionRequired)events.Last()).Player);
            Assert.AreEqual(P2, ((PaymentRequired)GameAssert.AcceptedDecline(game).Events.Last()).Payer);

            GameAssert.Accepted(game, Pay(P2, Vaulted(game, P2, Money3)));
            Assert.IsNull(game.PendingDecision);
            Assert.AreEqual(3, game.ViewFor(P0).VaultValue(P0));
        }
    }
}
