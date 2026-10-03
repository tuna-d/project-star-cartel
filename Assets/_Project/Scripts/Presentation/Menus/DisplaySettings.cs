using System.Collections.Generic;
using System.Linq;
using StarCartel.Interaction;
using UnityEngine;

namespace StarCartel.Presentation
{
    /// <summary>
    /// Applies the display mode and resolution of the <see cref="Settings"/> to the game's window, and tells the Settings
    /// screen what the screen supports. A mobile screen is always the device's own, so there they are neither shown nor
    /// applied.
    /// </summary>
    public static class DisplaySettings
    {
        /// <summary>Whether the window can be changed at all: not on a mobile device.</summary>
        public static bool Adjustable => !Application.isMobilePlatform;

        /// <summary>The resolution the game runs at now.</summary>
        public static DisplayResolution Current => new DisplayResolution(Screen.width, Screen.height);

        /// <summary>The resolutions the Settings screen offers: those the screen supports, each once, from the smallest.</summary>
        public static IReadOnlyList<DisplayResolution> Choices =>
            Settings.ResolutionChoices(Screen.resolutions.Select(r => new DisplayResolution(r.width, r.height)));

        /// <summary>
        /// Sets the window to <paramref name="settings"/>' display mode and resolution. With no resolution chosen it keeps
        /// the one it runs at in a window, and fills the screen at the screen's own when fullscreen.
        /// </summary>
        public static void Apply(Settings settings)
        {
            if (!Adjustable) return;
            var fullscreen = settings.DisplayMode == DisplayMode.Fullscreen;
            var resolution = settings.Resolution
                ?? (fullscreen ? new DisplayResolution(Display.main.systemWidth, Display.main.systemHeight) : Current);
            Screen.SetResolution(resolution.Width, resolution.Height, fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);
        }
    }
}
