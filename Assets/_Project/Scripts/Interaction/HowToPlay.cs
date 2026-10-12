using System;
using System.Collections.Generic;
using System.Linq;
using StarCartel.GameCore;

namespace StarCartel.Interaction
{
    /// <summary>The six sections of How to Play, in order.</summary>
    public enum HowToPlaySection
    {
        Basics,
        Paying,
        Planets,
        Actions,
        TaxLevies,
        FinePrint,
    }

    /// <summary>One page of How to Play: its title, the real cards it shows and its points.</summary>
    public sealed class HowToPlayPage
    {
        public HowToPlaySection Section { get; }

        /// <summary>The page's place in How to Play, counted from 1.</summary>
        public int Number { get; }

        public string Title { get; }

        /// <summary>The cards the page shows, taken from the deck; none for a page of text only.</summary>
        public IReadOnlyList<CardDefinition> Cards { get; }

        public IReadOnlyList<string> Points { get; }

        /// <summary>Whether the page also shows every Star System's size and Tax (<see cref="HowToPlay.StarSystemTable"/>).</summary>
        public bool ShowsStarSystemTable { get; }

        internal HowToPlayPage(HowToPlaySection section, int number, string title, IReadOnlyList<CardDefinition> cards, IReadOnlyList<string> points,
            bool showsStarSystemTable)
        {
            Section = section;
            Number = number;
            Title = title;
            Cards = cards;
            Points = points;
            ShowsStarSystemTable = showsStarSystemTable;
        }
    }

    /// <summary>One row of the Star Systems & Tax table: a Star System's size and its Tax by the number of its Planets held.</summary>
    public sealed class StarSystemRow
    {
        public StarSystemId Id { get; }
        public string Name { get; }
        public int Size { get; }

        /// <summary>Tax by Planets held: index 0 is the Tax for one Planet, the last for a Complete System.</summary>
        public IReadOnlyList<int> Tax { get; }

        /// <summary>The Tax written for the table, one amount per Planet count, e.g. <c>3 / 8 Cr</c>.</summary>
        public string TaxText { get; }

        internal StarSystemRow(StarSystemDefinition system)
        {
            Id = system.Id;
            Name = system.Name;
            Size = system.Size;
            Tax = system.TaxTable;
            TaxText = string.Join(" / ", system.TaxTable.Select(Crystals.Format));
        }
    }

    /// <summary>
    /// How to Play: the rules explained page by page with real cards, the digital form of the four rule cards. Holds the six
    /// sections and 22 pages (each with its title, cards and points, written once here), the current page, turning pages
    /// (stopping at the first and last, no wrap-around), going to a section's first page and the page counter. Pages name
    /// their cards by kind, action type or Star System, and the model takes a matching definition from the deck it is
    /// given. Draws nothing: the screen that shows it only draws the current page.
    /// </summary>
    public sealed class HowToPlay
    {
        /// <summary>The sections, in order.</summary>
        public static IReadOnlyList<HowToPlaySection> Sections { get; } = (HowToPlaySection[])Enum.GetValues(typeof(HowToPlaySection));

        /// <summary>Every Star System's size and Tax, read from the Star System definitions, for the Star Systems & Tax page.</summary>
        public static IReadOnlyList<StarSystemRow> StarSystemTable { get; } = StarSystems.All.Select(system => new StarSystemRow(system)).ToArray();

        private int _index;

        public IReadOnlyList<HowToPlayPage> Pages { get; }

        /// <summary>How to Play showing cards from the deck the <see cref="DeckFactory"/> builds, open at the first page.</summary>
        public HowToPlay() : this(DeckFactory.CreateDeck())
        {
        }

        /// <summary>How to Play showing cards from <paramref name="deck"/>, open at the first page.</summary>
        /// <exception cref="InvalidOperationException">A page names a card <paramref name="deck"/> does not hold.</exception>
        public HowToPlay(IReadOnlyList<CardDefinition> deck)
        {
            Pages = Content.Build(deck);
        }

        public HowToPlayPage Page => Pages[_index];

        /// <summary>The current page's number, counted from 1.</summary>
        public int PageNumber => _index + 1;

        public int PageCount => Pages.Count;

        /// <summary>The section the current page belongs to, which the section list highlights.</summary>
        public HowToPlaySection Section => Page.Section;

        /// <summary>The page counter, e.g. <c>3 / 22</c>.</summary>
        public string Counter => $"{PageNumber} / {PageCount}";

        public bool HasPrevious => _index > 0;

        public bool HasNext => _index < Pages.Count - 1;

        /// <summary>Turns to the next page; on the last page it does nothing.</summary>
        public void Next()
        {
            if (HasNext) _index++;
        }

        /// <summary>Turns to the previous page; on the first page it does nothing.</summary>
        public void Previous()
        {
            if (HasPrevious) _index--;
        }

        /// <summary>Opens the first page of <paramref name="section"/>.</summary>
        public void GoTo(HowToPlaySection section)
        {
            for (var i = 0; i < Pages.Count; i++)
            {
                if (Pages[i].Section != section) continue;
                _index = i;
                return;
            }
        }

        /// <summary>Back to the first page, as How to Play opens.</summary>
        public void Restart() => _index = 0;

        /// <summary>Opens the page explaining a card, by kind and action type rather than id.</summary>
        public void GoTo(CardDefinition card) => _index = PageFor(card) - 1;

        private static int PageFor(CardDefinition card)
        {
            if (card == null) throw new ArgumentNullException(nameof(card));
            switch (card.Kind)
            {
                case CardKind.Money: return 5;
                case CardKind.Planet: return 6;
                case CardKind.DualPlanet: return 7;
                case CardKind.RoguePlanet: return 8;
                case CardKind.RegionalTaxLevy: return 19;
                case CardKind.UniversalTaxLevy: return 20;
                case CardKind.Action:
                    switch (card.ActionType)
                    {
                        case ActionType.SpaceStation:
                        case ActionType.OrbitalColony: return 10;
                        case ActionType.SystemInvasion: return 11;
                        case ActionType.SpySatellite: return 12;
                        case ActionType.PlanetSwap: return 13;
                        case ActionType.Bounty: return 14;
                        case ActionType.GalacticGala: return 15;
                        case ActionType.WarpJump: return 16;
                        case ActionType.RaiseShields: return 17;
                        case ActionType.DoubleTax: return 18;
                        default: throw new ArgumentException("The action has no How to Play page.", nameof(card));
                    }
                default: throw new ArgumentException("The card has no How to Play page.", nameof(card));
            }
        }

        public static string SectionName(HowToPlaySection section)
        {
            switch (section)
            {
                case HowToPlaySection.Basics: return "Basics";
                case HowToPlaySection.Paying: return "Paying";
                case HowToPlaySection.Planets: return "Planets";
                case HowToPlaySection.Actions: return "Actions";
                case HowToPlaySection.TaxLevies: return "Tax Levies";
                case HowToPlaySection.FinePrint: return "Fine print";
                default: throw new ArgumentOutOfRangeException(nameof(section), section, null);
            }
        }

        /// <summary>The page text (spec #172, Page text), written once. Amounts use <see cref="Crystals.Format"/>.</summary>
        private static class Content
        {
            /// <summary>A card a page shows, named by what it is rather than by id.</summary>
            private sealed class CardSample
            {
                public readonly string Description;
                public readonly Func<CardDefinition, bool> Matches;

                public CardSample(string description, Func<CardDefinition, bool> matches)
                {
                    Description = description;
                    Matches = matches;
                }
            }

            private sealed class PageText
            {
                public readonly HowToPlaySection Section;
                public readonly string Title;
                public readonly CardSample[] Cards;
                public readonly string[] Points;
                public readonly bool StarSystemTable;

                public PageText(HowToPlaySection section, string title, CardSample[] cards, string[] points, bool starSystemTable = false)
                {
                    Section = section;
                    Title = title;
                    Cards = cards;
                    Points = points;
                    StarSystemTable = starSystemTable;
                }
            }

            private static CardSample Money(int value) => new CardSample($"a {value} Money card", card => card.Kind == CardKind.Money && card.CashValue == value);

            private static CardSample Planet(StarSystemId system) =>
                new CardSample($"a {system} Planet", card => card.Kind == CardKind.Planet && card.Systems.Contains(system));

            private static CardSample Kind(CardKind kind) => new CardSample($"a {kind}", card => card.Kind == kind);

            private static CardSample Action(ActionType type) => new CardSample($"a {type}", card => card.ActionType == type);

            private static CardSample[] Cards(params CardSample[] cards) => cards;

            private static string[] Points(params string[] points) => points;

            private static string Cr(int amount) => Crystals.Format(amount);

            /// <summary>The Planet the pages show where any Planet will do.</summary>
            private static readonly CardSample APlanet = Planet(StarSystemId.Andromeda);

            /// <summary>The Money card the pages show where any Money card will do.</summary>
            private static readonly CardSample AMoneyCard = Money(5);

            private static readonly PageText[] Text =
            {
                new PageText(HowToPlaySection.Basics, "Goal", Cards(Planet(StarSystemId.Draco), Planet(StarSystemId.Draco)), Points(
                    "Be the first to hold three Complete Systems, each of a different Star System.",
                    "A Complete System is a Planet Group with as many Planets as its Star System's size.",
                    "You win the moment you reach three, even on another player's turn, for example by receiving a Planet as payment.")),
                new PageText(HowToPlaySection.Basics, "Your turn", Cards(), Points(
                    "Everyone starts with 5 cards. 2 to 5 players.",
                    "Start your turn by drawing 2 cards, or 5 if your hand is empty.",
                    "Play up to 3 cards. You may play fewer, or none.",
                    "End your turn with at most 7 cards in hand: discard the rest.")),
                new PageText(HowToPlaySection.Basics, "Three ways to play a card", Cards(AMoneyCard, APlanet, Action(ActionType.Bounty)), Points(
                    "As cash: put it in your Vault, where it counts at its Cash Value. Money and action cards can be played as cash.",
                    "As a Planet: put it on your Table, in its Star System.",
                    "As an action: its effect happens and the card goes to the discard pile.",
                    "Every card you play from your hand uses one of your 3 plays.")),

                new PageText(HowToPlaySection.Paying, "How paying works", Cards(AMoneyCard, APlanet), Points(
                    "When you owe Crystals, you choose what to pay with from your Vault and your Table. Planets and add-ons count at their Cash Value.",
                    "No change is given: pay more than you owe and the extra is lost.",
                    "If everything you have is worth less than the debt, you pay it all and the rest is forgiven. With nothing, you pay nothing.",
                    "Planets you receive go to your Table, cash to your Vault. Rogue Planets can never be used to pay.")),
                new PageText(HowToPlaySection.Paying, "Money cards", Cards(Money(1), Money(5), Money(10)), Points(
                    "Money cards can only go to your Vault.",
                    $"They come in {Cr(1)}, {Cr(2)}, {Cr(3)}, {Cr(4)}, {Cr(5)} and {Cr(10)}.",
                    "Cards in your Vault can't be stolen, but you can pay with them.")),

                new PageText(HowToPlaySection.Planets, "Star Systems & Tax", Cards(APlanet), Points(
                    "There are ten Star Systems, each with its own colour and size: 2, 3 or 4 Planets.",
                    "A Star System's Tax grows with the number of its Planets you hold. You charge it with Tax Levies.",
                    "Planets beyond a Star System's size start a second Planet Group."), starSystemTable: true),
                new PageText(HowToPlaySection.Planets, "Dual Planet", Cards(Kind(CardKind.DualPlanet)), Points(
                    "Place it in either of the two Star Systems printed on it.",
                    "When it changes hands, it stays in the Star System it was in.",
                    "On your turn you may move it to its other Star System. Each move uses a play.")),
                new PageText(HowToPlaySection.Planets, "Rogue Planet", Cards(Kind(CardKind.RoguePlanet)), Points(
                    "Place it in any Star System where a Planet that is not a Rogue Planet has room for it.",
                    "Or lay it on your Table outside every Star System, as an Unassigned Rogue Planet. It demands no Tax.",
                    "A Planet whose Planet Group has room can be placed on an Unassigned Rogue Planet, which then joins it. When you receive such a Planet, you are asked.",
                    "Its Cash Value is 0: it can't be played as cash or used to pay, and Spy Satellite and Planet Swap can't take it.")),
                new PageText(HowToPlaySection.Planets, "Moving Wildcard Planets", Cards(Kind(CardKind.DualPlanet), Kind(CardKind.RoguePlanet)), Points(
                    "On your turn you may move a Dual Planet or a Rogue Planet on your Table to another Star System it fits, or a Rogue Planet out to unassigned.",
                    "Each move uses one of your 3 plays.",
                    "A Rogue Planet whose Planet Group loses its other Planets becomes unassigned again.")),
                new PageText(HowToPlaySection.Planets, "Space Station & Orbital Colony", Cards(Action(ActionType.SpaceStation), Action(ActionType.OrbitalColony)), Points(
                    $"A Space Station goes on a Complete System and raises its Tax by {Cr(3)}.",
                    $"An Orbital Colony goes on a Complete System that has a Space Station and raises its Tax by a further {Cr(4)}.",
                    "Neither goes on Orion or Phoenix.",
                    "If the Star System stops being complete, its add-ons move to your Vault as cash.")),

                new PageText(HowToPlaySection.Actions, "System Invasion", Cards(Action(ActionType.SystemInvasion)), Points(
                    "Take one of an opponent's Complete Systems, with its add-ons and Rogue Planets.",
                    "A Rogue Planet taken this way is captured: it stays in that Star System for good.",
                    "Your opponent may answer with Raise Shields.")),
                new PageText(HowToPlaySection.Actions, "Spy Satellite", Cards(Action(ActionType.SpySatellite)), Points(
                    "Steal one Planet from an opponent's Star System that is not complete.",
                    "Rogue Planets can't be stolen.",
                    "A stolen Dual Planet stays in the Star System it was in.")),
                new PageText(HowToPlaySection.Actions, "Planet Swap", Cards(Action(ActionType.PlanetSwap)), Points(
                    "Trade one of your Planets for one of an opponent's.",
                    "Theirs must come from a Star System that is not complete.",
                    "Yours may come from your own Complete System, which stops being complete, unless it has a Space Station or an Orbital Colony.",
                    "Rogue Planets can't be swapped.")),
                new PageText(HowToPlaySection.Actions, "Bounty", Cards(Action(ActionType.Bounty)), Points(
                    $"Choose one player. They pay you {Cr(5)}.",
                    "They may answer with Raise Shields.")),
                new PageText(HowToPlaySection.Actions, "Galactic Gala", Cards(Action(ActionType.GalacticGala)), Points(
                    $"Every other player pays you {Cr(2)}.",
                    "Each of them may answer with Raise Shields on their own.")),
                new PageText(HowToPlaySection.Actions, "Warp Jump", Cards(Action(ActionType.WarpJump)), Points(
                    "Draw 2 cards.",
                    "It uses a play, like any card you play.")),
                new PageText(HowToPlaySection.Actions, "Raise Shields", Cards(Action(ActionType.RaiseShields)), Points(
                    "Cancel an action played against you, Tax Levies included.",
                    "The player who played it may cancel your Raise Shields with one of their own, and so on back and forth: a Shield Chain.",
                    "Answering an action against you uses none of your plays. Restoring your own action on your turn uses one.",
                    "Against an action aimed at everyone, each player answers for themselves.")),
                new PageText(HowToPlaySection.Actions, "Double Tax", Cards(Action(ActionType.DoubleTax), Kind(CardKind.RegionalTaxLevy)), Points(
                    "Play it together with a Tax Levy to double the Tax charged. Two Double Tax quadruple it.",
                    "It can't be played as an action on its own.",
                    "Each card uses a play.",
                    "If the Tax Levy is cancelled with Raise Shields, the Double Tax is cancelled with it.")),

                new PageText(HowToPlaySection.TaxLevies, "Regional Tax Levy", Cards(Kind(CardKind.RegionalTaxLevy)), Points(
                    "Choose one of the two Star Systems printed on it that you hold Planets in.",
                    "Every opponent pays you that Star System's Tax.")),
                new PageText(HowToPlaySection.TaxLevies, "Universal Tax Levy", Cards(Kind(CardKind.UniversalTaxLevy)), Points(
                    "Choose any Star System you hold Planets in.",
                    "One opponent you choose pays you its Tax.")),

                new PageText(HowToPlaySection.FinePrint, "Running out of cards", Cards(), Points(
                    "When the draw pile runs out, the discard pile is shuffled into a new one.",
                    "If the draw pile, the discard pile and every hand are all empty, the game ends at once.",
                    "The player with the most Complete Systems wins; if that is level, the highest Vault value wins.",
                    "Players still level on both win together.")),
                new PageText(HowToPlaySection.FinePrint, "Captured Rogue Planets", Cards(Kind(CardKind.RoguePlanet)), Points(
                    "A Rogue Planet taken by System Invasion is captured: it is no longer a wildcard.",
                    "It can't be moved, and it stays in its Star System even if its other Planets leave.")),
            };

            public static IReadOnlyList<HowToPlayPage> Build(IReadOnlyList<CardDefinition> deck)
            {
                var pages = new HowToPlayPage[Text.Length];
                for (var i = 0; i < Text.Length; i++)
                {
                    var text = Text[i];
                    var cards = text.Cards.Select(sample => Pick(deck, sample, text.Title)).ToArray();
                    pages[i] = new HowToPlayPage(text.Section, i + 1, text.Title, cards, text.Points, text.StarSystemTable);
                }
                return pages;
            }

            private static CardDefinition Pick(IReadOnlyList<CardDefinition> deck, CardSample sample, string title)
            {
                foreach (var card in deck)
                    if (sample.Matches(card)) return card;
                throw new InvalidOperationException($"The How to Play page \"{title}\" shows {sample.Description}, which the deck does not hold.");
            }
        }
    }
}
