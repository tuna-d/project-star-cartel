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

    /// <summary>How the game screen is arranged.</summary>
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
    /// <see cref="PhoneMaxDp"/> or more is a tablet: landscape, locked to landscape. Computers and browsers use portrait
    /// when their window is at least 1.5 times as tall as it is wide. Only mobile devices lock.
    /// </summary>
    public static class LayoutRule
    {
        /// <summary>The shorter side, in density-independent pixels, from which a mobile device is a tablet.</summary>
        public const float PhoneMaxDp = 600f;

        /// <summary>The layout of an area of this shape: portrait while it is taller than it is wide, landscape otherwise.</summary>
        public static ScreenLayout ForShape(float width, float height) => height > width ? ScreenLayout.Portrait : ScreenLayout.Landscape;

        public static LayoutChoice Choose(DevicePlatform platform, float shorterSideDp, int windowWidth, int windowHeight)
        {
            if (platform == DevicePlatform.Mobile)
                return shorterSideDp < PhoneMaxDp
                    ? new LayoutChoice(ScreenLayout.Portrait, OrientationLock.Portrait)
                    : new LayoutChoice(ScreenLayout.Landscape, OrientationLock.Landscape);

            var layout = windowWidth > 0 && windowHeight >= windowWidth * 1.5
                ? ScreenLayout.Portrait
                : ScreenLayout.Landscape;
            return new LayoutChoice(layout, OrientationLock.None);
        }
    }
}
