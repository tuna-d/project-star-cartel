using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    public class PaymentTests
    {
        // --- arranging ---

        /// <summary>Banks a card from the player's hand, or places it on their table (a Rogue Planet unassigned, a Dual Planet in its first Star System).</summary>
        private static void Play(Game game, PlayerId player, CardDefinition definition)
        {
            var card = InHand(game, player, definition);
            Command command;
            if (!definition.IsPlanet) command = new PlayToVault(player, card.InstanceId);
            else if (definition.Kind == CardKind.RoguePlanet) command = new PlacePlanet(player, card.InstanceId, null);
            else command = new PlacePlanet(player, card.InstanceId, definition.Systems[0]);
            GameAssert.Accepted(game, command);
        }

        /// <summary>Ends P0's first turn; each opponent in turn plays <c>opponentCards[i]</c> (up to three) and ends theirs, so P0's second turn starts.</summary>
        private static void OpponentsPrepare(Game game, params CardDefinition[][] opponentCards)
        {
            GameAssert.Accepted(game, new EndTurn(P0));
            for (var i = 0; i < opponentCards.Length; i++)
            {
                var player = new PlayerId(i + 1);
                foreach (var definition in opponentCards[i]) Play(game, player, definition);
                GameAssert.Accepted(game, new EndTurn(player));
            }
        }

        /// <summary>A two-player game at P0's second turn, P0 holding a Bounty, P1 having played <paramref name="p1Plays"/>.</summary>
        private static Game BountyReady(params CardDefinition[] p1Plays)
        {
            var game = GameWhere(new[] { Bounty }, p1Plays);
            OpponentsPrepare(game, p1Plays);
            return game;
        }

        private static GameResult PlayBounty(Game game, PlayerId target) =>
            GameAssert.AcceptedUnshielded(game, new PlayAction(P0, InHand(game, P0, Bounty).InstanceId, target));

        /// <summary>The card of <paramref name="definition"/> in the player's Vault or on their table.</summary>
        private static Card Owned(Game game, PlayerId player, CardDefinition definition, int skip = 0)
        {
            var view = game.ViewFor(player);
            return view.Vaults[player].Concat(view.Tables[player].SelectMany(g => g.Cards)).Concat(view.UnassignedRoguePlanets[player])
                .Where(c => c.Definition == definition).Skip(skip).First();
        }

        private static PayDebt Pay(PlayerId payer, params Card[] cards) =>
            new PayDebt(payer, cards.Select(c => c.InstanceId).ToArray());

        private static IEnumerable<Card> TableCards(Game game, PlayerId player) =>
            game.ViewFor(player).Tables[player].SelectMany(g => g.Cards).Concat(game.ViewFor(player).UnassignedRoguePlanets[player]);

        // --- Bounty ---

        [Test]
        public void Bounty_MakesTheChosenPlayerOweFive_AndWaitsForTheirPayment()
        {
            var game = BountyReady(Money5);
            var bounty = InHand(game, P0, Bounty);

            var events = GameAssert.AcceptedUnshielded(game, new PlayAction(P0, bounty.InstanceId, P1)).Events;

            Assert.AreEqual(4, events.Count);
            Assert.AreSame(bounty, ((ActionPlayed)events[0]).Card);
            Assert.IsInstanceOf<ShieldDecisionRequired>(events[1]);
            Assert.IsInstanceOf<ActionAccepted>(events[2]);
            var required = (PaymentRequired)events[3];
            Assert.AreEqual(P1, required.Payer);
            Assert.AreEqual(P0, required.Creditor);
            Assert.AreEqual(CoreInfo.BountyAmount, required.Amount);

            var decision = (PaymentDecision)game.PendingDecision;
            Assert.AreEqual(P1, decision.Player);
            Assert.AreEqual(P0, decision.Creditor);
            Assert.AreEqual(CoreInfo.BountyAmount, decision.Amount);
            var view = game.ViewFor(P0);
            Assert.AreEqual(1, view.PlaysThisTurn);
            Assert.AreEqual(1, view.DiscardPileSize);
            Assert.AreSame(decision, view.PendingDecision);
        }

        [Test]
        public void Bounty_WithoutATarget_AgainstOneself_OrAgainstAnUnseatedPlayer_IsRejected()
        {
            var game = BountyReady(Money5);
            var bounty = InHand(game, P0, Bounty).InstanceId;

            GameAssert.RejectedWithoutChange(game, new PlayAction(P0, bounty));
            GameAssert.RejectedWithoutChange(game, new PlayAction(P0, bounty, P0));
            GameAssert.RejectedWithoutChange(game, new PlayAction(P0, bounty, new PlayerId(2)));
        }

        [Test]
        public void GalacticGalaOrWarpJump_WithATarget_IsRejected()
        {
            var game = GameWhereP0Holds(GalacticGala, WarpJump);

            GameAssert.RejectedWithoutChange(game, new PlayAction(P0, InHand(game, P0, GalacticGala).InstanceId, P1));
            GameAssert.RejectedWithoutChange(game, new PlayAction(P0, InHand(game, P0, WarpJump).InstanceId, P1));
        }

        // --- paying ---

        [Test]
        public void PayingWithCashFromTheVault_MovesItToTheCreditorsVault_AndEndsTheDecision()
        {
            var game = BountyReady(Money5, Money3);
            PlayBounty(game, P1);
            var money5 = Owned(game, P1, Money5);

            var events = GameAssert.Accepted(game, Pay(P1, money5)).Events;

            var paid = (PaymentMade)events.Single();
            Assert.AreEqual(P1, paid.Payer);
            Assert.AreEqual(P0, paid.Creditor);
            CollectionAssert.AreEqual(new[] { money5 }, paid.Cards);
            Assert.IsNull(game.PendingDecision);
            var view = game.ViewFor(P0);
            CollectionAssert.AreEqual(new[] { money5 }, view.Vaults[P0]);
            CollectionAssert.AreEqual(new[] { Owned(game, P1, Money3) }, view.Vaults[P1]);
            Assert.AreEqual(P0, view.ActivePlayer);
            Assert.AreEqual(1, view.PlaysThisTurn);
        }

        [Test]
        public void AfterThePayment_TheActivePlayerContinuesTheirTurn()
        {
            var game = GameWhere(new[] { Bounty, Money3 }, new[] { Money5 });
            OpponentsPrepare(game, new[] { Money5 });
            PlayBounty(game, P1);
            GameAssert.Accepted(game, Pay(P1, Owned(game, P1, Money5)));

            GameAssert.Accepted(game, new PlayToVault(P0, InHand(game, P0, Money3).InstanceId));
            GameAssert.Accepted(game, new EndTurn(P0));
        }

        [Test]
        public void PayingWithPlanets_MovesThemToTheCreditorsTable_InTheirStarSystem()
        {
            var game = BountyReady(Draco, Lyra);
            PlayBounty(game, P1);
            var draco = Owned(game, P1, Draco);
            var lyra = Owned(game, P1, Lyra);

            GameAssert.Accepted(game, Pay(P1, draco, lyra));

            var view = game.ViewFor(P0);
            CollectionAssert.AreEqual(new[] { draco }, view.Tables[P0].Single(g => g.System == StarSystemId.Draco).Cards);
            CollectionAssert.AreEqual(new[] { lyra }, view.Tables[P0].Single(g => g.System == StarSystemId.Lyra).Cards);
            CollectionAssert.IsEmpty(view.Tables[P1]);
            CollectionAssert.IsEmpty(view.Vaults[P0]);
        }

        [Test]
        public void PayingMixedCashAndPlanets_FromTheVaultAndTheTable_IsAllowed()
        {
            var game = BountyReady(Money3, Phoenix, Money1);
            PlayBounty(game, P1);

            GameAssert.Accepted(game, Pay(P1, Owned(game, P1, Money3), Owned(game, P1, Phoenix)));

            var view = game.ViewFor(P0);
            CollectionAssert.AreEqual(new[] { Money3 }, view.Vaults[P0].Select(c => c.Definition));
            CollectionAssert.AreEqual(new[] { Phoenix }, TableCards(game, P0).Select(c => c.Definition));
            CollectionAssert.AreEqual(new[] { Money1 }, view.Vaults[P1].Select(c => c.Definition));
        }

        [Test]
        public void Overpaying_IsAccepted_AndNoChangeIsGiven()
        {
            var game = BountyReady(Money3, Money3);
            PlayBounty(game, P1);

            GameAssert.Accepted(game, Pay(P1, Owned(game, P1, Money3), Owned(game, P1, Money3, 1)));

            var view = game.ViewFor(P0);
            Assert.AreEqual(6, view.VaultValue(P0));
            Assert.AreEqual(0, view.VaultValue(P1));
            Assert.IsNull(game.PendingDecision);
        }

        [Test]
        public void PayingLessThanTheDebt_WhileMoreIsPayable_IsRejected()
        {
            var game = BountyReady(Money3, Money1, Lyra);
            PlayBounty(game, P1);

            GameAssert.RejectedWithoutChange(game, Pay(P1, Owned(game, P1, Money3)));
            GameAssert.RejectedWithoutChange(game, Pay(P1, Owned(game, P1, Money3), Owned(game, P1, Money1)));
            GameAssert.RejectedWithoutChange(game, Pay(P1));
        }

        [Test]
        public void APayerWhoOwnsLessThanTheDebt_HandsOverEverythingPayable_AndOwesNothingMore()
        {
            // 3 in the Vault plus a Lyra Planet worth 1 is less than 5, so both must go.
            var game = BountyReady(Money3, Lyra);
            PlayBounty(game, P1);
            var money3 = Owned(game, P1, Money3);
            var lyra = Owned(game, P1, Lyra);

            GameAssert.Accepted(game, Pay(P1, money3, lyra));

            Assert.IsNull(game.PendingDecision);
            var view = game.ViewFor(P0);
            Assert.AreEqual(0, view.VaultValue(P1));
            CollectionAssert.IsEmpty(view.Tables[P1]);
            CollectionAssert.AreEqual(new[] { money3 }, view.Vaults[P0]);
            CollectionAssert.AreEqual(new[] { lyra }, TableCards(game, P0));
        }

        [Test]
        public void APayerWithNothingPayable_PaysNothing_AndNoDecisionIsOpened()
        {
            var game = BountyReady();

            var events = PlayBounty(game, P1).Events;

            var paid = (PaymentMade)events.Last();
            Assert.AreEqual(P1, paid.Payer);
            CollectionAssert.IsEmpty(paid.Cards);
            CollectionAssert.IsEmpty(events.OfType<PaymentRequired>());
            Assert.IsNull(game.PendingDecision);
            CollectionAssert.IsEmpty(game.ViewFor(P0).Vaults[P0]);
        }

        [Test]
        public void RoguePlanets_CannotBeUsedToPay_AndDoNotCountAsPayable()
        {
            var game = BountyReady(Rogue, Money1);
            PlayBounty(game, P1);
            var rogue = Owned(game, P1, Rogue);
            var money1 = Owned(game, P1, Money1);

            GameAssert.RejectedWithoutChange(game, Pay(P1, rogue, money1));
            GameAssert.Accepted(game, Pay(P1, money1));

            CollectionAssert.AreEqual(new[] { rogue }, TableCards(game, P1));
        }

        [Test]
        public void APayerHoldingOnlyRoguePlanets_PaysNothing_AndThePaymentSaysSo()
        {
            var game = BountyReady(Rogue);

            var paid = (PaymentMade)PlayBounty(game, P1).Events.Last();

            CollectionAssert.IsEmpty(paid.Cards);
            Assert.IsTrue(paid.HeldOnlyRoguePlanets);
            CollectionAssert.AreEqual(new[] { Owned(game, P1, Rogue) }, TableCards(game, P1));
        }

        [Test]
        public void APayerHoldingNothing_PaysNothing_AndHeldNoRoguePlanets()
        {
            var game = BountyReady();

            var paid = (PaymentMade)PlayBounty(game, P1).Events.Last();

            CollectionAssert.IsEmpty(paid.Cards);
            Assert.IsFalse(paid.HeldOnlyRoguePlanets);
        }

        [Test]
        public void PayingWithCardsTheyDoNotOwnOnTheTableOrInTheVault_OrTheSameCardTwice_IsRejected()
        {
            var game = GameWhere(new[] { Bounty, Money2 }, new[] { Money5, Money3 });
            GameAssert.Accepted(game, new PlayToVault(P0, InHand(game, P0, Money2).InstanceId));
            OpponentsPrepare(game, new[] { Money5 });
            PlayBounty(game, P1);
            var money5 = Owned(game, P1, Money5);

            GameAssert.RejectedWithoutChange(game, Pay(P1, InHand(game, P1, Money3)));
            GameAssert.RejectedWithoutChange(game, Pay(P1, Owned(game, P0, Money2)));
            GameAssert.RejectedWithoutChange(game, Pay(P1, money5, money5));
            GameAssert.RejectedWithoutChange(game, new PayDebt(P1, null));
        }

        [Test]
        public void WhileAPaymentIsPending_OnlyThePayerMayAct()
        {
            var game = GameWhere(new[] { Bounty, Money3 }, new[] { Money5 });
            OpponentsPrepare(game, new[] { Money5 });
            PlayBounty(game, P1);
            var money5 = Owned(game, P1, Money5);

            GameAssert.RejectedWithoutChange(game, new EndTurn(P0));
            GameAssert.RejectedWithoutChange(game, new PlayToVault(P0, InHand(game, P0, Money3).InstanceId));
            GameAssert.RejectedWithoutChange(game, new PayDebt(P0, new[] { money5.InstanceId }));
            GameAssert.RejectedWithoutChange(game, new EndTurn(P1));
            GameAssert.Accepted(game, Pay(P1, money5));
        }

        [Test]
        public void PayDebt_WithNoPaymentPending_IsRejected()
        {
            var game = BountyReady(Money5);
            GameAssert.RejectedWithoutChange(game, Pay(P1, Owned(game, P1, Money5)));
        }

        // --- Galactic Gala ---

        [Test]
        public void GalacticGala_MakesEveryOtherPlayerPayTwo_TargetByTargetInSeatOrder()
        {
            var game = GameWhere(new[] { GalacticGala }, new[] { Money2 }, new[] { Money3 });
            OpponentsPrepare(game, new[] { Money2 }, new[] { Money3 });
            var gala = InHand(game, P0, GalacticGala);

            var events = GameAssert.AcceptedUnshielded(game, new PlayAction(P0, gala.InstanceId)).Events;

            Assert.AreSame(gala, ((ActionPlayed)events[0]).Card);
            var first = (PaymentRequired)events.Last();
            Assert.AreEqual(P1, first.Payer);
            Assert.AreEqual(CoreInfo.GalacticGalaAmount, first.Amount);
            Assert.AreEqual(P1, game.PendingDecision.Player);
            GameAssert.RejectedWithoutChange(game, Pay(P2, Owned(game, P2, Money3)));

            var afterP1 = GameAssert.Accepted(game, Pay(P1, Owned(game, P1, Money2))).Events;

            Assert.IsInstanceOf<PaymentMade>(afterP1[0]);
            Assert.AreEqual(P2, ((ShieldDecisionRequired)afterP1[1]).Player);
            var second = (PaymentRequired)GameAssert.AcceptedDecline(game).Events.Last();
            Assert.AreEqual(P2, second.Payer);
            Assert.AreEqual(P0, second.Creditor);
            Assert.AreEqual(CoreInfo.GalacticGalaAmount, second.Amount);
            var decision = (PaymentDecision)game.PendingDecision;
            Assert.AreEqual(P2, decision.Player);

            GameAssert.Accepted(game, Pay(P2, Owned(game, P2, Money3)));

            Assert.IsNull(game.PendingDecision);
            Assert.AreEqual(5, game.ViewFor(P0).VaultValue(P0));
        }

        [Test]
        public void GalacticGala_SkipsATargetWithNothingPayable()
        {
            var game = GameWhere(new[] { GalacticGala }, new CardDefinition[0], new[] { Money2 });
            OpponentsPrepare(game, new CardDefinition[0], new[] { Money2 });

            var events = GameAssert.AcceptedUnshielded(game, new PlayAction(P0, InHand(game, P0, GalacticGala).InstanceId)).Events;

            var skipped = events.OfType<PaymentMade>().Single();
            Assert.AreEqual(P1, skipped.Payer);
            CollectionAssert.IsEmpty(skipped.Cards);
            Assert.AreEqual(P2, ((ShieldDecisionRequired)events.Last()).Player);
            Assert.AreEqual(P2, ((PaymentRequired)GameAssert.AcceptedDecline(game).Events.Last()).Payer);
            Assert.AreEqual(P2, game.PendingDecision.Player);
        }

        // --- received Dual Planets ---

        [Test]
        public void ReceivedDualPlanets_WaitForTheCreditorToChooseTheirStarSystem()
        {
            var game = BountyReady(CygnusLyra, Money3);
            PlayBounty(game, P1);
            var dual = Owned(game, P1, CygnusLyra);
            var money3 = Owned(game, P1, Money3);

            var events = GameAssert.Accepted(game, Pay(P1, dual, money3)).Events;

            Assert.IsInstanceOf<PaymentMade>(events[0]);
            var required = (PlacementRequired)events[1];
            Assert.AreEqual(P0, required.Player);
            CollectionAssert.AreEqual(new[] { dual }, required.Cards);
            var decision = (PlacementDecision)game.PendingDecision;
            Assert.AreEqual(P0, decision.Player);
            CollectionAssert.AreEqual(new[] { dual }, decision.Cards);
            CollectionAssert.IsEmpty(TableCards(game, P0));
            CollectionAssert.IsEmpty(TableCards(game, P1));
            CollectionAssert.AreEqual(new[] { money3 }, game.ViewFor(P0).Vaults[P0]);

            var placed = GameAssert.Accepted(game, new PlaceReceivedPlanets(P0,
                new Dictionary<int, StarSystemId> { [dual.InstanceId] = StarSystemId.Cygnus })).Events;

            var planetPlaced = (PlanetPlaced)placed.Single();
            Assert.AreSame(dual, planetPlaced.Card);
            Assert.AreEqual(StarSystemId.Cygnus, planetPlaced.System);
            Assert.IsNull(game.PendingDecision);
            Assert.AreEqual(StarSystemId.Cygnus, game.ViewFor(P0).Tables[P0].Single().System);
        }

        [Test]
        public void PlacingReceivedPlanets_Wrongly_IsRejected()
        {
            var game = BountyReady(CygnusLyra, Money5);
            PlayBounty(game, P1);
            var dual = Owned(game, P1, CygnusLyra);
            var money5 = Owned(game, P1, Money5);
            GameAssert.Accepted(game, Pay(P1, dual, money5));

            GameAssert.RejectedWithoutChange(game, new PlaceReceivedPlanets(P0,
                new Dictionary<int, StarSystemId> { [dual.InstanceId] = StarSystemId.Draco }));
            GameAssert.RejectedWithoutChange(game, new PlaceReceivedPlanets(P0, new Dictionary<int, StarSystemId>()));
            GameAssert.RejectedWithoutChange(game, new PlaceReceivedPlanets(P0, new Dictionary<int, StarSystemId>
                { [dual.InstanceId] = StarSystemId.Lyra, [money5.InstanceId] = StarSystemId.Lyra }));
            GameAssert.RejectedWithoutChange(game, new PlaceReceivedPlanets(P0, null));
            GameAssert.RejectedWithoutChange(game, new PlaceReceivedPlanets(P1,
                new Dictionary<int, StarSystemId> { [dual.InstanceId] = StarSystemId.Lyra }));
            GameAssert.RejectedWithoutChange(game, new EndTurn(P0));
        }

        [Test]
        public void GalacticGala_AfterTheCreditorPlacesReceivedDualPlanets_MovesOnToTheNextTarget()
        {
            var game = GameWhere(new[] { GalacticGala }, new[] { CygnusLyra }, new[] { Money2 });
            OpponentsPrepare(game, new[] { CygnusLyra }, new[] { Money2 });
            GameAssert.AcceptedUnshielded(game, new PlayAction(P0, InHand(game, P0, GalacticGala).InstanceId));
            var dual = Owned(game, P1, CygnusLyra);
            GameAssert.Accepted(game, Pay(P1, dual));
            Assert.IsInstanceOf<PlacementDecision>(game.PendingDecision);

            var events = GameAssert.Accepted(game, new PlaceReceivedPlanets(P0,
                new Dictionary<int, StarSystemId> { [dual.InstanceId] = StarSystemId.Lyra })).Events;

            Assert.AreEqual(P2, ((ShieldDecisionRequired)events.Last()).Player);
            Assert.AreEqual(P2, game.PendingDecision.Player);
        }

        // --- winning by receiving a payment ---

        /// <summary>
        /// P0 completes Lyra and Draco and places one Phoenix Planet; P1 places <paramref name="p1Planets"/> (the first
        /// in Phoenix) and owns nothing else; P0 then plays a Bounty against P1.
        /// </summary>
        private static Game GameWhereP1OwesP0TheirLastPhoenixPlanet(params CardDefinition[] p1Planets)
        {
            var game = GameWhere(new[] { Lyra, Lyra, Draco, Draco, Phoenix, Bounty }, p1Planets);
            Play(game, P0, Lyra);
            Play(game, P0, Lyra);
            Play(game, P0, Draco);
            GameAssert.Accepted(game, new EndTurn(P0));
            foreach (var planet in p1Planets) Play(game, P1, planet);
            GameAssert.Accepted(game, new EndTurn(P1));
            Play(game, P0, Draco);
            Play(game, P0, Phoenix);
            PlayBounty(game, P1);
            return game;
        }

        [Test]
        public void CompletingTheThirdSystemByReceivingAPayment_WinsImmediately()
        {
            var game = GameWhereP1OwesP0TheirLastPhoenixPlanet(Phoenix);

            var events = GameAssert.Accepted(game, Pay(P1, Owned(game, P1, Phoenix))).Events;

            CollectionAssert.AreEqual(new[] { P0 }, ((GameEnded)events.Last()).Outcome.Winners);
            CollectionAssert.AreEqual(new[] { P0 }, game.Outcome.Winners);
        }

        [Test]
        public void CompletingTheThirdSystemByPlacingAReceivedDualPlanet_WinsImmediately()
        {
            var game = GameWhereP1OwesP0TheirLastPhoenixPlanet(PhoenixOrion);
            var dual = Owned(game, P1, PhoenixOrion);
            GameAssert.Accepted(game, Pay(P1, dual));
            Assert.IsNull(game.Outcome);

            var events = GameAssert.Accepted(game, new PlaceReceivedPlanets(P0,
                new Dictionary<int, StarSystemId> { [dual.InstanceId] = StarSystemId.Phoenix })).Events;

            CollectionAssert.AreEqual(new[] { P0 }, ((GameEnded)events.Last()).Outcome.Winners);
            CollectionAssert.AreEqual(new[] { P0 }, game.Outcome.Winners);
        }

        [Test]
        public void WinningByAPaymentThatAlsoHandsOverDualPlanets_LeavesNoDecisionOpen()
        {
            // P1's Phoenix and Cygnus/Lyra Planets are worth less than 5, so both must go; the Phoenix one wins.
            var game = GameWhereP1OwesP0TheirLastPhoenixPlanet(Phoenix, CygnusLyra);

            var events = GameAssert.Accepted(game, Pay(P1, Owned(game, P1, Phoenix), Owned(game, P1, CygnusLyra))).Events;

            CollectionAssert.AreEqual(new[] { P0 }, ((GameEnded)events.Last()).Outcome.Winners);
            CollectionAssert.IsEmpty(events.OfType<PlacementRequired>());
            Assert.IsNull(game.PendingDecision);
            Assert.IsNull(game.ViewFor(P0).PendingDecision);
            CollectionAssert.Contains(TableCards(game, P0).Select(c => c.Definition), CygnusLyra);
        }
    }
}
