using System;
using System.Collections.Generic;
using System.Linq;
using StarCartel.GameCore;
using UnityEngine;

namespace StarCartel.Presentation
{
    /// <summary>The colours a card visual asset keeps: its theme, its name plate's colours (<c>TopBand</c> in the saved assets) and a Tax Levy's ribbon.</summary>
    public readonly struct CardColours
    {
        /// <summary>The card's frame colour: its Star System, Cash Value, Tax Levy or action family colour.</summary>
        public Color Theme { get; }

        /// <summary>The name plate's colours: a Planet's Star Systems, an action's family colour.</summary>
        public IReadOnlyList<Color> TopBand { get; }

        /// <summary>The ribbon across the bottom: a Tax Levy's Star Systems.</summary>
        public IReadOnlyList<Color> Ribbon { get; }

        public CardColours(Color theme, IReadOnlyList<Color> topBand, IReadOnlyList<Color> ribbon)
        {
            Theme = theme;
            TopBand = topBand ?? Array.Empty<Color>();
            Ribbon = ribbon ?? Array.Empty<Color>();
        }
    }

    /// <summary>The card families, each laid out its own way.</summary>
    public enum CardLayout
    {
        Money,
        Planet,
        RoguePlanet,
        TaxLevy,

        /// <summary>A dark card with a name plate and an icon in its family colour.</summary>
        Action,

        /// <summary>A card filled with its family colour, with a large emblem and an inner frame.</summary>
        FullColourAction,
    }

    /// <summary>The icon a card shows; every action card has its own, the Tax Levies share one.</summary>
    public enum CardIcon
    {
        None,
        TaxLevy,
        SystemInvasion,
        SpySatellite,
        PlanetSwap,
        Bounty,
        GalacticGala,
        DoubleTax,
        SpaceStation,
        OrbitalColony,
        RaiseShields,
        WarpJump,
        FacetedCrystal,
    }

    /// <summary>The kind of illustration a card family wants across its top, above the name plate.</summary>
    public enum CardArtKind
    {
        /// <summary>No illustration: Crystal chips.</summary>
        None,

        /// <summary>One illustration, the card's own.</summary>
        Single,

        /// <summary>A Dual Planet: its two Star Systems' illustrations blended.</summary>
        Blend,

        /// <summary>A Regional Tax Levy: its two Star Systems' illustrations cut diagonally.</summary>
        Split,
    }

    /// <summary>Whether a Rogue Planet on a Table is still a wildcard, lies unassigned, or was captured.</summary>
    public enum RoguePlanetState
    {
        Wildcard,
        Unassigned,
        Captured,
    }

    /// <summary>Where a card lies, as far as it changes a Wildcard Planet's look.</summary>
    public readonly struct CardPlacement : IEquatable<CardPlacement>
    {
        public RoguePlanetState RoguePlanet { get; }

        /// <summary>The Star System a placed Wildcard Planet belongs to.</summary>
        public StarSystemId System { get; }

        public bool IsInPlanetGroup { get; }

        private CardPlacement(RoguePlanetState roguePlanet, StarSystemId system, bool isInPlanetGroup = false)
        {
            RoguePlanet = roguePlanet;
            System = system;
            IsInPlanetGroup = isInPlanetGroup;
        }

        public bool Equals(CardPlacement other) =>
            RoguePlanet == other.RoguePlanet && System == other.System && IsInPlanetGroup == other.IsInPlanetGroup;

        public override bool Equals(object other) => other is CardPlacement placement && Equals(placement);

        public override int GetHashCode() => ((int)RoguePlanet * 397 + (int)System) * 2 + (IsInPlanetGroup ? 1 : 0);

        public static CardPlacement Unassigned => new CardPlacement(RoguePlanetState.Unassigned, default);

        public static CardPlacement CapturedIn(StarSystemId system) => new CardPlacement(RoguePlanetState.Captured, system, true);

        public static CardPlacement WildcardIn(StarSystemId system) => new CardPlacement(RoguePlanetState.Wildcard, system, true);

        /// <summary>
        /// Where <paramref name="card"/> of <paramref name="group"/> lies: captured when System Invasion took it, otherwise
        /// a wildcard in its Star System.
        /// </summary>
        public static CardPlacement In(PlanetGroup group, Card card) =>
            group.CapturedRoguePlanets.Contains(card) ? CapturedIn(group.System) : WildcardIn(group.System);
    }

    /// <summary>
    /// How one card is drawn: its layout, colours, icon, Tax tables and label, worked out from its Card Definition, the
    /// colours of its visual asset and where it lies. Holds no rules; <see cref="CardView"/> draws it.
    /// </summary>
    public sealed class CardFace
    {
        public CardLayout Layout { get; private set; }
        public Color FrameColour { get; private set; }
        public Color FaceColour { get; private set; }
        public Color TextColour { get; private set; }
        public IReadOnlyList<Color> TopBand { get; private set; }

        /// <summary>
        /// The colours of the name plate under the illustration: a Planet's Star System, a Dual Planet's two (left is the first),
        /// a Rogue Planet's rainbow, an action's family colour, a Tax Levy's amber. Empty for a Crystal chip, which has no plate.
        /// </summary>
        public IReadOnlyList<Color> PlateColours { get; private set; }

        /// <summary>The plate is one rainbow gradient across its full width: a Rogue Planet that is a wildcard, not yet in any Star System.</summary>
        public bool PlateRainbow { get; private set; }

        /// <summary>The plate is cut in two halves, one per Star System: a Dual Planet.</summary>
        public bool PlateSplit { get; private set; }

        /// <summary>The ink of the name, chosen by the plate's brightness: one per half of a split plate, otherwise one.</summary>
        public IReadOnlyList<Color> PlateInks { get; private set; }

        /// <summary>
        /// The plate's solid colour segments, left to right, each an equal share of its width: none for a Crystal chip (no plate) and
        /// for a plate that is all rainbow. A rainbow share (<see cref="PlateEndsInRainbow"/>) follows them.
        /// </summary>
        public IReadOnlyList<Color> PlateSegments => PlateRainbow ? Array.Empty<Color>() : PlateColours;

        /// <summary>The plate's last share is a rainbow gradient: all of it for a wildcard Rogue Planet, the right half for a placed one.</summary>
        public bool PlateEndsInRainbow => HasRogueStripe || PlateRainbow;

        /// <summary>The ink of the name's <paramref name="part"/> (0, or 1 on a split plate): the card's own ink when the name lies on the face, the plate's otherwise.</summary>
        public Color NameInk(int part, bool onFace) => onFace ? TextColour : PlateInks[Math.Min(part, PlateInks.Count - 1)];

        /// <summary>The plate's right half is a rainbow gradient; the left half shows its Star System (a placed Rogue Planet).</summary>
        public bool HasRogueStripe { get; private set; }
        public IReadOnlyList<Color> Ribbon { get; private set; }
        public CardIcon Icon { get; private set; }
        public Color IconColour { get; private set; }

        /// <summary>The icon is the card's large emblem rather than a small icon.</summary>
        public bool LargeIcon { get; private set; }

        /// <summary>A thin frame inside the card's edge, on the full-colour cards.</summary>
        public bool InnerFrame { get; private set; }

        /// <summary>The illustration the card family wants; <see cref="ResolveArt"/> says what is left of it when art is missing.</summary>
        public CardArtKind Art { get; private set; }

        /// <summary>A Regional Tax Levy shows a Tax emblem in the middle of its split art.</summary>
        public bool TaxEmblemOverArt { get; private set; }

        /// <summary>Money is a Crystal chip: a dark face with a diagonal sheen, a frame line and a casino-style chip in the value colour, numbers only.</summary>
        public bool CrystalChip { get; private set; }

        /// <summary>The colour of a money card's border, sheen, chip and corner numbers.</summary>
        public Color ChipColour { get; private set; }

        /// <summary>The chip's light colour (its rim and Cut Gem) and its disc, worked out from <see cref="ChipColour"/>.</summary>
        public Color ChipLight => CardPalette.ChipLight(ChipColour);
        public Color ChipDisc => CardPalette.ChipDisc(ChipColour);

        /// <summary>The Star Systems whose Tax tables the card prints: a Planet's own, both of a Dual Planet's.</summary>
        public IReadOnlyList<StarSystemId> TaxTables { get; private set; }

        /// <summary>The label at the bottom: the card's category, or a Rogue Planet's state.</summary>
        public string Label { get; private set; }
        public Color LabelColour { get; private set; }

        /// <summary>System Invasion and Raise Shields stand out as full-colour cards.</summary>
        public static bool IsFullColour(ActionType type) => type == ActionType.SystemInvasion || type == ActionType.RaiseShields;

        public static CardFace For(CardDefinition definition, CardColours colours, CardPlacement placement = default)
        {
            var face = new CardFace
            {
                Layout = LayoutOf(definition),
                FrameColour = colours.Theme,
                FaceColour = CardPalette.Surface,
                TextColour = CardPalette.Text,
                TopBand = colours.TopBand,
                Ribbon = colours.Ribbon,
                Icon = IconOf(definition),
                IconColour = colours.Theme,
                TaxTables = CardVisualDefaults.TaxTableSystems(definition),
                Label = CardVisualDefaults.For(definition).CategoryLabel,
                LabelColour = CardPalette.TextMuted,
            };

            face.Art = ArtOf(definition);
            face.TaxEmblemOverArt = definition.Kind == CardKind.RegionalTaxLevy;

            switch (face.Layout)
            {
                case CardLayout.Money:
                    face.CrystalChip = true;
                    face.FaceColour = CardPalette.Background;
                    face.ChipColour = face.FrameColour = CardPalette.ValueColour(definition.CashValue);
                    break;
                case CardLayout.Planet:
                    if (definition.Kind == CardKind.DualPlanet && placement.IsInPlanetGroup)
                        face.FrameColour = CardPalette.SystemColour(placement.System);
                    break;
                case CardLayout.Action:
                    face.FaceColour = CardPalette.Background;
                    break;
                case CardLayout.FullColourAction:
                    face.FaceColour = colours.Theme;
                    face.TextColour = face.IconColour = face.LabelColour = CardPalette.Background;
                    face.FrameColour = CardPalette.Background;
                    face.LargeIcon = face.InnerFrame = true;
                    break;
                case CardLayout.RoguePlanet:
                    PlaceRoguePlanet(face, placement);
                    break;
            }
            face.PlateRainbow = definition.Kind == CardKind.RoguePlanet && placement.RoguePlanet == RoguePlanetState.Wildcard && !placement.IsInPlanetGroup;
            face.PlateSplit = definition.Kind == CardKind.DualPlanet && face.TopBand.Count == 2;
            face.PlateColours = face.CrystalChip ? Array.Empty<Color>() : face.TopBand.Count > 0 ? face.TopBand : new[] { colours.Theme };
            // A placed Rogue Planet's plate is half its system, half rainbow; the rainbow is bright, so the ink is dark.
            face.PlateInks = face.PlateSplit ? face.PlateColours.Select(CardPalette.InkFor).ToArray()
                : face.HasRogueStripe ? new[] { CardPalette.Background }
                : new[] { CardPalette.InkFor(face.PlateColours) };
            return face;
        }

        private static void PlaceRoguePlanet(CardFace face, CardPlacement placement)
        {
            switch (placement.RoguePlanet)
            {
                case RoguePlanetState.Wildcard when placement.IsInPlanetGroup:
                    face.TopBand = new[] { CardPalette.SystemColour(placement.System) };
                    face.HasRogueStripe = true;
                    break;
                case RoguePlanetState.Unassigned:
                    // Belongs to no Star System yet: a muted frame, its plate colours faded.
                    face.FrameColour = CardPalette.TextMuted;
                    face.TopBand = face.TopBand.Select(c => CardPalette.WithAlpha(c, 0.3f)).ToArray();
                    face.Label = "Unassigned";
                    break;
                case RoguePlanetState.Captured:
                    // No longer a wildcard: only its Star System's colour is left.
                    var colour = CardPalette.SystemColour(placement.System);
                    face.FrameColour = colour;
                    face.TopBand = new[] { colour };
                    face.Label = "Captured";
                    face.LabelColour = colour;
                    break;
            }
        }

        public static CardArtKind ArtOf(CardDefinition definition)
        {
            switch (definition.Kind)
            {
                case CardKind.Money: return CardArtKind.None;
                case CardKind.DualPlanet: return CardArtKind.Blend;
                case CardKind.RegionalTaxLevy: return CardArtKind.Split;
                default: return CardArtKind.Single;
            }
        }

        /// <summary>
        /// The art a card can show when only some of its illustrations exist: Blend and Split need both, one alone is
        /// shown as a single illustration, none leaves the card with today's icon.
        /// </summary>
        public static CardArtKind ResolveArt(CardArtKind wanted, bool hasFirst, bool hasSecond)
        {
            if (wanted == CardArtKind.None || !hasFirst) return CardArtKind.None;
            if (wanted == CardArtKind.Single || !hasSecond) return CardArtKind.Single;
            return wanted;
        }

        public static CardLayout LayoutOf(CardDefinition definition)
        {
            switch (definition.Kind)
            {
                case CardKind.Money: return CardLayout.Money;
                case CardKind.Planet:
                case CardKind.DualPlanet: return CardLayout.Planet;
                case CardKind.RoguePlanet: return CardLayout.RoguePlanet;
                case CardKind.RegionalTaxLevy:
                case CardKind.UniversalTaxLevy: return CardLayout.TaxLevy;
                default:
                    return IsFullColour(definition.ActionType.Value) ? CardLayout.FullColourAction : CardLayout.Action;
            }
        }

        public static CardIcon IconOf(CardDefinition definition)
        {
            switch (definition.Kind)
            {
                case CardKind.Money:
                    return CardIcon.FacetedCrystal;
                case CardKind.RegionalTaxLevy:
                case CardKind.UniversalTaxLevy:
                    return CardIcon.TaxLevy;
                case CardKind.Action:
                    switch (definition.ActionType.Value)
                    {
                        case ActionType.SystemInvasion: return CardIcon.SystemInvasion;
                        case ActionType.SpySatellite: return CardIcon.SpySatellite;
                        case ActionType.PlanetSwap: return CardIcon.PlanetSwap;
                        case ActionType.Bounty: return CardIcon.Bounty;
                        case ActionType.GalacticGala: return CardIcon.GalacticGala;
                        case ActionType.DoubleTax: return CardIcon.DoubleTax;
                        case ActionType.SpaceStation: return CardIcon.SpaceStation;
                        case ActionType.OrbitalColony: return CardIcon.OrbitalColony;
                        case ActionType.RaiseShields: return CardIcon.RaiseShields;
                        case ActionType.WarpJump: return CardIcon.WarpJump;
                        default: throw new ArgumentOutOfRangeException(nameof(definition), definition.ActionType, null);
                    }
                default:
                    return CardIcon.None;
            }
        }
    }
}
