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

        /// <summary>Plates brighter than this take dark ink, darker ones light ink.</summary>
        public const float DarkInkAbove = 0.25f;

        /// <summary>The relative luminance of <paramref name="colour"/> (sRGB, ignoring alpha): 0 black, 1 white.</summary>
        public static float Luminance(Color colour)
        {
            float Linear(float c) => c <= 0.03928f ? c / 12.92f : Mathf.Pow((c + 0.055f) / 1.055f, 2.4f);
            return 0.2126f * Linear(colour.r) + 0.7152f * Linear(colour.g) + 0.0722f * Linear(colour.b);
        }

        /// <summary>The ink for text on a plate of <paramref name="plate"/>: dark on a light colour, light on a dark one.</summary>
        public static Color InkFor(Color plate) => InkFor(new[] { plate });

        /// <summary>
        /// The ink for text across a plate of several colours: judged by their mean luminance, each as it shows over the
        /// card face (a faded colour is mostly the dark face).
        /// </summary>
        public static Color InkFor(IReadOnlyList<Color> plate)
        {
            if (plate.Count == 0) return Text;
            var luminance = 0f;
            foreach (var colour in plate)
                luminance += Luminance(Color.Lerp(Surface, colour, colour.a));
            return luminance / plate.Count > DarkInkAbove ? Background : Text;
        }

        /// <summary>How far a Crystal chip's light colour (its rim and Cut Gem) is mixed from the value colour toward white.</summary>
        public const float ChipLightMix = 0.4f;

        /// <summary>How far a Crystal chip's disc is mixed from the value colour toward the card's dark face.</summary>
        public const float ChipDiscMix = 0.35f;

        /// <summary>The light colour of a Crystal chip of <paramref name="value"/>: its rim and the Cut Gem.</summary>
        public static Color ChipLight(Color value) => Color.Lerp(value, Color.white, ChipLightMix);

        /// <summary>The disc of a Crystal chip of <paramref name="value"/>: the value colour darkened toward the card's face.</summary>
        public static Color ChipDisc(Color value) => Color.Lerp(value, Background, ChipDiscMix);

        public static Color Hex(string hex)
        {
            if (!ColorUtility.TryParseHtmlString(hex, out var colour))
                throw new System.ArgumentException($"Not a colour: {hex}", nameof(hex));
            return colour;
        }
    }
}
