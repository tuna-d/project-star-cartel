using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    /// <summary>The cues the screen plays for each kind of event, with Reduce Motion and AI speed, through <see cref="Feedback"/>.</summary>
    public class FeedbackTests
    {
        private static int _nextId = 1000;

        private static Card C(CardDefinition definition) => new Card(++_nextId, definition);

        private static FeedbackContext Context(PlayerId? viewer = null, bool reduceMotion = false, AISpeed aiSpeed = AISpeed.Normal,
            params PlayerId[] aiPlayers) =>
            new FeedbackContext(viewer ?? P0, reduceMotion, aiSpeed, aiPlayers);

        private static IReadOnlyList<FeedbackCue> Cues(GameEvent gameEvent, FeedbackContext context = null, PlayerView view = null) =>
            Feedback.Plan(new[] { gameEvent }, view, context ?? Context())[0];

        private static IEnumerable<SoundCue> Sounds(IEnumerable<FeedbackCue> cues) =>
            cues.Where(c => c.IsSound).Select(c => c.Sound.Value);

        private static IEnumerable<FeedbackCue> Motions(IEnumerable<FeedbackCue> cues, MotionCueKind kind) =>
            cues.Where(c => c.IsMotion && c.Motion == kind);

        private static TargetedAction Demand(CardDefinition levy, PlayerId player, PlayerId target) =>
            TargetedAction.Demand(player, target, C(levy), 2);

        [Test]
        public void SystemInvasion_PlansTheOrbitTransferAndTheVictimsDirectedImpact()
        {
            var group = new PlanetGroup(StarSystemId.Lyra, new[] { C(Lyra), C(Lyra) });
            var cues = Cues(new SystemInvaded(P0, P1, group));
            var transfer = cues.SingleOrDefault(c => c.Motion?.ToString() == "SystemInvasion");
            Assert.IsNotNull(transfer, "The whole orbit moves as a single cue.");
            Assert.AreEqual(P0, transfer.Player);
            Assert.AreEqual(StarSystemId.Lyra, transfer.System);
            foreach (var kind in new[] { MotionCueKind.Flash, MotionCueKind.Shake })
            {
                var impact = Motions(cues, kind).Single();
                Assert.AreEqual(CueTarget.Player, impact.Target);
                Assert.AreEqual(P1, impact.Player);
            }
        }

        [Test]
        public void InvasionWithReduceMotion_StillTransfersThePublicGroup_ButHasNoTrailOrImpact()
        {
            var group = new PlanetGroup(StarSystemId.Lyra, new[] { C(Lyra), C(Lyra) });
            var invaded = new SystemInvaded(P0, P1, group);
            var cues = Cues(invaded, Context(reduceMotion: true));
            var transfer = Motions(cues, MotionCueKind.SystemInvasion).Single();
            Assert.AreSame(group, transfer.TransferredGroup);
            Assert.AreEqual(P1, transfer.FromPlayer);
            Assert.IsFalse(transfer.LeavesTrail);
            Assert.IsEmpty(Motions(cues, MotionCueKind.Flash));
            Assert.IsEmpty(Motions(cues, MotionCueKind.Shake));
            Assert.IsEmpty(Motions(cues, MotionCueKind.Burst));
            var fast = Cues(invaded, Context(P1, false, AISpeed.Fast, P0));
            var fastTransfer = Motions(fast, MotionCueKind.SystemInvasion).Single();
            Assert.AreSame(group, fastTransfer.TransferredGroup);
            Assert.AreEqual(P1, fastTransfer.FromPlayer);
            Assert.IsTrue(fastTransfer.LeavesTrail);
            Assert.AreEqual(Feedback.FastAIDurationScale, fastTransfer.DurationScale);
        }

        [Test]
        public void InvadingASystemTheRecipientAlreadyCounts_KeepsItsExistingCounterStarLit()
        {
            var game = GameWhere(new[] { SystemInvasion, Draco, Draco }, new[] { Draco, Draco });
            foreach (var player in new[] { P0, P1 })
            {
                for (var n = 0; n < 2; n++)
                    GameAssert.Accepted(game, new PlacePlanet(player, InHand(game, player, Draco).InstanceId, StarSystemId.Draco));
                GameAssert.Accepted(game, new EndTurn(player));
            }
            var target = game.ViewFor(P0).Tables[P1].Single().Cards[0];
            var events = GameAssert.AcceptedUnshielded(game,
                new PlaySystemInvasion(P0, InHand(game, P0, SystemInvasion).InstanceId, target.InstanceId)).Events;
            var view = game.ViewFor(P0);
            Assert.AreEqual(1, view.CountedCompleteSystems(P0).Count);
            var cues = Feedback.Plan(events, view, Context()).SelectMany(c => c).ToArray();
            Assert.AreEqual(1, Motions(cues, MotionCueKind.SystemInvasion).Single().GroupIndex,
                "The taken Complete System remains a separate second group of Draco.");
            Assert.IsEmpty(Motions(cues, MotionCueKind.StarFlight),
                "A second group of an already-counted Star System adds no new counter star.");
        }

        // Cards moving

        [Test]
        public void Draws_AndTheDeal_PlayTheDrawSound_AndRevealNothingAboutTheirCards()
        {
            var visible = new CardsDrawn(P1, new[] { C(Money5), C(Bounty) });
            var hidden = visible.SeenBy(P0);

            CollectionAssert.AreEqual(new[] { SoundCue.CardDraw }, Sounds(Cues(visible, Context(P1))));
            CollectionAssert.AreEqual(new[] { SoundCue.CardDraw }, Sounds(Cues(hidden)));
            Assert.AreEqual(Cues(visible, Context(P0)).Count, Cues(hidden).Count, "A hidden draw sounds just like the one the drawer sees.");
            CollectionAssert.AreEqual(new[] { SoundCue.CardDraw },
                Sounds(Cues(new CardsDealt(P1, new[] { C(Money1) }).SeenBy(P0))));
        }

        [Test]
        public void APlayToTheVault_PlaysTheCardSound_AndCountsTheVaultUpByItsValue()
        {
            var cues = Cues(new CardPlayedToVault(P1, C(Money3)));

            CollectionAssert.AreEqual(new[] { SoundCue.CardPlay }, Sounds(cues));
            var count = Motions(cues, MotionCueKind.Count).Single();
            Assert.AreEqual(CueTarget.Vault, count.Target);
            Assert.AreEqual(P1, count.Player);
            Assert.AreEqual(3, count.Amount);
        }

        [Test]
        public void PlacingACard_PlaysThePlaceSound()
        {
            CollectionAssert.AreEqual(new[] { SoundCue.CardPlace }, Sounds(Cues(new PlanetPlaced(P0, C(Lyra), StarSystemId.Lyra))));
            CollectionAssert.AreEqual(new[] { SoundCue.CardPlace }, Sounds(Cues(new AddOnPlaced(P0, C(SpaceStation), StarSystemId.Lyra))));
            CollectionAssert.AreEqual(new[] { SoundCue.CardPlace },
                Sounds(Cues(new PlanetMoved(P0, C(PhoenixOrion), StarSystemId.Phoenix, StarSystemId.Orion))));
        }

        [Test]
        public void Discarding_PlaysTheDiscardSound()
        {
            CollectionAssert.AreEqual(new[] { SoundCue.CardDiscard }, Sounds(Cues(new CardsDiscarded(P0, new[] { C(Money1), C(Money2) }))));
        }

        // Actions

        [Test]
        public void EachBigAction_PlaysItsOwnSound()
        {
            Assert.AreEqual(SoundCue.SystemInvasion, Sounds(Cues(new ActionPlayed(P0, C(SystemInvasion)))).Single());
            Assert.AreEqual(SoundCue.SpySatellite, Sounds(Cues(new ActionPlayed(P0, C(SpySatellite)))).Single());
            Assert.AreEqual(SoundCue.PlanetSwap, Sounds(Cues(new ActionPlayed(P0, C(PlanetSwap)))).Single());
            Assert.AreEqual(SoundCue.Bounty, Sounds(Cues(new ActionPlayed(P0, C(Bounty)))).Single());
            Assert.AreEqual(SoundCue.GalacticGala, Sounds(Cues(new ActionPlayed(P0, C(GalacticGala)))).Single());
            Assert.AreEqual(SoundCue.TaxLevy,
                Sounds(Cues(new TaxLevied(P0, C(Regional), new Card[0], StarSystemId.Draco, 2))).Single());
            Assert.AreEqual(SoundCue.TaxLevy,
                Sounds(Cues(new TaxLevied(P0, C(Universal), new[] { C(DoubleTax) }, StarSystemId.Draco, 4))).Single());
        }

        [Test]
        public void AnActionWithoutASoundOfItsOwn_PlaysTheCardSound()
        {
            CollectionAssert.AreEqual(new[] { SoundCue.CardPlay }, Sounds(Cues(new ActionPlayed(P0, C(WarpJump)))));
        }

        [Test]
        public void RaisingShields_PlaysItsSound_AndShowsAShieldOverTheActionsTarget()
        {
            var action = Demand(Regional, P0, P1);

            var cues = Cues(new ShieldsRaised(P1, C(RaiseShields), action));

            CollectionAssert.AreEqual(new[] { SoundCue.RaiseShields }, Sounds(cues));
            var shield = Motions(cues, MotionCueKind.Shield).Single();
            Assert.AreEqual(CueTarget.Table, shield.Target);
            Assert.AreEqual(P1, shield.Player);
        }

        [Test]
        public void AShieldInAShieldChain_IsStillShownWhereTheCancelledActionLands()
        {
            // P0 played the action at P1, P1 shielded it, and P0 shields that shield: the action still lands on P1.
            var action = Demand(Regional, P0, P1);

            var shield = Motions(Cues(new ShieldsRaised(P0, C(RaiseShields), action)), MotionCueKind.Shield).Single();

            Assert.AreEqual(CueTarget.Table, shield.Target);
            Assert.AreEqual(P1, shield.Player, "The shield is over the action's target, not the player who raised it.");
        }

        [Test]
        public void ASystemInvasion_LandingOnTheViewer_ShakesTheScreenAndBursts()
        {
            var cues = Cues(new ActionAccepted(Demand(SystemInvasion, P1, P0), new Card[0]));

            Assert.AreEqual(CueTarget.Screen, Motions(cues, MotionCueKind.Shake).Single().Target);
            Assert.AreEqual(P0, Motions(cues, MotionCueKind.Burst).Single().Player);
        }

        [Test]
        public void ATaxLevy_LandingOnTheViewer_DoesNotShakeOrBurstUntilTheViewerPays()
        {
            foreach (var definition in new[] { Regional, Universal })
            {
                var cues = Cues(new ActionAccepted(Demand(definition, P1, P0), new Card[0]));

                Assert.IsEmpty(Motions(cues, MotionCueKind.Shake), definition.Id);
                Assert.IsEmpty(Motions(cues, MotionCueKind.Burst), definition.Id);
            }
        }

        [Test]
        public void ATaxLevy_AgainstAViewerWithNothingToPayWith_ProducesNoShakeAndNoBurst()
        {
            var events = new GameEvent[]
            {
                new ActionAccepted(Demand(Regional, P1, P0), new Card[0]),
                new PaymentMade(P0, P1, new Card[0]),
            };

            var cues = Feedback.Plan(events, null, Context(P0)).SelectMany(c => c).ToList();

            Assert.IsEmpty(Motions(cues, MotionCueKind.Shake));
            Assert.IsEmpty(Motions(cues, MotionCueKind.Burst));
        }

        [Test]
        public void ATaxLevy_AgainstAViewerHoldingOnlyRoguePlanets_ProducesNoShakeAndNoBurst()
        {
            var events = new GameEvent[]
            {
                new ActionAccepted(Demand(Universal, P1, P0), new Card[0]),
                new PaymentMade(P0, P1, new Card[0], heldOnlyRoguePlanets: true),
            };

            var cues = Feedback.Plan(events, null, Context(P0)).SelectMany(c => c).ToList();

            Assert.IsEmpty(Motions(cues, MotionCueKind.Shake));
            Assert.IsEmpty(Motions(cues, MotionCueKind.Burst));
        }

        private static IReadOnlyList<FeedbackCue> CuesOfPaymentAnswering(GameEvent demand, PaymentMade payment, FeedbackContext context) =>
            Feedback.Plan(new[] { demand, payment }, null, context)[1];

        private static GameEvent TaxLevyBy(PlayerId creditor) => new TaxLevied(creditor, C(Regional), new Card[0], StarSystemId.Draco, 2);

        [Test]
        public void ATaxLevy_ThatTheViewerPaysWithAtLeastOneCard_ShakesAndBurstsAtThePayment()
        {
            foreach (var paid in new[] { C(Money3), C(Lyra) })
            {
                var cues = CuesOfPaymentAnswering(TaxLevyBy(P1), new PaymentMade(P0, P1, new[] { paid }), Context(P0));

                Assert.AreEqual(CueTarget.Screen, Motions(cues, MotionCueKind.Shake).Single().Target);
                var burst = Motions(cues, MotionCueKind.Burst).Single();
                Assert.AreEqual(CueTarget.Table, burst.Target);
                Assert.AreEqual(P0, burst.Player);
            }
        }

        [Test]
        public void ATaxLevyPaid_InALaterBatchThanTheLevy_StillShakesAndBursts()
        {
            var breakdown = new PaymentBreakdown();
            breakdown.Record(new[] { TaxLevyBy(P1) });
            var payment = new PaymentMade(P0, P1, new[] { C(Money3) });
            var later = new GameEvent[] { payment };
            breakdown.Record(later);

            var cues = Feedback.Plan(later, null, Context(P0), breakdown.LedgersOf(later))[0];

            Assert.AreEqual(1, Motions(cues, MotionCueKind.Shake).Count());
            Assert.AreEqual(1, Motions(cues, MotionCueKind.Burst).Count());
        }

        [Test]
        public void ABountyOrGalacticGala_PaidByTheViewer_DoesNotShakeOrBurst()
        {
            foreach (var definition in new[] { Bounty, GalacticGala })
            {
                var cues = CuesOfPaymentAnswering(new ActionPlayed(P1, C(definition)), new PaymentMade(P0, P1, new[] { C(Money3) }), Context(P0));

                Assert.IsEmpty(Motions(cues, MotionCueKind.Shake), definition.Id);
                Assert.IsEmpty(Motions(cues, MotionCueKind.Burst), definition.Id);
                Assert.AreEqual(-3, Motions(cues, MotionCueKind.PopUp).Single().Amount, definition.Id);
            }
        }

        [Test]
        public void AnEmptyPayment_ByTheViewer_NeverShakesOrBursts()
        {
            var cues = CuesOfPaymentAnswering(TaxLevyBy(P1), new PaymentMade(P0, P1, new Card[0]), Context(P0));

            Assert.IsEmpty(Motions(cues, MotionCueKind.Shake));
            Assert.IsEmpty(Motions(cues, MotionCueKind.Burst));
        }

        [Test]
        public void APaymentTheViewerReceivesOrWatches_DoesNotShakeOrBurst()
        {
            Assert.IsEmpty(Motions(CuesOfPaymentAnswering(TaxLevyBy(P0), new PaymentMade(P1, P0, new[] { C(Money3) }), Context(P0)), MotionCueKind.Shake));
            Assert.IsEmpty(Motions(CuesOfPaymentAnswering(TaxLevyBy(P2), new PaymentMade(P1, P2, new[] { C(Money3) }), Context(P0)), MotionCueKind.Burst));
        }

        [Test]
        public void TheVaultPopUp_ShowsOnlyTheCashPartOfAPayment_ForPayerAndCreditor()
        {
            var payment = new PaymentMade(P0, P1, new[] { C(Money3), C(Lyra) });

            var paid = Motions(Cues(payment, Context(P0)), MotionCueKind.PopUp).Single();
            var received = Motions(Cues(payment, Context(P1)), MotionCueKind.PopUp).Single();
            var watched = Motions(Cues(payment, Context(P2)), MotionCueKind.PopUp).Single();

            Assert.AreEqual(-3, paid.Amount);
            Assert.AreEqual(P0, paid.Player);
            Assert.AreEqual(3, received.Amount);
            Assert.AreEqual(P1, received.Player);
            Assert.AreEqual(3, watched.Amount);
            Assert.AreEqual(P1, watched.Player);
        }

        [Test]
        public void APaymentMadeOnlyOfPlanets_ShowsNoVaultPopUp()
        {
            foreach (var viewer in new[] { P0, P1, P2 })
                Assert.IsEmpty(Motions(Cues(new PaymentMade(P0, P1, new[] { C(Lyra) }), Context(viewer)), MotionCueKind.PopUp));
        }

        [Test]
        public void AnActionLandingOnSomeoneElse_OrAnotherKindOfAction_DoesNotShake()
        {
            Assert.IsEmpty(Cues(new ActionAccepted(Demand(Regional, P0, P1), new Card[0])));
            Assert.IsEmpty(Cues(new ActionAccepted(Demand(Bounty, P1, P0), new Card[0])));
        }

        // Crystals

        [Test]
        public void PayingCrystals_PlaysThePaidSound_CountsBothVaults_AndPopsUpTheAmount()
        {
            var payment = new PaymentMade(P0, P1, new[] { C(Money3), C(Money2) });

            var cues = Cues(payment, Context(P0));

            CollectionAssert.AreEqual(new[] { SoundCue.CrystalsPaid }, Sounds(cues));
            var counts = Motions(cues, MotionCueKind.Count).ToDictionary(c => c.Player.Value, c => c.Amount);
            Assert.AreEqual(-5, counts[P0]);
            Assert.AreEqual(5, counts[P1]);
            var popUp = Motions(cues, MotionCueKind.PopUp).Single();
            Assert.AreEqual(-5, popUp.Amount, "The viewer paid, so the pop-up shows the amount as paid.");
            Assert.AreEqual(P0, popUp.Player, "The pop-up appears over the viewer's own Vault when they took part.");
        }

        [Test]
        public void ReceivingCrystals_PlaysTheReceivedSound()
        {
            var payment = new PaymentMade(P1, P0, new[] { C(Money3) });

            var cues = Cues(payment, Context(P0));

            CollectionAssert.AreEqual(new[] { SoundCue.CrystalsReceived }, Sounds(cues));
            var popUp = Motions(cues, MotionCueKind.PopUp).Single();
            Assert.AreEqual(P0, popUp.Player);
            Assert.AreEqual(3, popUp.Amount, "The viewer received, so the pop-up shows the amount as received.");
        }

        [Test]
        public void ACreditorsPopUp_WhenTheViewerTookNoPart_ShowsTheAmountReceivedOverTheirVault()
        {
            var payment = new PaymentMade(P1, P2, new[] { C(Money3) });

            var other = Motions(Cues(payment, Context(P0)), MotionCueKind.PopUp).Single();

            Assert.AreEqual(P2, other.Player);
            Assert.AreEqual(3, other.Amount);
        }

        [Test]
        public void APaymentOfNothing_PlaysNothing()
        {
            Assert.IsEmpty(Cues(new PaymentMade(P1, P0, new Card[0])));
        }

        // Complete Systems

        [Test]
        public void PlacingTheLastPlanetOfAStarSystem_PlaysTheCompleteSystemSound_WithAFlashAndAGlow()
        {
            var game = GameWhereP0Holds(Lyra, Lyra);
            var first = InHand(game, P0, Lyra);
            var events = new List<GameEvent>(GameAssert.Accepted(game, new PlacePlanet(P0, first.InstanceId, StarSystemId.Lyra)).Events);
            var afterFirst = Feedback.Plan(events, game.ViewFor(P0), Context());
            Assert.IsFalse(afterFirst.SelectMany(c => c).Any(c => c.Sound == SoundCue.CompleteSystem), "One Planet of two does not complete Lyra.");

            var second = InHand(game, P0, Lyra);
            events = new List<GameEvent>(GameAssert.Accepted(game, new PlacePlanet(P0, second.InstanceId, StarSystemId.Lyra)).Events);
            var plan = Feedback.Plan(events, game.ViewFor(P0), Context());

            var cues = plan.SelectMany(c => c).ToList();
            CollectionAssert.AreEqual(new[] { SoundCue.CardPlace, SoundCue.CompleteSystem }, Sounds(cues));
            var glow = Motions(cues, MotionCueKind.Glow).Single();
            Assert.AreEqual(CueTarget.PlanetGroup, glow.Target);
            Assert.AreEqual(P0, glow.Player);
            Assert.AreEqual(StarSystemId.Lyra, glow.System);
            Assert.AreEqual(1, Motions(cues, MotionCueKind.Flash).Count());
        }

        private static List<FeedbackCue> CompletionCues(GameCoreHolder holder, FeedbackContext context)
        {
            var events = holder.Complete();
            return Feedback.Plan(events, holder.Game.ViewFor(P0), context).SelectMany(c => c).ToList();
        }

        /// <summary>P0 holds two Lyra Planets and places them one after the other; <see cref="Complete"/> returns the events of the second.</summary>
        private sealed class GameCoreHolder
        {
            public Game Game = GameWhereP0Holds(Lyra, Lyra);

            public List<GameEvent> Complete()
            {
                GameAssert.Accepted(Game, new PlacePlanet(P0, InHand(Game, P0, Lyra).InstanceId, StarSystemId.Lyra));
                return new List<GameEvent>(GameAssert.Accepted(Game, new PlacePlanet(P0, InHand(Game, P0, Lyra).InstanceId, StarSystemId.Lyra)).Events);
            }
        }

        [Test]
        public void ACompletion_IgnitesThePlanetGroupOfItsOwner_WithRingsAndABurst_AndSendsAStarToTheirCounter()
        {
            var cues = CompletionCues(new GameCoreHolder(), Context());

            foreach (var kind in new[] { MotionCueKind.Glow, MotionCueKind.Rings, MotionCueKind.Burst })
            {
                var cue = Motions(cues, kind).Single();
                Assert.AreEqual(CueTarget.PlanetGroup, cue.Target, kind.ToString());
                Assert.AreEqual(P0, cue.Player, kind.ToString());
                Assert.AreEqual(StarSystemId.Lyra, cue.System, kind.ToString());
                Assert.AreEqual(0, cue.GroupIndex, kind.ToString());
            }
            var star = Motions(cues, MotionCueKind.StarFlight).Single();
            Assert.AreEqual(CueTarget.PlanetGroup, star.Target);
            Assert.AreEqual(P0, star.Player);
            Assert.AreEqual(StarSystemId.Lyra, star.System);
        }

        [Test]
        public void ACompletion_UpdatesTheTaxPill_FromTheTaxBeforeToTheTaxAfter()
        {
            var holder = new GameCoreHolder();
            var cues = CompletionCues(holder, Context());

            var update = Motions(cues, MotionCueKind.TaxUpdate).Single();
            Assert.AreEqual(CueTarget.PlanetGroup, update.Target);
            Assert.AreEqual(P0, update.Player);
            Assert.AreEqual(StarSystemId.Lyra, update.System);
            var table = StarSystems.Get(StarSystemId.Lyra).TaxTable;
            Assert.AreEqual(table[0], update.TaxBefore, "With one of two Planets the pill read the first step of the ladder.");
            Assert.AreEqual(table[1], update.TaxAfter);
            Assert.AreEqual(holder.Game.ViewFor(P0).Tax(P0, StarSystemId.Lyra), update.TaxAfter);
        }

        [Test]
        public void ATaxUpdate_DoesNotAssumeOnePlanetArrived_WhenBothPlanetsOfTheGroupArriveInOneEventBatch()
        {
            var game = GameWhereP0Holds(Lyra, Lyra);
            var events = new List<GameEvent>();
            foreach (var _ in new[] { 0, 1 })
                events.AddRange(GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, Lyra).InstanceId, StarSystemId.Lyra)).Events);

            var cues = Feedback.Plan(events, game.ViewFor(P0), Context()).SelectMany(c => c).ToList();

            var update = Motions(cues, MotionCueKind.TaxUpdate).Single();
            Assert.AreEqual(0, update.TaxBefore, "Before the batch P0 held no Lyra Planet, so the pill showed nothing.");
            Assert.AreEqual(StarSystems.Get(StarSystemId.Lyra).TaxTable[1], update.TaxAfter);
        }

        [Test]
        public void ACompletion_WithReduceMotion_LeavesOutTheRingsAndTheBurst_ButTheStarStillFlies()
        {
            var cues = CompletionCues(new GameCoreHolder(), Context(reduceMotion: true));

            Assert.IsEmpty(Motions(cues, MotionCueKind.Rings));
            Assert.IsEmpty(Motions(cues, MotionCueKind.Burst));
            Assert.AreEqual(1, Motions(cues, MotionCueKind.StarFlight).Count());
            Assert.AreEqual(1, Motions(cues, MotionCueKind.TaxUpdate).Count());
        }

        [Test]
        public void ACompletionByAnAIPlayer_AtFastSpeed_IsShortenedLikeOtherCues()
        {
            var holder = new GameCoreHolder();
            var cues = CompletionCues(holder, Context(P1, false, AISpeed.Fast, P0));

            Assert.That(Motions(cues, MotionCueKind.StarFlight).All(c => c.DurationScale == Feedback.FastAIDurationScale));
            Assert.That(Motions(cues, MotionCueKind.Rings).All(c => c.DurationScale == Feedback.FastAIDurationScale));
        }

        [Test]
        public void ACompletionOfASecondPlanetGroupOfTheSameStarSystem_IsAimedAtThatGroup()
        {
            var game = GameWhereP0Holds(Lyra, Lyra, Lyra, Lyra);
            foreach (var _ in new[] { 0, 1, 2 })
                GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, Lyra).InstanceId, StarSystemId.Lyra));
            GameAssert.Accepted(game, new EndTurn(P0));
            GameAssert.Accepted(game, new EndTurn(P1));
            var events = GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, Lyra).InstanceId, StarSystemId.Lyra)).Events;

            var cues = Feedback.Plan(events, game.ViewFor(P0), Context()).SelectMany(c => c).ToList();

            var rings = Motions(cues, MotionCueKind.Rings).Single();
            Assert.AreEqual(StarSystemId.Lyra, rings.System);
            Assert.AreEqual(1, rings.GroupIndex, "The second Planet Group of Lyra is the second Drop Zone of Lyra.");
        }

        [Test]
        public void PlacingAPlanetOfAStarSystemAlreadyComplete_PlaysNoCompleteSystemSound()
        {
            var game = GameWhereP0Holds(Lyra, Lyra, Lyra);
            foreach (var _ in new[] { 0, 1 })
                GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, Lyra).InstanceId, StarSystemId.Lyra));

            var events = GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, Lyra).InstanceId, StarSystemId.Lyra)).Events;
            var plan = Feedback.Plan(events, game.ViewFor(P0), Context());

            Assert.IsFalse(plan.SelectMany(c => c).Any(c => c.Sound == SoundCue.CompleteSystem));
        }

        // The start of a turn

        [Test]
        public void TheViewersTurnStarting_PlaysTheTurnSound_AndAnnouncesItWithABanner()
        {
            var cues = Cues(new TurnStarted(P0));

            CollectionAssert.AreEqual(new[] { SoundCue.TurnStart }, Sounds(cues));
            Assert.AreEqual(P0, Motions(cues, MotionCueKind.TurnBanner).Single().Player);
        }

        [Test]
        public void AnotherPlayersTurnStarting_PlaysTheTurnSoundSofter_WithoutABanner()
        {
            var cues = Cues(new TurnStarted(P1));

            var sound = cues.Single(c => c.IsSound);
            Assert.AreEqual(SoundCue.TurnStart, sound.Sound);
            Assert.Less(sound.Strength, Cues(new TurnStarted(P0)).Single(c => c.IsSound).Strength);
            Assert.IsEmpty(Motions(cues, MotionCueKind.TurnBanner));
        }

        // Buttons

        [Test]
        public void Buttons_HaveASoundForHoveringAndPressing()
        {
            Assert.AreEqual(SoundCue.ButtonHover, Feedback.ForButton(ButtonInteraction.Hover).Sound);
            Assert.AreEqual(SoundCue.ButtonPress, Feedback.ForButton(ButtonInteraction.Press).Sound);
        }

        // Reduce Motion

        [Test]
        public void ReduceMotion_LeavesOutShakesFlashesAndBursts_ButKeepsSoundsAndTheRest()
        {
            var game = GameWhereP0Holds(Lyra, Lyra);
            GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, Lyra).InstanceId, StarSystemId.Lyra));
            var completing = GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, Lyra).InstanceId, StarSystemId.Lyra)).Events;
            var events = new List<GameEvent>(completing)
            {
                new ActionAccepted(Demand(SystemInvasion, P1, P0), new Card[0]),
                TaxLevyBy(P1),
                new PaymentMade(P0, P1, new[] { C(Money3) }),
                new TurnStarted(P0),
            };

            var still = Feedback.Plan(events, game.ViewFor(P0), Context()).SelectMany(c => c).ToList();
            var reduced = Feedback.Plan(events, game.ViewFor(P0), Context(reduceMotion: true)).SelectMany(c => c).ToList();

            foreach (var kind in new[] { MotionCueKind.Shake, MotionCueKind.Flash, MotionCueKind.Burst })
            {
                Assert.IsNotEmpty(Motions(still, kind), kind + " plays without Reduce Motion.");
                Assert.IsEmpty(Motions(reduced, kind), kind + " is left out with Reduce Motion.");
            }
            CollectionAssert.AreEqual(Sounds(still), Sounds(reduced));
            foreach (var kind in new[] { MotionCueKind.Glow, MotionCueKind.Count, MotionCueKind.PopUp, MotionCueKind.TurnBanner })
                Assert.AreEqual(Motions(still, kind).Count(), Motions(reduced, kind).Count(), kind + " stays.");
        }

        [Test]
        public void TheHandSways_UnlessReduceMotionIsOn()
        {
            Assert.IsTrue(Feedback.HandSways(Context()));
            Assert.IsFalse(Feedback.HandSways(Context(reduceMotion: true)));
        }

        // The winner screen

        private static WinnerScreen WinnerScreenOfASingleWin() =>
            HotSeatSession.Start(GameWhereP0HasWon(), new[] { "Ada", "Grace" }).Screen.WinnerScreen;

        private static WinnerScreen WinnerScreenOfATie()
        {
            var game = GameOfTwelveCards(
                new[] { Lyra, Lyra, Money5, Money1, Money1, Money1, Money1 },
                new[] { Draco, Draco, Money5, Money3, Money1 });
            PlayEveryCardOut(game);
            return HotSeatSession.Start(game, new[] { "Ada", "Grace" }).Screen.WinnerScreen;
        }

        [Test]
        public void TheWinnerScreen_HasAConfettiShower_AndSparksAndAGlowOnEveryCompleteSystem_ButNoSoundOfItsOwn()
        {
            var winner = WinnerScreenOfASingleWin();

            var cues = Feedback.ForWinnerScreen(winner, Context());

            Assert.IsEmpty(Sounds(cues), "the VictoryJingle music is the winner screen's one victory moment");
            Assert.AreEqual(CueTarget.Screen, Motions(cues, MotionCueKind.Confetti).Single().Target);
            foreach (var kind in new[] { MotionCueKind.Burst, MotionCueKind.Glow })
            {
                var aimed = Motions(cues, kind).ToList();
                Assert.That(aimed.All(c => c.Target == CueTarget.Table && c.Player == P0));
                CollectionAssert.AreEquivalent(winner.CompleteSystems[P0].Select(g => g.System), aimed.Select(c => c.System.Value));
            }
        }

        [Test]
        public void AfterATie_EveryWinnersCompleteSystemsGetTheSparksAndTheGlow()
        {
            var winner = WinnerScreenOfATie();

            var cues = Feedback.ForWinnerScreen(winner, Context());

            Assert.AreEqual(1, Motions(cues, MotionCueKind.Confetti).Count());
            foreach (var kind in new[] { MotionCueKind.Burst, MotionCueKind.Glow })
            {
                var aimed = Motions(cues, kind).Select(c => (c.Player.Value, c.System.Value)).ToList();
                CollectionAssert.AreEquivalent(new[] { (P0, StarSystemId.Lyra), (P1, StarSystemId.Draco) }, aimed);
            }
        }

        [Test]
        public void TheWinnerScreen_WithReduceMotion_KeepsTheGlow_ButLeavesOutConfettiAndSparks()
        {
            foreach (var winner in new[] { WinnerScreenOfASingleWin(), WinnerScreenOfATie() })
            {
                var cues = Feedback.ForWinnerScreen(winner, Context(reduceMotion: true));

                Assert.IsEmpty(Sounds(cues), "the VictoryJingle music is the winner screen's one victory moment");
                Assert.IsEmpty(Motions(cues, MotionCueKind.Confetti));
                Assert.IsEmpty(Motions(cues, MotionCueKind.Burst));
                Assert.IsNotEmpty(Motions(cues, MotionCueKind.Glow));
            }
        }

        [Test]
        public void TheWinnerScreenCues_DoNotDependOnWhoIsAtTheScreen()
        {
            var winner = WinnerScreenOfASingleWin();

            var asWinner = Feedback.ForWinnerScreen(winner, Context(P0)).Select(c => c.ToString());
            var asOpponent = Feedback.ForWinnerScreen(winner, Context(P1)).Select(c => c.ToString());

            CollectionAssert.AreEqual(asWinner, asOpponent);
        }

        // AI speed

        [Test]
        public void WithFastAISpeed_TheCuesOfAnAIPlayersMoveAreShortened_ButNotAHumanPlayersOrOtherSpeeds()
        {
            var aiMove = new TurnStarted(P1);
            var humanMove = new TurnStarted(P0);

            var fast = Context(P0, false, AISpeed.Fast, P1);
            Assert.That(Cues(aiMove, fast).All(c => c.DurationScale < 1f));
            Assert.That(Cues(humanMove, fast).All(c => c.DurationScale == 1f));
            Assert.That(Cues(aiMove, Context(P0, false, AISpeed.Normal, P1)).All(c => c.DurationScale == 1f));
            Assert.That(Cues(aiMove, Context(P0, false, AISpeed.Slow, P1)).All(c => c.DurationScale == 1f));
        }

        // Through the session

        [Test]
        public void AVaultPlayInTheSession_GivesCuesForTheEventsTheScreenPlays()
        {
            var session = HotSeatSession.Start(GameWhereP0Holds(Money3, Lyra), openHands: true);
            session.SelectCard(session.Screen.View.Hand.First(c => c.Definition == Money3).InstanceId);
            session.ChoosePlay(0);

            var screen = session.Screen;
            var plan = Feedback.Plan(screen.EventsToPlay, screen.View, Context());

            Assert.AreEqual(screen.EventsToPlay.Count, plan.Count, "One list of cues per event, in order.");
            CollectionAssert.Contains(Sounds(plan.SelectMany(c => c)), SoundCue.CardPlay);
        }
    }
}
