using System;
using System.Collections.Generic;

namespace StarCartel.Presentation
{
    /// <summary>The ten ships of Sky Traffic (art book 8.8 to 8.17).</summary>
    public enum ShipKind { Fighter, Interceptor, Bomber, Corvette, Raider, Drone, Gunship, Scout, Cruiser, Carrier }

    /// <summary>Cartel ships fight Pirate ships in dogfights; neutral ships only pass by.</summary>
    public enum ShipGroup { Cartel, Pirate, Neutral }

    /// <summary>The places of the sky ships may fly in: the upper sky, and either side of the Holo Floor.</summary>
    public enum SkyLane { Upper, LeftSide, RightSide }

    /// <summary>An engine aperture in the full ship picture: x from the left, y from the bottom, diameter in picture widths.</summary>
    public readonly struct ShipNozzle
    {
        public readonly float X, Y, Diameter;

        public ShipNozzle(float x, float y, float diameter)
        {
            X = x;
            Y = y;
            Diameter = diameter;
        }
    }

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
        /// <summary>The landscape upper sky in pixels of 1920 x 1080: from just under the Comm Pods (they end at 242) to 440.</summary>
        public const float UpperSkyTop = 246f, UpperSkyBottom = 440f;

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
                case SkyLane.Upper: return new SkyLaneRect(0f, 1f, UpperSkyTop / 1080f, UpperSkyBottom / 1080f);
                case SkyLane.LeftSide: return new SkyLaneRect(0f, 390f / 1920f, 440f / 1080f, 700f / 1080f);
                default: return new SkyLaneRect(1540f / 1920f, 1f, 440f / 1080f, 700f / 1080f);
            }
        }
    }

    /// <summary>What a ship kind looks like and how it is counted: group, size (px at 1920 x 1080), engine glow.</summary>
    public static class ShipSpecs
    {
        private readonly struct ShipSpec
        {
            public readonly ShipGroup Group;
            public readonly float Width, Glow;
            public readonly bool Big;
            public readonly IReadOnlyList<ShipNozzle> Nozzles;

            public ShipSpec(ShipGroup group, float width, float glow, bool big, params ShipNozzle[] nozzles)
            {
                Group = group;
                Width = width;
                Glow = glow;
                Big = big;
                Nozzles = Array.AsReadOnly(nozzles);
            }
        }

        // One row per ShipKind, in the order of the enum (sizes and glows from the art book 8.8 to 8.17).
        private static readonly ShipSpec[] Table =
        {
            new ShipSpec(ShipGroup.Cartel, 44f, 16f, false, Nozzle(24, 64, 18, 256)), // Fighter
            new ShipSpec(ShipGroup.Cartel, 52f, 16f, false, Nozzle(17, 47, 23, 256), Nozzle(17, 82, 23, 256)), // Interceptor
            new ShipSpec(ShipGroup.Cartel, 58f, 18f, false, Nozzle(10, 65, 23, 256)), // Bomber
            new ShipSpec(ShipGroup.Cartel, 96f, 22f, false, Nozzle(17, 132, 40, 512)), // Corvette
            new ShipSpec(ShipGroup.Pirate, 44f, 16f, false, Nozzle(20, 65, 22, 256)), // Raider
            new ShipSpec(ShipGroup.Pirate, 26f, 10f, false, Nozzle(28, 31, 12, 128)), // Drone
            new ShipSpec(ShipGroup.Pirate, 84f, 20f, false, Nozzle(10, 135, 75, 512)), // Gunship
            new ShipSpec(ShipGroup.Neutral, 32f, 12f, false, Nozzle(14, 37, 15, 128)), // Scout
            new ShipSpec(ShipGroup.Neutral, 150f, 24f, true, Nozzle(8, 126, 29, 512), Nozzle(8, 161, 29, 512)), // Cruiser
            new ShipSpec(ShipGroup.Neutral, 290f, 40f, true,
                Nozzle(14, 244, 38, 1024), Nozzle(14, 295, 38, 1024), Nozzle(14, 345, 38, 1024)), // Carrier
        };

        // Measured at the aft opening of each nozzle in Art/Placeholders/ship-*.png (original image pixels, y down).
        private static ShipNozzle Nozzle(int x, int y, int diameter, int imageWidth) =>
            new ShipNozzle((float)x / imageWidth, 1f - (float)y / (imageWidth * 0.5f), (float)diameter / imageWidth);

        /// <summary>How many ship kinds there are: the length a list of ship pictures must have.</summary>
        public static int Count => Table.Length;

        public static ShipGroup GroupOf(ShipKind kind) => Table[(int)kind].Group;

        /// <summary>Big ships: at most one of them is in the sky at a time.</summary>
        public static bool IsBig(ShipKind kind) => Table[(int)kind].Big;

        /// <summary>The width of the ship's picture at 1920 x 1080 (its height is half, the art is 2:1), from the art book.</summary>
        public static float WidthOf(ShipKind kind) => Table[(int)kind].Width;

        /// <summary>The length of the engine glow behind the ship at 1920 x 1080.</summary>
        public static float GlowOf(ShipKind kind) => Table[(int)kind].Glow;

        public static IReadOnlyList<ShipNozzle> NozzlesOf(ShipKind kind) => Table[(int)kind].Nozzles;

        /// <summary>The file name stem of the ship's picture: <c>ship-fighter</c>.</summary>
        public static string ImageName(ShipKind kind) => "ship-" + kind.ToString().ToLowerInvariant();
    }
}
