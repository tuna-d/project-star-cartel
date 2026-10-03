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

        /// <summary>Action card families: attacks red, utilities grey, Raise Shields the accent teal.</summary>
        public static readonly Color Attack = Hex("#FF3B47");
        public static readonly Color Utility = Hex("#6B7A99");
        public static readonly Color Shield = Accent;

        /// <summary>Crystal gold: putting a card in the Vault, set apart from the plays in the accent teal.</summary>
        public static readonly Color Crystal = Hex("#F2C14E");

        private static readonly Color[] SystemColours =
        {
            Hex("#F1F4FA"), // Orion
            Hex("#2ECC71"), // Andromeda
            Hex("#D63AF9"), // Cassiopeia
            Hex("#FFD43B"), // Centaurus
            Hex("#FF8C2B"), // Pegasus
            Hex("#FF7EB6"), // Aquila
            Hex("#4CC9F0"), // Cygnus
            Hex("#4361EE"), // Draco
            Hex("#A0683A"), // Lyra
            Hex("#B5E61D"), // Phoenix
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

        /// <summary>Every Star System's colour, in Star System order.</summary>
        public static IReadOnlyList<Color> AllSystemColours => SystemColours;

        /// <summary>The Cash Value badge colour; values the rules give no colour fall back to the text colour.</summary>
        public static Color ValueColour(int cashValue) => ValueColours.TryGetValue(cashValue, out var colour) ? colour : Text;

        /// <summary><paramref name="colour"/> made see-through to <paramref name="alpha"/>.</summary>
        public static Color WithAlpha(Color colour, float alpha) => new Color(colour.r, colour.g, colour.b, alpha);

        public static Color Hex(string hex)
        {
            if (!ColorUtility.TryParseHtmlString(hex, out var colour))
                throw new System.ArgumentException($"Not a colour: {hex}", nameof(hex));
            return colour;
        }
    }
}
