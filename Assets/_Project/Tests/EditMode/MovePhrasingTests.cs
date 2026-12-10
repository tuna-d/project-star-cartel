using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    /// <summary>
    /// How a move is phrased for the viewer, in the three forms the screen needs: the Last Move Tag of a Comm Pod, the Turn
    /// Recap line and the Action Summary's before → after line. The module reads only the events the viewer may see (Event
    /// filtering), so a Warp Jump's drawn cards never appear in any form.
    /// </summary>
    public class MovePhrasingTests
    {
        // Tuna (P0) is the viewer; Vex, Nyra and Korr are the opponents.
        private static readonly string[] Names = { "Tuna", "Vex", "Nyra", "Korr" };
        private static readonly PlayerId P3 = new PlayerId(3);
        private static readonly CardDefinition Cygnus = new CardDefinition("planet.cygnus", CardKind.Planet, 1, new[] { StarSystemId.Cygnus });
        private static int _nextId;

        private static Card C(CardDefinition definition) => new Card(++_nextId, definition);

        /// <summary>Plain "3 Cr" amounts as the game shows them, with the Cut Gem sprite.</summary>
        private static string Tmp(string text) => Crystals.ToTmp(text);

        private static MovePhrasing Viewer(PlayerId? viewer = null) => new MovePhrasing(viewer ?? P0, Names);

        private static PhrasedMove Single(params GameEvent[] events) => Viewer().MovesOf(events).Single();

        private static string TagOf(params GameEvent[] events) => Single(events).Tag;

        private static string LineOf(params GameEvent[] events) => Single(events).RecapLine;

        // --- events of one move, in the order GameCore emits them ---

        private static GameEvent[] BountyOn(PlayerId player, PlayerId target, params GameEvent[] after)
        {
            var card = C(Bounty);
            var action = TargetedAction.Demand(player, target, card, 5);
            return new GameEvent[] { new ActionPlayed(player, card), new ShieldDecisionRequired(target, action) }.Concat(after).ToArray();
        }


        private static GameEvent[] PaidBy(PlayerId payer, PlayerId creditor, params Card[] cards) => new GameEvent[]
        {
            new PaymentRequired(payer, creditor, 5),
            new PaymentMade(payer, creditor, cards),
        };

        private static GameEvent[] Spy(PlayerId player, PlayerId victim, Card planet, StarSystemId system)
        {
            var card = C(SpySatellite);
            var action = TargetedAction.AgainstPlanet(player, victim, card, planet);
            return new GameEvent[]
            {
                new ActionPlayed(player, card), new ShieldDecisionRequired(victim, action),
                new ActionAccepted(action, new Card[0]), new PlanetStolen(player, victim, planet, system),
            };
        }

        // --- Last Move Tag ---

        [Test]
        public void ABountyAgainstTheViewer_IsTaggedWithYou()
        {
            Assert.AreEqual(Tmp("CHARGED YOU 5 Cr"), TagOf(BountyOn(P1, P0)));
        }

        [Test]
        public void ASpySatelliteAgainstAnotherPlayer_IsTaggedWithTheirName()
        {
            Assert.AreEqual("STOLE KORR'S LYRA", TagOf(Spy(P2, P3, C(Lyra), StarSystemId.Lyra)));
        }

        [Test]
        public void ABlockedSwap_StillNamesItsTarget_WhenTheCancellationPlays()
        {
            var swap = C(PlanetSwap);
            var swapAction = TargetedAction.AgainstPlanet(P1, P0, swap, C(Lyra), C(Orion));
            var events = new GameEvent[]
            {
                new ActionPlayed(P1, swap), new ShieldDecisionRequired(P0, swapAction),
                new ActionCancelled(swapAction, new[] { C(RaiseShields) }),
            };

            CollectionAssert.IsEmpty(Viewer().LastMoveTags(events, 2));
            Assert.AreEqual("PLAYED PLANET SWAP ON YOU", Viewer().LastMoveTags(events)[P1]);
        }

        [Test]
        public void ASystemInvasion_IsTaggedWithItsTargetAndSystem()
        {
            var invasion = C(SystemInvasion);
            var invasionAction = TargetedAction.AgainstPlanet(P2, P1, invasion, C(Phoenix));

            Assert.AreEqual("TOOK VEX'S PHOENIX SYSTEM",
                TagOf(new ActionPlayed(P2, invasion), new ShieldDecisionRequired(P1, invasionAction),
                    new SystemInvaded(P2, P1, Group(StarSystemId.Phoenix, Phoenix, 4))));
        }

        [Test]
        public void AnUnresolvedSwap_DoesNotShowATag()
        {
            var swap = C(PlanetSwap);
            var events = new GameEvent[]
            {
                new ActionPlayed(P1, swap),
                new ShieldDecisionRequired(P0, TargetedAction.AgainstPlanet(P1, P0, swap, C(Lyra), C(Orion))),
            };

            CollectionAssert.IsEmpty(Viewer().LastMoveTags(events, 1));
        }

        [Test]
        public void AMoveThatHasNotPlayedYet_ShowsNoTag_AndTheTagBeforeItStays()
        {
            var vault = new CardPlayedToVault(P1, C(Money3));
            var swap = C(PlanetSwap);
            var events = new GameEvent[]
            {
                vault,
                new ActionPlayed(P1, swap),
                new ShieldDecisionRequired(P0, TargetedAction.AgainstPlanet(P1, P0, swap, C(Lyra), C(Orion))),
            };

            Assert.AreEqual(Tmp("BANKED 3 Cr"), Viewer().LastMoveTags(events, 1)[P1]);
            Assert.AreEqual(Tmp("BANKED 3 Cr"), Viewer().LastMoveTags(events, 2)[P1]);
        }

        /// <summary>The events GameCore emits when P1 (Vex) plays <paramref name="action"/> against P0's Andromeda and P0 lets it through, in two steps: the play, then the answer.</summary>
        private static (GameEvent[] Played, GameEvent[] LetThrough) ARealActionLetThrough(CardDefinition action)
        {
            var game = GameWhere(new[] { Andromeda, Andromeda }, new[] { action, Draco });
            var first = InHand(game, P0, Andromeda).InstanceId;
            GameAssert.Accepted(game, new PlacePlanet(P0, first, StarSystemId.Andromeda));
            GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, Andromeda).InstanceId, StarSystemId.Andromeda));
            GameAssert.Accepted(game, new EndTurn(P0));
            var given = InHand(game, P1, Draco).InstanceId;
            GameAssert.Accepted(game, new PlacePlanet(P1, given, StarSystemId.Draco));
            var actionId = InHand(game, P1, action).InstanceId;
            var play = action == SpySatellite ? new PlaySpySatellite(P1, actionId, first) : (Command)new PlayPlanetSwap(P1, actionId, given, first);
            var played = game.Execute(play).Events.ToArray();
            var letThrough = game.Execute(new DeclineShields(P0)).Events.ToArray();
            return (played, letThrough);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void ATagKeepsItsTarget_WhenTheAnswerIsPlayedAfterTheAction(bool spy)
        {
            var (played, letThrough) = ARealActionLetThrough(spy ? SpySatellite : PlanetSwap);
            var expected = spy ? "STOLE YOUR ANDROMEDA" : "SWAPPED FOR YOUR ANDROMEDA";

            var afterPlay = Viewer().LastMoveTags(played);
            var beforeResult = Viewer().LastMoveTags(played.Concat(letThrough), played.Length);
            var afterAnswer = Viewer().LastMoveTags(played.Concat(letThrough))[P1];

            CollectionAssert.IsEmpty(afterPlay);
            CollectionAssert.IsEmpty(beforeResult);
            Assert.AreEqual(expected, afterAnswer, "The events: " + string.Join(", ", played.Concat(letThrough).Select(e => e.GetType().Name)));
        }

        [Test]
        public void APlanetPlacedInAStarSystem_IsTaggedWithTheStarSystem()
        {
            Assert.AreEqual("PLACED ORION", TagOf(new PlanetPlaced(P2, C(Orion), StarSystemId.Orion)));
        }

        [Test]
        public void ADualPlanetPlaced_IsTaggedWithTheStarSystemItWasPlacedIn()
        {
            Assert.AreEqual("PLACED LYRA", TagOf(new PlanetPlaced(P2, C(CygnusLyra), StarSystemId.Lyra)));
        }

        [Test]
        public void AnUnassignedRoguePlanet_IsTaggedAsARoguePlanet()
        {
            Assert.AreEqual("PLACED A ROGUE PLANET", TagOf(new PlanetPlaced(P2, C(Rogue), null)));
        }

        [Test]
        public void APlanetMoved_IsTaggedWithWhereItWent()
        {
            Assert.AreEqual("MOVED A PLANET TO LYRA", TagOf(new PlanetMoved(P2, C(CygnusLyra), StarSystemId.Cygnus, StarSystemId.Lyra)));
            Assert.AreEqual("UNASSIGNED A ROGUE PLANET", TagOf(new PlanetMoved(P2, C(Rogue), StarSystemId.Cygnus, null)));
        }

        [Test]
        public void ACardPutInTheVault_IsTaggedWithItsCashValue()
        {
            Assert.AreEqual(Tmp("BANKED 3 Cr"), TagOf(new CardPlayedToVault(P1, C(Money3))));
            Assert.AreEqual(Tmp("BANKED 3 Cr"), TagOf(new CardPlayedToVault(P1, C(Bounty))), "An action card banked is worth its Cash Value.");
        }

        [Test]
        public void AnAddOn_IsTaggedWithItsNameAndTheStarSystem()
        {
            Assert.AreEqual("PLACED SPACE STATION ON DRACO", TagOf(new AddOnPlaced(P1, C(SpaceStation), StarSystemId.Draco)));
        }

        [Test]
        public void AWarpJump_IsTaggedWithTheNumberOfCardsDrawn()
        {
            var jump = C(WarpJump);
            Assert.AreEqual("DREW 2 CARDS", TagOf(new ActionPlayed(P1, jump), new CardsDrawn(P1, new[] { C(Money1), C(Draco) })));
        }

        [Test]
        public void ARegionalTaxLevy_IsTaggedWithTheStarSystemItTaxes()
        {
            Assert.AreEqual("CHARGED DRACO TAX",
                TagOf(new TaxLevied(P1, C(Regional), new Card[0], StarSystemId.Draco, 3)));
        }

        [Test]
        public void AUniversalTaxLevy_IsTaggedWithItsOneTarget()
        {
            var levy = C(Universal);
            var action = TargetedAction.Demand(P1, P3, levy, 3, new Card[0]);
            Assert.AreEqual(Tmp("CHARGED KORR 3 Cr IN DRACO TAX"),
                TagOf(new TaxLevied(P1, levy, new Card[0], StarSystemId.Draco, 3), new ShieldDecisionRequired(P3, action)));
        }

        [Test]
        public void AGalacticGala_SaysHowMuchEveryoneWasCharged()
        {
            var gala = C(GalacticGala);
            var action = TargetedAction.Demand(P1, P0, gala, 2);
            Assert.AreEqual(Tmp("CHARGED EVERYONE 2 Cr"), TagOf(new ActionPlayed(P1, gala), new ShieldDecisionRequired(P0, action)));
        }

        [Test]
        public void WithoutAViewer_ThePlayerAimedAtIsNamed_NotCalledYou()
        {
            var spectator = new MovePhrasing(null, Names);
            var move = spectator.MovesOf(BountyOn(P1, P0)).Single();

            Assert.AreEqual(Tmp("CHARGED TUNA 5 Cr"), move.Tag);
            Assert.AreEqual(Tmp("Vex · Bounty → Tuna · charged 5 Cr"), move.RecapLine);
        }

        [Test]
        public void SeveralMovesOfOnePlayer_TheLatestWinsTheTag_ThroughTurnChanges()
        {
            var phrasing = Viewer();
            var first = new CardPlayedToVault(P1, C(Money3));
            var second = new PlanetPlaced(P1, C(Orion), StarSystemId.Orion);
            var other = new PlanetPlaced(P2, C(Lyra), StarSystemId.Lyra);

            var tags = phrasing.LastMoveTags(new GameEvent[] { first, other, second });
            Assert.AreEqual("PLACED ORION", tags[P1]);
            Assert.AreEqual("PLACED LYRA", tags[P2]);

            tags = phrasing.LastMoveTags(new GameEvent[] { first, other, second, new TurnEnded(P1), new TurnStarted(P2) });
            Assert.IsTrue(tags.ContainsKey(P1), "A player keeps their tag through the turns of the others.");
            Assert.AreEqual("PLACED LYRA", tags[P2]);
        }

        [Test]
        public void AMoveAtTheStartOfTheGame_HasNoTagBeforeTheTurnStarts_AndTheViewersOwnMovesAreTaggedToo()
        {
            var tags = Viewer().LastMoveTags(new GameEvent[] { new TurnStarted(P1), new CardPlayedToVault(P0, C(Money2)) });

            Assert.AreEqual(Tmp("BANKED 2 Cr"), tags[P0]);
            Assert.IsFalse(tags.ContainsKey(P1), "Vex's turn started and Vex has not played yet.");
        }

        [Test]
        public void EventsThatAreNotAMove_HaveNoTag()
        {
            CollectionAssert.IsEmpty(Viewer().LastMoveTags(new GameEvent[]
            {
                new TurnStarted(P1), new CardsDrawn(P1, new[] { C(Money1), C(Money2) }), new DiscardRequired(P1, 1),
                new CardsDiscarded(P1, new[] { C(Money1) }), new TurnEnded(P1),
            }));
        }

        // --- Turn Recap line ---

        [Test]
        public void ABountyPaidByTheViewer_ReadsPlayerCardTargetResult()
        {
            var events = BountyOn(P1, P0, PaidBy(P0, P1, C(Money3)));

            Assert.AreEqual(Tmp("Vex · Bounty → you · you paid 3 Cr"), LineOf(events));
        }

        [Test]
        public void ABountyAgainstAnotherPlayer_NamesWhoPaid()
        {
            var events = BountyOn(P2, P3, PaidBy(P3, P2, C(Money3), C(Money2)));

            Assert.AreEqual(Tmp("Nyra · Bounty → Korr · Korr paid 3 Cr and 2 Cr"), LineOf(events));
        }

        [Test]
        public void ABountyPaidInPlanets_NamesTheStarSystemsGiven()
        {
            var events = BountyOn(P1, P0, PaidBy(P0, P1, C(Money3), C(Lyra), C(CygnusLyra)));

            Assert.AreEqual(Tmp("Vex · Bounty → you · you paid 3 Cr and gave Lyra and Cygnus / Lyra"), LineOf(events));
        }

        [Test]
        public void ABountyPaidWithNothing_SaysThePayerHadNothing()
        {
            var events = BountyOn(P1, P0, new PaymentRequired(P0, P1, 5), new PaymentMade(P0, P1, new Card[0]));

            Assert.AreEqual("Vex · Bounty → you · you had nothing to pay", LineOf(events));
        }

        [Test]
        public void ABountyBeforeItIsPaid_SaysWhatIsCharged()
        {
            Assert.AreEqual(Tmp("Vex · Bounty → you · charged 5 Cr"), LineOf(BountyOn(P1, P0)));
        }

        [Test]
        public void ABountyTheTargetShielded_SaysItWasBlocked()
        {
            var card = C(Bounty);
            var action = TargetedAction.Demand(P1, P0, card, 5);
            var shields = C(RaiseShields);
            var line = LineOf(new ActionPlayed(P1, card), new ShieldDecisionRequired(P0, action),
                new ShieldsRaised(P0, shields, action), new ShieldDecisionRequired(P1, action),
                new ActionCancelled(action, new[] { shields }));

            Assert.AreEqual("Vex · Bounty → you · shielded", line);
        }

        [Test]
        public void ASpySatellite_SaysWhichPlanetWasTaken()
        {
            Assert.AreEqual("Nyra · Spy Satellite → Korr · took Lyra", LineOf(Spy(P2, P3, C(Lyra), StarSystemId.Lyra)));
        }

        [Test]
        public void ASystemInvasion_SaysWhichSystemWasTaken()
        {
            var card = C(SystemInvasion);
            var group = new PlanetGroup(StarSystemId.Cygnus, new[] { C(Cygnus), C(Cygnus), C(Cygnus) });
            var action = TargetedAction.AgainstPlanet(P3, P1, card, group.Cards[0]);

            var line = LineOf(new ActionPlayed(P3, card), new ShieldDecisionRequired(P1, action),
                new ActionAccepted(action, new Card[0]), new SystemInvaded(P3, P1, group));

            Assert.AreEqual("Korr · System Invasion → Vex · took Cygnus", line);
        }

        [Test]
        public void APlanetSwap_SaysWhatWasTakenAndWhatWasGiven()
        {
            var card = C(PlanetSwap);
            var taken = C(Lyra);
            var given = C(Orion);
            var action = TargetedAction.AgainstPlanet(P1, P3, card, taken, given);

            var line = LineOf(new ActionPlayed(P1, card), new ShieldDecisionRequired(P3, action), new ActionAccepted(action, new Card[0]),
                new PlanetsSwapped(P1, P3, given, StarSystemId.Orion, taken, StarSystemId.Lyra));

            Assert.AreEqual("Vex · Planet Swap → Korr · took Lyra for Orion", line);
        }

        [Test]
        public void MovesWithoutATarget_ReadPlayerThenWhatTheyDid()
        {
            Assert.AreEqual("Nyra · placed Orion", LineOf(new PlanetPlaced(P2, C(Orion), StarSystemId.Orion)));
            Assert.AreEqual("Nyra · placed a Rogue Planet, unassigned", LineOf(new PlanetPlaced(P2, C(Rogue), null)));
            Assert.AreEqual(Tmp("Nyra · put 3 Cr in the Vault"), LineOf(new CardPlayedToVault(P2, C(Money3))));
            Assert.AreEqual("Nyra · placed Space Station on Draco", LineOf(new AddOnPlaced(P2, C(SpaceStation), StarSystemId.Draco)));
            Assert.AreEqual("Nyra · moved a Rogue Planet to Lyra", LineOf(new PlanetMoved(P2, C(Rogue), null, StarSystemId.Lyra)));
            Assert.AreEqual("Nyra · moved a Cygnus / Lyra Dual Planet to unassigned",
                LineOf(new PlanetMoved(P2, C(CygnusLyra), StarSystemId.Lyra, null)));
        }

        [Test]
        public void AWarpJump_SaysHowManyCardsWereDrawn()
        {
            var jump = C(WarpJump);

            Assert.AreEqual("Nyra · drew 2 cards", LineOf(new ActionPlayed(P2, jump), new DrawPileReshuffled(3),
                new CardsDrawn(P2, new[] { C(Money1), C(Money2) })));
            Assert.AreEqual("Nyra · drew 1 card", LineOf(new ActionPlayed(P2, jump), new CardsDrawn(P2, new[] { C(Money1) })));
            Assert.AreEqual("Nyra · played Warp Jump", LineOf(new ActionPlayed(P2, jump)), "Nothing was left to draw.");
        }

        [Test]
        public void ARegionalTaxLevy_SaysTheStarSystemAndWhatEachPays()
        {
            var levy = C(Regional);

            Assert.AreEqual(Tmp("Nyra · Regional Tax Levy · Draco 3 Cr each"),
                LineOf(new TaxLevied(P2, levy, new Card[0], StarSystemId.Draco, 3)));
        }

        [Test]
        public void ARegionalTaxLevy_AddsWhatTheViewerPaid_ButNotWhatTheOthersPaid()
        {
            var levy = C(Regional);
            var toViewer = TargetedAction.Demand(P2, P0, levy, 3, new Card[0]);
            var toVex = TargetedAction.Demand(P2, P1, levy, 3, new Card[0]);

            var line = LineOf(new TaxLevied(P2, levy, new Card[0], StarSystemId.Draco, 3),
                new ShieldDecisionRequired(P0, toViewer), new ActionAccepted(toViewer, new Card[0]),
                new PaymentRequired(P0, P2, 3), new PaymentMade(P0, P2, new[] { C(Money3) }),
                new ShieldDecisionRequired(P1, toVex), new ActionAccepted(toVex, new Card[0]),
                new PaymentRequired(P1, P2, 3), new PaymentMade(P1, P2, new[] { C(Money2), C(Money1) }));

            Assert.AreEqual(Tmp("Nyra · Regional Tax Levy · Draco 3 Cr each · you paid 3 Cr"), line);
        }

        [Test]
        public void AUniversalTaxLevy_SaysTheStarSystemAndTheOneWhoPaid()
        {
            var levy = C(Universal);
            var action = TargetedAction.Demand(P1, P0, levy, 3, new Card[0]);

            var line = LineOf(new TaxLevied(P1, levy, new Card[0], StarSystemId.Draco, 3), new ShieldDecisionRequired(P0, action),
                new ActionAccepted(action, new Card[0]), new PaymentRequired(P0, P1, 3), new PaymentMade(P0, P1, new[] { C(Money3) }));

            Assert.AreEqual(Tmp("Vex · Universal Tax Levy → you · Draco 3 Cr · you paid 3 Cr"), line);
        }

        [Test]
        public void AGalacticGala_SaysWhatEachPays_AndWhatTheViewerPaid()
        {
            var gala = C(GalacticGala);
            var action = TargetedAction.Demand(P2, P0, gala, 2);

            var line = LineOf(new ActionPlayed(P2, gala), new ShieldDecisionRequired(P0, action), new ActionAccepted(action, new Card[0]),
                new PaymentRequired(P0, P2, 2), new PaymentMade(P0, P2, new[] { C(Money2) }));

            Assert.AreEqual(Tmp("Nyra · Galactic Gala · 2 Cr each · you paid 2 Cr"), line);
        }

        [Test]
        public void AGalacticGala_ShieldedByTheViewer_SaysWhoStoppedTheirCharge()
        {
            var gala = C(GalacticGala);
            var action = TargetedAction.Demand(P2, P0, gala, 2);

            var line = LineOf(new ActionPlayed(P2, gala), new ActionCancelled(action, new[] { C(RaiseShields) }));

            Assert.AreEqual(Tmp("Nyra · Galactic Gala · 2 Cr each · you shielded"), line);
        }

        [Test]
        public void ADoubledLevyPaidWithCashAndPlanets_NamesDoubleTaxAndTheEmptiedVault()
        {
            var levy = C(Universal);
            var doubles = new[] { C(DoubleTax) };
            var action = TargetedAction.Demand(P1, P0, levy, 6, doubles);
            var money = C(Money3);

            var line = LineOf(new TaxLevied(P1, levy, doubles, StarSystemId.Draco, 6),
                new ActionAccepted(action, new Card[0]),
                new PaymentMade(P0, P1, new[] { money, C(Lyra), C(Draco) }, vaultCards: new[] { money }, emptiedVault: true));

            Assert.AreEqual(Tmp("Vex · Universal Tax Levy → you · Draco 6 Cr (Double Tax) · you paid 3 Cr and gave Lyra and Draco, emptying your Vault"), line);
        }

        [Test]
        public void TheEventsOfSeveralMoves_AreGroupedOneMovePerPlay_WithItsPaymentsOnItsLine()
        {
            var events = new List<GameEvent> { new TurnStarted(P1), new CardsDrawn(P1, new[] { C(Money1), C(Money2) }) };
            events.Add(new PlanetPlaced(P1, C(Orion), StarSystemId.Orion));
            events.AddRange(BountyOn(P1, P0, PaidBy(P0, P1, C(Money3), C(Money2))));
            events.Add(new CardPlayedToVault(P1, C(Money5)));
            events.Add(new TurnEnded(P1));
            events.Add(new TurnStarted(P2));

            var moves = Viewer().MovesOf(events);

            CollectionAssert.AreEqual(new[]
            {
                "Vex · placed Orion",
                Tmp("Vex · Bounty → you · you paid 3 Cr and 2 Cr"),
                Tmp("Vex · put 5 Cr in the Vault"),
            }, moves.Select(m => m.RecapLine));
            Assert.IsTrue(moves.All(m => m.Player == P1));
            Assert.AreEqual(1, moves[1].Events.OfType<PaymentMade>().Count(), "The Bounty's payment is on its move.");
        }

        [Test]
        public void ThePaymentsOfAMove_StillGoOnItsLine_WhenTheyArriveInALaterBatch()
        {
            var first = BountyOn(P1, P0);
            var later = PaidBy(P0, P1, C(Money3));
            var phrasing = Viewer();

            Assert.AreEqual(Tmp("Vex · Bounty → you · charged 5 Cr"), phrasing.MovesOf(first).Single().RecapLine);
            Assert.AreEqual(Tmp("Vex · Bounty → you · you paid 3 Cr"), phrasing.MovesOf(first.Concat(later)).Single().RecapLine);
        }

        // --- Event filtering ---

        [Test]
        public void AWarpJumpsDrawnCards_NeverAppearInAnyForm_WhateverTheEventsOffered()
        {
            var secret = new[] { C(Bounty), C(Draco) };
            var jump = C(WarpJump);
            var unfiltered = new GameEvent[] { new ActionPlayed(P2, jump), new CardsDrawn(P2, secret) };
            var seen = unfiltered.Select(e => e.SeenBy(P0)).ToArray();

            foreach (var events in new[] { unfiltered, seen })
            {
                var move = Viewer().MovesOf(events).Single();
                foreach (var text in new[] { move.Tag, move.RecapLine })
                {
                    StringAssert.DoesNotContain("bounty", text.ToLowerInvariant());
                    StringAssert.DoesNotContain("draco", text.ToLowerInvariant());
                }
                Assert.AreEqual("Nyra · drew 2 cards", move.RecapLine);
            }
            Assert.IsNull(((CardsDrawn)seen[1]).Cards, "Another player sees the draw without its cards.");
        }

        [Test]
        public void AViewersOwnWarpJump_IsPhrasedTheSameWay_WithoutNamingTheCardsDrawn()
        {
            var events = new GameEvent[] { new ActionPlayed(P0, C(WarpJump)), new CardsDrawn(P0, new[] { C(Bounty), C(Draco) }) };

            var move = Viewer().MovesOf(events).Single();

            Assert.AreEqual("Tuna · drew 2 cards", move.RecapLine);
            Assert.AreEqual("DREW 2 CARDS", move.Tag);
        }

        // --- before → after ---

        private static PlanetGroup Group(StarSystemId system, CardDefinition planet, int planets) =>
            new PlanetGroup(system, Enumerable.Range(0, planets).Select(_ => C(planet)).ToArray());

        private static TableFigures Figures(IReadOnlyDictionary<PlayerId, IReadOnlyList<PlanetGroup>> tables = null,
            IReadOnlyDictionary<PlayerId, IReadOnlyList<Card>> vaults = null)
        {
            var players = new[] { P0, P1, P2, P3 };
            return new TableFigures(
                players.ToDictionary(p => p, p => tables != null && tables.TryGetValue(p, out var t) ? t : new PlanetGroup[0]),
                players.ToDictionary(p => p, p => vaults != null && vaults.TryGetValue(p, out var v) ? v : new Card[0]));
        }

        private static Dictionary<PlayerId, IReadOnlyList<PlanetGroup>> Tables(params (PlayerId, PlanetGroup[])[] tables) =>
            tables.ToDictionary(t => t.Item1, t => (IReadOnlyList<PlanetGroup>)t.Item2);

        private static Dictionary<PlayerId, IReadOnlyList<Card>> Vaults(params (PlayerId, Card[])[] vaults) =>
            vaults.ToDictionary(v => v.Item1, v => (IReadOnlyList<Card>)v.Item2);

        [Test]
        public void APaymentOutOfTheVault_SaysTheViewersVaultBeforeAndAfter()
        {
            var before = Figures(vaults: Vaults((P0, new[] { C(Money5), C(Money2) })));
            var after = Figures(vaults: Vaults((P0, new[] { C(Money2) })));
            var payment = new PaymentMade(P0, P1, new[] { C(Money5) });

            Assert.AreEqual(Tmp("Your Vault 7 Cr → 2 Cr"), Viewer().BeforeAfter(payment, before, after));
        }

        [Test]
        public void APaymentWithAPlanet_AlsoSaysTheGroupItCameFrom()
        {
            var before = Figures(Tables((P0, new[] { Group(StarSystemId.Draco, Draco, 2) })), Vaults((P0, new[] { C(Money5), C(Money2) })));
            var after = Figures(Tables((P0, new[] { Group(StarSystemId.Draco, Draco, 1) })), Vaults((P0, new Card[0])));
            var payment = new PaymentMade(P0, P1, new[] { C(Money5), C(Money2), C(Draco) });

            Assert.AreEqual(Tmp("Your Vault 7 Cr → 0 Cr · Your Draco 2/2 → 1/2"), Viewer().BeforeAfter(payment, before, after));
        }

        [Test]
        public void APaymentOfNothing_ChangesNothing_SoHasNoLine()
        {
            var figures = Figures(vaults: Vaults((P0, new[] { C(Money2) })));

            Assert.IsNull(Viewer().BeforeAfter(new PaymentMade(P0, P1, new Card[0]), figures, figures));
        }

        [Test]
        public void APaymentOfAnotherPlayer_HasNoLine()
        {
            var before = Figures(vaults: Vaults((P2, new[] { C(Money5) })));
            var after = Figures();

            Assert.IsNull(Viewer().BeforeAfter(new PaymentMade(P2, P1, new[] { C(Money5) }), before, after));
        }

        [Test]
        public void AStolenPlanet_SaysBothGroupsBeforeAndAfter()
        {
            var stolen = C(Andromeda);
            var before = Figures(Tables((P0, new[] { Group(StarSystemId.Andromeda, Andromeda, 3) }), (P1, new[] { Group(StarSystemId.Andromeda, Andromeda, 1) })));
            var after = Figures(Tables((P0, new[] { Group(StarSystemId.Andromeda, Andromeda, 2) }), (P1, new[] { Group(StarSystemId.Andromeda, Andromeda, 2) })));

            Assert.AreEqual("Your Andromeda 3/3 → 2/3 · Vex's 1/3 → 2/3",
                Viewer().BeforeAfter(new PlanetStolen(P1, P0, stolen, StarSystemId.Andromeda), before, after));
        }

        [Test]
        public void AStolenPlanetThatStartsANewGroup_SaysTheThiefHadNone()
        {
            var before = Figures(Tables((P0, new[] { Group(StarSystemId.Lyra, Lyra, 2) })));
            var after = Figures(Tables((P0, new[] { Group(StarSystemId.Lyra, Lyra, 1) }), (P1, new[] { Group(StarSystemId.Lyra, Lyra, 1) })));

            Assert.AreEqual("Your Lyra 2/2 → 1/2 · Vex's 0/2 → 1/2",
                Viewer().BeforeAfter(new PlanetStolen(P1, P0, C(Lyra), StarSystemId.Lyra), before, after));
        }

        [Test]
        public void APlanetSwap_SaysBothOfTheViewersGroupsOnOneLine()
        {
            var before = Figures(Tables((P0, new[] { Group(StarSystemId.Andromeda, Andromeda, 3), Group(StarSystemId.Draco, Draco, 1) })));
            var after = Figures(Tables((P0, new[] { Group(StarSystemId.Andromeda, Andromeda, 2), Group(StarSystemId.Draco, Draco, 2) })));
            var swapped = new PlanetsSwapped(P1, P0, C(Draco), StarSystemId.Draco, C(Andromeda), StarSystemId.Andromeda);

            Assert.AreEqual("Your Andromeda 3/3 → 2/3 · Your Draco 1/2 → 2/2", Viewer().BeforeAfter(swapped, before, after));
        }

        [Test]
        public void APlanetSwapWithinOneStarSystem_ChangesNoGroup_SoHasNoLine()
        {
            var figures = Figures(Tables((P0, new[] { Group(StarSystemId.Andromeda, Andromeda, 3) })));
            var swapped = new PlanetsSwapped(P1, P0, C(Andromeda), StarSystemId.Andromeda, C(Andromeda), StarSystemId.Andromeda);

            Assert.IsNull(Viewer().BeforeAfter(swapped, figures, figures));
        }

        [Test]
        public void ASystemInvasion_SaysHowManyCompleteSystemsTheViewerHasBeforeAndAfter()
        {
            var andromeda = Group(StarSystemId.Andromeda, Andromeda, 3);
            var draco = Group(StarSystemId.Draco, Draco, 2);
            var lyra = Group(StarSystemId.Lyra, Lyra, 2);
            var before = Figures(Tables((P0, new[] { andromeda, draco, lyra })));
            var after = Figures(Tables((P0, new[] { andromeda, lyra })));

            Assert.AreEqual("Your Systems 3 → 2", Viewer().BeforeAfter(new SystemInvaded(P1, P0, draco), before, after));
        }

        [Test]
        public void AnActionAgainstAnotherPlayer_AndEventsThatChangeNothingOfTheViewers_HaveNoLine()
        {
            var figures = Figures();
            var group = Group(StarSystemId.Draco, Draco, 2);
            var shielded = TargetedAction.Demand(P1, P0, C(Bounty), 5);

            Assert.IsNull(Viewer().BeforeAfter(new PlanetStolen(P1, P2, C(Draco), StarSystemId.Draco), figures, figures));
            Assert.IsNull(Viewer().BeforeAfter(new SystemInvaded(P1, P2, group), figures, figures));
            Assert.IsNull(Viewer().BeforeAfter(new ActionCancelled(shielded, new[] { C(RaiseShields) }), figures, figures));
            Assert.IsNull(Viewer().BeforeAfter(new CardPlayedToVault(P1, C(Money2)), figures, figures));
        }

        [Test]
        public void TheFiguresOfAGame_AreTheViewsVaultsAndGroups()
        {
            var game = GameWhere(new[] { Money3, Money2, Lyra }, new[] { Money1 });
            GameAssert.Accepted(game, new PlayToVault(P0, InHand(game, P0, Money3).InstanceId));
            GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, Lyra).InstanceId, StarSystemId.Lyra));

            var figures = TableFigures.Of(game.ViewFor(P1));

            Assert.AreEqual(3, figures.VaultOf(P0));
            Assert.AreEqual(1, figures.PlanetsIn(P0, StarSystemId.Lyra));
            Assert.AreEqual(0, figures.PlanetsIn(P0, StarSystemId.Draco));
            Assert.AreEqual(0, figures.CompleteSystemsOf(P0));
        }
    }
}
