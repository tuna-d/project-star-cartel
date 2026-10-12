using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;

namespace StarCartel.Tests
{
    /// <summary>
    /// The How to Play model: its six sections and 22 pages with their titles, cards and points, turning pages with Next
    /// and Previous (stopping at the ends), going to a section's first page, the page counter, and the Star Systems & Tax
    /// table.
    /// </summary>
    public class HowToPlayTests
    {
        private static readonly IReadOnlyList<CardDefinition> Deck = DeckFactory.CreateDeck();

        [TestCase(CardKind.Planet, null, 6)]
        [TestCase(CardKind.DualPlanet, null, 7)]
        [TestCase(CardKind.RoguePlanet, null, 8)]
        [TestCase(CardKind.Action, ActionType.SpaceStation, 10)]
        [TestCase(CardKind.Action, ActionType.OrbitalColony, 10)]
        [TestCase(CardKind.Action, ActionType.SystemInvasion, 11)]
        [TestCase(CardKind.Action, ActionType.SpySatellite, 12)]
        [TestCase(CardKind.Action, ActionType.PlanetSwap, 13)]
        [TestCase(CardKind.Action, ActionType.Bounty, 14)]
        [TestCase(CardKind.Action, ActionType.GalacticGala, 15)]
        [TestCase(CardKind.Action, ActionType.WarpJump, 16)]
        [TestCase(CardKind.Action, ActionType.RaiseShields, 17)]
        [TestCase(CardKind.Action, ActionType.DoubleTax, 18)]
        [TestCase(CardKind.RegionalTaxLevy, null, 19)]
        [TestCase(CardKind.UniversalTaxLevy, null, 20)]
        public void EachCardKindAndAction_OpensItsPage(CardKind kind, ActionType? action, int page)
        {
            var model = new HowToPlay();
            var cards = Deck.Where(card => card.Kind == kind && card.ActionType == action).ToArray();
            Assert.IsNotEmpty(cards);
            foreach (var card in cards)
            {
                model.GoTo(card);
                Assert.AreEqual(page, model.PageNumber, card.Id);
            }
            model.GoTo(new CardDefinition("another-id", kind, 0, actionType: action));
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
                Assert.AreEqual(5, model.PageNumber);
                Assert.AreEqual("Money cards", model.Page.Title);
            }
            model.GoTo(new CardDefinition("another-id", CardKind.Money, 2));
            Assert.AreEqual(5, model.PageNumber);
        }

        [Test]
        public void ItHasTheSixSections_InOrder()
        {
            CollectionAssert.AreEqual(
                new[] { HowToPlaySection.Basics, HowToPlaySection.Paying, HowToPlaySection.Planets, HowToPlaySection.Actions, HowToPlaySection.TaxLevies, HowToPlaySection.FinePrint },
                HowToPlay.Sections);
            CollectionAssert.AreEqual(
                new[] { "Basics", "Paying", "Planets", "Actions", "Tax Levies", "Fine print" },
                HowToPlay.Sections.Select(HowToPlay.SectionName));
        }

        [Test]
        public void ItHasTheTwentyTwoPages_InOrder_EachInItsSection()
        {
            var expected = new (HowToPlaySection section, string title)[]
            {
                (HowToPlaySection.Basics, "Goal"),
                (HowToPlaySection.Basics, "Your turn"),
                (HowToPlaySection.Basics, "Three ways to play a card"),
                (HowToPlaySection.Paying, "How paying works"),
                (HowToPlaySection.Paying, "Money cards"),
                (HowToPlaySection.Planets, "Star Systems & Tax"),
                (HowToPlaySection.Planets, "Dual Planet"),
                (HowToPlaySection.Planets, "Rogue Planet"),
                (HowToPlaySection.Planets, "Moving Wildcard Planets"),
                (HowToPlaySection.Planets, "Space Station & Orbital Colony"),
                (HowToPlaySection.Actions, "System Invasion"),
                (HowToPlaySection.Actions, "Spy Satellite"),
                (HowToPlaySection.Actions, "Planet Swap"),
                (HowToPlaySection.Actions, "Bounty"),
                (HowToPlaySection.Actions, "Galactic Gala"),
                (HowToPlaySection.Actions, "Warp Jump"),
                (HowToPlaySection.Actions, "Raise Shields"),
                (HowToPlaySection.Actions, "Double Tax"),
                (HowToPlaySection.TaxLevies, "Regional Tax Levy"),
                (HowToPlaySection.TaxLevies, "Universal Tax Levy"),
                (HowToPlaySection.FinePrint, "Running out of cards"),
                (HowToPlaySection.FinePrint, "Captured Rogue Planets"),
            };
            var howToPlay = new HowToPlay();

            Assert.AreEqual(22, howToPlay.PageCount);
            CollectionAssert.AreEqual(expected, howToPlay.Pages.Select(page => (page.Section, page.Title)));
            CollectionAssert.AreEqual(Enumerable.Range(1, 22), howToPlay.Pages.Select(page => page.Number));
        }

        [Test]
        public void EveryPage_HasTwoToFourPoints()
        {
            var howToPlay = new HowToPlay();

            foreach (var page in howToPlay.Pages)
                Assert.That(page.Points.Count, Is.InRange(2, 4), $"Page {page.Number} {page.Title}");
        }

        [Test]
        public void ThePoints_AreTheSpecsText_WordForWord()
        {
            var pages = new HowToPlay().Pages;

            CollectionAssert.AreEqual(new[]
            {
                "Be the first to hold three Complete Systems, each of a different Star System.",
                "A Complete System is a Planet Group with as many Planets as its Star System's size.",
                "You win the moment you reach three, even on another player's turn, for example by receiving a Planet as payment.",
            }, pages[0].Points);
            CollectionAssert.AreEqual(new[]
            {
                "Everyone starts with 5 cards. 2 to 5 players.",
                "Start your turn by drawing 2 cards, or 5 if your hand is empty.",
                "Play up to 3 cards. You may play fewer, or none.",
                "End your turn with at most 7 cards in hand: discard the rest.",
            }, pages[1].Points);
            CollectionAssert.AreEqual(new[]
            {
                "As cash: put it in your Vault, where it counts at its Cash Value. Money and action cards can be played as cash.",
                "As a Planet: put it on your Table, in its Star System.",
                "As an action: its effect happens and the card goes to the discard pile.",
                "Every card you play from your hand uses one of your 3 plays.",
            }, pages[2].Points);
            CollectionAssert.AreEqual(new[]
            {
                "When you owe Crystals, you choose what to pay with from your Vault and your Table. Planets and add-ons count at their Cash Value.",
                "No change is given: pay more than you owe and the extra is lost.",
                "If everything you have is worth less than the debt, you pay it all and the rest is forgiven. With nothing, you pay nothing.",
                "Planets you receive go to your Table, cash to your Vault. Rogue Planets can never be used to pay.",
            }, pages[3].Points);
            CollectionAssert.AreEqual(new[]
            {
                "Money cards can only go to your Vault.",
                $"They come in {Crystals.Format(1)}, {Crystals.Format(2)}, {Crystals.Format(3)}, {Crystals.Format(4)}, {Crystals.Format(5)} and {Crystals.Format(10)}.",
                "Cards in your Vault can't be stolen, but you can pay with them.",
            }, pages[4].Points);
            CollectionAssert.AreEqual(new[]
            {
                "There are ten Star Systems, each with its own colour and size: 2, 3 or 4 Planets.",
                "A Star System's Tax grows with the number of its Planets you hold. You charge it with Tax Levies.",
                "Planets beyond a Star System's size start a second Planet Group.",
            }, pages[5].Points);
            CollectionAssert.AreEqual(new[]
            {
                "Place it in either of the two Star Systems printed on it.",
                "When it changes hands, it stays in the Star System it was in.",
                "On your turn you may move it to its other Star System. Each move uses a play.",
            }, pages[6].Points);
            CollectionAssert.AreEqual(new[]
            {
                "Place it in any Star System where a Planet that is not a Rogue Planet has room for it.",
                "Or lay it on your Table outside every Star System, as an Unassigned Rogue Planet. It demands no Tax.",
                "A Planet whose Planet Group has room can be placed on an Unassigned Rogue Planet, which then joins it. When you receive such a Planet, you are asked.",
                "Its Cash Value is 0: it can't be played as cash or used to pay, and Spy Satellite and Planet Swap can't take it.",
            }, pages[7].Points);
            CollectionAssert.AreEqual(new[]
            {
                "On your turn you may move a Dual Planet or a Rogue Planet on your Table to another Star System it fits, or a Rogue Planet out to unassigned.",
                "Each move uses one of your 3 plays.",
                "A Rogue Planet whose Planet Group loses its other Planets becomes unassigned again.",
            }, pages[8].Points);
            CollectionAssert.AreEqual(new[]
            {
                $"A Space Station goes on a Complete System and raises its Tax by {Crystals.Format(3)}.",
                $"An Orbital Colony goes on a Complete System that has a Space Station and raises its Tax by a further {Crystals.Format(4)}.",
                "Neither goes on Orion or Phoenix.",
                "If the Star System stops being complete, its add-ons move to your Vault as cash.",
            }, pages[9].Points);
            CollectionAssert.AreEqual(new[]
            {
                "Take one of an opponent's Complete Systems, with its add-ons and Rogue Planets.",
                "A Rogue Planet taken this way is captured: it stays in that Star System for good.",
                "Your opponent may answer with Raise Shields.",
            }, pages[10].Points);
            CollectionAssert.AreEqual(new[]
            {
                "Steal one Planet from an opponent's Star System that is not complete.",
                "Rogue Planets can't be stolen.",
                "A stolen Dual Planet stays in the Star System it was in.",
            }, pages[11].Points);
            CollectionAssert.AreEqual(new[]
            {
                "Trade one of your Planets for one of an opponent's.",
                "Theirs must come from a Star System that is not complete.",
                "Yours may come from your own Complete System, which stops being complete, unless it has a Space Station or an Orbital Colony.",
                "Rogue Planets can't be swapped.",
            }, pages[12].Points);
            CollectionAssert.AreEqual(new[]
            {
                $"Choose one player. They pay you {Crystals.Format(5)}.",
                "They may answer with Raise Shields.",
            }, pages[13].Points);
            CollectionAssert.AreEqual(new[]
            {
                $"Every other player pays you {Crystals.Format(2)}.",
                "Each of them may answer with Raise Shields on their own.",
            }, pages[14].Points);
            CollectionAssert.AreEqual(new[]
            {
                "Draw 2 cards.",
                "It uses a play, like any card you play.",
            }, pages[15].Points);
            CollectionAssert.AreEqual(new[]
            {
                "Cancel an action played against you, Tax Levies included.",
                "The player who played it may cancel your Raise Shields with one of their own, and so on back and forth: a Shield Chain.",
                "Answering an action against you uses none of your plays. Restoring your own action on your turn uses one.",
                "Against an action aimed at everyone, each player answers for themselves.",
            }, pages[16].Points);
            CollectionAssert.AreEqual(new[]
            {
                "Play it together with a Tax Levy to double the Tax charged. Two Double Tax quadruple it.",
                "It can't be played as an action on its own.",
                "Each card uses a play.",
                "If the Tax Levy is cancelled with Raise Shields, the Double Tax is cancelled with it.",
            }, pages[17].Points);
            CollectionAssert.AreEqual(new[]
            {
                "Choose one of the two Star Systems printed on it that you hold Planets in.",
                "Every opponent pays you that Star System's Tax.",
            }, pages[18].Points);
            CollectionAssert.AreEqual(new[]
            {
                "Choose any Star System you hold Planets in.",
                "One opponent you choose pays you its Tax.",
            }, pages[19].Points);
            CollectionAssert.AreEqual(new[]
            {
                "When the draw pile runs out, the discard pile is shuffled into a new one.",
                "If the draw pile, the discard pile and every hand are all empty, the game ends at once.",
                "The player with the most Complete Systems wins; if that is level, the highest Vault value wins.",
                "Players still level on both win together.",
            }, pages[20].Points);
            CollectionAssert.AreEqual(new[]
            {
                "A Rogue Planet taken by System Invasion is captured: it is no longer a wildcard.",
                "It can't be moved, and it stays in its Star System even if its other Planets leave.",
            }, pages[21].Points);
        }

        [Test]
        public void EveryPage_ShowsTheSpecsCards()
        {
            var pages = new HowToPlay().Pages;

            void Shows(int number, params System.Func<CardDefinition, bool>[] cards)
            {
                var shown = pages[number - 1].Cards;
                Assert.AreEqual(cards.Length, shown.Count, $"Page {number} shows {cards.Length} cards.");
                for (var i = 0; i < cards.Length; i++) Assert.IsTrue(cards[i](shown[i]), $"Page {number}, card {i + 1}: {shown[i].Id}");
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

            Shows(1, Draco, Draco);
            Shows(2);
            Shows(3, AnyMoney, Planet, Action(ActionType.Bounty));
            Shows(4, AnyMoney, Planet);
            Shows(5, Money(1), Money(5), Money(10));
            Shows(6, Planet);
            Shows(7, Dual);
            Shows(8, Rogue);
            Shows(9, Dual, Rogue);
            Shows(10, Action(ActionType.SpaceStation), Action(ActionType.OrbitalColony));
            Shows(11, Action(ActionType.SystemInvasion));
            Shows(12, Action(ActionType.SpySatellite));
            Shows(13, Action(ActionType.PlanetSwap));
            Shows(14, Action(ActionType.Bounty));
            Shows(15, Action(ActionType.GalacticGala));
            Shows(16, Action(ActionType.WarpJump));
            Shows(17, Action(ActionType.RaiseShields));
            Shows(18, Action(ActionType.DoubleTax), Regional);
            Shows(19, Regional);
            Shows(20, Universal);
            Shows(21);
            Shows(22, Rogue);
        }

        [Test]
        public void EveryCardAPageShows_IsInTheDeckTheDeckFactoryBuilds()
        {
            var ids = new HashSet<string>(Deck.Select(card => card.Id));

            foreach (var page in new HowToPlay(Deck).Pages)
            foreach (var card in page.Cards)
                Assert.IsTrue(ids.Contains(card.Id), $"Page {page.Number} {page.Title} shows {card.Id}, which the deck does not hold.");
        }

        [Test]
        public void APageNamingACardTheDeckLacks_CannotBeBuilt()
        {
            var noBounty = Deck.Where(card => card.ActionType != ActionType.Bounty).ToList();

            Assert.Throws<System.InvalidOperationException>(() => new HowToPlay(noBounty));
        }

        [Test]
        public void ItOpensOnTheFirstPage_AndTheCounterReadsOneOfTwentyTwo()
        {
            var howToPlay = new HowToPlay();

            Assert.AreEqual(1, howToPlay.PageNumber);
            Assert.AreEqual("Goal", howToPlay.Page.Title);
            Assert.AreEqual(HowToPlaySection.Basics, howToPlay.Section);
            Assert.AreEqual("1 / 22", howToPlay.Counter);
        }

        [Test]
        public void Next_MovesOnePage_AndTheCounterFollows()
        {
            var howToPlay = new HowToPlay();

            howToPlay.Next();
            Assert.AreEqual(2, howToPlay.PageNumber);
            Assert.AreEqual("Your turn", howToPlay.Page.Title);
            Assert.AreEqual("2 / 22", howToPlay.Counter);

            howToPlay.Next();
            Assert.AreEqual("3 / 22", howToPlay.Counter);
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
        public void Next_OnTheLastPage_StaysThere()
        {
            var howToPlay = new HowToPlay();
            for (var i = 0; i < 30; i++) howToPlay.Next();

            Assert.AreEqual(22, howToPlay.PageNumber);
            Assert.AreEqual("Captured Rogue Planets", howToPlay.Page.Title);
            Assert.AreEqual("22 / 22", howToPlay.Counter);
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

        [TestCase(HowToPlaySection.Basics, 1, "Goal")]
        [TestCase(HowToPlaySection.Paying, 4, "How paying works")]
        [TestCase(HowToPlaySection.Planets, 6, "Star Systems & Tax")]
        [TestCase(HowToPlaySection.Actions, 11, "System Invasion")]
        [TestCase(HowToPlaySection.TaxLevies, 19, "Regional Tax Levy")]
        [TestCase(HowToPlaySection.FinePrint, 21, "Running out of cards")]
        public void GoingToASection_OpensItsFirstPage(HowToPlaySection section, int number, string title)
        {
            var howToPlay = new HowToPlay();
            for (var i = 0; i < 7; i++) howToPlay.Next();

            howToPlay.GoTo(section);

            Assert.AreEqual(number, howToPlay.PageNumber);
            Assert.AreEqual(title, howToPlay.Page.Title);
            Assert.AreEqual(section, howToPlay.Section);
        }

        [Test]
        public void TheSection_FollowsThePage()
        {
            var howToPlay = new HowToPlay();
            howToPlay.GoTo(HowToPlaySection.Paying);

            howToPlay.Next();
            Assert.AreEqual(HowToPlaySection.Paying, howToPlay.Section);

            howToPlay.Next();
            Assert.AreEqual(HowToPlaySection.Planets, howToPlay.Section);
        }

        [Test]
        public void Restart_ReturnsToTheFirstPage()
        {
            var howToPlay = new HowToPlay();
            howToPlay.GoTo(HowToPlaySection.Actions);

            howToPlay.Restart();

            Assert.AreEqual(1, howToPlay.PageNumber);
        }

        [Test]
        public void OnlyTheStarSystemsAndTaxPage_ShowsTheStarSystemTable()
        {
            var pages = new HowToPlay().Pages;

            CollectionAssert.AreEqual(new[] { 6 }, pages.Where(page => page.ShowsStarSystemTable).Select(page => page.Number));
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
            foreach (var page in new HowToPlay().Pages)
            foreach (var text in page.Points.Prepend(page.Title))
                StringAssert.DoesNotContain("Monopoly", text);
        }
    }
}
