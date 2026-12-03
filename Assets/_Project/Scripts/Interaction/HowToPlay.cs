using System;
using System.Collections.Generic;
using System.Linq;
using StarCartel.GameCore;

namespace StarCartel.Interaction
{
    /// <summary>The two tabs of How to Play: Basics (enough to play) and Reference (everything else).</summary>
    public enum HowToPlayTab
    {
        Basics,
        Reference,
    }

    /// <summary>One page of How to Play: its title, the real cards it shows and its points.</summary>
    public sealed class HowToPlayPage
    {
        public HowToPlayTab Tab { get; }

        /// <summary>The page's place in its tab, counted from 1.</summary>
        public int Number { get; }

        public string Title { get; }

        /// <summary>The cards the page shows, taken from the deck; none for a page of text only.</summary>
        public IReadOnlyList<CardDefinition> Cards { get; }

        public IReadOnlyList<string> Points { get; }

        /// <summary>Whether the page also shows every Star System's size and Tax (<see cref="HowToPlay.StarSystemTable"/>).</summary>
        public bool ShowsStarSystemTable { get; }

        internal HowToPlayPage(HowToPlayTab tab, int number, string title, IReadOnlyList<CardDefinition> cards, IReadOnlyList<string> points,
            bool showsStarSystemTable)
        {
            Tab = tab;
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
    /// How to Play: the rules explained page by page with real cards, the digital form of the four rule cards. Holds two
    /// tabs, Basics (six pages that are enough to play) and Reference (everything else), each page with its title, cards
    /// and points written once here, the current tab and page, turning pages within the tab (stopping at the first and
    /// last, no wrap-around), switching tabs and the per-tab page counter. Pages name their cards by kind, action type or
    /// Star System, and the model takes a matching definition from the deck it is given. Draws nothing: the screen that
    /// shows it only draws the current page.
    /// </summary>
    public sealed class HowToPlay
    {
        /// <summary>The tabs, in order.</summary>
        public static IReadOnlyList<HowToPlayTab> Tabs { get; } = (HowToPlayTab[])Enum.GetValues(typeof(HowToPlayTab));

        /// <summary>Every Star System's size and Tax, read from the Star System definitions, for the Planets & Star Systems page.</summary>
        public static IReadOnlyList<StarSystemRow> StarSystemTable { get; } = StarSystems.All.Select(system => new StarSystemRow(system)).ToArray();

        private readonly IReadOnlyDictionary<HowToPlayTab, IReadOnlyList<HowToPlayPage>> _pages;
        private HowToPlayTab _tab;
        private int _index;

        /// <summary>How to Play showing cards from the deck the <see cref="DeckFactory"/> builds, open at the first Basics page.</summary>
        public HowToPlay() : this(DeckFactory.CreateDeck())
        {
        }

        /// <summary>How to Play showing cards from <paramref name="deck"/>, open at the first Basics page.</summary>
        /// <exception cref="InvalidOperationException">A page names a card <paramref name="deck"/> does not hold.</exception>
        public HowToPlay(IReadOnlyList<CardDefinition> deck)
        {
            _pages = Content.Build(deck);
        }

        /// <summary>The tab that is open.</summary>
        public HowToPlayTab Tab => _tab;

        /// <summary>The pages of the tab that is open.</summary>
        public IReadOnlyList<HowToPlayPage> Pages => _pages[_tab];

        /// <summary>The pages of <paramref name="tab"/>, in order.</summary>
        public IReadOnlyList<HowToPlayPage> PagesOf(HowToPlayTab tab) => _pages[tab];

        public HowToPlayPage Page => Pages[_index];

        /// <summary>The current page's number within its tab, counted from 1.</summary>
        public int PageNumber => _index + 1;

        /// <summary>How many pages the open tab has.</summary>
        public int PageCount => Pages.Count;

        /// <summary>The page counter within the open tab, e.g. <c>3 / 6</c>.</summary>
        public string Counter => $"{PageNumber} / {PageCount}";

        public bool HasPrevious => _index > 0;

        public bool HasNext => _index < Pages.Count - 1;

        /// <summary>Turns to the next page of the tab; on its last page it does nothing.</summary>
        public void Next()
        {
            if (HasNext) _index++;
        }

        /// <summary>Turns to the previous page of the tab; on its first page it does nothing.</summary>
        public void Previous()
        {
            if (HasPrevious) _index--;
        }

        /// <summary>Opens the first page of <paramref name="tab"/>.</summary>
        public void GoTo(HowToPlayTab tab)
        {
            _tab = tab;
            _index = 0;
        }

        /// <summary>Back to the first Basics page, as How to Play opens.</summary>
        public void Restart() => GoTo(HowToPlayTab.Basics);

        /// <summary>Opens the page explaining a card, in the tab it belongs to, by kind and action type rather than id.</summary>
        public void GoTo(CardDefinition card)
        {
            var (tab, number) = PageFor(card);
            _tab = tab;
            _index = number - 1;
        }

        private static (HowToPlayTab Tab, int Number) PageFor(CardDefinition card)
        {
            if (card == null) throw new ArgumentNullException(nameof(card));
            switch (card.Kind)
            {
                case CardKind.Planet: return (HowToPlayTab.Basics, 3);
                case CardKind.Money: return (HowToPlayTab.Basics, 4);
                case CardKind.RegionalTaxLevy:
                case CardKind.UniversalTaxLevy: return (HowToPlayTab.Basics, 5);
                case CardKind.DualPlanet: return (HowToPlayTab.Reference, 2);
                case CardKind.RoguePlanet: return (HowToPlayTab.Reference, 3);
                case CardKind.Action:
                    switch (card.ActionType)
                    {
                        case ActionType.RaiseShields: return (HowToPlayTab.Basics, 6);
                        case ActionType.SpaceStation:
                        case ActionType.OrbitalColony: return (HowToPlayTab.Reference, 5);
                        case ActionType.SystemInvasion: return (HowToPlayTab.Reference, 6);
                        case ActionType.SpySatellite: return (HowToPlayTab.Reference, 7);
                        case ActionType.PlanetSwap: return (HowToPlayTab.Reference, 8);
                        case ActionType.Bounty: return (HowToPlayTab.Reference, 9);
                        case ActionType.GalacticGala: return (HowToPlayTab.Reference, 10);
                        case ActionType.WarpJump: return (HowToPlayTab.Reference, 11);
                        case ActionType.DoubleTax: return (HowToPlayTab.Reference, 12);
                        default: throw new ArgumentException("The action has no How to Play page.", nameof(card));
                    }
                default: throw new ArgumentException("The card has no How to Play page.", nameof(card));
            }
        }

        public static string TabName(HowToPlayTab tab)
        {
            switch (tab)
            {
                case HowToPlayTab.Basics: return "Basics";
                case HowToPlayTab.Reference: return "Reference";
                default: throw new ArgumentOutOfRangeException(nameof(tab), tab, null);
            }
        }

        /// <summary>The page text (spec #451, How to Play), written once. Amounts use <see cref="Crystals.Format"/>.</summary>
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
                public readonly HowToPlayTab Tab;
                public readonly string Title;
                public readonly CardSample[] Cards;
                public readonly string[] Points;
                public readonly bool StarSystemTable;

                public PageText(HowToPlayTab tab, string title, CardSample[] cards, string[] points, bool starSystemTable = false)
                {
                    Tab = tab;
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
                // Basics: six pages, enough to play.
                new PageText(HowToPlayTab.Basics, "Goal", Cards(Planet(StarSystemId.Draco), Planet(StarSystemId.Draco)), Points(
                    "Be the first to hold three Complete Systems, each of a different Star System.",
                    "A Complete System is a Planet Group with as many Planets as its Star System's size.",
                    "You win the moment you reach three, even on another player's turn, for example by receiving a Planet as payment.",
                    "Everyone starts with 5 cards. 2 to 5 players.")),
                new PageText(HowToPlayTab.Basics, "Your Turn", Cards(AMoneyCard, APlanet, Action(ActionType.Bounty)), Points(
                    "Start your turn by drawing 2 cards, or 5 if your hand is empty.",
                    "Play up to 3 cards. You may play fewer, or none. Each one goes to your Vault as cash, onto your Table as a Planet, or happens as an action.",
                    "End your turn with at most 7 cards in hand: discard the rest.",
                    "You can't end your turn while you hold more than 7 cards and still have plays left. Keep playing until your hand is down to 7 or your plays are spent.")),
                new PageText(HowToPlayTab.Basics, "Planets & Star Systems", Cards(APlanet), Points(
                    "There are ten Star Systems, each with its own colour and size: 2, 3 or 4 Planets.",
                    "A Star System's Tax grows with the number of its Planets you hold. You charge it with Tax Levies.",
                    "Planets beyond a Star System's size start a second Planet Group."), starSystemTable: true),
                new PageText(HowToPlayTab.Basics, "Vault & Paying", Cards(Money(1), Money(5), Money(10)), Points(
                    $"Money cards can only go to your Vault. They come in {Cr(1)}, {Cr(2)}, {Cr(3)}, {Cr(4)}, {Cr(5)} and {Cr(10)}.",
                    "Cards in your Vault can't be stolen, but you can pay with them.",
                    "When you owe Crystals, you choose what to pay with from your Vault and your Table. Planets and add-ons count at their Cash Value.",
                    "No change is given: pay more than you owe and the extra is lost. If everything you have is worth less than the debt, you pay it all and the rest is forgiven. With nothing, you pay nothing.",
                    "Planets you receive go to your Table, cash to your Vault. Rogue Planets can never be used to pay.")),
                new PageText(HowToPlayTab.Basics, "Actions & Tax Levies", Cards(Kind(CardKind.RegionalTaxLevy), Kind(CardKind.UniversalTaxLevy)), Points(
                    "An action's effect happens and the card goes to the Played Pile. Each one uses a play.",
                    "A Regional Tax Levy: choose one of the two Star Systems printed on it that you hold Planets in. Every opponent pays you that Star System's Tax.",
                    "A Universal Tax Levy: choose any Star System you hold Planets in. One opponent you choose pays you its Tax.")),
                new PageText(HowToPlayTab.Basics, "Raise Shields", Cards(Action(ActionType.RaiseShields)), Points(
                    "Cancel an action played against you, Tax Levies included.",
                    "The player who played it may cancel your Raise Shields with one of their own, and so on back and forth: a Shield Chain.",
                    "Answering an action against you uses none of your plays. Restoring your own action on your turn uses one.",
                    "Against an action aimed at everyone, each player answers for themselves.")),

                // Reference: the house rules for Dual and Rogue Planets, add-ons, the other actions and the fine print.
                new PageText(HowToPlayTab.Reference, "Three ways to play a card", Cards(AMoneyCard, APlanet, Action(ActionType.Bounty)), Points(
                    "As cash: put it in your Vault, where it counts at its Cash Value. Money and action cards can be played as cash.",
                    "As a Planet: put it on your Table, in its Star System.",
                    "As an action: its effect happens and the card goes to the Played Pile.",
                    "Every card you play from your hand uses one of your 3 plays.")),
                new PageText(HowToPlayTab.Reference, "Dual Planet", Cards(Kind(CardKind.DualPlanet)), Points(
                    "Place it in either of the two Star Systems printed on it.",
                    "When it changes hands, it stays in the Star System it was in.",
                    "On your turn you may move it to its other Star System. Each move uses a play.")),
                new PageText(HowToPlayTab.Reference, "Rogue Planet", Cards(Kind(CardKind.RoguePlanet)), Points(
                    "Place it in any Star System where a Planet that is not a Rogue Planet has room for it.",
                    "Or lay it on your Table outside every Star System, as an Unassigned Rogue Planet. It demands no Tax.",
                    "A Planet whose Planet Group has room can be placed on an Unassigned Rogue Planet, which then joins it. When you receive such a Planet, you are asked.",
                    "Its Cash Value is 0: it can't be played as cash or used to pay, and Spy Satellite and Planet Swap can't take it.")),
                new PageText(HowToPlayTab.Reference, "Moving Wildcard Planets", Cards(Kind(CardKind.DualPlanet), Kind(CardKind.RoguePlanet)), Points(
                    "On your turn you may move a Dual Planet or a Rogue Planet on your Table to another Star System it fits, or a Rogue Planet out to unassigned.",
                    "Each move uses one of your 3 plays.",
                    "A Rogue Planet whose Planet Group loses its other Planets becomes unassigned again.")),
                new PageText(HowToPlayTab.Reference, "Space Station & Orbital Colony", Cards(Action(ActionType.SpaceStation), Action(ActionType.OrbitalColony)), Points(
                    $"A Space Station goes on a Complete System and raises its Tax by {Cr(3)}.",
                    $"An Orbital Colony goes on a Complete System that has a Space Station and raises its Tax by a further {Cr(4)}.",
                    "Neither goes on Orion or Phoenix.",
                    "If the Star System stops being complete, its add-ons move to your Vault as cash.")),
                new PageText(HowToPlayTab.Reference, "System Invasion", Cards(Action(ActionType.SystemInvasion)), Points(
                    "Take one of an opponent's Complete Systems, with its add-ons and Rogue Planets.",
                    "A Rogue Planet taken this way is captured: it stays in that Star System for good.",
                    "Your opponent may answer with Raise Shields.")),
                new PageText(HowToPlayTab.Reference, "Spy Satellite", Cards(Action(ActionType.SpySatellite)), Points(
                    "Steal one Planet from an opponent's Star System that is not complete.",
                    "Rogue Planets can't be stolen.",
                    "A stolen Dual Planet stays in the Star System it was in.")),
                new PageText(HowToPlayTab.Reference, "Planet Swap", Cards(Action(ActionType.PlanetSwap)), Points(
                    "Trade one of your Planets for one of an opponent's.",
                    "Theirs must come from a Star System that is not complete.",
                    "Yours may come from your own Complete System, which stops being complete, unless it has a Space Station or an Orbital Colony.",
                    "Rogue Planets can't be swapped.")),
                new PageText(HowToPlayTab.Reference, "Bounty", Cards(Action(ActionType.Bounty)), Points(
                    $"Choose one player. They pay you {Cr(5)}.",
                    "They may answer with Raise Shields.")),
                new PageText(HowToPlayTab.Reference, "Galactic Gala", Cards(Action(ActionType.GalacticGala)), Points(
                    $"Every other player pays you {Cr(2)}.",
                    "Each of them may answer with Raise Shields on their own.")),
                new PageText(HowToPlayTab.Reference, "Warp Jump", Cards(Action(ActionType.WarpJump)), Points(
                    "Draw 2 cards.",
                    "It uses a play, like any card you play.")),
                new PageText(HowToPlayTab.Reference, "Double Tax", Cards(Action(ActionType.DoubleTax), Kind(CardKind.RegionalTaxLevy)), Points(
                    "Play it together with a Tax Levy to double the Tax charged. Two Double Tax quadruple it.",
                    "It can't be played as an action on its own.",
                    "Each card uses a play.",
                    "If the Tax Levy is cancelled with Raise Shields, the Double Tax is cancelled with it.")),
                new PageText(HowToPlayTab.Reference, "Running out of cards", Cards(), Points(
                    "When the draw pile runs out, the Played Pile is shuffled into a new one.",
                    "If the draw pile, the Played Pile and every hand are all empty, the game ends at once.",
                    "The player with the most Complete Systems wins; if that is level, the highest Vault value wins.",
                    "Players still level on both win together.")),
                new PageText(HowToPlayTab.Reference, "Captured Rogue Planets", Cards(Kind(CardKind.RoguePlanet)), Points(
                    "A Rogue Planet taken by System Invasion is captured: it is no longer a wildcard.",
                    "It can't be moved, and it stays in its Star System even if its other Planets leave.")),
            };

            public static IReadOnlyDictionary<HowToPlayTab, IReadOnlyList<HowToPlayPage>> Build(IReadOnlyList<CardDefinition> deck)
            {
                var pages = new Dictionary<HowToPlayTab, IReadOnlyList<HowToPlayPage>>();
                foreach (var tab in Tabs)
                {
                    var texts = Text.Where(text => text.Tab == tab).ToArray();
                    var built = new HowToPlayPage[texts.Length];
                    for (var i = 0; i < texts.Length; i++)
                    {
                        var text = texts[i];
                        var cards = text.Cards.Select(sample => Pick(deck, sample, text.Title)).ToArray();
                        built[i] = new HowToPlayPage(tab, i + 1, text.Title, cards, text.Points, text.StarSystemTable);
                    }
                    pages[tab] = built;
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
