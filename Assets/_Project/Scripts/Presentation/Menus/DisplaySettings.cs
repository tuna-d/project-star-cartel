using System.Collections.Generic;
using System.Linq;
using StarCartel.Interaction;
using UnityEngine;

namespace StarCartel.Presentation
{
    /// <summary>
    /// Applies the display mode and resolution of the <see cref="Settings"/> to the game's window, and tells the Settings
    /// screen what the screen supports. What can be changed depends on the <see cref="PlatformCapabilities"/> it is given: a mobile screen is
    /// always the device's own, and a browser only goes fullscreen or back.
    /// </summary>
    public static class DisplaySettings
    {
        /// <summary>The resolution the game runs at now.</summary>
        public static DisplayResolution Current => new DisplayResolution(Screen.width, Screen.height);

        /// <summary>The resolutions the Settings screen offers: those the screen supports, each once, from the smallest.</summary>
        public static IReadOnlyList<DisplayResolution> Choices =>
            Settings.ResolutionChoices(Screen.resolutions.Select(r => new DisplayResolution(r.width, r.height)), Native);

        /// <summary>The monitor's native size, independent of the current game window.</summary>
        public static DisplayResolution Native => new DisplayResolution(Display.main.systemWidth, Display.main.systemHeight);

        /// <summary>
        /// Sets the window to <paramref name="settings"/>' display mode and resolution, as far as <paramref name="capabilities"/>
        /// allow. Fullscreen always fills the monitor at native resolution. A window uses its saved size if it fits,
        /// otherwise its current size or the largest supported smaller size, so the title bar remains visible.
        /// </summary>
        public static void Apply(Settings settings, PlatformCapabilities capabilities)
        {
            if (!capabilities.CanChangeDisplayMode) return;
            var fullscreen = settings.DisplayMode == DisplayMode.Fullscreen;
            var mode = fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
            if (!capabilities.CanChooseResolution)
            {
                Screen.fullScreenMode = mode;
                return;
            }
            var resolution = settings.DisplayResolutionFor(Native, Current, Choices);
            Screen.SetResolution(resolution.Width, resolution.Height, mode);
        }
    }
}
