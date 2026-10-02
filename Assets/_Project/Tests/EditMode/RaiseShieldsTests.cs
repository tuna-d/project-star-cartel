using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    /// <summary>Raise Shields, the answer to an action played against you, and the chains it starts.</summary>
    public class RaiseShieldsTests
    {
        // Tax tables used here (docs/rules.md): Draco 3 / 8, Lyra 1 / 2.

        // --- arranging ---

        /// <summary>
        /// A game of <c>1 + opponentCards.Length</c> players at P0's second turn. On their first turn every player banks
        /// the Money and places the Planets (in their first Star System) among their cards, up to three; the other cards
        /// stay in hand.
        /// </summary>
        private static Game Ready(CardDefinition[] p0Cards, params CardDefinition[][] opponentCards)
        {
            var hands = new[] { p0Cards }.Concat(opponentCards).ToArray();
            var game = GameWhere(hands);
            for (var p = 0; p < hands.Length; p++)
            {
                var player = new PlayerId(p);
                foreach (var definition in hands[p])
                {
                    var id = InHand(game, player, definition).InstanceId;
                    if (definition.Kind == CardKind.Money) GameAssert.Accepted(game, new PlayToVault(player, id));
                    else if (definition.IsPlanet) GameAssert.Accepted(game, new PlacePlanet(player, id, definition.Systems[0]));
                }
                GameAssert.Accepted(game, new EndTurn(player));
            }
            return game;
        }

        private static PlayRaiseShields Raise(Game game, PlayerId player) =>
            new PlayRaiseShields(player, InHand(game, player, RaiseShields).InstanceId);

        private static PlayAction PlayBounty(Game game, PlayerId target) =>
            new PlayAction(P0, InHand(game, P0, Bounty).InstanceId, target);

        private static Card OnTable(Game game, PlayerId player, CardDefinition definition) =>
            game.ViewFor(player).Tables[player].SelectMany(g => g.Cards).First(c => c.Definition == definition);

        // --- the decision ---

        [Test]
        public void AnActionAgainstAPlayer_OpensAShieldDecisionForThatPlayer_BeforeItTakesEffect()
        {
            var game = Ready(new[] { Bounty }, new[] { Money5 });
            var bounty = InHand(game, P0, Bounty);

            var events = GameAssert.Accepted(game, new PlayAction(P0, bounty.InstanceId, P1)).Events;

            Assert.AreEqual(2, events.Count);
            Assert.AreSame(bounty, ((ActionPlayed)events[0]).Card);
            var required = (ShieldDecisionRequired)events[1];
            Assert.AreEqual(P1, required.Player);
            var action = required.Action;
            Assert.AreEqual(P0, action.Player);
            Assert.AreEqual(P1, action.Target);
            Assert.AreSame(bounty, action.Card);
            CollectionAssert.IsEmpty(action.DoubleTaxes);
            Assert.AreEqual(CoreInfo.BountyAmount, action.Amount);

            var decision = (ShieldDecision)game.PendingDecision;
            Assert.AreEqual(P1, decision.Player);
            Assert.AreSame(action, decision.Action);
            CollectionAssert.IsEmpty(decision.Shields);
            Assert.IsFalse(decision.ActionIsCancelled);
            Assert.AreEqual(5, game.ViewFor(P1).VaultValue(P1));
            Assert.AreEqual(1, game.ViewFor(P0).PlaysThisTurn);
        }

        [Test]
        public void TheTargetDecides_EvenWithoutARaiseShieldsInHand()
        {
            var game = Ready(new[] { Bounty }, new[] { Money5 });

            GameAssert.Accepted(game, PlayBounty(game, P1));

            Assert.AreEqual(P1, game.PendingDecision.Player);
            Assert.IsInstanceOf<ShieldDecision>(game.PendingDecision);
        }

        [Test]
        public void DecliningShields_LetsTheActionTakeEffect()
        {
            var game = Ready(new[] { Bounty }, new[] { Money5, RaiseShields });
            GameAssert.Accepted(game, PlayBounty(game, P1));

            var events = GameAssert.Accepted(game, new DeclineShields(P1)).Events;

            Assert.AreEqual(2, events.Count);
            var accepted = (ActionAccepted)events[0];
            Assert.AreEqual(P1, accepted.Action.Target);
            CollectionAssert.IsEmpty(accepted.Shields);
            Assert.AreEqual(P1, ((PaymentRequired)events[1]).Payer);
            Assert.IsInstanceOf<PaymentDecision>(game.PendingDecision);
        }

        // --- the chain ---

        [Test]
        public void RaisingShields_CancelsTheAction_OnceTheActingPlayerDeclinesToAnswer()
        {
            var game = Ready(new[] { Bounty }, new[] { Money5, RaiseShields });
            GameAssert.Accepted(game, PlayBounty(game, P1));
            var shield = InHand(game, P1, RaiseShields);

            var raised = GameAssert.Accepted(game, new PlayRaiseShields(P1, shield.InstanceId)).Events;

            Assert.AreEqual(2, raised.Count);
            var shieldsRaised = (ShieldsRaised)raised[0];
            Assert.AreEqual(P1, shieldsRaised.Player);
            Assert.AreSame(shield, shieldsRaised.Card);
            Assert.AreEqual(P0, ((ShieldDecisionRequired)raised[1]).Player);
            var decision = (ShieldDecision)game.PendingDecision;
            Assert.AreEqual(P0, decision.Player);
            CollectionAssert.AreEqual(new[] { shield }, decision.Shields);
            Assert.IsTrue(decision.ActionIsCancelled);
            CollectionAssert.DoesNotContain(game.ViewFor(P1).Hand, shield);

            var declined = GameAssert.Accepted(game, new DeclineShields(P0)).Events;

            var cancelled = (ActionCancelled)declined.Single();
            Assert.AreEqual(P1, cancelled.Action.Target);
            CollectionAssert.AreEqual(new[] { shield }, cancelled.Shields);
            Assert.IsNull(game.PendingDecision);
            Assert.AreEqual(5, game.ViewFor(P1).VaultValue(P1));
            Assert.AreEqual(0, game.ViewFor(P0).VaultValue(P0));
            Assert.AreEqual(2, game.ViewFor(P0).DiscardPileSize);
        }

        [Test]
        public void TheActingPlayersRaiseShields_RestoresTheAction_AndTheChainGoesOnUntilSomeoneDeclines()
        {
            var game = Ready(new[] { Bounty, RaiseShields }, new[] { Money5, RaiseShields, RaiseShields });
            GameAssert.Accepted(game, PlayBounty(game, P1));
            var first = InHand(game, P1, RaiseShields);
            var counter = InHand(game, P0, RaiseShields);
            var second = InHand(game, P1, RaiseShields, 1);

            GameAssert.Accepted(game, new PlayRaiseShields(P1, first.InstanceId));
            var countered = GameAssert.Accepted(game, new PlayRaiseShields(P0, counter.InstanceId)).Events;
            Assert.AreEqual(P0, ((ShieldsRaised)countered[0]).Player);
            var decision = (ShieldDecision)game.PendingDecision;
            Assert.AreEqual(P1, decision.Player);
            Assert.IsFalse(decision.ActionIsCancelled);

            GameAssert.Accepted(game, new PlayRaiseShields(P1, second.InstanceId));
            Assert.AreEqual(P0, game.PendingDecision.Player);
            Assert.IsTrue(((ShieldDecision)game.PendingDecision).ActionIsCancelled);

            var cancelled = (ActionCancelled)GameAssert.Accepted(game, new DeclineShields(P0)).Events.Single();
            CollectionAssert.AreEqual(new[] { first, counter, second }, cancelled.Shields);
            Assert.IsNull(game.PendingDecision);
            Assert.AreEqual(5, game.ViewFor(P1).VaultValue(P1));
        }

        [Test]
        public void AShieldDecision_NamesWhoRaisedEachShieldOfTheChain()
        {
            var game = Ready(new[] { Bounty, RaiseShields }, new[] { Money5, RaiseShields, RaiseShields });
            GameAssert.Accepted(game, PlayBounty(game, P1));
            Assert.IsEmpty(((ShieldDecision)game.PendingDecision).ShieldsRaisedBy);

            GameAssert.Accepted(game, Raise(game, P1));
            GameAssert.Accepted(game, Raise(game, P0));
            GameAssert.Accepted(game, Raise(game, P1));

            CollectionAssert.AreEqual(new[] { P1, P0, P1 }, ((ShieldDecision)game.PendingDecision).ShieldsRaisedBy);
        }

        [Test]
        public void ARestoredAction_TakesEffect_WhenTheTargetDeclinesToAnswerAgain()
        {
            var game = Ready(new[] { Bounty, RaiseShields }, new[] { Money5, RaiseShields });
            GameAssert.Accepted(game, PlayBounty(game, P1));
            var shield = InHand(game, P1, RaiseShields);
            var counter = InHand(game, P0, RaiseShields);
            GameAssert.Accepted(game, new PlayRaiseShields(P1, shield.InstanceId));
            GameAssert.Accepted(game, new PlayRaiseShields(P0, counter.InstanceId));

            var events = GameAssert.Accepted(game, new DeclineShields(P1)).Events;

            var accepted = (ActionAccepted)events[0];
            CollectionAssert.AreEqual(new[] { shield, counter }, accepted.Shields);
            Assert.AreEqual(CoreInfo.BountyAmount, ((PaymentRequired)events[1]).Amount);
            Assert.IsInstanceOf<PaymentDecision>(game.PendingDecision);
        }

        // --- play limits ---

        [Test]
        public void ARaiseShieldsOnSomeoneElsesTurn_UsesNoPlay_ButTheActivePlayersCounterUsesOne()
        {
            var game = Ready(new[] { Bounty, RaiseShields }, new[] { Money5, RaiseShields });
            GameAssert.Accepted(game, PlayBounty(game, P1));
            Assert.AreEqual(1, game.ViewFor(P0).PlaysThisTurn);

            GameAssert.Accepted(game, Raise(game, P1));
            Assert.AreEqual(1, game.ViewFor(P0).PlaysThisTurn);

            GameAssert.Accepted(game, Raise(game, P0));
            Assert.AreEqual(2, game.ViewFor(P0).PlaysThisTurn);
        }

        [Test]
        public void TheActivePlayersCounter_WithNoPlaysLeft_IsNotOfferedAndIsRejected_ButTheyMayStillDecline()
        {
            var game = Ready(new[] { Draco, Universal, DoubleTax, DoubleTax, RaiseShields }, new[] { Money5, RaiseShields });
            GameAssert.Accepted(game, new PlayTaxLevy(P0, InHand(game, P0, Universal).InstanceId, StarSystemId.Draco, P1,
                new[] { InHand(game, P0, DoubleTax).InstanceId, InHand(game, P0, DoubleTax, 1).InstanceId }));
            GameAssert.Accepted(game, Raise(game, P1));
            Assert.AreEqual(CoreInfo.MaxPlaysPerTurn, game.ViewFor(P0).PlaysThisTurn);

            Assert.IsInstanceOf<DeclineShields>(game.LegalMoves().Commands.Single());
            GameAssert.RejectedWithoutChange(game, Raise(game, P0));

            GameAssert.Accepted(game, new DeclineShields(P0));
            Assert.IsNull(game.PendingDecision);
        }

        // --- rejections ---

        [Test]
        public void AnsweringAShieldDecision_ThatIsNotYours_IsRejected()
        {
            var game = Ready(new[] { Bounty, RaiseShields }, new[] { Money5, RaiseShields });
            GameAssert.Accepted(game, PlayBounty(game, P1));

            GameAssert.RejectedWithoutChange(game, Raise(game, P0));
            GameAssert.RejectedWithoutChange(game, new DeclineShields(P0));
        }

        [Test]
        public void RaisingShields_WithACardThatIsNotARaiseShieldsInHand_IsRejected()
        {
            var game = Ready(new[] { Bounty, RaiseShields }, new[] { Money5, RaiseShields, Bounty });
            GameAssert.Accepted(game, PlayBounty(game, P1));

            GameAssert.RejectedWithoutChange(game, new PlayRaiseShields(P1, InHand(game, P1, Bounty).InstanceId));
            GameAssert.RejectedWithoutChange(game, new PlayRaiseShields(P1, InHand(game, P0, RaiseShields).InstanceId));
            GameAssert.RejectedWithoutChange(game, new PlayRaiseShields(P1, -1));
        }

        [Test]
        public void RaiseShieldsOrDecline_WithNoShieldDecisionPending_IsRejected()
        {
            var game = Ready(new[] { RaiseShields }, new[] { Money5, RaiseShields });

            GameAssert.RejectedWithoutChange(game, Raise(game, P0));
            GameAssert.RejectedWithoutChange(game, new PlayAction(P0, InHand(game, P0, RaiseShields).InstanceId));
            GameAssert.RejectedWithoutChange(game, new DeclineShields(P0));
            GameAssert.RejectedWithoutChange(game, Raise(game, P1));
        }

        [Test]
        public void WhileAShieldDecisionIsPending_TheActivePlayerCannotPlayOn()
        {
            var game = Ready(new[] { Bounty, WarpJump }, new[] { Money5 });
            GameAssert.Accepted(game, PlayBounty(game, P1));

            GameAssert.RejectedWithoutChange(game, new PlayAction(P0, InHand(game, P0, WarpJump).InstanceId));
            GameAssert.RejectedWithoutChange(game, new EndTurn(P0));
        }

        [Test]
        public void RaiseShields_CanStillBeBankedAsCash()
        {
            var game = GameWhereP0Holds(RaiseShields);

            GameAssert.Accepted(game, new PlayToVault(P0, InHand(game, P0, RaiseShields).InstanceId));

            Assert.AreEqual(4, game.ViewFor(P0).VaultValue(P0));
        }

        // --- actions against every opponent ---

        [Test]
        public void GalacticGala_EachTargetDecidesInTurn_AndAShieldProtectsOnlyItsOwner()
        {
            var game = Ready(new[] { GalacticGala }, new[] { Money5, RaiseShields }, new[] { Money5 });
            GameAssert.Accepted(game, new PlayAction(P0, InHand(game, P0, GalacticGala).InstanceId));
            Assert.AreEqual(P1, game.PendingDecision.Player);

            GameAssert.Accepted(game, Raise(game, P1));
            var events = GameAssert.Accepted(game, new DeclineShields(P0)).Events;

            Assert.AreEqual(P1, ((ActionCancelled)events[0]).Action.Target);
            var next = (ShieldDecisionRequired)events[1];
            Assert.AreEqual(P2, next.Player);
            Assert.AreEqual(P2, next.Action.Target);
            Assert.AreEqual(CoreInfo.GalacticGalaAmount, next.Action.Amount);

            GameAssert.Accepted(game, new DeclineShields(P2));
            GameAssert.Accepted(game, new PayDebt(P2, new[] { game.ViewFor(P2).Vaults[P2][0].InstanceId }));
            Assert.IsNull(game.PendingDecision);
            Assert.AreEqual(5, game.ViewFor(P0).VaultValue(P0));
            Assert.AreEqual(5, game.ViewFor(P0).VaultValue(P1));
        }

        [Test]
        public void RegionalTaxLevy_TheNextTargetDecides_AfterThePreviousOneHasPaid()
        {
            var game = Ready(new[] { Draco, Regional }, new[] { Money5 }, new[] { Money5, RaiseShields });
            GameAssert.Accepted(game, new PlayTaxLevy(P0, InHand(game, P0, Regional).InstanceId, StarSystemId.Draco));
            GameAssert.Accepted(game, new DeclineShields(P1));

            var paid = GameAssert.Accepted(game, new PayDebt(P1, new[] { game.ViewFor(P1).Vaults[P1][0].InstanceId })).Events;

            Assert.AreEqual(P2, ((ShieldDecisionRequired)paid.Last()).Player);
            GameAssert.Accepted(game, Raise(game, P2));
            GameAssert.Accepted(game, new DeclineShields(P0));
            Assert.IsNull(game.PendingDecision);
            Assert.AreEqual(5, game.ViewFor(P0).VaultValue(P0));
            Assert.AreEqual(5, game.ViewFor(P0).VaultValue(P2));
        }

        // --- Double Tax ---

        [Test]
        public void RaisingShieldsAgainstATaxLevyWithDoubleTax_CancelsBothTogether()
        {
            var game = Ready(new[] { Draco, Universal, DoubleTax }, new[] { Money5, Money5, RaiseShields });
            var levy = InHand(game, P0, Universal);
            var doubleTax = InHand(game, P0, DoubleTax);
            GameAssert.Accepted(game, new PlayTaxLevy(P0, levy.InstanceId, StarSystemId.Draco, P1, new[] { doubleTax.InstanceId }));
            var decision = (ShieldDecision)game.PendingDecision;
            Assert.AreSame(levy, decision.Action.Card);
            CollectionAssert.AreEqual(new[] { doubleTax }, decision.Action.DoubleTaxes);
            Assert.AreEqual(6, decision.Action.Amount);

            GameAssert.Accepted(game, Raise(game, P1));
            var cancelled = (ActionCancelled)GameAssert.Accepted(game, new DeclineShields(P0)).Events.Single();

            Assert.AreSame(levy, cancelled.Action.Card);
            CollectionAssert.AreEqual(new[] { doubleTax }, cancelled.Action.DoubleTaxes);
            Assert.IsNull(game.PendingDecision);
            Assert.AreEqual(10, game.ViewFor(P1).VaultValue(P1));
            Assert.AreEqual(3, game.ViewFor(P0).DiscardPileSize);
        }

        // --- actions that move Planets ---

        [Test]
        public void SpySatellite_NamesThePlanetInTheDecision_AndAShieldKeepsItInPlace()
        {
            var game = Ready(new[] { SpySatellite }, new[] { Draco, RaiseShields });
            var draco = OnTable(game, P1, Draco);
            GameAssert.Accepted(game, new PlaySpySatellite(P0, InHand(game, P0, SpySatellite).InstanceId, draco.InstanceId));
            Assert.AreSame(draco, ((ShieldDecision)game.PendingDecision).Action.Planet);

            GameAssert.Accepted(game, Raise(game, P1));
            GameAssert.Accepted(game, new DeclineShields(P0));

            Assert.AreSame(draco, OnTable(game, P1, Draco));
            CollectionAssert.IsEmpty(game.ViewFor(P0).Tables[P0]);
        }

        [Test]
        public void SpySatellite_TakesThePlanet_OnceTheTargetAccepts()
        {
            var game = Ready(new[] { SpySatellite }, new[] { Draco });
            var draco = OnTable(game, P1, Draco);
            GameAssert.Accepted(game, new PlaySpySatellite(P0, InHand(game, P0, SpySatellite).InstanceId, draco.InstanceId));
            CollectionAssert.IsEmpty(game.ViewFor(P0).Tables[P0]);

            var events = GameAssert.Accepted(game, new DeclineShields(P1)).Events;

            Assert.IsInstanceOf<ActionAccepted>(events[0]);
            Assert.AreSame(draco, ((PlanetStolen)events[1]).Card);
            Assert.AreSame(draco, OnTable(game, P0, Draco));
        }

        [Test]
        public void PlanetSwap_NamesBothPlanets_AndAShieldKeepsBothInPlace()
        {
            var game = Ready(new[] { Lyra, PlanetSwap }, new[] { Draco, RaiseShields });
            var lyra = OnTable(game, P0, Lyra);
            var draco = OnTable(game, P1, Draco);
            GameAssert.Accepted(game, new PlayPlanetSwap(P0, InHand(game, P0, PlanetSwap).InstanceId, lyra.InstanceId, draco.InstanceId));
            var action = ((ShieldDecision)game.PendingDecision).Action;
            Assert.AreSame(draco, action.Planet);
            Assert.AreSame(lyra, action.GivenPlanet);

            GameAssert.Accepted(game, Raise(game, P1));
            GameAssert.Accepted(game, new DeclineShields(P0));

            Assert.AreSame(lyra, OnTable(game, P0, Lyra));
            Assert.AreSame(draco, OnTable(game, P1, Draco));
        }

        [Test]
        public void SystemInvasion_ShieldedAgainst_LeavesTheCompleteSystemWithItsOwner()
        {
            var game = Ready(new[] { SystemInvasion }, new[] { Lyra, Lyra, RaiseShields });
            var lyra = OnTable(game, P1, Lyra);
            GameAssert.Accepted(game, new PlaySystemInvasion(P0, InHand(game, P0, SystemInvasion).InstanceId, lyra.InstanceId));

            GameAssert.Accepted(game, Raise(game, P1));
            GameAssert.Accepted(game, new DeclineShields(P0));

            Assert.IsTrue(game.ViewFor(P1).Tables[P1].Single().IsComplete);
            CollectionAssert.IsEmpty(game.ViewFor(P0).Tables[P0]);
        }

        // --- actions against nobody ---

        [Test]
        public void WarpJumpAndAddOns_AreNotPlayedAgainstAnyone_AndOpenNoShieldDecision()
        {
            var game = Ready(new[] { Lyra, Lyra, WarpJump, SpaceStation }, new[] { RaiseShields });

            GameAssert.Accepted(game, new PlayAction(P0, InHand(game, P0, WarpJump).InstanceId));
            Assert.IsNull(game.PendingDecision);
            GameAssert.Accepted(game, new PlaceAddOn(P0, InHand(game, P0, SpaceStation).InstanceId, StarSystemId.Lyra));
            Assert.IsNull(game.PendingDecision);
        }
    }
}
