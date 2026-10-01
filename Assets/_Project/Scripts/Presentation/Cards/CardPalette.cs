using System.Collections.Generic;
using StarCartel.GameCore;
using UnityEngine;

namespace StarCartel.Presentation
{
    /// <summary>The game's colours: UI colours from CLAUDE.md, Star System and Cash Value colours from docs/rules.md.</summary>
    public static class CardPalette
    {
        public static readonly Color Background = Hex("#0A0E1A");
        public static readonly Color Surface = Hex("#121A30");
        public static readonly Color SurfaceRaised = Hex("#1A2440");
        public static readonly Color Accent = Hex("#2FE6C4");
        public static readonly Color Text = Hex("#EEF1FB");
        public static readonly Color TextMuted = Hex("#8A93AD");

        /// <summary>Category colours for cards that belong to no Star System.</summary>
        public static readonly Color RoguePlanet = Hex("#EEF1FB");
        public static readonly Color TaxLevy = Hex("#FFB547");
        public static readonly Color Action = Hex("#FF6F59");

        private static readonly Color[] SystemColours =
        {
            Hex("#B9C6DE"), // Orion
            Hex("#2FBD76"), // Andromeda
            Hex("#E2445C"), // Cassiopeia
            Hex("#EEC24D"), // Centaurus
            Hex("#EF8A4C"), // Pegasus
            Hex("#CF5CAD"), // Aquila
            Hex("#63C9F2"), // Cygnus
            Hex("#3A4BB0"), // Draco
            Hex("#A3713F"), // Lyra
            Hex("#6FA39A"), // Phoenix
        };

        private static readonly Dictionary<int, Color> ValueColours = new Dictionary<int, Color>
        {
            { 1, Hex("#9FE8FF") },
            { 2, Hex("#2FE6C4") },
            { 3, Hex("#5FD36A") },
            { 4, Hex("#8C7BFF") },
            { 5, Hex("#E257C8") },
            { 10, Hex("#F2C14E") },
        };

        public static Color SystemColour(StarSystemId system) => SystemColours[(int)system];

        /// <summary>The Cash Value badge colour; values the rules give no colour fall back to the text colour.</summary>
        public static Color ValueColour(int cashValue) => ValueColours.TryGetValue(cashValue, out var colour) ? colour : Text;

        /// <summary><paramref name="colour"/> made see-through to <paramref name="alpha"/>.</summary>
        public static Color WithAlpha(Color colour, float alpha) => new Color(colour.r, colour.g, colour.b, alpha);

        /// <summary>
        /// The colour bands across the top of a card: the card's Star Systems, every Star System for a card that fits
        /// or charges any of them, otherwise the card's <paramref name="themeColour"/>.
        /// </summary>
        public static IReadOnlyList<Color> BandColours(CardDefinition definition, Color themeColour)
        {
            if (definition.Kind == CardKind.RoguePlanet || definition.Kind == CardKind.UniversalTaxLevy)
                return SystemColours;

            if (definition.Systems.Count > 0)
            {
                var bands = new Color[definition.Systems.Count];
                for (var i = 0; i < bands.Length; i++) bands[i] = SystemColour(definition.Systems[i]);
                return bands;
            }

            return new[] { themeColour };
        }

        public static Color Hex(string hex)
        {
            if (!ColorUtility.TryParseHtmlString(hex, out var colour))
                throw new System.ArgumentException($"Not a colour: {hex}", nameof(hex));
            return colour;
        }
    }
}
