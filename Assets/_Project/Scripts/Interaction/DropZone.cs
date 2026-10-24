using System;
using StarCartel.GameCore;

namespace StarCartel.Interaction
{
    /// <summary>What kind of place on the game screen a <see cref="DropZone"/> is.</summary>
    public enum DropZoneKind
    {
        /// <summary>The viewer's Vault.</summary>
        Vault,

        /// <summary>Anywhere on the viewer's Table, not on a particular Planet Group.</summary>
        Table,

        /// <summary>One Planet Group of the viewer's Table.</summary>
        PlanetGroup,

        /// <summary>One of the viewer's Unassigned Rogue Planets.</summary>
        UnassignedRoguePlanet,

        /// <summary>The discard pile.</summary>
        DiscardPile,

        /// <summary>The viewer's row of the open Payment Ledger, where cards are dropped to pay with them.</summary>
        PaymentArea,
    }

    /// <summary>
    /// A place on the game screen where a dragged card can be let go to act on it (see <c>GLOSSARY.md</c>). A value: two
    /// Drop Zones are equal when they name the same place. The hand is not one; dropping a card back inside it only
    /// changes the Hand order. Make one with <see cref="Vault"/>, <see cref="Table"/>, <see cref="DiscardPile"/>,
    /// <see cref="PaymentArea"/>, <see cref="OfPlanetGroup"/> or <see cref="OfUnassignedRoguePlanet"/>.
    /// </summary>
    public readonly struct DropZone : IEquatable<DropZone>
    {
        public static readonly DropZone Vault = new DropZone(DropZoneKind.Vault, default, 0, 0);
        public static readonly DropZone Table = new DropZone(DropZoneKind.Table, default, 0, 0);
        public static readonly DropZone DiscardPile = new DropZone(DropZoneKind.DiscardPile, default, 0, 0);
        public static readonly DropZone PaymentArea = new DropZone(DropZoneKind.PaymentArea, default, 0, 0);

        public DropZoneKind Kind { get; }

        /// <summary>The Star System of a <see cref="DropZoneKind.PlanetGroup"/>; meaningless for any other kind.</summary>
        public StarSystemId System { get; }

        /// <summary>
        /// Which of the Planet Groups of <see cref="System"/> on the Table a <see cref="DropZoneKind.PlanetGroup"/> is,
        /// counting from 0 in Table order (<see cref="TableGroup.NumberOf"/> less one); 0 for any other kind.
        /// </summary>
        public int GroupIndex { get; }

        /// <summary>The instance id of the Unassigned Rogue Planet of a <see cref="DropZoneKind.UnassignedRoguePlanet"/>; 0 for any other kind.</summary>
        public int CardId { get; }

        private DropZone(DropZoneKind kind, StarSystemId system, int groupIndex, int cardId)
        {
            Kind = kind;
            System = system;
            GroupIndex = groupIndex;
            CardId = cardId;
        }

        /// <summary>The <paramref name="groupIndex"/>-th Planet Group of <paramref name="system"/> on the viewer's Table.</summary>
        public static DropZone OfPlanetGroup(StarSystemId system, int groupIndex = 0) =>
            new DropZone(DropZoneKind.PlanetGroup, system, groupIndex, 0);

        /// <summary>The Unassigned Rogue Planet with instance id <paramref name="cardId"/>.</summary>
        public static DropZone OfUnassignedRoguePlanet(int cardId) => new DropZone(DropZoneKind.UnassignedRoguePlanet, default, 0, cardId);

        public bool Equals(DropZone other) =>
            Kind == other.Kind && System == other.System && GroupIndex == other.GroupIndex && CardId == other.CardId;

        public override bool Equals(object obj) => obj is DropZone other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(Kind, System, GroupIndex, CardId);

        public static bool operator ==(DropZone a, DropZone b) => a.Equals(b);
        public static bool operator !=(DropZone a, DropZone b) => !a.Equals(b);

        public override string ToString() => Kind switch
        {
            DropZoneKind.PlanetGroup => $"PlanetGroup({System}, {GroupIndex})",
            DropZoneKind.UnassignedRoguePlanet => $"UnassignedRoguePlanet({CardId})",
            _ => Kind.ToString(),
        };
    }

    /// <summary>One Drop Zone a card can go to, with what to show while the card is over it, such as "Put in Vault (3◆)".</summary>
    public sealed class DropOffer
    {
        public DropZone Zone { get; }

        /// <summary>What letting go here will do; the play menu's label when the result is certain, else a general label such as "Play Bounty".</summary>
        public string Label { get; }

        public DropOffer(DropZone zone, string label)
        {
            Zone = zone;
            Label = label;
        }

        public override string ToString() => $"{Zone}: {Label}";
    }
}
