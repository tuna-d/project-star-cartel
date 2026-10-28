using System;

namespace StarCartel.Presentation
{
    /// <summary>The ten ships of Sky Traffic (art book 8.8 to 8.17).</summary>
    public enum ShipKind { Fighter, Interceptor, Bomber, Corvette, Raider, Drone, Gunship, Scout, Cruiser, Carrier }

    /// <summary>Cartel ships fight Pirate ships in dogfights; neutral ships only pass by.</summary>
    public enum ShipGroup { Cartel, Pirate, Neutral }

    /// <summary>The places of the sky ships may fly in: the upper sky, and either side of the Holo Floor.</summary>
    public enum SkyLane { Upper, LeftSide, RightSide }

    /// <summary>A lane as shares of the screen: x from the left edge, y from the top edge.</summary>
    public readonly struct SkyLaneRect
    {
        public readonly float XMin, XMax, YMin, YMax;

        public SkyLaneRect(float xMin, float xMax, float yMin, float yMax)
        {
            XMin = xMin;
            XMax = xMax;
            YMin = yMin;
            YMax = yMax;
        }
    }

    /// <summary>
    /// Where ships may fly. Landscape, from the 1920 x 1080 mockup: the upper sky from just under the Comm Pod row to about
    /// 40 % of the height across the whole width, and the strips either side of the Holo Floor down to about 65 %. Portrait
    /// has the strip between the Comm Pods and the Holo Floor only: the floor takes the whole width below it. Shares of the
    /// screen, so the lanes scale with it.
    /// </summary>
    public static class SkyLanes
    {
        public static bool Exists(SkyLane lane, bool portrait) => lane == SkyLane.Upper || !portrait;

        public static SkyLaneRect For(SkyLane lane, bool portrait)
        {
            if (portrait)
            {
                if (lane != SkyLane.Upper) throw new ArgumentException("Portrait has only the upper sky.", nameof(lane));
                // Under the Comm Pods (they end at 242 of 1280) down to the top of the Holo Floor (412 of 1280).
                return new SkyLaneRect(0f, 1f, 250f / 1280f, 405f / 1280f);
            }
            switch (lane)
            {
                case SkyLane.Upper: return new SkyLaneRect(0f, 1f, 90f / 1080f, 440f / 1080f);
                case SkyLane.LeftSide: return new SkyLaneRect(0f, 390f / 1920f, 440f / 1080f, 700f / 1080f);
                default: return new SkyLaneRect(1540f / 1920f, 1f, 440f / 1080f, 700f / 1080f);
            }
        }
    }

    /// <summary>What a ship kind looks like and how it is counted: group, size (px at 1920 x 1080), engine glow.</summary>
    public static class ShipSpecs
    {
        public static ShipGroup GroupOf(ShipKind kind)
        {
            switch (kind)
            {
                case ShipKind.Fighter:
                case ShipKind.Interceptor:
                case ShipKind.Bomber:
                case ShipKind.Corvette:
                    return ShipGroup.Cartel;
                case ShipKind.Raider:
                case ShipKind.Drone:
                case ShipKind.Gunship:
                    return ShipGroup.Pirate;
                default:
                    return ShipGroup.Neutral;
            }
        }

        /// <summary>Big ships: at most one of them is in the sky at a time.</summary>
        public static bool IsBig(ShipKind kind) => kind == ShipKind.Cruiser || kind == ShipKind.Carrier;

        /// <summary>The width of the ship's picture at 1920 x 1080 (its height is half, the art is 2:1), from the art book.</summary>
        public static float WidthOf(ShipKind kind)
        {
            switch (kind)
            {
                case ShipKind.Fighter: return 44f;
                case ShipKind.Raider: return 44f;
                case ShipKind.Interceptor: return 52f;
                case ShipKind.Bomber: return 58f;
                case ShipKind.Corvette: return 96f;
                case ShipKind.Drone: return 26f;
                case ShipKind.Gunship: return 84f;
                case ShipKind.Scout: return 32f;
                case ShipKind.Cruiser: return 150f;
                default: return 290f;
            }
        }

        /// <summary>The length of the engine glow behind the ship at 1920 x 1080.</summary>
        public static float GlowOf(ShipKind kind)
        {
            switch (kind)
            {
                case ShipKind.Drone: return 10f;
                case ShipKind.Scout: return 12f;
                case ShipKind.Fighter:
                case ShipKind.Interceptor:
                case ShipKind.Raider:
                    return 16f;
                case ShipKind.Bomber: return 18f;
                case ShipKind.Gunship: return 20f;
                case ShipKind.Corvette: return 22f;
                case ShipKind.Cruiser: return 24f;
                default: return 40f;
            }
        }

        /// <summary>The file name stem of the ship's picture: <c>ship-fighter</c>.</summary>
        public static string ImageName(ShipKind kind) => "ship-" + kind.ToString().ToLowerInvariant();
    }
}
