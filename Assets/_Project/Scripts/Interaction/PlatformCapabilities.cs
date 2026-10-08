namespace StarCartel.Interaction
{
    /// <summary>
    /// What the platform the game runs on lets the player do: quit the game, change the display mode (Fullscreen or
    /// Windowed) and choose a resolution. Presentation decides it once at start-up; screens are handed it and offer only
    /// what it allows.
    /// </summary>
    public readonly struct PlatformCapabilities
    {
        public PlatformCapabilities(bool canQuit, bool canChangeDisplayMode, bool canChooseResolution)
        {
            CanQuit = canQuit;
            CanChangeDisplayMode = canChangeDisplayMode;
            CanChooseResolution = canChooseResolution;
        }

        /// <summary>Whether the game can close itself.</summary>
        public bool CanQuit { get; }

        /// <summary>Whether the display mode can be switched between Fullscreen and Windowed.</summary>
        public bool CanChangeDisplayMode { get; }

        /// <summary>Whether a resolution can be chosen.</summary>
        public bool CanChooseResolution { get; }

        /// <summary>A Windows computer: all three.</summary>
        public static PlatformCapabilities Windows => new PlatformCapabilities(true, true, true);

        /// <summary>A browser: fullscreen on or off, but no quitting and no resolution.</summary>
        public static PlatformCapabilities Web => new PlatformCapabilities(false, true, false);

        /// <summary>A mobile device: the screen is the device's own.</summary>
        public static PlatformCapabilities Mobile => new PlatformCapabilities(true, false, false);
    }
}
