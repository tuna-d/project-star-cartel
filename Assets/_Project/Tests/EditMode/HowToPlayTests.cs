using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;

namespace StarCartel.Tests
{
    /// <summary>
    /// The How to Play model: its two tabs (Basics with six pages, Reference with the rest) and their pages with titles,
    /// cards and points, turning pages within a tab (stopping at the ends), the per-tab page counter, switching tabs,
    /// opening a card's own page (and tab), and the Star Systems & Tax table.
    /// </summary>
    public class HowToPlayTests
    {
        private static readonly IReadOnlyList<CardDefinition> Deck = DeckFactory.CreateDeck();

        [TestCase(CardKind.Money, null, HowToPlayTab.Basics, 4)]
        [TestCase(CardKind.Planet, null, HowToPlayTab.Basics, 3)]
        [TestCase(CardKind.RegionalTaxLevy, null, HowToPlayTab.Basics, 5)]
        [TestCase(CardKind.UniversalTaxLevy, null, HowToPlayTab.Basics, 5)]
        [TestCase(CardKind.Action, ActionType.RaiseShields, HowToPlayTab.Basics, 6)]
        [TestCase(CardKind.DualPlanet, null, HowToPlayTab.Reference, 2)]
        [TestCase(CardKind.RoguePlanet, null, HowToPlayTab.Reference, 3)]
        [TestCase(CardKind.Action, ActionType.SpaceStation, HowToPlayTab.Reference, 5)]
        [TestCase(CardKind.Action, ActionType.OrbitalColony, HowToPlayTab.Reference, 5)]
        [TestCase(CardKind.Action, ActionType.SystemInvasion, HowToPlayTab.Reference, 6)]
        [TestCase(CardKind.Action, ActionType.SpySatellite, HowToPlayTab.Reference, 7)]
        [TestCase(CardKind.Action, ActionType.PlanetSwap, HowToPlayTab.Reference, 8)]
        [TestCase(CardKind.Action, ActionType.Bounty, HowToPlayTab.Reference, 9)]
        [TestCase(CardKind.Action, ActionType.GalacticGala, HowToPlayTab.Reference, 10)]
        [TestCase(CardKind.Action, ActionType.WarpJump, HowToPlayTab.Reference, 11)]
        [TestCase(CardKind.Action, ActionType.DoubleTax, HowToPlayTab.Reference, 12)]
        public void EachCardKindAndAction_OpensItsPage_InItsTab(CardKind kind, ActionType? action, HowToPlayTab tab, int page)
        {
            var model = new HowToPlay();
            var cards = Deck.Where(card => card.Kind == kind && card.ActionType == action).ToArray();
            Assert.IsNotEmpty(cards);
            foreach (var card in cards)
            {
                model.GoTo(card);
                Assert.AreEqual(tab, model.Tab, card.Id);
                Assert.AreEqual(page, model.PageNumber, card.Id);
            }
            model.GoTo(new CardDefinition("another-id", kind, 0, actionType: action));
            Assert.AreEqual(tab, model.Tab, "The lookup does not depend on card id.");
            Assert.AreEqual(page, model.PageNumber, "The lookup does not depend on card id.");
        }

        [Test]
        public void EveryPlayableCard_OpensExactlyOneExplanation()
        {
            var model = new HowToPlay();
            Assert.AreEqual(106, Deck.Count);
            foreach (var card in Deck)
            {
                Assert.DoesNotThrow(() => model.GoTo(card), card.Id);
                Assert.Contains(model.Page, model.Pages.ToArray());
            }
        }

        [Test]
        public void MoneyCards_OpenTheirExplanation_RegardlessOfIdOrValue()
        {
            var model = new HowToPlay();
            foreach (var card in Deck.Where(card => card.Kind == CardKind.Money))
            {
                model.GoTo(card);
                Assert.AreEqual(HowToPlayTab.Basics, model.Tab);
                Assert.AreEqual(4, model.PageNumber);
                Assert.AreEqual("Vault & Paying", model.Page.Title);
            }
            model.GoTo(new CardDefinition("another-id", CardKind.Money, 2));
            Assert.AreEqual(4, model.PageNumber);
        }

        [Test]
        public void ItHasTheTwoTabs_InOrder()
        {
            CollectionAssert.AreEqual(new[] { HowToPlayTab.Basics, HowToPlayTab.Reference }, HowToPlay.Tabs);
            CollectionAssert.AreEqual(new[] { "Basics", "Reference" }, HowToPlay.Tabs.Select(HowToPlay.TabName));
        }

        [Test]
        public void Basics_HasTheSixPages_InOrder()
        {
            var basics = new HowToPlay().PagesOf(HowToPlayTab.Basics);

            CollectionAssert.AreEqual(
                new[] { "Goal", "Your Turn", "Planets & Star Systems", "Vault & Paying", "Actions & Tax Levies", "Raise Shields" },
                basics.Select(page => page.Title));
            CollectionAssert.AreEqual(Enumerable.Range(1, 6), basics.Select(page => page.Number));
            Assert.IsTrue(basics.All(page => page.Tab == HowToPlayTab.Basics));
        }

        [Test]
        public void Reference_HoldsTheRest_InOrder()
        {
            var reference = new HowToPlay().PagesOf(HowToPlayTab.Reference);

            CollectionAssert.AreEqual(new[]
            {
                "Three ways to play a card",
                "Dual Planet",
                "Rogue Planet",
                "Moving Wildcard Planets",
                "Space Station & Orbital Colony",
                "System Invasion",
                "Spy Satellite",
                "Planet Swap",
                "Bounty",
                "Galactic Gala",
                "Warp Jump",
                "Double Tax",
                "Running out of cards",
                "Captured Rogue Planets",
            }, reference.Select(page => page.Title));
            CollectionAssert.AreEqual(Enumerable.Range(1, 14), reference.Select(page => page.Number));
            Assert.IsTrue(reference.All(page => page.Tab == HowToPlayTab.Reference));
        }

        [Test]
        public void EveryPage_HasTwoToFivePoints()
        {
            var howToPlay = new HowToPlay();

            foreach (var tab in HowToPlay.Tabs)
            foreach (var page in howToPlay.PagesOf(tab))
                Assert.That(page.Points.Count, Is.InRange(2, 5), $"{tab} page {page.Number} {page.Title}");
        }

        [Test]
        public void ThePointsOfTheBasicsPages_AreTheSpecsText_WordForWord()
        {
            var pages = new HowToPlay().PagesOf(HowToPlayTab.Basics);

            CollectionAssert.AreEqual(new[]
            {
                "Be the first to hold three Complete Systems, each of a different Star System.",
                "A Complete System is a Planet Group with as many Planets as its Star System's size.",
                "You win the moment you reach three, even on another player's turn, for example by receiving a Planet as payment.",
                "Everyone starts with 5 cards. 2 to 5 players.",
            }, pages[0].Points);
            CollectionAssert.AreEqual(new[]
            {
                "Start your turn by drawing 2 cards, or 5 if your hand is empty.",
                "Play up to 3 cards. You may play fewer, or none. Each one goes to your Vault as cash, onto your Table as a Planet, or happens as an action.",
                "End your turn with at most 7 cards in hand: discard the rest.",
                "You can't end your turn while you hold more than 7 cards and still have plays left. Keep playing until your hand is down to 7 or your plays are spent.",
            }, pages[1].Points);
            CollectionAssert.AreEqual(new[]
            {
                "There are ten Star Systems, each with its own colour and size: 2, 3 or 4 Planets.",
                "A Star System's Tax grows with the number of its Planets you hold. You charge it with Tax Levies.",
                "Planets beyond a Star System's size start a second Planet Group.",
            }, pages[2].Points);
            CollectionAssert.AreEqual(new[]
            {
                $"Money cards can only go to your Vault. They come in {Crystals.Format(1)}, {Crystals.Format(2)}, {Crystals.Format(3)}, {Crystals.Format(4)}, {Crystals.Format(5)} and {Crystals.Format(10)}.",
                "Cards in your Vault can't be stolen, but you can pay with them.",
                "When you owe Crystals, you choose what to pay with from your Vault and your Table. Planets and add-ons count at their Cash Value.",
                "No change is given: pay more than you owe and the extra is lost. If everything you have is worth less than the debt, you pay it all and the rest is forgiven. With nothing, you pay nothing.",
                "Planets you receive go to your Table, cash to your Vault. Rogue Planets can never be used to pay.",
            }, pages[3].Points);
            CollectionAssert.AreEqual(new[]
            {
                "An action's effect happens and the card goes to the Played Pile. Each one uses a play.",
                "A Regional Tax Levy: choose one of the two Star Systems printed on it that you hold Planets in. Every opponent pays you that Star System's Tax.",
                "A Universal Tax Levy: choose any Star System you hold Planets in. One opponent you choose pays you its Tax.",
            }, pages[4].Points);
            CollectionAssert.AreEqual(new[]
            {
                "Cancel an action played against you, Tax Levies included.",
                "The player who played it may cancel your Raise Shields with one of their own, and so on back and forth: a Shield Chain.",
                "Answering an action against you uses none of your plays. Restoring your own action on your turn uses one.",
                "Against an action aimed at everyone, each player answers for themselves.",
            }, pages[5].Points);
        }

        [Test]
        public void ThePointsOfTheReferencePages_AreTheOldPagesText_WordForWord()
        {
            var pages = new HowToPlay().PagesOf(HowToPlayTab.Reference);

            CollectionAssert.AreEqual(new[]
            {
                "As cash: put it in your Vault, where it counts at its Cash Value. Money and action cards can be played as cash.",
                "As a Planet: put it on your Table, in its Star System.",
                "As an action: its effect happens and the card goes to the Played Pile.",
                "Every card you play from your hand uses one of your 3 plays.",
            }, pages[0].Points);
            CollectionAssert.AreEqual(new[]
            {
                "Place it in either of the two Star Systems printed on it.",
                "When it changes hands, it stays in the Star System it was in.",
                "On your turn you may move it to its other Star System. Each move uses a play.",
            }, pages[1].Points);
            CollectionAssert.AreEqual(new[]
            {
                "Place it in any Star System where a Planet that is not a Rogue Planet has room for it.",
                "Or lay it on your Table outside every Star System, as an Unassigned Rogue Planet. It demands no Tax.",
                "A Planet whose Planet Group has room can be placed on an Unassigned Rogue Planet, which then joins it. When you receive such a Planet, you are asked.",
                "Its Cash Value is 0: it can't be played as cash or used to pay, and Spy Satellite and Planet Swap can't take it.",
            }, pages[2].Points);
            CollectionAssert.AreEqual(new[]
            {
                "On your turn you may move a Dual Planet or a Rogue Planet on your Table to another Star System it fits, or a Rogue Planet out to unassigned.",
                "Each move uses one of your 3 plays.",
                "A Rogue Planet whose Planet Group loses its other Planets becomes unassigned again.",
            }, pages[3].Points);
            CollectionAssert.AreEqual(new[]
            {
                $"A Space Station goes on a Complete System and raises its Tax by {Crystals.Format(3)}.",
                $"An Orbital Colony goes on a Complete System that has a Space Station and raises its Tax by a further {Crystals.Format(4)}.",
                "Neither goes on Orion or Phoenix.",
                "If the Star System stops being complete, its add-ons move to your Vault as cash.",
            }, pages[4].Points);
            CollectionAssert.AreEqual(new[]
            {
                "Take one of an opponent's Complete Systems, with its add-ons and Rogue Planets.",
                "A Rogue Planet taken this way is captured: it stays in that Star System for good.",
                "Your opponent may answer with Raise Shields.",
            }, pages[5].Points);
            CollectionAssert.AreEqual(new[]
            {
                "Steal one Planet from an opponent's Star System that is not complete.",
                "Rogue Planets can't be stolen.",
                "A stolen Dual Planet stays in the Star System it was in.",
            }, pages[6].Points);
            CollectionAssert.AreEqual(new[]
            {
                "Trade one of your Planets for one of an opponent's.",
                "Theirs must come from a Star System that is not complete.",
                "Yours may come from your own Complete System, which stops being complete, unless it has a Space Station or an Orbital Colony.",
                "Rogue Planets can't be swapped.",
            }, pages[7].Points);
            CollectionAssert.AreEqual(new[]
            {
                $"Choose one player. They pay you {Crystals.Format(5)}.",
                "They may answer with Raise Shields.",
            }, pages[8].Points);
            CollectionAssert.AreEqual(new[]
            {
                $"Every other player pays you {Crystals.Format(2)}.",
                "Each of them may answer with Raise Shields on their own.",
            }, pages[9].Points);
            CollectionAssert.AreEqual(new[]
            {
                "Draw 2 cards.",
                "It uses a play, like any card you play.",
            }, pages[10].Points);
            CollectionAssert.AreEqual(new[]
            {
                "Play it together with a Tax Levy to double the Tax charged. Two Double Tax quadruple it.",
                "It can't be played as an action on its own.",
                "Each card uses a play.",
                "If the Tax Levy is cancelled with Raise Shields, the Double Tax is cancelled with it.",
            }, pages[11].Points);
            CollectionAssert.AreEqual(new[]
            {
                "When the draw pile runs out, the Played Pile is shuffled into a new one.",
                "If the draw pile, the Played Pile and every hand are all empty, the game ends at once.",
                "The player with the most Complete Systems wins; if that is level, the highest Vault value wins.",
                "Players still level on both win together.",
            }, pages[12].Points);
            CollectionAssert.AreEqual(new[]
            {
                "A Rogue Planet taken by System Invasion is captured: it is no longer a wildcard.",
                "It can't be moved, and it stays in its Star System even if its other Planets leave.",
            }, pages[13].Points);
        }

        [Test]
        public void EveryPage_ShowsTheSpecsCards()
        {
            var model = new HowToPlay();

            void Shows(HowToPlayTab tab, int number, params System.Func<CardDefinition, bool>[] cards)
            {
                var shown = model.PagesOf(tab)[number - 1].Cards;
                Assert.AreEqual(cards.Length, shown.Count, $"{tab} page {number} shows {cards.Length} cards.");
                for (var i = 0; i < cards.Length; i++) Assert.IsTrue(cards[i](shown[i]), $"{tab} page {number}, card {i + 1}: {shown[i].Id}");
            }

            bool Planet(CardDefinition card) => card.Kind == CardKind.Planet;
            bool Draco(CardDefinition card) => Planet(card) && card.Systems[0] == StarSystemId.Draco;
            System.Func<CardDefinition, bool> Money(int value) => card => card.Kind == CardKind.Money && card.CashValue == value;
            System.Func<CardDefinition, bool> Action(ActionType type) => card => card.ActionType == type;
            bool Dual(CardDefinition card) => card.Kind == CardKind.DualPlanet;
            bool Rogue(CardDefinition card) => card.Kind == CardKind.RoguePlanet;
            bool Regional(CardDefinition card) => card.Kind == CardKind.RegionalTaxLevy;
            bool Universal(CardDefinition card) => card.Kind == CardKind.UniversalTaxLevy;
            bool AnyMoney(CardDefinition card) => card.Kind == CardKind.Money;

            Shows(HowToPlayTab.Basics, 1, Draco, Draco);
            Shows(HowToPlayTab.Basics, 2, AnyMoney, Planet, Action(ActionType.Bounty));
            Shows(HowToPlayTab.Basics, 3, Planet);
            Shows(HowToPlayTab.Basics, 4, Money(1), Money(5), Money(10));
            Shows(HowToPlayTab.Basics, 5, Regional, Universal);
            Shows(HowToPlayTab.Basics, 6, Action(ActionType.RaiseShields));
            Shows(HowToPlayTab.Reference, 1, AnyMoney, Planet, Action(ActionType.Bounty));
            Shows(HowToPlayTab.Reference, 2, Dual);
            Shows(HowToPlayTab.Reference, 3, Rogue);
            Shows(HowToPlayTab.Reference, 4, Dual, Rogue);
            Shows(HowToPlayTab.Reference, 5, Action(ActionType.SpaceStation), Action(ActionType.OrbitalColony));
            Shows(HowToPlayTab.Reference, 6, Action(ActionType.SystemInvasion));
            Shows(HowToPlayTab.Reference, 7, Action(ActionType.SpySatellite));
            Shows(HowToPlayTab.Reference, 8, Action(ActionType.PlanetSwap));
            Shows(HowToPlayTab.Reference, 9, Action(ActionType.Bounty));
            Shows(HowToPlayTab.Reference, 10, Action(ActionType.GalacticGala));
            Shows(HowToPlayTab.Reference, 11, Action(ActionType.WarpJump));
            Shows(HowToPlayTab.Reference, 12, Action(ActionType.DoubleTax), Regional);
            Shows(HowToPlayTab.Reference, 13);
            Shows(HowToPlayTab.Reference, 14, Rogue);
        }

        [Test]
        public void EveryCardAPageShows_IsInTheDeckTheDeckFactoryBuilds()
        {
            var ids = new HashSet<string>(Deck.Select(card => card.Id));
            var model = new HowToPlay(Deck);

            foreach (var tab in HowToPlay.Tabs)
            foreach (var page in model.PagesOf(tab))
            foreach (var card in page.Cards)
                Assert.IsTrue(ids.Contains(card.Id), $"{tab} page {page.Number} {page.Title} shows {card.Id}, which the deck does not hold.");
        }

        [Test]
        public void APageNamingACardTheDeckLacks_CannotBeBuilt()
        {
            var noBounty = Deck.Where(card => card.ActionType != ActionType.Bounty).ToList();

            Assert.Throws<System.InvalidOperationException>(() => new HowToPlay(noBounty));
        }

        [Test]
        public void ItOpensOnTheFirstBasicsPage_AndTheCounterReadsOneOfSix()
        {
            var howToPlay = new HowToPlay();

            Assert.AreEqual(HowToPlayTab.Basics, howToPlay.Tab);
            Assert.AreEqual(1, howToPlay.PageNumber);
            Assert.AreEqual("Goal", howToPlay.Page.Title);
            Assert.AreEqual(6, howToPlay.PageCount);
            Assert.AreEqual("1 / 6", howToPlay.Counter);
        }

        [Test]
        public void Next_MovesOnePage_AndTheCounterFollows()
        {
            var howToPlay = new HowToPlay();

            howToPlay.Next();
            Assert.AreEqual(2, howToPlay.PageNumber);
            Assert.AreEqual("Your Turn", howToPlay.Page.Title);
            Assert.AreEqual("2 / 6", howToPlay.Counter);

            howToPlay.Next();
            Assert.AreEqual("3 / 6", howToPlay.Counter);
        }

        [Test]
        public void Previous_MovesOnePageBack()
        {
            var howToPlay = new HowToPlay();
            howToPlay.Next();
            howToPlay.Next();

            howToPlay.Previous();

            Assert.AreEqual(2, howToPlay.PageNumber);
        }

        [Test]
        public void Previous_OnTheFirstPage_StaysThere()
        {
            var howToPlay = new HowToPlay();

            howToPlay.Previous();

            Assert.AreEqual(1, howToPlay.PageNumber);
        }

        [Test]
        public void Next_OnTheLastBasicsPage_StaysInBasics()
        {
            var howToPlay = new HowToPlay();
            for (var i = 0; i < 30; i++) howToPlay.Next();

            Assert.AreEqual(HowToPlayTab.Basics, howToPlay.Tab, "Paging never crosses into the other tab.");
            Assert.AreEqual(6, howToPlay.PageNumber);
            Assert.AreEqual("Raise Shields", howToPlay.Page.Title);
            Assert.AreEqual("6 / 6", howToPlay.Counter);
            Assert.IsFalse(howToPlay.HasNext);
            Assert.IsTrue(howToPlay.HasPrevious);
        }

        [Test]
        public void HasPrevious_IsFalseOnlyOnTheFirstPage()
        {
            var howToPlay = new HowToPlay();

            Assert.IsFalse(howToPlay.HasPrevious);
            Assert.IsTrue(howToPlay.HasNext);
        }

        [Test]
        public void SwitchingToReference_OpensItsFirstPage_AndCountsWithinIt()
        {
            var howToPlay = new HowToPlay();
            for (var i = 0; i < 3; i++) howToPlay.Next();

            howToPlay.GoTo(HowToPlayTab.Reference);

            Assert.AreEqual(HowToPlayTab.Reference, howToPlay.Tab);
            Assert.AreEqual(1, howToPlay.PageNumber);
            Assert.AreEqual("Three ways to play a card", howToPlay.Page.Title);
            Assert.AreEqual(14, howToPlay.PageCount);
            Assert.AreEqual("1 / 14", howToPlay.Counter);
        }

        [Test]
        public void ThePagesOfTheCurrentTab_AreWhatPagingTurns()
        {
            var howToPlay = new HowToPlay();
            howToPlay.GoTo(HowToPlayTab.Reference);
            for (var i = 0; i < 30; i++) howToPlay.Next();

            Assert.AreEqual(HowToPlayTab.Reference, howToPlay.Tab);
            Assert.AreEqual(14, howToPlay.PageNumber);
            Assert.AreEqual("Captured Rogue Planets", howToPlay.Page.Title);
            Assert.AreEqual("14 / 14", howToPlay.Counter);
            Assert.IsFalse(howToPlay.HasNext);
            CollectionAssert.AreEqual(howToPlay.PagesOf(HowToPlayTab.Reference), howToPlay.Pages);
        }

        [Test]
        public void SwitchingBackToBasics_OpensItsFirstPage()
        {
            var howToPlay = new HowToPlay();
            howToPlay.GoTo(HowToPlayTab.Reference);
            howToPlay.Next();

            howToPlay.GoTo(HowToPlayTab.Basics);

            Assert.AreEqual(HowToPlayTab.Basics, howToPlay.Tab);
            Assert.AreEqual("1 / 6", howToPlay.Counter);
        }

        [Test]
        public void Restart_ReturnsToTheFirstBasicsPage()
        {
            var howToPlay = new HowToPlay();
            howToPlay.GoTo(HowToPlayTab.Reference);
            howToPlay.Next();

            howToPlay.Restart();

            Assert.AreEqual(HowToPlayTab.Basics, howToPlay.Tab);
            Assert.AreEqual(1, howToPlay.PageNumber);
        }

        [Test]
        public void OnlyThePlanetsAndStarSystemsPage_ShowsTheStarSystemTable()
        {
            var howToPlay = new HowToPlay();

            var withTable = HowToPlay.Tabs.SelectMany(howToPlay.PagesOf).Where(page => page.ShowsStarSystemTable).ToArray();

            Assert.AreEqual(1, withTable.Length);
            Assert.AreEqual(HowToPlayTab.Basics, withTable[0].Tab);
            Assert.AreEqual(3, withTable[0].Number);
        }

        [Test]
        public void TheStarSystemTable_HasAllTenStarSystems_WithTheirSizeAndTax_FromTheirDefinitions()
        {
            var table = HowToPlay.StarSystemTable;

            Assert.AreEqual(10, table.Count);
            for (var i = 0; i < StarSystems.All.Count; i++)
            {
                var system = StarSystems.All[i];
                Assert.AreEqual(system.Id, table[i].Id);
                Assert.AreEqual(system.Name, table[i].Name);
                Assert.AreEqual(system.Size, table[i].Size);
                CollectionAssert.AreEqual(system.TaxTable, table[i].Tax);
            }
        }

        [Test]
        public void TheStarSystemTable_WritesTaxByPlanetsHeld()
        {
            var draco = HowToPlay.StarSystemTable.Single(row => row.Id == StarSystemId.Draco);
            var orion = HowToPlay.StarSystemTable.Single(row => row.Id == StarSystemId.Orion);

            Assert.AreEqual($"{Crystals.Format(3)} / {Crystals.Format(8)}", draco.TaxText);
            Assert.AreEqual($"{Crystals.Format(1)} / {Crystals.Format(2)} / {Crystals.Format(3)} / {Crystals.Format(4)}", orion.TaxText);
        }

        [Test]
        public void NoPage_NamesAnotherCardGame()
        {
            var howToPlay = new HowToPlay();

            foreach (var page in HowToPlay.Tabs.SelectMany(howToPlay.PagesOf))
            foreach (var text in page.Points.Prepend(page.Title))
                StringAssert.DoesNotContain("Monopoly", text);
        }
    }
}
