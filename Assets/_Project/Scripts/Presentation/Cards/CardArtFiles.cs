using System;
using System.Collections.Generic;
using System.Linq;
using StarCartel.GameCore;

namespace StarCartel.Presentation
{
    /// <summary>
    /// Where each card's illustration files lie (docs/art/visual-prompt-book.md, section 5): a name match on the Card
    /// Definition id, so the art can arrive one file at a time.
    /// </summary>
    public static class CardArtFiles
    {
        public const string Root = "Assets/_Project/Art/Cards/Illustrations";

        /// <summary>
        /// The illustration files of <paramref name="definition"/>, first to second: its own for a Planet, Rogue Planet,
        /// Universal Tax Levy or action card; both Star Systems' for a Dual Planet; none for money or a Regional Tax Levy.
        /// </summary>
        public static IReadOnlyList<string> For(CardDefinition definition)
        {
            switch (definition.Kind)
            {
                case CardKind.Money:
                case CardKind.RegionalTaxLevy:
                    return Array.Empty<string>();
                case CardKind.Planet:
                case CardKind.DualPlanet:
                    return definition.Systems.Select(SystemFile).ToArray();
                case CardKind.RoguePlanet:
                case CardKind.UniversalTaxLevy:
                    return new[] { $"{Root}/Special/{definition.Id}.png" };
                default:
                    return new[] { $"{Root}/Actions/{definition.Id}.png" };
            }
        }

        /// <summary>
        /// The dedicated illustration of a Dual Planet (<c>Duals/dual.a-b.png</c>, named after its Card Definition id), or null for
        /// any other card. When the file exists it is used instead of blending the two Star Systems' illustrations.
        /// </summary>
        public static string DualFile(CardDefinition definition) =>
            definition.Kind == CardKind.DualPlanet ? $"{Root}/Duals/{definition.Id}.png" : null;

        private static string SystemFile(StarSystemId system) => $"{Root}/Systems/planet.{system.ToString().ToLowerInvariant()}.png";
    }
}
