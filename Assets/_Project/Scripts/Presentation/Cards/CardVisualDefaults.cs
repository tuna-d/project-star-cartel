using System;
using System.Collections.Generic;
using System.Linq;
using StarCartel.GameCore;
using StarCartel.Interaction;
using UnityEngine;

namespace StarCartel.Presentation
{
    /// <summary>What a card shows before anyone edits its visual asset: name, rule texts, colours, category.</summary>
    public readonly struct CardVisualContent
    {
        public string DisplayName { get; }
        public string RuleText { get; }
        public string FullRuleText { get; }
        public CardColours Colours { get; }
        public string CategoryLabel { get; }

        public Color ThemeColour => Colours.Theme;

        public CardVisualContent(string displayName, string ruleText, string fullRuleText, CardColours colours, string categoryLabel)
        {
            DisplayName = displayName;
            RuleText = ruleText;
            FullRuleText = fullRuleText;
            Colours = colours;
            CategoryLabel = categoryLabel;
        }
    }

    /// <summary>One row of a Star System's Tax table as a card shows it.</summary>
    public readonly struct TaxTableRow
    {
        /// <summary>How many Planets the row is for.</summary>
        public int Count { get; }

        public string Planets { get; }
        public string Tax { get; }

        /// <summary>Whether this many Planets make a Complete System.</summary>
        public bool Complete { get; }

        public TaxTableRow(int count, string planets, string tax, bool complete)
        {
            Count = count;
            Planets = planets;
            Tax = tax;
            Complete = complete;
        }
    }

    /// <summary>
    /// The default English content of every card kind, drafted from docs/rules.md. The visual assets are generated from
    /// it and may then be edited; this only describes cards, the rules themselves live in GameCore.
    /// </summary>
    public static class CardVisualDefaults
    {
        private const string OrAsCash = " Or play into your Vault as cash.";

        /// <summary>Each Card Definition of the deck once, in deck order.</summary>
        public static IReadOnlyList<CardDefinition> DistinctDefinitions()
        {
            var seen = new HashSet<string>();
            var distinct = new List<CardDefinition>();
            foreach (var definition in DeckFactory.CreateDeck())
                if (seen.Add(definition.Id)) distinct.Add(definition);
            return distinct;
        }

        /// <summary>A Crystal amount, number first (see <see cref="Interaction.Crystals.Format"/>).</summary>
        public static string Crystals(int amount) => Interaction.Crystals.Format(amount);

        public static CardVisualContent For(CardDefinition definition)
        {
            switch (definition.Kind)
            {
                case CardKind.Money:
                    return new CardVisualContent(
                        definition.CashValue == 1 ? "1 Crystal" : $"{definition.CashValue} Crystals",
                        "Play into your Vault.",
                        $"Play into your Vault as cash worth {Crystals(definition.CashValue)}, then use it to pay what you owe.",
                        TopBanded(CardPalette.Crystal),
                        "Crystals");
                case CardKind.Planet:
                    return PlanetContent(definition);
                case CardKind.DualPlanet:
                    return DualPlanetContent(definition);
                case CardKind.RoguePlanet:
                    return new CardVisualContent(
                        "Rogue Planet",
                        "Place in any Star System. Can't be used to pay.",
                        "Place in any Star System. On your turn you may move it to another Star System, using a play. " +
                        "It has no Cash Value: it can't go into your Vault or be used to pay.",
                        new CardColours(CardPalette.RoguePlanet, CardPalette.AllSystemColours, NoColours),
                        "Rogue Planet");
                case CardKind.RegionalTaxLevy:
                    return RegionalTaxLevyContent(definition);
                case CardKind.UniversalTaxLevy:
                    return new CardVisualContent(
                        "Universal Tax Levy",
                        "One opponent pays you the Tax of any Star System you own.",
                        "Choose any Star System you own and one opponent. They pay you that system's current Tax. " +
                        "Play a Double Tax with it to double the amount." + OrAsCash,
                        new CardColours(CardPalette.TaxLevy, NoColours, CardPalette.AllSystemColours),
                        "Tax Levy");
                case CardKind.Action:
                    return ActionContent(definition);
                default:
                    throw new ArgumentOutOfRangeException(nameof(definition), definition.Kind, null);
            }
        }

        /// <summary>The Star Systems whose Tax tables a zoomed card shows: a Planet's own, both of a Dual Planet's.</summary>
        public static IReadOnlyList<StarSystemId> TaxTableSystems(CardDefinition definition) =>
            definition.Kind == CardKind.Planet || definition.Kind == CardKind.DualPlanet
                ? definition.Systems
                : Array.Empty<StarSystemId>();

        public static IReadOnlyList<TaxTableRow> TaxTable(StarSystemDefinition system)
        {
            var rows = new TaxTableRow[system.Size];
            for (var planets = 1; planets <= system.Size; planets++)
            {
                var label = planets == 1 ? "1 Planet" : $"{planets} Planets";
                rows[planets - 1] = new TaxTableRow(planets, label, Crystals(system.GetTax(planets)), planets == system.Size);
            }
            return rows;
        }

        private static CardVisualContent PlanetContent(CardDefinition definition)
        {
            var system = StarSystems.Get(definition.Systems[0]);
            var full = $"Place in {system.Name}. {system.Size} Planets make it a Complete System.";
            if (!system.AllowsAddOns) full += " Space Stations and Orbital Colonies can't be placed on it.";
            return new CardVisualContent(
                system.Name,
                $"{system.Size} Planets complete {system.Name}.",
                full,
                TopBanded(CardPalette.SystemColour(system.Id)),
                "Planet");
        }

        private static CardVisualContent DualPlanetContent(CardDefinition definition)
        {
            var a = StarSystems.Get(definition.Systems[0]).Name;
            var b = StarSystems.Get(definition.Systems[1]).Name;
            return new CardVisualContent(
                $"{a} / {b}",
                $"Place in {a} or {b}.",
                $"Place in {a} or {b}. On your turn you may move it to the other Star System, using a play.",
                new CardColours(CardPalette.SystemColour(definition.Systems[0]), SystemColours(definition), NoColours),
                "Dual Planet");
        }

        private static CardVisualContent RegionalTaxLevyContent(CardDefinition definition)
        {
            var a = StarSystems.Get(definition.Systems[0]).Name;
            var b = StarSystems.Get(definition.Systems[1]).Name;
            return new CardVisualContent(
                "Regional Tax Levy",
                $"Every opponent pays you the Tax of your {a} or {b}.",
                $"Choose {a} or {b}. Every opponent pays you that system's current Tax. " +
                "Play a Double Tax with it to double the amount." + OrAsCash,
                new CardColours(CardPalette.TaxLevy, NoColours, SystemColours(definition)),
                "Tax Levy");
        }

        private static CardVisualContent ActionContent(CardDefinition definition)
        {
            switch (definition.ActionType)
            {
                case ActionType.SystemInvasion:
                    return Action(definition.ActionType.Value, "System Invasion",
                        "Take an opponent's Complete System.",
                        "Take a Complete System from an opponent, together with its Space Station and Orbital Colony.");
                case ActionType.SpySatellite:
                    return Action(definition.ActionType.Value, "Spy Satellite",
                        "Steal a Planet from a system that isn't complete.",
                        "Steal one Planet from an opponent's Star System that is not complete.");
                case ActionType.PlanetSwap:
                    return Action(definition.ActionType.Value, "Planet Swap",
                        "Swap a Planet; yours may come from a Complete System.",
                        "Trade one of your Planets for one of an opponent's Planets. Yours may come from a Complete System without an add-on; theirs may not.");
                case ActionType.Bounty:
                    return Action(definition.ActionType.Value, "Bounty",
                        $"One player pays you {Crystals(CoreInfo.BountyAmount)}.",
                        $"Choose a player. They pay you {Crystals(CoreInfo.BountyAmount)}.");
                case ActionType.GalacticGala:
                    return Action(definition.ActionType.Value, "Galactic Gala",
                        $"Every other player pays you {Crystals(CoreInfo.GalacticGalaAmount)}.",
                        $"Every other player pays you {Crystals(CoreInfo.GalacticGalaAmount)}.");
                case ActionType.DoubleTax:
                    return Action(definition.ActionType.Value, "Double Tax",
                        "Play with a Tax Levy to double it.",
                        "Play together with a Tax Levy to double the Tax it charges; two Double Taxes quadruple it. " +
                        "Can't be played on its own.");
                case ActionType.SpaceStation:
                    return Action(definition.ActionType.Value, "Space Station",
                        $"+{Crystals(CoreInfo.SpaceStationTax)} Tax on a Complete System, not {SystemsWithoutAddOns()}.",
                        $"Place on one of your Complete Systems to raise its Tax by {Crystals(CoreInfo.SpaceStationTax)}. " +
                        $"Not on {SystemsWithoutAddOns()}.");
                case ActionType.OrbitalColony:
                    return Action(definition.ActionType.Value, "Orbital Colony",
                        $"+{Crystals(CoreInfo.OrbitalColonyTax)} Tax on a system with a Space Station.",
                        $"Place on one of your Complete Systems that has a Space Station to raise its Tax by a further {Crystals(CoreInfo.OrbitalColonyTax)}.");
                case ActionType.RaiseShields:
                    return Action(definition.ActionType.Value, "Raise Shields",
                        "Cancel an action played against you.",
                        "Cancel an action played against you, Tax Levies included (with their Double Tax). Another Raise " +
                        "Shields cancels this one and restores the action. Played on someone else's turn it doesn't use one " +
                        "of your plays; played on your own turn it does.");
                case ActionType.WarpJump:
                    return Action(definition.ActionType.Value, "Warp Jump",
                        $"Draw {CoreInfo.CardsDrawnByWarpJump} cards.",
                        $"Draw {CoreInfo.CardsDrawnByWarpJump} cards.");
                default:
                    throw new ArgumentOutOfRangeException(nameof(definition), definition.ActionType, null);
            }
        }

        /// <summary>The Star Systems add-ons can't be placed on, e.g. "Orion or Phoenix".</summary>
        private static string SystemsWithoutAddOns()
        {
            var names = new List<string>();
            foreach (var system in StarSystems.All)
                if (!system.AllowsAddOns) names.Add(system.Name);
            return string.Join(" or ", names);
        }

        /// <summary>The edited text, or the default when it was left empty.</summary>
        public static string OrDefault(string edited, string fallback) => string.IsNullOrEmpty(edited) ? fallback : edited;

        /// <summary>
        /// An action card in its family's colour, with a name plate in it unless it is one of the full-colour cards.
        /// </summary>
        private static CardVisualContent Action(ActionType type, string name, string ruleText, string fullRuleText)
        {
            var family = FamilyColour(type);
            var colours = CardFace.IsFullColour(type) ? new CardColours(family, NoColours, NoColours) : TopBanded(family);
            return new CardVisualContent(name, ruleText, fullRuleText + OrAsCash, colours, "Action");
        }

        /// <summary>An action card's family colour: attacks red, utilities grey, Raise Shields teal.</summary>
        public static Color FamilyColour(ActionType type)
        {
            switch (type)
            {
                case ActionType.RaiseShields:
                    return CardPalette.Shield;
                case ActionType.WarpJump:
                case ActionType.SpaceStation:
                case ActionType.OrbitalColony:
                    return CardPalette.Utility;
                default:
                    return CardPalette.Attack;
            }
        }

        private static readonly Color[] NoColours = new Color[0];

        /// <summary>Themed in <paramref name="colour"/>, with a name plate in it too.</summary>
        private static CardColours TopBanded(Color colour) => new CardColours(colour, new[] { colour }, NoColours);

        private static Color[] SystemColours(CardDefinition definition) =>
            definition.Systems.Select(CardPalette.SystemColour).ToArray();
    }
}
