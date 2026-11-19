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
