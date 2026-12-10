using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;
using static StarCartel.Tests.TestGames;

namespace StarCartel.Tests
{
    /// <summary>Charging Tax with Regional and Universal Tax Levies, with or without Double Tax, through the <see cref="HotSeatSession"/>.</summary>
    public class TaxLevySessionTests
    {
        // Tax tables used here (docs/rules.md): Draco 3 / 8, Andromeda 2 / 4 / 7, Lyra 1 / 2.

        /// <summary>
        /// A session of <paramref name="playerCount"/> players on P0's second turn, with all three plays left: P0 placed
        /// <paramref name="p0Planets"/> on their first turn and now holds <paramref name="p0Cards"/>; each other player
        /// put 5 Cr and 3 Cr in their Vault.
        /// </summary>
        private static HotSeatSession TaxReadySession(int playerCount, CardDefinition[] p0Planets, params CardDefinition[] p0Cards) =>
            TaxReadySession(playerCount, p0Planets, null, p0Cards);

        /// <summary>As above, and <paramref name="afterPlacing"/> runs on P0's first turn once the Planets are placed, to add to the Table.</summary>
        private static HotSeatSession TaxReadySession(int playerCount, CardDefinition[] p0Planets, System.Action<Game> afterPlacing, params CardDefinition[] p0Cards)
        {
            var others = Enumerable.Range(1, playerCount - 1).Select(_ => new[] { Money5, Money3 });
            var game = GameWhere(new[] { p0Planets.Concat(p0Cards).ToArray() }.Concat(others).ToArray());
            foreach (var planet in p0Planets)
                GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, planet).InstanceId, planet.Systems[0]));
            afterPlacing?.Invoke(game);
            GameAssert.Accepted(game, new EndTurn(P0));
            for (var p = 1; p < playerCount; p++)
            {
                var player = new PlayerId(p);
                foreach (var money in new[] { Money5, Money3 })
                    GameAssert.Accepted(game, new PlayToVault(player, InHand(game, player, money).InstanceId));
                GameAssert.Accepted(game, new EndTurn(player));
            }
            return HotSeatSession.Start(game, openHands: true);
        }

        private static int IdOf(HotSeatSession session, CardDefinition definition, int skip = 0) =>
            session.Screen.View.Hand.Where(c => c.Definition.Id == definition.Id).Skip(skip).First().InstanceId;

        private static void Play(HotSeatSession session, CardDefinition card, string option)
        {
            session.SelectCard(IdOf(session, card));
            session.ChoosePlay(session.Screen.PlayOptions.Select(o => o.Label).ToList().IndexOf(option));
        }

        // --- the play menu ---

        [Test]
        public void ARegionalTaxLevysMenu_OffersChargingEveryOpponent()
        {
            var session = TaxReadySession(2, new[] { Draco }, Regional);

            session.SelectCard(IdOf(session, Regional));

            CollectionAssert.AreEqual(new[] { "Charge every opponent Tax", "Put in Vault (1<sprite=\"CutGem\" name=\"cut-gem\" tint=1>)" }, session.Screen.PlayOptions.Select(o => o.Label));
        }

        [Test]
        public void AUniversalTaxLevysMenu_OffersChargingAPlayer()
        {
            var session = TaxReadySession(2, new[] { Lyra }, Universal);

            session.SelectCard(IdOf(session, Universal));

            CollectionAssert.AreEqual(new[] { "Charge a player Tax", "Put in Vault (3<sprite=\"CutGem\" name=\"cut-gem\" tint=1>)" }, session.Screen.PlayOptions.Select(o => o.Label));
        }

        [Test]
        public void ATaxLevy_WithoutAStarSystemToChargeTaxFor_CanOnlyGoInTheVault()
        {
            // P0 owns Lyra only, which the Regional Tax Levy does not name.
            var session = TaxReadySession(2, new[] { Lyra }, Regional);

            session.SelectCard(IdOf(session, Regional));

            CollectionAssert.AreEqual(new[] { "Put in Vault (1<sprite=\"CutGem\" name=\"cut-gem\" tint=1>)" },
                session.Screen.PlayOptions.Where(o => !o.IsLocked).Select(o => o.Label));
        }

        // --- choosing the Star System and the player ---

        [TestCase(false, 5)]
        [TestCase(true, 6)]
        public void PlayerOffersShowWhatEachTargetCanPayFromPublicCards(bool tax, int owed)
        {
            var game = GameWhere(new[] { Bounty, Universal, Draco, DoubleTax },
                new[] { Money5, Money3 }, new[] { Lyra, Money2, RaiseShields }, new[] { RaiseShields });
            GameAssert.Accepted(game, new PlacePlanet(P0, InHand(game, P0, Draco).InstanceId, StarSystemId.Draco));
            GameAssert.Accepted(game, new EndTurn(P0));
            GameAssert.Accepted(game, new PlayToVault(P1, InHand(game, P1, Money5).InstanceId));
            GameAssert.Accepted(game, new PlayToVault(P1, InHand(game, P1, Money3).InstanceId));
            GameAssert.Accepted(game, new EndTurn(P1));
            GameAssert.Accepted(game, new PlacePlanet(P2, InHand(game, P2, Lyra).InstanceId, StarSystemId.Lyra));
            GameAssert.Accepted(game, new PlayToVault(P2, InHand(game, P2, Money2).InstanceId));
            GameAssert.Accepted(game, new EndTurn(P2));
            GameAssert.Accepted(game, new EndTurn(new PlayerId(3)));
            var session = HotSeatSession.Start(game);
            session.ConfirmHandoff();

            Play(session, tax ? Universal : Bounty, tax ? "Charge a player Tax" : $"Charge a player {Crystals.Format(5)}");
            if (tax)
            {
                CollectionAssert.AreEqual(new[] { 3, 3, 0 }, session.Screen.PlayerPaymentOffers.Select(o => o.Payable));
                session.ClickCard(IdOf(session, DoubleTax));
            }

            var offers = session.Screen.PlayerPaymentOffers;
            CollectionAssert.AreEqual(new[] { 1, 2, 3 }, offers.Select(o => o.Player.Index));
            CollectionAssert.AreEqual(new[] { owed, owed, owed }, offers.Select(o => o.Owed));
            CollectionAssert.AreEqual(new[] { owed, 3, 0 }, offers.Select(o => o.Payable));
        }

        [Test]
        public void PaymentOffers_SayWhatEachPlayerCanPay()
        {
            var session = TaxReadySession(3, new[] { Draco }, Universal);
            Play(session, Universal, "Charge a player Tax");

            // Draco charges 3: both opponents hold 8 in their Vault.
            CollectionAssert.AreEqual(new[] { PaymentCoverage.Full, PaymentCoverage.Full },
                session.Screen.PlayerPaymentOffers.Select(o => o.Coverage));
            Assert.AreEqual($"pays {Crystals.Format(3)}", session.Screen.PlayerPaymentOffers[0].Text);
        }

        [Test]
        public void APaymentOffer_WordsWhatThePlayerCanCover()
        {
            var owed = new PlayerPaymentOffer(P1, 5, 5);
            var partial = new PlayerPaymentOffer(P1, 5, 2);
            var nothing = new PlayerPaymentOffer(P1, 5, 0);

            Assert.AreEqual(PaymentCoverage.Full, owed.Coverage);
            Assert.AreEqual($"pays {Crystals.Format(5)}", owed.Text);
            Assert.AreEqual(PaymentCoverage.Partial, partial.Coverage);
            Assert.AreEqual($"can pay only {Crystals.Format(2)}", partial.Text);
            Assert.AreEqual(PaymentCoverage.Nothing, nothing.Coverage);
            Assert.AreEqual("nothing to pay", nothing.Text);
        }

        [Test]
        public void ChargingTax_OffersTheStarSystemsTheLevyCanCharge()
        {
            var session = TaxReadySession(2, new[] { Draco, Andromeda, Lyra }, Regional);

            Play(session, Regional, "Charge every opponent Tax");

            var screen = session.Screen;
            CollectionAssert.AreEquivalent(new[] { StarSystemId.Draco, StarSystemId.Andromeda }, screen.SelectableSystems);
            Assert.IsEmpty(screen.SelectablePlayers);
            Assert.IsNull(screen.Confirmation);
            Assert.IsTrue(screen.CanCancel);
            StringAssert.Contains("choose a Star System", screen.Prompt);
        }

        [Test]
        public void ChoosingTheStarSystem_ShowsTheAmountBeforeConfirming()
        {
            var session = TaxReadySession(2, new[] { Draco, Andromeda }, Regional);
            Play(session, Regional, "Charge every opponent Tax");

            session.SelectSystem(StarSystemId.Andromeda);

            var screen = session.Screen;
            Assert.AreEqual("Charge every opponent 2<sprite=\"CutGem\" name=\"cut-gem\" tint=1> (Andromeda Tax)", screen.Confirmation);
            Assert.IsTrue(screen.CanConfirm);
            Assert.IsEmpty(screen.SelectableSystems);
        }

        [Test]
        public void WithOneStarSystemToCharge_ALevyGoesStraightToConfirming()
        {
            var session = TaxReadySession(2, new[] { Draco }, Regional);

            Play(session, Regional, "Charge every opponent Tax");

            Assert.AreEqual("Charge every opponent 3<sprite=\"CutGem\" name=\"cut-gem\" tint=1> (Draco Tax)", session.Screen.Confirmation);
            Assert.AreEqual("Confirm the Tax Levy", session.Screen.Prompt);
            Assert.IsEmpty(session.Screen.SelectableSystems);
        }

        [Test]
        public void AUniversalTaxLevy_ChoosesTheStarSystemAndThenThePlayer()
        {
            var session = TaxReadySession(3, new[] { Draco, Lyra }, Universal);
            Play(session, Universal, "Charge a player Tax");
            CollectionAssert.AreEquivalent(new[] { StarSystemId.Draco, StarSystemId.Lyra }, session.Screen.SelectableSystems);

            session.SelectSystem(StarSystemId.Draco);

            var screen = session.Screen;
            CollectionAssert.AreEquivalent(new[] { P1, P2 }, screen.SelectablePlayers);
            Assert.IsEmpty(screen.SelectableSystems);
            Assert.IsNull(screen.Confirmation);
            StringAssert.Contains("choose a player", screen.Prompt);

            session.SelectPlayer(P2);

            Assert.AreEqual("Charge Player 3 3<sprite=\"CutGem\" name=\"cut-gem\" tint=1> (Draco Tax)", session.Screen.Confirmation);
        }

        [Test]
        public void AUniversalTaxLevy_WithOneOpponent_GoesFromTheStarSystemStraightToConfirming()
        {
            var session = TaxReadySession(2, new[] { Draco, Lyra }, Universal);
            Play(session, Universal, "Charge a player Tax");

            session.SelectSystem(StarSystemId.Lyra);

            Assert.AreEqual("Charge Player 2 1<sprite=\"CutGem\" name=\"cut-gem\" tint=1> (Lyra Tax)", session.Screen.Confirmation);
            Assert.IsEmpty(session.Screen.SelectablePlayers);
        }

        [Test]
        public void ConfirmingARegionalTaxLevy_ChargesEveryOpponent()
        {
            var session = TaxReadySession(3, new[] { Draco }, Regional);
            Play(session, Regional, "Charge every opponent Tax");

            session.Confirm();

            var screen = session.Screen;
            Assert.IsNull(screen.Rejection);
            var levied = screen.EventsToPlay.OfType<TaxLevied>().Single();
            Assert.AreEqual(StarSystemId.Draco, levied.System);
            Assert.AreEqual(3, levied.Amount);
            Assert.IsEmpty(levied.DoubleTaxes);
            Assert.AreEqual(CoreInfo.MaxPlaysPerTurn - 1, screen.View.PlaysLeft);
            // Player 2 holds no Raise Shields but is asked all the same.
            session.PlaybackFinished();
            Assert.AreEqual(P1, session.Screen.Viewer);
            Assert.IsNotNull(session.Screen.ShieldPrompt);
            Assert.IsFalse(session.Screen.CanRaiseShields);
        }

        [Test]
        public void ConfirmingAUniversalTaxLevy_ChargesTheChosenPlayer()
        {
            var session = TaxReadySession(3, new[] { Draco }, Universal);
            Play(session, Universal, "Charge a player Tax");
            session.SelectPlayer(P2);

            session.Confirm();

            session.PlaybackFinished();
            Assert.AreEqual(P2, session.Screen.Viewer);
            Assert.AreEqual(DecisionPanel.Payment, session.Screen.Panel);
            Assert.IsFalse(session.Screen.CanRaiseShields);
            var action = ((ShieldDecision)session.Screen.View.PendingDecision).Action;
            Assert.AreEqual(P2, action.Target);
            Assert.AreEqual(3, action.Amount);
        }

        // --- the Tax each Star System choice would charge ---

        [Test]
        public void TaxOffersPutTheHighestTaxFirstAndKeepStarSystemOrderForTies()
        {
            var session = TaxReadySession(2, new[] { Lyra, Draco, Orion }, Universal);
            Play(session, Universal, "Charge a player Tax");

            CollectionAssert.AreEqual(new[] { StarSystemId.Draco, StarSystemId.Orion, StarSystemId.Lyra },
                session.Screen.SystemTaxOffers.Select(o => o.System));
        }

        [Test]
        public void ARegionalTaxLevysTiedOffers_KeepTheOrderTheCardPrintsItsStarSystemsIn()
        {
            // Lyra and Cygnus each charge 1; the card prints Lyra first although Cygnus comes first in the enum.
            var cygnus = new CardDefinition("planet.cygnus", CardKind.Planet, 1, new[] { StarSystemId.Cygnus });
            var lyraCygnus = new CardDefinition("tax.regional.lyra-cygnus", CardKind.RegionalTaxLevy, 1, new[] { StarSystemId.Lyra, StarSystemId.Cygnus });
            var session = TaxReadySession(2, new[] { cygnus, Lyra }, lyraCygnus);

            Play(session, lyraCygnus, "Charge every opponent Tax");

            CollectionAssert.AreEqual(new[] { StarSystemId.Lyra, StarSystemId.Cygnus },
                session.Screen.SystemTaxOffers.Select(o => o.System));
        }

        [Test]
        public void ARegionalTaxLevysStarSystemChoice_OffersEachPrintedSystemTheViewerOwnsWithItsTaxForEveryOpponent()
        {
            // Lyra is owned but the Regional Tax Levy does not name it.
            var session = TaxReadySession(3, new[] { Draco, Andromeda, Lyra }, Regional);

            Play(session, Regional, "Charge every opponent Tax");

            CollectionAssert.AreEquivalent(new[] { "Draco 3 EveryOpponent", "Andromeda 2 EveryOpponent" },
                session.Screen.SystemTaxOffers.Select(o => $"{o.System} {o.Tax} {o.Payers}"));
        }

        [Test]
        public void AUniversalTaxLevysStarSystemChoice_OffersEveryStarSystemTheViewerOwnsWithItsTaxForOneOpponent()
        {
            var session = TaxReadySession(3, new[] { Draco, Lyra }, Universal);

            Play(session, Universal, "Charge a player Tax");

            CollectionAssert.AreEquivalent(new[] { "Draco 3 OneOpponent", "Lyra 1 OneOpponent" },
                session.Screen.SystemTaxOffers.Select(o => $"{o.System} {o.Tax} {o.Payers}"));
        }

        [Test]
        public void ACompleteSystemWithAddOns_OffersItsTotalTax()
        {
            var session = TaxReadySession(2, new[] { Draco, Draco },
                game => GameAssert.Accepted(game, new PlaceAddOn(P0, InHand(game, P0, SpaceStation).InstanceId, StarSystemId.Draco)),
                Regional, SpaceStation, Andromeda);
            Play(session, Andromeda, "Place in Andromeda");
            session.PlaybackFinished();

            Play(session, Regional, "Charge every opponent Tax");

            var draco = session.Screen.SystemTaxOffers.Single(o => o.System == StarSystemId.Draco);
            Assert.AreEqual(8 + CoreInfo.SpaceStationTax, draco.Tax, "The Complete System's Tax (8) plus its Space Station.");
            Assert.AreEqual(2, session.Screen.SystemTaxOffers.Single(o => o.System == StarSystemId.Andromeda).Tax);
        }

        [Test]
        public void TheAmountOffered_LeavesOutADoubleTaxInHand()
        {
            var session = TaxReadySession(2, new[] { Draco, Andromeda }, Regional, DoubleTax, DoubleTax);

            Play(session, Regional, "Charge every opponent Tax");

            CollectionAssert.AreEquivalent(new[] { 3, 2 }, session.Screen.SystemTaxOffers.Select(o => o.Tax));
        }

        [Test]
        public void AStarSystemChoiceThatIsNotATaxLevy_OffersNoAmount()
        {
            var session = TaxReadySession(2, new[] { Draco, Andromeda }, Rogue);

            session.SelectCard(IdOf(session, Rogue));
            session.ChoosePlay(session.Screen.PlayOptions.Select(o => o.Label).ToList().IndexOf("Place in a Star System"));

            CollectionAssert.IsNotEmpty(session.Screen.SelectableSystems);
            CollectionAssert.IsEmpty(session.Screen.SystemTaxOffers);
        }

        [Test]
        public void OnceTheStarSystemIsChosen_NoAmountsAreOffered()
        {
            var session = TaxReadySession(3, new[] { Draco, Andromeda }, Universal);
            Play(session, Universal, "Charge a player Tax");

            session.SelectSystem(StarSystemId.Draco);

            CollectionAssert.IsEmpty(session.Screen.SystemTaxOffers);
        }

        // --- Double Tax ---

        [Test]
        public void ConfirmingALevy_OffersTheDoubleTaxesInHand_AndNothingElse()
        {
            var session = TaxReadySession(2, new[] { Draco }, Regional, DoubleTax, DoubleTax, Bounty);

            Play(session, Regional, "Charge every opponent Tax");

            var screen = session.Screen;
            CollectionAssert.AreEquivalent(new[] { IdOf(session, DoubleTax), IdOf(session, DoubleTax, 1) }, screen.SelectableCards);
            Assert.IsEmpty(screen.ChosenCards);
            StringAssert.Contains("Double Tax", screen.ConfirmationHint);
        }

        [Test]
        public void AddingADoubleTax_DoublesTheAmountShown()
        {
            var session = TaxReadySession(2, new[] { Draco }, Regional, DoubleTax, DoubleTax);
            Play(session, Regional, "Charge every opponent Tax");
            var second = IdOf(session, DoubleTax, 1);

            session.ClickCard(second);

            var screen = session.Screen;
            CollectionAssert.AreEqual(new[] { second }, screen.ChosenCards);
            Assert.AreEqual("Charge every opponent 6<sprite=\"CutGem\" name=\"cut-gem\" tint=1> (Draco Tax 3<sprite=\"CutGem\" name=\"cut-gem\" tint=1>, doubled)", screen.Confirmation);
            Assert.IsTrue(screen.CanConfirm);

            session.ClickCard(IdOf(session, DoubleTax));

            Assert.AreEqual("Charge every opponent 12<sprite=\"CutGem\" name=\"cut-gem\" tint=1> (Draco Tax 3<sprite=\"CutGem\" name=\"cut-gem\" tint=1>, doubled twice)", session.Screen.Confirmation);
        }

        [Test]
        public void ClickingAChosenDoubleTax_TakesItOffAgain()
        {
            var session = TaxReadySession(2, new[] { Draco }, Regional, DoubleTax);
            Play(session, Regional, "Charge every opponent Tax");
            var doubleTax = IdOf(session, DoubleTax);
            session.ClickCard(doubleTax);

            session.ClickCard(doubleTax);

            Assert.IsEmpty(session.Screen.ChosenCards);
            Assert.AreEqual("Charge every opponent 3<sprite=\"CutGem\" name=\"cut-gem\" tint=1> (Draco Tax)", session.Screen.Confirmation);
        }

        [Test]
        public void OnlyAsManyDoubleTaxesAsThePlaysLeftAllow_CanBeAdded()
        {
            // With 2 plays left, the Tax Levy and one Double Tax use them all.
            var session = TaxReadySession(2, new[] { Draco }, Regional, DoubleTax, DoubleTax, Money1);
            session.SelectCard(IdOf(session, Money1));
            session.ChoosePlay(0);
            session.PlaybackFinished();
            Play(session, Regional, "Charge every opponent Tax");
            var first = IdOf(session, DoubleTax);
            var second = IdOf(session, DoubleTax, 1);

            session.ClickCard(first);
            session.ClickCard(second);

            var screen = session.Screen;
            CollectionAssert.AreEqual(new[] { first }, screen.ChosenCards);
            CollectionAssert.AreEquivalent(new[] { first }, screen.SelectableCards);
        }

        [Test]
        public void ConfirmingALevyWithDoubleTax_PlaysTheChosenDoubleTaxes()
        {
            var session = TaxReadySession(2, new[] { Draco }, Universal, DoubleTax, DoubleTax);
            Play(session, Universal, "Charge a player Tax");
            var second = IdOf(session, DoubleTax, 1);
            session.ClickCard(second);

            session.Confirm();

            var screen = session.Screen;
            Assert.IsNull(screen.Rejection);
            var levied = screen.EventsToPlay.OfType<TaxLevied>().Single();
            Assert.AreEqual(6, levied.Amount);
            CollectionAssert.AreEqual(new[] { second }, levied.DoubleTaxes.Select(c => c.InstanceId));
            Assert.AreEqual(CoreInfo.MaxPlaysPerTurn - 2, screen.View.PlaysLeft);
            Assert.IsEmpty(screen.ChosenCards);
            Assert.IsNull(screen.Confirmation);
        }

        [Test]
        public void CancellingALevy_PlaysNothing_AndForgetsTheChosenDoubleTaxes()
        {
            var session = TaxReadySession(2, new[] { Draco }, Regional, DoubleTax);
            Play(session, Regional, "Charge every opponent Tax");
            session.ClickCard(IdOf(session, DoubleTax));

            session.Cancel();

            var screen = session.Screen;
            Assert.IsNull(screen.Confirmation);
            Assert.IsNull(screen.SelectedCard);
            Assert.IsEmpty(screen.ChosenCards);
            Assert.AreEqual(CoreInfo.MaxPlaysPerTurn, screen.View.PlaysLeft);
            Assert.AreEqual(2, screen.View.Hand.Count(c => c.Definition == Regional || c.Definition == DoubleTax));
        }

        // --- Double Tax at the confirm step, reached from the Taxes to levy scenario (spec #386, ticket #387) ---

        /// <summary>Opens the Taxes to levy scenario and takes the levy to its confirm step, by clicking its menu entry or dragging it to the Drop Zone.</summary>
        private static HotSeatSession ConfirmingScenarioLevy(CardDefinition levy, bool dragged)
        {
            var session = HotSeatSession.Start(Scenarios.Find(Scenarios.TaxesToLevy), openHands: true);
            session.PlaybackFinished();
            if (dragged) session.DropCard(IdOf(session, levy), DropZone.PlayedPile);
            else
            {
                session.SelectCard(IdOf(session, levy));
                session.ChoosePlay(0);
            }
            session.SelectSystem(StarSystemId.Andromeda);
            if (levy == Universal) session.SelectPlayer(P1);
            return session;
        }

        [Test]
        public void TheScenarioLevy_AtTheConfirmStep_OffersBothDoubleTaxes([Values] bool universal, [Values] bool dragged)
        {
            var session = ConfirmingScenarioLevy(universal ? Universal : Regional, dragged);

            Assert.IsNotNull(session.Screen.Confirmation);
            CollectionAssert.AreEquivalent(new[] { IdOf(session, DoubleTax), IdOf(session, DoubleTax, 1) }, session.Screen.SelectableCards);
        }

        [Test]
        public void TheScenarioLevy_ChoosesAndUnchoosesDoubleTaxesByClicking_ShowingTheDoubledAmount([Values] bool universal, [Values] bool dragged)
        {
            var session = ConfirmingScenarioLevy(universal ? Universal : Regional, dragged);
            var first = IdOf(session, DoubleTax);
            var second = IdOf(session, DoubleTax, 1);
            var who = universal ? "Player 2" : "every opponent";

            session.ClickCard(first);
            StringAssert.StartsWith($"Charge {who} 8", session.Screen.Confirmation);
            session.ClickCard(second);
            StringAssert.StartsWith($"Charge {who} 16", session.Screen.Confirmation);
            CollectionAssert.AreEqual(new[] { first, second }, session.Screen.ChosenCards);
            session.ClickCard(first);

            CollectionAssert.AreEqual(new[] { second }, session.Screen.ChosenCards);
            StringAssert.StartsWith($"Charge {who} 8", session.Screen.Confirmation);
        }

        [Test]
        public void TheScenarioLevy_ConfirmedWithBothDoubleTaxes_ChargesTheQuadrupledTax([Values] bool universal, [Values] bool dragged)
        {
            var session = ConfirmingScenarioLevy(universal ? Universal : Regional, dragged);
            session.ClickCard(IdOf(session, DoubleTax));
            session.ClickCard(IdOf(session, DoubleTax, 1));

            session.Confirm();

            Assert.IsNull(session.Screen.Rejection);
            var levied = session.Screen.EventsToPlay.OfType<TaxLevied>().Single();
            Assert.AreEqual(16, levied.Amount);
            Assert.AreEqual(2, levied.DoubleTaxes.Count);
            Assert.AreEqual(0, session.Screen.View.PlaysLeft);
        }

        // --- Double Tax from the first step of a Tax Levy (spec #562, ticket #571) ---

        private const string DoubleTaxHint = "Click a Double Tax to add or take it off.";

        /// <summary>A levy with two Star Systems to charge (and, for a Universal Tax Levy, two opponents), two Double Taxes in hand, taken to its Star System choice by clicking its menu entry or dragging it to the Drop Zone.</summary>
        private static HotSeatSession ChoosingTheStarSystem(bool universal, bool dragged, params CardDefinition[] more)
        {
            var levy = universal ? Universal : Regional;
            var session = TaxReadySession(3, new[] { Draco, Andromeda }, new[] { levy, DoubleTax, DoubleTax }.Concat(more).ToArray());
            if (dragged) session.DropCard(IdOf(session, levy), DropZone.PlayedPile);
            else Play(session, levy, universal ? "Charge a player Tax" : "Charge every opponent Tax");
            return session;
        }

        private static string Cr(int amount) => Crystals.Format(amount);

        [Test]
        public void ALevyDroppedOnAnyZoneItIsOffered_WithOneStarSystemAndADoubleTaxInHand_OffersTheDoubleTaxChoiceInsteadOfSubmitting(
            [Values] bool universal)
        {
            var levy = universal ? Universal : Regional;
            var probe = TaxReadySession(2, new[] { Draco }, levy, DoubleTax);
            var zones = probe.Screen.DropZones[IdOf(probe, levy)].Select(o => o.Zone).Where(z => !z.Equals(DropZone.Vault)).ToArray();
            CollectionAssert.IsNotEmpty(zones);

            foreach (var zone in zones)
            {
                var session = TaxReadySession(2, new[] { Draco }, levy, DoubleTax);

                session.DropCard(IdOf(session, levy), zone);

                Assert.IsNotNull(session.Screen.Confirmation, $"A drop on {zone} went past the confirm step.");
                Assert.AreEqual(CoreInfo.MaxPlaysPerTurn, session.Screen.View.PlaysLeft, $"A drop on {zone} played the levy at once.");
                CollectionAssert.AreEqual(new[] { IdOf(session, DoubleTax) }, session.Screen.SelectableCards);
            }
        }

        [Test]
        public void WhileChoosingTheStarSystem_BothDoubleTaxesCanBeChosen_AndTheHintShowsOnTheStatusLine([Values] bool universal, [Values] bool dragged)
        {
            var session = ChoosingTheStarSystem(universal, dragged);

            var screen = session.Screen;
            CollectionAssert.IsNotEmpty(screen.SelectableSystems);
            CollectionAssert.AreEquivalent(new[] { IdOf(session, DoubleTax), IdOf(session, DoubleTax, 1) }, screen.SelectableCards);
            CollectionAssert.AreEquivalent(screen.SelectableCards, screen.UsableSpecialCards);
            StringAssert.EndsWith(DoubleTaxHint, screen.Prompt);
            StringAssert.Contains("choose a Star System", screen.Prompt);
        }

        [Test]
        public void ChoosingADoubleTaxWhileChoosingTheStarSystem_DoublesTheAmountsOffered_AndClickingItAgainTakesItOff([Values] bool universal, [Values] bool dragged)
        {
            var session = ChoosingTheStarSystem(universal, dragged);
            var first = IdOf(session, DoubleTax);
            var second = IdOf(session, DoubleTax, 1);

            session.ClickCard(first);
            CollectionAssert.AreEqual(new[] { first }, session.Screen.ChosenCards);
            CollectionAssert.AreEquivalent(new[] { 6, 4 }, session.Screen.SystemTaxOffers.Select(o => o.Tax));
            Assert.AreEqual($"{Cr(6)} (doubled)",
                session.Screen.SystemTaxOffers.Single(o => o.System == StarSystemId.Draco).AmountText);
            session.ClickCard(second);
            CollectionAssert.AreEquivalent(new[] { 12, 8 }, session.Screen.SystemTaxOffers.Select(o => o.Tax));
            Assert.AreEqual($"{Cr(12)} (doubled twice)",
                session.Screen.SystemTaxOffers.Single(o => o.System == StarSystemId.Draco).AmountText);
            session.ClickCard(first);

            CollectionAssert.AreEqual(new[] { second }, session.Screen.ChosenCards);
            CollectionAssert.AreEquivalent(new[] { 6, 4 }, session.Screen.SystemTaxOffers.Select(o => o.Tax));
            session.ClickCard(second);
            CollectionAssert.AreEquivalent(new[] { 3, 2 }, session.Screen.SystemTaxOffers.Select(o => o.Tax));
            Assert.AreEqual(Cr(3), session.Screen.SystemTaxOffers.Single(o => o.System == StarSystemId.Draco).AmountText);
        }

        [Test]
        public void ARegionalTaxLevy_CarriesADoubleTaxFromTheStarSystemChoiceToConfirming([Values] bool dragged)
        {
            var session = ChoosingTheStarSystem(universal: false, dragged);
            var chosen = IdOf(session, DoubleTax, 1);
            session.ClickCard(chosen);

            session.SelectSystem(StarSystemId.Draco);

            var screen = session.Screen;
            CollectionAssert.AreEqual(new[] { chosen }, screen.ChosenCards);
            Assert.AreEqual($"Charge every opponent {Cr(6)} (Draco Tax {Cr(3)}, doubled)", screen.Confirmation);
            Assert.AreEqual(DoubleTaxHint, screen.ConfirmationHint);
            session.Confirm();
            var levied = session.Screen.EventsToPlay.OfType<TaxLevied>().Single();
            CollectionAssert.AreEqual(new[] { chosen }, levied.DoubleTaxes.Select(c => c.InstanceId));
            Assert.AreEqual(6, levied.Amount);
        }

        [Test]
        public void AUniversalTaxLevy_CarriesDoubleTaxesFromTheStarSystemChoiceThroughTheOpponentChoiceToConfirming([Values] bool dragged)
        {
            var session = ChoosingTheStarSystem(universal: true, dragged);
            var first = IdOf(session, DoubleTax);
            var second = IdOf(session, DoubleTax, 1);
            session.ClickCard(first);

            session.SelectSystem(StarSystemId.Draco);

            var screen = session.Screen;
            CollectionAssert.AreEquivalent(new[] { P1, P2 }, screen.SelectablePlayers);
            CollectionAssert.AreEqual(new[] { first }, screen.ChosenCards);
            CollectionAssert.AreEquivalent(new[] { first, second }, screen.SelectableCards);
            StringAssert.EndsWith(DoubleTaxHint, screen.Prompt);
            session.ClickCard(second);
            session.SelectPlayer(P2);

            Assert.AreEqual($"Charge Player 3 {Cr(12)} (Draco Tax {Cr(3)}, doubled twice)", session.Screen.Confirmation);
            session.ClickCard(first);
            Assert.AreEqual($"Charge Player 3 {Cr(6)} (Draco Tax {Cr(3)}, doubled)", session.Screen.Confirmation);
            session.ClickCard(first);
            session.Confirm();
            var levied = session.Screen.EventsToPlay.OfType<TaxLevied>().Single();
            Assert.AreEqual(12, levied.Amount);
            Assert.AreEqual(2, levied.DoubleTaxes.Count);
            Assert.AreEqual(0, session.Screen.View.PlaysLeft);
        }

        [Test]
        public void ADoubleTaxChosenWhileChoosingTheOpponent_IsKeptAtConfirming()
        {
            var session = ChoosingTheStarSystem(universal: true, dragged: false);
            session.SelectSystem(StarSystemId.Andromeda);
            var chosen = IdOf(session, DoubleTax);

            session.ClickCard(chosen);
            session.SelectPlayer(P1);

            CollectionAssert.AreEqual(new[] { chosen }, session.Screen.ChosenCards);
            Assert.AreEqual($"Charge Player 2 {Cr(4)} (Andromeda Tax {Cr(2)}, doubled)", session.Screen.Confirmation);
        }

        [Test]
        public void WhileChoosing_NoMoreDoubleTaxesThanThePlaysLeftMinusOneCanBeChosen([Values] bool universal)
        {
            // With 2 plays left, the Tax Levy and one Double Tax use them both.
            var session = TaxReadySession(3, new[] { Draco, Andromeda }, universal ? Universal : Regional, DoubleTax, DoubleTax, Money1);
            session.SelectCard(IdOf(session, Money1));
            session.ChoosePlay(0);
            session.PlaybackFinished();
            Play(session, universal ? Universal : Regional, universal ? "Charge a player Tax" : "Charge every opponent Tax");
            var first = IdOf(session, DoubleTax);
            var second = IdOf(session, DoubleTax, 1);

            session.ClickCard(first);
            session.ClickCard(second);

            var screen = session.Screen;
            CollectionAssert.AreEqual(new[] { first }, screen.ChosenCards);
            CollectionAssert.AreEqual(new[] { first }, screen.SelectableCards);
            CollectionAssert.AreEquivalent(new[] { 6, 4 }, screen.SystemTaxOffers.Select(o => o.Tax));
        }

        [Test]
        public void WithOnePlayLeft_NoDoubleTaxCanBeChosen_AndNoHintShows()
        {
            var session = TaxReadySession(3, new[] { Draco, Andromeda }, Regional, DoubleTax, Money1, Money1);
            for (var i = 0; i < 2; i++)
            {
                session.SelectCard(IdOf(session, Money1));
                session.ChoosePlay(0);
                session.PlaybackFinished();
            }
            Play(session, Regional, "Charge every opponent Tax");

            session.ClickCard(IdOf(session, DoubleTax));

            var screen = session.Screen;
            Assert.IsEmpty(screen.ChosenCards);
            Assert.IsEmpty(screen.SelectableCards);
            StringAssert.DoesNotContain("Double Tax", screen.Prompt);
        }

        [Test]
        public void WithoutADoubleTaxInHand_TheStatusLineShowsNoHint()
        {
            var session = TaxReadySession(3, new[] { Draco, Andromeda }, Regional);

            Play(session, Regional, "Charge every opponent Tax");

            Assert.AreEqual("Player 1: choose a Star System, or cancel.", session.Screen.Prompt);
        }

        [Test]
        public void CancellingAtAnyStep_KeepsTheDoubleTaxesInHand_SpendsNoPlay_AndStartsFreshNextTime([Values(0, 1, 2)] int step)
        {
            var session = ChoosingTheStarSystem(universal: true, dragged: false);
            session.ClickCard(IdOf(session, DoubleTax));
            if (step >= 1) session.SelectSystem(StarSystemId.Draco);
            if (step >= 2) session.SelectPlayer(P1);

            session.Cancel();

            var screen = session.Screen;
            Assert.IsEmpty(screen.ChosenCards);
            Assert.IsNull(screen.Confirmation);
            Assert.AreEqual(CoreInfo.MaxPlaysPerTurn, screen.View.PlaysLeft);
            Assert.AreEqual(3, screen.View.Hand.Count(c => c.Definition == Universal || c.Definition == DoubleTax));
            Play(session, Universal, "Charge a player Tax");
            Assert.IsEmpty(session.Screen.ChosenCards);
            CollectionAssert.AreEquivalent(new[] { 3, 2 }, session.Screen.SystemTaxOffers.Select(o => o.Tax), "Amounts are back to single.");
        }

        [Test]
        public void ChoosingAnotherCard_WhileChoosingTheStarSystem_AbandonsTheLevyAndItsDoubleTaxes()
        {
            var session = ChoosingTheStarSystem(universal: false, dragged: false, Money1);
            session.ClickCard(IdOf(session, DoubleTax));

            session.ClickCard(IdOf(session, Money1));

            var screen = session.Screen;
            Assert.IsEmpty(screen.ChosenCards);
            Assert.AreEqual(IdOf(session, Money1), screen.SelectedCard);
            Assert.IsEmpty(screen.SelectableSystems);
        }

        // --- a Double Tax with no levy chosen ---

        [Test]
        public void ADoubleTaxClickedAlone_OffersADimmedEntryNamingTheLevy_AndLightsTheTaxLeviesInHand()
        {
            var session = TaxReadySession(3, new[] { Draco, Andromeda }, Regional, Universal, DoubleTax, Money1);

            session.SelectCard(IdOf(session, DoubleTax));

            var menu = session.Screen.PlayOptions;
            var locked = menu.Single(o => o.IsLocked);
            Assert.AreEqual("Play with a Tax Levy", locked.Label);
            Assert.AreEqual("Choose a Tax Levy first", locked.LockReason);
            Assert.AreEqual(PlayKind.Vault, menu.Last().Kind);
            CollectionAssert.AreEquivalent(new[] { IdOf(session, Regional), IdOf(session, Universal) }, session.Screen.UsableSpecialCards);
            session.ChoosePlay(menu.ToList().IndexOf(locked));
            Assert.AreEqual(DoubleTax.Id, session.Screen.View.Hand.Single(c => c.InstanceId == session.Screen.SelectedCard).Definition.Id, "Choosing it does nothing.");
            Assert.IsEmpty(session.Screen.SelectableSystems);
        }

        [Test]
        public void ADoubleTaxClickedAlone_LightsNoLevy_OnceTheDoubleTaxMenuCloses()
        {
            var session = TaxReadySession(3, new[] { Draco }, Regional, DoubleTax);
            session.SelectCard(IdOf(session, DoubleTax));

            session.Cancel();

            Assert.IsEmpty(session.Screen.UsableSpecialCards);
        }

        [Test]
        public void ADoubleTaxWithOnePlayLeft_NamesTheMissingPlayAsTheReason()
        {
            var session = TaxReadySession(3, new[] { Draco }, Regional, DoubleTax, Money1, Money1);
            for (var i = 0; i < 2; i++)
            {
                session.SelectCard(IdOf(session, Money1));
                session.ChoosePlay(0);
                session.PlaybackFinished();
            }

            session.SelectCard(IdOf(session, DoubleTax));

            var locked = session.Screen.PlayOptions.Single(o => o.IsLocked);
            Assert.AreEqual("Play with a Tax Levy", locked.Label);
            Assert.AreEqual("The Tax Levy and each Double Tax use a play.", locked.LockReason);
            Assert.IsEmpty(session.Screen.UsableSpecialCards);
        }

        // --- paying ---

        [Test]
        public void TheOpponentCharged_PaysThroughTheLedger()
        {
            var session = TaxReadySession(2, new[] { Draco }, Regional, DoubleTax);
            Play(session, Regional, "Charge every opponent Tax");
            session.ClickCard(IdOf(session, DoubleTax));
            session.Confirm();

            session.PlaybackFinished();

            // Player 2 holds no Raise Shields, so the payment opens straight after the levy plays.
            var screen = session.Screen;
            Assert.AreEqual(P1, screen.Viewer);
            Assert.AreEqual(DecisionPanel.Payment, screen.Panel);
            Assert.AreEqual("Pay Player 1 6<sprite=\"CutGem\" name=\"cut-gem\" tint=1> (0<sprite=\"CutGem\" name=\"cut-gem\" tint=1> chosen)", screen.PanelText);
        }

        [Test]
        public void ARegionalTaxLevy_ChargesEachOpponentInTurn()
        {
            var session = TaxReadySession(3, new[] { Draco }, Regional);
            Play(session, Regional, "Charge every opponent Tax");
            session.Confirm();
            session.PlaybackFinished();
            Assert.AreEqual(P1, session.Screen.Viewer);
            Assert.AreEqual("Pay Player 1 3<sprite=\"CutGem\" name=\"cut-gem\" tint=1> (0<sprite=\"CutGem\" name=\"cut-gem\" tint=1> chosen)", session.Screen.PanelText);

            session.ClickCard(session.Screen.View.Vaults[P1].First(c => c.Definition == Money3).InstanceId);
            session.Confirm();
            session.PlaybackFinished();

            var screen = session.Screen;
            Assert.AreEqual(P2, screen.Viewer);
            Assert.AreEqual("Pay Player 1 3<sprite=\"CutGem\" name=\"cut-gem\" tint=1> (0<sprite=\"CutGem\" name=\"cut-gem\" tint=1> chosen)", screen.PanelText);
            Assert.AreEqual(3, screen.View.VaultValue(P0));
        }
    }
}
