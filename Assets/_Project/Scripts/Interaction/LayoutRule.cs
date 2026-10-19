namespace StarCartel.Interaction
{
    /// <summary>The kind of device the game runs on, as far as the game screen's layout is concerned.</summary>
    public enum DevicePlatform
    {
        /// <summary>A computer.</summary>
        Desktop,

        /// <summary>A browser.</summary>
        Web,

        /// <summary>A phone or a tablet.</summary>
        Mobile,
    }

    /// <summary>How the game screen is arranged: wide for computers and tablets, tall for phones.</summary>
    public enum ScreenLayout
    {
        Landscape,
        Portrait,
    }

    /// <summary>The orientation a mobile device is held to while the game screen shows; <see cref="None"/> where nothing is locked.</summary>
    public enum OrientationLock
    {
        None,
        Portrait,
        Landscape,
    }

    /// <summary>The layout the game screen uses on a device, and the orientation it locks the device to.</summary>
    public readonly struct LayoutChoice
    {
        public LayoutChoice(ScreenLayout layout, OrientationLock orientationLock)
        {
            Layout = layout;
            Lock = orientationLock;
        }

        public ScreenLayout Layout { get; }

        public OrientationLock Lock { get; }
    }

    /// <summary>
    /// Decides which <see cref="ScreenLayout"/> the game screen uses. A mobile device whose shorter side is under
    /// <see cref="PhoneMaxDp"/> density-independent pixels is a phone: portrait, locked to portrait. A mobile device of
    /// <see cref="PhoneMaxDp"/> or more is a tablet: landscape, locked to landscape. A computer is landscape. A browser
    /// is portrait while its window is taller than it is wide, and landscape otherwise. Only mobile devices lock.
    /// </summary>
    public static class LayoutRule
    {
        /// <summary>The shorter side, in density-independent pixels, from which a mobile device is a tablet.</summary>
        public const float PhoneMaxDp = 600f;

        /// <summary>The layout of an area of this shape: portrait while it is taller than it is wide, landscape otherwise.</summary>
        public static ScreenLayout ForShape(float width, float height) => height > width ? ScreenLayout.Portrait : ScreenLayout.Landscape;

        public static LayoutChoice Choose(DevicePlatform platform, float shorterSideDp, int windowWidth, int windowHeight)
        {
            switch (platform)
            {
                case DevicePlatform.Mobile:
                    return shorterSideDp < PhoneMaxDp
                        ? new LayoutChoice(ScreenLayout.Portrait, OrientationLock.Portrait)
                        : new LayoutChoice(ScreenLayout.Landscape, OrientationLock.Landscape);
                case DevicePlatform.Web:
                    return new LayoutChoice(ForShape(windowWidth, windowHeight), OrientationLock.None);
                default:
                    return new LayoutChoice(ScreenLayout.Landscape, OrientationLock.None);
            }
        }
    }
}
